using System;
using System.Collections.Generic;
using System.Numerics;
using FPVSim.Core;

namespace WhoopLine
{
    /// <summary>Ein Abtastwert des 1-kHz-Laufs.</summary>
    public struct Sample
    {
        public float T;
        public Vector3 Pos, Vel; public Quaternion Rot; public Vector3 W;
        public float M0, M1, M2, M3;           // Motordrehzahl rpm
        public float C0, C1, C2, C3;           // Motorbefehl 0..1
        public float ThrStick, ThrOut, Roll, Pitch, Yaw;   // Stick wie gesendet
        public float Volt, Amp;
        public float RateRoll, RatePitch, RateYaw;         // Gyro deg/s (Betaflight-Achsen)
    }

    /// <summary>Starrkoerper + Motoren + Flugregler im 1-kHz-Takt (wie unity/CoreBench und TestFlight), Meteor75-Preset.</summary>
    public sealed class Sim
    {
        public const float Dt = 1f / 1000f;
        public readonly QuadSpec Spec = Presets.Meteor75Pro();
        public readonly QuadDynamics Dyn; public readonly FlightController Fc;
        public Vector3 Pos, Vel, W; public Quaternion Rot = Quaternion.Identity;
        readonly float mass; readonly Vector3 inertia;
        readonly World world;
        public float MinHeight = 1e9f;
        public readonly List<Sample> Log = new List<Sample>();

        public static float RateMax = 0f;   // >0: maximale Roll-/Nickrate in deg/s (Rates des Piloten statt Preset 670)
        public Sim(World w)
        {
            world = w;
            if (RateMax > 0) { Spec.rates.srate[0] = RateMax / 10f; Spec.rates.srate[1] = RateMax / 10f; }
            Dyn = new QuadDynamics(Spec);
            Fc = new FlightController(Spec, Dyn.Spin, Dyn.MotorPos);
            mass = Spec.TotalMass; inertia = Spec.frame.inertia;
        }

        public static Quaternion Attitude(float yawDeg, float noseDownDeg, float rollRightDeg = 0f)
        {
            float d = MathF.PI / 180f;
            return Quaternion.CreateFromAxisAngle(Vector3.UnitY, yawDeg * d) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, noseDownDeg * d) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -rollRightDeg * d);
        }

        /// <summary>Ein 1-ms-Schritt mit den gegebenen Sticks; t = Zeit am Ende des Schritts.</summary>
        public void Step(Sticks st, double t, bool log = true)
        {
            if (!Fc.Armed) { Fc.Mode = FlightMode.Acro; Fc.SetArmed(true); }
            var inv = Quaternion.Inverse(Rot);
            Fc.Step(st, W, Vector3.Transform(Vector3.UnitY, inv), Dt);
            float gy = world.Ground.Height(Pos.X, Pos.Z) + World.GroundOffset;
            Dyn.Step(Fc.MotorOut, Vector3.Transform(Vel, inv), W, Pos.Y - gy, Dt);
            Vel += (Vector3.Transform(Dyn.Force, Rot) / mass + new Vector3(0, -QuadDynamics.Gravity, 0)) * Dt;
            Pos += Vel * Dt;
            if (Pos.Y < gy + 0.02f) { Pos.Y = gy + 0.02f; if (Vel.Y < 0) Vel.Y = 0; Vel.X *= 0.99f; Vel.Z *= 0.99f; Crashed = true; }
            MinHeight = MathF.Min(MinHeight, Pos.Y - gy);
            W += (Dyn.Torque - Vector3.Cross(W, inertia * W)) / inertia * Dt;
            float ang = W.Length() * Dt;
            if (ang > 1e-9f) Rot = Quaternion.Normalize(Rot * Quaternion.CreateFromAxisAngle(Vector3.Normalize(W), ang));
            if (log)
                Log.Add(new Sample
                {
                    T = (float)t, Pos = Pos, Vel = Vel, Rot = Rot, W = W,
                    M0 = Dyn.RpmOf(0), M1 = Dyn.RpmOf(1), M2 = Dyn.RpmOf(2), M3 = Dyn.RpmOf(3),
                    C0 = Fc.MotorOut[0], C1 = Fc.MotorOut[1], C2 = Fc.MotorOut[2], C3 = Fc.MotorOut[3],
                    ThrStick = st.Throttle, ThrOut = Fc.ThrottleOut, Roll = st.Roll, Pitch = st.Pitch, Yaw = st.Yaw,
                    Volt = Dyn.Battery.Voltage, Amp = Dyn.Battery.Current,
                    RateRoll = Fc.GyroRate[0], RatePitch = Fc.GyroRate[1], RateYaw = Fc.GyroRate[2],
                });
        }
        public bool Crashed;
    }
}
