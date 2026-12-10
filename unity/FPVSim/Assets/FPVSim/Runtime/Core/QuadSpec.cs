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

    public enum RatesType { Betaflight, Actual }

    [Serializable]
    public class RateSpec
    {
        public RatesType type = RatesType.Actual;
        // index 0 roll, 1 pitch, 2 yaw. Values exactly as in the Betaflight CLI.
        public float[] rcRate = { 7, 7, 7 };     // Actual: center sensitivity /10 deg/s ; Betaflight: rc_rate (100 = 1.0)
        public float[] srate = { 67, 67, 67 };   // Actual: max rate /10 deg/s ; Betaflight: super rate (70 = 0.70)
        public float[] expo = { 0, 0, 0 };
        public float thrMid = 50;
        public float thrExpo = 0;
        public object ShallowCopy() => MemberwiseClone();
    }

    [Serializable]
    public class PidSpec
    {
        // Betaflight CLI values, index 0 roll, 1 pitch, 2 yaw.
        public float[] p = { 45, 47, 45 };
        public float[] i = { 80, 84, 80 };
        public float[] d = { 40, 46, 0 };
        public float[] f = { 120, 125, 120 };
        public float angleStrength = 50;   // angle_p
        public float angleLimit = 60;      // deg
        public float tpaRate = 65;         // %
        public float tpaBreakpoint = 1350; // us
        public float idle = 5.5f;          // dshot_idle_value in %
        public float gyroLpfHz = 150f;
        public float dtermLpfHz = 90f;
        public float rcSmoothingHz = 40f;
        public object ShallowCopy() => MemberwiseClone();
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
