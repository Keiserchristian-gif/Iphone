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
            Apply(r.type, r.rcRate[axis], r.srate[axis], r.expo[axis], stick, r.quickRcExpo);

        public static float Apply(RatesType type, float rcRate, float srate, float expo, float stick, bool quickRcExpo = false)
        {
            stick = Math.Clamp(stick, -1f, 1f);
            float abs = MathF.Abs(stick);
            float rate;
            switch (type)
            {
                case RatesType.Actual: rate = Actual(stick, abs, rcRate, srate, expo); break;
                case RatesType.Raceflight: rate = Raceflight(stick, abs, rcRate, srate, expo); break;
                case RatesType.Kiss: rate = Kiss(stick, abs, rcRate, srate, expo); break;
                case RatesType.Quick: rate = Quick(stick, abs, rcRate, srate, expo, quickRcExpo); break;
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

        /// <summary>rcRate = "RC Rate" * 100 (1.00 = 200 deg/s centre), srate = "Max Rate" / 10 deg/s.</summary>
        public static float Quick(float x, float abs, float rcRate, float srate, float expo, bool rcExpo = false)
        {
            float rc = rcRate * 2f;
            if (rc <= 0f) return 0f;
            float maxDps = MathF.Max(srate * 10f, rc);
            float e = expo / 100f;
            float superFactorConfig = (maxDps / rc - 1f) / (maxDps / rc);
            if (rcExpo)
            {
                float c = x * x * x * e + x * (1f - e);
                return c * rc / Math.Clamp(1f - abs * superFactorConfig, 0.01f, 1f);
            }
            float curve = abs * abs * abs * e + abs * (1f - e);
            float superFactor = 1f / Math.Clamp(1f - curve * superFactorConfig, 0.01f, 1f);
            return x * rc * superFactor;
        }

        /// <summary>
        /// Betaflight 2025.12 throttle curve exactly as the flight controller flies it (rc.c): initRcProcessing
        /// samples two quadratic Bezier segments, (0,0) → (thr_mid, thr_hover) → (1,1), at 12 evenly spaced stick
        /// positions, and rcLookupThrottle interpolates linearly between those 12 points. thr_expo pulls the inner
        /// control points to the height of the hover point, so the curve gets flatter there. Input and output 0..1.
        /// Because of the 12-point table the curve meets (thr_mid, thr_hover) exactly only when thr_mid is a
        /// multiple of 1/11; in between Betaflight itself is off by up to about 3 % output.
        /// </summary>
        public static float Throttle(RateSpec r, float x)
        {
            float scaled = Math.Clamp(x, 0f, 1f) * (ThrottleLookupLength - 1);
            int index = Math.Min((int)scaled, ThrottleLookupLength - 2);
            float y0 = ThrottleLookupPoint(r, index), y1 = ThrottleLookupPoint(r, index + 1);
            return y0 + (scaled - index) * (y1 - y0);
        }

        /// <summary>Betaflight THROTTLE_LOOKUP_LENGTH.</summary>
        public const int ThrottleLookupLength = 12;

        /// <summary>Entry i of Betaflight's lookupThrottleRC table.</summary>
        public static float ThrottleLookupPoint(RateSpec r, int i) =>
            ThrottleBezier(r, (float)i / (ThrottleLookupLength - 1));

        /// <summary>The smooth Bezier curve the table samples (also what the Configurator draws).</summary>
        public static float ThrottleBezier(RateSpec r, float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            float mid = Math.Clamp(r.thrMid / 100f, 0f, 1f);
            float hover = Math.Clamp(r.thrHover / 100f, 0f, 1f);
            float expo = Math.Clamp(r.thrExpo / 100f, 0f, 1f);
            float cp1x = mid * 0.5f, cp1y = hover * 0.5f * (1f + expo);
            float cp2x = (1f + mid) * 0.5f, cp2y = 1f + (hover - 1f) * 0.5f * (1f + expo);
            return x <= mid
                ? QuadraticBezier(x, 0f, cp1x, mid, 0f, cp1y, hover)
                : QuadraticBezier(x, mid, cp2x, 1f, hover, cp2y, 1f);
        }

        /// <summary>Betaflight rc.c quadraticBezier: solves Bezier_x(t) = x for t, returns Bezier_y(t).</summary>
        static float QuadraticBezier(float x, float p0x, float p1x, float p2x, float p0y, float p1y, float p2y)
        {
            float a = p0x - 2f * p1x + p2x;
            float b = 2f * p1x - 2f * p0x;
            float c = p0x - x;
            float t = 0f;
            if (MathF.Abs(a) < 1e-6f)
            {
                if (MathF.Abs(b) > 1e-6f) t = -c / b;
            }
            else
            {
                float disc = b * b - 4f * a * c;
                if (disc >= 0f)
                {
                    float sq = MathF.Sqrt(disc);
                    float t1 = (-b + sq) / (2f * a), t2 = (-b - sq) / (2f * a);
                    t = t1 >= 0f && t1 <= 1f ? t1 : t2;
                }
            }
            t = Math.Clamp(t, 0f, 1f);
            return (1f - t) * (1f - t) * p0y + 2f * (1f - t) * t * p1y + t * t * p2y;
        }

        /// <summary>Betaflight throttle_limit_type / throttle_limit_percent (mixer.c applyThrottleLimit).</summary>
        public static float ThrottleLimit(RateSpec r, float throttle)
        {
            if (r.throttleLimitPercent >= 100f) return throttle;
            float f = Math.Clamp(r.throttleLimitPercent, 25f, 100f) / 100f;
            switch (r.throttleLimitType)
            {
                case ThrottleLimitType.Scale: return throttle * f;
                case ThrottleLimitType.Clip: return MathF.Min(throttle, f);
                default: return throttle;
            }
        }

        /// <summary>Throttle stick 0..1 to throttle 0..1 before idle: curve, then limit.</summary>
        public static float ThrottleOut(RateSpec r, float stick) => ThrottleLimit(r, Throttle(r, stick));

        /// <summary>Stick position (0..1) that gives this throttle output, or 1 if the curve never reaches it.</summary>
        public static float ThrottleStickFor(RateSpec r, float output)
        {
            float a = 0f, b = 1f;
            if (ThrottleOut(r, 1f) < output) return 1f;
            for (int k = 0; k < 40; k++) { float t = 0.5f * (a + b); if (ThrottleOut(r, t) < output) a = t; else b = t; }
            return 0.5f * (a + b);
        }

        /// <summary>
        /// Sets the throttle curve so the drone hovers at this stick position (0..1): thr_mid = stick, and thr_hover is
        /// solved so the curve output at the stick equals hoverOutput (the throttle the drone needs to hover, 0..1).
        /// Solving instead of copying makes up for Betaflight's 12-point lookup table and the throttle limit.
        /// Expo is kept. Returns false when the output cannot be reached at that stick (e.g. a low throttle limit).
        /// </summary>
        public static bool SetHoverStick(RateSpec r, float stick, float hoverOutput)
        {
            stick = Math.Clamp(stick, 0.05f, 0.95f);
            r.thrMid = MathF.Round(stick * 100f, 2);
            float lo = 0f, hi = 100f;
            for (int k = 0; k < 40; k++)
            {
                r.thrHover = 0.5f * (lo + hi);
                if (ThrottleOut(r, stick) < hoverOutput) lo = r.thrHover; else hi = r.thrHover;
            }
            r.thrHover = MathF.Round(0.5f * (lo + hi), 2);
            return MathF.Abs(ThrottleOut(r, stick) - hoverOutput) < 0.01f;
        }

        /// <summary>The values the Betaflight Configurator sets when the rates type is changed (same for all axes).</summary>
        public static void Defaults(RatesType type, out float rcRate, out float srate, out float expo)
        {
            switch (type)
            {
                case RatesType.Raceflight: rcRate = 37; srate = 80; expo = 50; break;
                case RatesType.Actual: rcRate = 7; srate = 67; expo = 0; break;
                case RatesType.Quick: rcRate = 100; srate = 67; expo = 0; break;
                default: rcRate = 100; srate = 70; expo = 0; break;   // Betaflight, KISS
            }
        }

        /// <summary>Changes the rates type the way the Configurator does: every axis gets the defaults of the new type.</summary>
        public static void SetTypeWithDefaults(RateSpec r, RatesType to)
        {
            Defaults(to, out float rc, out float sr, out float ex);
            for (int a = 0; a < 3; a++) { r.rcRate[a] = rc; r.srate[a] = sr; r.expo[a] = ex; }
            r.type = to;
        }

        // ---------------- field limits and conversion between types ----------------

        /// <summary>Allowed CLI values of the three fields of a rates type (as the Configurator limits them).</summary>
        /// <summary>Allowed CLI values of the three fields of a rates type (the input limits of the Configurator).</summary>
        public static void Limits(RatesType type, out float rcMin, out float rcMax, out float srateMin, out float srateMax, out float expoMax)
        {
            expoMax = 100f;
            switch (type)
            {
                case RatesType.Actual: rcMin = 1; rcMax = 200; srateMin = 1; srateMax = 200; break;
                case RatesType.Raceflight: rcMin = 1; rcMax = 200; srateMin = 0; srateMax = 255; break;
                case RatesType.Kiss: rcMin = 1; rcMax = 255; srateMin = 0; srateMax = 99; break;
                case RatesType.Quick: rcMin = 1; rcMax = 255; srateMin = 1; srateMax = 200; break;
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
