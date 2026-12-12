using System;
using System.Collections.Generic;

namespace FPVSim.Core
{
    /// <summary>How an action reacts. State: follows the switch (arm, angle, turtle). Pulse: fires once when its input is
    /// triggered. Toggle: a switch sets the state (on = on), a button flips it (recording, night, OSD, FPS).</summary>
    public enum ActionKind { State, Pulse, Toggle }

    /// <summary>The kind of control on the radio: two-position switch, three-position switch (one position), momentary button.</summary>
    public enum BindKind { Switch2 = 0, Switch3 = 1, Button = 2 }

    public sealed class ActionInfo
    {
        public string id, label, hint, defaultKey;
        public ActionKind kind;
        public BindKind suggested;
        public ActionInfo(string id, string label, ActionKind kind, string defaultKey, BindKind suggested, string hint)
        { this.id = id; this.label = label; this.kind = kind; this.defaultKey = defaultKey; this.suggested = suggested; this.hint = hint; }
    }

    /// <summary>All actions that can be put on a radio channel or a key. Key names are those of Unity's Input System (Key enum).</summary>
    public static class Actions
    {
        public const string Arm = "arm", Angle = "angle", Turtle = "turtle",
            Restart = "restart", RestartHere = "restart_here", RestartStart = "restart_start",
            SpawnNext = "spawn_next", SpawnPrev = "spawn_prev", SpawnSet = "spawn_set",
            Camera = "camera", TiltUp = "tilt_up", TiltDown = "tilt_down",
            Record = "record", Night = "night", Osd = "osd", Fps = "fps",
            Menu = "menu", Drone = "drone", Map = "map", Overview = "overview", Video = "video", Help = "help", Workshop = "workshop";

        public static readonly ActionInfo[] All =
        {
            new ActionInfo(Arm, "Scharf (Arm)", ActionKind.State, "Space", BindKind.Switch2, "Schalter: an = scharf. Nur mit Funke; ohne Funke gilt die Taste."),
            new ActionInfo(Angle, "Angle / Acro", ActionKind.State, "M", BindKind.Switch3, "Schalter: an = Angle, aus = Acro."),
            new ActionInfo(Turtle, "Turtle (Flip after crash)", ActionKind.State, "T", BindKind.Switch3, "Schalter: an = Drohne nach dem Crash umdrehen."),
            new ActionInfo(Restart, "Neustart (1x oder 2x tippen)", ActionKind.Pulse, "R", BindKind.Button, "Einmal: aufrecht an der Absturzstelle. Zweimal schnell: zum Startpunkt."),
            new ActionInfo(RestartHere, "Neustart an der Absturzstelle", ActionKind.Pulse, "", BindKind.Button, "Immer an der Stelle, wo die Drohne liegt."),
            new ActionInfo(RestartStart, "Neustart am Startpunkt", ActionKind.Pulse, "", BindKind.Button, "Immer zum aktiven Startpunkt."),
            new ActionInfo(SpawnNext, "Nächster Startpunkt", ActionKind.Pulse, "Period", BindKind.Button, "Wählt den nächsten Startpunkt der Karte."),
            new ActionInfo(SpawnPrev, "Vorheriger Startpunkt", ActionKind.Pulse, "Comma", BindKind.Button, "Wählt den vorherigen Startpunkt der Karte."),
            new ActionInfo(SpawnSet, "Startpunkt hier setzen", ActionKind.Pulse, "I", BindKind.Button, "Legt hier einen neuen Startpunkt an (nur auf festem Boden)."),
            new ActionInfo(Camera, "Kamera wechseln", ActionKind.Pulse, "C", BindKind.Button, "Schaltet durch die drei Kameraansichten."),
            new ActionInfo(TiltUp, "Kamerawinkel +", ActionKind.Pulse, "PageUp", BindKind.Button, "Kamera der Drohne 2° steiler."),
            new ActionInfo(TiltDown, "Kamerawinkel −", ActionKind.Pulse, "PageDown", BindKind.Button, "Kamera der Drohne 2° flacher."),
            new ActionInfo(Record, "Aufnahme Start/Stopp", ActionKind.Toggle, "F9", BindKind.Switch2, "Schalter: an = Aufnahme läuft, aus = Stopp. Taster: jeder Druck wechselt."),
            new ActionInfo(Night, "Tag / Nacht", ActionKind.Toggle, "N", BindKind.Button, "Schalter: an = Nacht. Taster: wechselt."),
            new ActionInfo(Osd, "OSD an/aus", ActionKind.Toggle, "O", BindKind.Button, "Schalter: an = OSD sichtbar. Taster: wechselt."),
            new ActionInfo(Fps, "FPS-Anzeige an/aus", ActionKind.Toggle, "F3", BindKind.Button, "Schalter: an = Anzeige. Taster: wechselt."),
            new ActionInfo(Menu, "Menü öffnen / schließen", ActionKind.Pulse, "Escape", BindKind.Button, "Öffnet und schließt das Menü."),
            new ActionInfo(Drone, "Drohne wechseln", ActionKind.Pulse, "Tab", BindKind.Button, "Nächste Drohne (1, 2, 3 wählen direkt)."),
            new ActionInfo(Map, "Spielort wechseln", ActionKind.Pulse, "K", BindKind.Button, "Lädt die andere Karte (Koblenz oder Testwiese)."),
            new ActionInfo(Overview, "Übersichtskarte öffnen", ActionKind.Pulse, "P", BindKind.Button, "Öffnet die Karte mit Legende und Entdecken-Texten im Menü; nochmal drücken schließt sie."),
            new ActionInfo(Video, "Video HD / Analog", ActionKind.Pulse, "V", BindKind.Button, "Wechselt das Videosignal der Brille."),
            new ActionInfo(Help, "Kurzhilfe", ActionKind.Pulse, "H", BindKind.Button, "Blendet die Tastenhilfe ein und aus."),
            new ActionInfo(Workshop, "Werkstatt öffnen", ActionKind.Pulse, "G", BindKind.Button, "Teile, Rates, PIDs."),
        };

