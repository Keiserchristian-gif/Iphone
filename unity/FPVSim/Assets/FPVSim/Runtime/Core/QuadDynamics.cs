using System;
using System.Numerics;

namespace FPVSim.Core
{
    /// <summary>
    /// Motors, props, battery and aerodynamics. Produces force and torque in the body frame;
    /// the host (Unity Rigidbody or a test integrator) integrates the rigid body.
    /// Body frame: x right, y up, z forward (Unity).
    /// Motor order like Betaflight Quad X: 0 rear-right, 1 front-right, 2 rear-left, 3 front-left.
    /// </summary>
    public sealed class QuadDynamics
    {
        public const float AirDensity = 1.225f;
        public const float Gravity = 9.81f;

        public readonly QuadSpec Spec;
        public readonly Battery Battery;
        public readonly Vector3[] MotorPos = new Vector3[4];
        public readonly float[] Spin = new float[4];       // +1 clockwise seen from above, -1 counter-clockwise
        public readonly float[] Omega = new float[4];      // rad/s
        public readonly float[] Thrust = new float[4];     // N
        public readonly bool[] PropBroken = new bool[4];
        public readonly bool[] Reversed = new bool[4];     // turtle mode: motor spins backwards (negative command)
        const float ReverseThrustFactor = 0.55f;           // a prop running backwards is far less efficient
        public float PropwashLevel { get; private set; }   // 0..1, for camera shake / sound

        readonly SmoothNoise[] washNoise = new SmoothNoise[4];
        readonly float kvRad, kt, kT, kQ, diskArea;
        const float RamDragSaturation = 18f;   // m/s in the rotor plane where the ram drag has halved per m/s

        public Vector3 Force { get; private set; }   // body frame, N (without gravity)
        public Vector3 Torque { get; private set; }  // body frame, N m

        public QuadDynamics(QuadSpec spec, int seed = 1)
        {
            Spec = spec;
            Battery = new Battery(spec.battery);
            float x = spec.frame.motorOffsetX, z = spec.frame.motorOffsetZ;
            MotorPos[0] = new Vector3(x, 0, -z);
            MotorPos[1] = new Vector3(x, 0, z);
            MotorPos[2] = new Vector3(-x, 0, -z);
            MotorPos[3] = new Vector3(-x, 0, z);
            // Betaflight default (props in): RR CW, FR CCW, RL CCW, FL CW.
            float s = spec.propsOut ? -1f : 1f;
            Spin[0] = s; Spin[1] = -s; Spin[2] = -s; Spin[3] = s;

            kvRad = spec.motor.kv * 2f * MathF.PI / 60f;
            kt = 1f / kvRad;
            float D = spec.prop.diameter;
            kT = spec.prop.ct * AirDensity * D * D * D * D / (4f * MathF.PI * MathF.PI);
            kQ = spec.prop.cp * AirDensity * D * D * D * D * D / (8f * MathF.PI * MathF.PI * MathF.PI);
            diskArea = MathF.PI * D * D / 4f;
            for (int i = 0; i < 4; i++) washNoise[i] = new SmoothNoise(seed * 31 + i, 18f);
        }

        public void Reset()
        {
            Battery.Reset();
            for (int i = 0; i < 4; i++) { Omega[i] = 0; Thrust[i] = 0; PropBroken[i] = false; Reversed[i] = false; }
            Force = Vector3.Zero; Torque = Vector3.Zero;
        }

        public float MaxThrustEstimate() => SteadyThrust(1f);

        /// <summary>
        /// Total static thrust (N) of all four motors at motor command u (0..1) with a fresh battery:
        /// the rotor speed where motor torque equals prop drag torque. Motor torque falls with speed
        /// (back-EMF) while prop torque rises, so bisection is safe.
        /// </summary>
        public float SteadyThrust(float u)
        {
            float v = Battery.OpenCircuitVoltage() * Math.Clamp(u, 0f, 1f);
            float lo = 0f, hi = kvRad * v;
            for (int k = 0; k < 60; k++)
            {
                float w = 0.5f * (lo + hi);
                float current = MathF.Min((v - w / kvRad) / Spec.motor.resistance, Spec.motor.maxCurrent);
                float excess = kt * (current - Spec.motor.noLoadCurrent) - kQ * w * w;
                if (excess > 0f) lo = w; else hi = w;
            }
            return 4f * kT * lo * lo;
        }

