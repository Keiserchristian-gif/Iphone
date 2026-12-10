using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FPVSim.Game
{
    [Serializable]
    public class AxisCal
    {
        public string path = "";
        public float min = -1f, max = 1f, center = 0f;
        public bool invert;
        public bool Valid => !string.IsNullOrEmpty(path);
    }

    [Serializable]
    public class SwitchCal
    {
        public string path = "";
        public float offValue, onValue = 1f;
        public bool Valid => !string.IsNullOrEmpty(path);
    }

    /// <summary>Per-device mapping, saved as JSON so every radio only needs calibrating once.</summary>
    [Serializable]
    public class RadioProfile
    {
        public string deviceKey = "";
        public string deviceName = "";
        public AxisCal throttle = new AxisCal(), roll = new AxisCal(), pitch = new AxisCal(), yaw = new AxisCal();
        public SwitchCal arm = new SwitchCal(), angleMode = new SwitchCal(), reset = new SwitchCal(), turtle = new SwitchCal();
        public float deadband = 0.01f;
    }

    /// <summary>
    /// Reads a radio (EdgeTX/OpenTX/ELRS in USB joystick mode), a gamepad, or the keyboard.
    /// Radios are generic HID joysticks: the calibration wizard learns which axis is what.
    /// </summary>
    public class RadioInput : MonoBehaviour
    {
        public InputDevice Device { get; private set; }
        public RadioProfile Profile { get; private set; }
        public bool UsingKeyboard => Device == null || Profile == null;

        public Sticks Sticks;
        public bool ArmSwitch;
        public bool AngleSwitch;
        public bool TurtleSwitch;      // flip over after crash
        public bool ResetPressed;      // edge, consumed by the sim
        bool lastResetSwitch;

        // keyboard fallback state
        float kbThrottle;
        bool kbArm, kbAngle, kbTurtle;

        public static string ProfileDir => Path.Combine(Application.persistentDataPath, "radios");

        public static string KeyOf(InputDevice d)
        {
            var desc = d.description;
            string raw = $"{desc.manufacturer}_{desc.product}_{d.layout}";
            foreach (char c in Path.GetInvalidFileNameChars()) raw = raw.Replace(c, '_');
            return raw.Replace(' ', '_');
        }

        public static List<InputDevice> CandidateDevices() =>
            InputSystem.devices.Where(d => d is Joystick || d is Gamepad).ToList();

        /// <summary>All real (non-synthetic) analog controls of a device, used for calibration.</summary>
        public static List<AxisControl> AxesOf(InputDevice d) =>
            d.allControls.OfType<AxisControl>()
                .Where(c => !(c is ButtonControl) && !c.synthetic && !(c.parent is DpadControl))
                .ToList();

        void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChange;
            PickDevice();
        }

        void OnDisable() => InputSystem.onDeviceChange -= OnDeviceChange;

        void OnDeviceChange(InputDevice d, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Removed ||
                change == InputDeviceChange.Reconnected || change == InputDeviceChange.Disconnected)
                PickDevice();
        }

        /// <summary>Prefer a calibrated device, then any joystick, then any gamepad.</summary>
        public void PickDevice()
        {
            var list = CandidateDevices();
            InputDevice best = null; RadioProfile bestProfile = null;
            foreach (var d in list)
            {
                var p = LoadProfile(d);
                if (p != null) { best = d; bestProfile = p; break; }
            }
            if (best == null) best = list.FirstOrDefault(d => d is Joystick) ?? list.FirstOrDefault();
            Device = best;
            Profile = bestProfile;
        }

        public void UseDevice(InputDevice d, RadioProfile p)
        {
            Device = d;
            Profile = p;
        }

        public static RadioProfile LoadProfile(InputDevice d)
        {
            string file = Path.Combine(ProfileDir, KeyOf(d) + ".json");
            if (!File.Exists(file)) return null;
            try { return JsonUtility.FromJson<RadioProfile>(File.ReadAllText(file)); }
            catch (Exception e) { Debug.LogWarning($"Radio profile unreadable: {e.Message}"); return null; }
        }

        public static void SaveProfile(RadioProfile p)
        {
            Directory.CreateDirectory(ProfileDir);
            File.WriteAllText(Path.Combine(ProfileDir, p.deviceKey + ".json"), JsonUtility.ToJson(p, true));
        }

        public static float Raw(InputDevice d, string path)
        {
            if (d == null || string.IsNullOrEmpty(path)) return 0f;
            var c = d.TryGetChildControl<AxisControl>(path);
            return c != null ? c.ReadValue() : 0f;
        }

        static float Centered(InputDevice d, AxisCal a, float deadband)
        {
            if (!a.Valid) return 0f;
            float r = Raw(d, a.path);
            float v = r >= a.center
                ? (r - a.center) / Mathf.Max(1e-4f, a.max - a.center)
                : (r - a.center) / Mathf.Max(1e-4f, a.center - a.min);
            v = Mathf.Clamp(v, -1f, 1f);
            if (a.invert) v = -v;
            if (Mathf.Abs(v) < deadband) v = 0f;
            return v;
        }

        static float Unipolar(InputDevice d, AxisCal a)
        {
            if (!a.Valid) return 0f;
            float r = Raw(d, a.path);
            float v = Mathf.Clamp01((r - a.min) / Mathf.Max(1e-4f, a.max - a.min));
            return a.invert ? 1f - v : v;
        }

        static bool SwitchOn(InputDevice d, SwitchCal s)
        {
            if (!s.Valid) return false;
            float r = Raw(d, s.path);
            return Mathf.Abs(r - s.onValue) < Mathf.Abs(r - s.offValue);
        }

        void Update()
        {
            ResetPressed = false;
            if (!UsingKeyboard && Device != null && Device.added)
            {
                var p = Profile;
                Sticks.Throttle = Unipolar(Device, p.throttle);
                Sticks.Roll = Centered(Device, p.roll, p.deadband);
                Sticks.Pitch = Centered(Device, p.pitch, p.deadband);
                Sticks.Yaw = Centered(Device, p.yaw, p.deadband);
                ArmSwitch = SwitchOn(Device, p.arm);
                AngleSwitch = SwitchOn(Device, p.angleMode);
                TurtleSwitch = p.turtle != null && SwitchOn(Device, p.turtle);
                bool rs = SwitchOn(Device, p.reset);
                if (rs && !lastResetSwitch) ResetPressed = true;
                lastResetSwitch = rs;
            }
            else
            {
                KeyboardFallback();
            }
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) ResetPressed = true;
        }

        void KeyboardFallback()
        {
            var kb = Keyboard.current;
            if (kb == null) { Sticks = default; return; }
            float dt = Time.unscaledDeltaTime;
            if (kb.wKey.isPressed) kbThrottle += dt * 0.6f;
            if (kb.sKey.isPressed) kbThrottle -= dt * 0.6f;
            kbThrottle = Mathf.Clamp01(kbThrottle);
            Sticks.Throttle = kbThrottle;
            Sticks.Yaw = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            Sticks.Roll = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
            Sticks.Pitch = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
            if (kb.spaceKey.wasPressedThisFrame) kbArm = !kbArm;
            if (kb.mKey.wasPressedThisFrame) kbAngle = !kbAngle;
            if (kb.tKey.wasPressedThisFrame) kbTurtle = !kbTurtle;
            ArmSwitch = kbArm;
            AngleSwitch = kbAngle;
            TurtleSwitch = kbTurtle;
        }

        public void KeyboardDisarm() { kbArm = false; kbThrottle = 0f; }
    }
}