        public static ActionInfo Find(string id)
        {
            foreach (var a in All) if (a.id == id) return a;
            return null;
        }

        public static ActionKind KindOf(string id) => Find(id)?.kind ?? ActionKind.Pulse;

        public static string KindName(BindKind k) => k == BindKind.Button ? "Taster" : k == BindKind.Switch3 ? "3-Stufen-Schalter" : "2-Stufen-Schalter";
    }

    /// <summary>One action put on one channel of a radio: the active range, like a mode range in Betaflight.</summary>
    [Serializable]
    public class ChannelBinding
    {
        public string action = "";
        public string path = "";          // control path on the device, e.g. "stick/x" or "button3"
        public int kind;                  // BindKind
        public float lo = 0.5f, hi = 1.05f;   // active while the raw value lies in lo..hi
        public float rest, level;         // the values the radio showed at rest and at the learned position (recomputes the range)

        public bool Valid => !string.IsNullOrEmpty(action) && !string.IsNullOrEmpty(path);
        public BindKind Kind { get => (BindKind)kind; set => kind = (int)value; }
        public bool InRange(float v) => v >= lo && v <= hi;

        /// <summary>The range from rest and learned level: a switch or button is active beyond the middle between both,
        /// one position of a three-position switch is a third of the travel.</summary>
        public void Rebuild()
        {
            if (Kind == BindKind.Switch3)
            {
                if (level < -0.33f) { lo = -1.05f; hi = -0.33f; }
                else if (level > 0.33f) { lo = 0.33f; hi = 1.05f; }
                else { lo = -0.33f; hi = 0.33f; }
                return;
            }
            float mid = (rest + level) * 0.5f;
            if (level >= rest) { lo = mid; hi = Math.Max(1.05f, level + 0.05f); }
            else { lo = Math.Min(-1.05f, level - 0.05f); hi = mid; }
        }

        /// <summary>The position of a three-position switch: 0 low, 1 middle, 2 high.</summary>
        public int Position => hi <= -0.2f ? 0 : lo >= 0.2f ? 2 : 1;

