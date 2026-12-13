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
        /// <summary>The setup of the drone being flown; its craft name and the OSD layout of a real drone come from here.</summary>
        public SetupData setup;
        public bool visible = true;
        GUIStyle style, big, right, middle;   // made once per font size: a new style every frame fed the garbage collector

        void Text(Rect r, string s, GUIStyle st)
        {
            var c = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            GUI.color = c;
            GUI.Label(r, s, st);
        }

        /// <summary>One element of a read-in OSD layout at its character cell; nothing if the real OSD has it off.</summary>
        void At(OsdLayout lay, string id, string s, float W, float H, float lh)
        {
            var it = lay.Find(id);
            if (it == null || !it.visible) return;
            Text(new Rect(it.x / (float)lay.cols * W, it.y / (float)lay.rows * H, 520, lh), s, style);
        }

        void OnGUI()
        {
            using var _g = GcProbe.Measure("Osd.OnGUI");
            if (!visible || quad == null || quad.Dyn == null) return;
            if (Event.current.type != EventType.Repaint) return;     // only labels, nothing to lay out
            int fs = Mathf.Max(14, Screen.height / 40);
            if (style == null || style.fontSize != fs)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = fs, fontStyle = FontStyle.Bold, richText = true };
                style.normal.textColor = Color.white;
                big = new GUIStyle(style) { fontSize = fs * 2, alignment = TextAnchor.MiddleCenter };
                right = new GUIStyle(style) { alignment = TextAnchor.UpperRight };
                middle = new GUIStyle(style) { alignment = TextAnchor.MiddleCenter };
            }
            float W = Screen.width, H = Screen.height, m = fs * 1.2f, lh = fs * 1.5f;
            var b = quad.Dyn.Battery;
            float cell = b.Voltage / b.Cells;
            string vcol = cell < 3.4f ? "#ff4040" : cell < 3.6f ? "#ffc040" : "#ffffff";

            string craft = setup != null && !string.IsNullOrEmpty(setup.craftName) ? setup.craftName : quad.Spec.displayName;
            var lay = setup?.osd;
            bool real = lay != null && lay.HasItems;   // the OSD of the player's real drone, read over USB or from a diff
            if (!real) Text(new Rect(m, m, 600, lh), craft, style);
            if (!real)
            {
                Text(new Rect(m, m + lh, 600, lh), (quad.Fc.Mode == FlightMode.Angle ? "ANGLE" : "ACRO") + (rig != null && rig.mode != CamMode.Fpv ? "   " + (rig.mode == CamMode.Chase ? "CHASE" : "LOS") : ""), style);
                if (radio != null && radio.UsingKeyboard)
                    Text(new Rect(m, m + 2 * lh, 900, lh), "<color=#ffc040>TASTATUR (Funke: Esc > Funke einrichten)</color>", style);

                int sec = Mathf.FloorToInt(quad.FlightTime);
                Text(new Rect(W - m - 200, m, 200, lh), $"{sec / 60:00}:{sec % 60:00}", right);
                if (feed != null)
                {
                    int lq = Mathf.RoundToInt(feed.Quality * 100f);
                    string lcol = lq < 30 ? "#ff4040" : lq < 60 ? "#ffc040" : "#ffffff";
                    string kind = feed.mode == VideoMode.HD ? "HD" : "ANA";
                    Text(new Rect(W - m - 300, m + lh, 300, lh), $"<color={lcol}>{kind} LQ {lq}%</color>", right);
                }

                Text(new Rect(m, H - m - 2 * lh, 600, lh), $"<color={vcol}>{cell:F2}V</color>  {b.Voltage:F1}V  {b.Current:F1}A", style);
                Text(new Rect(m, H - m - lh, 600, lh), $"{b.UsedMah:F0} mAh", style);

                Text(new Rect(W - m - 400, H - m - 2 * lh, 400, lh), $"{quad.SpeedKmh:F0} km/h", right);
                Text(new Rect(W - m - 400, H - m - lh, 400, lh), $"ALT {quad.Altitude:F1} m   THR {quad.Fc.ThrottleStick * 100f:F0}%", right);

            }
            else
            {
                DrawReal(lay, craft, W, H, lh, cell, vcol, b);
            }

            string center = "";
            if (quad.Crashed) center = "CRASH  -  R: hier aufstellen   2x R: Start";
            else if (!string.IsNullOrEmpty(quad.Warning)) center = quad.Warning;
            else if (!quad.Fc.Armed) center = "DISARMED";
            else if (cell < 3.3f) center = "<color=#ff4040>AKKU LEER</color>";
            else if (feed != null && feed.Quality < 0.15f) center = "<color=#ff4040>SIGNAL SCHWACH – umkehren!</color>";
            if (center != "") Text(new Rect(0, H * 0.62f, W, fs * 3), center, big);

            // crosshair (a real OSD draws it where its layout puts it)
            if (!real) Text(new Rect(W / 2 - 50, H / 2 - lh / 2, 100, lh), "-+-", middle);
        }

        void DrawReal(OsdLayout lay, string craft, float W, float H, float lh, float cell, string vcol, Battery b)
        {
            int sec = Mathf.FloorToInt(quad.FlightTime);
            At(lay, "craft_name", craft, W, H, lh);
            At(lay, "flymode", quad.Fc.Mode == FlightMode.Angle ? "ANGLE" : "ACRO", W, H, lh);
            At(lay, "tim_1", $"{sec / 60:00}:{sec % 60:00}", W, H, lh);
            if (feed != null)
            {
                int lq = Mathf.RoundToInt(feed.Quality * 100f);
                At(lay, "link_quality", $"LQ {lq}", W, H, lh);
                At(lay, "rssi", $"RSSI {lq}%", W, H, lh);
            }
            At(lay, "vbat", $"{b.Voltage:F1}V", W, H, lh);
            At(lay, "avg_cell_voltage", $"<color={vcol}>{cell:F2}V</color>", W, H, lh);
            At(lay, "current", $"{b.Current:F1}A", W, H, lh);
            At(lay, "mah_drawn", $"{b.UsedMah:F0}mAh", W, H, lh);
            At(lay, "throttle", $"{quad.Fc.ThrottleStick * 100f:F0}", W, H, lh);
            At(lay, "altitude", $"{quad.Altitude:F1}m", W, H, lh);
            At(lay, "gps_speed", $"{quad.SpeedKmh:F0}km/h", W, H, lh);
            if (!quad.Fc.Armed) At(lay, "disarmed", "DISARMED", W, H, lh);
            var ch = lay.Find("crosshairs");   // the crosshair is five characters wide
            if (ch != null && ch.visible)
            {
                float cw = W / lay.cols;
                Text(new Rect(ch.x * cw - 50 + 2.5f * cw, ch.y / (float)lay.rows * H, 100, lh), "-+-", middle);
            }
        }
    }
}
