using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>Betaflight-style on-screen display.</summary>
    public class Osd : MonoBehaviour
    {
        public QuadController quad;
        public RadioInput radio;
        public CameraRig rig;
        public VideoFeed feed;
        public bool visible = true;
        GUIStyle style, big;

        void Text(Rect r, string s, GUIStyle st)
        {
            var c = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            GUI.color = c;
            GUI.Label(r, s, st);
        }

        void OnGUI()
        {
            if (!visible || quad == null || quad.Dyn == null) return;
            int fs = Mathf.Max(14, Screen.height / 40);
            if (style == null || style.fontSize != fs)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = fs, fontStyle = FontStyle.Bold, richText = true };
                style.normal.textColor = Color.white;
                big = new GUIStyle(style) { fontSize = fs * 2, alignment = TextAnchor.MiddleCenter };
            }
            float W = Screen.width, H = Screen.height, m = fs * 1.2f, lh = fs * 1.5f;
            var b = quad.Dyn.Battery;
            float cell = b.Voltage / b.Cells;
            string vcol = cell < 3.4f ? "#ff4040" : cell < 3.6f ? "#ffc040" : "#ffffff";

            Text(new Rect(m, m, 600, lh), quad.Spec.displayName, style);
            Text(new Rect(m, m + lh, 600, lh), (quad.Fc.Mode == FlightMode.Angle ? "ANGLE" : "ACRO") + (rig != null && rig.mode != CamMode.Fpv ? "   " + (rig.mode == CamMode.Chase ? "CHASE" : "LOS") : ""), style);
            if (radio != null && radio.UsingKeyboard)
                Text(new Rect(m, m + 2 * lh, 900, lh), "<color=#ffc040>TASTATUR (Funke: Esc > Funke einrichten)</color>", style);

            int sec = Mathf.FloorToInt(quad.FlightTime);
            Text(new Rect(W - m - 200, m, 200, lh), $"{sec / 60:00}:{sec % 60:00}", new GUIStyle(style) { alignment = TextAnchor.UpperRight });
            if (feed != null)
            {
                int lq = Mathf.RoundToInt(feed.Quality * 100f);
                string lcol = lq < 30 ? "#ff4040" : lq < 60 ? "#ffc040" : "#ffffff";
                string kind = feed.mode == VideoMode.HD ? "HD" : "ANA";
                Text(new Rect(W - m - 300, m + lh, 300, lh), $"<color={lcol}>{kind} LQ {lq}%</color>", new GUIStyle(style) { alignment = TextAnchor.UpperRight });
            }

            Text(new Rect(m, H - m - 2 * lh, 600, lh), $"<color={vcol}>{cell:F2}V</color>  {b.Voltage:F1}V  {b.Current:F1}A", style);
            Text(new Rect(m, H - m - lh, 600, lh), $"{b.UsedMah:F0} mAh", style);

            var right = new GUIStyle(style) { alignment = TextAnchor.UpperRight };
            Text(new Rect(W - m - 400, H - m - 2 * lh, 400, lh), $"{quad.SpeedKmh:F0} km/h", right);
            Text(new Rect(W - m - 400, H - m - lh, 400, lh), $"ALT {quad.Altitude:F1} m   THR {quad.Fc.ThrottleStick * 100f:F0}%", right);

            string center = "";
            if (quad.Crashed) center = "CRASH  -  R: hier aufstellen   2x R: Start";
            else if (!string.IsNullOrEmpty(quad.Warning)) center = quad.Warning;
            else if (!quad.Fc.Armed) center = "DISARMED";
            else if (cell < 3.3f) center = "<color=#ff4040>AKKU LEER</color>";
            else if (feed != null && feed.Quality < 0.15f) center = "<color=#ff4040>SIGNAL SCHWACH – umkehren!</color>";
            if (center != "") Text(new Rect(0, H * 0.62f, W, fs * 3), center, big);

            // crosshair
            Text(new Rect(W / 2 - 50, H / 2 - lh / 2, 100, lh), "-+-", new GUIStyle(style) { alignment = TextAnchor.MiddleCenter });
        }
    }
}
