using System;
using System.Numerics;

namespace FPVSim.Core
{
    // All units SI unless noted. Body frame = Unity convention: x right, y up, z forward.

    [Serializable]
    public class MotorSpec
    {
        public string name = "2207 1800KV";
        public float kv = 1800f;            // rpm per volt
        public float resistance = 0.035f;   // phase resistance, ohm
        public float noLoadCurrent = 1.2f;  // A
        public float rotorInertia = 4.5e-6f;  // bell + prop, kg m^2
        public float maxCurrent = 45f;      // A (ESC/motor limit)
        public float mass = 0.033f;         // kg
        public object ShallowCopy() => MemberwiseClone();
    }

    [Serializable]
    public class PropSpec
    {
        public string name = "5.1x4.3x3";
        public float diameter = 0.13f;      // m
        public float pitch = 0.109f;        // m
        public float ct = 0.13f;            // static thrust coefficient  T = ct * rho * n^2 * D^4
        public float cp = 0.10f;            // static power coefficient   P = cp * rho * n^3 * D^5
        public bool ducted = false;
        public bool breakable = true;
        public object ShallowCopy() => MemberwiseClone();
    }

    [Serializable]
    public class BatterySpec
    {
        public string name = "6S 1100mAh";
        public int cells = 6;
        public float capacityAh = 1.1f;
        public float resistance = 0.03f;    // whole pack incl. wiring, ohm
        public bool highVoltage = false;    // LiHV (4.35 V/cell)
        public float mass = 0.18f;          // kg
        public object ShallowCopy() => MemberwiseClone();
    }

    [Serializable]
    public class FrameSpec
    {
        public string name = "5\" freestyle";
        public float massWithoutBattery = 0.47f;          // kg, incl. motors, props, camera
        public float motorOffsetX = 0.078f;               // m, half distance left/right motor
        public float motorOffsetZ = 0.078f;               // m, half distance front/rear motor
        public Vector3 inertia = new Vector3(2.4e-3f, 4.0e-3f, 2.0e-3f); // kg m^2 (x=pitch, y=yaw, z=roll) at all-up weight
        public Vector3 dragArea = new Vector3(0.011f, 0.022f, 0.009f);   // Cd*A per body axis, m^2 (x side, y top, z front)
        public float rotorDrag = 1.0e-5f;                 // horizontal drag per rad/s of rotor speed (blade flapping)
        public float cameraTiltDeg = 30f;
        public float cameraFovDeg = 100f;                 // horizontal-ish FOV used for the FPV camera
        public float cameraForward = 0.04f;
        public float cameraUp = 0.02f;
        public bool propGuards = false;
        public float crashSpeed = 9f;                     // m/s impact that breaks props (if breakable)
        public float bounciness = 0.15f;
        public float size = 0.22f;                        // m, motor-to-motor diagonal-ish, for collider
        public float height = 0.04f;
    }

    // Betaflight rates_type. Betaflight and Actual keep their old positions so saved setups stay valid.
    public enum RatesType { Betaflight, Actual, Raceflight, Kiss, Quick }

    [Serializable]
    public class RateSpec
    {
        public RatesType type = RatesType.Actual;
        // index 0 roll, 1 pitch, 2 yaw. Values exactly as in the Betaflight CLI (<axis>_rc_rate, <axis>_srate, <axis>_expo).
        // Betaflight: rc_rate 100 = 1.00, super rate 70 = 0.70      Raceflight: rate /10 deg/s, acro+ %, expo %
        // Kiss: rc rate 100 = 1.00, rate 70 = 0.70, rc curve        Actual: center sensitivity /10 deg/s, max rate /10 deg/s
        // Quick: rc rate 100 = 1.00 (= 200 deg/s centre), max rate /10 deg/s
        public float[] rcRate = { 7, 7, 7 };
        public float[] srate = { 67, 67, 67 };
        public float[] expo = { 0, 0, 0 };
        // throttle curve as in Betaflight 2025.12: the curve runs through (thr_mid, thr_hover); thr_expo flattens it there.
        // With thr_mid = thr_hover = the hover throttle, more expo never moves the hover point.
        public float thrMid = 50;
        public float thrHover = 50;
        public float thrExpo = 0;
        public ThrottleLimitType throttleLimitType = ThrottleLimitType.Off;
        public float throttleLimitPercent = 100;
        public bool quickRcExpo = false;   // quickrates_rc_expo
        public object ShallowCopy() => MemberwiseClone();
    }

    /// <summary>Betaflight throttle_limit_type.</summary>
    public enum ThrottleLimitType { Off = 0, Scale = 1, Clip = 2 }

    /// <summary>Betaflight simplified_pids_mode: which axes the tuning sliders write (same numbers as the firmware).</summary>
    public enum SimplifiedPidsMode { Off = 0, RP = 1, RPY = 2 }

