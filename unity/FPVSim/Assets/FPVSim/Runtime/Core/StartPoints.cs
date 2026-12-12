using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FPVSim.Core
{
    /// <summary>A place the drone starts from: position, heading, height above the ground. y is only kept for points the
    /// pilot set (a roof, a bridge); for the built-in ones the ground is found at runtime.</summary>
    public sealed class StartPoint
    {
        public string name = "";
        public float x, y, z;
        public bool hasY;
        public bool trusted;     // set by the pilot (checked when set) or the scene's own start: used as it is, not moved
        public float yaw;        // degrees, 0 = north (+z), clockwise
        public float height;     // metres above the ground (0 = standing on it)

        public StartPoint Clone() => (StartPoint)MemberwiseClone();
    }

    /// <summary>The start points of one map, the active one, and the file format (JSON, one file per map).</summary>
    public sealed class StartPointList
    {
        public const string CustomPrefix = "Eigener Punkt ";
        public string map = "";
        public int active;
        public readonly List<StartPoint> points = new List<StartPoint>();

        public int Count => points.Count;
        public StartPoint Active => points.Count == 0 ? null : points[Math.Max(0, Math.Min(active, points.Count - 1))];

        public StartPoint Add(float x, float y, float z, float yaw, float height = 0f, string name = null)
        {
            var p = new StartPoint { x = x, y = y, z = z, hasY = true, trusted = true, yaw = Norm(yaw), height = height, name = name ?? NextCustomName() };
            points.Add(p);
            return p;
        }

        /// <summary>"Eigener Punkt N": one more than the highest N in use.</summary>
        public string NextCustomName()
        {
            int max = 0;
            foreach (var p in points)
                if (p.name != null && p.name.StartsWith(CustomPrefix, StringComparison.Ordinal) &&
                    int.TryParse(p.name.Substring(CustomPrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > max) max = n;
            return CustomPrefix + (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        public void SetActive(int i) { if (points.Count > 0) active = Math.Max(0, Math.Min(i, points.Count - 1)); }
        public void Next() { if (points.Count > 0) active = (active + 1) % points.Count; }
        public void Prev() { if (points.Count > 0) active = (active - 1 + points.Count) % points.Count; }

        /// <summary>Removes a point; the active one stays the same point where possible. The last point cannot be removed.</summary>
        public bool Remove(int i)
        {
            if (points.Count <= 1 || i < 0 || i >= points.Count) return false;
            points.RemoveAt(i);
            if (i < active || active >= points.Count) active = Math.Max(0, active - 1);
            return true;
        }

        public void Rename(int i, string name)
        {
            if (i < 0 || i >= points.Count) return;
            name = (name ?? "").Trim();
            if (name.Length == 0) return;
            points[i].name = name.Length > 40 ? name.Substring(0, 40) : name;
        }

        public static float Norm(float yaw)
        {
            yaw %= 360f;
            return yaw < 0f ? yaw + 360f : yaw;
        }

        /// <summary>The built-in points of a map; sceneStart is the map's own start (the spawn of the scene), the first point.</summary>
        public static StartPointList CreateDefaults(string map, StartPoint sceneStart)
        {
            var l = new StartPointList { map = map };
            if (sceneStart != null) { var s = sceneStart.Clone(); l.points.Add(s); }
            if (map == "Koblenz")
            {
                foreach (var d in KoblenzDefaults) l.points.Add(d.Clone());
                foreach (var d in KoblenzPlaygrounds()) l.points.Add(d);
            }
            return l;
        }

        /// <summary>One start per playground (PlaygroundStarts.cs, generated): at its edge, 0.3 m above the ground, nose into it.
        /// P1 already has its own ("Spielplatz Wasserspielplatz").</summary>
        public static IEnumerable<StartPoint> KoblenzPlaygrounds()
        {
            foreach (var s in PlaygroundStarts.All)
                if (s.id != "P1")
                    yield return new StartPoint { name = s.name, x = s.x, z = s.z, yaw = Norm(s.yaw), height = PlaygroundStarts.Height };
        }

        /// <summary>Version of the built-in points: a file written before it gets the built-ins it lacks (AddMissingDefaults).</summary>
        public const int DefaultsVersion = 2;
        public int fileVersion = DefaultsVersion;

        /// <summary>Adds the built-in points whose name the list does not have (after an update brought new ones); returns how many.</summary>
        public int AddMissingDefaults(StartPointList defaults)
        {
            int n = 0;
            foreach (var d in defaults.points)
            {
                if (points.Exists(p => p.name == d.name)) continue;
                points.Add(d.Clone());
                n++;
            }
            fileVersion = DefaultsVersion;
            return n;
        }

        // Positions from the photo views of PhotoTour.cs (ground level, nose towards the view's target); the height is found at runtime.
        public static readonly StartPoint[] KoblenzDefaults =
        {
            new StartPoint { name = "Deutsches Eck Terrasse", x = 5f, z = 20f, yaw = 220f },
            new StartPoint { name = "Rheinufer", x = -36.5f, z = -156f, yaw = 192f },
            new StartPoint { name = "Altstadt Florinsmarkt", x = -591.6f, z = -311.6f, yaw = 297f },
            new StartPoint { name = "Spielplatz Wasserspielplatz", x = -175f, z = -176f, yaw = 322f },
            new StartPoint { name = "Seilbahn-Talstation", x = -60f, z = -300f, yaw = 230f },
        };

        /// <summary>Heading in degrees (0 = +z, clockwise) from a point to a target.</summary>
        public static float YawTo(float fromX, float fromZ, float toX, float toZ) =>
            Norm((float)(Math.Atan2(toX - fromX, toZ - fromZ) * 180.0 / Math.PI));

        // ---- file ----

        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"version\": ").Append(DefaultsVersion).Append(",\n  \"map\": ").Append(MiniJson.Quote(map)).Append(",\n  \"active\": ").Append(active).Append(",\n  \"points\": [");
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                sb.Append(i == 0 ? "\n    " : ",\n    ").Append("{ \"name\": ").Append(MiniJson.Quote(p.name))
                  .Append(", \"x\": ").Append(MiniJson.Num(p.x)).Append(", \"y\": ").Append(MiniJson.Num(p.y)).Append(", \"z\": ").Append(MiniJson.Num(p.z))
                  .Append(", \"hasY\": ").Append(p.hasY ? "true" : "false").Append(", \"trusted\": ").Append(p.trusted ? "true" : "false").Append(", \"yaw\": ").Append(MiniJson.Num(p.yaw))
                  .Append(", \"height\": ").Append(MiniJson.Num(p.height)).Append(" }");
            }
            return sb.Append("\n  ]\n}\n").ToString();
        }

        /// <summary>Reads a file; null when it is unreadable or has no point (the caller then uses the defaults).</summary>
        public static StartPointList FromJson(string json, string map)
        {
            if (!(MiniJson.TryParse(json) is Dictionary<string, object> d)) return null;
            if (!(d.TryGetValue("points", out var arr) && arr is List<object> list)) return null;
            var l = new StartPointList { map = map };
            l.fileVersion = (int)MiniJson.GetNum(d, "version", 1);
            foreach (var o in list)
            {
                if (!(o is Dictionary<string, object> p)) continue;
                var sp = new StartPoint
                {
                    name = MiniJson.GetString(p, "name", ""),
                    x = (float)MiniJson.GetNum(p, "x"), y = (float)MiniJson.GetNum(p, "y"), z = (float)MiniJson.GetNum(p, "z"),
                    hasY = MiniJson.GetBool(p, "hasY"), trusted = MiniJson.GetBool(p, "trusted"), yaw = Norm((float)MiniJson.GetNum(p, "yaw")), height = (float)MiniJson.GetNum(p, "height"),
                };
                if (sp.name.Length == 0) sp.name = l.NextCustomName();
                if (float.IsNaN(sp.x) || float.IsNaN(sp.z) || float.IsInfinity(sp.x) || float.IsInfinity(sp.z)) continue;
                l.points.Add(sp);
            }
            if (l.points.Count == 0) return null;
            l.SetActive((int)MiniJson.GetNum(d, "active"));
            return l;
        }
    }

    public enum SpawnVerdict { Ok, Water, Blocked }

    /// <summary>Is a spot fit to start from, and if not, the nearest one that is.</summary>
    public static class SpawnCheck
    {
        /// <summary>Water: the ground under the spot lies below the water surface. Blocked: the drone's box would touch a collider.</summary>
        public static SpawnVerdict Judge(float groundY, float waterY, bool insideCollider, float margin = 0.05f)
        {
            if (!float.IsNaN(waterY) && groundY < waterY - margin) return SpawnVerdict.Water;
            return insideCollider ? SpawnVerdict.Blocked : SpawnVerdict.Ok;
        }

        /// <summary>Rings of candidates around (x, z), nearest first (step metres apart, up to maxRadius, eight per ring and more further out).
        /// Returns false when nothing is fit.</summary>
        public static bool FindNearest(float x, float z, Func<float, float, SpawnVerdict> judge, float step, float maxRadius, out float fx, out float fz, out SpawnVerdict first)
        {
            first = judge(x, z);
            fx = x; fz = z;
            if (first == SpawnVerdict.Ok) return true;
            for (float r = step; r <= maxRadius + 1e-4f; r += step)
            {
                int n = Math.Max(8, (int)Math.Ceiling(2.0 * Math.PI * r / step));
                for (int k = 0; k < n; k++)
                {
                    double a = 2.0 * Math.PI * k / n;
                    float cx = x + (float)(Math.Cos(a) * r), cz = z + (float)(Math.Sin(a) * r);
                    if (judge(cx, cz) == SpawnVerdict.Ok) { fx = cx; fz = cz; return true; }
                }
            }
            return false;
        }
    }

    /// <summary>Numbers of the screen recorder that need no Unity.</summary>
    public static class RecMath
    {
        public const int OutW = 1920, OutH = 1080;

        /// <summary>The part of a source picture that fills a 16:9 frame (centre crop): x0, y0, w, h as fractions of the source.</summary>
        public static void CropToFill(int srcW, int srcH, out float x0, out float y0, out float w, out float h)
        {
            float srcAspect = srcW / (float)Math.Max(1, srcH), outAspect = OutW / (float)OutH;
            if (srcAspect > outAspect) { w = outAspect / srcAspect; h = 1f; }
            else { w = 1f; h = srcAspect / outAspect; }
            x0 = (1f - w) * 0.5f; y0 = (1f - h) * 0.5f;
        }

        /// <summary>Size of the frames handed to the encoder: the window's shape, at most 1920 x 1080 (the encoder fits them into 1920 x 1080 with bars).</summary>
        public static void FitSize(int srcW, int srcH, out int w, out int h)
        {
            float a = srcW / (float)Math.Max(1, srcH);
            if (a >= OutW / (float)OutH) { w = OutW; h = Even(OutW / a); }
            else { h = OutH; w = Even(OutH * a); }
        }

        static int Even(float v) => Math.Max(2, (int)Math.Round(v / 2.0) * 2);

        /// <summary>Index of the video frame a point in time belongs to; frames with the same index as the last one are skipped.</summary>
        public static long FrameIndex(double elapsedSeconds, int fps) => (long)Math.Floor(elapsedSeconds * fps + 1e-6);

        public static string FileName(DateTime t) => "FPV Koblenz " + t.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + ".mp4";

        public static string Clock(double seconds)
        {
            int s = (int)Math.Max(0, seconds);
            return (s / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Bit rate for H.264 at 1080p: 14 Mbit/s at 30 fps, 22 at 60 fps.</summary>
        public static int BitrateKbps(int fps) => fps >= 60 ? 22000 : 14000;
    }

    /// <summary>Where recordings go: iCloud Drive "CLAUDE/FPV Koblenz/Aufnahmen" by default, while recording a local staging folder.</summary>
    public static class RecPaths
    {
        public static string ICloudRoot(string home) => System.IO.Path.Combine(home, "Library", "Mobile Documents", "com~apple~CloudDocs", "CLAUDE");
        public static string DefaultTarget(string home) => System.IO.Path.Combine(ICloudRoot(home), "FPV Koblenz", "Aufnahmen");
        public static string Fallback(string home) => System.IO.Path.Combine(home, "Movies", "FPV Koblenz");
        /// <summary>Local folder the file is written in until it is finished (iCloud never sees a half-written file).</summary>
        public static string Staging(string home) => System.IO.Path.Combine(home, "Movies", "FPV Koblenz", ".aufnahme");

        /// <summary>The folder to save in. Empty choice = the default in iCloud Drive; when iCloud Drive's CLAUDE folder is
        /// missing (iCloud off) the fallback in Movies, and fellBack is set so the menu can say so.</summary>
        public static string Resolve(string chosen, string home, Func<string, bool> dirExists, out bool fellBack)
        {
            fellBack = false;
            if (!string.IsNullOrWhiteSpace(chosen)) return chosen.Trim();
            if (dirExists(ICloudRoot(home))) return DefaultTarget(home);
            fellBack = true;
            return Fallback(home);
        }
    }
}