        public bool Overlaps(ChannelBinding o) => path == o.path && Math.Max(lo, o.lo) < Math.Min(hi, o.hi);

        public ChannelBinding Clone() => (ChannelBinding)MemberwiseClone();
    }

    public struct LegacySwitch
    {
        public string path; public float off, on;
        public LegacySwitch(string path, float off, float on) { this.path = path; this.off = off; this.on = on; }
        public bool Valid => !string.IsNullOrEmpty(path);
    }

    /// <summary>All bindings of one radio profile.</summary>
    [Serializable]
    public class BindingSet
    {
        public const int CurrentVersion = 2;
        public int version;                          // 0 = profile from before the bindings existed
        public bool doubleTapRestart = true;         // one tap of "Neustart" = crash site, two quick taps = start point
        public List<ChannelBinding> items = new List<ChannelBinding>();

        public ChannelBinding Get(string action)
        {
            if (items == null) return null;
            foreach (var b in items) if (b != null && b.action == action) return b;
            return null;
        }

        public void Set(ChannelBinding b)
        {
            if (items == null) items = new List<ChannelBinding>();
            items.RemoveAll(x => x == null || x.action == b.action);
            items.Add(b);
        }

        public void Remove(string action) => items?.RemoveAll(x => x == null || x.action == action);

        /// <summary>Takes over the four switches of the old profile (arm, angle, turtle, reset = restart). Existing bindings stay
        /// unless overwrite is set (then those the old profile has are replaced).</summary>
        public void MigrateLegacy(LegacySwitch arm, LegacySwitch angle, LegacySwitch turtle, LegacySwitch reset, bool overwrite = false)
        {
            Take(Actions.Arm, arm, overwrite);
            Take(Actions.Angle, angle, overwrite);
            Take(Actions.Turtle, turtle, overwrite);
            Take(Actions.Restart, reset, overwrite);
            version = CurrentVersion;
        }

        void Take(string action, LegacySwitch s, bool overwrite)
        {
            if (!s.Valid) return;
            if (!overwrite && Get(action) != null) return;
            var b = new ChannelBinding
            {
                action = action, path = s.path, rest = s.off, level = s.on,
                Kind = action == Actions.Restart ? BindKind.Button : BindKind.Switch2,
            };
            b.Rebuild();
            Set(b);
        }

        public struct Conflict { public string a, b; }

        /// <summary>Pairs of actions that sit on the same channel with overlapping ranges.</summary>
        public List<Conflict> Conflicts()
        {
            var res = new List<Conflict>();
            if (items == null) return res;
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                    if (items[i] != null && items[j] != null && items[i].Valid && items[j].Valid && items[i].Overlaps(items[j]))
                        res.Add(new Conflict { a = items[i].action, b = items[j].action });
            return res;
        }

        /// <summary>The other actions that share this action's switch position (empty when it has no conflict).</summary>
        public List<string> ConflictsOf(string action)
        {
            var res = new List<string>();
            foreach (var c in Conflicts())
            {
                if (c.a == action) res.Add(c.b);
                else if (c.b == action) res.Add(c.a);
            }
            return res;
        }
    }

    /// <summary>
    /// Turns raw channel values into action states: range test with a little hysteresis and a debounce, rising and falling
    /// edges for one update. A binding that is already active when it is first seen (or when it changed) gives no edge: a
    /// recording switch that stands on "on" at the start does not start anything until it was switched off and on again.
    /// </summary>
    public sealed class BindingEvaluator
    {
        sealed class Slot
        {
            public string sig; public bool init, state, cand, pressed, released, waiting; public float candSince;
        }

        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
        public float Debounce = 0.04f;           // buttons and state switches
        public float ToggleDebounce = 0.12f;     // switches that start things (recording): short wiggles do nothing
        public float Hysteresis = 0.03f;

        public void Reset() => slots.Clear();

