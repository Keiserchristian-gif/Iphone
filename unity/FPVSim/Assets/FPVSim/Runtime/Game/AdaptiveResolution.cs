using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// "Adaptive Auflösung": holds the frame rate at the screen's refresh (60 Hz on the MacBook Air) by drawing the
    /// picture a little smaller while frames run late, and back at full size once there is room again. With V-Sync a
    /// frame that misses the 16.7 ms of a 60 Hz screen waits for the next refresh and the picture drops to 30 fps for
    /// that moment; this is what is avoided. The steps are small (8 % less render scale each, at most down to 0.72, and
    /// the sun shadows' reach down to 60 %), the picture is scaled up with FSR, so on a photo the difference is hard to see.
    ///
    /// Down: three or more late frames among the last 30 (single hitches do not count), or without V-Sync an average
    /// below 65 fps. Up: after some seconds without late frames, one step is tried; if frames run late again within
    /// 2.5 s it goes back and waits twice as long before the next try (at most 40 s).
    /// Off for photos and film (their pictures must not change), on the Cinematic profile, with -adaptive 0, or in the graphics menu.
    /// </summary>
    public static class AdaptiveResolution
    {
        const string Key = "fpvsim.adaptive";
        public const float MinScale = 0.72f, Step = 0.92f;
        const int Window = 30;

        static bool init, enabled;
        static readonly float[] frames = new float[Window];
        static int count, head, sinceChange;
        static float scale = 1f, quietSince, probeAt = -1f, upWait = 3f;
        static readonly bool forbidden = PhotoTour.Requested || Kino.Requested;

        /// <summary>The render scale the adaptive resolution allows now (1 = no limit).</summary>
        public static float Scale => enabled && !forbidden && !Quality.Cinematic ? scale : 1f;

        /// <summary>
        /// The share of the sun shadows' reach kept now. A smaller picture alone helps little on the Air (0.86 render
        /// scale: +3 % fps, measured), the shadow casters in the far cascades weigh more; so each step down also pulls
        /// the shadows in a little (at the lowest step to 60 %: the far shadows fade into the haze, near ones stay).
        /// </summary>
        public static float ShadowFactor
        {
            get
            {
                if (!enabled || forbidden || Quality.Cinematic) return 1f;
                float top = Quality.BaseRenderScale, floor = Mathf.Min(MinScale, top);
                if (top - floor < 0.01f) return 1f;
                return Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(floor, top, scale));
            }
        }

        /// <summary>Number of steps taken down or up since the start, for the benchmark report.</summary>
        public static int Changes { get; private set; }

        public static bool Enabled
        {
            get { Init(); return enabled && !forbidden && !Quality.Cinematic; }
            set
            {
                Init();
                enabled = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                scale = 1f; count = 0;
                Quality.ApplyScale();
            }
        }

        static void Init()
        {
            if (init) return;
            init = true;
            enabled = PlayerPrefs.GetInt(Key, 1) == 1;
            int arg = Quality.DebugArg("-adaptive");
            if (arg >= 0) enabled = arg > 0;
        }

        /// <summary>The time one frame may take: the screen's refresh with V-Sync, the frame limit, else 60 fps.</summary>
        static float TargetMs()
        {
            if (QualitySettings.vSyncCount > 0)
            {
                double hz = Screen.currentResolution.refreshRateRatio.value;
                if (hz < 30 || hz > 500) hz = 60;
                return (float)(1000.0 / hz) * QualitySettings.vSyncCount;
            }
            if (Application.targetFrameRate > 0) return 1000f / Mathf.Min(Application.targetFrameRate, 60);
            return 1000f / 60f;
        }

        /// <summary>Called once per frame (from Quality.WatchScreen).</summary>
        public static void Tick()
        {
            Init();
            if (!enabled || forbidden || Quality.Cinematic || Application.isEditor) return;
            float dt = Time.unscaledDeltaTime * 1000f;
            float now = Time.unscaledTime;
            // the first frames after a change, a scene load or a pause say nothing about the load
            if (++sinceChange < 8 || Time.timeScale == 0f || dt > 250f) { count = 0; quietSince = now; return; }
            frames[head] = dt; head = (head + 1) % Window; if (count < Window) count++;
            if (count < Window) return;

            float target = TargetMs();
            bool vsync = QualitySettings.vSyncCount > 0 || Application.targetFrameRate > 0;
            int late = 0; float sum = 0f;
            for (int i = 0; i < Window; i++) { if (frames[i] > target * 1.15f) late++; sum += frames[i]; }
            bool slow = late >= 3 || (!vsync && sum / Window > target * 0.92f);
            float floor = Mathf.Min(MinScale, Quality.BaseRenderScale);
            float top = Quality.BaseRenderScale;
            if (scale > top) scale = top;

            if (slow)
            {
                if (probeAt >= 0f && now - probeAt < 2.5f) upWait = Mathf.Min(upWait * 2f, 40f);   // the last try up was too much
                probeAt = -1f;
                quietSince = now;
                if (scale > floor + 0.001f) Set(Mathf.Max(floor, scale * Step));
                return;
            }
            if (probeAt >= 0f && now - probeAt >= 2.5f) { probeAt = -1f; upWait = 3f; }   // the step up held
            if (scale < top - 0.001f && probeAt < 0f && now - quietSince > upWait)
            {
                probeAt = now;
                quietSince = now;
                Set(Mathf.Min(top, scale / Step));
            }
        }

        static void Set(float s)
        {
            if (s > Quality.BaseRenderScale - 0.02f) s = 1f;     // back at the top: no limit, no upscaling pass
            if (Mathf.Abs(s - scale) < 0.001f) return;
            scale = s;
            sinceChange = 0; count = 0;
            Changes++;
            Quality.ApplyScale();
        }
    }
}
