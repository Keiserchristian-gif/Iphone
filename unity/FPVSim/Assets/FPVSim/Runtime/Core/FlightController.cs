using System;
using System.Numerics;

namespace FPVSim.Core
{
    public enum FlightMode { Acro, Angle }

    public struct Sticks
    {
        public float Throttle; // 0..1
        public float Roll;     // -1..1, right positive
        public float Pitch;    // -1..1, forward (nose down) positive
        public float Yaw;      // -1..1, right positive
    }

    /// <summary>
    /// Betaflight-style flight controller: rates, RC smoothing, PID with Betaflight gain scaling,
    /// feedforward, TPA, airmode mixer, angle mode.
    /// Axis order 0 roll, 1 pitch, 2 yaw. Rates in deg/s with Betaflight sign:
    /// roll right +, pitch nose-down +, yaw right +.
    /// </summary>
    public sealed class FlightController
    {
        const float PTermScale = 0.032029f;
        const float ITermScale = 0.244381f;
        const float DTermScale = 0.000529f;
        const float FeedforwardScale = 0.013754f;
        const float ItermLimit = 400f;
        // dynamic D (Betaflight pid.c, d_min): D rises from d_min towards d (D Max) on fast gyro or stick movement
        const float DMinGainFactor = 0.00008f;
        const float DMinSetpointGainFactor = 0.00008f;
        const float DMinRangeHz = 85f;    // PT2 on the gyro derivative, peaks around propwash frequencies
        const float DMinLowpassHz = 35f;  // PT2 that smooths the boost

        public QuadSpec Spec;
        public FlightMode Mode = FlightMode.Acro;
        public bool Armed { get; private set; }
        /// <summary>Position of the turtle ("flip over after crash") switch, set by the caller every step.</summary>
        public bool CrashFlipSwitch;
        /// <summary>Armed in turtle mode: latched when arming with the switch on, like Betaflight.</summary>
        public bool CrashFlipActive { get; private set; }
        const float UprightCutoffDeg = 78f;  // tilt from upright below which turtle motors stop
        const float FlipLookahead = 0.09f;   // s: stop early when the quad is already rotating fast towards upright
        bool flipDone;                        // righted once: motors stay off until the stick is released
        public bool AirmodeActive { get; private set; }

        public readonly float[] Setpoint = new float[3];
        public readonly float[] GyroRate = new float[3];
        public readonly float[] PTerm = new float[3], ITerm = new float[3], DTerm = new float[3], FTerm = new float[3];
        public readonly float[] MotorOut = new float[4];
        /// <summary>Dynamic D per axis: share of D Max in use right now, d_min/d (calm) .. 1 (fast moves). 1 without d_min.</summary>
        public readonly float[] DFactor = { 1f, 1f, 1f };
        /// <summary>Throttle after the curve and limit, before motor idle (Betaflight rcCommand[THROTTLE]).</summary>
        public float ThrottleOut { get; private set; }
        /// <summary>Throttle stick 0..1 as it came in (what Betaflight's OSD throttle element shows).</summary>
        public float ThrottleStick { get; private set; }
        public float RollAngle { get; private set; }   // deg, right down +
        public float PitchAngle { get; private set; }  // deg, nose down +

        readonly float[,] mix = new float[4, 3];
        Pt1[] gyroLpf = new Pt1[3];
        Pt1[] dLpf = new Pt1[3];
        Pt2[] rcSmooth = new Pt2[3];
        Pt1[] relaxLpf = new Pt1[3];
        Pt2[] dMinRange = new Pt2[3];
        Pt2[] dMinLowpass = new Pt2[3];
        readonly float[] pidSumBuf = new float[3], motorMixBuf = new float[4];   // scratch of Step (no garbage per step)
        readonly float[] prevGyroD = new float[3];
        readonly float[] prevSetpoint = new float[3];
        readonly SmoothNoise[] gyroNoise = new SmoothNoise[3];
        float lastMixRange;

