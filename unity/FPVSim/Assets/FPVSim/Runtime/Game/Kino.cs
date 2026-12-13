using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// "Kino": the film mode. Renders camera shots of the game as picture sequences, frame by frame, for the short film
    /// "FPV KOBLENZ" (docs/film/STORYBOARD.md). Only runs with the argument -kino and the built app, like the photo tour.
    ///
    ///   -kino S05,S08,all   shots by id, by the start of the id (S05 = S05_denkmal_tag), or all; S10_werkstatt = the workshop's
    ///                       pages as stills, MAP = a top-down map of the city with a 100 m grid (for planning shots)
    ///   -kinoout folder     where the pictures go: folder/(id)/00000.png, 00001.png ...
    ///   -kinofps 30         frames per second (every 1/fps s a picture; 0.5 s of handle before and after the clip proper)
    ///   -kinosub n          sub-frames per picture (motion blur: the pictures of a shutter of 180 degrees are averaged), default of the shot
    ///   -kinoss 2           supersampling: the picture is drawn at 2 x the size and scaled down (1 = off)
    ///   -kinosize 1920x1080 size of the pictures (portrait: 1080x1920; the shots' fov is the HORIZONTAL one)
    ///   (shot option `opt pfov k`: in portrait the horizontal fov is multiplied by k)
    ///   -kinofovmin a / -kinofovmax b   clamp of the horizontal fov in degrees (portrait: stops the picture from being a slit or a fisheye)
    ///   -kinonight 0|1      day or night for every shot, whatever the shot says (the N key's mechanism, Look.SetNight)
    ///   -kinoshots file     more shots (text format, see Core/KinoPath.cs), replacing those of the same id; for trying paths without a build
    ///   -kinostate name     fertig | gelaende | rohbau, whatever the shot says
    ///   -kinorange a,b      only the clip's seconds a to b (counted from the start of the handle)
    ///   -kinoadapt px       adaptive sub-frames: per frame as many sub-frames as keep the step between two of them below px pixels
    ///                       (a still frame gets one picture, a flip 50); -kinosubmax n caps it (64); the shot's `opt adapt px` does the same
    ///   -kinosubss 1        sub-frames at 1x with MSAA instead of 2x supersampling (the blur hides the difference; 3 to 4 times faster)
    ///   -kinogpuacc 1       the sub-frames are summed on the GPU in linear light (FPVSim/KinoAccum), read back once per frame
    ///   -kinoplan 1         camera planner (KinoPlan.cs): searches fixed / gimbal / ground cameras for the shots' windows, writes plan.json,
    ///                       test pictures and shot text for the best ones instead of rendering
    ///
    /// The shots themselves are data (KinoShots.cs). The states of the city (S02 to S04: one path, three states) are switched
    /// here: materials swapped, renderers and objects switched, the buildings of the "rohbau" state rising from the middle outwards
    /// (FPVSim/KinoKlotz shader), not faked in the edit.
    /// </summary>
    public class Kino : MonoBehaviour
    {
        public Camera cam;
        public SimManager sim;

        // ---------------------------------------------------------------- arguments and shots

        public static bool Requested => ArgValue("-kino") != null;
        static string[] Args => Environment.GetCommandLineArgs();

        static string ArgValue(string name)
        {
            var a = Args;
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        static float ArgFloat(string name, float def)
        {
            string v = ArgValue(name);
            return v != null && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : def;
        }

        static List<KinoShot> selected;
        static readonly List<string> specials = new List<string>();

        /// <summary>True unless every chosen clip is on the test meadow.</summary>
        public static bool NeedsCity
        {
            get
            {
                Select();
                if (specials.Count > 0) return true;
                foreach (var s in selected) if (s.scene != "wiese") return true;
                return selected.Count == 0;
            }
        }

        static void Select()
        {
            if (selected != null) return;
            selected = new List<KinoShot>();
            try
            {
                var all = KinoText.Parse(KinoShots.Text);
                string extra = ArgValue("-kinoshots");
                if (extra != null && File.Exists(extra))
                    foreach (var s in KinoText.Parse(File.ReadAllText(extra)))
                    {
                        int at = all.FindIndex(x => x.id == s.id);
                        if (at >= 0) all[at] = s; else all.Add(s);
                    }
                KinoText.Link(all);       // shots that fly after a drone (`opt leader`) find it among all shots
                // `opt csv file ox oy oz yaw`: a recorded flight (the flight model's CSV) instead of keys; relative to the shots file, to -kinocsvdir or the repo's tools/film/whoop_line
                foreach (var s in all)
                    if (s.opts.TryGetValue("csv", out var cv) && cv.Length >= 1)
                    {
                        string name = cv[0];
                        string[] dirs = { extra != null ? Path.GetDirectoryName(extra) : "", ArgValue("-kinocsvdir") ?? "", "." };
                        string found = null;
                        if (Path.IsPathRooted(name) && File.Exists(name)) found = name;
                        else foreach (var d in dirs) { var c = Path.Combine(d, name); if (d.Length > 0 && File.Exists(c)) { found = c; break; } }
                        if (found == null) { Debug.LogError("KINO: CSV nicht gefunden: " + name); continue; }
                        s.recorded = KinoCsv.Parse(File.ReadAllText(found), ArgFloat("-kinocsvfps", 30f));
                        s.csvOrigin = new KVec(cv.Length > 1 ? F(cv[1]) : 0f, cv.Length > 2 ? F(cv[2]) : 0f, cv.Length > 3 ? F(cv[3]) : 0f);
                        s.csvYaw = cv.Length > 4 ? F(cv[4]) : 0f;
                        Debug.Log($"KINO: Flug aus {found}: {s.recorded.Count} Zeilen, {s.recorded.Duration:F2} s");
                    }
                foreach (string raw in ArgValue("-kino").Split(','))
                {
                    string tok = raw.Trim();
                    if (tok.Length == 0) continue;
                    if (tok == "MAP" || tok.StartsWith("S10")) { specials.Add(tok); continue; }
                    bool any = false;
                    foreach (var s in all)
                        if (tok == "all" || s.id == tok || s.id.StartsWith(tok + "_"))
                        { if (!selected.Contains(s)) selected.Add(s); any = true; }
                    if (!any) Debug.LogError("KINO: unbekannter Clip " + tok);
                }
            }
            catch (Exception e) { Debug.LogError("KINO: Kamerawege nicht lesbar: " + e.Message); }
        }

        // ---------------------------------------------------------------- the run

        int W = 1920, H = 1080, ss = 2, fps = 30;
        float handle = 0.5f, fovMin = 5f, fovMax = 150f;
        string outDir;
        RenderTexture big, small, big1, accRT, cur;
        Material accMat;
        bool gpuAcc;
        Texture2D readTex;
        byte[] bytes; int[] acc;
        Terrain terrain;
        World world;
        KinoCheck checker;
        float lastProgress;
        bool finished;

        IEnumerator Start()
        {
            Select();
            string size = ArgValue("-kinosize");
            if (size != null)
            {
                var p = size.ToLowerInvariant().Split('x');
                if (p.Length == 2 && int.TryParse(p[0], out int w) && int.TryParse(p[1], out int h)) { W = w; H = h; }
            }
            ss = Mathf.Clamp((int)ArgFloat("-kinoss", 2f), 1, 3);
            fps = Mathf.Clamp((int)ArgFloat("-kinofps", 30f), 1, 120);
            handle = ArgFloat("-kinohandle", 0.5f);
            fovMin = ArgFloat("-kinofovmin", 5f);
            fovMax = ArgFloat("-kinofovmax", 150f);
            outDir = ArgValue("-kinoout") ?? Path.Combine(Application.persistentDataPath, "kino");
            Directory.CreateDirectory(outDir);

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Quality.LiftPixelBudget();
            foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (b is Osd || b is VideoFeed || b is CameraRig || b is QuadVisual) b.enabled = false;
            var radio = FindAnyObjectByType<RadioInput>();
            if (radio != null) radio.enabled = false;
            var quad = FindAnyObjectByType<QuadController>();
            if (quad != null) { quadCtl = quad; quadHome = quad.transform.position; quad.Body.isKinematic = true; quad.transform.position = new Vector3(0f, -500f, 0f); }
            foreach (var r in quad != null ? quad.GetComponentsInChildren<Renderer>() : new Renderer[0]) r.enabled = false;
            terrain = Terrain.activeTerrain;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 7000f;

            bytes = new byte[W * H * 3];
            acc = new int[W * H * 3];
            readTex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            small = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "KinoSmall" };
            small.Create();
            big = ss > 1
                ? new RenderTexture(W * ss, H * ss, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "KinoBig", antiAliasing = 4 }
                : new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "KinoBig", antiAliasing = 4 };
            big.Create();
            cur = big;
            big1 = ss > 1
                ? new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "KinoBig1", antiAliasing = 4 }
                : big;
            if (big1 != big) big1.Create();
            var am = Resources.Load<Material>("KinoAccum");
            if (am == null && Shader.Find("FPVSim/KinoAccum") != null) am = new Material(Shader.Find("FPVSim/KinoAccum"));
            if (am != null && ArgFloat("-kinogpuacc", 1f) > 0.5f)
            {
                accMat = new Material(am);
                accRT = new RenderTexture(W, H, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "KinoAcc" };
                accRT.Create();
                gpuAcc = true;
            }
            Debug.Log($"KINO: Teilbild-Summe auf der GPU {(gpuAcc ? "ja" : "nein")}");

            Time.captureFramerate = fps;             // game time runs in fixed steps from here: the traffic and the cabins are the same in every run
            yield return new WaitForSeconds(3f);     // the traffic spreads out, trees and probes are ready
            world = new World(terrain);
            checker = new KinoCheck(terrain);
            Debug.Log($"KINO: {selected.Count} Clips, {W}x{H} (x{ss}), {fps} fps, nach {outDir}");

            if (ArgValue("-kinocheck") != null)
            {
                // the path check alone, without a picture (the static world: cars and cabins are checked in the render run)
                foreach (var shot in selected) CheckOnly(shot);
                finished = true; Time.captureFramerate = 0;
                Debug.Log("KINO: Pfadcheck fertig");
                Application.Quit();
                yield break;
            }
            if (ArgValue("-kinoplan") != null)
            {
                foreach (var shot in selected) yield return RunPlan(shot);
                finished = true; Time.captureFramerate = 0;
                Debug.Log("KINO: Kameraplaner fertig");
                Application.Quit();
                yield break;
            }
            foreach (string sp in specials)
            {
                if (sp == "MAP") yield return RunMap();
                else yield return RunWerkstatt();
            }
            foreach (var shot in selected)
                yield return RunShot(shot);
            finished = true;
            Time.captureFramerate = 0;
            Debug.Log("KINO: fertig");
            Application.Quit();
        }

        float lastBeat;
        void Update()
        {
            // a coroutine that died on an exception would leave the process waiting for ever
            if (!finished && lastBeat > 0f && Time.realtimeSinceStartup - lastBeat > 240f)
            {
                Debug.LogError("KINO: seit 240 s kein Bild mehr, Abbruch");
                Application.Quit(2);
            }
        }

        // ---------------------------------------------------------------- one shot

        IEnumerator RunShot(KinoShot s)
        {
            float wall0 = Time.realtimeSinceStartup;
            s.handle = handle;
            if (s.agl) s.toWorld = p => new KVec(p.x, p.y + Ground(p.x, p.z), p.z);
            // opt follow x z: the keys are offsets from the cable car's cabin nearest to (x, z) (it moves along the rope)
            if (s.opts.TryGetValue("follow", out var fo))
            {
                Transform follow = null; float best = 1e9f;
                foreach (var g in FindObjectsByType<Gondeln>(FindObjectsSortMode.None))
                    if (g.cabins != null)
                        foreach (var c in g.cabins)
                        {
                            if (c == null) continue;
                            float d = new Vector2(c.position.x - F(fo[0]), c.position.z - F(fo[1])).magnitude;
                            if (d < best) { best = d; follow = c.transform; }
                        }
                if (follow != null)
                {
                    Debug.Log($"KINO: folgt der Gondel bei {follow.position} ({best:F0} m vom Wunschpunkt)");
                    s.toWorld = p => new KVec(p.x + follow.position.x, p.y + follow.position.y, p.z + follow.position.z);
                }
                else Debug.LogWarning("KINO: keine Gondel gefunden");
            }
            if (s.leader != null)
            {
                s.leader.handle = handle;
                if (s.leader.agl) s.leader.toWorld = p => new KVec(p.x, p.y + Ground(p.x, p.z), p.z);
            }
            int sub = Mathf.Max(1, (int)ArgFloat("-kinosub", s.sub));
            string stateArg = ArgValue("-kinostate");
            string state = stateArg ?? s.state;
            int night = (int)ArgFloat("-kinonight", s.night);

            Look.SetNight(night == 1, false);
            world.Set(state);
            ApplySun(s);
            SetupDof(s);
            ApplyGrade(s);
            Time.captureFramerate = fps * sub;

            var drone = MakeDrone(s);
            yield return null; yield return null;

            float t0 = -handle, t1 = s.duration + handle;
            if (ArgValue("-kinorange") != null)
            {
                var r = ArgValue("-kinorange").Split(',');
                t0 = Mathf.Max(t0, F(r[0]) - handle); t1 = Mathf.Min(t1, F(r[1]) - handle);
            }
            int first = Mathf.RoundToInt((t0 + handle) * fps);
            int frames = Mathf.RoundToInt((s.duration + 2f * handle) * fps);
            int last = Mathf.Min(frames, Mathf.RoundToInt((t1 + handle) * fps + 1));
            string dir = Path.Combine(outDir, s.id);
            if (Directory.Exists(dir)) foreach (var old in Directory.GetFiles(dir, "*.png")) File.Delete(old);
            Directory.CreateDirectory(dir);

            // settle: shadows, LODs, the sky probe; the camera at the first picture's place
            var start = s.Sample(-handle);
            Place(start, s, drone, -handle);
            for (int k = 0; k < 24; k++) { world.Tick(s, -handle); yield return null; }

            var hits = new List<string>();
            Envelopes(s, out float camR, out float droneR);
            var chk = new KinoCheck.Result { id = s.id, camR = camR, droneR = droneR };
            bool chkPrev = false, chkDPrev = false; Vector3 chkP = Vector3.zero, chkDP = Vector3.zero;
            bool ride = s.opts.ContainsKey("ride");
            float minAgl = 1e9f;
            bool havePrev = false; Vector3 prevPos = Vector3.zero;
            lastBeat = Time.realtimeSinceStartup;

            // adaptive sub-frames: the picture's speed over the shutter decides how many sub-frames a frame gets (see EstimateShift)
            float adaptPx = ArgFloat("-kinoadapt", s.opts.TryGetValue("adapt", out var adv) && adv.Length > 0 ? F(adv[0]) : 0f);
            int subMax = Mathf.Clamp((int)ArgFloat("-kinosubmax", s.opts.TryGetValue("submax", out var smx) && smx.Length > 0 ? F(smx[0]) : 64f), 2, 256);
            bool lowRes = ArgFloat("-kinosubss", 1f) > 0.5f && ss > 1;
            float depth = s.opts.TryGetValue("subdepth", out var sdp) && sdp.Length > 0 ? F(sdp[0]) : 4f;
            var droneTrack = DroneTrack(s);
            var qs = new QStats { clipDur = s.duration, hasWhoop = droneTrack != null };
            var crowns = new List<KinoCheck.Crown>();
            if (droneTrack != null)
            {
                var mid = droneTrack(s.duration * 0.5f);
                if (mid.HasValue) crowns = checker.CrownsNear(mid.Value, 90f);
            }
            long subTotal = 0;
            for (int f = first; f < last; f++)
            {
                float tOut = -handle + f / (float)fps;
                float shiftPx = 0f;
                int subN = sub;
                if (adaptPx > 0f)
                {
                    shiftPx = EstimateShift(s, tOut, depth, droneTrack);
                    subN = shiftPx <= adaptPx ? 1 : Mathf.Clamp(Mathf.CeilToInt(shiftPx / adaptPx), 2, subMax);
                }
                else if (sub > 1) shiftPx = EstimateShift(s, tOut, depth, droneTrack);
                subTotal += subN;
                cur = (subN >= 3 && lowRes) ? big1 : big;
                Time.captureFramerate = fps * subN;       // the game's clock: a frame is 1/fps s whatever the number of sub-frames
                if (tOut >= 0f && tOut <= s.duration) MeasureFrame(qs, s, tOut, droneTrack, crowns, shiftPx, subN);
                bool gpu = gpuAcc && subN > 1;
                if (gpu) ClearAcc(); else if (subN > 1) Array.Clear(acc, 0, acc.Length);
                int checkEvery = Mathf.Max(1, subN / 4);
                for (int k = 0; k < subN; k++)
                {
                    // the shutter is a fixed time (a 180 degree shutter at 30 fps = 1/60 s), so a test at a lower frame rate blurs as the film will
                    float ts = subN == 1 ? tOut : tOut + ((k + 0.5f) / subN - 0.5f) * s.shutter / 30f;
                    var pose = s.Sample(ts);
                    Place(pose, s, drone, ts);
                    world.Tick(s, ts);
                    if (k % checkEvery == 0)
                    {
                        var cp = cam.transform.position;
                        checker.Point(chk, cp, camR, ts, false, chkPrev, chkP); chkP = cp; chkPrev = true;
                        if (drone != null && drone.quad != null && !ride)
                        {
                            var dp = drone.quad.transform.position;
                            checker.Point(chk, dp, droneR, ts, true, chkDPrev, chkDP); chkDP = dp; chkDPrev = true;
                        }
                    }
                    if (k == 0) Probe(cam.transform.position, havePrev, prevPos, tOut, hits, ref minAgl);
                    if (k == 0) { prevPos = cam.transform.position; havePrev = true; }
                    yield return new WaitForEndOfFrame();
                    if (subN == 1) ReadInto(false);
                    else if (gpu) { accMat.SetFloat("_W", 1f / subN); Graphics.Blit(cur, accRT, accMat); }
                    else ReadInto(true);
                }
                if (subN > 1)
                {
                    if (gpu) { Graphics.Blit(accRT, small); ReadSmall(); }
                    else
                    {
                        int half = subN / 2;
                        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)((acc[i] + half) / subN);
                        readTex.SetPixelData(bytes, 0);
                    }
                }
                File.WriteAllBytes(Path.Combine(dir, f.ToString("D5") + ".png"), readTex.EncodeToPNG());
                lastBeat = Time.realtimeSinceStartup;
            }
            cur = big;
            File.WriteAllText(Path.Combine(dir, s.id + ".quality.json"), qs.Json(Time.realtimeSinceStartup - wall0, last - first, subTotal, adaptPx, ride, fps));
            File.WriteAllText(Path.Combine(dir, s.id + ".check.json"), chk.Json());
            Debug.Log(chk.Line());
            Time.captureFramerate = 0;
            cam.targetTexture = null;
            if (drone != null && drone.quad != null) drone.quad.enabled = true;

            float wall = Time.realtimeSinceStartup - wall0;
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"id\": \"{s.id}\", \"duration\": {s.duration.ToString(CultureInfo.InvariantCulture)}, \"handle\": {handle.ToString(CultureInfo.InvariantCulture)},\n");
            sb.Append($"  \"fps\": {fps}, \"frames\": {last - first}, \"size\": \"{W}x{H}\", \"sub\": {sub}, \"supersample\": {ss}, \"adapt_px\": {adaptPx.ToString("F1", CultureInfo.InvariantCulture)},\n");
            sb.Append($"  \"state\": \"{state}\", \"night\": {night}, \"fpv\": {(s.fpv ? "true" : "false")},\n");
            sb.Append($"  \"render_seconds\": {wall.ToString("F0", CultureInfo.InvariantCulture)}, \"min_height_above_ground\": {minAgl.ToString("F2", CultureInfo.InvariantCulture)},\n");
            sb.Append("  \"collisions\": [" + (hits.Count > 0 ? "\"" + string.Join("\", \"", hits.GetRange(0, Mathf.Min(hits.Count, 20))) + "\"" : "") + "],\n");
            sb.Append("  \"note\": \"" + s.note.Replace("\"", "'") + "\"\n}\n");
            File.WriteAllText(Path.Combine(dir, s.id + ".render.json"), sb.ToString());
            Debug.Log($"KINO: {s.id}: {last - first} Bilder in {wall:F0} s, tiefste Hoehe {minAgl:F2} m, {hits.Count} Treffer" + (hits.Count > 0 ? " (" + hits[0] + ")" : ""));
        }

        /// <summary>The drone of a shot (S01: the whoop stands in the grass, its props spin up, it lifts off a little; with a leader and
        /// `opt dronefly` it flies the leader's path), or null.</summary>
        Drone MakeDrone(KinoShot s)
        {
            Drone drone = null;
            if (s.opts.TryGetValue("drone", out var dopt))
            {
                drone = new Drone();
                string id = dopt[0];
                float dx = F(dopt[1]), dz = F(dopt[2]), dyaw = F(dopt[3]);
                var q = sim.PhotoDrone(id, dx, dz, dyaw);
                if (q != null)
                {
                    drone.quad = q; drone.basePos = q.transform.position; drone.baseRot = q.transform.rotation;
                    q.enabled = false;                       // no flight controller: the props are turned by hand below
                    foreach (var c in q.GetComponentsInChildren<Collider>()) c.enabled = false;     // it must not stop the camera's check
                    if (s.opts.TryGetValue("spin", out var so)) { drone.spin0 = F(so[0]); drone.spin1 = F(so[1]); drone.rpm = F(so[2]); }
                    if (s.opts.TryGetValue("lift", out var lo)) { drone.lift0 = F(lo[0]); drone.lift1 = F(lo[1]); drone.liftH = F(lo[2]); }
                    // opt dronefly [lean]: the drone flies the shot's leader path (nose down by `lean` degrees on top of the climb angle)
                    if (s.leader != null && s.opts.TryGetValue("dronefly", out var df))
                    {
                        drone.flight = s; drone.lean = df.Length > 0 ? F(df[0]) : 10f;
                        if (!s.opts.ContainsKey("spin")) { drone.spin0 = -1f; drone.spin1 = 0f; drone.rpm = 26000f; }
                    }
                }
            }
            return drone;
        }

        // ---------------------------------------------------------------- the camera planner (KinoPlan.cs)

        /// <summary>Plans the cameras for the window of one trick (a shot with `opt plan`, see KinoPlan): searches and tests the candidates,
        /// draws test pictures (start, middle, end of the window) of the best ones and scores their background (share of green) and whether
        /// the whoop is really there (its blue in the picture), then writes plan.json, plan.txt and plan_top.txt (shot text of the best).</summary>
        IEnumerator RunPlan(KinoShot job)
        {
            float wall0 = Time.realtimeSinceStartup;
            PrepareShot(job);
            string dir = Path.Combine(outDir, job.id);
            Directory.CreateDirectory(dir);
            Look.SetNight(job.night == 1, false);
            world.Set(job.state);
            ApplySun(job); SetupDof(job); ApplyGrade(job);
            Time.captureFramerate = fps;
            var drone = MakeDrone(job);
            yield return null; yield return null;
            Place(job.Sample(0f), job, drone, 0f);
            for (int k = 0; k < 24; k++) { world.Tick(job, 0f); yield return null; }
            lastBeat = Time.realtimeSinceStartup;

            var planner = new KinoPlan(checker, Ground, W);
            var rejects = new Dictionary<string, int>();
            var cands = planner.Run(job, handle, rejects);
            var inv = CultureInfo.InvariantCulture;
            var txt = new StringBuilder();
            txt.AppendLine($"Kameraplan {job.id}: Fenster Flugzeit {job.tofs:F2} bis {job.tofs + job.duration:F2} s, {cands.Count} Kandidaten bestehen die Pruefungen");
            foreach (var kv in rejects) txt.AppendLine($"  verworfen: {kv.Value} x {kv.Key}");
            Debug.Log($"KINO-PLAN {job.id}: {cands.Count} Kandidaten, verworfen: " + string.Join("; ", System.Linq.Enumerable.Select(rejects, kv => kv.Value + "x " + kv.Key)));

            // test pictures of the best few of each kind
            int topRender = (int)ArgFloat("-kinoplanrender", 8f);
            var perKind = new Dictionary<string, int>();
            var render = new List<KinoPlan.Cand>();
            foreach (var c in cands)
            {
                perKind.TryGetValue(c.kind, out int have);
                if (have < topRender) { render.Add(c); perKind[c.kind] = have + 1; }
            }
            const int TW = 640, TH = 360;
            var testRT = new RenderTexture(TW, TH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            testRT.Create();
            var testTex = new Texture2D(TW, TH, TextureFormat.RGB24, false, false);
            var sheet = new Texture2D(TW * 3, TH, TextureFormat.RGB24, false, false);
            cur = big;
            int imgNo = 0;
            foreach (var c in render)
            {
                string img = $"{job.id}_t{imgNo++:D2}_{c.kind}.jpg";
                float greenSum = 0f; int seen = 0;
                for (int j = 0; j < 3; j++)
                {
                    float t = job.duration * (0.12f + 0.38f * j);
                    Place(c.shot.Sample(t), job, drone, t);
                    world.Tick(job, t);
                    yield return new WaitForEndOfFrame();
                    Graphics.Blit(big, testRT);
                    var before = RenderTexture.active;
                    RenderTexture.active = testRT;
                    testTex.ReadPixels(new Rect(0, 0, TW, TH), 0, 0, false);
                    RenderTexture.active = before;
                    var px = testTex.GetPixels32();
                    int green = 0;
                    for (int i = 0; i < px.Length; i++)
                    {
                        var q = px[i];
                        if (q.g > 60 && q.g > q.r * 1.1f && q.g > q.b * 1.1f) green++;
                    }
                    greenSum += green / (float)px.Length;
                    // the whoop: its saturated blue within a window around where it should be
                    var dp = drone != null && drone.quad != null ? drone.quad.transform.position : Vector3.zero;
                    var vp = cam.WorldToViewportPoint(dp);
                    int cx = Mathf.RoundToInt(vp.x * TW), cy = Mathf.RoundToInt(vp.y * TH);
                    int rad = Mathf.Max(24, Mathf.RoundToInt(0.5f * c.pxMax / 3f) + 10);
                    int blue = 0;
                    for (int y = Mathf.Max(0, cy - rad); y < Mathf.Min(TH, cy + rad); y++)
                        for (int x = Mathf.Max(0, cx - rad); x < Mathf.Min(TW, cx + rad); x++)
                        {
                            var q = px[y * TW + x];
                            if (q.b > 150 && q.b - q.r > 90 && q.g - q.r > 30 && q.r < 110) blue++;
                        }
                    if (vp.z > 0f && blue >= 25) seen++;
                    sheet.SetPixels32(j * TW, 0, TW, TH, px);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(dir, img), sheet.EncodeToJPG(82));
                c.green = greenSum / 3f; c.visTest = seen / 3f;
                c.id = img;                         // provisional: the test picture's name; the final id follows from the rank below
                c.score = KinoPlan.Score(c);
                lastBeat = Time.realtimeSinceStartup;
            }
            render.Sort((a, b) => b.score.CompareTo(a.score));

            int topShots = (int)ArgFloat("-kinoplantop", 3f);
            var top = new StringBuilder();
            var json = new StringBuilder("{\n  \"fenster_flugzeit\": [" + job.tofs.ToString("F2", inv) + ", " + (job.tofs + job.duration).ToString("F2", inv) + "],\n  \"kandidaten\": [\n");
            var rankOf = new Dictionary<string, int>();
            bool firstJ = true;
            foreach (var c in render)
            {
                rankOf.TryGetValue(c.kind, out int r); rankOf[c.kind] = ++r;
                string id = $"{job.id}_{c.kind}{r}";
                string testImg = c.id;
                c.id = id;
                txt.AppendLine($"#{r} {c.Line()}  [{testImg}] {c.note} Kamera {c.pos.x:F2} {c.pos.y:F2} {c.pos.z:F2}");
                if (!firstJ) json.Append(",\n"); firstJ = false;
                json.Append($"    {{\"id\": \"{id}\", \"art\": \"{c.kind}\", \"rang\": {r}, \"wertung\": {c.score.ToString("F1", inv)}, \"testbild\": \"{testImg}\", \"kamera\": [{c.pos.x.ToString("F2", inv)}, {c.pos.y.ToString("F2", inv)}, {c.pos.z.ToString("F2", inv)}], \"fov\": {c.fov.ToString("F2", inv)}, "
                    + $"\"whoop_px_min\": {c.pxMin.ToString("F0", inv)}, \"whoop_px_max\": {c.pxMax.ToString("F0", inv)}, \"whoop_px_mittel\": {c.pxMean.ToString("F0", inv)}, \"abstand_min_m\": {c.dmin.ToString("F2", inv)}, \"abstand_max_m\": {c.dmax.ToString("F2", inv)}, "
                    + $"\"verdeckt_anteil\": {c.occl.ToString("F3", inv)}, \"freier_raum_m\": {c.clear.ToString("F1", inv)}, \"abstand_zur_bahn_m\": {c.trackMin.ToString("F2", inv)}, \"nickwinkel_grad\": {c.pitchMean.ToString("F0", inv)}, "
                    + $"\"drittel_abweichung\": {c.thirds.ToString("F3", inv)}, \"gruenanteil\": {c.green.ToString("F2", inv)}, \"whoop_im_testbild\": {c.visTest.ToString("F2", inv)}, \"hinter_whoop_m\": {c.backDist.ToString("F0", inv)}, \"hinweis\": \"{c.note}\"}}");
                if (r <= topShots) top.Append(KinoPlan.ShotText(job, c, id, $"Kameraplan {job.id} {c.kind} Rang {r}, Wertung {c.score:F0}, Whoop {c.pxMin:F0}-{c.pxMax:F0} px, verdeckt {100f * c.occl:F0} %"));
            }
            json.Append("\n  ],\n  \"verworfen\": {");
            bool f2 = true;
            foreach (var kv in rejects) { if (!f2) json.Append(", "); f2 = false; json.Append($"\"{kv.Key.Replace("\"", "'")}\": {kv.Value}"); }
            json.Append("}\n}\n");
            File.WriteAllText(Path.Combine(dir, "plan.json"), json.ToString());
            File.WriteAllText(Path.Combine(dir, "plan.txt"), txt.ToString());
            File.WriteAllText(Path.Combine(dir, "plan_top.txt"), top.ToString());
            Debug.Log($"KINO-PLAN {job.id}: fertig in {Time.realtimeSinceStartup - wall0:F0} s, {render.Count} Testbilder");
            foreach (var line in txt.ToString().Split('\n')) if (line.StartsWith("#")) Debug.Log("KINO-PLAN " + line.Substring(0, Mathf.Min(line.Length, 300)));
        }

        // ---------------------------------------------------------------- motion blur: how far does the picture move in a shutter?

        static readonly Vector2[] ShiftPoints =
        {
            new Vector2(0.5f, 0.5f), new Vector2(0.08f, 0.5f), new Vector2(0.92f, 0.5f), new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.9f),
            new Vector2(0.08f, 0.1f), new Vector2(0.92f, 0.1f), new Vector2(0.08f, 0.9f), new Vector2(0.92f, 0.9f), new Vector2(0.25f, 0.3f), new Vector2(0.75f, 0.7f),
        };

        /// <summary>How many pixels the picture's content moves during the shutter of the frame at tOut: points of the view at `depth` metres
        /// (11 of them across the frame) are taken from the camera at the start of the shutter and seen again from the camera at its end;
        /// the largest displacement counts, and so does the drone's own movement in the picture (a flip in front of a tracking camera).
        /// The sub-frames are spread evenly over the shutter, so the gap between two of them is this shift / their number.</summary>
        float EstimateShift(KinoShot s, float tOut, float depth, Func<float, Vector3?> droneTrack)
        {
            float half = 0.5f * s.shutter / 30f;
            var pa = s.Sample(tOut - half); var pb = s.Sample(tOut + half);
            Place(pa, s, null, tOut - half);
            var pts = new Vector3[ShiftPoints.Length];
            for (int i = 0; i < pts.Length; i++) pts[i] = cam.ViewportToWorldPoint(new Vector3(ShiftPoints[i].x, ShiftPoints[i].y, depth));
            Vector3? da = droneTrack != null ? droneTrack(tOut - half) : null;
            Vector3 dva = da.HasValue ? cam.WorldToViewportPoint(da.Value) : Vector3.zero;
            Place(pb, s, null, tOut + half);
            float best = 0f;
            for (int i = 0; i < pts.Length; i++)
            {
                var v = cam.WorldToViewportPoint(pts[i]);
                if (v.z <= 0f) continue;
                float dx = (v.x - ShiftPoints[i].x) * W, dy = (v.y - ShiftPoints[i].y) * H;
                best = Mathf.Max(best, Mathf.Sqrt(dx * dx + dy * dy));
            }
            if (da.HasValue)
            {
                var db = droneTrack(tOut + half);
                if (db.HasValue)
                {
                    var vb = cam.WorldToViewportPoint(db.Value);
                    if (vb.z > 0f && dva.z > 0f) best = Mathf.Max(best, Mathf.Sqrt(Mathf.Pow((vb.x - dva.x) * W, 2) + Mathf.Pow((vb.y - dva.y) * H, 2)));
                }
            }
            return best;
        }

        /// <summary>Per-frame measurements of a clip's picture quality (the clip proper only): the blur, the sub-frame step, and for a shot with a
        /// drone in the picture its visibility (in the frame, line of sight free of colliders and crowns), size in pixels and the horizon.</summary>
        sealed class QStats
        {
            public float clipDur; public bool hasWhoop;
            public readonly List<float> shift = new List<float>(), step = new List<float>(), px = new List<float>(), roll = new List<float>(), pitch = new List<float>(), dist = new List<float>(), subs = new List<float>();
            public int frames, inView, occluded, visible;
            public readonly List<float> offX = new List<float>(), offY = new List<float>();

            static float Pct(List<float> v, float q)
            {
                if (v.Count == 0) return 0f;
                var a = v.ToArray(); Array.Sort(a);
                return a[Mathf.Clamp(Mathf.RoundToInt(q * (a.Length - 1)), 0, a.Length - 1)];
            }
            static float Mean(List<float> v) { if (v.Count == 0) return 0f; float t = 0f; foreach (var x in v) t += x; return t / v.Count; }
            static string F(float x) => x.ToString("F2", CultureInfo.InvariantCulture);
            static string Stat(List<float> v) => $"{{\"mittel\": {F(Mean(v))}, \"p10\": {F(Pct(v, 0.1f))}, \"p95\": {F(Pct(v, 0.95f))}, \"min\": {F(Pct(v, 0f))}, \"max\": {F(Pct(v, 1f))}}}";

            public string Json(float wallSeconds, int frameCount, long subTotal, float adaptPx, bool ride, int fps)
            {
                var warn = new List<string>();
                int n = Mathf.Max(1, frames);
                float over6 = 0f; foreach (var x in step) if (x > 6f) over6++;
                over6 = step.Count > 0 ? 100f * over6 / step.Count : 0f;
                if (over6 > 5f) warn.Add($"Ghosting-Gefahr: Teilbildschritt ueber 6 px in {over6:F0} % der Frames (groesster {F(Pct(step, 1f))} px)");
                if (hasWhoop)
                {
                    float vis = 100f * visible / n, occ = 100f * occluded / n;
                    if (vis < 90f) warn.Add($"Whoop nur in {vis:F0} % der Frames sichtbar");
                    if (occ > 10f) warn.Add($"Whoop in {occ:F0} % der Frames verdeckt (Collider oder Kronen)");
                    if (Mean(px) < 150f || Pct(px, 0.1f) < 110f) warn.Add($"Whoop klein: mittlere Breite {Mean(px):F0} px, 10 %-Wert {Pct(px, 0.1f):F0} px");
                    if (Mean(px) > 320f) warn.Add($"Whoop sehr gross: mittlere Breite {Mean(px):F0} px");
                }
                if (!ride && roll.Count > 0)
                {
                    var ar = new List<float>(); foreach (var x in roll) ar.Add(Mathf.Abs(x));
                    if (Mean(ar) > 3f) warn.Add($"Horizont geneigt: mittlere Rollung {Mean(ar):F1} Grad");
                }
                var sb = new StringBuilder();
                sb.Append("{\n");
                sb.Append($"  \"frames_im_clip\": {frames}, \"alle_frames\": {frameCount}, \"renderzeit_s\": {wallSeconds.ToString("F0", CultureInfo.InvariantCulture)}, \"renderzeit_je_clipsekunde_s\": {F(wallSeconds / Mathf.Max(0.1f, frameCount / (float)fps))},\n");
                sb.Append($"  \"teilbilder_im_mittel\": {F(frameCount > 0 ? (float)subTotal / frameCount : 0f)}, \"adapt_px\": {F(adaptPx)},\n");
                sb.Append($"  \"bewegungsunschaerfe_px\": {Stat(shift)},\n");
                sb.Append($"  \"teilbildschritt_px\": {Stat(step)}, \"teilbildschritt_ueber_6px_prozent\": {F(over6)},\n");
                sb.Append($"  \"teilbilder\": {Stat(subs)},\n");
                if (hasWhoop)
                {
                    sb.Append($"  \"whoop\": {{\"sichtbar_prozent\": {F(100f * visible / n)}, \"im_bild_prozent\": {F(100f * inView / n)}, \"verdeckt_prozent\": {F(100f * occluded / n)},\n");
                    sb.Append($"    \"breite_px\": {Stat(px)}, \"abstand_m\": {Stat(dist)},\n");
                    sb.Append($"    \"lage_x\": {Stat(offX)}, \"lage_y\": {Stat(offY)}, \"hinweis\": \"Verdeckung nach Modell (Strahl gegen Collider, Sehnenlaenge in Kronen-Ellipsoiden ab 1,2 m); Breite = 8,5 cm Whoop nach Abstand und Brennweite\"}},\n");
                }
                if (roll.Count > 0)
                {
                    var ar = new List<float>(); foreach (var x in roll) ar.Add(Mathf.Abs(x));
                    sb.Append($"  \"horizont_rollung_grad\": {{\"mittel_abs\": {F(Mean(ar))}, \"max_abs\": {F(Pct(ar, 1f))}}}, \"kamera_nick_grad\": {Stat(pitch)},\n");
                }
                // per frame (for the checks of the encoder: ghosting is only judged on the frames that really blur, the whoop's blue where it should be)
                string Arr(List<float> v, string fmt) { var sa = new StringBuilder("["); for (int i = 0; i < v.Count; i++) { if (i > 0) sa.Append(","); sa.Append(v[i].ToString(fmt, CultureInfo.InvariantCulture)); } return sa.ToString() + "]"; }
                sb.Append($"  \"je_frame\": {{\"unschaerfe_px\": {Arr(shift, "F0")}, \"teilbilder\": {Arr(subs, "F0")}, \"whoop_x\": {Arr(offX, "F3")}, \"whoop_y\": {Arr(offY, "F3")}, \"whoop_px\": {Arr(px, "F0")}}},\n");
                sb.Append("  \"warnungen\": [" + (warn.Count > 0 ? "\"" + string.Join("\", \"", warn) + "\"" : "") + "]\n}\n");
                return sb.ToString();
            }
        }

        void MeasureFrame(QStats q, KinoShot s, float tOut, Func<float, Vector3?> droneTrack, List<KinoCheck.Crown> crowns, float shiftPx, int subN)
        {
            q.frames++;
            q.shift.Add(shiftPx); q.step.Add(subN <= 1 ? 0f : shiftPx / subN); q.subs.Add(subN);
            Place(s.Sample(tOut), s, null, tOut);
            var f = cam.transform.forward;
            q.pitch.Add(Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg);
            q.roll.Add(Mathf.Atan2(cam.transform.right.y, cam.transform.up.y) * Mathf.Rad2Deg);
            if (droneTrack == null) return;
            var d = droneTrack(tOut);
            if (!d.HasValue) return;
            var vp = cam.WorldToViewportPoint(d.Value);
            bool inView = vp.z > 0f && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.03f && vp.y < 0.97f;
            float dist = Vector3.Distance(cam.transform.position, d.Value);
            float fpx = 0.5f * W * cam.projectionMatrix.m00;
            q.px.Add(0.085f * fpx / Mathf.Max(0.05f, dist)); q.dist.Add(dist);
            q.offX.Add(vp.x - 0.5f); q.offY.Add(vp.y - 0.5f);
            bool occ = checker.Occluded(crowns, cam.transform.position, d.Value);
            if (inView) q.inView++;
            if (occ) q.occluded++;
            if (inView && !occ) q.visible++;
        }

        /// <summary>The check's envelopes: `opt envelope camR droneR` (default 0.5 m for the camera, 0.09 m for the whoop; a camera that
        /// sits on the drone takes the drone's); -kinoenv overrides the camera's.</summary>
        void Envelopes(KinoShot s, out float camR, out float droneR)
        {
            droneR = 0.09f;
            bool ride = s.opts.ContainsKey("ride");
            camR = ride ? droneR : 0.5f;
            if (s.opts.TryGetValue("envelope", out var e)) { camR = F(e[0]); if (e.Length > 1) droneR = F(e[1]); }
            float ov = ArgFloat("-kinoenv", -1f);
            if (ov > 0f) camR = ov;
        }

        void PrepareShot(KinoShot s)
        {
            s.handle = handle;
            if (s.agl) s.toWorld = p => new KVec(p.x, p.y + Ground(p.x, p.z), p.z);
            if (s.leader != null)
            {
                s.leader.handle = handle;
                if (s.leader.agl) s.leader.toWorld = p => new KVec(p.x, p.y + Ground(p.x, p.z), p.z);
            }
        }

        Func<float, Vector3?> DroneTrack(KinoShot s)
        {
            if (s.leader == null || s.opts.ContainsKey("ride")) return null;
            return t =>
            {
                s.leader.Flight(s.Warp(t) + s.tofs, out var lp, out _, out _);
                return new Vector3(lp.x, lp.y, lp.z);
            };
        }

        void CheckOnly(KinoShot s)
        {
            PrepareShot(s);
            Envelopes(s, out float camR, out float droneR);
            var res = checker.Run(s, camR, droneR, DroneTrack(s), handle);
            string dir = Path.Combine(outDir, s.id);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, s.id + ".check.json"), res.Json());
            Debug.Log(res.Line());
            foreach (var g in res.groups) Debug.Log($"KINO: CHECK-Bereich {s.id}: {g.who} {g.why} t={g.t0:F2} bis {g.t1:F2} s, {g.n} Proben, am tiefsten {g.deepest:F2} m unter der Huelle bei ({g.pos.x:F1}, {g.pos.y:F1}, {g.pos.z:F1})");
        }

        static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        float Ground(float x, float z)
        {
            if (terrain == null) return 0f;
            return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }

        void Place(KinoPose p, KinoShot s, Drone drone, float t)
        {
            cam.targetTexture = cur;
            // portrait: the shot's own `opt pfov k` scales the horizontal fov (a 9:16 picture at the 16:9 fov would be a slit or a fisheye)
            float pf = H > W && s.opts.TryGetValue("pfov", out var pfo) ? F(pfo[0]) : 1f;
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(Mathf.Clamp(p.fov * pf, fovMin, fovMax), (float)W / H);
            var fwd = new Vector3(p.fwd.x, p.fwd.y, p.fwd.z);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            cam.transform.SetPositionAndRotation(new Vector3(p.pos.x, p.pos.y, p.pos.z),
                p.hasUp ? Quaternion.LookRotation(fwd.normalized, new Vector3(p.up.x, p.up.y, p.up.z))
                        : Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, -p.roll));
            if (dof != null && s.dof > 0f)
            {
                dof.focusDistance.Override(Mathf.Max(0.1f, p.focus));
            }
            if (drone != null && drone.quad != null) drone.Apply(t);
        }

        // ---------------------------------------------------------------- sun, depth of field

        DepthOfField dof;

        void SetupDof(KinoShot s)
        {
            dof = null;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!v.isGlobal || v.sharedProfile == null) continue;
                var prof = v.profile;
                if (!prof.TryGet(out DepthOfField d)) d = prof.Add<DepthOfField>(true);
                d.active = s.dof > 0f;
                if (s.dof > 0f)
                {
                    d.mode.Override(DepthOfFieldMode.Bokeh);
                    d.focalLength.Override(s.opts.TryGetValue("focal", out var fo) ? F(fo[0]) : 50f);
                    d.aperture.Override(s.dof);
                    d.bladeCount.Override(7);
                    d.focusDistance.Override(2f);
                    dof = d;
                }
                break;
            }
        }

        /// <summary>opt lens intensity [scale]: barrel distortion of the picture's edge (a fisheye FPV lens; intensity 0..-1, URP LensDistortion).
        /// opt grade saturation contrast [exposure [vignette]]: a flat, matte, desaturated picture (an overcast day for the whoop line).
        /// Both only if the shot says so; one process renders one clip, so nothing has to be reset.</summary>
        void ApplyGrade(KinoShot s)
        {
            bool hasLens = s.opts.TryGetValue("lens", out var lo), hasGrade = s.opts.TryGetValue("grade", out var go);
            if (!hasLens && !hasGrade) return;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!v.isGlobal || v.sharedProfile == null) continue;
                var prof = v.profile;
                if (hasLens)
                {
                    if (!prof.TryGet(out LensDistortion ld)) ld = prof.Add<LensDistortion>(true);
                    ld.active = true;
                    ld.intensity.Override(Mathf.Clamp(F(lo[0]), -1f, 1f));
                    ld.scale.Override(lo.Length > 1 ? F(lo[1]) : 1f);
                    ld.xMultiplier.Override(1f); ld.yMultiplier.Override(1f);
                }
                if (hasGrade)
                {
                    if (!prof.TryGet(out ColorAdjustments ca)) ca = prof.Add<ColorAdjustments>(true);
                    ca.saturation.Override(F(go[0]));
                    if (go.Length > 1) ca.contrast.Override(F(go[1]));
                    if (go.Length > 2) ca.postExposure.Override(F(go[2]));
                    if (go.Length > 3 && prof.TryGet(out Vignette vg)) vg.intensity.Override(F(go[3]));
                    if (prof.TryGet(out Bloom bl)) bl.intensity.Override(Mathf.Min(bl.intensity.value, 0.15f));
                }
                break;
            }
        }

        /// <summary>opt sun elevation yaw [intensity [r g b]]: another sun than the game's (S01 is a morning).</summary>
        void ApplySun(KinoShot s)
        {
            if (!s.opts.TryGetValue("sun", out var o) || RenderSettings.sun == null) return;
            var sun = RenderSettings.sun;
            sun.transform.rotation = Quaternion.Euler(F(o[0]), F(o[1]), 0f);
            if (o.Length > 2) sun.intensity = F(o[2]);
            if (o.Length > 5) sun.color = new Color(F(o[3]), F(o[4]), F(o[5]));
            var cs = sun.GetComponent<Wolkenschatten>();
            if (cs != null) cs.enabled = false;
            DynamicGI.UpdateEnvironment();
        }

        // ---------------------------------------------------------------- picture and checks

        /// <summary>The finished frame: scaled down from the big texture, read into readTex; with accumulate, added to acc (the CPU way,
        /// without the GPU sum).</summary>
        void ReadInto(bool accumulate)
        {
            Graphics.Blit(cur, small);     // bilinear: at 2 x supersampling each pixel is the mean of 2 x 2
            ReadSmall();
            if (accumulate)
            {
                readTex.GetRawTextureData<byte>().CopyTo(bytes);
                for (int i = 0; i < bytes.Length; i++) acc[i] += bytes[i];
            }
        }

        void ReadSmall()
        {
            var before = RenderTexture.active;
            RenderTexture.active = small;
            readTex.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
            RenderTexture.active = before;
        }

        void ClearAcc()
        {
            var before = RenderTexture.active;
            RenderTexture.active = accRT;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
        }

        void Probe(Vector3 pos, bool havePrev, Vector3 prev, float t, List<string> hits, ref float minAgl)
        {
            int mask = ~(1 << 2);
            bool inside = Physics.CheckSphere(pos, 0.2f, mask, QueryTriggerInteraction.Ignore);
            bool crossed = havePrev && Physics.Linecast(prev, pos, mask, QueryTriggerInteraction.Ignore);
            if (inside || crossed) hits.Add($"t={t:F2} bei ({pos.x:F0}, {pos.y:F1}, {pos.z:F0})");
            if (Physics.Raycast(pos + Vector3.up * 0.01f, Vector3.down, out var hit, 500f, mask, QueryTriggerInteraction.Ignore))
                minAgl = Mathf.Min(minAgl, hit.distance);
        }

        // ---------------------------------------------------------------- the drone standing in the grass (S01)

        sealed class Drone
        {
            public QuadController quad;
            public Vector3 basePos; public Quaternion baseRot;
            public float spin0 = 1e9f, spin1 = 1e9f, rpm = 0f, lift0 = 1e9f, lift1 = 1e9f, liftH;
            public KinoShot flight; public float lean;

            public void Apply(float t)
            {
                if (flight != null && flight.leader.recorded != null)
                {
                    // the recorded flight: position, attitude and the motors' speeds frame by frame
                    float tr = flight.Warp(t) + flight.tofs;
                    var rp = new float[4];
                    flight.leader.Body(tr, out var bp, out var bf, out var bu, out _, rp);
                    quad.transform.SetPositionAndRotation(new Vector3(bp.x, bp.y, bp.z),
                        Quaternion.LookRotation(new Vector3(bf.x, bf.y, bf.z), new Vector3(bu.x, bu.y, bu.z)));
                    for (int i = 0; i < 4; i++)
                        quad.Dyn.Omega[i] = flight.leader.recorded.hasRpm ? (flight.leader.recorded.rpmIsRad ? rp[i] : rp[i] * 2f * Mathf.PI / 60f) : rpm * 2f * Mathf.PI / 60f;
                    return;
                }
                if (flight != null)
                {
                    float tw = flight.Warp(t) + flight.tofs;
                    flight.leader.Flight(tw, out var lp, out var lf, out float lroll);
                    float elev = Mathf.Asin(Mathf.Clamp(lf.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float yaw = Mathf.Atan2(lf.x, lf.z) * Mathf.Rad2Deg;
                    float om = rpm * 2f * Mathf.PI / 60f;
                    for (int i = 0; i < 4; i++) quad.Dyn.Omega[i] = om;
                    quad.transform.SetPositionAndRotation(new Vector3(lp.x, lp.y, lp.z), Quaternion.Euler(-elev + lean, yaw, -lroll));
                    return;
                }
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(spin0, spin1, t));
                float omega = rpm * k * 2f * Mathf.PI / 60f;
                for (int i = 0; i < 4; i++) quad.Dyn.Omega[i] = omega;
                float l = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lift0, lift1, t));
                quad.transform.SetPositionAndRotation(basePos + Vector3.up * (liftH * l),
                    baseRot * Quaternion.Euler(6f * l, 0f, 1.5f * l));
            }
        }

        // ---------------------------------------------------------------- the states of the city

        /// <summary>
        /// The three states of S02 to S04: "gelaende" = terrain as plain clay and the water, nothing else; "rohbau" = the same and the
        /// buildings as white clay blocks rising from the middle outwards; "fertig" = the game as it is.
        /// </summary>
        sealed class World
        {
            readonly Terrain terrain;
            readonly Dictionary<string, GameObject> roots = new Dictionary<string, GameObject>();
            readonly List<GameObject> hideInClay = new List<GameObject>();
            GameObject buildings, umland, water;
            readonly Dictionary<Renderer, Material[]> original = new Dictionary<Renderer, Material[]>();
            readonly List<Renderer> buildingRenderers = new List<Renderer>(), umlandRenderers = new List<Renderer>();
            Material klotz, clay;
            Texture2D height;
            TreeField[] treeFields;
            string state = "fertig";
            Vector4 reveal = new Vector4(-120f, -120f, 1e6f, 120f);

            public World(Terrain t)
            {
                terrain = t;
                foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    string n = go.name;
                    if (n == "Gebäude") buildings = go;
                    else if (n == "Umland") umland = go;
                    else if (n == "Rhein und Mosel") water = go;
                    else if (n == "Straßen" || n == "Brücken" || n == "Spielplätze" || n == "Rheinseilbahn" || n == "Parkende Autos"
                             || n == "Stadtmöbel" || n == "Verkehr" || n == "Wahrzeichen" || n.StartsWith("Deutsches Eck"))
                        hideInClay.Add(go);
                }
                if (buildings != null) buildingRenderers.AddRange(buildings.GetComponentsInChildren<Renderer>());
                if (umland != null) umlandRenderers.AddRange(umland.GetComponentsInChildren<Renderer>());
                foreach (var r in buildingRenderers) original[r] = r.sharedMaterials;
                foreach (var r in umlandRenderers) original[r] = r.sharedMaterials;
                klotz = Resources.Load<Material>("KinoKlotz");
                if (klotz == null && Shader.Find("FPVSim/KinoKlotz") != null) klotz = new Material(Shader.Find("FPVSim/KinoKlotz"));
                if (klotz != null) klotz = new Material(klotz);
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                clay = new Material(lit) { name = "KinoTon" };
                clay.SetColor("_BaseColor", new Color(0.62f, 0.57f, 0.50f));
                clay.SetFloat("_Smoothness", 0.04f);
                clay.SetFloat("_Metallic", 0f);
                BakeHeights();
                Debug.Log($"KINO: Welt – Gebäude {buildingRenderers.Count} Kacheln, Umland {umlandRenderers.Count}, Klotz-Material {(klotz != null ? "ja" : "NEIN")}, ausblendbar {hideInClay.Count}");
            }

            /// <summary>The terrain's ground height on a grid, for the shader of the rising blocks.</summary>
            void BakeHeights()
            {
                if (terrain == null) return;
                const int N = 1024;
                var size = terrain.terrainData.size;
                var o = terrain.transform.position;
                var px = new float[N * N];
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        float x = o.x + (i + 0.5f) / N * size.x, z = o.z + (j + 0.5f) / N * size.z;
                        px[j * N + i] = terrain.SampleHeight(new Vector3(x, 0f, z)) + o.y;
                    }
                height = new Texture2D(N, N, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "KinoHoehe" };
                height.SetPixelData(px, 0);
                height.Apply(false, true);
                Shader.SetGlobalTexture("_KinoHeight", height);
                Shader.SetGlobalVector("_KinoHeightRect", new Vector4(o.x, o.z, 1f / size.x, 1f / size.z));
                Shader.SetGlobalFloat("_KinoMaxGrow", 160f);
            }

            public void Set(string s)
            {
                state = s;
                bool clayCity = s == "gelaende" || s == "rohbau";
                foreach (var go in hideInClay) if (go != null) go.SetActive(!clayCity);
                foreach (var g in FindObjectsByType<Gondeln>(FindObjectsSortMode.None))
                    if (g.cabins != null) foreach (var c in g.cabins) if (c != null) c.gameObject.SetActive(!clayCity);
                if (buildings != null) buildings.SetActive(s != "gelaende");
                foreach (var r in buildingRenderers)
                    if (r != null) r.sharedMaterials = Fill(s == "rohbau" ? klotz : null, r);
                foreach (var r in umlandRenderers)
                    if (r != null) r.sharedMaterials = Fill(clayCity ? clay : null, r);
                Shader.SetGlobalFloat("_KinoClay", clayCity ? 1f : 0f);
                SetTrees(!clayCity);
                if (s == "rohbau") SetReveal(0f);
                else Shader.SetGlobalVector("_KinoReveal", new Vector4(0f, 0f, 1e6f, 100f));
            }

            Material[] Fill(Material m, Renderer r)
            {
                var orig = original[r];
                if (m == null) return orig;
                var a = new Material[orig.Length];
                for (int i = 0; i < a.Length; i++) a[i] = m;
                return a;
            }

            void SetTrees(bool on)
            {
                if (treeFields == null || treeFields.Length == 0) treeFields = FindObjectsByType<TreeField>(FindObjectsSortMode.None);
                foreach (var tf in treeFields) if (tf != null) tf.enabled = on;
                if (terrain != null) terrain.drawTreesAndFoliage = on && (treeFields == null || treeFields.Length == 0);
            }

            /// <summary>The rising of the blocks: radius of the reveal in metres.</summary>
            void SetReveal(float radius)
            {
                reveal.z = radius;
                Shader.SetGlobalVector("_KinoReveal", reveal);
            }

            /// <summary>Once per picture: in "rohbau" the reveal radius follows the shot's time (opt reveal t0 t1 [cx cz rmax soft]).</summary>
            public void Tick(KinoShot s, float t)
            {
                if (state != "rohbau") return;
                float t0 = 0.3f, t1 = s.duration - 0.2f, rmax = 1500f;
                reveal.x = -120f; reveal.y = -120f; reveal.w = 160f;
                if (s.opts.TryGetValue("reveal", out var o))
                {
                    t0 = F(o[0]); t1 = F(o[1]);
                    if (o.Length > 3) { reveal.x = F(o[2]); reveal.y = F(o[3]); }
                    if (o.Length > 4) rmax = F(o[4]);
                    if (o.Length > 5) reveal.w = F(o[5]);
                }
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(t0, t1, t));
                SetReveal(k * (rmax + reveal.w));
            }
        }

        // ---------------------------------------------------------------- map for planning (MAP)

        IEnumerator RunMap()
        {
            string dir = Path.Combine(outDir, "MAP");
            Directory.CreateDirectory(dir);
            Look.SetNight(false, false);
            world.Set("fertig");
            Shader.SetGlobalVector("_DunstParams", Vector4.zero);   // no haze seen from 2 km up
            float x0 = ArgFloat("-mapx", -1500f), z0 = ArgFloat("-mapz", -1500f), tile = ArgFloat("-maptile", 1000f);
            int nx = (int)ArgFloat("-mapnx", 3f), nz = (int)ArgFloat("-mapnz", 2f);
            const int N = 2048;
            var rt = new RenderTexture(N, N, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false, false);
            cam.targetTexture = rt;
            cam.orthographic = true;
            cam.orthographicSize = tile / 2f;
            cam.nearClipPlane = 10f; cam.farClipPlane = 5000f;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float cx = x0 + (i + 0.5f) * tile, cz = z0 + (j + 0.5f) * tile;
                    cam.transform.SetPositionAndRotation(new Vector3(cx, 2500f, cz), Quaternion.Euler(90f, 0f, 0f));
                    for (int k = 0; k < 12; k++) yield return null;
                    yield return new WaitForEndOfFrame();
                    var before = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, N, N), 0, 0, false);
                    RenderTexture.active = before;
                    var px = tex.GetPixels32();
                    // grid: every 100 m a thin line, every 500 m a thick magenta one (north is up, east is right)
                    for (int g = 0; g * 100f <= tile; g++)
                    {
                        float wx = x0 + i * tile + g * 100f;
                        bool major = Mathf.Abs(Mathf.Repeat(wx, 500f)) < 1f || Mathf.Abs(Mathf.Repeat(wx, 500f) - 500f) < 1f;
                        int col = Mathf.Clamp(Mathf.RoundToInt(g * 100f / tile * N), 0, N - 1);
                        for (int r = 0; r < N; r++) Mark(px, r * N + col, major);
                        float wz = z0 + j * tile + g * 100f;
                        bool majorZ = Mathf.Abs(Mathf.Repeat(wz, 500f)) < 1f || Mathf.Abs(Mathf.Repeat(wz, 500f) - 500f) < 1f;
                        int row = Mathf.Clamp(Mathf.RoundToInt(g * 100f / tile * N), 0, N - 1);
                        for (int c = 0; c < N; c++) Mark(px, row * N + c, majorZ);
                    }
                    tex.SetPixels32(px);
                    File.WriteAllBytes(Path.Combine(dir, $"map_x{x0 + i * tile:F0}_z{z0 + j * tile:F0}.png"), tex.EncodeToPNG());
                }
            cam.targetTexture = null;
            cam.orthographic = false;
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 7000f;
            Debug.Log("KINO: Karte fertig");
        }

        static void Mark(Color32[] px, int idx, bool major)
        {
            var c = px[idx];
            if (major) px[idx] = new Color32(255, 0, 255, 255);
            else px[idx] = new Color32((byte)(c.r / 2 + 100), (byte)(c.g / 2 + 100), (byte)(c.b / 2 + 100), 255);
        }

        // ---------------------------------------------------------------- the workshop pages (S10)

        static string OsdDemo
        {
            get
            {
                string P(int x, int y) => (((x & 31) | ((y & 31) << 5)) | 0x0800).ToString();
                return "set craft_name = KOBLENZ5\nset osd_craft_name_pos = " + P(11, 0) + "\nset osd_vbat_pos = " + P(23, 14) +
                       "\nset osd_avg_cell_voltage_pos = " + P(23, 13) + "\nset osd_tim_1_pos = " + P(23, 0) +
                       "\nset osd_crosshairs_pos = " + P(13, 6) + "\nset osd_altitude_pos = " + P(2, 14) +
                       "\nset osd_throttle_pos = " + P(2, 13) + "\nset osd_mah_drawn_pos = " + P(2, 15) +
                       "\nset osd_current_pos = " + P(11, 15) + "\nset osd_flymode_pos = " + P(12, 14) + "\n";
            }
        }

        /// <summary>
        /// S10_werkstatt: the workshop's pages and the OSD as stills in the window's size (run with -screen-width 1920
        /// -screen-height 1080), over a view of the Rhine at the Deutsches Eck: rates, throttle curve, PIDs, camera, import, parts, two OSDs.
        /// </summary>
        QuadController quadCtl; Vector3 quadHome;

        IEnumerator RunWerkstatt()
        {
            string dir = Path.Combine(outDir, "S10_werkstatt");
            Directory.CreateDirectory(dir);
            Look.SetNight(false, false);
            world.Set("fertig");
            cam.targetTexture = null;
            cam.ResetAspect();
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(95f, (float)Screen.width / Screen.height);
            cam.transform.SetPositionAndRotation(new Vector3(-24f, 9f, 6f), Quaternion.LookRotation(new Vector3(60f, -1f, -70f), Vector3.up));
            yield return new WaitForSeconds(1f);
            Debug.Log($"KINO: Fenster {Screen.width}x{Screen.height}");
            var ws = FindAnyObjectByType<Workshop>();
            if (sim != null && ws != null)
            {
                sim.OpenWorkshop();
                var pages = new[] { ("rates", 1), ("pids", 2), ("import", 4), ("teile", 0), ("kamera", 3) };
                foreach (var (name, tab) in pages)
                {
                    ws.Tab = tab;
                    for (int k = 0; k < 8; k++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "werkstatt_" + name + ".png"));
                    yield return null; yield return null; yield return null;
                }
                ws.Close();
            }
            var osdc = FindAnyObjectByType<Osd>();
            if (osdc != null)
            {
                if (quadCtl != null) quadCtl.transform.position = quadHome + Vector3.up * 1.4f;   // so the OSD reads a plausible height
                var own = osdc.setup ?? SetupData.From(Presets.Nazgul5());
                var demo = own.Clone();
                BetaflightCli.Apply(demo, OsdDemo);
                foreach (var set in new[] { ("osd_klassisch", own), ("osd_echte_drohne", demo) })
                {
                    osdc.setup = set.Item2; osdc.visible = true; osdc.enabled = true;
                    for (int k = 0; k < 8; k++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, set.Item1 + ".png"));
                    yield return null; yield return null; yield return null;
                }
                osdc.enabled = false;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("KINO: Werkstatt fertig");
        }
    }
}
