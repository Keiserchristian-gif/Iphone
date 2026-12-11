using System;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>The Esc menu: sidebar with sections, the chosen section on the right. Pure IMGUI, drawn by SimManager.OnGUI.</summary>
    public sealed class SettingsMenu
    {
        // wiring, set by SimManager
        public QuadSpec[] presets;
        public int current;
        public CameraRig rig;
        public VideoFeed feed;
        public RadioInput radio;
        public CalibrationWizard wizard;
        public Osd osd;
        public string attribution;
        public Action<int> selectDrone;
        public Action openWorkshop, resetHere, resetStart, close, cameraChanged;

        static readonly string[] Sections = { "Fliegen", "Schaden", "Grafik", "Kamera", "Funke", "Anzeige" };
        const float W = 920f, H = 580f, SideW = 200f;
        public int section;        // the sidebar's chosen section (the photo mode opens the menu on one)
        MenuStyle S;

        public void Draw()
        {
            S = MenuStyle.Get();
            // shrink the whole menu when the window is smaller than the menu (e.g. the Game view on a laptop)
            float sc = Mathf.Min(1f, (Screen.height - 16f) / H, (Screen.width - 16f) / W);
            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
            float sw = Screen.width / sc, sh = Screen.height / sc;
            var r = new Rect((sw - W) / 2, (sh - H) / 2, W, H);
            GUI.Box(r, GUIContent.none, S.Panel);

            DrawSidebar(new Rect(r.x + 8, r.y + 8, SideW, H - 16));

            float cx = r.x + SideW + 8 + MenuStyle.Pad, cw = W - SideW - 8 - MenuStyle.Pad * 2;
            GUILayout.BeginArea(new Rect(cx, r.y + 24, cw, H - 48));
            Header(section);
            switch (section)
            {
                case 0: SecFly(); break;
                case 1: SecDamage(); break;
                case 2: SecGraphics(); break;
                case 3: SecCamera(); break;
                case 4: SecRadio(); break;
                case 5: SecDisplay(); break;
            }
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (!string.IsNullOrEmpty(attribution)) GUILayout.Label(attribution, S.Footer, GUILayout.Width(cw - 200));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Weiter fliegen", S.ButtonPrimary, GUILayout.Width(190), GUILayout.Height(42))) close();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.matrix = oldMatrix;
        }

        // ---------- frame ----------

        void DrawSidebar(Rect r)
        {
            GUI.Box(r, GUIContent.none, S.Sidebar);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 16, r.width - 20, r.height - 28));
            GUILayout.Label("FPV Sim", S.Brand_);
            GUILayout.Label(SceneManager.GetActiveScene().name, S.Hint);
            GUILayout.Space(14);
            for (int i = 0; i < Sections.Length; i++)
                if (GUILayout.Button(Sections[i], i == section ? S.SideItemOn : S.SideItem, GUILayout.Height(40))) section = i;
            GUILayout.FlexibleSpace();
            GUILayout.Label("Esc schließt das Menü", S.Hint);
            if (GUILayout.Button("Beenden", S.Button, GUILayout.Height(34))) Application.Quit();
            GUILayout.EndArea();
        }

        static readonly string[] Blurb =
        {
            "Karte, Drohne und Startposition.",
            "Ob Aufprälle Folgen haben: Props brechen, der Rahmen reißt.",
            "Bildqualität gegen Framerate.",
            "Kamerawinkel, Sichtfeld und das Videosignal der Brille.",
            "Funke oder Tastatur und die Turtle-Taste.",
            "Fenster und Einblendungen.",
        };

        void Header(int i)
        {
            GUILayout.Label(Sections[i], S.Title);
            GUILayout.Space(2);
            GUILayout.Label(Blurb[i], S.Desc);
            GUILayout.Space(14);
        }

        // ---------- sections ----------

        void SecFly()
        {
            Group("Karte");
            Card(() =>
            {
                Row("Karte laden", () =>
                {
                    foreach (var map in new[] { "Wiese", "Koblenz" })
                    {
                        bool can = Application.CanStreamedLevelBeLoaded(map);
                        bool active = SceneManager.GetActiveScene().name == map;
                        GUI.enabled = can && !active;
                        if (GUILayout.Button(map == "Wiese" ? "Testwiese" : "Koblenz Altstadt", active ? S.SegOn : S.SegOff, GUILayout.Height(30)))
                        { Time.timeScale = 1f; SceneManager.LoadScene(map); }
                        GUI.enabled = true;
                    }
                });
            });
            Group("Drohne");
            Card(() =>
            {
                Row("Modell", () =>
                {
                    for (int i = 0; i < presets.Length; i++)
                        if (GUILayout.Button(presets[i].displayName, i == current ? S.SegOn : S.SegOff, GUILayout.Height(30))) selectDrone(i);
                });
                Divider();
                Row("Werkstatt (G)", () =>
                {
                    GUILayout.Label("Teile, Rates, PIDs, Betaflight-Import", S.Hint);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Öffnen", S.Button, GUILayout.Width(100), GUILayout.Height(30))) openWorkshop();
                });
            });
            Group("Position");
            Card(() =>
            {
                Row("Zurücksetzen", () =>
                {
                    if (GUILayout.Button("Hier aufstellen (R)", S.Button, GUILayout.Height(30))) resetHere();
                    GUILayout.Space(6);
                    if (GUILayout.Button("Zum Start (2x R)", S.Button, GUILayout.Height(30))) resetStart();
                });
            });
        }

        void SecDamage()
        {
            Group("Crash");
            bool on = SetupStore.DamageEnabled;
            Card(() =>
            {
                bool now = on;
                Row("Schaden aktiv", () => { GUILayout.FlexibleSpace(); now = Switch(on); });
                if (now != on) SetupStore.DamageEnabled = now;
                if (SetupStore.DamageEnabled)
                {
                    Divider();
                    float s = SetupStore.ImpactSensitivity;
                    float ns = Slider("Aufprall-Empfindlichkeit", s, DamageRules.MinSensitivity, DamageRules.MaxSensitivity, 0.1f, s.ToString("0.0") + "×");
                    if (!Mathf.Approximately(ns, s)) SetupStore.ImpactSensitivity = ns;
                }
            });
            if (!SetupStore.DamageEnabled)
                GUILayout.Label("Aus: Props brechen nicht, der Rahmen reißt nicht. Ein harter Aufprall bleibt ein Aufprall ohne Folgen.", S.Hint);
            else
            {
                var spec = presets[current];
                string txt = spec.prop.breakable
                    ? $"Alle Props brechen ab ca. {DamageRules.CrashThreshold(spec.frame.crashSpeed, SetupStore.ImpactSensitivity) * 3.6f:F0} km/h Aufprallgeschwindigkeit, ein einzelner Prop ab etwa 60 % davon. Höher = empfindlicher."
                    : "Diese Drohne hat geschützte Props (Ducts), sie brechen ohnehin nicht.";
                GUILayout.Label(txt, S.Hint);
            }
        }

        void SecGraphics()
        {
            Group("Bildqualität");
            Card(() =>
            {
                Row("Grafikstufe", () =>
                {
                    int ql = Segmented(Quality.Level, Quality.Names);
                    if (ql != Quality.Level) Quality.Set(ql);
                });
            });
            GUILayout.Label("Niedrig ist am schnellsten, Hoch zeigt Schatten, Wolken und Wasser in voller Qualität.", S.Hint);
        }

        void SecCamera()
        {
            Group("Drohnenkamera");
            Card(() =>
            {
                float tilt = Mathf.Round(Slider("Kamera-Winkel", rig.tiltDeg, 0f, 70f, 1f, rig.tiltDeg.ToString("F0") + "°"));
                if (tilt != rig.tiltDeg) { rig.tiltDeg = tilt; cameraChanged(); }
                Divider();
                float fov = Mathf.Round(Slider("Sichtfeld (FOV)", rig.horizontalFov, 60f, 160f, 1f, rig.horizontalFov.ToString("F0") + "°"));
                if (fov != rig.horizontalFov) { rig.horizontalFov = fov; cameraChanged(); }
            });
            Group("Videosignal");
            Card(() =>
            {
                Row("Video (V)", () =>
                {
                    int vm = Segmented((int)feed.mode, new[] { "HD digital", "Analog" });
                    if (vm != (int)feed.mode) feed.SetMode((VideoMode)vm);
                });
                Divider();
                Row("Signalverlust", () =>
                {
                    GUILayout.Label("durch Entfernung und Gebäude", S.Hint);
                    GUILayout.FlexibleSpace();
                    bool sl = Switch(feed.signalLoss);
                    if (sl != feed.signalLoss) feed.SetSignalLoss(sl);
                });
            });
        }

        void SecRadio()
        {
            string dev = radio.Device != null ? radio.Device.displayName : "keine";
            Group("Eingabegerät");
            Card(() =>
            {
                Row("Aktuell", () =>
                {
                    GUILayout.Label(radio.UsingKeyboard ? "Tastatur (Gerät: " + dev + ")" : radio.Profile.deviceName, S.Value);
                });
            });
            Group("Einrichten");
            Card(() =>
            {
                Row("Funke", () =>
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Funke einrichten", S.Button, GUILayout.Width(190), GUILayout.Height(30))) wizard.Begin();
                });
                Divider();
                Row("Turtle-Schalter", () =>
                {
                    GUILayout.FlexibleSpace();
                    GUI.enabled = !radio.UsingKeyboard;
                    if (GUILayout.Button("Festlegen", S.Button, GUILayout.Width(190), GUILayout.Height(30))) wizard.BeginTurtleOnly();
                    GUI.enabled = true;
                });
            });
        }

        void SecDisplay()
        {
            Group("Einblendungen");
            Card(() =>
            {
                Row("OSD (O)", () =>
                {
                    GUILayout.FlexibleSpace();
                    osd.visible = Switch(osd.visible);
                });
            });
            if (!Application.isEditor)
            {
                Group("Fenster");
                Card(() =>
                {
                    Row("Darstellung", () =>
                    {
                        bool full = Screen.fullScreen;
                        int m = Segmented(full ? 1 : 0, new[] { "Fenster", "Vollbild" });
                        if (m != (full ? 1 : 0)) Screen.fullScreen = m == 1;
                    });
                });
            }
        }

        // ---------- building blocks ----------

        void Group(string title) => GUILayout.Label(title.ToUpperInvariant(), S.GroupTitle);

        void Card(Action rows)
        {
            GUILayout.BeginVertical(S.Card);
            rows();
            GUILayout.EndVertical();
        }

        void Divider() => GUILayout.Box(GUIContent.none, S.Divider, GUILayout.Height(1), GUILayout.ExpandWidth(true));

        /// <summary>Label on the left, the control on the right.</summary>
        void Row(string label, Action right)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(MenuStyle.RowH + 8));
            GUILayout.Label(label, S.RowLabel, GUILayout.Width(MenuStyle.LabelW), GUILayout.Height(MenuStyle.RowH + 8));
            GUILayout.BeginVertical();
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            right();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        float Slider(string label, float v, float min, float max, float step, string valueText)
        {
            float res = v;
            Row(label, () =>
            {
                float nv = GUILayout.HorizontalSlider(v, min, max, S.Slider, S.Thumb, GUILayout.ExpandWidth(true));
                res = Mathf.Round(nv / step) * step;
                GUILayout.Label(valueText, S.Value, GUILayout.Width(MenuStyle.ValueW));
            });
            return Mathf.Clamp(res, min, max);
        }

        bool Switch(bool on)
        {
            if (GUILayout.Button(on ? "AN" : "AUS", on ? S.SwitchOn : S.SwitchOff, GUILayout.Width(80), GUILayout.Height(30))) return !on;
            return on;
        }

        int Segmented(int selected, string[] names)
        {
            int res = selected;
            for (int i = 0; i < names.Length; i++)
                if (GUILayout.Button(names[i], i == selected ? S.SegOn : S.SegOff, GUILayout.Height(30), GUILayout.MinWidth(90))) res = i;
            return res;
        }
    }
}
