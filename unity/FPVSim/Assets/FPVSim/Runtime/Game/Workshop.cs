using System;
using System.Collections.Generic;
using System.Globalization;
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
        static Texture2D selectedBg;
        Vector2 scroll;
        string cliText = "", cliResult = "";
        SetupStats stats;
        bool statsDirty = true;

        static readonly string[] Tabs = { "Teile", "Rates", "PIDs", "Kamera", "Betaflight-Import" };
        static readonly string[] AxisNames = { "Roll", "Pitch", "Yaw" };

        // two-column layout of the Rates and PID tabs (the content area is about 770 wide)
        const float ColL = 410f, ColR = 340f, ColGap = 10f;
        const float CellW = 52f;

        // rates: order and field labels as in the Betaflight Configurator
        static readonly string[] RateTypeNames = { "Betaflight", "Raceflight", "KISS", "Actual", "Quick" };
        static readonly RatesType[] RateTypeOrder =
            { RatesType.Betaflight, RatesType.Raceflight, RatesType.Kiss, RatesType.Actual, RatesType.Quick };
        static readonly Func<float, string> Hundredths = v => (v / 100f).ToString("F2");
        static readonly Func<float, string> TimesTenDeg = v => (v * 10f).ToString("F0") + " °/s";
        static readonly Func<float, string> Percent = v => v.ToString("F0") + " %";
        static readonly Func<float, string> Whole = v => v.ToString("F0");
        static readonly Func<float, string> OneDecimalPercent = v => v.ToString("F1") + " %";
        static readonly Func<float, string> Degrees = v => v.ToString("F0") + "°";
        static readonly Color32[] AxisColors =
            { new Color32(255, 90, 90, 255), new Color32(90, 220, 110, 255), new Color32(100, 150, 255, 255) };
        static readonly Color32 ThrottleColor = new Color32(255, 200, 80, 255);

        static readonly string[] SliderModeNames = { "Sliders aus", "RP", "RPY" };
        static readonly string[] PidColumns = { "P", "I", "D Max", "D", "F" };

        // graphs: drawn into textures at twice the layout size, redrawn only when the values change
        const int RateGraphW = 336, RateGraphH = 190, ThrGraphW = 336, ThrGraphH = 96;
        CurveGraph rateGraph, thrGraph;
        float rateGraphMax = 1f;

        // styles that only the two tuning tabs need, created once
        GUIStyle bold, cellRo, cellEdit, cellHead, graphLabel, graphLabelRight;
        GUIStyle[] axisBold;

        void OnDestroy()
        {
            rateGraph?.Dispose();
            thrGraph?.Dispose();
        }

        void EnsureStyles(GUIStyle lab)
        {
            if (bold != null) return;
            bold = new GUIStyle(lab) { fontStyle = FontStyle.Bold };
            axisBold = new GUIStyle[3];
            for (int a = 0; a < 3; a++)
            {
                axisBold[a] = new GUIStyle(bold);
                axisBold[a].normal.textColor = AxisColors[a];
            }
            cellHead = new GUIStyle(lab) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            cellRo = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            cellRo.normal.textColor = Color.white;
            cellEdit = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            graphLabel = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            graphLabel.normal.textColor = new Color(0.8f, 0.82f, 0.86f);
            graphLabelRight = new GUIStyle(graphLabel) { alignment = TextAnchor.UpperRight };
        }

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
        public int Tab { get => tab; set => tab = value; }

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
            // the chosen entry of a toolbar (tab, rates type, slider mode) must stand out clearly
            if (selectedBg == null)
            {
                selectedBg = new Texture2D(1, 1);
                selectedBg.SetPixel(0, 0, new Color(0.95f, 0.55f, 0.12f));
                selectedBg.Apply();
            }
            btn.onNormal.background = btn.onHover.background = btn.onActive.background = selectedBg;
            btn.onNormal.textColor = btn.onHover.textColor = btn.onActive.textColor = Color.white;
            EnsureStyles(lab);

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

        // ---------------- rates ----------------

        static void RateFields(RatesType type, out string rcLabel, out string srateLabel, out string expoLabel,
            out Func<float, string> rcShow, out Func<float, string> srateShow, out Func<float, string> expoShow)
        {
            switch (type)
            {
                case RatesType.Raceflight:
                    rcLabel = "Rate"; srateLabel = "Acro+"; expoLabel = "Expo";
                    rcShow = TimesTenDeg; srateShow = Percent; expoShow = Percent; break;
                case RatesType.Kiss:
                    rcLabel = "RC Rate"; srateLabel = "Rate"; expoLabel = "RC Curve";
                    rcShow = Hundredths; srateShow = Hundredths; expoShow = Hundredths; break;
                case RatesType.Actual:
                    rcLabel = "Center Sensitivity"; srateLabel = "Max Rate"; expoLabel = "Expo";
                    rcShow = TimesTenDeg; srateShow = TimesTenDeg; expoShow = Hundredths; break;
                case RatesType.Quick:
                    rcLabel = "RC Rate"; srateLabel = "Max Rate"; expoLabel = "Expo";
                    rcShow = Hundredths; srateShow = TimesTenDeg; expoShow = Hundredths; break;
                default:
                    rcLabel = "RC Rate"; srateLabel = "Super Rate"; expoLabel = "RC Expo";
                    rcShow = Hundredths; srateShow = Hundredths; expoShow = Hundredths; break;
            }
        }

        void RatesTab(GUIStyle lab, GUIStyle btn, GUIStyle small)
        {
            var rt = edit.rates;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Rate-Typ", bold, GUILayout.Width(90));
            int cur = Array.IndexOf(RateTypeOrder, rt.type);
            int t = GUILayout.Toolbar(cur, RateTypeNames, btn, GUILayout.Width(560), GUILayout.Height(26));
            if (t != cur && t >= 0) { Rates.Convert(rt, RateTypeOrder[t]); statsDirty = true; }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            RateFields(rt.type, out string rcLabel, out string srLabel, out string exLabel,
                out var rcShow, out var srShow, out var exShow);
            Rates.Limits(rt.type, out float rcMin, out float rcMax, out float srMin, out float srMax, out float exMax);

            GUILayout.BeginHorizontal();

            // left: the three fields per axis
            GUILayout.BeginVertical(GUILayout.Width(ColL));
            for (int a = 0; a < 3; a++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(AxisNames[a], axisBold[a], GUILayout.Width(138));
                GUILayout.Label("Max Vel [deg/s]: " + Rates.Apply(rt, a, 1f).ToString("F0"), lab);
                GUILayout.EndHorizontal();
                rt.rcRate[a] = Row(rcLabel, rt.rcRate[a], rcMin, rcMax, 1f, "F0", lab, btn, rcShow, 138f, 120f, 66f, true);
                rt.srate[a] = Row(srLabel, rt.srate[a], srMin, srMax, 1f, "F0", lab, btn, srShow, 138f, 120f, 66f, true);
                rt.expo[a] = Row(exLabel, rt.expo[a], 0f, exMax, 1f, "F0", lab, btn, exShow, 138f, 120f, 66f, true);
                GUILayout.Space(4);
            }
            GUILayout.EndVertical();
            GUILayout.Space(ColGap);

            // right: curve preview, throttle
            GUILayout.BeginVertical(GUILayout.Width(ColR));
            GUILayout.Label("Rate-Kurve", bold);
            DrawRateGraph(rt);
            GUILayout.Space(6);
            GUILayout.Label("Gas", bold);
            rt.thrMid = Row("Throttle MID", rt.thrMid, 0f, 100f, 1f, "F0", lab, btn, Hundredths, 106f, 96f, 44f, true);
            rt.thrExpo = Row("Throttle EXPO", rt.thrExpo, 0f, 100f, 1f, "F0", lab, btn, Hundredths, 106f, 96f, 44f, true);
            DrawThrottleGraph(rt);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.Label("Werte und Formeln wie im Betaflight Configurator (Reiter „PID-Tuning → Rateprofil-Einstellungen“). " +
                            "Beim Wechsel des Rate-Typs werden die Werte so umgerechnet, dass sich die Kurve möglichst nicht ändert.", small);
        }

        static int Key(int h, float v) => unchecked(h * 31 + v.GetHashCode());

        void DrawRateGraph(RateSpec rt)
        {
            if (rateGraph == null) rateGraph = new CurveGraph(RateGraphW * 2, RateGraphH * 2);
            int key = (int)rt.type;
            for (int a = 0; a < 3; a++) key = Key(Key(Key(key, rt.rcRate[a]), rt.srate[a]), rt.expo[a]);
            if (rateGraph.NeedsRedraw(key))
            {
                float max = 0f;
                for (int a = 0; a < 3; a++) max = Mathf.Max(max, Rates.Apply(rt, a, 1f));
                rateGraphMax = Mathf.Max(200f, Mathf.Ceil(max / 200f) * 200f);
                float scale = rateGraphMax;
                rateGraph.Clear(4, Mathf.RoundToInt(scale / 200f));
                for (int a = 2; a >= 0; a--)   // roll last, on top
                {
                    int axis = a;
                    rateGraph.Plot(x => Rates.Apply(rt, axis, x) / scale, AxisColors[a], 3);
                }
                rateGraph.Upload();
            }
            Rect r = GUILayoutUtility.GetRect(RateGraphW, RateGraphH, GUILayout.Width(RateGraphW), GUILayout.Height(RateGraphH));
            GUI.DrawTexture(r, rateGraph.Texture);
            GUI.Label(new Rect(r.x + 5, r.y + 2, 160, 18), rateGraphMax.ToString("F0") + " °/s", graphLabel);
            GUI.Label(new Rect(r.x + 5, r.yMax - 18, 160, 18), "Stick Mitte", graphLabel);
            GUI.Label(new Rect(r.xMax - 165, r.yMax - 18, 160, 18), "Vollausschlag", graphLabelRight);
        }

        void DrawThrottleGraph(RateSpec rt)
        {
            if (thrGraph == null) thrGraph = new CurveGraph(ThrGraphW * 2, ThrGraphH * 2);
            if (thrGraph.NeedsRedraw(Key(Key(17, rt.thrMid), rt.thrExpo)))
            {
                thrGraph.Clear(4, 2);
                thrGraph.Plot(x => Rates.Throttle(rt, x), ThrottleColor, 3);
                float mid = rt.thrMid / 100f;
                thrGraph.Marker(mid, Rates.Throttle(rt, mid), new Color32(255, 255, 255, 255), 9);
                thrGraph.Upload();
            }
            Rect r = GUILayoutUtility.GetRect(ThrGraphW, ThrGraphH, GUILayout.Width(ThrGraphW), GUILayout.Height(ThrGraphH));
            GUI.DrawTexture(r, thrGraph.Texture);
            GUI.Label(new Rect(r.x + 5, r.y + 2, 160, 18), "Gas 100 %", graphLabel);
            GUI.Label(new Rect(r.xMax - 165, r.yMax - 18, 160, 18), "Gas-Stick", graphLabelRight);
        }

        // ---------------- PIDs ----------------

        void PidTab(GUIStyle lab, GUIStyle btn, GUIStyle small)
        {
            var p = edit.pids;
            if (p.dMin == null || p.dMin.Length != 3) p.MigrateFromOldSave(preset.pids);
            bool slidersOn = p.simplifiedMode != SimplifiedPidsMode.Off;

            GUILayout.BeginHorizontal();

            // left: Betaflight simplified tuning sliders
            GUILayout.BeginVertical(GUILayout.Width(ColL));
            GUILayout.Label("PID-Slider (Betaflight „Simplified Tuning“)", bold);
            int mode = GUILayout.Toolbar((int)p.simplifiedMode, SliderModeNames, btn, GUILayout.Width(300), GUILayout.Height(26));
            bool recalc = false;
            if (mode != (int)p.simplifiedMode)
            {
                p.simplifiedMode = (SimplifiedPidsMode)mode;
                slidersOn = p.simplifiedMode != SimplifiedPidsMode.Off;
                recalc = true;
            }
            GUILayout.Space(4);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && slidersOn;
            recalc |= Slider("Dämpfung (D)", ref p.simplifiedDGain, lab, btn);
            recalc |= Slider("Tracking (P & I)", ref p.simplifiedPiGain, lab, btn);
            recalc |= Slider("Steuer-Reaktion (FF)", ref p.simplifiedFeedforwardGain, lab, btn);
            recalc |= Slider("Dyn. Dämpfung (D Max)", ref p.simplifiedDMaxGain, lab, btn);
            recalc |= Slider("Drift – Wackeln (I)", ref p.simplifiedIGain, lab, btn);
            recalc |= Slider("Nick-Dämpfung (D)", ref p.simplifiedPitchDGain, lab, btn);
            recalc |= Slider("Nick-Tracking (P, I, FF)", ref p.simplifiedPitchPiGain, lab, btn);
            recalc |= Slider("Master Multiplier", ref p.simplifiedMaster, lab, btn);
            GUI.enabled = wasEnabled;
            if (recalc && slidersOn) { SimplifiedTuning.Apply(p); statsDirty = true; }
            GUILayout.EndVertical();
            GUILayout.Space(ColGap);

            // right: the PID table (read-only for the axes the sliders set)
            GUILayout.BeginVertical(GUILayout.Width(ColR));
            GUILayout.Label(slidersOn ? "PID-Tabelle (aus den Slidern berechnet)" : "PID-Tabelle", bold);
            GUILayout.BeginHorizontal();
            GUILayout.Label("", lab, GUILayout.Width(44));
            for (int c = 0; c < PidColumns.Length; c++) GUILayout.Label(PidColumns[c], cellHead, GUILayout.Width(CellW));
            GUILayout.EndHorizontal();
            for (int a = 0; a < 3; a++)
            {
                bool editable = !SimplifiedTuning.Covers(p.simplifiedMode, a);
                GUILayout.BeginHorizontal();
                GUILayout.Label(AxisNames[a], axisBold[a], GUILayout.Width(44));
                p.p[a] = Cell(p.p[a], 250f, editable);
                p.i[a] = Cell(p.i[a], 250f, editable);
                p.d[a] = Cell(p.d[a], 250f, editable);        // D Max = d_roll ...
                p.dMin[a] = Cell(p.dMin[a], 250f, editable);  // D = d_min_roll ...
                p.f[a] = Cell(p.f[a], 1000f, editable);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label(slidersOn
                ? "Zum freien Bearbeiten der Tabelle „Sliders aus“ wählen" + (p.simplifiedMode == SimplifiedPidsMode.RP ? " (Yaw ist bei RP frei)." : ".")
                : "D ist die Grund-Dämpfung (d_min), D Max die Dämpfung bei schnellen Bewegungen. Ist D 0 oder nicht kleiner als D Max, gilt immer D Max.", small);
            GUILayout.Space(4);
            GUILayout.Label("Dynamische Dämpfung", bold);
            p.dMaxGain = Row("D Max Gain", p.dMaxGain, 0f, 100f, 1f, "F0", lab, btn, Whole, 106f, 96f, 44f, true);
            p.dMaxAdvance = Row("D Max Advance", p.dMaxAdvance, 0f, 200f, 1f, "F0", lab, btn, Whole, 106f, 96f, 44f, true);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            // below: the other values of the flight controller that the simulation models
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(ColL));
            GUILayout.Label("TPA und Leerlauf", bold);
            p.tpaRate = Row("TPA Rate (wirkt auf D)", p.tpaRate, 0f, 100f, 1f, "F0", lab, btn, Percent, 170f, 100f, 58f, true);
            p.tpaBreakpoint = Row("TPA Breakpoint", p.tpaBreakpoint, 1000f, 2000f, 10f, "F0", lab, btn, Whole, 170f, 100f, 58f, true);
            p.idle = Row("Motor Idle", p.idle, 0f, 15f, 0.1f, "F1", lab, btn, OneDecimalPercent, 170f, 100f, 58f, true);
            GUILayout.EndVertical();
            GUILayout.Space(ColGap);
            GUILayout.BeginVertical(GUILayout.Width(ColR));
            GUILayout.Label("Angle-Modus", bold);
            p.angleStrength = Row("Angle Strength", p.angleStrength, 0f, 200f, 1f, "F0", lab, btn, Whole, 106f, 96f, 44f, true);
            p.angleLimit = Row("Angle Limit", p.angleLimit, 10f, 85f, 1f, "F0", lab, btn, Degrees, 106f, 96f, 44f, true);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.Label("Gleiche Skala und gleiche Slider-Formeln wie Betaflight 4.5. Zu hohes D oder P lässt die Drohne schwingen – wie in echt.", small);
        }

        /// <summary>One tuning slider, shown like in the Configurator (1.00 = 100). True when it was moved.</summary>
        bool Slider(string label, ref float value, GUIStyle lab, GUIStyle btn)
        {
            float nv = Row(label, value, 0f, 200f, 5f, "F0", lab, btn, Hundredths, 200f, 92f, 38f, true);
            if (nv == value) return false;
            value = nv;
            return true;
        }

        /// <summary>One number of the PID table: a text field, or a plain box when the sliders own the value.</summary>
        float Cell(float v, float max, bool editable)
        {
            string text = v.ToString("F0", CultureInfo.InvariantCulture);
            if (!editable)
            {
                GUILayout.Label(text, cellRo, GUILayout.Width(CellW), GUILayout.Height(24));
                return v;
            }
            string s = GUILayout.TextField(text, 4, cellEdit, GUILayout.Width(CellW), GUILayout.Height(24));
            if (s == text) return v;
            float nv;
            if (s.Trim().Length == 0) nv = 0f;
            else if (!float.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out nv)) return v;
            nv = Mathf.Clamp(nv, 0f, max);
            if (nv != v) statsDirty = true;
            return nv;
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

        /// <summary>
        /// Label, slider, value, − and + buttons. Returns the new value. The widths are for the narrow rows of the
        /// two-column tabs; showOnly prints just the Configurator-style value instead of "raw (shown)".
        /// </summary>
        float Row(string label, float v, float min, float max, float step, string fmt, GUIStyle lab, GUIStyle btn,
            Func<float, string> show = null, float labelW = 190f, float sliderW = 280f, float valueW = 150f, bool showOnly = false)
        {
            float before = v;
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, lab, GUILayout.Width(labelW));
            float nv = GUILayout.HorizontalSlider(v, min, max, GUILayout.Width(sliderW));
            if (Mathf.Abs(nv - v) > 1e-6f) v = Mathf.Round(nv / step) * step;
            string text = showOnly && show != null ? show(v) : v.ToString(fmt) + (show != null ? "  (" + show(v) + ")" : "");
            GUILayout.Label(text, lab, GUILayout.Width(valueW));
            if (GUILayout.Button("−", btn, GUILayout.Width(showOnly ? 24 : 30))) v -= step;
            if (GUILayout.Button("+", btn, GUILayout.Width(showOnly ? 24 : 30))) v += step;
            GUILayout.EndHorizontal();
            float result = Mathf.Clamp((float)Math.Round(v, 3), min, max);
            if (result != before) statsDirty = true;
            return result;
        }
    }
}