    [Serializable]
    public class PidSpec
    {
        // Betaflight CLI values, index 0 roll, 1 pitch, 2 yaw. Defaults = Betaflight 4.5.
        public float[] p = { 45, 47, 45 };
        public float[] i = { 80, 84, 80 };
        public float[] d = { 40, 46, 0 };       // d_roll ...: "D Max" in the Configurator
        public float[] dMin = { 30, 34, 0 };    // d_min_roll ...: "Derivative" in the Configurator, the base D
        public float[] f = { 120, 125, 120 };
        public float dMaxGain = 37;        // d_max_gain
        public float dMaxAdvance = 20;     // d_max_advance
        public float angleStrength = 50;   // angle_p
        public float angleLimit = 60;      // deg
        public float tpaRate = 65;         // %
        public float tpaBreakpoint = 1350; // us
        public float idle = 5.5f;          // dshot_idle_value in %
        public float gyroLpfHz = 150f;
        public float dtermLpfHz = 90f;
        public float rcSmoothingHz = 40f;

        // Betaflight "simplified tuning" sliders (CLI simplified_*), 100 = 1.0. The flight controller only ever reads the
        // table above; with a mode other than Off the workshop fills the table from the sliders (SimplifiedTuning.Apply).
        // Off is the default here so setups saved before the sliders existed keep their table.
        public SimplifiedPidsMode simplifiedMode = SimplifiedPidsMode.Off; // simplified_pids_mode
        public float simplifiedMaster = 100;          // simplified_master_multiplier
        public float simplifiedPiGain = 100;          // simplified_pi_gain        (Tracking)
        public float simplifiedIGain = 100;           // simplified_i_gain         (Drift - Wackeln)
        public float simplifiedDGain = 100;           // simplified_d_gain         (Dämpfung)
        public float simplifiedDMaxGain = 100;        // simplified_dmax_gain      (Dynamische Dämpfung)
        public float simplifiedFeedforwardGain = 100; // simplified_feedforward_gain (Steuer-Reaktion)
        public float simplifiedPitchDGain = 100;      // simplified_pitch_d_gain   (Nick-Dämpfung)
        public float simplifiedPitchPiGain = 100;     // simplified_pitch_pi_gain  (Nick-Tracking)

        /// <summary>A copy that shares no arrays with this one.</summary>
        public object ShallowCopy()
        {
            var c = (PidSpec)MemberwiseClone();
            if (p != null) c.p = (float[])p.Clone();
            if (i != null) c.i = (float[])i.Clone();
            if (d != null) c.d = (float[])d.Clone();
            if (dMin != null) c.dMin = (float[])dMin.Clone();
            if (f != null) c.f = (float[])f.Clone();
            return c;
        }

        /// <summary>
        /// For a setup saved before d_min and the sliders existed: the saved D stays the D Max and the base D gets the
        /// same ratio to it as in the drone's factory setting (or 3/4 without one); the sliders get the drone's own positions.
        /// </summary>
        public void MigrateFromOldSave(PidSpec factory)
        {
            if (d != null && d.Length == 3)
            {
                dMin = new float[3];
                for (int a = 0; a < 3; a++)
                {
                    float ratio = 0.75f;
                    if (factory?.d != null && factory.dMin != null && factory.d[a] > 0f) ratio = factory.dMin[a] / factory.d[a];
                    if (a == 2 && factory == null) ratio = 0f;
                    dMin[a] = MathF.Round(d[a] * Math.Clamp(ratio, 0f, 1f));
                }
            }
            if (dMaxGain <= 0f) dMaxGain = 37;
            if (dMaxAdvance <= 0f) dMaxAdvance = 20;
            simplifiedMode = SimplifiedPidsMode.Off;
            // an old save had no sliders (JSON leaves the class defaults of 100 in place): show the drone's own
            // slider positions, e.g. the Nazgul's from its Betaflight backup; the PID table itself stays as saved
            var f = factory ?? new PidSpec();
            simplifiedMaster = f.simplifiedMaster;
            simplifiedPiGain = f.simplifiedPiGain;
            simplifiedIGain = f.simplifiedIGain;
            simplifiedDGain = f.simplifiedDGain;
            simplifiedDMaxGain = f.simplifiedDMaxGain;
            simplifiedFeedforwardGain = f.simplifiedFeedforwardGain;
            simplifiedPitchDGain = f.simplifiedPitchDGain;
            simplifiedPitchPiGain = f.simplifiedPitchPiGain;
        }
    }

    [Serializable]
    public class QuadSpec
    {
        public string id = "five_inch";
        public string displayName = "5\" Freestyle";
        public FrameSpec frame = new FrameSpec();
        public MotorSpec motor = new MotorSpec();
        public PropSpec prop = new PropSpec();
        public BatterySpec battery = new BatterySpec();
        public RateSpec rates = new RateSpec();
        public PidSpec pids = new PidSpec();
        public bool propsOut = false; // Betaflight "motor direction reversed"

        public float TotalMass => frame.massWithoutBattery + battery.mass;
    }
}