        public FlightController(QuadSpec spec, float[] spin, Vector3[] motorPos)
        {
            Spec = spec;
            for (int i = 0; i < 4; i++)
            {
                mix[i, 0] = motorPos[i].X < 0 ? 1f : -1f;   // roll right: left motors up
                mix[i, 1] = motorPos[i].Z < 0 ? 1f : -1f;   // nose down: rear motors up
                mix[i, 2] = -spin[i];                        // yaw right: CCW props up
            }
            for (int a = 0; a < 3; a++) gyroNoise[a] = new SmoothNoise(97 + a, 120f);
        }

        public void SetArmed(bool armed)
        {
            if (armed == Armed) return;
            Armed = armed;
            CrashFlipActive = armed && CrashFlipSwitch;
            flipDone = false;
            ResetIntegrators();
        }

        /// <summary>
        /// Betaflight's flip-over-after-crash (mixer.c, applyFlipOverAfterCrashModeToMotors): the motors run backwards,
        /// the stick direction picks the motors (roll or pitch exclusively unless near a diagonal, yaw if dominant),
        /// stick deflection with crashflip_expo 35 % sets the power. Negative MotorOut = reversed motor.
        /// </summary>
        void CrashFlip(Sticks st, Vector3 upInBody)
        {
            // like newer Betaflight: once the quad is (nearly) the right way up the motors stop. A strong 5" carries a lot of
            // rotation, so look a little ahead; and after one flip the motors stay off until the stick is let go,
            // otherwise holding the stick would throw the quad over again and again.
            float tilt = MathF.Acos(Math.Clamp(upInBody.Y, -1f, 1f)) * 180f / MathF.PI;
            float rate = MathF.Sqrt(GyroRate[0] * GyroRate[0] + GyroRate[1] * GyroRate[1]);
            float stickLen = MathF.Max(MathF.Max(MathF.Abs(st.Roll), MathF.Abs(st.Pitch)), MathF.Abs(st.Yaw));
            if (tilt - rate * FlipLookahead < UprightCutoffDeg) flipDone = true;
            else if (stickLen < 0.15f) flipDone = false;
            if (flipDone)
            {
                for (int i = 0; i < 4; i++) MotorOut[i] = 0f;
                ThrottleOut = 0f;
                return;
            }
            const float expo = 0.35f, stickMin = 0.15f, deadband = 0.02f;
            float flipPowerFactor = 1f - expo;
            float Ex(float x) => flipPowerFactor * x + x * x * x * (1f - flipPowerFactor);
            float pAbs = MathF.Abs(st.Pitch), rAbs = MathF.Abs(st.Roll), yAbs = MathF.Abs(st.Yaw);
            float signPitch = st.Pitch < 0 ? 1f : -1f;
            float signRoll = st.Roll < 0 ? 1f : -1f;
            float signYaw = (st.Yaw < 0 ? 1f : -1f) * -1f;
            float len = MathF.Sqrt(pAbs * pAbs + rAbs * rAbs);
            float expoLen = MathF.Sqrt(Ex(pAbs) * Ex(pAbs) + Ex(rAbs) * Ex(rAbs));
            if (yAbs > MathF.Max(pAbs, rAbs)) { len = yAbs; expoLen = Ex(yAbs); signRoll = 0f; signPitch = 0f; }
            else signYaw = 0f;
            float cosPhi = len > 0f ? (pAbs + rAbs) / (MathF.Sqrt(2f) * len) : 0f;
            if (cosPhi < MathF.Sqrt(3f) / 2f)
            {
                if (rAbs > pAbs) signPitch = 0f; else signRoll = 0f;
            }
            float minExpo = Ex(stickMin);
            float power = MathF.Max(0f, expoLen - minExpo) / (1f - minExpo);
            for (int i = 0; i < 4; i++)
            {
                float m = signPitch * mix[i, 1] + signRoll * mix[i, 0] + signYaw * mix[i, 2];
                if (m < 0f) m = 0f;
                m = MathF.Min(1f, power * m);
                MotorOut[i] = m < deadband ? 0f : -m;
            }
            ThrottleOut = 0f;
        }

