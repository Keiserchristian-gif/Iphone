using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>Display settings of the menu (V-Sync, frame limit, FPS counter), stored in PlayerPrefs.</summary>
    public static class MenuPrefs
    {
        const string KVsync = "fpvsim.vsync", KLimit = "fpvsim.fpslimit", KFps = "fpvsim.showfps", KSize = "fpvsim.menusize";

        public const float MinMenuSize = 0.6f, MaxMenuSize = 1f;
        /// <summary>Photo mode (-menusize 0.6): a menu size that is not saved and does not touch the player's setting. 0 = off.</summary>
        public static float SizeOverride;

        /// <summary>Size of the menu as a fraction of the biggest size that still fits the window (0.6 to 1, default 1).</summary>
        public static float MenuSize
        {
            get => SizeOverride > 0f ? Mathf.Clamp(SizeOverride, MinMenuSize, MaxMenuSize) : Mathf.Clamp(PlayerPrefs.GetFloat(KSize, MaxMenuSize), MinMenuSize, MaxMenuSize);
            set => PlayerPrefs.SetFloat(KSize, Mathf.Clamp(value, MinMenuSize, MaxMenuSize));
        }

        /// <summary>Scale for a menu panel of the given design size so it fills the window (minus a margin), times the user's menu size.
        /// Unlike before it grows beyond 1 on big or high-resolution windows, so the text stays readable.</summary>
        public static float MenuScale(float designW, float designH, float screenW, float screenH)
        {
            float fit = Mathf.Min((screenH - 16f) / designH, (screenW - 16f) / designW);
            return Mathf.Clamp(fit * MenuSize, 0.3f, 4f);
        }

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
        static int shownFps = -1; static string t = "";      // the text is made only when the number changes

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
            int f = Mathf.RoundToInt(1f / smooth);
            if (f != shownFps) { shownFps = f; t = f + " FPS"; }
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), t, shadow);
            GUI.Label(r, t, style);
        }
    }
}
