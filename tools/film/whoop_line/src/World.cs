using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace WhoopLine
{
    /// <summary>Hindernis mit Abstandsfunktion (Meter zur Oberflaeche, aussen positiv).</summary>
    public abstract class Obs
    {
        public string Name;
        public string Source = "Modell";       // woher das Mass stammt: "OSM-Lage, Modell-Mass" usw.
        public Vector3 C; public float R;      // Huellkugel zum schnellen Aussortieren
        public abstract float Dist(Vector3 p);
        public float Quick(Vector3 p) => Vector3.Distance(p, C) - R;
    }

    public sealed class CapsuleObs : Obs
    {
        public Vector3 A, B; public float Rad;
        public CapsuleObs(string n, Vector3 a, Vector3 b, float r) { Name = n; A = a; B = b; Rad = r; C = (a + b) * 0.5f; R = (b - a).Length() * 0.5f + r; }
        public override float Dist(Vector3 p)
        {
            var ab = B - A; float t = Math.Clamp(Vector3.Dot(p - A, ab) / Math.Max(ab.LengthSquared(), 1e-9f), 0f, 1f);
            return Vector3.Distance(p, A + ab * t) - Rad;
        }
    }

    public sealed class BoxObs : Obs
    {
        public Vector3 Ctr, Half; public Quaternion Inv;
        public BoxObs(string n, Vector3 c, Vector3 half, Quaternion q) { Name = n; Ctr = c; Half = half; Inv = Quaternion.Inverse(q); C = c; R = half.Length(); }
        public override float Dist(Vector3 p)
        {
            var l = Vector3.Transform(p - Ctr, Inv);
            var d = new Vector3(MathF.Abs(l.X) - Half.X, MathF.Abs(l.Y) - Half.Y, MathF.Abs(l.Z) - Half.Z);
            float outside = new Vector3(MathF.Max(d.X, 0), MathF.Max(d.Y, 0), MathF.Max(d.Z, 0)).Length();
            float inside = MathF.Min(MathF.Max(d.X, MathF.Max(d.Y, d.Z)), 0f);
            return outside + inside;
        }
    }

    /// <summary>Stehender Vollzylinder (Achse y) mit Oberkante: Becken-/Beetrand, Ring, Huegel (konservativ als Zylinder).</summary>
    public sealed class CylObs : Obs
    {
        public float R0, Y0, Y1;
        public CylObs(string n, Vector3 c, float r, float y0, float y1) { Name = n; C = new Vector3(c.X, (y0 + y1) / 2, c.Z); R0 = r; Y0 = y0; Y1 = y1; R = MathF.Sqrt(r * r + (y1 - y0) * (y1 - y0) / 4); }
        public override float Dist(Vector3 p)
        {
            float dr = MathF.Sqrt((p.X - C.X) * (p.X - C.X) + (p.Z - C.Z) * (p.Z - C.Z)) - R0;
            float dy = MathF.Max(Y0 - p.Y, p.Y - Y1);
            float outside = MathF.Sqrt(MathF.Max(dr, 0) * MathF.Max(dr, 0) + MathF.Max(dy, 0) * MathF.Max(dy, 0));
            return outside + MathF.Min(MathF.Max(dr, dy), 0f);
        }
    }

    /// <summary>Baumkrone als Ellipsoid (konservativ: Abstand = (rho-1)*kleinster Halbmesser).</summary>
    public sealed class EllipsoidObs : Obs
    {
        public Vector3 Ctr, Rad;
        public EllipsoidObs(string n, Vector3 c, Vector3 r) { Name = n; Ctr = c; Rad = r; C = c; R = MathF.Max(r.X, MathF.Max(r.Y, r.Z)); }
        public override float Dist(Vector3 p)
        {
            var q = p - Ctr; var s = new Vector3(q.X / Rad.X, q.Y / Rad.Y, q.Z / Rad.Z);
            return (s.Length() - 1f) * MathF.Min(Rad.X, MathF.Min(Rad.Y, Rad.Z));
        }
    }

    /// <summary>Alles, was die Flugbahn pruefen muss: Gelaende plus Festgeraete des Spielplatzes P2.</summary>
    public sealed class World
    {
        public Terrain Ground;
        public readonly List<Obs> Obstacles = new List<Obs>();
        public Vector3 SwingCentre;      // Mitte des Querbalkens (Welt)
        public float SwingBarY, SwingGroundY;
        public Vector3 SlideOrigin; public float SlideGroundY;
        public string DataDir;

        public const float GroundOffset = 0.04f;   // wie PlaygroundImporter (+0,04 m)

        public static string FindRepo()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "data", "citydata"))) d = d.Parent;
            if (d == null) d = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (d != null && !Directory.Exists(Path.Combine(d.FullName, "data", "citydata"))) d = d.Parent;
            if (d == null) throw new Exception("Repo-Wurzel (data/citydata) nicht gefunden");
            return d.FullName;
        }

        // Rahmen eines Geraets: lokal -> Welt, wie PlayMesh.Frame (Drehung um y, Links-System)
        sealed class Frame
        {
            public Vector3 O; public Quaternion Q; public float S = 1f;
            public Vector3 W(Vector3 l) => O + Vector3.Transform(l * S, Q);
            public Quaternion Rot(Quaternion l) => Q * l;
        }

        static Quaternion Along(Vector3 d)   // lokales z entlang d, lokales x waagerecht (PlayMesh.AlongRotation)
        {
            d = Vector3.Normalize(d);
            var up = MathF.Abs(d.Y) > 0.98f ? Vector3.UnitZ : Vector3.UnitY;
            var right = Vector3.Normalize(Vector3.Cross(up, d));
            var u = Vector3.Cross(d, right);
            var m = new Matrix4x4(right.X, right.Y, right.Z, 0, u.X, u.Y, u.Z, 0, d.X, d.Y, d.Z, 0, 0, 0, 0, 1);
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m));
        }

        void Cyl(Frame f, string n, Vector3 a, Vector3 b, float r, string src) => Obstacles.Add(new CapsuleObs(n, f.W(a), f.W(b), r * f.S) { Source = src });
        void Box(Frame f, string n, Vector3 c, Vector3 size, string src, Quaternion? lq = null)
            => Obstacles.Add(new BoxObs(n, f.W(c), size * 0.5f * f.S, f.Rot(lq ?? Quaternion.Identity)) { Source = src });
        void Beam(Frame f, string n, Vector3 a, Vector3 b, float w, float t, string src)
        {
            var d = b - a; if (d.Length() < 1e-5f) return;
            Box(f, n, (a + b) * 0.5f, new Vector3(w, t, d.Length()), src, Along(d));
        }

        float FootprintY(float x, float z, float radius)
        {
            float best = Ground.Height(x, z);
            float r = MathF.Min(radius, 3.2f) * 0.8f;
            if (r > 0.6f)
                for (int k = 0; k < 8; k++) { float a = k * MathF.PI / 4f; best = MathF.Max(best, Ground.Height(x + MathF.Cos(a) * r, z + MathF.Sin(a) * r)); }
            return best;
        }

        public string Id = "P2"; public Vector3 Centre;
        public World(string repo = null, string id = "P2")
        {
            Id = id;
            repo ??= FindRepo();
            DataDir = Path.Combine(repo, "data", "citydata");
            Ground = new Terrain(DataDir);
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "playgrounds.json")));
            JsonElement p2 = default;
            foreach (var p in doc.RootElement.GetProperty("playgrounds").EnumerateArray()) if (p.GetProperty("id").GetString() == id) p2 = p;
            if (id == "P1") { BuildP1(p2); return; }
            var items = new List<(string type, float x, float z, float yaw, float s, string src, string note)>();
            foreach (var it in p2.GetProperty("items").EnumerateArray())
                items.Add((it.GetProperty("type").GetString(), (float)it.GetProperty("x").GetDouble(), (float)it.GetProperty("z").GetDouble(),
                    (float)it.GetProperty("yaw").GetDouble(), (float)it.GetProperty("s").GetDouble(), it.GetProperty("source").GetString(), it.GetProperty("note").GetString()));

            // --- Geraete (Masse aus PlaygroundGeo.cs; Standardwerte, weil `a` in den Daten leer ist)
            foreach (var it in items)
            {
                float rad = it.type switch { "swing" => 2.6f, "slide" => (1.2f + 1.7f * 1.3f + 1.2f) * 0.75f, "springy" => 0.7f, "sandpit" => 0.5f * 3f * 1.1f, _ => 1f };
                float gy = FootprintY(it.x, it.z, rad) + GroundOffset;
                var f = new Frame { O = new Vector3(it.x, gy, it.z), Q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, it.yaw * MathF.PI / 180f), S = it.s <= 0 ? 1f : it.s };
                string src = $"{it.src}-Lage (Knoten), Modell {it.type}, Ausrichtung geschaetzt";
                if (it.type == "swing") BuildSwing(f, src); else if (it.type == "slide") BuildSlide(f, src);
                else if (it.type == "springy") BuildSpringy(f, src); else if (it.type == "sandpit") BuildSandpit(f, src);
                if (it.type == "swing") { SwingGroundY = gy; SwingBarY = gy + 2.4f; SwingCentre = new Vector3(it.x, gy + 2.4f, it.z); }
                if (it.type == "slide") { SlideOrigin = f.O; SlideGroundY = gy; }
            }

            // --- Zaun (OSM, Staketen 1,10 m): als dichte Platte, 5 cm dick
            foreach (var fe in p2.GetProperty("fences").EnumerateArray())
            {
                var pts = new List<float>(); foreach (var v in fe.GetProperty("p").EnumerateArray()) pts.Add((float)v.GetDouble());
                float h = (float)fe.GetProperty("h").GetDouble();
                for (int i = 0; i + 3 < pts.Count; i += 2)
                {
                    var a = new Vector3(pts[i], 0, pts[i + 1]); var b = new Vector3(pts[i + 2], 0, pts[i + 3]);
                    a.Y = Ground.Height(a.X, a.Z) + GroundOffset; b.Y = Ground.Height(b.X, b.Z) + GroundOffset;
                    float lo = MathF.Min(a.Y, b.Y);
                    var d = b - a; d.Y = 0; float len = d.Length(); if (len < 0.05f) continue;
                    var c = new Vector3((a.X + b.X) / 2, lo + h / 2, (a.Z + b.Z) / 2);
                    Obstacles.Add(new BoxObs("Zaun", c, new Vector3(0.05f, h / 2 + 0.04f, len / 2), Along(d)) { Source = "OSM-Linie, Hoehe 1,1 m geschaetzt" });
                }
            }

            // --- Strassenmoebel im Platz (OSM-Punkte, Masse geschaetzt): Baenke 1,8 x 0,55 x 1,0 (Ausrichtung unbekannt -> Kreis), Papierkoerbe
            foreach (var s in p2.GetProperty("furniture").EnumerateArray())
            {
                var str = s.GetString(); int at = str.IndexOf('@'); var kind = str.Substring(0, at);
                var xy = str.Substring(at + 1).Split(','); float x = float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), z = float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture);
                float gy = Ground.Height(x, z) + GroundOffset;
                if (kind == "bench") Obstacles.Add(new CapsuleObs("Bank", new Vector3(x, gy + 0.5f, z), new Vector3(x, gy + 0.5f, z), 1.0f) { Source = "OSM-Punkt, Ausrichtung unbekannt, als Zylinder r=1,0 m gerechnet (konservativ)" });
                else Obstacles.Add(new CapsuleObs(kind, new Vector3(x, gy + 0.05f, z), new Vector3(x, gy + 0.85f, z), 0.25f) { Source = "OSM-Punkt, Masse geschaetzt" });
            }

            // --- Baeume (features.json): Stamm = Kapsel (Prefab: r 0,3, Hoehe 5, skaliert), Krone = Ellipsoid (TreeMeshes Form 0)
            LoadTrees(items.ConvertAll(i => (i.type, i.x, i.z)), p2);
        }

        public readonly List<(float x, float y, float z, float h)> TreeList = new List<(float, float, float, float)>();

        public static bool IncludeCleared;
        void LoadTrees(List<(string type, float x, float z)> items, JsonElement p2)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "features.json")));
            float cx = -357.16f, cz = -219.54f;
            foreach (var t in doc.RootElement.GetProperty("trees").EnumerateArray())
            {
                float x = (float)t[0].GetDouble(), y = (float)t[1].GetDouble(), z = (float)t[2].GetDouble(), h = (float)t[3].GetDouble();
                if (MathF.Abs(x - cx) > 70 || MathF.Abs(z - cz) > 50) continue;
                bool cleared = false;   // wie PlaygroundImporter.ClearsTree
                foreach (var it in items)
                {
                    float r = (it.type switch { "swing" => 2.6f, "slide" => 3.4575f, "springy" => 0.7f, "sandpit" => 1.65f, _ => 1f }) + 0.7f;
                    if ((x - it.x) * (x - it.x) + (z - it.z) * (z - it.z) < r * r) cleared = true;
                }
                if (cleared && !IncludeCleared) continue;
                TreeList.Add((x, y, z, h));
                float s = Math.Clamp(h / 10f, 0.35f, 3f);
                float gy = Ground.Height(x, z);
                float trunkR = 0.3f * s * 1.15f;          // Breitenfaktor bis 1,15 (Zufall im Importer, nicht reproduzierbar)
                Obstacles.Add(new CapsuleObs("Baumstamm", new Vector3(x, gy, z), new Vector3(x, gy + 5f * s, z), trunkR) { Source = "features.json (LiDAR), Stamm = Prefab-Kollider" });
                // Krone: Mitte 6,5 m * s, Halbachsen horizontal ~3,7 m * s * 1,15, vertikal ~3,0 m * s (grosszuegig, Knollen mitgerechnet)
                Obstacles.Add(new EllipsoidObs("Baumkrone", new Vector3(x, gy + 6.5f * s, z), new Vector3(3.7f * s * 1.15f, 3.0f * s, 3.7f * s * 1.15f)) { Source = "features.json, Kronenform aus TreeMeshes (geschaetzt, kein Kollider im Spiel)" });
            }
        }

        // ------------------------------------------------------------------ P1 Wasserspielplatz (alle Lagen und Masse aus dem Luftbild, geschaetzt)
        public Vector3 BasinC; public float BasinR, BasinFloorY, BasinRimY;
        public readonly List<Vector3> StumpPos = new List<Vector3>();
        void BuildP1(JsonElement p1)
        {
            Centre = new Vector3((float)p1.GetProperty("cx").GetDouble(), 0, (float)p1.GetProperty("cz").GetDouble());
            var list = new List<(string type, float x, float z, float yaw, float[] a)>();
            foreach (var it in p1.GetProperty("items").EnumerateArray())
            {
                var a = new List<float>(); if (it.TryGetProperty("a", out var ae)) foreach (var v in ae.EnumerateArray()) a.Add((float)v.GetDouble());
                list.Add((it.GetProperty("type").GetString(), (float)it.GetProperty("x").GetDouble(), (float)it.GetProperty("z").GetDouble(), (float)it.GetProperty("yaw").GetDouble(), a.ToArray()));
            }
            float P(float[] a, int i, float d) => a != null && a.Length > i ? a[i] : d;
            const string L = "Luftbild-Lage (geschaetzt), Modell wie PlaygroundGeo";
            var treeItems = new List<(string type, float x, float z, float rad)>();
            foreach (var it in list)
            {
                float gy0 = Ground.Height(it.x, it.z);
                float gy = FootprintY(it.x, it.z, it.type == "basin" ? P(it.a, 0, 3f) : 1f) + GroundOffset;
                if (it.type == "log") { gy = MathF.Max(gy0, MathF.Max(Ground.Height(it.x + P(it.a, 0, 3f) * 0.5f, it.z + P(it.a, 1, 0f) * 0.5f), Ground.Height(it.x + P(it.a, 0, 3f), it.z + P(it.a, 1, 0f)))) + GroundOffset; }
                var f = new Frame { O = new Vector3(it.x, gy, it.z), Q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, it.yaw * MathF.PI / 180f), S = 1f };
                float rad = 1f;
                switch (it.type)
                {
                    case "basin":
                        {
                            float r = P(it.a, 0, 3f); rad = r + 0.2f; BasinC = new Vector3(it.x, gy, it.z); BasinR = r; BasinFloorY = gy + 0.05f; BasinRimY = gy + 0.36f;
                            int seg = 28;
                            for (int k = 0; k < seg; k++)
                            {   // Steinring r-0.3 .. r, Hoehe -0.1 .. 0.36
                                float a0 = k * 2 * MathF.PI / seg, a1 = (k + 1) * 2 * MathF.PI / seg, rm = r - 0.15f;
                                var pa = new Vector3(MathF.Cos(a0) * rm, 0, MathF.Sin(a0) * rm); var pb = new Vector3(MathF.Cos(a1) * rm, 0, MathF.Sin(a1) * rm);
                                var d = pb - pa; float len = d.Length();
                                Obstacles.Add(new BoxObs("Becken-Rand", f.W((pa + pb) * 0.5f + new Vector3(0, 0.13f, 0)), new Vector3(0.15f + 0.02f, 0.23f, len / 2 + 0.03f), Along(d)) { Source = L });
                            }
                            Obstacles.Add(new CylObs("Becken-Kieselboden", f.W(Vector3.Zero), r - 0.28f, gy - 0.3f, gy + 0.05f) { Source = L });
                            for (int i = 0; i < 6; i++)
                            {
                                float ang = i * 1.047f + 0.5f, rr = r * (i % 2 == 0 ? 0.35f : 0.62f);
                                var bc = f.W(new Vector3(MathF.Cos(ang) * rr, 0.04f, MathF.Sin(ang) * rr));
                                Obstacles.Add(new CapsuleObs("Becken-Findling", bc, bc, 0.3f + 0.04f * (i % 3) + 0.05f) { Source = L + ", Findling-Radius geschaetzt" });
                            }
                            break;
                        }
                    case "mound": { float r = P(it.a, 0, 2f), h = P(it.a, 1, 0.25f); rad = r + 0.1f; Obstacles.Add(new CylObs("Sandbeet", f.W(Vector3.Zero), r, gy - 0.1f, gy + MathF.Max(0.22f, h + 0.05f)) { Source = L + ", Hoehe 0,22 m" }); break; }
                    case "ringseat": { float r = P(it.a, 0, 1.7f); rad = r + 0.1f; Obstacles.Add(new CylObs("Ringsitz", f.W(Vector3.Zero), r, gy - 0.1f, gy + 0.42f) { Source = L }); break; }
                    case "log":
                        {
                            float dx = P(it.a, 0, 3f), dz = P(it.a, 1, 0f), dia = P(it.a, 2, 0.26f), hgt = P(it.a, 3, 0.3f);
                            rad = 0.5f * MathF.Sqrt(dx * dx + dz * dz) + 0.3f;
                            var a0 = f.W(new Vector3(0, hgt, 0)); var b0 = f.W(new Vector3(dx, hgt, dz));
                            Obstacles.Add(new CapsuleObs("Holzstamm", a0, b0, dia * 0.5f + 0.02f) { Source = L });
                            float len = MathF.Sqrt(dx * dx + dz * dz); int posts = Math.Max(2, (int)MathF.Ceiling(len / 2f) + 1);
                            for (int i = 0; i < posts; i++) { var pp = Vector3.Lerp(a0, b0, (float)i / (posts - 1)); Obstacles.Add(new CapsuleObs("Stamm-Pfosten", new Vector3(pp.X, gy - 0.1f, pp.Z), new Vector3(pp.X, gy + hgt, pp.Z), 0.06f) { Source = L }); }
                            break;
                        }
                    case "stump": { rad = 0.35f; float h = P(it.a, 0, 0.3f), r = P(it.a, 1, 0.16f); Obstacles.Add(new CapsuleObs("Baumstumpf", new Vector3(it.x, gy - 0.12f, it.z), new Vector3(it.x, gy + h, it.z), r * 1.06f) { Source = L + ", Art ungesichert (dunkle Flecken im Luftbild)" }); StumpPos.Add(new Vector3(it.x, gy + h, it.z)); break; }
                    case "post": { rad = 0.3f; float h = P(it.a, 0, 1.0f), r = P(it.a, 1, 0.09f); Obstacles.Add(new CapsuleObs("Holzpfosten", new Vector3(it.x, gy - 0.12f, it.z), new Vector3(it.x, gy + h, it.z), r * 1.06f) { Source = L + ", Hoehe angenommen" }); break; }
                    case "slide": { float h = P(it.a, 0, 1.3f); rad = (1.2f + 1.7f * h + 1.2f) * 0.75f; BuildSlide(f, L + ", Plattformhoehe angenommen", h); SlideOrigin = f.O; SlideGroundY = gy; break; }
                }
                treeItems.Add((it.type, it.x, it.z, rad));
            }
            LoadTrees1(treeItems);
        }

        void LoadTrees1(List<(string type, float x, float z, float rad)> items)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "features.json")));
            foreach (var t in doc.RootElement.GetProperty("trees").EnumerateArray())
            {
                float x = (float)t[0].GetDouble(), y = (float)t[1].GetDouble(), z = (float)t[2].GetDouble(), h = (float)t[3].GetDouble();
                if (MathF.Abs(x - Centre.X) > 70 || MathF.Abs(z - Centre.Z) > 60) continue;
                bool cleared = false;
                foreach (var it in items) { float r = it.rad + 0.7f; if ((x - it.x) * (x - it.x) + (z - it.z) * (z - it.z) < r * r) cleared = true; }
                if (cleared && !IncludeCleared) continue;
                TreeList.Add((x, y, z, h));
                float s = Math.Clamp(h / 10f, 0.35f, 3f); float gy = Ground.Height(x, z); float trunkR = 0.3f * s * 1.15f;
                Obstacles.Add(new CapsuleObs("Baumstamm", new Vector3(x, gy, z), new Vector3(x, gy + 5f * s, z), trunkR) { Source = "features.json (LiDAR), Stamm = Prefab-Kollider" });
                Obstacles.Add(new EllipsoidObs("Baumkrone", new Vector3(x, gy + 6.5f * s, z), new Vector3(3.7f * s * 1.15f, 3.0f * s, 3.7f * s * 1.15f)) { Source = "features.json, Kronenform aus TreeMeshes (geschaetzt, kein Kollider im Spiel)" });
            }
        }

        // ------------------------------------------------------------------ Geraete (Kopie der Masse aus PlaygroundGeo.cs)
        void BuildSwing(Frame f, string src)
        {
            const int seats = 2; const float H = 2.4f; float half = (seats * 0.95f + 0.4f) * 0.5f;
            foreach (float ex in new[] { -half, half })
            {
                Cyl(f, "Schaukel-Standbein", new Vector3(ex, -0.1f, -1.15f), new Vector3(ex, H - 0.02f, -0.04f), 0.07f, src);
                Cyl(f, "Schaukel-Standbein", new Vector3(ex, -0.1f, 1.15f), new Vector3(ex, H - 0.02f, 0.04f), 0.07f, src);
                Beam(f, "Schaukel-Querstrebe", new Vector3(ex, 0.65f, -0.62f), new Vector3(ex, 0.65f, 0.62f), 0.06f, 0.06f, src);
            }
            Cyl(f, "Schaukel-Querbalken", new Vector3(-half - 0.14f, H, 0f), new Vector3(half + 0.14f, H, 0f), 0.065f, src);
            for (int i = 0; i < seats; i++)
            {
                float x = (i - (seats - 1) * 0.5f) * 0.95f;
                Box(f, "Schaukel-Sitz", new Vector3(x, 0.52f, 0f), new Vector3(0.44f, 0.05f, 0.18f), src);
                foreach (float cx in new[] { -0.2f, 0.2f })
                    Cyl(f, "Schaukel-Kette", new Vector3(x + cx, H - 0.05f, 0f), new Vector3(x + cx, 0.54f, 0f), 0.012f, src);
            }
        }

        void BuildSlide(Frame f, string src, float h = 1.3f)
        {
            const float hw = 0.55f;
            foreach (float sx in new[] { -hw + 0.05f, hw - 0.05f })
                foreach (float sz in new[] { -hw + 0.05f, hw - 0.05f })
                    Cyl(f, "Rutsche-Pfosten", new Vector3(sx, -0.1f, sz), new Vector3(sx, h + 1.0f, sz), 0.065f, src);
            Box(f, "Rutsche-Plattform", new Vector3(0, h - 0.03f, 0), new Vector3(hw * 2f, 0.05f, hw * 2f), src);
            Box(f, "Rutsche-Plattform", new Vector3(0, h - 0.2f, 0), new Vector3(hw * 2f, 0.3f, hw * 2f), src);
            void Guard(Vector3 a, Vector3 b)
            {   // Gelaender als dichte Platte 0 .. 1,0 m ueber dem Boden der Plattform (konservativ)
                Beam(f, "Rutsche-Gelaender", a + Vector3.UnitY * 0.5f, b + Vector3.UnitY * 0.5f, 0.07f, 1.05f, src);
            }
            Guard(new Vector3(-hw + 0.05f, h, -hw + 0.05f), new Vector3(-hw + 0.05f, h, hw - 0.05f));
            Guard(new Vector3(hw - 0.05f, h, -hw + 0.05f), new Vector3(hw - 0.05f, h, hw - 0.05f));
            Guard(new Vector3(-hw + 0.05f, h, -hw + 0.05f), new Vector3(-0.22f, h, -hw + 0.05f));
            Guard(new Vector3(0.22f, h, -hw + 0.05f), new Vector3(hw - 0.05f, h, -hw + 0.05f));
            Guard(new Vector3(-hw + 0.05f, h, hw - 0.05f), new Vector3(-0.28f, h, hw - 0.05f));
            Guard(new Vector3(0.28f, h, hw - 0.05f), new Vector3(hw - 0.05f, h, hw - 0.05f));
            float ladderRun = h * 0.35f;
            var top = new Vector3(0f, h, -hw); var foot = new Vector3(0f, 0f, -hw - ladderRun);
            Beam(f, "Rutsche-Leiter", foot, top, 0.5f, 0.1f, src);
            float drop = h - 0.22f, run = drop / MathF.Tan(36f * MathF.PI / 180f);
            var e = new Vector3(0f, h + 0.01f, hw); var fp = new Vector3(0f, 0.23f, hw + run); var g = new Vector3(0f, 0.23f, hw + run + 0.7f);
            Beam(f, "Rutsche-Rutschbahn", e + Vector3.UnitY * 0.05f, fp + Vector3.UnitY * 0.05f, 0.6f, 0.2f, src);
            Beam(f, "Rutsche-Auslauf", fp + Vector3.UnitY * 0.05f, g + Vector3.UnitY * 0.05f, 0.6f, 0.2f, src);
        }

        void BuildSpringy(Frame f, string src)
        {
            Box(f, "Federwippe", new Vector3(0, 0.45f, 0.1f), new Vector3(0.5f, 0.9f, 0.9f), src);
        }

        void BuildSandpit(Frame f, string src)
        {
            Box(f, "Sandkasten", new Vector3(0, 0.18f, 0), new Vector3(3.0f, 0.36f, 3.0f), src);
        }
    }
}
