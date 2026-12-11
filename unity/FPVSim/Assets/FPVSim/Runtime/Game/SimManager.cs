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

        void Awake()
        {
            Time.fixedDeltaTime = 0.001f;           // 1 kHz physics and flight controller
            Time.maximumDeltaTime = 0.05f;
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
            if ((Benchmark.Requested || (PhotoTour.Requested && !PhotoTour.Meadow)) && Benchmark.RedirectToCity()) { enabled = false; return; }   // benchmark and photos run in Koblenz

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

            radio = gameObject.AddComponent<RadioInput>();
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

            Spawn(current);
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

        Vector3 SpawnPos(QuadSpec s) => (spawnPoint ? spawnPoint.position : transform.position) + Vector3.up * (s.frame.height * 0.5f + 0.03f);
        Quaternion SpawnRot => spawnPoint ? Quaternion.Euler(0f, spawnPoint.eulerAngles.y, 0f) : Quaternion.identity;

        void Spawn(int index)
        {
            current = index;
            PlayerPrefs.SetInt("fpvsim.drone", index);
            if (quad != null) Destroy(quad.gameObject);
            var spec = specs[index];

            var go = new GameObject("Quad " + spec.displayName) { layer = 2 }; // Ignore Raycast: own ground probe skips it
            go.transform.SetPositionAndRotation(SpawnPos(spec), SpawnRot);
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
            feed.quad = quad;
        }

        void ResetQuad() => quad.ResetTo(SpawnPos(quad.Spec), SpawnRot);

        const float DoublePressWindow = 0.35f;
        float resetPendingUntil = -1f;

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

        public void OpenWorkshop()
        {
            menuOpen = false;
            workshop.Begin(presets[current], setups[current]);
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
            Quality.WatchScreen();
            // while the workshop is open its text field gets the keys, the radio and hotkeys rest
            radio.enabled = !workshop.Open;
            if (workshop.Open)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) workshop.CloseKeepingChanges();
                Time.timeScale = 0f;
                return;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame && !wizard.Open) menuOpen = !menuOpen;
                if (kb.gKey.wasPressedThisFrame && !wizard.Open) OpenWorkshop();
                if (kb.vKey.wasPressedThisFrame) feed.SetMode(feed.mode == VideoMode.HD ? VideoMode.Analog : VideoMode.HD);
                if (kb.hKey.wasPressedThisFrame) helpOpen = !helpOpen;
                if (kb.oKey.wasPressedThisFrame) osd.visible = !osd.visible;
                if (kb.digit1Key.wasPressedThisFrame) Spawn(0);
                if (kb.digit2Key.wasPressedThisFrame) Spawn(1);
                if (kb.digit3Key.wasPressedThisFrame) Spawn(2);
                if (kb.kKey.wasPressedThisFrame && SceneManager.GetActiveScene().name != "Koblenz" && Application.CanStreamedLevelBeLoaded("Koblenz"))
                    SceneManager.LoadScene("Koblenz");
            }
            // R once: stand the quad up where it is; R twice quickly: back to the start
            if (radio.ResetPressed)
            {
                if (resetPendingUntil > 0f) { resetPendingUntil = -1f; ResetQuad(); }
                else resetPendingUntil = Time.unscaledTime + DoublePressWindow;
            }
            if (resetPendingUntil > 0f && Time.unscaledTime >= resetPendingUntil) { resetPendingUntil = -1f; ResetHere(); }
            if (!menuOpen) SaveCameraIfChanged();
            Time.timeScale = menuOpen || wizard.Open ? 0f : 1f;
        }

        void OnGUI()
        {
            int fs = Mathf.Max(14, Screen.height / 50);
            if (helpOpen && !menuOpen)
            {
                var st = new GUIStyle(GUI.skin.box) { fontSize = fs, alignment = TextAnchor.UpperLeft, wordWrap = true };
                GUI.Box(new Rect(20, Screen.height * 0.2f, 520, fs * 19),
                    "Tasten\n" +
                    "Esc  Menü (Drohne, Funke, Kamera)\n" +
                    "R  hier aufstellen   2x R  zum Start\n" +
                    "C  Kamera FPV/Chase/LOS\n" +
                    "1 / 2 / 3  Drohne wechseln    G  Werkstatt\n" +
                    "K  Koblenz laden\n" +
                    "V  Video HD/Analog    O  OSD    H  Hilfe\n\n" +
                    "Ohne Funke:\n" +
                    "W/S Gas   A/D Yaw   Pfeile Roll/Pitch\n" +
                    "Leertaste scharf/unscharf   M Angle/Acro\n" +
                    "T Turtle (nach Crash umdrehen)", st);
            }
            if (!menuOpen || wizard.Open || workshop.Open) return;

            float w = 480, h = 810;
            // shrink the whole menu when the window is smaller than the menu (e.g. the Game view on a laptop)
            float sc = Mathf.Min(1f, (Screen.height - 16f) / h, (Screen.width - 16f) / w);
            GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
            float sw = Screen.width / sc, sh = Screen.height / sc;
            var r = new Rect((sw - w) / 2, (sh - h) / 2, w, h);
            GUI.Box(r, ""); GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 18, r.y + 14, w - 36, h - 28));
            var title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            var lab = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            var btn = new GUIStyle(GUI.skin.button) { fontSize = 15 };
            GUILayout.Label("FPV Sim – " + SceneManager.GetActiveScene().name, title);
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            foreach (var map in new[] { "Wiese", "Koblenz" })
            {
                bool can = Application.CanStreamedLevelBeLoaded(map);
                GUI.enabled = can && SceneManager.GetActiveScene().name != map;
                if (GUILayout.Button(map == "Wiese" ? "Testwiese" : "Koblenz Altstadt", btn, GUILayout.Height(30)))
                { Time.timeScale = 1f; SceneManager.LoadScene(map); }
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.Label("Drohne", lab);
            for (int i = 0; i < presets.Length; i++)
                if (GUILayout.Button((i == current ? "● " : "   ") + presets[i].displayName, btn, GUILayout.Height(30)))
                { SaveCameraIfChanged(); Spawn(i); menuOpen = false; }
            if (GUILayout.Button("Werkstatt (G) – Teile, Rates, PIDs, Betaflight-Import", btn, GUILayout.Height(32)))
                OpenWorkshop();
            GUILayout.Space(8);
            GUILayout.Label($"Kamera-Winkel: {rig.tiltDeg:F0}°", lab);
            float tilt = Mathf.Round(GUILayout.HorizontalSlider(rig.tiltDeg, 0f, 70f));
            if (tilt != rig.tiltDeg) { rig.tiltDeg = tilt; cameraDirty = true; }
            GUILayout.Space(6);
            GUILayout.Label($"Sichtfeld (FOV): {rig.horizontalFov:F0}°", lab);
            float fov = Mathf.Round(GUILayout.HorizontalSlider(rig.horizontalFov, 60f, 160f));
            if (fov != rig.horizontalFov) { rig.horizontalFov = fov; cameraDirty = true; }
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Video (V):", lab, GUILayout.Width(90));
            int vm = GUILayout.Toolbar((int)feed.mode, new[] { "HD digital", "Analog" }, btn, GUILayout.Height(28));
            if (vm != (int)feed.mode) feed.SetMode((VideoMode)vm);
            GUILayout.EndHorizontal();
            bool sl = GUILayout.Toggle(feed.signalLoss, " Signalverlust durch Entfernung und Gebäude", new GUIStyle(GUI.skin.toggle) { fontSize = 14 });
            if (sl != feed.signalLoss) feed.SetSignalLoss(sl);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Grafik:", lab, GUILayout.Width(90));
            int ql = GUILayout.Toolbar(Quality.Level, Quality.Names, btn, GUILayout.Height(28));
            if (ql != Quality.Level) Quality.Set(ql);
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
            string dev = radio.Device != null ? radio.Device.displayName : "keine";
            GUILayout.Label("Eingabe: " + (radio.UsingKeyboard ? "Tastatur (Gerät: " + dev + ")" : radio.Profile.deviceName), lab);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Funke einrichten", btn, GUILayout.Height(32))) { wizard.Begin(); }
            GUI.enabled = !radio.UsingKeyboard;
            if (GUILayout.Button("Turtle-Schalter festlegen", btn, GUILayout.Height(32))) { wizard.BeginTurtleOnly(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Hier aufstellen (R)", btn, GUILayout.Height(30))) { ResetHere(); menuOpen = false; }
            if (GUILayout.Button("Zum Start (2x R)", btn, GUILayout.Height(30))) { ResetQuad(); menuOpen = false; }
            if (!Application.isEditor && GUILayout.Button(Screen.fullScreen ? "Fenster" : "Vollbild", btn, GUILayout.Height(30)))
                Screen.fullScreen = !Screen.fullScreen;
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Weiter fliegen", btn, GUILayout.Height(34))) menuOpen = false;
            if (GUILayout.Button("Beenden", btn, GUILayout.Height(28))) Application.Quit();
            if (!string.IsNullOrEmpty(attribution))
                GUILayout.Label(attribution, new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true });
            GUILayout.EndArea();
            GUI.matrix = Matrix4x4.identity;
        }
    }
}
