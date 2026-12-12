using System;
using System.Collections.Generic;

namespace FPVSim.Core
{
    /// <summary>
    /// The frame of the map picture: it covers x in [x0, x0 + size] and z in [z0, z0 + size] of the game world (metres, x east,
    /// z north). Picture pixel (col, row) with row 0 at the top (north): x = x0 + col * size / px, z = z0 + size - row * size / px.
    /// The numbers come from city.json (region corner minus origin, size) via tools/citypipeline/minimap.py, which draws the picture.
    /// </summary>
    public readonly struct MapFrame
    {
        public readonly double x0, z0, size;
        public MapFrame(double x0, double z0, double size) { this.x0 = x0; this.z0 = z0; this.size = size; }

        /// <summary>Texture coordinate u (0 = west edge, 1 = east edge).</summary>
        public double U(double x) => (x - x0) / size;
        /// <summary>Texture coordinate v (0 = south edge, 1 = north edge; Unity textures start at the bottom).</summary>
        public double V(double z) => (z - z0) / size;
        public double Col(double x, int px) => U(x) * px;
        public double Row(double z, int px) => (1.0 - V(z)) * px;
        public double XOfCol(double col, int px) => x0 + col * size / px;
        public double ZOfRow(double row, int px) => z0 + size - row * size / px;
        public bool Contains(double x, double z) => x >= x0 && x <= x0 + size && z >= z0 && z <= z0 + size;
    }

    /// <summary>Pan and zoom of the map in a viewport (screen pixels, y down). zoom 1 shows the whole map, MaxZoom is the deepest.</summary>
    public sealed class MapView
    {
        public const float MinZoom = 1f, MaxZoom = 16f;
        public MapFrame frame;
        public float viewW = 400f, viewH = 400f;
        public float cx, cz;          // world point in the middle of the viewport
        public float zoom = 1f;

        public MapView(MapFrame frame) { this.frame = frame; ShowAll(); }

        /// <summary>Pixels per metre at zoom 1: the whole frame fits the smaller side of the viewport.</summary>
        public float Fit => (float)(Math.Min(viewW, viewH) / frame.size);
        public float Ppm => Fit * zoom;

        public void SetViewport(float w, float h) { viewW = Math.Max(8f, w); viewH = Math.Max(8f, h); Clamp(); }

        public void ShowAll() { zoom = 1f; cx = (float)(frame.x0 + frame.size * 0.5); cz = (float)(frame.z0 + frame.size * 0.5); }

        public void WorldToScreen(double x, double z, out float sx, out float sy)
        {
            sx = viewW * 0.5f + (float)((x - cx) * Ppm);
            sy = viewH * 0.5f - (float)((z - cz) * Ppm);
        }

        public void ScreenToWorld(float sx, float sy, out double x, out double z)
        {
            x = cx + (sx - viewW * 0.5f) / Ppm;
            z = cz - (sy - viewH * 0.5f) / Ppm;
        }

        public void CenterOn(double x, double z, float? newZoom = null)
        {
            if (newZoom.HasValue) zoom = Math.Max(MinZoom, Math.Min(MaxZoom, newZoom.Value));
            cx = (float)x; cz = (float)z; Clamp();
        }

        /// <summary>Zoom by a factor around a screen point: the world point under it stays under it.</summary>
        public void ZoomAt(float sx, float sy, float factor)
        {
            ScreenToWorld(sx, sy, out double wx, out double wz);
            zoom = Math.Max(MinZoom, Math.Min(MaxZoom, zoom * factor));
            cx = (float)(wx - (sx - viewW * 0.5f) / Ppm);
            cz = (float)(wz + (sy - viewH * 0.5f) / Ppm);
            Clamp();
        }

        /// <summary>Drag by screen pixels (the map follows the pointer).</summary>
        public void PanScreen(float dx, float dy) { cx -= dx / Ppm; cz += dy / Ppm; Clamp(); }

        /// <summary>The middle of the viewport stays on the map; when the whole map fits it is centred.</summary>
        public void Clamp()
        {
            double mx = frame.x0 + frame.size * 0.5, mz = frame.z0 + frame.size * 0.5;
            // along an axis where the whole frame fits into the viewport the frame is centred, otherwise the viewport edge may not leave it
            double halfW = viewW * 0.5 / Ppm, halfH = viewH * 0.5 / Ppm, half = frame.size * 0.5;
            cx = (float)(halfW >= half ? mx : Math.Max(frame.x0 + halfW, Math.Min(frame.x0 + frame.size - halfW, cx)));
            cz = (float)(halfH >= half ? mz : Math.Max(frame.z0 + halfH, Math.Min(frame.z0 + frame.size - halfH, cz)));
        }

