using System;
using System.Collections.Generic;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The workshop: parts, rates, PIDs, camera and Betaflight CLI import for one drone.
    /// Works on a copy; "Übernehmen" hands the result to the SimManager, which saves it and respawns the drone.
    /// </summary>
    public class Workshop : MonoBehaviour
    {
        public bool Open { get; private set; }
        public Action<SetupData> onApply;

        SetupData edit, original;
        QuadSpec preset;
        string cls;
        int tab;
        Vector2 scroll;
        string cliText = "", cliResult = "";
        SetupStats stats;
        bool statsDirty = true;

        static readonly string[] Tabs = { "Teile", "Rates", "PIDs", "Kamera", "Betaflight-Import" };
        static readonly string[] AxisNames = { "Roll", "Pitch", "Yaw" };

        public void Begin(QuadSpec presetSpec, SetupData current)
        {
            preset = presetSpec;
            cls = Presets.ClassOf(presetSpec.id);
            original = current;
            edit = current.Clone();
            cliResult = "";
            statsDirty = true;
            Open = true;
        }

        public void Close() => Open = false;

        void OnGUI()
        {
            if (!Open || edit == null) return;
            if (statsDirty)
            {
                try { stats = SetupStats.Of(edit.Build()); } catch (Exception e) { Debug.LogWarning(e.Message); }
                statsDirty = false;
            }

            float scale = Mathf.Clamp(Screen.height / 900f, 1f, 2f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float sw = Screen.width / scale, sh = Screen.height / scale;
            float w = Mathf.Min(820f, sw - 40f), h = Mathf.Min(700f, sh - 40f);
            var r = new Rect((sw - w) / 2f, (sh - h) / 2f, w, h);
            GUI.Box(r, ""); GUI.Box(r, ""); GUI.Box(r, "");

            var title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            var lab = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            var btn = new GUIStyle(GUI.skin.button) { fontSize = 14 };

            GUILayout.BeginArea(new Rect(r.x + 16, r.y + 12, w - 32, h - 24));
            GUILayout.Label("Werkstatt – " + preset.displayName, title);
            GUILayout.Label(
                $"Gewicht {stats.allUpWeightG:F0} g   ·   Schub/Gewicht {stats.thrustToWeight:F1}   ·   Schwebegas ca. {stats.hoverThrottlePct:F0} %   ·   " +
                $"Max. Rate {stats.maxRollRate:F0} / {stats.maxPitchRate:F0} / {stats.maxYawRate:F0} °/s", lab);
            GUILayout.Space(4);
            int newTab = GUILayout.Toolbar(tab, Tabs, btn, GUILayout.Height(30));
            if (newTab != tab) { tab = newTab; scroll = Vector2.zero; }
            GUILayout.Space(6);

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(h - 190));
            switch (tab)
            {
                case 0: PartsTab(lab, btn, small); break;
                case 1: RatesTab(lab, btn, small); break;
                case 2: PidTab(lab, btn, small); break;
                case 3: CameraTab(lab, btn); break;
                case 4: CliTab(lab, btn, small); break;
            }
            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Übernehmen & fliegen", btn, GUILayout.Height(34)))
            {
                Open = false;
                onApply?.Invoke(edit);
            }
            if (GUILayout.Button("Werkseinstellung", btn, GUILayout.Height(34), GUILayout.Width(170)))
            { edit = SetupData.From(Presets.ById(preset.id)); statsDirty = true; cliResult = ""; }
            if (GUILayout.Button("Abbrechen", btn, GUILayout.Height(34), GUILayout.Width(130)))
            { edit = original.Clone(); Open = false; }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.matrix = old;
        }

        // ---------------- tabs ----------------

        void PartsTab(GUIStyle lab, GUIStyle btn, GUIStyle small)
        {
            PartPicker("Motor", PartsLibrary.Motors(cls), edit.motor.name, m => m.name, m => edit.motor = SetupData.Copy(m), btn, lab,
                m => $"{m.kv:F0} KV · {m.mass * 1000f:F1} g · max {m.maxCurrent:F0} A");
            PartPicker("Propeller", PartsLibrary.Props(cls), edit.prop.name, p => p.name, p => edit.prop = SetupData.Copy(p), btn, lab,
                p => $"{p.diameter * 1000f:F0} mm · Pitch {p.pitch * 1000f:F0} mm" + (p.ducted ? " · Duct" : ""));
            PartPicker("Akku", PartsLibrary.Batteries(cls), edit.battery.name, b => b.name, b => edit.battery = SetupData.Copy(b), btn, lab,
                b => $"{b.cells}S{(b.highVoltage ? " HV" : "")} · {b.capacityAh * 1000f:F0} mAh · {b.mass * 1000f:F0} g");

            GUILayout.Space(8);
            float baseMass = Presets.ById(preset.id).frame.massWithoutBattery;
            edit.frameMass = Row("Gewicht ohne Akku (g)", edit.frameMass * 1000f, baseMass * 500f, baseMass * 1500f, 1f, "F0", lab, btn) / 1000f;
            edit.motor.kv = Row("Motor-KV", edit.motor.kv, 500f, 30000f, edit.motor.kv > 5000 ? 500f : 50f, "F0", lab, btn);
            bool po = GUILayout.Toggle(edit.propsOut, " Props out (Betaflight „Motor direction reversed“)", new GUIStyle(GUI.skin.toggle) { fontSize = 14 });
            if (po != edit.propsOut) { edit.propsOut = po; statsDirty = true; }
            GUILayout.Label("Teile-Werte sind Schätzungen aus Datenblättern. Mit deinen Blackbox-Logs werden sie genauer.", small);
        }

        void PartPicker<T>(string label, List<T> parts, string current, Func<T, string> name, Action<T> pick,
            GUIStyle btn, GUIStyle lab, Func<T, string> info)
        {
            GUILayout.Label(label, new GUIStyle(lab) { fontStyle = FontStyle.Bold });
            bool known = false;
            foreach (var p in parts)
            {
                bool sel = name(p) == current;
                known |= sel;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button((sel ? "● " : "   ") + name(p), btn, GUILayout.Height(26), GUILayout.Width(260)) && !sel)
                { pick(p); statsDirty = true; }
                GUILayout.Label(info(p), lab);
                GUILayout.EndHorizontal();
            }
            if (!known) GUILayout.Label("   ● " + current + " (eigener Wert)", lab);
            GUILayout.Space(4);
        }

        void RatesTab(GUIStyle lab, GUIStyle btn, GUIStyle small)
        {
            var rt = edit.rates;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Rate-Typ", lab, GUILayout.Width(150));
            int t = GUILayout.Toolbar(rt.type == RatesType.Actual ? 0 : 1, new[] { "Actual", "Betaflight" }, btn, GUILayout.Width(260), GUILayout.Height(26));
            var nt = t == 0 ? RatesType.Actual : RatesType.Betaflight;
            if (nt != rt.type) { ConvertRates(rt, nt); statsDirty = true; }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            bool actual = rt.type == RatesType.Actual;
            for (int a = 0; a < 3; a++)
            {
                GUILayout.Label($"{AxisNames[a]}  →  max {Rates.Apply(rt, a, 1f):F0} °/s", new GUIStyle(lab) { fontStyle = FontStyle.Bold });
                if (actual)
                {
                    rt.rcRate[a] = Row("Center Sensitivity", rt.rcRate[a], 1f, 100f, 1f, "F0", lab, btn, v => $"{v * 10:F0} °/s");
                    rt.srate[a] = Row("Max Rate", rt.srate[a], 1f, 199f, 1f, "F0", lab, btn, v => $"{v * 10:F0} °/s");
                }
                else
                {
                    rt.rcRate[a] = Row("RC Rate", rt.rcRate[a], 1f, 255f, 1f, "F0", lab, btn, v => (v / 100f).ToString("F2"));
                    rt.srate[a] = Row("Super Rate", rt.srate[a], 0f, 100f, 1f, "F0", lab, btn, v => (v / 100f).ToString("F2"));
                }
                rt.expo[a] = Row("Expo", rt.expo[a], 0f, 100f, 1f, "F0", lab, btn, v => (v / 100f).ToString("F2"));
            }
            GUILayout.Space(6);
            GUILayout.Label("Gas", new GUIStyle(lab) { fontStyle = FontStyle.Bold });
            rt.thrMid = Row("Throttle Mid", rt.thrMid, 0f, 100f, 1f, "F0", lab, btn, v => (v / 100f).ToString("F2"));
            rt.thrExpo = Row("Throttle Expo", rt.thrExpo, 0f, 100f, 1f, "F0", lab, btn, v => (v / 100f).ToString("F2"));
            GUILayout.Label("Werte wie im Betaflight Configurator (Reiter „PID-Tuning → Rateprofile“).", small);
        }

        /// <summary>Keep roughly the same feel when switching rate type: match centre and max rate.</summary>
        static void ConvertRates(RateSpec rt, RatesType to)
        {
            for (int a = 0; a < 3; a++)
            {
                float max = Rates.Apply(rt, a, 1f);
                float center = Rates.Apply(rt, a, 0.05f) / 0.05f;
                if (to == RatesType.Actual)
                {
                    rt.rcRate[a] = Mathf.Clamp(Mathf.Round(center / 10f), 1f, 100f);
                    rt.srate[a] = Mathf.Clamp(Mathf.Round(max / 10f), 1f, 199f);
                    rt.expo[a] = 0f;
                }
                else
                {
                    float rc = Mathf.Clamp(center / 200f, 0.01f, 2f);
                    rt.rcRate[a] = Mathf.Round(rc * 100f);
                    // max = 200*rc / (1 - srate)
                    float s = 1f - 200f * rc / Mathf.Max(max, 1f);
                    rt.srate[a] = Mathf.Clamp(Mathf.Round(s * 100f), 0f, 99f);
                    rt.expo[a] = 0f;
                }
            }
            rt.type = to;
        }

        void PidTab(GUIStyle lab, GUIStyle btn, GUIStyle small)
        {
            var p = edit.pids;
            for (int a = 0; a < 3; a++)
            {
                GUILayout.Label(AxisNames[a], new GUIStyle(lab) { fontStyle = FontStyle.Bold });
                p.p[a] = Row("P", p.p[a], 0f, 250f, 1f, "F0", lab, btn);
                p.i[a] = Row("I", p.i[a], 0f, 250f, 1f, "F0", lab, btn);
                p.d[a] = Row("D", p.d[a], 0f, 250f, 1f, "F0", lab, btn);
                p.f[a] = Row("Feedforward", p.f[a], 0f, 1000f, 1f, "F0", lab, btn);
            }
            GUILayout.Space(6);
            GUILayout.Label("Sonstiges", new GUIStyle(lab) { fontStyle = FontStyle.Bold });
            p.idle = Row("Motor Idle (%)", p.idle, 0f, 15f, 0.1f, "F1", lab, btn);
            p.tpaRate = Row("TPA Rate (%)", p.tpaRate, 0f, 100f, 1f, "F0", lab, btn);
            p.tpaBreakpoint = Row("TPA Breakpoint", p.tpaBreakpoint, 1000f, 2000f, 10f, "F0", lab, btn);
            p.angleStrength = Row("Angle Strength", p.angleStrength, 0f, 200f, 1f, "F0", lab, btn);
            p.angleLimit = Row("Angle Limit (°)", p.angleLimit, 10f, 85f, 1f, "F0", lab, btn);
            GUILayout.Label("Gleiche Skala wie Betaflight 4.5. Zu hohes D oder P lässt die Drohne schwingen – wie in echt.", small);
        }

        void CameraTab(GUIStyle lab, GUIStyle btn)
        {
            edit.cameraTilt = Row("Kamera-Winkel (°)", edit.cameraTilt, 0f, 70f, 1f, "F0", lab, btn);
            edit.cameraFov = Row("Sichtfeld FOV (°)", edit.cameraFov, 60f, 160f, 1f, "F0", lab, btn);
        }

        void CliTab(GUIStyle lab, GUIStyle btn, GUIStyle small)
        {
            GUILayout.Label("So geht's: Betaflight Configurator → Reiter „CLI“ → „diff all“ eingeben → Ausgabe kopieren " +
                            "und hier einfügen (Cmd+V). Übernommen werden Rates, PIDs, Idle, Props-out und Motor-KV. " +
                            "Einzelne Zeilen wie „set roll_srate = 80“ gehen auch.", small);
            cliText = GUILayout.TextArea(cliText, new GUIStyle(GUI.skin.textArea) { fontSize = 12 }, GUILayout.Height(260));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Einlesen", btn, GUILayout.Height(30), GUILayout.Width(160)))
            {
                var res = BetaflightCli.Apply(edit, cliText);
                cliResult = res.ToString();
                statsDirty = true;
            }
            if (GUILayout.Button("Aus Zwischenablage einfügen", btn, GUILayout.Height(30), GUILayout.Width(240)))
                cliText = GUIUtility.systemCopyBuffer ?? "";
            if (GUILayout.Button("Leeren", btn, GUILayout.Height(30), GUILayout.Width(100))) { cliText = ""; cliResult = ""; }
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(cliResult)) GUILayout.Label(cliResult, new GUIStyle(lab) { wordWrap = true });
        }

        // ---------------- controls ----------------

        /// <summary>Label, slider, value, − and + buttons. Returns the new value.</summary>
        float Row(string label, float v, float min, float max, float step, string fmt, GUIStyle lab, GUIStyle btn,
            Func<float, string> show = null)
        {
            float before = v;
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, lab, GUILayout.Width(190));
            float nv = GUILayout.HorizontalSlider(v, min, max, GUILayout.Width(280));
            if (Mathf.Abs(nv - v) > 1e-6f) v = Mathf.Round(nv / step) * step;
            GUILayout.Label(v.ToString(fmt) + (show != null ? "  (" + show(v) + ")" : ""), lab, GUILayout.Width(150));
            if (GUILayout.Button("−", btn, GUILayout.Width(30))) v -= step;
            if (GUILayout.Button("+", btn, GUILayout.Width(30))) v += step;
            GUILayout.EndHorizontal();
            float result = Mathf.Clamp((float)Math.Round(v, 3), min, max);
            if (result != before) statsDirty = true;
            return result;
        }
    }
}
