using System;

namespace FPVSim.Core
{
    /// <summary>First-order low-pass, same form as Betaflight's pt1Filter.</summary>
    public struct Pt1
    {
        public float State;

        public float Apply(float input, float cutoffHz, float dt)
        {
            if (cutoffHz <= 0f) { State = input; return input; }
            float rc = 1f / (2f * MathF.PI * cutoffHz);
            float k = dt / (rc + dt);
            State += k * (input - State);
            return State;
        }

        public void Reset(float value) => State = value;
    }

    /// <summary>Second-order (two cascaded PT1 with corrected cutoff), like Betaflight's pt2Filter.</summary>
    public struct Pt2
    {
        public float S1, S2;

        public float Apply(float input, float cutoffHz, float dt)
        {
            if (cutoffHz <= 0f) { S1 = S2 = input; return input; }
            float c = cutoffHz * 1.553774f; // 1/sqrt(2^(1/2)-1)
            float rc = 1f / (2f * MathF.PI * c);
            float k = dt / (rc + dt);
            S1 += k * (input - S1);
            S2 += k * (S1 - S2);
            return S2;
        }

        public void Reset(float value) { S1 = S2 = value; }
    }

    /// <summary>Cheap deterministic smooth noise in [-1,1] (value noise), for propwash and gyro noise.</summary>
    public sealed class SmoothNoise
    {
        readonly Random rng;
        float a, b, t;
        readonly float hz;

        public SmoothNoise(int seed, float hz)
        {
            rng = new Random(seed);
            this.hz = hz;
            a = Next(); b = Next();
        }

        float Next() => (float)(rng.NextDouble() * 2.0 - 1.0);

        public float Step(float dt)
        {
            t += dt * hz;
            while (t >= 1f) { t -= 1f; a = b; b = Next(); }
            float s = t * t * (3f - 2f * t);
            return a + (b - a) * s;
        }
    }
}