        /// <summary>The part of the picture that is visible: texture rectangle (u0,v0)-(u1,v1) and the screen rectangle it is drawn into.</summary>
        public bool VisiblePart(out float u0, out float v0, out float u1, out float v1, out float sx0, out float sy0, out float sx1, out float sy1)
        {
            ScreenToWorld(0, viewH, out double wx0, out double wz0);     // south-west corner of the viewport
            ScreenToWorld(viewW, 0, out double wx1, out double wz1);     // north-east corner
            double ax0 = Math.Max(wx0, frame.x0), ax1 = Math.Min(wx1, frame.x0 + frame.size);
            double az0 = Math.Max(wz0, frame.z0), az1 = Math.Min(wz1, frame.z0 + frame.size);
            u0 = v0 = u1 = v1 = sx0 = sy0 = sx1 = sy1 = 0f;
            if (ax1 <= ax0 || az1 <= az0) return false;
            u0 = (float)frame.U(ax0); u1 = (float)frame.U(ax1); v0 = (float)frame.V(az0); v1 = (float)frame.V(az1);
            WorldToScreen(ax0, az1, out sx0, out sy0);                    // top-left of the visible part
            WorldToScreen(ax1, az0, out sx1, out sy1);                    // bottom-right
            return true;
        }
    }

    public sealed class MapCategory
    {
        public string id = "", name = "", shape = "kreis";
        public string colour = "FFFFFF";     // RRGGBB
    }

    /// <summary>Where the drone is put for an entry. mode "boden": on the ground (moved to the nearest free spot when needed),
    /// "deck": on a bridge deck at height y.</summary>
    public sealed class MapStart
    {
        public float x, z, yaw, height = 0.3f, y;
        public string mode = "boden";
        public bool IsDeck => mode == "deck";
    }

    public sealed class MapEntry
    {
        public string id = "", cat = "", name = "", shortName = "", text = "", tip = "", quality = "", qualityText = "";
        public string noStart = "", startNote = "";
        public float x, z;
        public int devices = -1;             // playgrounds: number of devices
        public float[] line;                 // optional polyline x0,z0,x1,z1,...
        public MapStart start;               // null: no start possible, see noStart
        public StartPoint startPoint;        // entries made from the pilot's start point list: that very point
        public string Label => shortName.Length > 0 ? shortName : name;
    }

    /// <summary>A label of the map: text, anchor, angle (screen degrees, clockwise), length of its street in metres (0 = free), zoom level and kind.</summary>
    public sealed class MapLabel
    {
        public string text = "", kind = "";
        public float x, z, angle, length;
        public int level;
    }

    public sealed class MapData
    {
        public MapFrame frame;
        public string imageStyle = "karte_stil", imageAerial = "karte_luftbild", sources = "";
        public int imagePx = 4096;           // size of the picture the numbers of the tests refer to (the game reads the texture's own size)
        public readonly List<MapCategory> categories = new List<MapCategory>();
        public readonly List<MapEntry> entries = new List<MapEntry>();
        public readonly List<MapLabel> labels = new List<MapLabel>();

        public MapCategory Category(string id) => categories.Find(c => c.id == id);
        public int CategoryIndex(string id) => categories.FindIndex(c => c.id == id);
        public MapEntry Find(string id) => entries.Find(e => e.id == id);

