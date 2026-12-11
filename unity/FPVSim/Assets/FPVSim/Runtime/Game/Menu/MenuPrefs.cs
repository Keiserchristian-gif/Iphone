using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>Display settings of the menu (V-Sync, frame limit, FPS counter), stored in PlayerPrefs.</summary>
    public static class MenuPrefs
    {
        const string KVsync = "fpvsim.vsync", KLimit = "fpvsim.fpslimit", KFps = "fpvsim.showfps";

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(KVsync, 1) == 1;
            set { PlayerPrefs.SetInt(KVsync, value ? 1 : 0); Apply(); }
        }

        /// <summary>0 = unlimited, otherwise frames per second. Only used while V-Sync is off.</summary>
        public static int FpsLimit
        {
            get => PlayerPrefs.GetInt(KLimit, 0);
            set { PlayerPrefs.SetInt(KLimit, value); Apply(); }
        }

        public static bool ShowFps
        {
            get => PlayerPrefs.GetInt(KFps, 0) == 1;
            set => PlayerPrefs.SetInt(KFps, value ? 1 : 0);
        }

        public static void Apply()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = !VSync && FpsLimit > 0 ? FpsLimit : -1;
        }
    }

    /// <summary>Small frame counter in the top right corner, drawn from SimManager.OnGUI.</summary>
    public static class FpsOverlay
    {
        static float smooth = 1f / 60f;
        static GUIStyle style, shadow;

        public static void Draw()
        {
            if (!MenuPrefs.ShowFps || Event.current.type != EventType.Repaint) return;
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f) smooth = Mathf.Lerp(smooth, dt, 0.05f);
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
                style.normal.textColor = MenuStyle.Accent;
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0, 0, 0, 0.7f);
            }
            var r = new Rect(Screen.width - 180, 10, 168, 26);
            string t = Mathf.RoundToInt(1f / smooth) + " FPS";
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), t, shadow);
            GUI.Label(r, t, style);
        }
    }
}
