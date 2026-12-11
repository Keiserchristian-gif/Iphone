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

            menu = new SettingsMenu
            {
                presets = presets, specs = specs, rig = rig, feed = feed, radio = radio, wizard = wizard, osd = osd, attribution = attribution,
                selectDrone = i => { SaveCameraIfChanged(); Spawn(i); menuOpen = false; },
                openWorkshop = OpenWorkshop,
                resetHere = () => { ResetHere(); menuOpen = false; },
                resetStart = () => { ResetQuad(); menuOpen = false; },
                close = () => menuOpen = false,
                cameraChanged = () => cameraDirty = true,
            };

            Spawn(current);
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

        Vector3 SpawnPos(QuadSpec s) => (spawnPoint ? spawnPoint.position : transform.position) + Vector3.up * (s.frame.height * 0.5f + 0.03f);
        Quaternion SpawnRot => spawnPoint ? Quaternion.Euler(0f, spawnPoint.eulerAngles.y, 0f) : Quaternion.identity;

        void Spawn(int index, bool remember = true)
        {
            current = index;
            if (remember) PlayerPrefs.SetInt("fpvsim.drone", index);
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

        /// <summary>Photo mode only: the menu open on this section (0 = Fliegen ...), or closed with -1.</summary>
        public void PhotoMenu(int section)
        {
            if (section >= 0) menu.section = section;
            menuOpen = section >= 0;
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
                if (kb.nKey.wasPressedThisFrame) Look.SetNight(!Look.Night);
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
            FpsOverlay.Draw();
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

            menu.current = current;
            menu.Draw();
        }
    }
}