        public static MapData FromJson(string json)
        {
            var root = MiniJson.TryParse(json) as Dictionary<string, object>;
            if (root == null) return null;
            var d = new MapData();
            var f = root.TryGetValue("frame", out var fo) ? fo as Dictionary<string, object> : null;
            if (f == null) return null;
            d.frame = new MapFrame(MiniJson.GetNum(f, "x0"), MiniJson.GetNum(f, "z0"), MiniJson.GetNum(f, "size", 1));
            d.imageStyle = MiniJson.GetString(root, "stil", d.imageStyle);
            d.imageAerial = MiniJson.GetString(root, "luftbild", d.imageAerial);
            d.sources = MiniJson.GetString(root, "quellen");
            foreach (var o in List(root, "kategorien"))
                if (o is Dictionary<string, object> c)
                    d.categories.Add(new MapCategory { id = MiniJson.GetString(c, "id"), name = MiniJson.GetString(c, "name"), shape = MiniJson.GetString(c, "form", "kreis"), colour = MiniJson.GetString(c, "farbe", "FFFFFF") });
            foreach (var o in List(root, "eintraege"))
            {
                if (!(o is Dictionary<string, object> e)) continue;
                var m = new MapEntry
                {
                    id = MiniJson.GetString(e, "id"), cat = MiniJson.GetString(e, "kat"), name = MiniJson.GetString(e, "name"),
                    shortName = MiniJson.GetString(e, "kurz"), text = MiniJson.GetString(e, "text"), tip = MiniJson.GetString(e, "tipp"),
                    quality = MiniJson.GetString(e, "beleg"), qualityText = MiniJson.GetString(e, "belegtext"),
                    noStart = MiniJson.GetString(e, "stellen"), startNote = MiniJson.GetString(e, "startnote"),
                    x = (float)MiniJson.GetNum(e, "x"), z = (float)MiniJson.GetNum(e, "z"),
                    devices = e.ContainsKey("n") ? (int)MiniJson.GetNum(e, "n") : -1,
                };
                if (e.TryGetValue("linie", out var lo) && lo is List<object> ll)
                {
                    var pts = new List<float>();
                    foreach (var p in ll)
                        if (p is List<object> xy && xy.Count >= 2 && xy[0] is double px && xy[1] is double pz) { pts.Add((float)px); pts.Add((float)pz); }
                    if (pts.Count >= 4) m.line = pts.ToArray();
                }
                if (e.TryGetValue("start", out var so) && so is Dictionary<string, object> s)
                    m.start = new MapStart
                    {
                        x = (float)MiniJson.GetNum(s, "x"), z = (float)MiniJson.GetNum(s, "z"), yaw = (float)MiniJson.GetNum(s, "yaw"),
                        height = (float)MiniJson.GetNum(s, "hoehe", 0.3), y = (float)MiniJson.GetNum(s, "y"), mode = MiniJson.GetString(s, "modus", "boden"),
                    };
                d.entries.Add(m);
            }
            foreach (var o in List(root, "beschriftungen"))
                if (o is List<object> a && a.Count >= 7)
                    d.labels.Add(new MapLabel
                    {
                        text = a[0] as string ?? "", x = Num(a[1]), z = Num(a[2]), angle = Num(a[3]), length = Num(a[4]), level = (int)Num(a[5]), kind = a[6] as string ?? "",
                    });
            return d;
        }

        static List<object> List(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) && v is List<object> l ? l : new List<object>();
        static float Num(object o) => o is double n ? (float)n : 0f;

        /// <summary>The start point of the existing start system for an entry (null when the entry has no start). Not trusted, so
        /// StartPointManager.Resolve moves it to the nearest free spot when the place is water or inside a building; bridge decks carry their height.</summary>
        public static StartPoint ToStartPoint(MapEntry e)
        {
            if (e == null) return null;
            if (e.startPoint != null) return e.startPoint.Clone();
            if (e.start == null) return null;
            var s = e.start;
            return new StartPoint
            {
                name = e.name, x = s.x, z = s.z, yaw = StartPointList.Norm(s.yaw), height = s.height,
                hasY = s.IsDeck, y = s.IsDeck ? s.y : 0f, trusted = false,
            };
        }
    }

    /// <summary>Which labels of the map show at which zoom: lower levels (rivers, districts) at once, side streets only close up.</summary>
    public static class MapLabels
    {
        static readonly float[] LevelZoom = { 1f, 2.0f, 3.6f, 6.0f };

        public static bool Visible(int level, float zoom, float lengthMetres, float pixelsPerMetre, float textPixels)
        {
            if (level < 0) level = 0;
            if (level >= LevelZoom.Length) level = LevelZoom.Length - 1;
            if (zoom + 1e-4f < LevelZoom[level]) return false;
            return lengthMetres <= 0f || lengthMetres * pixelsPerMetre >= textPixels * 1.05f;
        }
    }

    /// <summary>Quality tags of the entries (how well a place is backed by data), as shown in the legend.</summary>
    public static class MapQuality
    {
        public static string Name(string key)
        {
            switch (key)
            {
                case "osm": return "Belegt: OpenStreetMap";
                case "luftbild": return "Belegt: Luftbild";
                case "amtlich": return "Belegt: amtliche 3D-Daten";
                case "spiel": return "Belegt: im Spiel geprüft";
                case "teils": return "Teils geschätzt";
                case "geschaetzt": return "Geschätzt";
                case "umriss": return "Nur Umriss";
                case "start": return "Startpunkt im Spiel";
                case "wiese": return "Testwiese: im Spiel gebaut";
                default: return "";
            }
        }
    }
}
