using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// Performance benchmark, started with the command-line argument -benchmark. Loads Koblenz, carries the drone
    /// along a fixed route through the city (the flight physics, traffic and FPV camera keep running as in the game),
    /// records CPU/GPU frame times, writes a short report and quits. Vsync is off during the run so the result shows
    /// the real headroom (-benchmarkVsync keeps it on, as in the game). Options:
    ///   -benchmarkOut file, -benchmarkSeconds n, -benchmark4k (drawn for 3840 x 2160 into a texture of that size)
    ///   -benchmarkGcProbe   per place in the code: how much managed memory it allocates per frame (GcProbe)
    ///   -benchmarkSpots     instead of the route: hover at the named places below (Spots), a few seconds each
    ///   -benchmarkLoop      the route again and again for the whole time, with a line per minute (heat soak)
    ///   -benchmarkHide a;b  hides scene objects (by name) or switches off behaviours (by class name), to measure
    ///                       what a part costs; -benchmarkNoPost, -benchmarkNoOpaque switch off post-processing and
    ///                       the night's copy of the opaque picture
    /// Per tenth of the route (or per place) the report lists frame, CPU and GPU time, draw counts where the player
    /// has them, frames over 16.7 ms (they drop to 30 fps with V-Sync on a 60 Hz screen) and garbage collections.
    /// </summary>
    public class Benchmark : MonoBehaviour
    {
        public static bool Requested => HasArg("-benchmark");
        static bool sceneRequested;

        public QuadController quad;
        public CameraRig rig;

        // route in Unity coordinates (x, height above ground or roof, z), see CityImporter for the origin
        static readonly Vector3[] Route =
        {
            new Vector3(-38f, 3f, -260f),    // Rhine promenade, low under the trees
            new Vector3(-38f, 3f, -150f),
            new Vector3(-25f, 4f, -40f),
            new Vector3(-10f, 6f, 22f),      // Deutsches Eck
            new Vector3(-90f, 10f, 40f),     // along the Moselle
            new Vector3(-200f, 18f, -120f),  // into the old town, about roof height
            new Vector3(-300f, 14f, -300f),
            new Vector3(-420f, 14f, -400f),
            new Vector3(-300f, 60f, -520f),  // climb out
            new Vector3(0f, 90f, -300f),     // high pass across the Rhine
            new Vector3(350f, 80f, -180f),   // Ehrenbreitstein
            new Vector3(200f, 40f, 80f),
            new Vector3(-10f, 25f, 60f),     // back over the Eck
        };

        struct Spot
        {
            public string name; public Vector3 pos, look; public bool agl;
            public Spot(string n, Vector3 p, Vector3 l, bool aboveGround) { name = n; pos = p; look = l; agl = aboveGround; }
        }

        // places where the picture is heaviest (most of them as in PhotoTour); y above the terrain when agl
        static readonly Spot[] Spots =
        {
            new Spot("eck_denkmal_fpv",  new Vector3(-10, 1.5f, 22),      new Vector3(-60, 8, -45),       true),   // monument, flags, plaza
            new Spot("eck_denkmalplatz", new Vector3(5f, 1.8f, 20f),      new Vector3(-45f, 4f, -40f),    true),
            new Spot("eck_spitze_30m",   new Vector3(60, 35f, 40),        new Vector3(-20, 3, -20),       false),
            new Spot("gasse_kornpfort",  new Vector3(-630, 2.2f, -397),   new Vector3(-600, 2.5f, -340),  true),   // narrow lane, many houses
            new Spot("gasse_firmung",    new Vector3(-468.5f, 2.5f, -453.9f), new Vector3(-585, 3, -424), true),
            new Spot("altstadt_35m",     new Vector3(-250, 35, -300),     new Vector3(-450, 10, -420),    false),
            new Spot("kreuzung_autos",   new Vector3(-700, 3.5f, -612),   new Vector3(-775, 0.5f, -595),  true),   // traffic and parked cars
            new Spot("rheinufer_fpv",    new Vector3(-36.5f, 2.5f, -156), new Vector3(-95, 3, -420),      true),   // river and trees
            new Spot("rheinanlagen_tief", new Vector3(-45f, 2.0f, -300f), new Vector3(-20f, 2.5f, -120f), true),
            new Spot("p1_spielplatz",    new Vector3(-165f, 3.0f, -178f), new Vector3(-192f, 0.3f, -148f), true),
            new Spot("p2_spielplatz",    new Vector3(-335f, 3.0f, -222f), new Vector3(-375f, 1f, -217f),  true),
            new Spot("europabruecke",    new Vector3(-1175, 8, 35),       new Vector3(-1305, 13, 80),     false),
            new Spot("pfaffendorf",      new Vector3(-260, 6f, -1230),    new Vector3(-60, 14, -1330),    false),
            new Spot("karte_west_hoch",  new Vector3(300, 160, -300),     new Vector3(-2500, 0, -500),    false),  // the whole map to the west
            new Spot("festung_blick",    new Vector3(-120, 45, 40),       new Vector3(450, 60, -150),     false),
        };
        const float SpotSettle = 1.5f, SpotMeasure = 5f;
        // A/B mode (-benchmarkAB "-dbgCascades=3,-dbgSoft=2"): at every place the picture is measured with the normal
        // settings (A) and with these test switches (B), in the order A B B A, so the Air warming up over the run
        // weighs on both alike. 0.6 s settle and 2.4 s measure per phase.
        const float AbSettle = 0.6f, AbMeasure = 2.4f;
        readonly Dictionary<string, float> abB = new Dictionary<string, float>();
        bool abMode, abNow, abNoPost;
        float SpotPeriod => abMode ? 4f * (AbSettle + AbMeasure) : SpotSettle + SpotMeasure;

        struct Sample
        {
            public float t, frame, cpu, render, gpu, wait, scale;
            public long batches, setpass, tris, casters, gcBytes;
            public int seg, gcCount;
            public bool b;
            public Vector3 pos;
        }

        readonly List<Sample> samples = new List<Sample>(65536);
        readonly FrameTiming[] timing = new FrameTiming[1];
        Vector3[] points;
        Quaternion[] spotRot;
        float duration = 70f, warmup = 4f, t, measureStart;
        bool running, done, spotsMode, loopMode;
        int shotsTaken, lastGcCount;
        RenderTexture target4k;          // -benchmark4k: the cameras draw into this, the window shows it scaled down
        const int Width4K = 3840, Height4K = 2160;
        static readonly float[] ShotAt = { 0.05f, 0.3f, 0.55f, 0.8f };
        ProfilerRecorder rBatches, rSetPass, rTris, rCasters, rGc;
        string inventory = "";
        string probeInfo;
        readonly List<float> warmMs = new List<float>(1024);   // frames before the measurement starts (first sight of shaders and data)
        float toggleAt = -1f, toggleWorst; bool toggled;
        long allocAtStart;

        // read once: GetCommandLineArgs makes a new array on every call, which in Update fed the garbage collector
        static string[] argsCache;
        static string[] Args => argsCache ??= System.Environment.GetCommandLineArgs();

        static bool HasArg(string a)
        {
            foreach (var s in Args) if (s == a) return true;
            return false;
        }

        static string ArgValue(string a)
        {
            var args = Args;
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == a) return args[i + 1];
            return null;
        }

        /// <summary>Called by SimManager. Returns true when it switched scenes (the caller should stop).</summary>
        public static bool RedirectToCity()
        {
            if (sceneRequested || SceneManager.GetActiveScene().name == "Koblenz") return false;
            if (!Application.CanStreamedLevelBeLoaded("Koblenz")) return false;
            sceneRequested = true;
            SceneManager.LoadScene("Koblenz");
            return true;
        }

        void OnEnable()
        {
            rBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            rSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            rTris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            rCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            rGc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        void OnDisable()
        {
            rBatches.Dispose(); rSetPass.Dispose(); rTris.Dispose(); rCasters.Dispose(); rGc.Dispose();
        }

        void Start()
        {
            spotsMode = HasArg("-benchmarkSpots");
            loopMode = HasArg("-benchmarkLoop");
            if (float.TryParse(ArgValue("-benchmarkSeconds"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var secs)) duration = Mathf.Max(10f, secs);
            string ab = ArgValue("-benchmarkAB");
            if (spotsMode && !string.IsNullOrEmpty(ab))
            {
                abMode = true;
                foreach (var part in ab.Split(','))
                {
                    var kv = part.Split('=');
                    if (kv.Length != 2) continue;
                    if (kv[0].Trim() == "post") { abNoPost = true; continue; }
                    if (float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
                        abB[kv[0].Trim()] = v;
                }
            }
            if (spotsMode) duration = Spots.Length * SpotPeriod;
            if (!HasArg("-benchmarkVsync")) QualitySettings.vSyncCount = 0;
            else { QualitySettings.vSyncCount = 1; LateMs = 20f; }
            Application.targetFrameRate = -1;
            if (HasArg("-benchmark4k"))
            {
                target4k = new RenderTexture(Width4K, Height4K, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Benchmark4K" };
                target4k.Create();
                Quality.SetOutputSize(Width4K, Height4K);
            }

            var terrain = Terrain.activeTerrain;
            float Ground(Vector3 p, bool roofs)
            {
                float g = terrain ? terrain.SampleHeight(p) + terrain.transform.position.y : 0f;
                // never inside a building: at least 3 m above whatever is below
                if (roofs && Physics.Raycast(new Vector3(p.x, 1000f, p.z), Vector3.down, out var hit, 2000f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    g = Mathf.Max(g, hit.point.y - p.y + 3f);
                return g;
            }
            if (spotsMode)
            {
                points = new Vector3[Spots.Length];
                spotRot = new Quaternion[Spots.Length];
                float tilt = quad != null ? quad.Spec.frame.cameraTiltDeg : 0f;
                for (int i = 0; i < Spots.Length; i++)
                {
                    var s = Spots[i];
                    var p = s.pos; var l = s.look;
                    if (s.agl) { float g = Ground(p, false); p.y += g; l.y += Ground(l, false); }
                    points[i] = p;
                    // the camera is tilted up on the frame: the frame pitches down by as much, so the camera looks at the spot
                    spotRot[i] = Quaternion.LookRotation((l - p).normalized, Vector3.up) * Quaternion.Euler(tilt, 0f, 0f);
                }
            }
            else
            {
                points = new Vector3[Route.Length];
                for (int i = 0; i < Route.Length; i++)
                {
                    var p = Route[i];
                    points[i] = new Vector3(p.x, Ground(p, true) + p.y, p.z);
                }
            }
            if (quad != null) quad.Body.isKinematic = true;
            // measure the picture, not the pilot: ignore the radio (a plugged-in Pocket would arm the quad) and
            // keep the video clean (a black "no signal" frame is cheap and would flatter the numbers)
            var radio = FindAnyObjectByType<RadioInput>();
            if (radio != null) { radio.enabled = false; radio.Sticks = default; radio.ArmSwitch = false; radio.TurtleSwitch = false; }
            var feed = FindAnyObjectByType<VideoFeed>();
            if (feed != null) feed.signalLoss = false;
            if (rig != null) rig.mode = CamMode.Fpv;
            Hide(ArgValue("-benchmarkHide"));
            if (HasArg("-benchmarkGcProbe")) probeInfo = GcProbe.Init();
            inventory = Inventory();
            lastGcCount = System.GC.CollectionCount(0);
        }

        /// <summary>-benchmarkHide a;b: scene objects by name are switched off, behaviours by class name disabled.</summary>
        static void Hide(string list)
        {
            if (string.IsNullOrEmpty(list)) return;
            foreach (var raw in list.Split(';'))
            {
                string n = raw.Trim();
                if (n.Length == 0) continue;
                int found = 0;
                foreach (var b in FindObjectsByType<Behaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (b.GetType().Name == n) { b.enabled = false; found++; }
                if (found == 0)
                    foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                    {
                        if (go.name == n) { go.SetActive(false); found++; continue; }
                        var tr = go.transform.Find(n);
                        if (tr != null) { tr.gameObject.SetActive(false); found++; }
                    }
                Debug.Log($"FPV Sim Benchmark: ausgeblendet '{n}': {found}");
            }
        }

        /// <summary>What the scene holds: renderers, triangles, shadow casters and colliders per top-level object.</summary>
        static string Inventory()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Szene (Wurzelobjekte mit mehr als 50 Renderern oder 100k Dreiecken):");
            long allTris = 0; int allR = 0, allCast = 0, allCol = 0;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (!go.activeInHierarchy) continue;
                int r = 0, cast = 0; long tris = 0;
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!mr.enabled) continue;
                    r++;
                    if (mr.shadowCastingMode != ShadowCastingMode.Off) cast++;
                    var mf = mr.GetComponent<MeshFilter>();
                    var m = mf != null ? mf.sharedMesh : null;
                    if (m == null) continue;
                    for (int s = 0; s < m.subMeshCount; s++) tris += m.GetIndexCount(s) / 3;
                }
                int col = go.GetComponentsInChildren<Collider>().Length;
                allTris += tris; allR += r; allCast += cast; allCol += col;
                if (r > 50 || tris > 100000)
                    sb.AppendLine($"  {go.name,-40} Renderer {r,6}  Schattenwerfer {cast,6}  Dreiecke {tris / 1000,7}k  Collider {col,6}");
            }
            sb.AppendLine($"  Summe: Renderer {allR}, Schattenwerfer {allCast}, Dreiecke {allTris / 1000}k, Collider {allCol}, " +
                          $"Lichter {FindObjectsByType<Light>(FindObjectsSortMode.None).Length}");
            sb.AppendLine($"Texturspeicher: {Texture.currentTextureMemory / 1048576} MB (gewünscht {Texture.desiredTextureMemory / 1048576} MB, " +
                          $"Streaming {(QualitySettings.streamingMipmapsActive ? "an" : "aus")}), Grafikspeicher {SystemInfo.graphicsMemorySize} MB");
            return sb.ToString();
        }

        Vector3 RoutePoint(float u)
        {
            // Catmull-Rom through the route, u in 0..1
            float f = Mathf.Clamp01(u) * (points.Length - 1);
            int i = Mathf.Min((int)f, points.Length - 2);
            float s = f - i;
            Vector3 p0 = points[Mathf.Max(i - 1, 0)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(i + 2, points.Length - 1)];
            return 0.5f * (2f * p1 + (p2 - p0) * s + (2f * p0 - 5f * p1 + 4f * p2 - p3) * s * s + (3f * p1 - p0 - 3f * p2 + p3) * s * s * s);
        }

        /// <summary>One lap of the route takes 70 s in loop mode, the whole run otherwise.</summary>
        float Lap => loopMode ? 70f : duration;

        void FixedUpdate()
        {
            if (done || quad == null || points == null) return;
            t += Time.fixedDeltaTime;
            if (spotsMode)
            {
                int k = Mathf.Clamp((int)(Mathf.Max(0f, t - 1f - warmup) / SpotPeriod), 0, Spots.Length - 1);
                quad.Body.MovePosition(points[k]);
                quad.Body.MoveRotation(spotRot[k]);
                return;
            }
            float run = t - 1f;
            float u = loopMode ? Mathf.Repeat(Mathf.Max(0f, run) / Lap, 1f) : Mathf.Clamp01(run / (warmup + duration));
            var pos = RoutePoint(u);
            var ahead = RoutePoint(Mathf.Min(1f, u + 0.004f)) - pos;
            if (ahead.sqrMagnitude < 1e-4f) ahead = quad.transform.forward;
            // nose down like a quad in forward flight, so the uptilted camera looks along the route
            var flat = Quaternion.LookRotation(ahead.normalized, Vector3.up);
            var rot = flat * Quaternion.Euler(quad.Spec.frame.cameraTiltDeg, 0f, 0f);
            quad.Body.MovePosition(pos);
            quad.Body.MoveRotation(rot);
        }

        void OnGUI()
        {
            if (target4k != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), target4k, ScaleMode.StretchToFill, false);
        }

        void Update()
        {
            using var _g = GcProbe.Measure("Benchmark.Update");
            if (done || ShaderWarmup.Busy) return;
            // every camera that would draw into the window draws the 4K picture instead (the rig switches cameras)
            if (target4k != null)
                foreach (var c in Camera.allCameras)
                    if (c.targetTexture == null) c.targetTexture = target4k;
            if (HasArg("-benchmarkNoPost") || HasArg("-benchmarkNoOpaque"))
                foreach (var c in Camera.allCameras)
                {
                    var d = c.GetUniversalAdditionalCameraData();
                    if (d == null) continue;
                    if (HasArg("-benchmarkNoPost")) d.renderPostProcessing = false;
                    if (HasArg("-benchmarkNoOpaque")) d.requiresColorOption = CameraOverrideOption.Off;
                }
            FrameTimingManager.CaptureFrameTimings();
            if (!running)
            {
                if (Time.unscaledTime > 0.5f) warmMs.Add(Time.unscaledDeltaTime * 1000f);
                if (t > 1f + warmup) { running = true; measureStart = Time.unscaledTime; lastGcCount = System.GC.CollectionCount(0); if (probeInfo != null) allocAtStart = GcProbe.Now(); }
                return;
            }
            float el = t - 1f - warmup;
            // -benchmarkToggleNight: switch day/night once, 8 s into the run, and keep the worst frame of the next 2 s
            if (HasArg("-benchmarkToggleNight"))
            {
                if (!toggled && el > 8f) { toggled = true; toggleAt = Time.unscaledTime; Look.SetNight(!Look.Night, save: false); }
                else if (toggled && Time.unscaledTime - toggleAt < 2f) toggleWorst = Mathf.Max(toggleWorst, Time.unscaledDeltaTime * 1000f);
            }
            int seg = spotsMode ? Mathf.Clamp((int)(el / SpotPeriod), 0, Spots.Length - 1)
                    : Mathf.Clamp((int)(Mathf.Repeat(el, Lap) / Lap * 10f), 0, 9);
            bool settling = spotsMode && !abMode && Mathf.Repeat(el, SpotPeriod) < SpotSettle;
            if (abMode)
            {
                float inSpot = Mathf.Repeat(el, SpotPeriod);
                int phase = Mathf.Clamp((int)(inSpot / (AbSettle + AbMeasure)), 0, 3);
                settling = Mathf.Repeat(inSpot, AbSettle + AbMeasure) < AbSettle;
                bool wantB = phase == 1 || phase == 2;
                if (wantB != abNow) SwitchAB(wantB);
            }
            int gcNow = System.GC.CollectionCount(0);
            var s = new Sample
            {
                t = Time.unscaledTime - measureStart, frame = Time.unscaledDeltaTime * 1000f, seg = settling ? -1 : seg,
                scale = Quality.CurrentRenderScale, gcCount = gcNow - lastGcCount,
                pos = quad != null ? quad.transform.position : Vector3.zero,
                batches = rBatches.Valid ? rBatches.LastValue : -1, setpass = rSetPass.Valid ? rSetPass.LastValue : -1,
                tris = rTris.Valid ? rTris.LastValue : -1, casters = rCasters.Valid ? rCasters.LastValue : -1,
                gcBytes = rGc.Valid ? rGc.LastValue : -1, b = abNow,
            };
            lastGcCount = gcNow;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                s.cpu = (float)timing[0].cpuMainThreadFrameTime;
                s.render = (float)timing[0].cpuRenderThreadFrameTime;
                s.gpu = (float)timing[0].gpuFrameTime;
                s.wait = (float)timing[0].cpuMainThreadPresentWaitTime;
            }
            samples.Add(s);
            string shotDir = ArgValue("-benchmarkShots");
            float prog = el / duration;
            if (shotDir != null && shotsTaken < ShotAt.Length && prog >= ShotAt[shotsTaken])
            {
                Directory.CreateDirectory(shotDir);
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, $"app_{shotsTaken + 1}.png"));
                shotsTaken++;
            }
            if (el > duration) Finish();
        }

        /// <summary>Puts the B test switches on or off and applies the graphics settings again.</summary>
        void SwitchAB(bool on)
        {
            abNow = on;
            Quality.TestOverrides.Clear();
            if (on) foreach (var kv in abB) Quality.TestOverrides[kv.Key] = kv.Value;
            Quality.Set(Quality.Level, save: false);
            if (abB.ContainsKey("-dbgGrafik")) { Look.RefreshAmbient(); foreach (var c in Camera.allCameras) Look.Setup(c); }
            if (abNoPost)
                foreach (var c in Camera.allCameras)
                {
                    var d = c.GetUniversalAdditionalCameraData();
                    if (d != null) d.renderPostProcessing = !on;
                }
        }

        static float Pct(List<float> v, float p)
        {
            if (v.Count == 0) return 0f;
            var c = new List<float>(v); c.Sort();
            return c[Mathf.Clamp((int)(p * (c.Count - 1)), 0, c.Count - 1)];
        }

        static float Avg(List<float> v)
        {
            if (v.Count == 0) return 0f;
            double s = 0; foreach (var x in v) s += x; return (float)(s / v.Count);
        }

        static List<float> Pick(List<Sample> list, System.Func<Sample, float> f)
        {
            var r = new List<float>(list.Count);
            foreach (var s in list) r.Add(f(s));
            return r;
        }

        /// <summary>A frame later than this missed the 60 Hz refresh (with V-Sync on, frames take 16.7 ms by design: 20 ms).</summary>
        static float LateMs = 16.7f;

        static string Line(string label, List<Sample> part)
        {
            if (part.Count == 0) return $"  {label}: keine Frames";
            var fr = Pick(part, s => s.frame);
            float avg = Avg(fr);
            int over = 0, over20 = 0, gc = 0; long gcBytes = 0;
            foreach (var s in part) { if (s.frame > LateMs) over++; if (s.frame > 20f) over20++; gc += s.gcCount; if (s.gcBytes > 0) gcBytes += s.gcBytes; }
            float M(System.Func<Sample, long> f) { double x = 0; foreach (var s in part) x += f(s); return (float)(x / part.Count); }
            string draws = part[0].batches >= 0
                ? $"  Batches {M(s => s.batches),5:F0}  SetPass {M(s => s.setpass),4:F0}  Dreiecke {M(s => s.tris) / 1e6f,4:F1}M  Schattenw. {M(s => s.casters),5:F0}"
                : "";
            string gcText = gcBytes > 0 ? $"  GC {gcBytes / part.Count / 1024f,5:F1} kB/Frame" : "";
            return $"  {label}: {1000f / Mathf.Max(avg, 0.01f),6:F1} fps  1%-Low {1000f / Mathf.Max(Pct(fr, 0.99f), 0.01f),5:F1}" +
                   $"  CPU {Avg(Pick(part, s => s.cpu)),5:F2}  Render {Avg(Pick(part, s => s.render)),5:F2}  GPU {Avg(Pick(part, s => s.gpu)),5:F2} ms" +
                   $"  >{LateMs:F1}ms {100f * over / part.Count,4:F1} %  >20ms {over20,4}  GC-Läufe {gc}  Skala {Avg(Pick(part, s => s.scale)):F2}{draws}{gcText}";
        }

        void Finish()
        {
            done = true;
            var all = new List<Sample>(samples.Count);
            foreach (var s in samples) if (s.seg >= 0) all.Add(s);
            var frameMs = Pick(all, s => s.frame);
            var cpuMs = Pick(all, s => s.cpu);
            var gpuMs = Pick(all, s => s.gpu);
            var sb = new StringBuilder();
            float avg = Avg(frameMs);
            sb.AppendLine($"FPV Sim Benchmark  {System.DateTime.Now:yyyy-MM-dd HH:mm}" + (spotsMode ? "  (Orte)" : loopMode ? "  (Dauerlauf)" : ""));
            sb.AppendLine($"Gerät: {SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceName}, {SystemInfo.systemMemorySize} MB");
            int outW = target4k != null ? Width4K : Screen.width, outH = target4k != null ? Height4K : Screen.height;
            sb.AppendLine($"Auflösung: {outW}x{outH}, Grafik: {Quality.Names[Quality.Level]}, Nacht: {(Look.Night ? "ja" : "nein")}, " +
                          $"Adaptive Auflösung: {(AdaptiveResolution.Enabled ? $"an ({AdaptiveResolution.Changes} Stufenwechsel)" : "aus")}, V-Sync: {QualitySettings.vSyncCount}, Render-Skalierung: {Quality.CurrentRenderScale:F2}" +
                          (target4k != null ? $" (gerechnet {outW * Quality.CurrentRenderScale:F0}x{outH * Quality.CurrentRenderScale:F0}, Fenster {Screen.width}x{Screen.height})" : ""));
            sb.AppendLine($"Kantenglättung: {Quality.AaNames[(int)Quality.AaActive]}, Spiegelungen: {Spiegelungen.Info}, Anisotrop: {QualitySettings.anisotropicFiltering}, " +
                          $"LOD-Überblendung: {Quality.LodCrossFades} Gruppen, Grafik 2: {(Quality.Grafik2 ? "an" : "aus")}" +
                          (abMode ? $"  (A/B: B = {ArgValue("-benchmarkAB")})" : ""));
            string hide = ArgValue("-benchmarkHide");
            if (hide != null || HasArg("-benchmarkNoPost") || HasArg("-benchmarkNoOpaque"))
                sb.AppendLine($"Testschalter: ausgeblendet {hide ?? "-"}{(HasArg("-benchmarkNoPost") ? ", ohne Nachbearbeitung" : "")}{(HasArg("-benchmarkNoOpaque") ? ", ohne Opaque-Kopie" : "")}");
            sb.AppendLine($"Frames: {frameMs.Count} in {duration:F0} s");
            sb.AppendLine($"FPS Mittel: {1000f / Mathf.Max(avg, 0.01f):F1}   1%-Low: {1000f / Mathf.Max(Pct(frameMs, 0.99f), 0.01f):F1}   schlechtester Frame: {Pct(frameMs, 1f):F1} ms");
            sb.AppendLine($"Frame ms: Mittel {avg:F2}  Median {Pct(frameMs, 0.5f):F2}  p95 {Pct(frameMs, 0.95f):F2}  p99 {Pct(frameMs, 0.99f):F2}");
            sb.AppendLine($"CPU Hauptthread ms: Mittel {Avg(cpuMs):F2}  p95 {Pct(cpuMs, 0.95f):F2}");
            sb.AppendLine($"GPU ms: Mittel {Avg(gpuMs):F2}  p95 {Pct(gpuMs, 0.95f):F2}");
            int n20 = all.FindAll(x => x.frame > 20f).Count;
            sb.AppendLine($"Frames über 20 ms: {n20} von {all.Count} ({100f * n20 / Mathf.Max(1, all.Count):F2} %)   schlechteste 1 %: Mittel {Avg(Pick(all, x => x.frame).FindAll(v => v >= Pct(frameMs, 0.99f))):F2} ms");
            if (warmMs.Count > 0)
            {
                float wmax = 0f; int w20 = 0; foreach (var v in warmMs) { wmax = Mathf.Max(wmax, v); if (v > 20f) w20++; }
                sb.AppendLine($"Anlauf (vor der Messung, {warmMs.Count} Frames): über 20 ms {w20}, schlechtester {wmax:F1} ms");
            }
            var settleFrames = samples.FindAll(x => x.seg < 0);
            if (settleFrames.Count > 0)
            {
                float smax = 0f; int s20 = 0; foreach (var v in settleFrames) { smax = Mathf.Max(smax, v.frame); if (v.frame > 20f) s20++; }
                sb.AppendLine($"Ortswechsel (Einschwingen, {settleFrames.Count} Frames): über 20 ms {s20}, schlechtester {smax:F1} ms");
            }
            if (toggled) sb.AppendLine($"Tag/Nacht umgeschaltet: schlechtester Frame in 2 s danach {toggleWorst:F1} ms");
            sb.AppendLine(Line("Gesamt", all));
            if (abMode)
            {
                sb.AppendLine($"A/B: B = {ArgValue("-benchmarkAB")}");
                var ta = all.FindAll(s => !s.b); var tb = all.FindAll(s => s.b);
                sb.AppendLine(Line("Gesamt A", ta));
                sb.AppendLine(Line("Gesamt B", tb));
                float fa = 1000f / Mathf.Max(Avg(Pick(ta, s => s.frame)), 0.01f), fb = 1000f / Mathf.Max(Avg(Pick(tb, s => s.frame)), 0.01f);
                sb.AppendLine($"  B gegen A: {100f * (fb / fa - 1f):+0.0;-0.0} % fps");
                for (int k = 0; k < Spots.Length; k++)
                {
                    sb.AppendLine(Line($"{Spots[k].name,-18} A", all.FindAll(s => s.seg == k && !s.b)));
                    sb.AppendLine(Line($"{Spots[k].name,-18} B", all.FindAll(s => s.seg == k && s.b)));
                }
            }
            else if (spotsMode)
            {
                for (int k = 0; k < Spots.Length; k++)
                {
                    var part = all.FindAll(s => s.seg == k);
                    sb.AppendLine(Line($"{Spots[k].name,-18}", part));
                }
            }
            else
            {
                for (int k = 0; k < 10; k++)
                    sb.AppendLine(Line($"Abschnitt {k + 1,2}", all.FindAll(s => s.seg == k)));
            }
            if (loopMode || duration >= 170f)
            {
                sb.AppendLine("Verlauf je Minute (Wärme):");
                for (int m = 0; m * 60f < duration; m++)
                    sb.AppendLine(Line($"Minute {m + 1,2}", all.FindAll(s => s.t >= m * 60f && s.t < (m + 1) * 60f)));
            }
            // the slowest frames: when and where, and whether a garbage collection ran in them
            var worst = new List<Sample>(all);
            worst.Sort((a, b) => b.frame.CompareTo(a.frame));
            sb.AppendLine("Langsamste Frames:");
            for (int i = 0; i < Mathf.Min(8, worst.Count); i++)
            {
                var w = worst[i];
                sb.AppendLine($"  {w.frame,6:F1} ms bei {w.t,6:F1} s, Ort ({w.pos.x:F0}, {w.pos.y:F0}, {w.pos.z:F0}), CPU {w.cpu:F1} GPU {w.gpu:F1} Warten {w.wait:F1} ms, GC {(w.gcCount > 0 ? "ja" : "nein")}");
            }
            int gcRuns = 0; foreach (var s in all) gcRuns += s.gcCount;
            sb.AppendLine($"Garbage Collections pro Minute: {gcRuns * 60f / Mathf.Max(1f, duration):F1}");
            sb.AppendLine($"Garbage Collections im Messlauf: {gcRuns}, Mono-Heap {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576} MB");
            if (probeInfo != null) { sb.AppendLine("Zähler: " + probeInfo); sb.Append(GcProbe.Report(all.Count, GcProbe.Now() - allocAtStart)); }
            sb.Append(inventory);
            string file = ArgValue("-benchmarkOut") ?? Path.Combine(Application.persistentDataPath, "benchmark.txt");
            try { File.WriteAllText(file, sb.ToString()); } catch (System.Exception e) { Debug.LogError("FPV Sim: Benchmark nicht gespeichert: " + e.Message); }
            Debug.Log(sb.ToString());
            Application.Quit();
        }
    }
}
