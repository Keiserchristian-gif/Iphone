using System;

namespace FPVSim.Core
{
    /// <summary>Stick to rotation-rate curves, identical formulas to Betaflight 4.x (rc_rates.c).</summary>
    public static class Rates
    {
        /// <param name="stick">-1..1</param>
        /// <returns>deg/s</returns>
        public static float Apply(RateSpec r, int axis, float stick)
        {
            stick = Math.Clamp(stick, -1f, 1f);
            float abs = MathF.Abs(stick);
            float rate = r.type == RatesType.Actual
                ? Actual(stick, abs, r.rcRate[axis], r.srate[axis], r.expo[axis])
                : Betaflight(stick, abs, r.rcRate[axis], r.srate[axis], r.expo[axis]);
            return Math.Clamp(rate, -1998f, 1998f);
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

        static float Pow5(float x) { float x2 = x * x; return x2 * x2 * x; }
    }
}
