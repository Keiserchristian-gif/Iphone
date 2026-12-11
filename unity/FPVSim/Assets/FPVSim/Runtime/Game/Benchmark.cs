using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// Performance benchmark, started with the command-line argument -benchmark (optionally -benchmarkOut file,
    /// -benchmark4k: the picture is drawn for 3840 x 2160 into a texture of that size, whatever the window's size,
    /// -benchmarkSeconds n). Loads Koblenz, carries the drone along a fixed route through the city (the flight
    /// physics, traffic and FPV camera keep running as in the game), records CPU/GPU frame times, writes a short
    /// report and quits. Vsync is off during the run so the result shows the real headroom.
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

        readonly List<float> frameMs = new List<float>(8192);
        readonly List<float> cpuMs = new List<float>(8192);
        readonly List<float> gpuMs = new List<float>(8192);
        readonly FrameTiming[] timing = new FrameTiming[1];
        Vector3[] points;
        float duration = 70f, warmup = 4f, t;
        bool running, done;
        int shotsTaken;
        RenderTexture target4k;          // -benchmark4k: the cameras draw into this, the window shows it scaled down
        const int Width4K = 3840, Height4K = 2160;
        static readonly float[] ShotAt = { 0.05f, 0.3f, 0.55f, 0.8f };

        static bool HasArg(string a)
        {
            foreach (var s in System.Environment.GetCommandLineArgs()) if (s == a) return true;
            return false;
        }

        static string ArgValue(string a)
        {
            var args = System.Environment.GetCommandLineArgs();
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

        void Start()
        {
            if (float.TryParse(ArgValue("-benchmarkSeconds"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var secs)) duration = Mathf.Max(10f, secs);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (HasArg("-benchmark4k"))
            {
                target4k = new RenderTexture(Width4K, Height4K, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Benchmark4K" };
                target4k.Create();
                Quality.SetOutputSize(Width4K, Height4K);
            }

            var terrain = Terrain.activeTerrain;
            points = new Vector3[Route.Length];
            for (int i = 0; i < Route.Length; i++)
            {
                var p = Route[i];
                float ground = terrain ? terrain.SampleHeight(p) + terrain.transform.position.y : 0f;
                // never inside a building: at least 3 m above whatever is below
                if (Physics.Raycast(new Vector3(p.x, 1000f, p.z), Vector3.down, out var hit, 2000f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    ground = Mathf.Max(ground, hit.point.y - p.y + 3f);
                points[i] = new Vector3(p.x, ground + p.y, p.z);
            }
            if (quad != null) quad.Body.isKinematic = true;
            // measure the picture, not the pilot: ignore the radio (a plugged-in Pocket would arm the quad) and
            // keep the video clean (a black "no signal" frame is cheap and would flatter the numbers)
            var radio = FindAnyObjectByType<RadioInput>();
            if (radio != null) { radio.enabled = false; radio.Sticks = default; radio.ArmSwitch = false; radio.TurtleSwitch = false; }
            var feed = FindAnyObjectByType<VideoFeed>();
            if (feed != null) feed.signalLoss = false;
            if (rig != null) rig.mode = CamMode.Fpv;
        }

        Vector3 Sample(float u)
        {
            // Catmull-Rom through the route, u in 0..1
            float f = Mathf.Clamp01(u) * (points.Length - 1);
            int i = Mathf.Min((int)f, points.Length - 2);
            float s = f - i;
            Vector3 p0 = points[Mathf.Max(i - 1, 0)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(i + 2, points.Length - 1)];
            return 0.5f * (2f * p1 + (p2 - p0) * s + (2f * p0 - 5f * p1 + 4f * p2 - p3) * s * s + (3f * p1 - p0 - 3f * p2 + p3) * s * s * s);
        }

        void FixedUpdate()
        {
            if (done || quad == null || points == null) return;
            t += Time.fixedDeltaTime;
            float u = Mathf.Clamp01((t - 1f) / (warmup + duration));
            var pos = Sample(u);
            var ahead = Sample(Mathf.Min(1f, u + 0.004f)) - pos;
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
            if (done) return;
            // every camera that would draw into the window draws the 4K picture instead (the rig switches cameras)
            if (target4k != null)
                foreach (var c in Camera.allCameras)
                    if (c.targetTexture == null) c.targetTexture = target4k;
            FrameTimingManager.CaptureFrameTimings();
            if (!running)
            {
                if (t > 1f + warmup) running = true;
                return;
            }
            frameMs.Add(Time.unscaledDeltaTime * 1000f);
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                cpuMs.Add((float)timing[0].cpuMainThreadFrameTime);
                gpuMs.Add((float)timing[0].gpuFrameTime);
            }
            string shotDir = ArgValue("-benchmarkShots");
            float prog = (t - 1f - warmup) / duration;
            if (shotDir != null && shotsTaken < ShotAt.Length && prog >= ShotAt[shotsTaken])
            {
                Directory.CreateDirectory(shotDir);
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, $"app_{shotsTaken + 1}.png"));
                shotsTaken++;
            }
            if (t > 1f + warmup + duration) Finish();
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

        void Finish()
        {
            done = true;
            var sb = new StringBuilder();
            float avg = Avg(frameMs);
            sb.AppendLine($"FPV Sim Benchmark  {System.DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine($"Gerät: {SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceName}, {SystemInfo.systemMemorySize} MB");
            int outW = target4k != null ? Width4K : Screen.width, outH = target4k != null ? Height4K : Screen.height;
            sb.AppendLine($"Auflösung: {outW}x{outH}, Grafik: {Quality.Names[Quality.Level]}, Render-Skalierung: {Quality.CurrentRenderScale:F2}" +
                          (target4k != null ? $" (gerechnet {outW * Quality.CurrentRenderScale:F0}x{outH * Quality.CurrentRenderScale:F0}, Fenster {Screen.width}x{Screen.height})" : ""));
            sb.AppendLine($"Frames: {frameMs.Count} in {duration:F0} s");
            sb.AppendLine($"FPS Mittel: {1000f / Mathf.Max(avg, 0.01f):F1}   1%-Low: {1000f / Mathf.Max(Pct(frameMs, 0.99f), 0.01f):F1}   schlechtester Frame: {Pct(frameMs, 1f):F1} ms");
            sb.AppendLine($"Frame ms: Mittel {avg:F2}  Median {Pct(frameMs, 0.5f):F2}  p95 {Pct(frameMs, 0.95f):F2}  p99 {Pct(frameMs, 0.99f):F2}");
            sb.AppendLine($"CPU Hauptthread ms: Mittel {Avg(cpuMs):F2}  p95 {Pct(cpuMs, 0.95f):F2}");
            sb.AppendLine($"GPU ms: Mittel {Avg(gpuMs):F2}  p95 {Pct(gpuMs, 0.95f):F2}");
            // per tenth of the route, to see where it gets heavy
            int n = frameMs.Count;
            for (int k = 0; k < 10 && n > 10; k++)
            {
                var seg = frameMs.GetRange(k * n / 10, n / 10);
                var segC = cpuMs.Count == n ? cpuMs.GetRange(k * n / 10, n / 10) : new List<float>();
                var segG = gpuMs.Count == n ? gpuMs.GetRange(k * n / 10, n / 10) : new List<float>();
                sb.AppendLine($"  Abschnitt {k + 1,2}: {1000f / Mathf.Max(Avg(seg), 0.01f),6:F1} fps  CPU {Avg(segC),5:F2} ms  GPU {Avg(segG),5:F2} ms");
            }
            string file = ArgValue("-benchmarkOut") ?? Path.Combine(Application.persistentDataPath, "benchmark.txt");
            try { File.WriteAllText(file, sb.ToString()); } catch (System.Exception e) { Debug.LogError("FPV Sim: Benchmark nicht gespeichert: " + e.Message); }
            Debug.Log(sb.ToString());
            Application.Quit();
        }
    }
}
