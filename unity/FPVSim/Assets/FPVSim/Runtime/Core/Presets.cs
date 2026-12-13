using System.Numerics;

namespace FPVSim.Core
{
    /// <summary>
    /// Built-in drones. Physical values are estimates from public spec sheets and get refined
    /// against the owner's Blackbox logs (bidirectional DShot RPM). Names are for private use;
    /// before any public release they become generic ("75 mm 1S Whoop" etc.). Era5 and Air65II carry no maker names at all.
    /// </summary>
    public static class Presets
    {
        // New drones are only ever appended: the saved drone index (PlayerPrefs "fpvsim.drone") and the order in the menu stay valid.
        public static QuadSpec[] All() => new[] { Meteor75Pro(), Pavo20(), Nazgul5(), Era5(), Air65II(), Era5Meps() };

        /// <summary>A fresh copy of a built-in drone, or null.</summary>
        public static QuadSpec ById(string id)
        {
            foreach (var q in All()) if (q.id == id) return q;
            return null;
        }

        /// <summary>Which parts from the library fit a drone: whoop (1S), cinewhoop (2-4S), five (4-6S).</summary>
        public static string ClassOf(string id) => id switch
        {
            "meteor75pro" => "whoop",
            "air65ii" => "whoop65",
            "pavo20" => "cinewhoop",
            "era5" => "era5",
            "era5meps" => "era5meps",
            _ => "five",
        };

        /// <summary>BETAFPV Meteor75 Pro: 1S whoop, 1102 22000KV, 40 mm props, ~47 g all-up.</summary>
        public static QuadSpec Meteor75Pro()
        {
            var q = new QuadSpec
            {
                id = "meteor75pro",
                displayName = "Meteor75 Pro (1S Whoop)",
            };
            q.frame = new FrameSpec
            {
                name = "75 mm whoop",
                massWithoutBattery = 0.0335f,
                motorOffsetX = 0.0265f,
                motorOffsetZ = 0.0265f,
                inertia = new Vector3(2.4e-5f, 4.2e-5f, 2.4e-5f),
                dragArea = new Vector3(0.0028f, 0.0060f, 0.0024f),
                rotorDrag = 6.0e-7f,
                cameraTiltDeg = 18f,
                cameraFovDeg = 110f,
                cameraForward = 0.0305f,
                cameraUp = 0.022f,
                propGuards = true,
                crashSpeed = 99f,
                bounciness = 0.45f,
                size = 0.095f,
                height = 0.035f,
            };
            q.motor = new MotorSpec
            {
                name = "1102 22000KV",
                kv = 22000f,
                resistance = 0.11f,
                noLoadCurrent = 0.35f,
                rotorInertia = 1.6e-8f,
                maxCurrent = 5.5f,
                mass = 0.0024f,
            };
            q.prop = new PropSpec
            {
                name = "40 mm 3-blade",
                diameter = 0.040f,
                pitch = 0.022f,
                ct = 0.17f,
                cp = 0.14f,
                ducted = true,
                breakable = false,
            };
            q.battery = new BatterySpec
            {
                name = "1S 550mAh HV",
                cells = 1,
                capacityAh = 0.55f,
                resistance = 0.055f,
                highVoltage = true,
                mass = 0.0135f,
            };
            q.rates = new RateSpec
            {
                type = RatesType.Actual,
                rcRate = new float[] { 7, 7, 7 },
                srate = new float[] { 67, 67, 67 },
                expo = new float[] { 0, 0, 0 },
                // thr_mid = thr_hover = the hover throttle of this drone, so throttle expo never moves the hover point
                thrMid = 29, thrHover = 29, thrExpo = 0,
            };
            q.pids = new PidSpec
            {
                p = new float[] { 80, 84, 80 },
                i = new float[] { 80, 84, 80 },
                d = new float[] { 50, 55, 0 },      // D Max
                dMin = new float[] { 38, 41, 0 },   // base D, about 3/4 of D Max
                f = new float[] { 100, 105, 100 },
                idle = 7f,
                gyroLpfHz = 200f,
                dtermLpfHz = 110f,
            };
            return q;
        }

