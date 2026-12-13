using System.Collections.Generic;

namespace FPVSim.Core
{
    /// <summary>
    /// Parts the workshop offers per drone class. Values are estimates from public spec sheets
    /// (same method as the presets); the presets' own parts come first so "Werkseinstellung" is always listed.
    /// </summary>
    public static class PartsLibrary
    {
        /// <summary>
        /// Part names of older versions that carried maker or product names, and their neutral names now. Saved setups
        /// (SetupStore) keep every value and only get the new name when loaded.
        /// </summary>
        static readonly Dictionary<string, string> Renamed = new Dictionary<string, string>
        {
            { "SZ2207 V2 1750KV", "2207 1750KV" },
            { "SZ2207 V2 1950KV", "2207 1950KV" },
            { "SZ5145 5.1x4.5x3 (rauchschwarz)", "5.1x4.5x3 (rauchschwarz)" },
            { "SZ4942 4.9x4.2x3", "4.9x4.2x3" },
        };

        /// <summary>The neutral name of a part (unchanged if it never had a maker name).</summary>
        public static string NeutralName(string name) => name != null && Renamed.TryGetValue(name, out var n) ? n : name;

        public static List<MotorSpec> Motors(string cls)
        {
            var l = new List<MotorSpec>();
            switch (cls)
            {
                case "whoop":
                    l.Add(Presets.Meteor75Pro().motor);
                    l.Add(new MotorSpec { name = "0802 19000KV", kv = 19000f, resistance = 0.16f, noLoadCurrent = 0.3f, rotorInertia = 1.3e-8f, maxCurrent = 4.5f, mass = 0.0021f });
                    l.Add(new MotorSpec { name = "1102 18000KV", kv = 18000f, resistance = 0.13f, noLoadCurrent = 0.3f, rotorInertia = 1.6e-8f, maxCurrent = 5.0f, mass = 0.0024f });
                    break;
                case "whoop65":
                    l.Add(Presets.Air65II().motor);
                    l.Add(new MotorSpec { name = "0702 30000KV", kv = 30000f, resistance = 0.30f, noLoadCurrent = 0.5f, rotorInertia = 6.0e-9f, maxCurrent = 4.5f, mass = 0.0019f });
                    l.Add(new MotorSpec { name = "0702 36000KV", kv = 36000f, resistance = 0.26f, noLoadCurrent = 0.55f, rotorInertia = 6.0e-9f, maxCurrent = 4.5f, mass = 0.0019f });
                    break;
                case "era5":
                    l.Add(Presets.Era5().motor);
                    l.Add(new MotorSpec { name = "2306.5 1750KV", kv = 1750f, resistance = 0.034f, noLoadCurrent = 1.2f, rotorInertia = 4.8e-6f, maxCurrent = 48f, mass = 0.0337f });
                    l.Add(new MotorSpec { name = "2207 1800KV", kv = 1800f, resistance = 0.035f, noLoadCurrent = 1.2f, rotorInertia = 4.5e-6f, maxCurrent = 45f, mass = 0.033f });
                    l.Add(new MotorSpec { name = "2208 1500KV", kv = 1500f, resistance = 0.040f, noLoadCurrent = 1.1f, rotorInertia = 5.0e-6f, maxCurrent = 40f, mass = 0.039f });
                    break;
                case "era5meps":
                    l.Add(Presets.Era5MepsMotor1750());
                    l.Add(Presets.Era5MepsMotor1950());
                    l.Add(Presets.Era5().motor);
                    break;
                case "cinewhoop":
                    l.Add(Presets.Pavo20().motor);
                    l.Add(new MotorSpec { name = "1103 8000KV (4S)", kv = 8000f, resistance = 0.25f, noLoadCurrent = 0.3f, rotorInertia = 6.0e-8f, maxCurrent = 7.5f, mass = 0.0042f });
                    l.Add(new MotorSpec { name = "1104 9500KV", kv = 9500f, resistance = 0.15f, noLoadCurrent = 0.4f, rotorInertia = 7.0e-8f, maxCurrent = 9.5f, mass = 0.0050f });
                    break;
                default:
                    l.Add(new MotorSpec());
                    l.Add(new MotorSpec { name = "2207 1950KV", kv = 1950f, resistance = 0.033f, noLoadCurrent = 1.3f, rotorInertia = 4.5e-6f, maxCurrent = 47f, mass = 0.033f });
                    l.Add(new MotorSpec { name = "2207 2750KV (4S)", kv = 2750f, resistance = 0.024f, noLoadCurrent = 1.6f, rotorInertia = 4.5e-6f, maxCurrent = 50f, mass = 0.033f });
                    l.Add(new MotorSpec { name = "2306 2450KV (4S)", kv = 2450f, resistance = 0.026f, noLoadCurrent = 1.5f, rotorInertia = 4.2e-6f, maxCurrent = 48f, mass = 0.032f });
                    break;
            }
            return l;
        }