        /// <param name="cmd">motor commands 0..1 (after idle mapping); null = all off</param>
        /// <param name="velBody">body-frame velocity of the centre of mass, m/s</param>
        /// <param name="angVelBody">body-frame angular velocity, rad/s (Unity convention)</param>
        /// <param name="heightAboveGround">metres below the props to the nearest surface, large if none</param>
        public void Step(float[] cmd, Vector3 velBody, Vector3 angVelBody, float heightAboveGround, float dt)
        {
            var m = Spec.motor;
            float vbat = Battery.Voltage;
            float totalCurrent = 0f;
            Vector3 force = Vector3.Zero, torque = Vector3.Zero;
            float D = Spec.prop.diameter;
            float pitchSpeedRatio = MathF.Max(0.3f, Spec.prop.pitch / D) * (Spec.prop.ducted ? 1.25f : 1.05f);
            float wash = 0f;
            float omegaSum = 0f;

            for (int i = 0; i < 4; i++)
            {
                // negative command = spin backwards (turtle mode). The ESC can only reverse a (nearly) stopped motor.
                float uSigned = cmd == null ? 0f : Math.Clamp(cmd[i], -1f, 1f);
                bool wantRev = uSigned < 0f;
                if (wantRev != Reversed[i] && Omega[i] < 60f) Reversed[i] = wantRev;
                float u = wantRev == Reversed[i] ? MathF.Abs(uSigned) : 0f;
                if (PropBroken[i]) u = MathF.Min(u, 0f);
                float dir = Reversed[i] ? -1f : 1f;

                // local air velocity through the prop disk (positive = flowing in from above, i.e. climbing)
                Vector3 pv = velBody + Vector3.Cross(angVelBody, MotorPos[i]);
                float vAxial = pv.Y * dir;   // inflow as seen by the prop, whichever way it pushes

                float w = Omega[i];
                float n = MathF.Max(w, 1f) / (2f * MathF.PI);
                float J = vAxial / (n * D);                      // advance ratio
                float ctScale = Math.Clamp(1f - J / pitchSpeedRatio, 0f, 1.3f);
                float cpScale = Math.Clamp(1f - J / (pitchSpeedRatio * 1.2f), 0.25f, 1.3f);

                // DC motor: I = (V*u - w/Kv)/R
                float vApplied = vbat * u;
                float current = (vApplied - w / kvRad) / m.resistance;
                bool clamped = false;
                if (current > m.maxCurrent) { current = m.maxCurrent; clamped = true; }
                if (current < -0.5f * m.maxCurrent) { current = -0.5f * m.maxCurrent; clamped = true; }
                float friction = w > 1f ? kt * m.noLoadCurrent : 0f;
                float qAero = kQ * cpScale * w * w;
                if (PropBroken[i]) qAero *= 0.05f;
                float tauMotor = kt * current - friction;
                float f = (tauMotor - qAero) / m.rotorInertia;
                float df = (-(clamped ? 0f : kt / (kvRad * m.resistance)) - 2f * kQ * cpScale * w) / m.rotorInertia;
                float wNew = w + dt * f / (1f - dt * df);   // semi-implicit, stable at any dt
                if (wNew < 0f) wNew = 0f;
                float alpha = (wNew - w) / dt;
                Omega[i] = wNew;
                omegaSum += wNew;

                totalCurrent += MathF.Max(0f, current * u);

                float thrust = PropBroken[i] ? 0f : kT * ctScale * wNew * wNew * (Reversed[i] ? ReverseThrustFactor : 1f);

                // ground effect (Cheeseman-Bennett), capped
                if (!Reversed[i] && heightAboveGround < 3f * D && heightAboveGround > 0.01f)
                {
                    float r = D * 0.5f / (4f * heightAboveGround);
                    thrust *= MathF.Min(1f / MathF.Max(1f - r * r, 0.1f), 1.25f);
                }

                // propwash: descending into own wake -> unsteady, lossy thrust
                float vi = MathF.Sqrt(MathF.Max(thrust, 0f) / (2f * AirDensity * diskArea));
                float washAmt = vi > 0.1f && !Reversed[i] ? Math.Clamp((-vAxial - 0.3f * vi) / (1.5f * vi), 0f, 1f) : 0f;
                float noise = washNoise[i].Step(dt);
                if (washAmt > 0f && !Reversed[i])
                {
                    float loss = Spec.prop.ducted ? 0.22f : 0.35f;
                    thrust *= 1f - washAmt * loss * (0.6f + 0.4f * noise);
                }
                wash = MathF.Max(wash, washAmt);

                Thrust[i] = dir * thrust;
                // momentum ("ram") drag: the prop pulls rho*A*vi of air per second through itself and has to drag
                // it along sideways, so in-plane motion is braked by about T/(2*vi) = sqrt(T*rho*A/2) per m/s.
                // This is what makes a real quad carve along its thrust axis instead of sliding. At high speed
                // the effect levels off (the wake is left behind), hence the soft saturation.
                float ramK = MathF.Sqrt(MathF.Max(thrust, 0f) * AirDensity * diskArea * 0.5f) * (Spec.prop.ducted ? 1.3f : 1f);
                float vIn = MathF.Sqrt(velBody.X * velBody.X + velBody.Z * velBody.Z);
                float ramSat = 1f / (1f + vIn / RamDragSaturation);
                force += new Vector3(-ramK * ramSat * velBody.X, 0f, -ramK * ramSat * velBody.Z);
                var tf = new Vector3(0f, dir * thrust, 0f);
                force += tf;
                torque += Vector3.Cross(MotorPos[i], tf);
                // reaction torque of the spinning prop: CW prop (spin +1) pushes the frame CCW (negative yaw in Unity)
                torque += new Vector3(0f, -Spin[i] * dir * (qAero + m.rotorInertia * alpha), 0f);
            }

            PropwashLevel = wash;

            // body drag (quadratic, per axis)
            var da = Spec.frame.dragArea;
            float q = 0.5f * AirDensity;
            force += new Vector3(
                -q * da.X * velBody.X * MathF.Abs(velBody.X),
                -q * da.Y * velBody.Y * MathF.Abs(velBody.Y),
                -q * da.Z * velBody.Z * MathF.Abs(velBody.Z));

            // rotor (H-force) drag, proportional to rotor speed and in-plane velocity
            float h = Spec.frame.rotorDrag * omegaSum;
            force += new Vector3(-h * velBody.X, 0f, -h * velBody.Z);

            // small rotational damping from the props sweeping through air
            torque += -angVelBody * (Spec.frame.rotorDrag * 0.02f * omegaSum);

            Force = force;
            Torque = torque;
            Battery.Step(totalCurrent + 0.3f, dt); // +0.3 A for FC, VTX, camera
        }

        public float RpmOf(int i) => Omega[i] * 60f / (2f * MathF.PI);
    }
}