        public void Update(BindingSet set, Func<string, float> read, float now)
        {
            foreach (var s in slots.Values) { s.pressed = false; s.released = false; }
            if (set?.items == null) return;
            var seen = new HashSet<string>();
            foreach (var b in set.items)
            {
                if (b == null || !b.Valid) continue;
                seen.Add(b.action);
                string sig = b.path + "|" + b.lo.ToString("R") + "|" + b.hi.ToString("R");
                if (!slots.TryGetValue(b.action, out var s)) { s = new Slot(); slots[b.action] = s; }
                if (s.sig != sig) { s.sig = sig; s.init = false; }
                float v = read(b.path);
                bool inRange = s.state ? (v >= b.lo - Hysteresis && v <= b.hi + Hysteresis) : (v >= b.lo && v <= b.hi);
                if (!s.init)
                {
                    s.init = true; s.state = inRange; s.cand = inRange; s.candSince = now;
                    s.waiting = inRange && Actions.KindOf(b.action) == ActionKind.Toggle && b.Kind != BindKind.Button;
                    continue;
                }
                if (inRange == s.state) { s.cand = s.state; continue; }
                if (s.cand != inRange) { s.cand = inRange; s.candSince = now; }
                float deb = Actions.KindOf(b.action) == ActionKind.Toggle && b.Kind != BindKind.Button ? ToggleDebounce : Debounce;
                if (now - s.candSince < deb) continue;
                s.state = inRange;
                if (inRange) s.pressed = true; else { s.released = true; s.waiting = false; }
            }
            var gone = new List<string>();
            foreach (var k in slots.Keys) if (!seen.Contains(k)) gone.Add(k);
            foreach (var k in gone) slots.Remove(k);
        }

        public bool Active(string action) => slots.TryGetValue(action, out var s) && s.state;
        public bool Pressed(string action) => slots.TryGetValue(action, out var s) && s.pressed;
        public bool Released(string action) => slots.TryGetValue(action, out var s) && s.released;
        /// <summary>A switch of a start/stop action that stood "on" when first seen and has not been switched off yet.</summary>
        public bool Waiting(string action) => slots.TryGetValue(action, out var s) && s.waiting;
    }

    public static class ToggleLogic
    {
        /// <summary>The new state of a toggle action: a button flips it on each press, a switch sets it (on = true).</summary>
        public static bool Resolve(BindKind kind, bool pressed, bool released, bool current)
        {
            if (kind == BindKind.Button) return pressed ? !current : current;
            if (pressed) return true;
            if (released) return false;
            return current;
        }
    }

    /// <summary>Learns a binding from what the pilot does: the channel that moves most from rest is taken; a short pulse is a
    /// button, a position that is held a moment is a switch.</summary>
    public sealed class BindingLearner
    {
        readonly Dictionary<string, float> baseline;
        readonly HashSet<string> ignore;
        readonly string action;
        public float Threshold = 0.4f, HoldSeconds = 0.6f, StableBand = 0.15f;

        string path;
        float excStart, stableSince, stableVal, peak, lastValue;

        public bool Done { get; private set; }
        public ChannelBinding Result { get; private set; }
        /// <summary>The channel that is being learned (null until something moved), for the live display.</summary>
        public string Candidate => path;

        public BindingLearner(string action, IDictionary<string, float> rest, IEnumerable<string> ignorePaths = null)
        {
            this.action = action;
            baseline = new Dictionary<string, float>(rest);
            ignore = new HashSet<string>(ignorePaths ?? new string[0]);
        }

        public void Feed(IDictionary<string, float> values, float now)
        {
            if (Done) return;
            if (path == null)
            {
                float best = Threshold; string bp = null;
                foreach (var kv in values)
                {
                    if (ignore.Contains(kv.Key) || !baseline.TryGetValue(kv.Key, out float b0)) continue;
                    float d = Math.Abs(kv.Value - b0);
                    if (d > best) { best = d; bp = kv.Key; }
                }
                if (bp == null) return;
                path = bp; excStart = now; stableSince = now; stableVal = values[bp]; peak = stableVal; lastValue = stableVal;
                return;
            }
            float cur = values.TryGetValue(path, out float c) ? c : lastValue;
            lastValue = cur;
            float b = baseline[path];
            if (Math.Abs(cur - b) < Threshold * 0.5f)
            {
                Finish(BindKind.Button, peak);      // went there and came back: a button
                return;
            }
            if (Math.Abs(cur - b) > Math.Abs(peak - b)) peak = cur;
            if (Math.Abs(cur - stableVal) > StableBand) { stableVal = cur; stableSince = now; }
            else if (now - stableSince >= HoldSeconds) Finish(BindKind.Switch2, stableVal);
        }

