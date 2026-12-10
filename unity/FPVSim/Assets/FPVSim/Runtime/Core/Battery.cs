using System;

namespace FPVSim.Core
{
    /// <summary>LiPo pack: open-circuit voltage from state of charge, sag from internal resistance.</summary>
    public sealed class Battery
    {
        static readonly float[] SocPoints = { 0f, 0.05f, 0.1f, 0.2f, 0.3f, 0.5f, 0.7f, 0.85f, 1f };
        static readonly float[] CellVolts = { 3.30f, 3.50f, 3.62f, 3.70f, 3.74f, 3.80f, 3.90f, 4.02f, 4.20f };

        readonly BatterySpec spec;
        public float UsedAh { get; private set; }
        public float Current { get; private set; }     // A drawn from pack
        public float Voltage { get; private set; }     // loaded pack voltage
        public float Soc => Math.Clamp(1f - UsedAh / spec.capacityAh, 0f, 1f);
        public float UsedMah => UsedAh * 1000f;
        public int Cells => spec.cells;

        public Battery(BatterySpec spec)
        {
            this.spec = spec;
            Reset();
        }

        public void Reset()
        {
            UsedAh = 0f;
            Current = 0f;
            Voltage = OpenCircuitVoltage();
        }

        public float OpenCircuitVoltage()
        {
            float soc = Soc;
            float v = CellVolts[CellVolts.Length - 1];
            for (int k = 1; k < SocPoints.Length; k++)
            {
                if (soc <= SocPoints[k])
                {
                    float t = (soc - SocPoints[k - 1]) / (SocPoints[k] - SocPoints[k - 1]);
                    v = CellVolts[k - 1] + (CellVolts[k] - CellVolts[k - 1]) * t;
                    break;
                }
            }
            if (spec.highVoltage) v += 0.15f * MathF.Pow(soc, 1.5f);
            return v * spec.cells;
        }

        /// <summary>Update with the current the ESCs pulled during the last step.</summary>
        public void Step(float current, float dt)
        {
            Current = MathF.Max(0f, current);
            UsedAh += Current * dt / 3600f;
            Voltage = MathF.Max(0f, OpenCircuitVoltage() - Current * spec.resistance);
        }
    }
}
