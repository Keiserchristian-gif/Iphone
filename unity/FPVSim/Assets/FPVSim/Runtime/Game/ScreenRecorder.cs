using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using FPVSim.Core;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>Settings of the recorder (PlayerPrefs).</summary>
    public static class RecPrefs
    {
        const string KFps = "fpvsim.rec.fps", KOsd = "fpvsim.rec.osd", KBadge = "fpvsim.rec.badge", KDir = "fpvsim.rec.dir";
        public static int Fps { get => PlayerPrefs.GetInt(KFps, 30) >= 60 ? 60 : 30; set => PlayerPrefs.SetInt(KFps, value >= 60 ? 60 : 30); }
        /// <summary>OSD (and messages) in the video. Off: the OSD is hidden while recording.</summary>
        public static bool WithOsd { get => PlayerPrefs.GetInt(KOsd, 1) == 1; set => PlayerPrefs.SetInt(KOsd, value ? 1 : 0); }
        /// <summary>The "REC 00:12" badge inside the video. Off: the badge is a window of its own above the game, not recorded.</summary>
        public static bool BadgeInVideo { get => PlayerPrefs.GetInt(KBadge, 0) == 1; set => PlayerPrefs.SetInt(KBadge, value ? 1 : 0); }
        /// <summary>Empty = the default (iCloud Drive, FPV Koblenz/Aufnahmen).</summary>
        public static string Dir { get => PlayerPrefs.GetString(KDir, ""); set { PlayerPrefs.SetString(KDir, value ?? ""); PlayerPrefs.Save(); } }
    }

    /// <summary>
    /// Records what the pilot sees (the game picture with OSD, without the menu) into an H.264 MP4 at up to 1920 x 1080 (the window is scaled to fit): the frame is copied from the screen at the end of each frame into a render texture, read back
    /// without stalling (AsyncGPUReadback) and handed to the macOS plugin FPVRecorder (AVAssetWriter). The file is written in a local
    /// staging folder and moved to the target folder when it is finished, so iCloud never sees a half-written file.
    /// Start and stop: action "Aufnahme" (key F9, radio switch or button), the menu, or -rectest. Off macOS the recorder reports it cannot record.
    /// </summary>
    public class ScreenRecorder : MonoBehaviour
    {
        static class Native
        {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            const string Lib = "FPVRecorder";
            [DllImport(Lib)] public static extern int FPVRec_Start([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int outW, int outH, int w, int h, int fps, int kbps);
            [DllImport(Lib)] public static extern int FPVRec_Push(IntPtr data, int w, int h, double pts);
            [DllImport(Lib)] public static extern int FPVRec_Stop(double endPts);
            [DllImport(Lib)] public static extern int FPVRec_Status();
            [DllImport(Lib)] public static extern long FPVRec_Frames();
            [DllImport(Lib)] public static extern long FPVRec_Dropped();
            [DllImport(Lib)] public static extern IntPtr FPVRec_Error();
            [DllImport(Lib)] public static extern void FPVRec_Reset();
            [DllImport(Lib)] public static extern void FPVRec_Overlay([MarshalAs(UnmanagedType.LPUTF8Str)] string text, int visible);
            [DllImport(Lib)] public static extern int FPVRec_OverlayVisible();
            public const bool Supported = true;
#else
            public const bool Supported = false;
            public static int FPVRec_Start(string path, int outW, int outH, int w, int h, int fps, int kbps) => 0;
            public static int FPVRec_Push(IntPtr data, int w, int h, double pts) => -1;
            public static int FPVRec_Stop(double endPts) => 0;
            public static int FPVRec_Status() => 0;
            public static long FPVRec_Frames() => 0;
            public static long FPVRec_Dropped() => 0;
            public static IntPtr FPVRec_Error() => IntPtr.Zero;
            public static void FPVRec_Reset() { }
            public static void FPVRec_Overlay(string text, int visible) { }
            public static int FPVRec_OverlayVisible() => 0;
#endif
        }

        public bool Recording { get; private set; }
        public bool Finishing { get; private set; }
        /// <summary>Menu, wizard or workshop is open: no new frames (the video holds the last picture).</summary>
        public bool Paused;
        public double Elapsed => Recording ? Time.realtimeSinceStartupAsDouble - t0 : 0.0;
        public string LastFile = "", LastMessage = "";
        public bool Supported => Native.Supported && nativeOk;
        public Action started, stopped;

        // where the pilot sees it (menu)
        public string TargetDir(out bool fellBack)
        {
            string chosen = RecPrefs.Dir;
            string dir = RecPaths.Resolve(chosen, Home(), Directory.Exists, out fellBack);
            return dir;
        }

        public static string Home()
        {
            string h = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(h)) h = Environment.GetEnvironmentVariable("HOME") ?? "";
            return h;
        }

        bool nativeOk = true;
        double t0, lastPts;
        long lastIdx = -1;
        int fps = 30, pending;
        string stagePath = "", finalPath = "";
        bool keepStage;                  // -recout: the file stays where it was asked for
        RenderTexture screenRT, outRT;
        readonly RecordGate gate = new RecordGate();
        float nextOverlay;
        bool overlayShown;
        public long Frames => Native.Supported && nativeOk ? SafeFrames() : 0;
        public long Dropped { get; private set; }

        long SafeFrames() { try { return Native.FPVRec_Frames(); } catch (Exception) { return 0; } }

        // ---- command line self test ----

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        static bool Flag(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        void Start()
        {
            string rt = Arg("-rectest");
            if (rt != null && float.TryParse(rt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float secs)) StartCoroutine(SelfTest(secs));
            else if (Flag("-benchrec")) StartCoroutine(BenchRec());
        }

        /// <summary>-rectest 5 -recout file.mp4 [-recfps 60] [-recosd 0]: records that many seconds and quits.</summary>
        IEnumerator SelfTest(float secs)
        {
            // the test's own settings must not change the pilot's saved ones: remember and restore them
            int oldFps = RecPrefs.Fps; bool oldOsd = RecPrefs.WithOsd;
            string fp = Arg("-recfps");
            if (fp == "60" || fp == "30") RecPrefs.Fps = int.Parse(fp);
            if (Arg("-recosd") == "0") RecPrefs.WithOsd = false;
            yield return new WaitForSecondsRealtime(2.5f);
            var sim = FindAnyObjectByType<SimManager>();
            string outArg = Arg("-recout");
            bool ok = Begin(outArg);
            Debug.Log("FPV Sim: Aufnahmetest gestartet: " + ok + " " + LastMessage);
            if (!ok) { Application.Quit(1); yield break; }
            float t = 0f;
            while (t < secs)
            {
                t += Time.unscaledDeltaTime;
                if (sim != null) sim.RecTestStep(t, secs);
                yield return null;
            }
            string badge = "";
            try { badge = Native.FPVRec_OverlayVisible() == 1 ? "REC-Anzeige sichtbar" : "REC-Anzeige nicht sichtbar"; } catch (Exception) { }
            Debug.Log("FPV Sim: Aufnahmetest: " + badge);
            End();
            while (Recording || Finishing) yield return null;
            long size = File.Exists(LastFile) ? new FileInfo(LastFile).Length : -1;
            Debug.Log("FPV Sim: Aufnahmetest fertig: " + LastFile + " (" + size + " Bytes), Bilder " + frames + ", verworfen " + Dropped + ", " + LastMessage);
            RecPrefs.Fps = oldFps; RecPrefs.WithOsd = oldOsd; PlayerPrefs.Save();
            Application.Quit(size > 0 ? 0 : 2);
        }

        long frames;
        int capW = RecMath.OutW, capH = RecMath.OutH;   // size of the frames handed to the plugin: the window's shape at the start, 1080 high

        IEnumerator BenchRec()
        {
            yield return new WaitForSecondsRealtime(1.0f);
            bool ok = Begin(Path.Combine(Application.temporaryCachePath, "bench_rec.mp4"));
            Debug.Log("FPV Sim: Benchmark mit Aufnahme gestartet: " + ok);
        }

        // ---- start / stop ----

        public void Toggle() { if (Recording) End(); else if (!Finishing) Begin(); }

        /// <summary>outOverride: a file (or folder) to write to instead of the target folder.</summary>
        public bool Begin(string outOverride = null)
        {
            if (Recording || Finishing) return false;
            if (!Native.Supported) { Fail("Aufnahme gibt es nur auf dem Mac."); return false; }
            fps = RecPrefs.Fps;
            string name = RecMath.FileName(DateTime.Now);
            try
            {
                if (!string.IsNullOrEmpty(outOverride))
                {
                    keepStage = true;
                    string ext = Path.GetExtension(outOverride).ToLowerInvariant();
                    finalPath = ext == ".mp4" || ext == ".mov" ? outOverride : Path.Combine(outOverride, name);
                    stagePath = finalPath;
                }
                else
                {
                    keepStage = false;
                    string dir = TargetDir(out _);
                    finalPath = Path.Combine(dir, name);
                    stagePath = Path.Combine(RecPaths.Staging(Home()), name);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(stagePath));
                RecMath.FitSize(Screen.width, Screen.height, out capW, out capH);
                int r = Native.FPVRec_Start(stagePath, RecMath.OutW, RecMath.OutH, capW, capH, fps, RecMath.BitrateKbps(fps));
                if (r != 1) { Fail("Aufnahme nicht gestartet: " + NativeError()); return false; }
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                nativeOk = false;
                Fail("Aufnahme-Plugin nicht gefunden (FPVRecorder.bundle).");
                return false;
            }
            catch (Exception e) { Fail("Aufnahme nicht gestartet: " + e.Message); return false; }

            EnsureTextures();
            Recording = true; Dropped = 0; frames = 0; pending = 0; lastIdx = -1; lastPts = 0;
            t0 = Time.realtimeSinceStartupAsDouble;
            gate.Start(0f);
            LastMessage = "Aufnahme läuft";
            Toast.Show("AUFNAHME GESTARTET", 1.6f);
            started?.Invoke();
            StartCoroutine(CaptureLoop());
            return true;
        }

        public void End()
        {
            if (!Recording) return;
            Recording = false;
            Finishing = true;
            StartCoroutine(Finish());
            SetOverlay(false);
            stopped?.Invoke();
        }

        void Fail(string msg)
        {
            LastMessage = msg;
            Toast.Show(msg, 3.5f, true);
            Debug.LogWarning("FPV Sim: " + msg);
        }

        static string NativeError()
        {
            try { var p = Native.FPVRec_Error(); return p == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(p); } catch (Exception) { return ""; }
        }

        void EnsureTextures()
        {
            if (outRT == null)
            {
                outRT = new RenderTexture(capW, capH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default) { name = "Aufnahme 1080p", filterMode = FilterMode.Bilinear };
                outRT.Create();
            }
        }

        void ReleaseTextures()
        {
            if (screenRT != null) { screenRT.Release(); Destroy(screenRT); screenRT = null; }
            if (outRT != null) { outRT.Release(); Destroy(outRT); outRT = null; }
        }

        bool flip = Flag("-recflip");

        IEnumerator CaptureLoop()
        {
            var eof = new WaitForEndOfFrame();
            while (Recording)
            {
                yield return eof;
                if (!Recording) break;
                if (Paused) continue;
                double el = Time.realtimeSinceStartupAsDouble - t0;
                long idx = RecMath.FrameIndex(el, fps);
                if (idx <= lastIdx) continue;
                if (pending >= 3) { Dropped++; continue; }
                lastIdx = idx;
                CaptureFrame(idx / (double)fps);
            }
        }

        void CaptureFrame(double pts)
        {
            int w = Screen.width, h = Screen.height;
            if (w < 16 || h < 16) return;
            if (screenRT == null || screenRT.width != w || screenRT.height != h)
            {
                if (screenRT != null) { screenRT.Release(); Destroy(screenRT); }
                screenRT = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default) { name = "Aufnahme Fenster" };
                screenRT.Create();
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(screenRT);
            if (flip) Graphics.Blit(screenRT, outRT, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(screenRT, outRT);
            pending++;
            lastPts = pts;
            AsyncGPUReadback.Request(outRT, 0, TextureFormat.BGRA32, req => OnReadback(req, pts));
        }

        unsafe void OnReadback(AsyncGPUReadbackRequest req, double pts)
        {
            pending--;
            if (req.hasError || !nativeOk || !(Recording || Finishing)) return;
            var data = req.GetData<byte>();
            if (data.Length < capW * capH * 4) return;
            try
            {
                int r = Native.FPVRec_Push((IntPtr)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(data), capW, capH, pts);
                if (r == 1) frames++; else if (r == 0) Dropped++;
            }
            catch (Exception e) { Debug.LogWarning("FPV Sim: Aufnahme-Plugin: " + e.Message); nativeOk = false; }
        }

        IEnumerator Finish()
        {
            float wait = 0f;
            while (pending > 0 && wait < 1.5f) { wait += Time.unscaledDeltaTime; yield return null; }
            double length = Time.realtimeSinceStartupAsDouble - t0;
            double endPts = Math.Max(lastPts + 1.0 / fps, 0.05);
            bool keep = gate.Stop((float)length);
            try { Native.FPVRec_Stop(endPts); } catch (Exception e) { Debug.LogWarning("FPV Sim: " + e.Message); }
            float t = 0f; int status = 2;
            while (t < 30f)
            {
                try { status = Native.FPVRec_Status(); } catch (Exception) { status = 4; }
                if (status == 3 || status == 4) break;
                t += Time.unscaledDeltaTime; yield return null;
            }
            string err = NativeError();
            try { Native.FPVRec_Reset(); } catch (Exception) { }
            ReleaseTextures();
            if (status != 3) { Fail("Aufnahme fehlgeschlagen: " + err); TryDelete(stagePath); }
            else if (!keep) { LastMessage = "Aufnahme unter 0,5 s verworfen"; Toast.Show("Aufnahme zu kurz, nicht gespeichert", 2.5f, true); TryDelete(stagePath); }
            else
            {
                string name = Path.GetFileName(finalPath);
                if (!keepStage)
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(finalPath));
                        string dst = finalPath;
                        for (int n = 2; File.Exists(dst); n++) dst = Path.Combine(Path.GetDirectoryName(finalPath), Path.GetFileNameWithoutExtension(finalPath) + " " + n + ".mp4");
                        File.Move(stagePath, dst);
                        finalPath = dst; name = Path.GetFileName(dst);
                    }
                    catch (Exception e)
                    {
                        // the target is not writable (iCloud off, no permission): the file stays in the local folder
                        finalPath = stagePath; name = Path.GetFileName(stagePath);
                        LastMessage = "Zielordner nicht beschreibbar (" + e.Message + "), Datei liegt in " + Path.GetDirectoryName(stagePath);
                        Debug.LogWarning("FPV Sim: " + LastMessage);
                    }
                }
                LastFile = finalPath;
                if (!LastMessage.StartsWith("Zielordner")) LastMessage = "Gespeichert: " + name;
                Toast.Show("Gespeichert: " + name, 4f);
            }
            Finishing = false;
        }

        static void TryDelete(string p) { try { if (File.Exists(p)) File.Delete(p); } catch (Exception) { } }

        // ---- badge ----

        void SetOverlay(bool on)
        {
            if (!Native.Supported || !nativeOk) return;
            try { Native.FPVRec_Overlay(on ? "REC " + RecMath.Clock(Elapsed) : "", on ? 1 : 0); overlayShown = on; }
            catch (Exception) { }
        }

        void Update()
        {
            if (Recording && !RecPrefs.BadgeInVideo && Time.unscaledTime >= nextOverlay)
            {
                nextOverlay = Time.unscaledTime + 0.5f;
                SetOverlay(true);
            }
            else if (Recording && RecPrefs.BadgeInVideo && overlayShown) SetOverlay(false);
        }

        GUIStyle badge;

        void OnGUI()
        {
            if (!Recording || !RecPrefs.BadgeInVideo || Event.current.type != EventType.Repaint) return;
            if (badge == null) badge = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            DrawBadge(badge, Elapsed);
        }

        /// <summary>The badge inside the picture: a red dot, "REC", the time. Also drawn by the photo tour.</summary>
        public static void DrawBadge(GUIStyle st, double seconds)
        {
            var s = MenuStyle.Get();
            float w = 150f, h = 34f;
            var r = new Rect((Screen.width - w) * 0.5f, 14f, w, h);
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(r, s.WhiteTex);
            GUI.color = (int)(Time.unscaledTime * 1.6f) % 2 == 0 ? new Color(1f, 0.2f, 0.2f, 1f) : new Color(1f, 0.2f, 0.2f, 0.45f);
            GUI.DrawTexture(new Rect(r.x + 14, r.y + h / 2 - 6, 12, 12), s.KnobTex);
            GUI.color = Color.white;
            st.normal.textColor = Color.white;
            GUI.Label(new Rect(r.x + 28, r.y, w - 28, h), "REC " + RecMath.Clock(seconds), st);
            GUI.color = old;
        }

        void OnApplicationQuit()
        {
            if (!Recording) return;
            Recording = false;
            Debug.Log("FPV Sim: Aufnahme beim Beenden: Bilder " + frames + ", verworfen " + Dropped);
            try
            {
                Native.FPVRec_Stop(lastPts + 1.0 / fps);
                for (int i = 0; i < 100 && Native.FPVRec_Status() == 2; i++) System.Threading.Thread.Sleep(30);
            }
            catch (Exception) { }
            SetOverlay(false);
        }
    }
}
