using System;

namespace FPVSim.Core
{
    /// <summary>
    /// Betaflight 4.5 "simplified tuning" (the PID sliders of the Configurator): the PID table computed from the
    /// slider values, same arithmetic as calculateNewPidValues() in simplified_tuning.c.
    /// </summary>
    public static class SimplifiedTuning
    {
        // Betaflight 4.5 defaults the sliders scale (PID_ROLL_DEFAULT etc. and D_MIN_DEFAULT)
        static readonly float[] DefP = { 45, 47, 45 };
        static readonly float[] DefI = { 80, 84, 80 };
        static readonly float[] DefD = { 40, 46, 0 };
        static readonly float[] DefDMin = { 30, 34, 0 };
        static readonly float[] DefF = { 120, 125, 120 };
        const float PidGainMax = 250f, FGainMax = 1000f;

        /// <summary>Writes p, i, d (D Max), dMin and f for the axes the slider mode covers. Does nothing with mode Off.</summary>
        public static void Apply(PidSpec pid)
        {
            if (pid == null || pid.simplifiedMode == SimplifiedPidsMode.Off) return;
            if (pid.dMin == null || pid.dMin.Length != 3) pid.dMin = new float[3];

            float master = pid.simplifiedMaster / 100f;
            float piGain = pid.simplifiedPiGain / 100f;
            float dGain = pid.simplifiedDGain / 100f;
            float ffGain = pid.simplifiedFeedforwardGain / 100f;
            float iGain = pid.simplifiedIGain / 100f;

            for (int axis = 0; axis <= (int)pid.simplifiedMode && axis < 3; axis++)
            {
                float pitchDGain = axis == 1 ? pid.simplifiedPitchDGain / 100f : 1f;
                float pitchPiGain = axis == 1 ? pid.simplifiedPitchPiGain / 100f : 1f;
                pid.p[axis] = Gain(DefP[axis] * master * piGain * pitchPiGain, PidGainMax);
                pid.i[axis] = Gain(DefI[axis] * master * piGain * iGain * pitchPiGain, PidGainMax);
                float dMaxRatio = DefDMin[axis] > 0f
                    ? 1f + (DefD[axis] - DefDMin[axis]) / DefDMin[axis] * (pid.simplifiedDMaxGain / 100f)
                    : 1f;
                pid.d[axis] = Gain(DefDMin[axis] * master * dGain * pitchDGain * dMaxRatio, PidGainMax);
                pid.dMin[axis] = Gain(DefDMin[axis] * master * dGain * pitchDGain, PidGainMax);
                pid.f[axis] = Gain(DefF[axis] * master * pitchPiGain * ffGain, FGainMax);
            }
        }

        /// <summary>True when the table row of this axis comes from the sliders (and is read-only in the workshop).</summary>
        public static bool Covers(SimplifiedPidsMode mode, int axis) => mode != SimplifiedPidsMode.Off && axis <= (int)mode;

        // the firmware converts the float product to an integer by cutting off the fraction (constrain() takes ints);
        // the tiny offset keeps products that are whole numbers on paper (34 * 1.3529 = 46) from landing just below
        static float Gain(float v, float max) => Math.Clamp(MathF.Floor(v + 1e-3f), 0f, max);
    }
}