        public static List<PropSpec> Props(string cls)
        {
            var l = new List<PropSpec>();
            switch (cls)
            {
                case "whoop":
                    l.Add(Presets.Meteor75Pro().prop);
                    l.Add(new PropSpec { name = "40 mm 2-blade", diameter = 0.040f, pitch = 0.025f, ct = 0.13f, cp = 0.10f, ducted = true, breakable = false });
                    l.Add(new PropSpec { name = "40 mm 4-blade", diameter = 0.040f, pitch = 0.020f, ct = 0.19f, cp = 0.16f, ducted = true, breakable = false });
                    break;
                case "whoop65":
                    l.Add(Presets.Air65II().prop);
                    l.Add(new PropSpec { name = "31 mm 3-blade (flach)", diameter = 0.031f, pitch = 0.024f, ct = 0.17f, cp = 0.13f, ducted = true, breakable = false });
                    l.Add(new PropSpec { name = "31 mm 4-blade", diameter = 0.031f, pitch = 0.018f, ct = 0.23f, cp = 0.19f, ducted = true, breakable = false });
                    break;
                case "era5":
                    l.Add(Presets.Era5().prop);
                    l.Add(new PropSpec { name = "5.1x4.3x3", diameter = 0.13f, pitch = 0.109f, ct = 0.13f, cp = 0.10f });
                    l.Add(new PropSpec { name = "5.1x3.6x3 (weich)", diameter = 0.13f, pitch = 0.091f, ct = 0.12f, cp = 0.085f });
                    l.Add(new PropSpec { name = "5.1x5x3 (aggressiv)", diameter = 0.13f, pitch = 0.127f, ct = 0.14f, cp = 0.12f });
                    break;
                case "era5meps":
                    l.Add(Presets.Era5Meps().prop);
                    // SZ4942 (4.9x4.2x3): ct/cp from the maker's full-throttle point with the 1750KV (1480 g, 31480 rpm, 33.3 A)
                    l.Add(new PropSpec { name = "4.9x4.2x3", diameter = 0.1245f, pitch = 0.1067f, ct = 0.179f, cp = 0.109f });
                    l.Add(new PropSpec { name = "5.1x4.3x3", diameter = 0.13f, pitch = 0.109f, ct = 0.13f, cp = 0.10f });
                    break;
                case "cinewhoop":
                    l.Add(Presets.Pavo20().prop);
                    l.Add(new PropSpec { name = "51 mm 4-blade (ducted)", diameter = 0.051f, pitch = 0.032f, ct = 0.17f, cp = 0.14f, ducted = true, breakable = false });
                    l.Add(new PropSpec { name = "51 mm 3-blade (ducted)", diameter = 0.051f, pitch = 0.034f, ct = 0.15f, cp = 0.12f, ducted = true, breakable = false });
                    break;
                default:
                    l.Add(new PropSpec());
                    l.Add(new PropSpec { name = "5.1x3.6x3 (weich)", diameter = 0.13f, pitch = 0.091f, ct = 0.12f, cp = 0.085f });
                    l.Add(new PropSpec { name = "5.1x5x3 (aggressiv)", diameter = 0.13f, pitch = 0.127f, ct = 0.14f, cp = 0.12f });
                    l.Add(new PropSpec { name = "5x4.5x2 (2-Blatt)", diameter = 0.127f, pitch = 0.114f, ct = 0.10f, cp = 0.075f });
                    break;
            }
            return l;
        }