        public void ResetIntegrators()
        {
            for (int a = 0; a < 3; a++)
            {
                ITerm[a] = 0; PTerm[a] = 0; DTerm[a] = 0; FTerm[a] = 0;
                prevGyroD[a] = 0; prevSetpoint[a] = 0;
                dLpf[a].Reset(0); rcSmooth[a].Reset(0); gyroLpf[a].Reset(0); relaxLpf[a].Reset(0);
                float pct = DMinPercent(Spec.pids, a);
                DFactor[a] = pct > 0f ? pct : 1f;
                dMinRange[a].Reset(0); dMinLowpass[a].Reset(DFactor[a]);
            }
            AirmodeActive = false;
            lastMixRange = 0f;
        }

        /// <summary>Betaflight dMinPercent: d_min / d, or 0 (dynamic D off, D is always d) when d_min is 0 or not below d.</summary>
        static float DMinPercent(PidSpec pid, int axis)
        {
            if (pid.dMin == null || pid.dMin.Length != 3) return 0f;
            float dMin = pid.dMin[axis], d = pid.d[axis];
            return dMin > 0f && dMin < d ? dMin / d : 0f;
        }

        /// <param name="angVelBody">body angular velocity, rad/s, Unity convention</param>
        /// <param name="upInBody">world up direction expressed in the body frame (unit)</param>
        public void Step(Sticks sticks, Vector3 angVelBody, Vector3 upInBody, float dt)
        {
            var pid = Spec.pids;
            ThrottleStick = Math.Clamp(sticks.Throttle, 0f, 1f);

            // gyro: Unity -> Betaflight axes, with a little sensor noise and the gyro lowpass
            float rad2deg = 180f / MathF.PI;
            float[] raw =
            {
                -angVelBody.Z * rad2deg,
                angVelBody.X * rad2deg,
                angVelBody.Y * rad2deg,
            };
            for (int a = 0; a < 3; a++)
                GyroRate[a] = gyroLpf[a].Apply(raw[a] + gyroNoise[a].Step(dt) * 0.6f, pid.gyroLpfHz, dt);

            // attitude (for angle mode and OSD)
            RollAngle = MathF.Atan2(upInBody.X, upInBody.Y) * rad2deg;
            PitchAngle = MathF.Atan2(-upInBody.Z, MathF.Sqrt(upInBody.X * upInBody.X + upInBody.Y * upInBody.Y)) * rad2deg;

            // setpoints
            float[] stick = { sticks.Roll, sticks.Pitch, sticks.Yaw };
            for (int a = 0; a < 3; a++)
            {
                float sp = Rates.Apply(Spec.rates, a, stick[a]);
                if (Mode == FlightMode.Angle && a < 2)
                {
                    float target = stick[a] * pid.angleLimit;
                    float current = a == 0 ? RollAngle : PitchAngle;
                    sp = (target - current) * pid.angleStrength / 10f;
                    sp = Math.Clamp(sp, -600f, 600f);
                }
                Setpoint[a] = rcSmooth[a].Apply(sp, pid.rcSmoothingHz, dt);
            }

            float throttle = Rates.ThrottleOut(Spec.rates, sticks.Throttle);
            if (!Armed)
            {
                for (int i = 0; i < 4; i++) MotorOut[i] = 0f;
                ThrottleOut = 0f;
                for (int a = 0; a < 3; a++) prevSetpoint[a] = Setpoint[a];
                return;
            }

            if (CrashFlipActive)
            {
                CrashFlip(sticks, upInBody);
                return;
            }

            // airmode switches on once throttle was raised after arming (like Betaflight)
            if (throttle > 0.25f) AirmodeActive = true;

            // TPA on D (Betaflight 4.5 default mode)
            float tpaBp = (pid.tpaBreakpoint - 1000f) / 1000f;
            float tpa = 1f;
            if (throttle > tpaBp)
                tpa = 1f - (pid.tpaRate / 100f) * Math.Clamp((throttle - tpaBp) / (1f - tpaBp), 0f, 1f);

            // Betaflight: dMinGyroGain = FACTOR * d_max_gain / LOWPASS_HZ, dMinSetpointGain = FACTOR * d_max_gain * d_max_advance
            // * pidFrequency / (100 * LOWPASS_HZ) on the setpoint change per loop, i.e. the same on deg/s^2 without pidFrequency
            float dMinGyroGain = DMinGainFactor * pid.dMaxGain / DMinLowpassHz;
            float dMinSetpointGain = DMinSetpointGainFactor * pid.dMaxGain * pid.dMaxAdvance / (100f * DMinLowpassHz);

            var pidSum = pidSumBuf;     // reused: this runs about 1000 times a second
            for (int a = 0; a < 3; a++)
            {
                float err = Setpoint[a] - GyroRate[a];
                PTerm[a] = pid.p[a] * PTermScale * err;

                bool iActive = AirmodeActive || throttle > 0.05f;
                if (iActive)
                {
                    // iterm_relax (Betaflight SETPOINT mode, RPY, cutoff 15 Hz, threshold 40 deg/s)
                    float spLow = relaxLpf[a].Apply(Setpoint[a], 15f, dt);
                    float relax = MathF.Max(0f, 1f - MathF.Abs(Setpoint[a] - spLow) / 40f);
                    // iterm_windup (Betaflight default 85%): stop integrating while the mixer is saturated
                    float windup = lastMixRange > 0.85f ? 0f : 1f;
                    ITerm[a] += pid.i[a] * ITermScale * err * dt * relax * windup;
                    ITerm[a] = Math.Clamp(ITerm[a], -ItermLimit, ItermLimit);
                }
                else ITerm[a] = 0f;

                float dGyro = dLpf[a].Apply(GyroRate[a], pid.dtermLpfHz, dt);
                float delta = -(dGyro - prevGyroD[a]) / dt;   // deg/s^2
                prevGyroD[a] = dGyro;
                float dFactor = 1f;
                float dMinPercent = DMinPercent(pid, a);
                if (dMinPercent > 0f)
                {
                    float gyroFactor = MathF.Abs(dMinRange[a].Apply(delta, DMinRangeHz, dt)) * dMinGyroGain;
                    float setpointFactor = MathF.Abs(Setpoint[a] - prevSetpoint[a]) / dt * dMinSetpointGain;
                    dFactor = MathF.Max(gyroFactor, setpointFactor);
                    dFactor = dMinPercent + (1f - dMinPercent) * dFactor;
                    dFactor = dMinLowpass[a].Apply(dFactor, DMinLowpassHz, dt);
                    dFactor = MathF.Min(dFactor, 1f);
                }
                DFactor[a] = dFactor;
                DTerm[a] = pid.d[a] * DTermScale * tpa * dFactor * delta;

                FTerm[a] = Mode == FlightMode.Angle && a < 2
                    ? 0f
                    : pid.f[a] * FeedforwardScale * (Setpoint[a] - prevSetpoint[a]) / dt * 0.01f;
                prevSetpoint[a] = Setpoint[a];

                float limit = a == 2 ? 400f : 500f;
                pidSum[a] = Math.Clamp(PTerm[a] + ITerm[a] + DTerm[a] + FTerm[a], -limit, limit) / 1000f;
            }

            // mixer with airmode (Betaflight mixer.c logic)
            var motorMix = motorMixBuf;
            float mixMax = float.MinValue, mixMin = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                float v = mix[i, 0] * pidSum[0] + mix[i, 1] * pidSum[1] + mix[i, 2] * pidSum[2];
                motorMix[i] = v;
                mixMax = MathF.Max(mixMax, v);
                mixMin = MathF.Min(mixMin, v);
            }
            float range = mixMax - mixMin;
            lastMixRange = range;
            float thr = throttle;
            if (range > 1f)
            {
                for (int i = 0; i < 4; i++) motorMix[i] /= range;
                thr = AirmodeActive ? 0.5f : thr;
                mixMax /= range; mixMin /= range;
            }
            if (AirmodeActive)
            {
                float lo = -mixMin, hi = 1f - mixMax;
                thr = lo > hi ? 0.5f * (lo + hi) : MathF.Min(MathF.Max(thr, lo), hi);
            }

            float idle = pid.idle / 100f;
            for (int i = 0; i < 4; i++)
            {
                float m = Math.Clamp(thr + motorMix[i], 0f, 1f);
                MotorOut[i] = idle + (1f - idle) * m;
            }
            ThrottleOut = throttle;
        }
    }
}