        /// <summary>BETAFPV Pavo20: 2" ducted cinewhoop, 1103 11000KV, 3S, ~115 g all-up.</summary>
        public static QuadSpec Pavo20()
        {
            var q = new QuadSpec
            {
                id = "pavo20",
                displayName = "Pavo20 (2\" Cinewhoop)",
            };
            q.frame = new FrameSpec
            {
                name = "2\" ducted",
                massWithoutBattery = 0.074f,
                motorOffsetX = 0.034f,
                motorOffsetZ = 0.034f,
                inertia = new Vector3(1.1e-4f, 1.9e-4f, 1.0e-4f),
                dragArea = new Vector3(0.0065f, 0.0130f, 0.0060f),
                rotorDrag = 1.2e-6f,
                cameraTiltDeg = 10f,
                cameraFovDeg = 105f,
                cameraForward = 0.045f,
                cameraUp = 0.018f,
                propGuards = true,
                crashSpeed = 99f,
                bounciness = 0.3f,
                size = 0.12f,
                height = 0.045f,
            };
            q.motor = new MotorSpec
            {
                name = "1103 11000KV",
                kv = 11000f,
                resistance = 0.17f,
                noLoadCurrent = 0.4f,
                rotorInertia = 6.0e-8f,
                maxCurrent = 8.5f,
                mass = 0.0042f,
            };
            q.prop = new PropSpec
            {
                name = "51 mm 5-blade (ducted)",
                diameter = 0.051f,
                pitch = 0.030f,
                ct = 0.19f,
                cp = 0.16f,
                ducted = true,
                breakable = false,
            };
            q.battery = new BatterySpec
            {
                name = "3S 450mAh",
                cells = 3,
                capacityAh = 0.45f,
                resistance = 0.065f,
                highVoltage = false,
                mass = 0.040f,
            };
            q.rates = new RateSpec
            {
                type = RatesType.Actual,
                rcRate = new float[] { 7, 7, 7 },
                srate = new float[] { 55, 55, 50 },
                expo = new float[] { 0, 0, 0 },
                // thr_mid = thr_hover = the hover throttle of this drone, so throttle expo never moves the hover point
                thrMid = 17, thrHover = 17, thrExpo = 0,
            };
            q.pids = new PidSpec
            {
                p = new float[] { 60, 64, 60 },
                i = new float[] { 80, 84, 80 },
                d = new float[] { 45, 50, 0 },      // D Max
                dMin = new float[] { 34, 38, 0 },   // base D, about 3/4 of D Max
                f = new float[] { 110, 115, 110 },
                idle = 6f,
            };
            return q;
        }

        /// <summary>
        /// The owner's iFlight Nazgul 5" (Betaflight 4.5.2, BLITZ F722). Rates and PIDs from the
        /// owner's CLI backup of 2026-03-28 (profile 0, rateprofile 0). 6S 2207 1800KV assumed
        /// until the parts list arrives.
        /// </summary>
        public static QuadSpec Nazgul5()
        {
            var q = new QuadSpec
            {
                id = "nazgul5",
                displayName = "Nazgul 5\" (eigener Quad)",
            };
            q.frame = new FrameSpec(); // defaults are a 5" freestyle frame
            q.frame.cameraUp = 0.030f;  // lens between the plates (was 0.02, which let the tilted camera body hang under the frame)
            q.motor = new MotorSpec();
            q.prop = new PropSpec();
            q.battery = new BatterySpec();
            q.rates = new RateSpec
            {
                type = RatesType.Actual,
                rcRate = new float[] { 7, 7, 7 },
                srate = new float[] { 82, 82, 67 },
                expo = new float[] { 0, 0, 0 },
                // thr_mid = thr_hover = the hover throttle of this drone, so throttle expo never moves the hover point
                thrMid = 21, thrHover = 21, thrExpo = 30,
            };
            q.pids = new PidSpec
            {
                p = new float[] { 59, 62, 59 },
                i = new float[] { 85, 89, 85 },
                d = new float[] { 54, 62, 0 },      // d_roll / d_pitch: D Max
                dMin = new float[] { 48, 54, 0 },   // d_min_roll / d_min_pitch
                f = new float[] { 117, 122, 117 },
                // the slider positions of the backup; simplified_pids_mode is OFF there, so the table above counts
                simplifiedMode = SimplifiedPidsMode.Off,
                simplifiedMaster = 140,
                simplifiedPiGain = 95,
                simplifiedIGain = 80,
                simplifiedDGain = 115,
                simplifiedDMaxGain = 40,
                simplifiedFeedforwardGain = 70,
                idle = 5.5f,
            };
            return q;
        }

