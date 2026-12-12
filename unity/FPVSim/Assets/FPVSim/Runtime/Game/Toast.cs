using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>A short message in the picture ("NEUSTART: Absturzstelle"), drawn from SimManager.OnGUI. Works while the OSD is off.</summary>
    public static class Toast
    {
        static string text = "";
        static float until, shownAt;
        static bool warn;
        static GUIStyle style, shadow;
        public static string Current => Time.unscaledTime < until ? text : "";
        /// <summary>The recorder turns this off while it records without OSD: nothing is drawn over the video.</summary>
        public static bool Hidden;

        public static void Show(string message, float seconds = 2.2f, bool warning = false)
        {
            text = message; shownAt = Time.unscaledTime; until = shownAt + seconds; warn = warning;
        }

        public static void Draw()
        {
            if (Hidden || Time.unscaledTime >= until || Event.current.type != EventType.Repaint) return;
            int fs = Mathf.Max(16, Screen.height / 32);
            if (style == null || style.fontSize != fs)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = fs, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = false };
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0, 0, 0, 0.85f);
            }
            float a = Mathf.Clamp01(Mathf.Min((Time.unscaledTime - shownAt) / 0.12f, (until - Time.unscaledTime) / 0.35f));
            style.normal.textColor = warn ? new Color(1f, 0.69f, 0.29f, a) : new Color(1f, 1f, 1f, a);
            shadow.normal.textColor = new Color(0, 0, 0, 0.85f * a);
            var r = new Rect(0, Screen.height * 0.16f, Screen.width, fs * 2f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, shadow);
            GUI.Label(r, text, style);
        }
    }
}