        void Finish(BindKind kind, float level)
        {
            var r = new ChannelBinding { action = action, path = path, Kind = kind, rest = baseline[path], level = level };
            r.Rebuild();
            Result = r; Done = true;
        }
    }

    /// <summary>One tap = restart where the drone lies, two quick taps = restart at the start point.</summary>
    public enum RestartKind { None, Here, Start }

    public sealed class RestartTap
    {
        public float Window = 0.35f;
        public bool DoubleTap = true;
        float pendingUntil = -1f;

        public RestartKind Press(float now)
        {
            if (!DoubleTap) return RestartKind.Here;
            if (pendingUntil > 0f) { pendingUntil = -1f; return RestartKind.Start; }
            pendingUntil = now + Window;
            return RestartKind.None;
        }

        public RestartKind Poll(float now)
        {
            if (pendingUntil > 0f && now >= pendingUntil) { pendingUntil = -1f; return RestartKind.Here; }
            return RestartKind.None;
        }

        public void Cancel() => pendingUntil = -1f;
    }

    /// <summary>Recordings shorter than half a second (a wiggle of the switch) are thrown away, not saved.</summary>
    public sealed class RecordGate
    {
        public float MinSeconds = 0.5f;
        public bool Recording { get; private set; }
        float startedAt;

        public void Start(float now) { Recording = true; startedAt = now; }

        /// <summary>True when the recording is long enough to keep.</summary>
        public bool Stop(float now)
        {
            bool keep = Recording && now - startedAt >= MinSeconds;
            Recording = false;
            return keep;
        }
    }

    /// <summary>Keyboard bindings: action to key name (Input System key names). Defaults come from Actions.</summary>
    public sealed class KeyMap
    {
        readonly Dictionary<string, string> keys = new Dictionary<string, string>();

        public string Get(string action)
        {
            if (keys.TryGetValue(action, out var k)) return k;
            return Actions.Find(action)?.defaultKey ?? "";
        }

        public void Set(string action, string key) => keys[action] = key ?? "";
        public void ResetToDefault(string action) => keys.Remove(action);
        public void ResetAll() => keys.Clear();
        public bool IsDefault(string action) => !keys.ContainsKey(action) || keys[action] == (Actions.Find(action)?.defaultKey ?? "");

        /// <summary>Other actions on the same key.</summary>
        public List<string> ConflictsOf(string action)
        {
            var res = new List<string>();
            string k = Get(action);
            if (string.IsNullOrEmpty(k)) return res;
            foreach (var a in Actions.All) if (a.id != action && Get(a.id) == k) res.Add(a.id);
            return res;
        }

        public string ToJson()
        {
            var sb = new System.Text.StringBuilder("{\n  \"version\": 1,\n  \"keys\": {");
            bool first = true;
            foreach (var kv in keys)
            {
                sb.Append(first ? "\n    " : ",\n    ").Append(MiniJson.Quote(kv.Key)).Append(": ").Append(MiniJson.Quote(kv.Value));
                first = false;
            }
            return sb.Append("\n  }\n}\n").ToString();
        }

        public static KeyMap FromJson(string json)
        {
            var map = new KeyMap();
            if (MiniJson.TryParse(json) is Dictionary<string, object> d && d.TryGetValue("keys", out var ks) && ks is Dictionary<string, object> kd)
                foreach (var kv in kd)
                    if (kv.Value is string s && Actions.Find(kv.Key) != null) map.keys[kv.Key] = s;
            return map;
        }
    }
}