        /// <summary>
        /// "ERA 5": 5" freestyle quad of the stretched-X, carbon-and-nylon kind (225 mm wheelbase, 6 mm arms, nylon camera cage,
        /// battery on the top plate), 2306.5 1950KV motors, 6S 1300 mAh. Sources and which values are estimates:
        /// docs/drohnen/QUELLEN.md. Betaflight values are the 4.5 defaults (PIDs, rates 7/67/0); hover throttle is computed
        /// from the thrust model (ThrottleCurveTests/PresetTests keep it honest).
        /// </summary>
        public static QuadSpec Era5()
        {
            var q = new QuadSpec
            {
                id = "era5",
                displayName = "ERA 5 (5\" Freestyle)",
            };
            q.frame = new FrameSpec
            {
                name = "225 mm stretched X",
                massWithoutBattery = 0.42f,                 // estimate: frame ~125 g, 4 motors 135 g, stack ~38 g, camera unit ~38 g, props 16 g, rest ~65 g
                motorOffsetX = 0.0765f,                     // 225 mm wheelbase (listing), a little longer than wide
                motorOffsetZ = 0.0825f,
                inertia = new Vector3(2.4e-3f, 4.1e-3f, 1.95e-3f),
                dragArea = new Vector3(0.011f, 0.022f, 0.0085f),
                cameraTiltDeg = 25f,
                cameraFovDeg = 100f,
                cameraForward = 0.0615f,
                cameraUp = 0.010f,
                crashSpeed = 9f,
                size = 0.225f,
                height = 0.04f,
            };
            q.motor = new MotorSpec
            {
                name = "2306.5 1950KV",
                kv = 1950f,
                resistance = 0.031f,
                noLoadCurrent = 1.4f,
                rotorInertia = 4.8e-6f,
                maxCurrent = 52f,
                mass = 0.0337f,                              // 33.7 g incl. cable (retailer listing of a 2306.5 1960KV)
            };
            q.prop = new PropSpec
            {
                name = "5.1x4.3x2 (2-Blatt)",
                diameter = 0.1295f,
                pitch = 0.109f,
                ct = 0.105f,
                cp = 0.078f,
                ducted = false,
                breakable = true,
            };
            q.battery = new BatterySpec
            {
                name = "6S 1300mAh",
                cells = 6,
                capacityAh = 1.3f,
                resistance = 0.028f,
                highVoltage = false,
                mass = 0.21f,
            };
            q.rates = new RateSpec
            {
                type = RatesType.Actual,
                rcRate = new float[] { 7, 7, 7 },            // Betaflight 4.3+ defaults: centre 70 deg/s, max 670 deg/s, no expo
                srate = new float[] { 67, 67, 67 },
                expo = new float[] { 0, 0, 0 },
                thrMid = 22, thrHover = 22, thrExpo = 0,     // = computed hover throttle
            };
            q.pids = new PidSpec
            {
                p = new float[] { 45, 47, 45 },              // Betaflight 4.5 defaults
                i = new float[] { 80, 84, 80 },
                d = new float[] { 40, 46, 0 },
                dMin = new float[] { 30, 34, 0 },
                f = new float[] { 120, 125, 120 },
                simplifiedMode = SimplifiedPidsMode.Off,
                idle = 5.5f,
            };
            return q;
        }

