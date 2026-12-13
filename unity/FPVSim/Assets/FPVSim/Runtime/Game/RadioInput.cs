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
        /// <summary>Every action on a channel of this radio (Funke → Belegung). The four switches above are the old format: they are taken over once.</summary>
        public BindingSet binds = new BindingSet();

        public static LegacySwitch Legacy(SwitchCal s) => s != null && s.Valid ? new LegacySwitch(s.path, s.offValue, s.onValue) : default;

        /// <summary>Profiles from before the bindings: arm, angle, turtle and reset become bindings, nothing to set up again.</summary>
        public void EnsureBindings()
        {
            if (binds == null) binds = new BindingSet();
            if (binds.items == null) binds.items = new List<ChannelBinding>();
            if (binds.version < BindingSet.CurrentVersion) binds.MigrateLegacy(Legacy(arm), Legacy(angleMode), Legacy(turtle), Legacy(reset));
        }
    }

    /// <summary>
    /// Reads a radio (EdgeTX/OpenTX/ELRS in USB joystick mode), a gamepad, or the keyboard.
    /// Radios are generic HID joysticks: the calibration wizard learns which axis is what.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RadioInput : MonoBehaviour
    {
        public InputDevice Device { get; private set; }
        public RadioProfile Profile { get; private set; }
        public bool UsingKeyboard => Device == null || Profile == null || !Profile.throttle.Valid;

        public Sticks Sticks;
        public bool ArmSwitch;
        public bool AngleSwitch;
        public bool TurtleSwitch;      // flip over after crash
        public readonly BindingEvaluator Eval = new BindingEvaluator();
        /// <summary>Set by the menu while a text field has the keyboard: no hotkey fires.</summary>
        public bool SuppressKeys;
        readonly HashSet<string> keyEdges = new HashSet<string>();
        readonly Dictionary<string, float> fired = new Dictionary<string, float>();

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
            try
            {
                var p = JsonUtility.FromJson<RadioProfile>(File.ReadAllText(file));
                p?.EnsureBindings();
                return p;
            }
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

        void OnDisable() { InputSystem.onDeviceChange -= OnDeviceChange; keyEdges.Clear(); Eval.Reset(); CancelLearn(false); }

        // ---- actions: the keyboard and the radio both end up here ----

        /// <summary>The action was triggered this frame by its key or by its radio channel (edge).</summary>
        public bool Pressed(string action) => keyEdges.Contains(action) || Eval.Pressed(action);

        /// <summary>State actions: the radio switch is in its range now.</summary>
        public bool Active(string action) => Eval.Active(action);

        /// <summary>For a lamp: the action is active, or was triggered a moment ago.</summary>
        public bool Lit(string action) => Eval.Active(action) || (fired.TryGetValue(action, out float t) && Time.unscaledTime - t < 0.35f);

        /// <summary>The new state of a toggle action (recording, night, OSD, FPS): a key or a button flips it, a switch sets it.</summary>
        public bool ResolveToggle(string action, bool current)
        {
            bool val = current;
            if (keyEdges.Contains(action)) val = !val;
            var b = Profile?.binds?.Get(action);
            if (b != null && b.Valid) val = ToggleLogic.Resolve(b.Kind, Eval.Pressed(action), Eval.Released(action), val);
            return val;
        }

        /// <summary>Photo mode only: a radio profile with some bindings, not saved, to show the page Belegung filled.</summary>
        public void PhotoDemoProfile()
        {
            var p = new RadioProfile { deviceKey = "demo", deviceName = "Demo-Funke" };
            ChannelBinding B(string a, string path, float rest, float level, BindKind k) { var b = new ChannelBinding { action = a, path = path, rest = rest, level = level, Kind = k }; b.Rebuild(); return b; }
            p.binds.Set(B(Actions.Arm, "rz", -1f, 1f, BindKind.Switch2));
            p.binds.Set(B(Actions.Angle, "slider", -1f, -1f, BindKind.Switch3));
            p.binds.Set(B(Actions.Turtle, "slider", -1f, 1f, BindKind.Switch3));
            p.binds.Set(B(Actions.Restart, "button5", 0f, 1f, BindKind.Button));
            p.binds.Set(B(Actions.Record, "dial", -1f, 1f, BindKind.Switch2));
            p.binds.Set(B(Actions.Night, "button6", 0f, 1f, BindKind.Button));
            p.binds.Set(B(Actions.SpawnSet, "dial", -1f, 1f, BindKind.Switch2));   // same switch as the recording: shows the warning
            Profile = p;
        }

        public float ReadChannel(string path) => Raw(Device, path);

        void Update()
        {
            using var _g = GcProbe.Measure("RadioInput.Update");
            keyEdges.Clear();
            float now = Time.unscaledTime;
            bool hasRadio = Device != null && Device.added && Profile != null;
            if (hasRadio)
            {
                var p = Profile;
                if (!UsingKeyboard)
                {
                    Sticks.Throttle = Unipolar(Device, p.throttle);
                    Sticks.Roll = Centered(Device, p.roll, p.deadband);
                    Sticks.Pitch = Centered(Device, p.pitch, p.deadband);
                    Sticks.Yaw = Centered(Device, p.yaw, p.deadband);
                }
                if (Learning && !LearnIsKey) FeedLearner(now);
                else Eval.Update(p.binds, path => Raw(Device, path), now);
                foreach (var a in Actions.All) if (Eval.Pressed(a.id)) fired[a.id] = now;
            }
            else if (Learning && !LearnIsKey) { LearnMessage = "Keine Funke gefunden. USB-Kabel stecken, an der Funke USB-Joystick wählen."; CancelLearn(false); }
            ArmSwitch = hasRadio && Eval.Active(Actions.Arm);
            AngleSwitch = hasRadio && Eval.Active(Actions.Angle);
            TurtleSwitch = hasRadio && Eval.Active(Actions.Turtle);

            var kb = Keyboard.current;
            if (kb == null) { if (UsingKeyboard) Sticks = default; return; }
            if (Learning && LearnIsKey) { LearnKey(kb); return; }
            if (!SuppressKeys)
                foreach (var a in Actions.All)
                {
                    var key = KeyOf(a.id);
                    if (key != Key.None && kb[key].wasPressedThisFrame) { keyEdges.Add(a.id); fired[a.id] = now; }
                }
            if (UsingKeyboard) KeyboardFallback(kb);
        }

        void KeyboardFallback(Keyboard kb)
        {
            float dt = Time.unscaledDeltaTime;
            if (kb.wKey.isPressed) kbThrottle += dt * 0.6f;
            if (kb.sKey.isPressed) kbThrottle -= dt * 0.6f;
            kbThrottle = Mathf.Clamp01(kbThrottle);
            Sticks.Throttle = kbThrottle;
            Sticks.Yaw = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            Sticks.Roll = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
            Sticks.Pitch = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
            if (keyEdges.Contains(Actions.Arm)) kbArm = !kbArm;
            if (keyEdges.Contains(Actions.Angle)) kbAngle = !kbAngle;
            if (keyEdges.Contains(Actions.Turtle)) kbTurtle = !kbTurtle;
            ArmSwitch |= kbArm;
            AngleSwitch |= kbAngle;
            TurtleSwitch |= kbTurtle;
        }

        // ---- key map (global, not per radio) ----

        static KeyMap keys;
        static string KeysFile => Path.Combine(Application.persistentDataPath, "keybindings.json");
        public static KeyMap Keys
        {
            get
            {
                if (keys != null) return keys;
                try { keys = File.Exists(KeysFile) ? KeyMap.FromJson(File.ReadAllText(KeysFile)) : new KeyMap(); }
                catch (Exception e) { Debug.LogWarning("FPV Sim: Tastenbelegung nicht lesbar: " + e.Message); keys = new KeyMap(); }
                return keys;
            }
        }

        public static void SaveKeys()
        {
            try { Directory.CreateDirectory(Application.persistentDataPath); File.WriteAllText(KeysFile, Keys.ToJson()); }
            catch (Exception e) { Debug.LogWarning("FPV Sim: Tastenbelegung nicht gespeichert: " + e.Message); }
        }

        static readonly Dictionary<string, Key> parsed = new Dictionary<string, Key>();
        static Key ParseKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return Key.None;
            if (!parsed.TryGetValue(name, out var k)) { if (!Enum.TryParse(name, out k)) k = Key.None; parsed[name] = k; }
            return k;
        }

        public static Key KeyOf(string action) => ParseKey(Keys.Get(action));

        /// <summary>Readable name of a key for the menu: "Leertaste", "F9", "R".</summary>
        public static string KeyLabel(string keyName)
        {
            switch (keyName)
            {
                case "": case null: return "";
                case "Space": return "Leertaste";
                case "Escape": return "Esc";
                case "Comma": return ",";
                case "Period": return ".";
                case "PageUp": return "Bild ↑";
                case "PageDown": return "Bild ↓";
                case "Tab": return "Tab";
                default: return keyName.StartsWith("Digit") ? keyName.Substring(5) : keyName;
            }
        }

        // ---- learning (Funke → Belegung) ----

        public string LearnAction { get; private set; }
        public bool LearnIsKey { get; private set; }
        public bool Learning => LearnAction != null;
        public string LearnMessage = "";
        public float LearnSecondsLeft => Mathf.Max(0f, learnUntil - Time.unscaledTime);
        BindingLearner learner;
        List<AxisControl> learnControls;
        float learnUntil;
        const float LearnTimeout = 12f;

        public static List<AxisControl> ChannelsOf(InputDevice d) =>
            d.allControls.OfType<AxisControl>().Where(c => !c.synthetic && !(c.parent is DpadControl)).ToList();

        static string Rel(InputDevice d, InputControl c) => c.path.Substring(d.path.Length + 1);

        public void BeginLearn(string action, bool key)
        {
            CancelLearn(false);
            LearnMessage = "";
            if (!key)
            {
                if (Device == null || !Device.added) { LearnMessage = "Keine Funke gefunden. USB-Kabel stecken, an der Funke USB-Joystick wählen."; return; }
                learnControls = ChannelsOf(Device);
                var rest = new Dictionary<string, float>();
                foreach (var c in learnControls) rest[Rel(Device, c)] = c.ReadValue();
                var ignore = new List<string>();
                if (Profile != null) foreach (var a in new[] { Profile.throttle, Profile.roll, Profile.pitch, Profile.yaw }) if (a.Valid) ignore.Add(a.path);
                learner = new BindingLearner(action, rest, ignore);
            }
            LearnAction = action; LearnIsKey = key; learnUntil = Time.unscaledTime + LearnTimeout;
        }

        public void CancelLearn(bool message = true)
        {
            if (message && Learning) LearnMessage = "Abgebrochen.";
            LearnAction = null; learner = null; learnControls = null;
        }

        readonly Dictionary<string, float> learnValues = new Dictionary<string, float>();

        void FeedLearner(float now)
        {
            if (learner == null) return;
            learnValues.Clear();
            foreach (var c in learnControls) learnValues[Rel(Device, c)] = c.ReadValue();
            learner.Feed(learnValues, now);
            if (learner.Done)
            {
                if (Profile == null) Profile = new RadioProfile { deviceKey = KeyOf(Device), deviceName = Device.displayName };
                Profile.EnsureBindings();
                Profile.binds.Set(learner.Result);
                try { SaveProfile(Profile); } catch (Exception e) { Debug.LogWarning("Radio profile not saved: " + e.Message); }
                LearnMessage = "Erkannt: " + Actions.KindName(learner.Result.Kind) + " auf Kanal " + learner.Result.path + ".";
                CancelLearn(false);
            }
            else if (now > learnUntil) { LearnMessage = "Nichts erkannt. Schalter oder Taster betätigen und es noch einmal versuchen. Sticks nicht bewegen."; CancelLearn(false); }
        }

        void LearnKey(Keyboard kb)
        {
            if (Time.unscaledTime > learnUntil) { LearnMessage = "Keine Taste gedrückt."; CancelLearn(false); return; }
            if (kb.escapeKey.wasPressedThisFrame) { CancelLearn(); return; }
            foreach (var c in kb.allKeys)
            {
                if (c.keyCode == Key.None || !c.wasPressedThisFrame) continue;
                Keys.Set(LearnAction, c.keyCode.ToString());
                SaveKeys();
                LearnMessage = "Taste " + KeyLabel(c.keyCode.ToString()) + " gelernt.";
                CancelLearn(false);
                return;
            }
        }

        public void KeyboardDisarm() { kbArm = false; kbThrottle = 0f; }
    }
}
