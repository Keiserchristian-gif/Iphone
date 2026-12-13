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

        // ---- the texts: built at 10 Hz from whole numbers (like a real OSD), not formatted again at every Repaint.
        // Formatting about twenty strings per frame (boxed floats, interpolation) made 3.7 kB of garbage per frame, the main reason
        // for about 40 garbage collections per minute. Whole numbers come from a table of ready strings, a text is put together
        // with one concatenation, and each of them only when the displayed value changed.
        const float RefreshSeconds = 0.1f;
        float nextRefresh;
        string tCraft = "", tMode = "", tTime = "", tLink = "", tCell = "", tBat = "", tMah = "", tSpeed = "", tAlt = "";
        string rTime = "", rLq = "", rRssi = "", rVbat = "", rCell = "", rCur = "", rMah = "", rThr = "", rAlt = "", rSpeed = "";
        // what the strings were built from: a text is rebuilt only when one of these changed
        int kSec = -1, kLq = -1, kCell = -1, kVolt = -1, kCur = -1, kMah = -1, kSpeed = -1, kAlt = -9999, kThr = -1, kVcol = -1, kLcol = -1, kHd = -1, kMode = -1, kCam = -1;
        string lastCraft;

        static readonly string[] IntText = new string[2048], Pad2Text = new string[100];

        /// <summary>A whole number as text, made once (table up to 2047).</summary>
        static string I(int n)
        {
            if (n < 0 || n >= IntText.Length) return n.ToString();
            return IntText[n] ?? (IntText[n] = n.ToString());
        }

        /// <summary>00 to 99 with a leading zero.</summary>
        static string I2(int n)
        {
            if (n < 0 || n >= Pad2Text.Length) return n.ToString("00");
            return Pad2Text[n] ?? (Pad2Text[n] = n.ToString("00"));
        }

        /// <summary>One decimal place from tenths (123 -> "12.3").</summary>
        static string Tenths(int t) => t < 0 ? "-" + I(-t / 10) + "." + I(-t % 10) : I(t / 10) + "." + I(t % 10);

        /// <summary>Two decimal places from hundredths (345 -> "3.45").</summary>
        static string Hundredths(int h) => I(h / 100) + "." + I2(h % 100);

        void Refresh()
        {
            var b = quad.Dyn.Battery;
            string craft = setup != null && !string.IsNullOrEmpty(setup.craftName) ? setup.craftName : quad.Spec.displayName;
            int cell100 = Mathf.RoundToInt(b.Voltage / b.Cells * 100f);
            int volt = Mathf.RoundToInt(b.Voltage * 10f), cur = Mathf.RoundToInt(b.Current * 10f), mah = Mathf.RoundToInt(b.UsedMah);
            int speed = Mathf.RoundToInt(quad.SpeedKmh), alt = Mathf.RoundToInt(quad.Altitude * 10f), thr = Mathf.RoundToInt(quad.Fc.ThrottleStick * 100f);
            int sec = Mathf.FloorToInt(quad.FlightTime);
            int vcol = cell100 < 340 ? 0 : cell100 < 360 ? 1 : 2;
            int lq = feed != null ? Mathf.RoundToInt(feed.Quality * 100f) : 0;
            int lcol = lq < 30 ? 0 : lq < 60 ? 1 : 2, hd = feed != null && feed.mode == VideoMode.HD ? 1 : 0;
            int mode = (int)quad.Fc.Mode, cam = rig != null ? (int)rig.mode : 0;

            if (!ReferenceEquals(craft, lastCraft)) { lastCraft = craft; tCraft = craft; rCraft = craft; }
            if (mode != kMode || cam != kCam)
            {
                kMode = mode; kCam = cam;
                string m = quad.Fc.Mode == FlightMode.Angle ? "ANGLE" : "ACRO";
                tMode = rig != null && rig.mode != CamMode.Fpv ? m + "   " + (rig.mode == CamMode.Chase ? "CHASE" : "LOS") : m;
                rMode = m;
            }
            if (sec != kSec) { kSec = sec; rTime = I2(sec / 60) + ":" + I2(sec % 60); tTime = rTime; }
            if (lq != kLq || lcol != kLcol || hd != kHd)
            {
                kLq = lq; kLcol = lcol; kHd = hd;
                tLink = "<color=" + (lcol == 0 ? "#ff4040" : lcol == 1 ? "#ffc040" : "#ffffff") + ">" + (hd == 1 ? "HD" : "ANA") + " LQ " + I(lq) + "%</color>";
                rLq = "LQ " + I(lq); rRssi = "RSSI " + I(lq) + "%";
            }
            string col = vcol == 0 ? "#ff4040" : vcol == 1 ? "#ffc040" : "#ffffff";
            if (cell100 != kCell || vcol != kVcol)
            {
                kCell = cell100; kVcol = vcol;
                string c = Hundredths(cell100) + "V";
                rCell = "<color=" + col + ">" + c + "</color>";
                tCell = rCell;
                tBat = null;      // rebuilt below, it holds the cell voltage
            }
            if (volt != kVolt || cur != kCur || tBat == null)
            {
                kVolt = volt; kCur = cur;
                rVbat = Tenths(volt) + "V"; rCur = Tenths(cur) + "A";
                tBat = tCell + "  " + rVbat + "  " + rCur;
            }
            if (mah != kMah) { kMah = mah; rMah = I(mah) + "mAh"; tMah = I(mah) + " mAh"; }
            if (speed != kSpeed) { kSpeed = speed; rSpeed = I(speed) + "km/h"; tSpeed = I(speed) + " km/h"; }
            if (alt != kAlt || thr != kThr)
            {
                kAlt = alt; kThr = thr;
                rAlt = Tenths(alt) + "m"; rThr = I(thr);
                tAlt = "ALT " + Tenths(alt) + " m   THR " + I(thr) + "%";
            }
        }
        string rCraft = "", rMode = "";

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
            if (Time.unscaledTime >= nextRefresh || nextRefresh - Time.unscaledTime > 1f)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }
            float W = Screen.width, H = Screen.height, m = fs * 1.2f, lh = fs * 1.5f;
            var b = quad.Dyn.Battery;
            float cell = b.Voltage / b.Cells;

            var lay = setup?.osd;
            bool real = lay != null && lay.HasItems;   // the OSD of the player's real drone, read over USB or from a diff
            if (!real) Text(new Rect(m, m, 600, lh), tCraft, style);
            if (!real)
            {
                Text(new Rect(m, m + lh, 600, lh), tMode, style);
                if (radio != null && radio.UsingKeyboard)
                    Text(new Rect(m, m + 2 * lh, 900, lh), KeyboardHint, style);

                Text(new Rect(W - m - 200, m, 200, lh), tTime, right);
                if (feed != null)
                    Text(new Rect(W - m - 300, m + lh, 300, lh), tLink, right);

                Text(new Rect(m, H - m - 2 * lh, 600, lh), tBat, style);
                Text(new Rect(m, H - m - lh, 600, lh), tMah, style);

                Text(new Rect(W - m - 400, H - m - 2 * lh, 400, lh), tSpeed, right);
                Text(new Rect(W - m - 400, H - m - lh, 400, lh), tAlt, right);
            }
            else
            {
                DrawReal(lay, W, H, lh);
            }

            string center = "";
            if (quad.Crashed) center = CrashText;
            else if (!string.IsNullOrEmpty(quad.Warning)) center = quad.Warning;
            else if (!quad.Fc.Armed) center = "DISARMED";
            else if (cell < 3.3f) center = BatteryEmptyText;
            else if (feed != null && feed.Quality < 0.15f) center = WeakSignalText;
            if (center != "") Text(new Rect(0, H * 0.62f, W, fs * 3), center, big);

            // crosshair (a real OSD draws it where its layout puts it)
            if (!real) Text(new Rect(W / 2 - 50, H / 2 - lh / 2, 100, lh), "-+-", middle);
        }

        const string KeyboardHint = "<color=#ffc040>TASTATUR (Funke: Esc > Funke einrichten)</color>";
        const string CrashText = "CRASH  -  R: hier aufstellen   2x R: Start";
        const string BatteryEmptyText = "<color=#ff4040>AKKU LEER</color>";
        const string WeakSignalText = "<color=#ff4040>SIGNAL SCHWACH – umkehren!</color>";

        void DrawReal(OsdLayout lay, float W, float H, float lh)
        {
            At(lay, "craft_name", rCraft, W, H, lh);
            At(lay, "flymode", rMode, W, H, lh);
            At(lay, "tim_1", rTime, W, H, lh);
            if (feed != null)
            {
                At(lay, "link_quality", rLq, W, H, lh);
                At(lay, "rssi", rRssi, W, H, lh);
            }
            At(lay, "vbat", rVbat, W, H, lh);
            At(lay, "avg_cell_voltage", rCell, W, H, lh);
            At(lay, "current", rCur, W, H, lh);
            At(lay, "mah_drawn", rMah, W, H, lh);
            At(lay, "throttle", rThr, W, H, lh);
            At(lay, "altitude", rAlt, W, H, lh);
            At(lay, "gps_speed", rSpeed, W, H, lh);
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