        /// <summary>
        /// "Air65 II" (Freestyle version): 65 mm 1S brushless whoop with duct frame, 0702 25000KV motors, GF 1219S 3-blade props
        /// (31 mm), 17.8 g without battery (retailer and maker table), 1S 320 mAh HV pack of 8.2 g. Sources: docs/drohnen/QUELLEN.md.
        /// </summary>
        public static QuadSpec Air65II()
        {
            var q = new QuadSpec
            {
                id = "air65ii",
                displayName = "Air65 II (1S Whoop)",
            };
            q.frame = new FrameSpec
            {
                name = "65 mm whoop",
                massWithoutBattery = 0.0178f,
                motorOffsetX = 0.0230f,                     // 65 mm diagonal wheelbase
                motorOffsetZ = 0.0230f,
                inertia = new Vector3(1.0e-5f, 1.75e-5f, 1.0e-5f),
                dragArea = new Vector3(0.0022f, 0.0047f, 0.0019f),
                rotorDrag = 3.5e-7f,
                cameraTiltDeg = 20f,
                cameraFovDeg = 110f,
                cameraForward = 0.0153f,                    // at the lens of the Blender model (tools/drohnen/air65ii, docs/drohnen/AIR65_MODELL.md)
                cameraUp = 0.0268f,
                propGuards = true,
                crashSpeed = 99f,
                bounciness = 0.45f,
                size = 0.085f,
                height = 0.030f,
            };
            q.motor = new MotorSpec
            {
                name = "0702 25000KV",
                kv = 25000f,
                resistance = 0.34f,
                noLoadCurrent = 0.45f,
                rotorInertia = 6.0e-9f,
                maxCurrent = 4.5f,                           // ESC 12 A continuous, 18 A peak over four motors
                mass = 0.0019f,
            };
            q.prop = new PropSpec
            {
                name = "31 mm 3-blade",
                diameter = 0.031f,
                pitch = 0.020f,
                ct = 0.20f,
                cp = 0.16f,
                ducted = true,
                breakable = false,
            };
            q.battery = new BatterySpec
            {
                name = "1S 320mAh HV",
                cells = 1,
                capacityAh = 0.32f,
                resistance = 0.075f,
                highVoltage = true,
                mass = 0.0082f,
            };
            q.rates = new RateSpec
            {
                type = RatesType.Actual,
                rcRate = new float[] { 7, 7, 7 },
                srate = new float[] { 67, 67, 67 },
                expo = new float[] { 0, 0, 0 },
                thrMid = 33, thrHover = 33, thrExpo = 0,     // = computed hover throttle
            };
            q.pids = new PidSpec
            {
                p = new float[] { 80, 84, 80 },              // as the Meteor75 (same class); not read from the maker's firmware
                i = new float[] { 80, 84, 80 },
                d = new float[] { 50, 55, 0 },
                dMin = new float[] { 38, 41, 0 },
                f = new float[] { 100, 105, 100 },
                idle = 7f,
                gyroLpfHz = 200f,
                dtermLpfHz = 110f,
            };
            return q;
        }

