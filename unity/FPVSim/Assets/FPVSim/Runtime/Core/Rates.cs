using System;

namespace FPVSim.Core
{
    /// <summary>
    /// Stick to rotation-rate curves, the five Betaflight rates types with the formulas of Betaflight 4.5 (rc.c:
    /// applyBetaflightRates, applyRaceFlightRates, applyKissRates, applyActualRates, applyQuickRates).
    /// </summary>
    public static class Rates
    {
        /// <summary>Betaflight SETPOINT_RATE_LIMIT_MAX, deg/s.</summary>
        public const float SetpointRateLimit = 1998f;

        /// <param name="stick">-1..1</param>
        /// <returns>deg/s</returns>
        public static float Apply(RateSpec r, int axis, float stick) =>
            Apply(r.type, r.rcRate[axis], r.srate[axis], r.expo[axis], stick);

        public static float Apply(RatesType type, float rcRate, float srate, float expo, float stick)
        {
            stick = Math.Clamp(stick, -1f, 1f);
            float abs = MathF.Abs(stick);
            float rate;
            switch (type)
            {
                case RatesType.Actual: rate = Actual(stick, abs, rcRate, srate, expo); break;
                case RatesType.Raceflight: rate = Raceflight(stick, abs, rcRate, srate, expo); break;
                case RatesType.Kiss: rate = Kiss(stick, abs, rcRate, srate, expo); break;
                case RatesType.Quick: rate = Quick(stick, abs, rcRate, srate, expo); break;
                default: rate = Betaflight(stick, abs, rcRate, srate, expo); break;
            }
            return Math.Clamp(rate, -SetpointRateLimit, SetpointRateLimit);
        }

        public static float Actual(float x, float abs, float rcRate, float srate, float expo)
        {
            float e = expo / 100f;
            float expof = abs * (Pow5(x) * e + x * (1f - e));
            float center = rcRate * 10f;
            float stickMovement = MathF.Max(0f, srate * 10f - center);
            return x * center + stickMovement * expof;
        }

        public static float Betaflight(float x, float abs, float rcRate, float srate, float expo)
        {
            if (expo != 0f)
            {
                float e = expo / 100f;
                x = x * abs * abs * abs * e + x * (1f - e);
            }
            float rc = rcRate / 100f;
            if (rc > 2f) rc += 14.54f * (rc - 2f);
            float angleRate = 200f * rc * x;
            if (srate != 0f)
            {
                float factor = 1f / Math.Clamp(1f - abs * (srate / 100f), 0.01f, 1f);
                angleRate *= factor;
            }
            return angleRate;
        }

        /// <summary>rcRate = "Rate" / 10 deg/s, srate = "Acro+" in %, expo in %.</summary>
        public static float Raceflight(float x, float abs, float rcRate, float srate, float expo)
        {
            x = (1f + 0.01f * expo * (x * x - 1f)) * x;
            float angleRate = 10f * rcRate * x;
            return angleRate * (1f + abs * srate * 0.01f);
        }

        /// <summary>rcRate = "RC Rate" * 100, srate = "Rate" * 100, expo = "RC Curve" * 100.</summary>
        public static float Kiss(float x, float abs, float rcRate, float srate, float expo)
        {
            float curve = expo / 100f;
            float useRates = 1f / Math.Clamp(1f - abs * (srate / 100f), 0.01f, 1f);
            float cmd = (x * x * x * curve + x * (1f - curve)) * (rcRate / 1000f);
            return 2000f * useRates * cmd;
        }

        /// <summary>rcRate = "RC Rate" * 100 (1.00 = 200 deg/s centre), srate = "Max Rate" / 10 deg/s. quick_rates_rc_expo OFF.</summary>
        public static float Quick(float x, float abs, float rcRate, float srate, float expo)
        {
            float rc = rcRate * 2f;
            if (rc <= 0f) return 0f;
            float maxDps = MathF.Max(srate * 10f, rc);
            float e = expo / 100f;
            float superFactorConfig = (maxDps / rc - 1f) / (maxDps / rc);
            float curve = abs * abs * abs * e + abs * (1f - e);
            float superFactor = 1f / Math.Clamp(1f - curve * superFactorConfig, 0.01f, 1f);
            return x * rc * superFactor;
        }

