using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FPVSim.Game
{
    /// <summary>
    /// Step-by-step radio setup: learns which HID axis is throttle/roll/pitch/yaw, the ranges,
    /// and the arm / angle / reset switches. Works for any radio or gamepad.
    /// </summary>
    public class CalibrationWizard : MonoBehaviour
    {
        public RadioInput radio;
        public bool Open { get; private set; }

        enum Step { PickDevice, Rest, Range, Throttle, Roll, Pitch, Yaw, Arm, Angle, Turtle, Reset, TurtleRest, TurtleOnly, Done }
        Step step;
        int deviceIndex;
        List<InputDevice> devices = new List<InputDevice>();
        InputDevice dev;
        List<AxisControl> axes = new List<AxisControl>();
        float[] rest, min, max;
        RadioProfile profile;
        readonly HashSet<int> used = new HashSet<int>();
        string message = "";

        public void Begin()
        {
            Open = true;
            step = Step.PickDevice;
            devices = RadioInput.CandidateDevices();
            deviceIndex = Mathf.Max(0, devices.IndexOf(radio.Device));
            message = "";
        }

        public void Cancel() { Open = false; }

        /// <summary>Assigns just the turtle switch on the radio that is already set up.</summary>
        public void BeginTurtleOnly()
        {
            if (radio.Device == null || radio.Profile == null) { Begin(); return; }
            Open = true;
            message = "";
            dev = radio.Device;
            axes = RadioInput.AxesOf(dev);
            rest = Snapshot();
            min = (float[])rest.Clone();
            max = (float[])rest.Clone();
            used.Clear();
            profile = JsonUtility.FromJson<RadioProfile>(JsonUtility.ToJson(radio.Profile));
            step = Step.TurtleRest;
        }

        void MarkProfileAxesUsed()
        {
            used.Clear();
            foreach (var path in new[] { profile.throttle.path, profile.roll.path, profile.pitch.path, profile.yaw.path,
                                         profile.arm.path, profile.angleMode.path, profile.reset.path })
            {
                if (string.IsNullOrEmpty(path)) continue;
                for (int i = 0; i < axes.Count; i++) if (Rel(dev, axes[i]) == path) used.Add(i);
            }
        }

        static string Rel(InputDevice d, InputControl c) => c.path.Substring(d.path.Length + 1);

        float[] Snapshot() => axes.Select(a => a.ReadValue()).ToArray();

        void StartWithDevice(InputDevice d)
        {
            dev = d;
            axes = RadioInput.AxesOf(d);
            rest = Snapshot();
            min = (float[])rest.Clone();
            max = (float[])rest.Clone();
            used.Clear();
            profile = new RadioProfile { deviceKey = RadioInput.KeyOf(d), deviceName = d.displayName };
        }

        void Update()
        {
            if (!Open || dev == null || step < Step.Rest) return;
            var v = Snapshot();
            for (int i = 0; i < v.Length; i++) { min[i] = Mathf.Min(min[i], v[i]); max[i] = Mathf.Max(max[i], v[i]); }
        }

        /// <summary>Axis that moved most from rest (relative to its range), excluding already used ones.</summary>
        int MostMoved(out float signedDelta)
        {
            var v = Snapshot();
            int best = -1; float bestAmt = 0f; signedDelta = 0f;
            for (int i = 0; i < v.Length; i++)
            {
                if (used.Contains(i)) continue;
                float range = Mathf.Max(1e-3f, max[i] - min[i]);
                float amt = Mathf.Abs(v[i] - rest[i]) / range;
                if (amt > bestAmt) { bestAmt = amt; best = i; signedDelta = v[i] - rest[i]; }
            }
            return bestAmt > 0.25f ? best : -1;
        }

        AxisCal MakeAxis(int i, float delta, bool unipolar)
        {
            var c = new AxisCal { path = Rel(dev, axes[i]), min = min[i], max = max[i], center = rest[i] };
            if (unipolar) c.invert = delta < 0f;  // throttle up moved toward min -> inverted
            else c.invert = delta < 0f;           // stick right/forward moved toward min -> inverted
            used.Add(i);
            return c;
        }

        bool CaptureSwitch(out SwitchCal s)
        {
            s = null;
            int i = MostMoved(out _);
            if (i < 0) return false;
            s = new SwitchCal { path = Rel(dev, axes[i]), offValue = rest[i], onValue = axes[i].ReadValue() };
            used.Add(i);
            return true;
        }

        void Next()
        {
            message = "";
            switch (step)
            {
                case Step.PickDevice:
                    if (devices.Count == 0) { message = "Keine Funke gefunden. USB-Kabel stecken und an der Funke 'USB Joystick (HID)' wählen."; return; }
                    StartWithDevice(devices[deviceIndex]);
                    step = Step.Rest; break;
                case Step.Rest:
                    rest = Snapshot(); min = (float[])rest.Clone(); max = (float[])rest.Clone();
                    step = Step.Range; break;
                case Step.Range:
                    step = Step.Throttle; break;
                case Step.Throttle:
                {
                    int i = MostMoved(out float d);
                    if (i < 0) { message = "Keine Bewegung erkannt. Gas ganz nach oben halten und erneut bestätigen."; return; }
                    profile.throttle = MakeAxis(i, d, true);
                    step = Step.Roll; break;
                }
                case Step.Roll:
                case Step.Pitch:
                case Step.Yaw:
                {
                    int i = MostMoved(out float d);
                    if (i < 0) { message = "Keine Bewegung erkannt. Stick halten und erneut bestätigen."; return; }
                    var a = MakeAxis(i, d, false);
                    if (step == Step.Roll) profile.roll = a; else if (step == Step.Pitch) profile.pitch = a; else profile.yaw = a;
                    step++; break;
                }
                case Step.Arm:
                    if (!CaptureSwitch(out var arm)) { message = "Kein Schalter erkannt. Arm-Schalter umlegen und erneut bestätigen."; return; }
                    profile.arm = arm; step = Step.Angle; break;
                case Step.Angle:
                    if (CaptureSwitch(out var ang)) profile.angleMode = ang;
                    step = Step.Turtle; break;
                case Step.Turtle:
                    if (CaptureSwitch(out var tu)) profile.turtle = tu;
                    step = Step.Reset; break;
                case Step.TurtleRest:
                    rest = Snapshot();
                    min = (float[])rest.Clone();
                    max = (float[])rest.Clone();
                    for (int i = 0; i < axes.Count; i++) { min[i] -= 0.5f; max[i] += 0.5f; }   // switches jump, no range sweep needed
                    MarkProfileAxesUsed();
                    step = Step.TurtleOnly; break;
                case Step.TurtleOnly:
                    if (!CaptureSwitch(out var to)) { message = "Kein Schalter erkannt. Turtle-Schalter umlegen und erneut bestätigen."; return; }
                    profile.turtle = to;
                    RadioInput.SaveProfile(profile);
                    radio.UseDevice(dev, profile);
                    step = Step.Done; break;
                case Step.Reset:
                    if (CaptureSwitch(out var rs)) profile.reset = rs;
                    RadioInput.SaveProfile(profile);
                    radio.UseDevice(dev, profile);
                    step = Step.Done; break;
                case Step.Done:
                    Open = false; break;
            }
        }

        void Skip()
        {
            if (step == Step.Angle) { step = Step.Turtle; return; }
            if (step == Step.Turtle) { step = Step.Reset; return; }
            if (step == Step.Reset) { RadioInput.SaveProfile(profile); radio.UseDevice(dev, profile); step = Step.Done; }
        }

        string Instruction()
        {
            switch (step)
            {
                case Step.PickDevice: return "Funke auswählen. Die Funke per USB anschließen und dort 'USB Joystick (HID)' wählen.";
                case Step.Rest: return "Alle Schalter in Grundstellung (nicht scharf), Sticks loslassen, Gas ganz nach unten. Dann Weiter.";
                case Step.Range: return "Beide Sticks mehrmals langsam in alle Ecken und an alle Ränder bewegen. Dann Sticks loslassen, Gas unten, Weiter.";
                case Step.Throttle: return "Gas ganz nach OBEN schieben und halten, dann Weiter.";
                case Step.Roll: return "Gas wieder runter. Rechten Stick nach RECHTS halten (Roll), dann Weiter.";
                case Step.Pitch: return "Rechten Stick nach VORNE/OBEN halten (Pitch), dann Weiter.";
                case Step.Yaw: return "Linken Stick nach RECHTS halten (Yaw), Gas dabei unten lassen, dann Weiter.";
                case Step.Arm: return "Arm-Schalter auf SCHARF umlegen und so lassen, dann Weiter.";
                case Step.Angle: return "Arm-Schalter zurück. Optional: Schalter für Angle-Modus umlegen und Weiter. Sonst Überspringen.";
                case Step.Turtle: return "Schalter zurück. Optional: Schalter für TURTLE (umdrehen nach Crash) umlegen und Weiter. Sonst Überspringen.";
                case Step.Reset: return "Schalter zurück. Optional: Taster/Schalter für Reset umlegen und Weiter. Sonst Überspringen.";
                case Step.TurtleRest: return "Alle Schalter in Grundstellung (nicht scharf, Turtle aus), Sticks loslassen. Dann Weiter.";
                case Step.TurtleOnly: return "Jetzt den Schalter für TURTLE umlegen und so lassen, dann Weiter.";
                default: return "Fertig. Die Funke ist gespeichert und wird beim nächsten Start automatisch erkannt.";
            }
        }

        void OnGUI()
        {
            if (!Open) return;
            GUI.depth = -10;
            float w = Mathf.Min(720, Screen.width - 40), h = 400;
            var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            GUI.Box(r, "");
            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 16, r.width - 40, r.height - 32));
            var title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            var body = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            GUILayout.Label("Funke einrichten", title);
            GUILayout.Space(6);
            GUILayout.Label(Instruction(), body);
            if (!string.IsNullOrEmpty(message)) GUILayout.Label("<color=#ffb04a>" + message + "</color>", new GUIStyle(body) { richText = true });
            GUILayout.Space(8);

            if (step == Step.PickDevice)
            {
                devices = RadioInput.CandidateDevices();
                if (devices.Count == 0) GUILayout.Label("(kein Gerät erkannt)", body);
                for (int i = 0; i < devices.Count; i++)
                    if (GUILayout.Toggle(i == deviceIndex, " " + devices[i].displayName + "  [" + devices[i].layout + "]", new GUIStyle(GUI.skin.toggle) { fontSize = 15 }))
                        deviceIndex = i;
            }
            else if (dev != null && step != Step.Done)
            {
                // live view of all axes so the user sees the radio is alive
                var v = Snapshot();
                for (int i = 0; i < v.Length && i < 10; i++)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(axes[i].name, GUILayout.Width(90));
                    float range = Mathf.Max(1e-3f, max[i] - min[i]);
                    float t = Mathf.Clamp01((v[i] - min[i]) / range);
                    var bar = GUILayoutUtility.GetRect(200, 14, GUILayout.ExpandWidth(true));
                    GUI.Box(bar, "");
                    GUI.Box(new Rect(bar.x, bar.y, bar.width * t, bar.height), "");
                    GUILayout.Label(used.Contains(i) ? " ✓" : "", GUILayout.Width(24));
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Abbrechen", GUILayout.Height(34), GUILayout.Width(140))) Cancel();
            GUILayout.FlexibleSpace();
            if ((step == Step.Angle || step == Step.Turtle || step == Step.Reset) && GUILayout.Button("Überspringen", GUILayout.Height(34), GUILayout.Width(140))) Skip();
            if (GUILayout.Button(step == Step.Done ? "Schließen" : "Weiter", GUILayout.Height(34), GUILayout.Width(160))) Next();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) { Next(); e.Use(); }
        }
    }
}
