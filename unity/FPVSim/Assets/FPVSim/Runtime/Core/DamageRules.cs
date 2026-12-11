using System;

namespace FPVSim.Core
{
    public enum DamageOutcome { None, OneProp, AllProps }

    /// <summary>What an impact does to the quad. Pure function, the game decides whether damage is on at all.</summary>
    public static class DamageRules
    {
        public const float MinSensitivity = 0.5f;
        public const float MaxSensitivity = 2f;
        public const float DefaultSensitivity = 1f;

        public static float ClampSensitivity(float s) =>
            float.IsNaN(s) ? DefaultSensitivity : Math.Max(MinSensitivity, Math.Min(MaxSensitivity, s));

        /// <summary>Impact speed (m/s) at which all props break. Higher sensitivity = lower threshold.</summary>
        public static float CrashThreshold(float crashSpeed, float sensitivity) => crashSpeed / ClampSensitivity(sensitivity);

        /// <summary>Damage off, unbreakable props or a soft hit: nothing happens. Above 60 % of the threshold one prop goes, above it all four.</summary>
        public static DamageOutcome Evaluate(bool damageEnabled, bool breakable, float impact, float crashSpeed, float sensitivity)
        {
            if (!damageEnabled || !breakable) return DamageOutcome.None;
            float limit = CrashThreshold(crashSpeed, sensitivity);
            if (impact > limit) return DamageOutcome.AllProps;
            if (impact > limit * 0.6f) return DamageOutcome.OneProp;
            return DamageOutcome.None;
        }
    }
}
