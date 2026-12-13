using FPVSim.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>Entry point: spawns the drone, wires input, camera, OSD, and the pause menu.</summary>
    public class SimManager : MonoBehaviour
    {
        public Transform spawnPoint;
        public Vector3 losCameraPosition = new Vector3(-3f, 1.7f, -6f);
        [TextArea] public string attribution = "";

        QuadSpec[] presets;     // built-in drones (factory state)
        SetupData[] setups;     // the player's workshop setups, one per drone
        QuadSpec[] specs;       // what actually flies: preset + setup
        int current;
        Workshop workshop;
        VideoFeed feed;
        bool cameraDirty;
        QuadController quad;
        RadioInput radio;
        CalibrationWizard wizard;
        CameraRig rig;
        Osd osd;
        bool menuOpen, helpOpen;
        SettingsMenu menu;
        StartPointManager startPoints;
        ScreenRecorder recorder;
        readonly RestartTap tap = new RestartTap();
        bool osdHiddenByRecorder, osdWasVisible;
        bool fixedStart;        // benchmark, photos and film always start from the scene's own spawn

        void Awake()
        {
            Time.fixedDeltaTime = 0.001f;           // 1 kHz physics and flight controller
            Time.maximumDeltaTime = 0.05f;
            MenuPrefs.Apply();                      // V-Sync on and no frame limit unless the pilot changed it in the menu
            if ((Benchmark.Requested || (PhotoTour.Requested && !PhotoTour.Meadow) || (Kino.Requested && Kino.NeedsCity)) && Benchmark.RedirectToCity()) { enabled = false; return; }   // benchmark and photos run in Koblenz

            presets = Presets.All();
            setups = new SetupData[presets.Length];
            specs = new QuadSpec[presets.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                setups[i] = SetupStore.Load(presets[i]);
                try { specs[i] = setups[i].Build(); }
                catch (System.Exception e)
                {
                    Debug.LogWarning("FPV Sim: Setup für " + presets[i].id + " defekt, Werkseinstellung: " + e.Message);
                    setups[i] = SetupData.From(presets[i]);
                    specs[i] = presets[i];
                }
            }
            current = Mathf.Clamp(PlayerPrefs.GetInt("fpvsim.drone", 2), 0, presets.Length - 1);

            fixedStart = Benchmark.Requested || PhotoTour.Requested || Kino.Requested;
            startPoints = new StartPointManager();
            startPoints.Load(spawnPoint, transform.position);
            radio = gameObject.AddComponent<RadioInput>();
            recorder = gameObject.AddComponent<ScreenRecorder>();
            recorder.started = OnRecordStarted;
            recorder.stopped = OnRecordStopped;
            wizard = gameObject.AddComponent<CalibrationWizard>();
            wizard.radio = radio;
            workshop = gameObject.AddComponent<Workshop>();
            workshop.onApply = ApplySetup;

            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            Look.Setup(cam);
            Look.RefreshAmbient();
            Quality.Init();
            if (!fixedStart)     // Benchmark, Fototour und Kino ohne Tageszeit und Umgebungsklang (Messungen bleiben gleich)
            {
                try { TageszeitSteuerung.Erzeugen(gameObject); Umgebung.Erzeugen(gameObject, cam.transform); }
                catch (System.Exception e) { Debug.LogWarning("Tageszeit/Umgebung: " + e.Message); }
            }
            rig = cam.gameObject.GetComponent<CameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<CameraRig>();
            rig.cam = cam;
            rig.losPosition = losCameraPosition;

            osd = gameObject.AddComponent<Osd>();
            osd.radio = radio;
            osd.rig = rig;
            feed = gameObject.AddComponent<VideoFeed>();
            feed.rig = rig;
            feed.pilotPosition = losCameraPosition;
            osd.feed = feed;

            menu = new SettingsMenu
            {
                presets = presets, specs = specs, rig = rig, feed = feed, radio = radio, wizard = wizard, osd = osd, attribution = attribution,
                selectDrone = i => { SaveCameraIfChanged(); Spawn(i); menuOpen = false; },
                openWorkshop = OpenWorkshop,
                setHoverStick = SetHoverStick,
                resetHere = () => { DoRestart(RestartKind.Here); menuOpen = false; },
                resetStart = () => { DoRestart(RestartKind.Start); menuOpen = false; },
                startPoints = startPoints, recorder = recorder,
                setStartHere = () => SetStartHere(),
                selectStart = i => { startPoints.List.SetActive(i); startPoints.Save(); startPoints.ShowActiveMarker(quad.Spec, 5f); },
                removeStart = i => { startPoints.List.Remove(i); startPoints.Save(); },
                resetAllStarts = () => { startPoints.ResetAll(transform.position); Toast.Show("Startpunkte zurückgesetzt"); },
                close = () => menuOpen = false,
                cameraChanged = () => cameraDirty = true,
                playerPose = MapPose,
                startAtMapPlace = StartAtMapPlace,
            };

            Spawn(current);
            if (!PhotoTour.Requested && !Kino.Requested && !HasNoWarmup()) ShaderWarmup.Begin(this, rig.cam);
            if (Kino.Requested)
            {
                var k = gameObject.AddComponent<Kino>();
                k.cam = rig.cam; k.sim = this;
                return;
            }
            if (PhotoTour.Requested)
            {
                gameObject.AddComponent<PhotoTour>().cam = rig.cam;
                return;
            }
            if (Benchmark.Requested)
            {
                var b = gameObject.AddComponent<Benchmark>();
                b.quad = quad; b.rig = rig;
                return;
            }
            if (radio.UsingKeyboard && RadioInput.CandidateDevices().Count > 0) wizard.Begin();
        }

        /// <summary>Where the drone starts: the active start point of the map (benchmark, photos and film: the scene's own spawn).</summary>
        static bool HasNoWarmup()
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-noWarmup") return true;
            return false;
        }

        void StartPose(QuadSpec s, out Vector3 pos, out Quaternion rot)
        {
            var p = fixedStart ? null : startPoints.List.Active;
            if (p == null)
            {
                pos = (spawnPoint ? spawnPoint.position : transform.position) + Vector3.up * (s.frame.height * 0.5f + 0.03f);
                rot = spawnPoint ? Quaternion.Euler(0f, spawnPoint.eulerAngles.y, 0f) : Quaternion.identity;
                return;
            }
            startPoints.Resolve(p, s, out pos, out rot, out string note);
            if (note.Length > 0) Toast.Show(note, 3.5f, true);
        }

        void Spawn(int index, bool remember = true)
        {
            current = index;
            if (remember) PlayerPrefs.SetInt("fpvsim.drone", index);
            if (quad != null) Destroy(quad.gameObject);
            var spec = specs[index];

            var go = new GameObject("Quad " + spec.displayName) { layer = 2 }; // Ignore Raycast: own ground probe skips it
            StartPose(spec, out var sp0, out var sr0);
            go.transform.SetPositionAndRotation(sp0, sr0);
            var rb = go.AddComponent<Rigidbody>();
            var col = go.AddComponent<BoxCollider>();
            float span = spec.frame.motorOffsetX * 2f + spec.prop.diameter;
            col.size = new Vector3(span, spec.frame.height, spec.frame.motorOffsetZ * 2f + spec.prop.diameter);
            col.center = new Vector3(0f, spec.frame.height * 0.3f, 0f);
            col.material = new PhysicsMaterial("quad")
            {
                bounciness = spec.frame.bounciness,
                dynamicFriction = 0.4f,
                staticFriction = 0.5f,
                bounceCombine = PhysicsMaterialCombine.Maximum,
            };
            quad = go.AddComponent<QuadController>();
            quad.Init(spec, radio);
            go.AddComponent<QuadVisual>().Build(quad);
            rig.Attach(quad);
            osd.quad = quad;
            osd.setup = setups[current];
            feed.quad = quad;
        }

        /// <summary>
        /// Photo mode only (called by PhotoTour, never in a normal run): the drone with this preset id stands still on
        /// the ground at x/z, nose to yaw degrees. Not remembered as the player's choice. Returns the new quad.
        /// </summary>
        public QuadController PhotoDrone(string id, float x, float z, float yaw)
        {
            int index = System.Array.FindIndex(presets, p => p.id == id);
            if (index < 0) { Debug.LogError("FPV Sim: Fotomodus – unbekannte Drohne " + id); return null; }
            Spawn(index, false);
            var s = quad.Spec;
            float ground = Physics.Raycast(new Vector3(x, 50f, z), Vector3.down, out var hit, 200f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
            quad.Body.isKinematic = true;
            quad.transform.SetPositionAndRotation(new Vector3(x, ground + 0.2f * s.frame.height + 0.002f, z), Quaternion.Euler(0f, yaw, 0f));
            return quad;
        }

        /// <summary>Photo mode only: the menu open on the section with this name ("Fliegen", "Belegung" ...), or closed with null.</summary>
        public void PhotoMenu(string section, float scrollY = 0f, string select = null)
        {
            if (section != null) { menu.section = Mathf.Max(0, SettingsMenu.IndexOf(section)); menu.PhotoScroll(scrollY); menu.PhotoSelect(select); }
            menuOpen = section != null;
        }

        /// <summary>The drone's place for the map page (called only while that page is drawn): position, heading, height above the ground below.</summary>
        PlayerPose MapPose() => MapPoseOf(quad);

        static PlayerPose MapPoseOf(QuadController q)
        {
            var r = new PlayerPose();
            if (q == null) return r;
            var t = q.transform; var p = t.position;
            var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(t.up, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            r.valid = true; r.x = p.x; r.y = p.y; r.z = p.z;
            r.yaw = (Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg + 360f) % 360f;
            r.agl = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 3000f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, p.y - hit.point.y - q.Spec.frame.height * 0.5f) : Mathf.Max(0f, p.y);
            return r;
        }

        /// <summary>"Dorthin starten" of the map page: through the same start point system as the menu's start points (the active one stays).</summary>
        void StartAtMapPlace(StartPoint p, string name)
        {
            if (quad == null || p == null) return;
            startPoints.Resolve(p, quad.Spec, out var pos, out var rot, out string note);
            quad.ResetTo(pos, rot);
            Toast.Show("Gestartet: " + name + (note.Length > 0 ? "  (" + note + ")" : ""), 3.2f);
            menuOpen = false;
        }

        /// <summary>Photo mode only: the map page's state (zoom 0 with a selected entry keeps the view that selecting gives).</summary>
        public void PhotoMap(float zoom, float x, float z, string select, string cats, bool aerial, bool names, bool whole) => menu.PhotoMap(zoom, x, z, select, cats, aerial, names, whole);

        /// <summary>Photo mode only: where "Dorthin starten" would put the drone (through the start point system); false when the entry has no start.</summary>
        public bool PhotoResolve(StartPoint p, out Vector3 pos, out Quaternion rot, out string note)
        {
            pos = default; rot = Quaternion.identity; note = "";
            if (quad == null || p == null) return false;
            startPoints.Resolve(p, quad.Spec, out pos, out rot, out note);
            return true;
        }

        /// <summary>Photo mode only: a start point marker at this place for the next pictures.</summary>
        public void PhotoMarker(Vector3 groundPos, string name) { photoMarker = true; startPoints.ShowMarker(groundPos, name, 1e9f); }
        public void PhotoMarkerOff() { photoMarker = false; startPoints.ShowMarker(Vector3.zero, "", 0f); }
        bool photoMarker;
        public void PhotoRecBadge(bool on) { photoBadge = on; }
        bool photoBadge;

        /// <summary>Back to the active start point.</summary>
        void ResetQuad()
        {
            StartPose(quad.Spec, out var pos, out var rot);
            quad.ResetTo(pos, rot);
        }

        const float DoublePressWindow = 0.35f;

        /// <summary>Upright on whatever is below the quad (ground, roof, plaza), keeping its heading.</summary>
        void ResetHere()
        {
            var t = quad.transform;
            var p = t.position;
            float y = p.y;
            if (Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out var hit, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                y = hit.point.y;
            var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(t.up, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            var s = quad.Spec;
            quad.ResetTo(new Vector3(p.x, y + s.frame.height * 0.5f + 0.03f, p.z), Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        /// <summary>The restart of key R, of the radio and of the menu: where the drone lies, or at the start point.</summary>
        public void DoRestart(RestartKind kind)
        {
            if (kind == RestartKind.None || quad == null) return;
            if (kind == RestartKind.Here)
            {
                ResetHere();
                Toast.Show("NEUSTART: Absturzstelle");
            }
            else
            {
                ResetQuad();
                var l = startPoints.List;
                Toast.Show("NEUSTART: Startpunkt " + (l.active + 1) + "  " + (l.Active?.name ?? ""));
            }
        }

        void SetStartHere()
        {
            bool ok = startPoints.SetHere(quad, out string msg);
            Toast.Show(msg, ok ? 2.6f : 3.8f, !ok);
        }

        void OnRecordStarted()
        {
            if (RecPrefs.WithOsd) return;
            osdWasVisible = osd.visible; osdHiddenByRecorder = true;
            osd.visible = false;
        }

        void OnRecordStopped()
        {
            if (!osdHiddenByRecorder) return;
            osdHiddenByRecorder = false;
            osd.visible = osdWasVisible;
        }

        /// <summary>Recording self test only (-rectest): a little to see in the video (camera views, a restart message).</summary>
        int recStep;
        public void RecTestStep(float t, float total)
        {
            if (recStep == 0 && t > 1.0f) { recStep = 1; rig.CycleMode(); }
            else if (recStep == 1 && t > 2.2f) { recStep = 2; rig.CycleMode(); rig.CycleMode(); }
            else if (recStep == 2 && t > 3.2f) { recStep = 3; DoRestart(RestartKind.Here); }
        }

        public void OpenWorkshop()
        {
            menuOpen = false;
            workshop.Begin(presets[current], setups[current]);
        }

        /// <summary>Menu buttons 20/30/40/50 %: the current drone hovers at that stick position, applied live and saved.</summary>
        void SetHoverStick(int percent)
        {
            var q = specs[current];
            float hover = SetupStats.HoverThrottle(q);
            Rates.SetHoverStick(q.rates, percent / 100f, hover);          // the flying drone uses this spec object
            var s = setups[current];
            if (s != null && s.rates != null && !ReferenceEquals(s.rates, q.rates)) Rates.SetHoverStick(s.rates, percent / 100f, hover);
            if (s != null) SetupStore.Save(s);
        }

        void ApplySetup(SetupData s)
        {
            QuadSpec built;
            try { built = s.Build(); }
            catch (System.Exception e) { Debug.LogWarning("FPV Sim: Setup ungültig: " + e.Message); return; }
            setups[current] = s;
            specs[current] = built;
            SetupStore.Save(s);
            Spawn(current);
        }

        /// <summary>Camera sliders in the pause menu change the current setup too, saved once the menu closes.</summary>
        void SaveCameraIfChanged()
        {
            if (!cameraDirty) return;
            cameraDirty = false;
            var s = setups[current];
            s.cameraTilt = rig.tiltDeg;
            s.cameraFov = rig.horizontalFov;
            specs[current].frame.cameraTiltDeg = rig.tiltDeg;
            specs[current].frame.cameraFovDeg = rig.horizontalFov;
            SetupStore.Save(s);
        }

        void Update()
        {
            using var _g = GcProbe.Measure("SimManager.Update");
            Quality.WatchScreen();
            Toast.Hidden = recorder != null && recorder.Recording && !RecPrefs.WithOsd;
            // while the workshop is open its text field gets the keys, the radio and hotkeys rest
            radio.enabled = !workshop.Open;
            if (workshop.Open)
            {
                recorder.Paused = true;
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) workshop.CloseKeepingChanges();
                Time.timeScale = 0f;
                return;
            }
            radio.SuppressKeys = menuOpen && menu.TextEditing;
            recorder.Paused = menuOpen || wizard.Open;
            if (!wizard.Open && !radio.Learning) HandleActions();
            if (!menuOpen) SaveCameraIfChanged();
            Time.timeScale = menuOpen || wizard.Open ? 0f : 1f;
        }

        void HandleActions()
        {
            bool P(string a) => radio.Pressed(a);
            if (P(Actions.Menu)) menuOpen = !menuOpen;
            if (P(Actions.Overview))
            {
                int karte = SettingsMenu.IndexOf("Karte");
                if (menuOpen && menu.section == karte) menuOpen = false;
                else { menu.section = karte; menuOpen = true; }
            }
            if (P(Actions.Workshop)) OpenWorkshop();
            if (P(Actions.Video)) feed.SetMode(feed.mode == VideoMode.HD ? VideoMode.Analog : VideoMode.HD);
            if (P(Actions.Help)) { helpOpen = !helpOpen; helpText = null; }

            bool night = radio.ResolveToggle(Actions.Night, Look.Night);
            if (night != Look.Night) Look.SetNight(night);
            if (!osdHiddenByRecorder) osd.visible = radio.ResolveToggle(Actions.Osd, osd.visible);
            bool showFps = radio.ResolveToggle(Actions.Fps, MenuPrefs.ShowFps);
            if (showFps != MenuPrefs.ShowFps) MenuPrefs.ShowFps = showFps;
            bool rec = radio.ResolveToggle(Actions.Record, recorder.Recording);
            if (rec != recorder.Recording) { if (rec) recorder.Begin(); else recorder.End(); }

            var kb = Keyboard.current;
            if (kb != null && !radio.SuppressKeys)
            {
                if (kb.digit1Key.wasPressedThisFrame) { SaveCameraIfChanged(); Spawn(0); }
                if (kb.digit2Key.wasPressedThisFrame) { SaveCameraIfChanged(); Spawn(1); }
                if (kb.digit3Key.wasPressedThisFrame) { SaveCameraIfChanged(); Spawn(2); }
                if (presets.Length > 3 && kb.digit4Key.wasPressedThisFrame) { SaveCameraIfChanged(); Spawn(3); }
                if (presets.Length > 4 && kb.digit5Key.wasPressedThisFrame) { SaveCameraIfChanged(); Spawn(4); }
                if (presets.Length > 5 && kb.digit6Key.wasPressedThisFrame) { SaveCameraIfChanged(); Spawn(5); }
            }
            if (P(Actions.Drone)) { SaveCameraIfChanged(); Spawn((current + 1) % presets.Length); }
            if (P(Actions.Map))
            {
                string other = SceneManager.GetActiveScene().name == "Koblenz" ? "Wiese" : "Koblenz";
                if (Application.CanStreamedLevelBeLoaded(other)) { Time.timeScale = 1f; SceneManager.LoadScene(other); }
            }
            if (P(Actions.Camera)) { rig.CycleMode(); Toast.Show("Kamera: " + (rig.mode == CamMode.Fpv ? "FPV" : rig.mode == CamMode.Chase ? "Verfolger" : "Sichtflug"), 1.2f); }
            if (P(Actions.TiltUp) || P(Actions.TiltDown))
            {
                rig.tiltDeg = Mathf.Clamp(Mathf.Round(rig.tiltDeg) + (P(Actions.TiltUp) ? 2f : 0f) - (P(Actions.TiltDown) ? 2f : 0f), 0f, 70f);
                cameraDirty = true;
                Toast.Show("Kamerawinkel " + rig.tiltDeg.ToString("0") + "°", 1.2f);
            }

            // restart: one press = where the drone lies, two quick presses = start point (when the pilot keeps that option)
            tap.DoubleTap = radio.Profile?.binds == null || radio.Profile.binds.doubleTapRestart;
            float now = Time.unscaledTime;
            if (P(Actions.RestartHere)) DoRestart(RestartKind.Here);
            if (P(Actions.RestartStart)) DoRestart(RestartKind.Start);
            if (P(Actions.Restart)) DoRestart(tap.Press(now));
            DoRestart(tap.Poll(now));

            // start points
            if (P(Actions.SpawnSet)) SetStartHere();
            if (P(Actions.SpawnNext) || P(Actions.SpawnPrev))
            {
                if (P(Actions.SpawnNext)) startPoints.List.Next(); else startPoints.List.Prev();
                startPoints.Save();
                startPoints.ShowActiveMarker(quad.Spec, 5f);
                var l = startPoints.List;
                Toast.Show("Startpunkt " + (l.active + 1) + "/" + l.Count + ": " + l.Active.name, 2.4f);
            }
        }

        GUIStyle helpStyle;
        string helpText;      // built when the help opens (key names can change in the menu in between), not at every Repaint

        static string HelpText()
        {
            string K(string a) => RadioInput.KeyLabel(RadioInput.Keys.Get(a));
            return "Tasten (Funke und Tasten umbelegen: Esc, Belegung)\n" +
                    K(Actions.Menu) + "  Menü      " + K(Actions.Overview) + "  Karte      " + K(Actions.Workshop) + "  Werkstatt\n" +
                    K(Actions.Restart) + "  Neustart hier   2x " + K(Actions.Restart) + "  zum Startpunkt\n" +
                    K(Actions.SpawnSet) + "  Startpunkt hier setzen   " + K(Actions.SpawnPrev) + " / " + K(Actions.SpawnNext) + "  Startpunkt wählen\n" +
                    K(Actions.Camera) + "  Kamera FPV/Verfolger/Sicht   " + K(Actions.TiltDown) + " / " + K(Actions.TiltUp) + "  Winkel\n" +
                    "1 bis 6  Drohne direkt   " + K(Actions.Drone) + "  nächste Drohne\n" +
                    K(Actions.Record) + "  Aufnahme Start/Stopp\n" +
                    K(Actions.Map) + "  Spielort wechseln   " + K(Actions.Video) + "  Video HD/Analog\n" +
                    K(Actions.Night) + "  Tag/Nacht   " + K(Actions.Osd) + "  OSD   " + K(Actions.Fps) + "  FPS   " + K(Actions.Help) + "  Hilfe\n\n" +
                    "Ohne Funke:\n" +
                    "W/S Gas   A/D Yaw   Pfeile Roll/Pitch\n" +
                    K(Actions.Arm) + " scharf/unscharf   " + K(Actions.Angle) + " Angle/Acro   " + K(Actions.Turtle) + " Turtle";
        }

        void OnGUI()
        {
            using var _g = GcProbe.Measure("SimManager.OnGUI");
            FpsOverlay.Draw();
            startPoints.MarkerHeld = photoMarker || (menuOpen && menu.section == SettingsMenu.IndexOf("Startpunkte"));
            startPoints.DrawMarker(rig.cam);
            Toast.Draw();
            if (photoBadge) ScreenRecorder.DrawBadge(new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }, 12.0);
            if (helpOpen && !menuOpen)
            {
                int fs = Mathf.Max(14, Screen.height / 50);
                if (helpStyle == null || helpStyle.fontSize != fs)
                    helpStyle = new GUIStyle(GUI.skin.box) { fontSize = fs, alignment = TextAnchor.UpperLeft, wordWrap = true };
                if (helpText == null) helpText = HelpText();
                GUI.Box(new Rect(20, Screen.height * 0.2f, 560, fs * 24), helpText, helpStyle);
            }
            if (!menuOpen || wizard.Open || workshop.Open) return;

            menu.current = current;
            menu.Draw();
        }
    }
}
