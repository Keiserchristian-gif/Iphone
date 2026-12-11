using System.Numerics;

namespace FPVSim.Core
{
    /// <summary>
    /// Built-in drones. Physical values are estimates from public spec sheets and get refined
    /// against the owner's Blackbox logs (bidirectional DShot RPM). Names are for private use;
    /// before any public release they become generic ("75 mm 1S Whoop" etc.).
    /// </summary>
    public static class Presets
    {
        public static QuadSpec[] All() => new[] { Meteor75Pro(), Pavo20(), Nazgul5() };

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
            "pavo20" => "cinewhoop",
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
    }
}
