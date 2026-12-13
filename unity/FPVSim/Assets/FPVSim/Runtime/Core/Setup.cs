using System;

namespace FPVSim.Core
{
    /// <summary>
    /// The part of a drone the player can change in the workshop. Stored as JSON per drone;
    /// everything else (frame geometry, drag, camera mount) comes from the built-in preset.
    /// </summary>
    [Serializable]
    public class SetupData
    {
        public string baseId;
        public MotorSpec motor;
        public PropSpec prop;
        public BatterySpec battery;
        public RateSpec rates;
        public PidSpec pids;
        public float frameMass;      // kg without battery
        public float cameraTilt;     // deg
        public float cameraFov;      // deg
        public bool propsOut;
        /// <summary>craft_name read from a real flight controller; empty if none.</summary>
        public string craftName = "";
        /// <summary>OSD read from a real flight controller; no items means the game's own OSD.</summary>
        public OsdLayout osd = new OsdLayout();

        public static SetupData From(QuadSpec q) => new SetupData
        {
            baseId = q.id,
            motor = Copy(q.motor),
            prop = Copy(q.prop),
            battery = Copy(q.battery),
            rates = Copy(q.rates),
            pids = Copy(q.pids),
            frameMass = q.frame.massWithoutBattery,
            cameraTilt = q.frame.cameraTiltDeg,
            cameraFov = q.frame.cameraFovDeg,
            propsOut = q.propsOut,
        };

        /// <summary>
        /// For a save written before thr_hover existed: the curve then pivoted at (thr_mid, thr_mid), so HOVER
        /// becomes MID. MID itself is never changed.
        /// </summary>
        public void FillMissingThrHover()
        {
            if (rates != null) rates.thrHover = rates.thrMid;
        }

        /// <summary>Part names saved by older versions with maker names get their neutral names (values stay as saved).</summary>
        public void NeutralizePartNames()
        {
            if (motor != null) motor.name = PartsLibrary.NeutralName(motor.name);
            if (prop != null) prop.name = PartsLibrary.NeutralName(prop.name);
            if (battery != null) battery.name = PartsLibrary.NeutralName(battery.name);
        }

        public SetupData Clone()
        {
            var c = (SetupData)MemberwiseClone();
            c.motor = Copy(motor); c.prop = Copy(prop); c.battery = Copy(battery);
            c.rates = Copy(rates); c.pids = Copy(pids);
            c.osd = osd?.Clone();
            return c;
        }

        /// <summary>A fresh drone: the preset with this setup applied. Inertia scales with the all-up weight.</summary>
        public QuadSpec Build()
        {
            var q = Presets.ById(baseId);
            if (q == null) throw new ArgumentException("unknown drone " + baseId);
            float baseMass = q.TotalMass;
            q.motor = Copy(motor); q.prop = Copy(prop); q.battery = Copy(battery);
            q.rates = Copy(rates); q.pids = Copy(pids);
            q.frame.massWithoutBattery = Math.Clamp(frameMass, 0.005f, 3f);
            q.frame.cameraTiltDeg = Math.Clamp(cameraTilt, 0f, 70f);
            q.frame.cameraFovDeg = Math.Clamp(cameraFov, 60f, 160f);
            q.propsOut = propsOut;
            q.frame.inertia *= q.TotalMass / baseMass;
            return q;
        }

        // --- deep copies (the specs are plain data with a few arrays) ---
        public static MotorSpec Copy(MotorSpec s) => s == null ? null : (MotorSpec)s.ShallowCopy();
        public static PropSpec Copy(PropSpec s) => s == null ? null : (PropSpec)s.ShallowCopy();
        public static BatterySpec Copy(BatterySpec s) => s == null ? null : (BatterySpec)s.ShallowCopy();
        public static RateSpec Copy(RateSpec s)
        {
            if (s == null) return null;
            var c = (RateSpec)s.ShallowCopy();
            c.rcRate = (float[])s.rcRate.Clone(); c.srate = (float[])s.srate.Clone(); c.expo = (float[])s.expo.Clone();
            return c;
        }
        public static PidSpec Copy(PidSpec s)
        {
            if (s == null) return null;
            var c = (PidSpec)s.ShallowCopy();
            c.p = (float[])s.p.Clone(); c.i = (float[])s.i.Clone(); c.d = (float[])s.d.Clone(); c.f = (float[])s.f.Clone();
            if (s.dMin != null) c.dMin = (float[])s.dMin.Clone();
            return c;
        }
    }

    /// <summary>Quick figures shown in the workshop so changes can be judged before flying.</summary>
    public struct SetupStats
    {
        public float allUpWeightG, thrustToWeight, hoverThrottlePct, hoverOutputPct, maxRollRate, maxPitchRate, maxYawRate;

        public static SetupStats Of(QuadSpec q)
        {
            var d = new QuadDynamics(q);
            float weight = q.TotalMass * QuadDynamics.Gravity;
            return new SetupStats
            {
                allUpWeightG = q.TotalMass * 1000f,
                thrustToWeight = d.MaxThrustEstimate() / weight,
                hoverThrottlePct = 100f * HoverStick(q, d, weight),
                hoverOutputPct = 100f * HoverThrottle(q, d, weight),
                maxRollRate = Rates.Apply(q.rates, 0, 1f),
                maxPitchRate = Rates.Apply(q.rates, 1, 1f),
                maxYawRate = Rates.Apply(q.rates, 2, 1f),
            };
        }

        /// <summary>
        /// Throttle (0..1, after the curve, before idle) that holds a hover with a fresh battery. Set thr_mid and
        /// thr_hover to this value and the throttle expo flattens the curve around the hover point without moving it.
        /// </summary>
        public static float HoverThrottle(QuadSpec q) => HoverThrottle(q, new QuadDynamics(q), q.TotalMass * QuadDynamics.Gravity);

        static float HoverThrottle(QuadSpec q, QuadDynamics d, float weight)
        {
            float lo = 0f, hi = 1f;
            for (int k = 0; k < 30; k++) { float u = 0.5f * (lo + hi); if (d.SteadyThrust(u) < weight) lo = u; else hi = u; }
            float idle = q.pids.idle / 100f;
            return Math.Clamp((lo - idle) / (1f - idle), 0f, 1f);
        }

        /// <summary>Throttle stick position (0..1) that holds a hover: motor command, then idle and throttle curve undone.</summary>
        static float HoverStick(QuadSpec q, QuadDynamics d, float weight) => Rates.ThrottleStickFor(q.rates, HoverThrottle(q, d, weight));
    }
}