        public static List<BatterySpec> Batteries(string cls)
        {
            var l = new List<BatterySpec>();
            switch (cls)
            {
                case "whoop":
                    l.Add(Presets.Meteor75Pro().battery);
                    l.Add(new BatterySpec { name = "1S 450mAh HV", cells = 1, capacityAh = 0.45f, resistance = 0.06f, highVoltage = true, mass = 0.0115f });
                    l.Add(new BatterySpec { name = "1S 300mAh HV", cells = 1, capacityAh = 0.30f, resistance = 0.08f, highVoltage = true, mass = 0.0085f });
                    break;
                case "whoop65":
                    l.Add(Presets.Air65II().battery);
                    l.Add(new BatterySpec { name = "1S 280mAh HV", cells = 1, capacityAh = 0.28f, resistance = 0.08f, highVoltage = true, mass = 0.0068f });
                    l.Add(new BatterySpec { name = "1S 450mAh HV", cells = 1, capacityAh = 0.45f, resistance = 0.06f, highVoltage = true, mass = 0.0115f });
                    break;
                case "era5":
                    l.Add(Presets.Era5().battery);
                    l.Add(new BatterySpec { name = "6S 1500mAh", cells = 6, capacityAh = 1.5f, resistance = 0.026f, highVoltage = false, mass = 0.235f });
                    l.Add(new BatterySpec { name = "6S 1100mAh", cells = 6, capacityAh = 1.1f, resistance = 0.03f, highVoltage = false, mass = 0.18f });
                    l.Add(new BatterySpec { name = "4S 1500mAh", cells = 4, capacityAh = 1.5f, resistance = 0.022f, highVoltage = false, mass = 0.17f });
                    break;
                case "era5meps":
                    l.Add(Presets.Era5Meps().battery);
                    l.Add(new BatterySpec { name = "6S 1100mAh", cells = 6, capacityAh = 1.1f, resistance = 0.03f, highVoltage = false, mass = 0.18f });
                    l.Add(new BatterySpec { name = "6S 1500mAh", cells = 6, capacityAh = 1.5f, resistance = 0.026f, highVoltage = false, mass = 0.235f });
                    break;
                case "cinewhoop":
                    l.Add(Presets.Pavo20().battery);
                    l.Add(new BatterySpec { name = "3S 550mAh", cells = 3, capacityAh = 0.55f, resistance = 0.06f, highVoltage = false, mass = 0.048f });
                    l.Add(new BatterySpec { name = "4S 450mAh", cells = 4, capacityAh = 0.45f, resistance = 0.085f, highVoltage = false, mass = 0.052f });
                    break;
                default:
                    l.Add(new BatterySpec());
                    l.Add(new BatterySpec { name = "6S 1300mAh", cells = 6, capacityAh = 1.3f, resistance = 0.028f, highVoltage = false, mass = 0.21f });
                    l.Add(new BatterySpec { name = "6S 850mAh", cells = 6, capacityAh = 0.85f, resistance = 0.036f, highVoltage = false, mass = 0.14f });
                    l.Add(new BatterySpec { name = "4S 1500mAh", cells = 4, capacityAh = 1.5f, resistance = 0.022f, highVoltage = false, mass = 0.17f });
                    break;
            }
            return l;
        }
    }
}
