using System;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>The Esc menu: sidebar with sections, the chosen section on the right. Pure IMGUI, drawn by SimManager.OnGUI.</summary>
    public sealed partial class SettingsMenu
    {
        // wiring, set by SimManager
        public QuadSpec[] presets;
        public QuadSpec[] specs;      // the pilot's current setups (workshop values), same order as presets
        public int current;
        public CameraRig rig;
        public VideoFeed feed;
        public RadioInput radio;
        public CalibrationWizard wizard;
        public Osd osd;
        public string attribution;
        public Action<int> selectDrone;
        /// <summary>Set the current drone's throttle curve so it hovers at this stick percentage (SimManager).</summary>
        public Action<int> setHoverStick;
        public Action openWorkshop, resetHere, resetStart, close, cameraChanged;
        public StartPointManager startPoints;
        public ScreenRecorder recorder;
        public Action setStartHere, resetAllStarts;
        public Action<int> selectStart, removeStart;
        /// <summary>A text field of the menu has the keyboard: hotkeys rest (read by SimManager).</summary>
        public bool TextEditing { get; private set; }

        static readonly string[] Sections = { "Karte", "Fliegen", "Startpunkte", "Schaden", "Grafik", "Kamera", "Funke", "Belegung", "Aufnahme", "Anzeige", "Hilfe" };
        public static int IndexOf(string name) => Array.IndexOf(Sections, name);
        const float W = 1000f, H = 640f, SideW = 214f, BodyH = 452f;
        public int section = 1;    // the sidebar's chosen section (the photo mode opens the menu on one); the menu opens on "Fliegen"
        readonly Vector2[] scroll = new Vector2[Sections.Length];

        /// <summary>Photo mode only: scroll the current page by this many pixels and open the range detail of an action.</summary>
        public void PhotoScroll(float y) { scroll[section] = new Vector2(0, y); }
        public void PhotoSelect(string action) { selAction = action ?? ""; }
        MenuStyle S;
        bool deadbandDirty;
        QuadSpec statSpec;
        SetupStats stats;

        public void Draw()
        {
            S = MenuStyle.Get();
            // scale the whole menu to the window: smaller windows shrink it, big or high-resolution windows enlarge it (menu size setting)
            float sc = MenuPrefs.MenuScale(W, H, Screen.width, Screen.height);
            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
            float sw = Screen.width / sc, sh = Screen.height / sc;
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(0, 0, sw, sh), S.DimTex);   // dim the scene behind the panel
            var r = new Rect((sw - W) / 2, (sh - H) / 2, W, H);
            GUI.Box(r, GUIContent.none, S.Panel);

            DrawSidebar(new Rect(r.x + 8, r.y + 8, SideW, H - 16));

            float cx = r.x + SideW + 8 + MenuStyle.Pad, cw = W - SideW - 8 - MenuStyle.Pad * 2;
            GUILayout.BeginArea(new Rect(cx, r.y + 24, cw, H - 48));
            string focused = GUI.GetNameOfFocusedControl();
            TextEditing = focused == "rename" || focused == "recpath";
            if (Sections[section] == "Karte")
            {
                // the map page lays itself out with rectangles, over the whole body
                var mapRect = GUILayoutUtility.GetRect(cw, 524f, GUILayout.Width(cw), GUILayout.Height(524f));
                SecMapPage(mapRect);
            }
            else
            {
                Header(section);
                scroll[section] = GUILayout.BeginScrollView(scroll[section], false, false, GUIStyle.none, GUIStyle.none, GUILayout.Height(BodyH));
                switch (Sections[section])
                {
                    case "Fliegen": SecFly(); break;
                    case "Startpunkte": SecStartPoints(); break;
                    case "Schaden": SecDamage(); break;
                    case "Grafik": SecGraphics(); break;
                    case "Kamera": SecCamera(); break;
                    case "Funke": SecRadio(); break;
                    case "Belegung": SecBindings(); break;
                    case "Aufnahme": SecRecord(); break;
                    case "Anzeige": SecDisplay(); break;
                    case "Hilfe": SecHelp(); break;
                }
                GUILayout.EndScrollView();
            }
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (!string.IsNullOrEmpty(attribution)) GUILayout.Label(attribution, S.Footer, GUILayout.Width(cw - 200));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Weiter fliegen", S.ButtonPrimary, GUILayout.Width(190), GUILayout.Height(42))) { GUI.FocusControl(null); close(); }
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
            string drone = presets != null && current >= 0 && current < presets.Length ? presets[current].displayName : "";
            int paren = drone.IndexOf(" (");
            if (paren > 0) drone = drone.Substring(0, paren);
            GUILayout.Label(SceneManager.GetActiveScene().name + "  ·  " + drone, S.HintInline);
            GUILayout.Space(10);
            for (int i = 0; i < Sections.Length; i++)
            {
                if (GUILayout.Button(Sections[i], i == section ? S.SideItemOn : S.SideItem, GUILayout.Height(37))) section = i;
                if (i == section && Event.current.type == EventType.Repaint)
                {
                    var b = GUILayoutUtility.GetLastRect();
                    GUI.DrawTexture(new Rect(b.x, b.y + 9, 3f, b.height - 18f), S.AccentTex);   // accent bar of the open section
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Esc schließt das Menü", S.Hint);
            if (GUILayout.Button("Beenden", S.Button, GUILayout.Height(34))) Application.Quit();
            GUILayout.EndArea();
        }

        static readonly string[] Blurb =
        {
            "Der ganze Kartenausschnitt mit Legende: was es wo zu entdecken gibt.",
            "Spielort, Drohne und Startposition.",
            "Wo die Drohne startet: Orte der Karte, eigene Punkte, Neustart.",
            "Ob Aufprälle Folgen haben: Props brechen, der Rahmen reißt.",
            "Bildqualität, Bildrate und Anzeige der Frames pro Sekunde.",
            "Kamerawinkel, Sichtfeld und das Videosignal der Brille.",
            "Live-Monitor der Sticks und Schalter, Einrichten der Funke.",
            "Jede Aktion auf einen Schalter oder Taster der Funke und auf eine Taste legen.",
            "Das Spielbild als Video speichern: Bildrate, OSD und Speicherort.",
            "Fenster und Einblendungen.",
            "Alle Tasten auf einen Blick.",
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
            Group("Spielort");
            Card(() =>
            {
                Row("Spielort laden", () =>
                {
                    foreach (var map in new[] { "Wiese", "Koblenz" })
                    {
                        bool can = Application.CanStreamedLevelBeLoaded(map);
                        bool active = SceneManager.GetActiveScene().name == map;
                        GUI.enabled = can && !active;
                        if (GUILayout.Button(map == "Wiese" ? "Testwiese" : "Koblenz Altstadt", active ? S.SegOn : S.SegOff, GUILayout.Height(30), GUILayout.ExpandWidth(true)))
                        { Time.timeScale = 1f; SceneManager.LoadScene(map); }
                        GUI.enabled = true;
                    }
                });
            });
            Group("Drohne");
            Card(() =>
            {
                const int perRow = 3;   // five models do not fit in one row of this panel: three per row
                for (int row = 0; row * perRow < presets.Length; row++)
                {
                    GUILayout.BeginHorizontal(GUILayout.Height(40));
                    for (int i = row * perRow; i < Mathf.Min(presets.Length, (row + 1) * perRow); i++)
                        if (GUILayout.Button(presets[i].displayName, i == current ? S.SegOn : S.SegOff, GUILayout.Height(34), GUILayout.ExpandWidth(true))) selectDrone(i);
                    GUILayout.EndHorizontal();
                }
                Divider();
                DroneStats();
                Divider();
                Row("Schweben bei", () =>
                {
                    GUILayout.Label("Stick-Stellung zum Schweben", S.HintInline);
                    GUILayout.FlexibleSpace();
                    foreach (int p in Workshop.HoverPresets)
                    {
                        bool on = Mathf.Abs(stats.hoverThrottlePct - p) < 1f;
                        if (GUILayout.Button(p + " %", on ? S.SegOn : S.SegOff, GUILayout.Width(64), GUILayout.Height(30)))
                        { setHoverStick?.Invoke(p); statSpec = null; }
                    }
                });
                Divider();
                Row("Werkstatt (G)", () =>
                {
                    GUILayout.Label("Teile, Rates, PIDs, Betaflight-Import", S.HintInline);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Öffnen", S.Button, GUILayout.Width(100), GUILayout.Height(30))) openWorkshop();
                });
            });
            Group("Position");
            Card(() =>
            {
                Row("Zurücksetzen", () =>
                {
                    if (GUILayout.Button("Hier aufstellen (" + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.Restart)) + ")", S.Button, GUILayout.Height(30), GUILayout.ExpandWidth(true))) resetHere();
                    GUILayout.Space(6);
                    if (GUILayout.Button("Zum Startpunkt (2x " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.Restart)) + ")", S.Button, GUILayout.Height(30), GUILayout.ExpandWidth(true))) resetStart();
                });
            });
        }

        /// <summary>Four figures of the chosen drone as the pilot has set it up (workshop values).</summary>
        void DroneStats()
        {
            var spec = CurrentSpec();
            if (spec == null) return;
            if (!ReferenceEquals(spec, statSpec))
            {
                statSpec = spec;
                try { stats = SetupStats.Of(spec); } catch (Exception) { stats = default; }
            }
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            Chip("Gewicht", stats.allUpWeightG.ToString("0") + " g");
            Chip("Schub/Gewicht", stats.thrustToWeight.ToString("0.0"));
            Chip("Schwebegas", stats.hoverThrottlePct.ToString("0") + " %");
            Chip("Max. Rate", Mathf.Max(stats.maxRollRate, stats.maxPitchRate).ToString("0") + " °/s");
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
        }

        QuadSpec CurrentSpec()
        {
            if (specs != null && current >= 0 && current < specs.Length && specs[current] != null) return specs[current];
            return presets != null && current >= 0 && current < presets.Length ? presets[current] : null;
        }

        void SecDamage()
        {
            Group("Crash");
            bool on = SetupStore.DamageEnabled;
            Card(() =>
            {
                bool now = on;
                Row("Schaden aktiv", () =>
                {
                    GUILayout.Label(on ? "Props brechen, der Rahmen reißt" : "Aufprälle bleiben folgenlos", S.HintInline);
                    GUILayout.FlexibleSpace();
                    now = Switch(on);
                });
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
                var spec = CurrentSpec();
                string txt = spec != null && spec.prop.breakable
                    ? $"Alle Props brechen ab ca. {DamageRules.CrashThreshold(spec.frame.crashSpeed, SetupStore.ImpactSensitivity) * 3.6f:F0} km/h Aufprallgeschwindigkeit, ein einzelner Prop ab etwa 60 % davon. Höher = empfindlicher."
                    : "Diese Drohne hat geschützte Props (Ducts), sie brechen ohnehin nicht.";
                GUILayout.Label(txt, S.Hint);
            }
        }

        void SecGraphics()
        {
            Group("Tageszeit");
            Card(() =>
            {
                Row("Licht (N)", () =>
                {
                    int t = Segmented(Look.Night ? 1 : 0, new[] { "Tag", "Nacht" });
                    if ((t == 1) != Look.Night) Look.SetNight(t == 1);
                });
            });
            GUILayout.Label("Nacht: Mondlicht, beleuchtete Fenster und Laternen, Spiegelungen im Wasser.", S.Hint);
            Group("Bildqualität");
            Card(() =>
            {
                Row("Grafikstufe", () =>
                {
                    int ql = Segmented(Quality.Level, Quality.Names);
                    if (ql != Quality.Level) Quality.Set(ql);
                });
                Divider();
                Row("Kantenglättung", () =>
                {
                    int aa = Segmented((int)Quality.AaChoice, Quality.AaNames);
                    if (aa != (int)Quality.AaChoice) Quality.SetAa((Quality.Aa)aa);
                });
                Divider();
                Row("Adaptive Auflösung", () =>
                {
                    GUILayout.Label("hält 60 FPS", S.HintInline);
                    GUILayout.FlexibleSpace();
                    bool ad = AdaptiveResolution.Enabled;
                    bool nad = Switch(ad);
                    if (nad != ad) AdaptiveResolution.Enabled = nad;
                });
            });
            GUILayout.Label("Performance ist am schnellsten, Balanced hält 60 FPS auf dem MacBook Air, High zeigt Schatten, Wolken, " +
                            "Spiegelungen und Wasser in voller Qualität, Ultra noch weitere Schatten für schnelle Macs, Cinematic ist für " +
                            "Bilder und Filme (rechnet mehr Pixel, darf langsam sein). Kantenglättung Auto nimmt die der Stufe (High: TAA, " +
                            "glättet auch Leitungen, Geländer und Laub; MSAA ist im Flug am schärfsten, flimmert aber an feinen Linien). " +
                            "Adaptive Auflösung rechnet das Bild kurz etwas kleiner, wenn es sonst ruckeln würde.", S.Hint);
            Group("Bildrate");
            Card(() =>
            {
                bool vs = MenuPrefs.VSync;
                Row("Vertikale Synchronisation", () =>
                {
                    GUILayout.Label("verhindert Reißen im Bild", S.HintInline);
                    GUILayout.FlexibleSpace();
                    bool nv = Switch(vs);
                    if (nv != vs) MenuPrefs.VSync = nv;
                });
                if (!MenuPrefs.VSync)
                {
                    Divider();
                    Row("Bildraten-Limit", () =>
                    {
                        int[] limits = { 0, 60, 120 };
                        string[] names = { "Unbegrenzt", "60", "120" };
                        int idx = Array.IndexOf(limits, MenuPrefs.FpsLimit);
                        int ni = Segmented(idx < 0 ? 0 : idx, names);
                        if (ni != idx) MenuPrefs.FpsLimit = limits[ni];
                    });
                }
                Divider();
                Row("FPS anzeigen", () =>
                {
                    GUILayout.FlexibleSpace();
                    bool f = MenuPrefs.ShowFps;
                    bool nf = Switch(f);
                    if (nf != f) MenuPrefs.ShowFps = nf;
                });
            });
            GUILayout.Label("Für die geringste Verzögerung: V-Sync aus und das Limit auf 120.", S.Hint);
        }

        void SecCamera()
        {
            Group("Drohnenkamera");
            Card(() =>
            {
                float tilt = Mathf.Round(Slider("Kamera-Winkel", rig.tiltDeg, 0f, 70f, 1f, rig.tiltDeg.ToString("F0") + "°"));
                if (tilt != rig.tiltDeg) { rig.tiltDeg = tilt; cameraChanged(); }
                Row("Schnellwahl", () =>
                {
                    foreach (int a in new[] { 0, 10, 20, 30, 40, 50 })
                        if (GUILayout.Button(a + "°", Mathf.Approximately(rig.tiltDeg, a) ? S.SegOn : S.SegOff, GUILayout.Height(28), GUILayout.MinWidth(44)))
                        { rig.tiltDeg = a; cameraChanged(); }
                });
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
                    GUILayout.Label("durch Entfernung und Gebäude", S.HintInline);
                    GUILayout.FlexibleSpace();
                    bool sl = Switch(feed.signalLoss);
                    if (sl != feed.signalLoss) feed.SetSignalLoss(sl);
                });
            });
        }

        void SecRadio()
        {
            var st = radio.Sticks;
            Group("Live-Monitor");
            Card(() =>
            {
                GUILayout.Space(10);
                GUILayout.BeginHorizontal();
                Gimbal(st.Yaw, st.Throttle * 2f - 1f);
                GUILayout.Space(18);
                GUILayout.BeginVertical();
                Bar("Gas", st.Throttle, false);
                Bar("Gieren", st.Yaw, true);
                Bar("Rollen", st.Roll, true);
                Bar("Nicken", st.Pitch, true);
                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                Lamp("SCHARF", radio.ArmSwitch);
                Lamp("ANGLE", radio.AngleSwitch);
                Lamp("TURTLE", radio.TurtleSwitch);
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(18);
                Gimbal(st.Roll, st.Pitch);
                GUILayout.EndHorizontal();
                GUILayout.Space(10);
            });
            Group("Eingabegerät");
            Card(() =>
            {
                string dev = radio.Device != null ? radio.Device.displayName : "keine";
                Row("Aktuell", () =>
                {
                    GUILayout.Label(radio.UsingKeyboard ? "Tastatur (Gerät: " + dev + ")" : radio.Profile.deviceName, S.Value);
                });
                Divider();
                Row("Funke", () =>
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Funke einrichten", S.Button, GUILayout.Width(190), GUILayout.Height(30))) wizard.Begin();
                });
                Divider();
                Row("Belegung", () =>
                {
                    GUILayout.Label("Turtle, Neustart, Aufnahme und mehr", S.HintInline);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Öffnen", S.Button, GUILayout.Width(190), GUILayout.Height(30))) section = IndexOf("Belegung");
                });
                if (!radio.UsingKeyboard)
                {
                    Divider();
                    float db = radio.Profile.deadband;
                    float nd = Slider("Stick-Totzone", db, 0f, 0.1f, 0.005f, (db * 100f).ToString("0.0") + " %");
                    if (!Mathf.Approximately(nd, db)) { radio.Profile.deadband = nd; deadbandDirty = true; }
                    if (deadbandDirty && Event.current.type == EventType.MouseUp)
                    {
                        deadbandDirty = false;
                        try { RadioInput.SaveProfile(radio.Profile); } catch (Exception e) { Debug.LogWarning("Radio profile not saved: " + e.Message); }
                    }
                }
            });
        }

        void SecDisplay()
        {
            Group("Menü");
            Card(() =>
            {
                float ms = MenuPrefs.MenuSize;
                float nms = Slider("Menügröße", ms, MenuPrefs.MinMenuSize, MenuPrefs.MaxMenuSize, 0.05f, Mathf.RoundToInt(ms * 100f) + " %");
                if (!Mathf.Approximately(nms, ms)) MenuPrefs.MenuSize = nms;
            });
            Group("Einblendungen");
            Card(() =>
            {
                Row("OSD (O)", () =>
                {
                    GUILayout.Label("Akku, Gas, Zeit und Warnungen im Bild", S.HintInline);
                    GUILayout.FlexibleSpace();
                    osd.visible = Switch(osd.visible);
                });
                Divider();
                Row("FPS anzeigen", () =>
                {
                    GUILayout.FlexibleSpace();
                    bool f = MenuPrefs.ShowFps;
                    bool nf = Switch(f);
                    if (nf != f) MenuPrefs.ShowFps = nf;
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

        void SecHelp()
        {
            var keys = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>();
            foreach (var a in Actions.All)
            {
                string k = RadioInput.KeyLabel(RadioInput.Keys.Get(a.id));
                if (k.Length == 0 || a.kind == ActionKind.State) continue;
                keys.Add(new System.Collections.Generic.KeyValuePair<string, string>(k, ShortLabel(a)));
            }
            keys.Add(new System.Collections.Generic.KeyValuePair<string, string>("1 2 3", "Drohne direkt wählen"));
            int half = (keys.Count + 1) / 2;
            GUILayout.BeginHorizontal();
            for (int col = 0; col < 2; col++)
            {
                GUILayout.BeginVertical(GUILayout.Width(350));
                Group(col == 0 ? "Tastatur" : "Weitere Tasten");
                int from = col == 0 ? 0 : half, to = col == 0 ? half : keys.Count;
                Card(() => { for (int i = from; i < to; i++) Key(keys[i].Key, keys[i].Value); });
                GUILayout.EndVertical();
                if (col == 0) GUILayout.Space(14);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Tasten und Funke ändern: Belegung. Ohne Funke: W S Gas, A D Gieren, Pfeiltasten Rollen und Nicken, " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.Arm)) + " scharf, " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.Angle)) + " Angle und Acro, " + RadioInput.KeyLabel(RadioInput.Keys.Get(Actions.Turtle)) + " Turtle.", S.Hint);
        }

        static string ShortLabel(ActionInfo a)
        {
            switch (a.id)
            {
                case Actions.Restart: return "Neustart hier, 2x: Startpunkt";
                case Actions.Camera: return "Kamera wechseln";
                case Actions.Map: return "Spielort wechseln";
                case Actions.Overview: return "Karte öffnen";
                case Actions.Drone: return "Nächste Drohne";
                default: return a.label;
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
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.Height(MenuStyle.RowH + 8));
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal(GUILayout.ExpandWidth(true));
            right();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        /// <summary>Slider with a coloured fill up to the thumb and the value on the right.</summary>
        float Slider(string label, float v, float min, float max, float step, string valueText)
        {
            float res = v;
            Row(label, () =>
            {
                var r = GUILayoutUtility.GetRect(0, 18, GUILayout.ExpandWidth(true), GUILayout.Height(18));
                if (Event.current.type == EventType.Repaint)
                {
                    var groove = new Rect(r.x + 4, r.center.y - 3, r.width - 8, 6);
                    S.TrackBar.Draw(groove, GUIContent.none, false, false, false, false);
                    float fw = Mathf.InverseLerp(min, max, v) * (r.width - 18f) + 5f;     // up to the centre of the thumb
                    if (fw > 6f) S.Fill.Draw(new Rect(groove.x, groove.y, fw, groove.height), GUIContent.none, false, false, false, false);
                }
                float nv = GUI.HorizontalSlider(r, v, min, max, S.SliderClear, S.Thumb);
                res = Mathf.Round(nv / step) * step;
                GUILayout.Label(valueText, S.Value, GUILayout.Width(MenuStyle.ValueW));
            });
            return Mathf.Clamp(res, min, max);
        }

        /// <summary>Pill switch with a knob that sits left (off) or right (on).</summary>
        bool Switch(bool on)
        {
            var r = GUILayoutUtility.GetRect(52, 28, GUILayout.Width(52), GUILayout.Height(28));
            if (Event.current.type == EventType.Repaint)
            {
                (on ? S.TrackOn : S.TrackOff).Draw(r, GUIContent.none, false, false, false, false);
                GUI.DrawTexture(new Rect(on ? r.xMax - 25f : r.x + 3f, r.y + 3f, 22f, 22f), S.KnobTex);
            }
            return GUI.Button(r, GUIContent.none, GUIStyle.none) ? !on : on;
        }

        int Segmented(int selected, string[] names)
        {
            int res = selected;
            for (int i = 0; i < names.Length; i++)
                if (GUILayout.Button(names[i], i == selected ? S.SegOn : S.SegOff, GUILayout.Height(30), GUILayout.ExpandWidth(true), GUILayout.MinWidth(60))) res = i;
            return res;
        }

        void Chip(string label, string value)
        {
            GUILayout.BeginVertical(S.Chip, GUILayout.Width(124));
            GUILayout.Label(value, S.ChipValue);
            GUILayout.Label(label, S.ChipLabel);
            GUILayout.EndVertical();
            GUILayout.Space(10);
        }

        void Lamp(string text, bool on) => GUILayout.Label(text, on ? S.LampOn : S.LampOff, GUILayout.Height(24));

        void Key(string keys, string text)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(30));
            GUILayout.BeginHorizontal(GUILayout.Width(118));
            foreach (var k in keys.Split(' ')) GUILayout.Label(k, S.KeyCap, GUILayout.MinWidth(30), GUILayout.Height(24));
            GUILayout.EndHorizontal();
            GUILayout.Label(text, S.RowLabel, GUILayout.Height(30));
            GUILayout.EndHorizontal();
        }

        Rect Space(float w, float h) => GUILayoutUtility.GetRect(w, h, GUILayout.Width(w), GUILayout.Height(h));

        /// <summary>One stick as a square with crosshair and a dot. x and y in -1..1, up is positive.</summary>
        void Gimbal(float x, float y)
        {
            var r = Space(150, 150);
            if (Event.current.type != EventType.Repaint) return;
            S.Gimbal.Draw(r, GUIContent.none, false, false, false, false);
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, 0.10f);
            GUI.DrawTexture(new Rect(r.center.x - 0.5f, r.y + 10, 1f, r.height - 20), S.WhiteTex);
            GUI.DrawTexture(new Rect(r.x + 10, r.center.y - 0.5f, r.width - 20, 1f), S.WhiteTex);
            GUI.color = old;
            float rad = r.width * 0.5f - 18f;
            var p = new Vector2(r.center.x + Mathf.Clamp(x, -1f, 1f) * rad, r.center.y - Mathf.Clamp(y, -1f, 1f) * rad);
            GUI.DrawTexture(new Rect(p.x - 9, p.y - 9, 18, 18), S.DotTex);
        }

        /// <summary>One channel as a bar. Bipolar bars fill from the centre.</summary>
        void Bar(string label, float v, bool bipolar)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(26));
            GUILayout.Label(label, S.BarLabel, GUILayout.Width(64), GUILayout.Height(26));
            var r = GUILayoutUtility.GetRect(0, 26, GUILayout.ExpandWidth(true), GUILayout.Height(26));
            if (Event.current.type == EventType.Repaint)
            {
                var tr = new Rect(r.x, r.center.y - 4, r.width, 8);
                S.TrackBar.Draw(tr, GUIContent.none, false, false, false, false);
                Rect fr;
                if (bipolar)
                {
                    float t = (Mathf.Clamp(v, -1f, 1f) + 1f) * 0.5f;
                    float mid = tr.center.x, x1 = tr.x + t * tr.width;
                    fr = new Rect(Mathf.Min(mid, x1), tr.y, Mathf.Abs(x1 - mid), tr.height);
                }
                else fr = new Rect(tr.x, tr.y, Mathf.Clamp01(v) * tr.width, tr.height);
                if (fr.width > 6f) S.Fill.Draw(fr, GUIContent.none, false, false, false, false);
            }
            GUILayout.Label((v * 100f).ToString("0") + " %", S.BarValue, GUILayout.Width(52), GUILayout.Height(26));
            GUILayout.EndHorizontal();
        }
    }
}