        /// <summary>
        /// "ERA 5 O4 MEPS" (Arbeitsname des Nutzers): the owner's build on the 225 mm Compressed-X frame with 6 mm arms, four
        /// SZ2207 V2 1750KV motors, 5.1" three-blade props (SZ5145), O4 Air Unit Pro, 6S 1300 mAh. Own flight profile, not the era5 values:
        /// prop and motor are fitted to the maker's thrust table (25.2 V, 10..100 % throttle) with the simulator's own motor model
        /// (tools/drohnen/era5/physics_fit.py, docs/drohnen/ERA5_MODELL.md). Resistance and current limit are EFFECTIVE values of that
        /// fit (winding + ESC + leads); the datasheet says 71 mOhm phase resistance and 34.7 A peak. Mass, centre of mass and inertia come
        /// from the parts list of the Blender model (estimates marked there). Betaflight 4.5 defaults for PIDs and rates.
        /// Maker and product names are in this preset on purpose (owner's wish); they go before any public release.
        /// </summary>
        public static QuadSpec Era5Meps()
        {
            var q = new QuadSpec
            {
                id = "era5meps",
                displayName = "ERA 5 O4 MEPS (5\" Freestyle)",
            };
            q.frame = new FrameSpec
            {
                name = "225 mm Compressed X, 6-mm-Arme",
                massWithoutBattery = 0.381f,                 // parts list: frame ~128 g (estimate), motors 4 x 35 g, props 18 g, O4 Pro 32 g, stack ~20 g, rest
                motorOffsetX = 0.0770f,                      // motor centres of the Blender model: 224 mm diagonal (listing: 225 mm)
                motorOffsetZ = 0.0815f,
                inertia = new Vector3(1.91e-3f, 2.77e-3f, 1.34e-3f),   // pitch, yaw, roll from the parts list (physics_fit.py)
                dragArea = new Vector3(0.011f, 0.022f, 0.0085f),
                cameraTiltDeg = 25f,
                cameraFovDeg = 100f,
                cameraForward = 0.0748f,                     // at the lens of the Blender model
                cameraUp = 0.0208f,                         // lens 20.8 mm above the origin (export check: lens at z 22.5 mm, lowest point -8.3 mm, origin -0.2 h)
                crashSpeed = 9f,
                size = 0.225f,
                height = 0.05f,
            };
            q.motor = Era5MepsMotor1750();
            q.prop = new PropSpec
            {
                name = "SZ5145 5.1x4.5x3 (rauchschwarz)",
                diameter = 0.1295f,
                pitch = 0.1143f,
                ct = 0.1829f,                                // fitted to the maker's thrust table (thrust, rpm, current)
                cp = 0.1025f,
                ducted = false,
                breakable = true,
            };
            q.battery = new BatterySpec
            {
                name = "6S 1300mAh",
                cells = 6,
                capacityAh = 1.3f,
                resistance = 0.028f,
                highVoltage = false,
                mass = 0.21f,
            };
            q.rates = new RateSpec
            {
                type = RatesType.Actual,
                rcRate = new float[] { 7, 7, 7 },            // Betaflight 4.3+ defaults: centre 70 deg/s, max 670 deg/s, no expo
                srate = new float[] { 67, 67, 67 },
                expo = new float[] { 0, 0, 0 },
                thrMid = 19, thrHover = 19, thrExpo = 0,     // = computed hover throttle
            };
            q.pids = new PidSpec
            {
                p = new float[] { 45, 47, 45 },              // Betaflight 4.5 defaults
                i = new float[] { 80, 84, 80 },
                d = new float[] { 40, 46, 0 },
                dMin = new float[] { 30, 34, 0 },
                f = new float[] { 120, 125, 120 },
                simplifiedMode = SimplifiedPidsMode.Off,
                idle = 5.5f,
            };
            return q;
        }

        /// <summary>SZ2207 V2 1750KV with the effective values of the thrust-table fit (6S, 5.1" three-blade).</summary>
        public static MotorSpec Era5MepsMotor1750() => new MotorSpec
        {
            name = "SZ2207 V2 1750KV",
            kv = 1750f,
            resistance = 0.1655f,                            // effective (datasheet: 71 mOhm)
            noLoadCurrent = 1.35f,                           // fitted (datasheet: 1.3 A at 10 V)
            rotorInertia = 5.7e-6f,                          // bell 13.5 g + prop, estimate
            maxCurrent = 35.4f,                              // fitted (datasheet peak: 34.7 A)
            mass = 0.035f,                                   // 35 g incl. 160 mm leads (maker, V2)
        };

        /// <summary>SZ2207 V2 1950KV, own fit to its own thrust table with the same prop (workshop motor variant).</summary>
        public static MotorSpec Era5MepsMotor1950() => new MotorSpec
        {
            name = "SZ2207 V2 1950KV",
            kv = 1950f,
            resistance = 0.1107f,                            // effective (datasheet: 64 mOhm)
            noLoadCurrent = 2.0f,                            // fitted (datasheet: 1.5 A at 10 V)
            rotorInertia = 5.7e-6f,
            maxCurrent = 41.9f,                              // fitted (datasheet peak: 41.7 A)
            mass = 0.035f,
        };
    }
}