        /// <summary>Betaflight throttle curve (thr_mid / thr_expo). Input and output 0..1.</summary>
        public static float Throttle(RateSpec r, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            float mid = r.thrMid / 100f;
            float expo = r.thrExpo / 100f;
            float range = t > mid ? 1f - mid : mid;
            if (range <= 0f) return t;
            float tmp = (t - mid) / range;
            float curved = tmp * (1f - expo + expo * tmp * tmp);
            return Math.Clamp(mid + curved * range, 0f, 1f);
        }

        // ---------------- field limits and conversion between types ----------------

        /// <summary>Allowed CLI values of the three fields of a rates type (as the Configurator limits them).</summary>
        public static void Limits(RatesType type, out float rcMin, out float rcMax, out float srateMin, out float srateMax, out float expoMax)
        {
            expoMax = 100f;
            switch (type)
            {
                case RatesType.Actual: rcMin = 1; rcMax = 100; srateMin = 1; srateMax = 199; break;
                case RatesType.Raceflight: rcMin = 1; rcMax = 200; srateMin = 0; srateMax = 255; break;
                case RatesType.Kiss: rcMin = 1; rcMax = 255; srateMin = 0; srateMax = 99; break;
                case RatesType.Quick: rcMin = 1; rcMax = 255; srateMin = 1; srateMax = 199; break;
                default: rcMin = 1; rcMax = 255; srateMin = 0; srateMax = 100; break;
            }
        }

        const float CenterStick = 0.01f;

        /// <summary>Slope of the curve around the stick centre, deg/s per full stick ("center sensitivity").</summary>
        public static float CenterSensitivity(RateSpec r, int axis) => Apply(r, axis, CenterStick) / CenterStick;

        /// <summary>
        /// Switches the rates type and keeps the feel: for every axis the new three values are fitted numerically so that
        /// centre sensitivity and max rate match and the curve in between is as close as the new type allows.
        /// </summary>
        public static void Convert(RateSpec r, RatesType to)
        {
            if (r.type == to) return;
            for (int a = 0; a < 3; a++)
            {
                Fit(r.type, r.rcRate[a], r.srate[a], r.expo[a], to, out float rc, out float sr, out float ex);
                r.rcRate[a] = rc; r.srate[a] = sr; r.expo[a] = ex;
            }
            r.type = to;
        }

        public static void Fit(RatesType from, float rcRate, float srate, float expo, RatesType to,
            out float outRc, out float outSrate, out float outExpo)
        {
            const int N = 10;
            var target = new float[N + 1];
            for (int k = 1; k <= N; k++) target[k] = Apply(from, rcRate, srate, expo, k / (float)N);
            float center = Apply(from, rcRate, srate, expo, CenterStick) / CenterStick;
            float max = target[N];
            Limits(to, out float rcMin, out float rcMax, out float sMin, out float sMax, out float eMax);
            if (to == RatesType.Betaflight) rcMax = 200f; // above 2.00 the Betaflight rc rate jumps, not useful for a fit

            float best = float.MaxValue;
            outRc = rcMin; outSrate = sMin; outExpo = 0f;
            for (int e = 0; e <= (int)eMax; e++)
            for (int rc = (int)rcMin; rc <= (int)rcMax; rc++)
            {
                // the second value follows from the max rate (rising with it for every type)
                float sr = Search(sMin, sMax, max, v => Apply(to, rc, v, e, 1f));

                float err = 0f;
                for (int k = 1; k < N; k++)
                {
                    float d = (Apply(to, rc, sr, e, k / (float)N) - target[k]) / MathF.Max(max, 1f);
                    err += d * d;
                }
                // centre and max rate count more than the shape in between
                float c = (Apply(to, rc, sr, e, CenterStick) / CenterStick - center) / MathF.Max(center, 1f);
                float m = (Apply(to, rc, sr, e, 1f) - max) / MathF.Max(max, 1f);
                err += CenterWeight * c * c + 400f * m * m;
                // prefer less expo unless more really helps
                if (err < best - 1e-6f) { best = err; outRc = rc; outSrate = sr; outExpo = e; }
            }
        }

        const float CenterWeight = 3f;

        /// <summary>Whole number in [lo, hi] where the rising function f comes closest to the goal.</summary>
        static float Search(float lo, float hi, float goal, Func<float, float> f)
        {
            int a = (int)lo, b = (int)hi;
            while (b - a > 1)
            {
                int m = (a + b) / 2;
                if (f(m) < goal) a = m; else b = m;
            }
            return MathF.Abs(f(a) - goal) <= MathF.Abs(f(b) - goal) ? a : b;
        }

        static float Pow5(float x) { float x2 = x * x; return x2 * x2 * x; }
    }
}
