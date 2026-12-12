// Obstacle files for the whoop line tool (tools/film/whoop_line): every collision primitive of a playground's equipment and
// fences (PlayMesh.Obs, the same models the game builds), the trees standing there (features.json, not cleared by the
// equipment) and the benches and bins mapped in OpenStreetMap. Same format as tools/film/whoop_line/out/hindernisse_P1.json:
//   box: {"t":"box","n":name,"p":[[x,z] x 8 corners],"top":y}      cap: {"t":"cap","n":name,"a":[x,z,y],"b":[x,z,y],"r":r}
//   cyl: {"t":"cyl","n":name,"c":[x,z],"r":r,"top":y}               ell: {"t":"ell","n":name,"c":[x,z],"r":[rx,rz],"y":bottom}
// Unity world metres. Ground: data/citydata/terrain.raw (1 m grid) + 0.04 m, as the importer (which uses the street surface
// where there is one; on paths the difference is a few centimetres).
// Use: dotnet run -c Release --project tools/playpreview -- hindernisse <playgrounds.json> <citydata dir> <out dir> [P3,P5,...]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using FPVSim.Game;
using UnityEngine;

static class Obstacles
{
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;
    static string N(float f) => f.ToString("F2", ci);

    sealed class Terrain
    {
        readonly int n; readonly float x0, z0, hmin, hmax; readonly byte[] raw;
        public Terrain(string dir)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "terrain.json")));
            var r = doc.RootElement;
            n = r.GetProperty("resolution").GetInt32();
            x0 = (float)r.GetProperty("x0").GetDouble(); z0 = (float)r.GetProperty("z0").GetDouble();
            hmin = (float)r.GetProperty("hmin").GetDouble(); hmax = (float)r.GetProperty("hmax").GetDouble();
            raw = File.ReadAllBytes(Path.Combine(dir, "terrain.raw"));
        }
        float V(int r, int c) { int k = (r * n + c) * 2; return (raw[k] | (raw[k + 1] << 8)) / 65535f * (hmax - hmin) + hmin; }
        public float Height(float x, float z)
        {
            float c = x - x0, rr = z - z0;
            int c0 = Math.Clamp((int)Math.Floor(c), 0, n - 2), r0 = Math.Clamp((int)Math.Floor(rr), 0, n - 2);
            float tc = Math.Clamp(c - c0, 0f, 1f), tr = Math.Clamp(rr - r0, 0f, 1f);
            float a = V(r0, c0) * (1 - tc) + V(r0, c0 + 1) * tc, b = V(r0 + 1, c0) * (1 - tc) + V(r0 + 1, c0 + 1) * tc;
            return a * (1 - tr) + b * tr;
        }
    }

    public static int Run(string[] args)
    {
        if (args.Length < 4) { Console.WriteLine("hindernisse <playgrounds.json> <citydata> <out> [ids]"); return 2; }
        var opts = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };
        var file = JsonSerializer.Deserialize<PlayFile>(File.ReadAllText(args[1]), opts);
        var ground = new Terrain(args[2]);
        var only = args.Length > 4 ? new HashSet<string>(args[4].Split(',')) : null;
        Directory.CreateDirectory(args[3]);
        // trees of the map (x, y, z, height)
        var trees = new List<float[]>();
        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(args[2], "features.json"))))
            foreach (var t in doc.RootElement.GetProperty("trees").EnumerateArray())
                trees.Add(new[] { (float)t[0].GetDouble(), (float)t[1].GetDouble(), (float)t[2].GetDouble(), (float)t[3].GetDouble() });
        int totalTris = 0;
        var allItems = new List<PlayItem>();
        foreach (var g in file.playgrounds) if (g.items != null) allItems.AddRange(g.items);
        bool Cleared(float x, float z)
        {
            foreach (var it in allItems) if (PlayItems.ClearsTree(it, x, z)) return true;
            return false;
        }
        int files = 0;
        foreach (var g in file.playgrounds)
        {
            if (only != null ? !only.Contains(g.id) : (g.id == "P1" || g.id == "P2")) continue;   // P1, P2: the whoop tool's own files
            var m = new PlayMesh { Obs = new List<PlayObs>(), GroundY = (x, z) => ground.Height(x, z) + 0.04f };
            foreach (var it in g.items ?? new PlayItem[0]) m.AddItem(it, FootprintY(ground, it) + 0.04f);
            foreach (var f in g.fences ?? new PlayFence[0]) if (f.p != null && f.p.Length >= 4) m.AddFence(f);
            var sb = new StringBuilder("[\n"); bool first = true;
            void Add(string s) { if (!first) sb.Append(",\n"); sb.Append("  ").Append(s); first = false; }
            foreach (var o in m.Obs)
            {
                if (o.t == "cap") Add($"{{\"t\":\"cap\",\"n\":\"{o.n}\",\"a\":[{N(o.a.x)},{N(o.a.z)},{N(o.a.y)}],\"b\":[{N(o.b.x)},{N(o.b.z)},{N(o.b.y)}],\"r\":{N(o.r)}}}");
                else if (o.t == "cyl") Add($"{{\"t\":\"cyl\",\"n\":\"{o.n}\",\"c\":[{N(o.c.x)},{N(o.c.z)}],\"r\":{N(o.r)},\"top\":{N(o.y1)}}}");
                else
                {
                    var pts = new List<string>(); float top = float.MinValue;
                    foreach (float sx in new[] { -1f, 1f }) foreach (float sy in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
                            {
                                var p = o.c + o.ux * (sx * o.half.x) + o.uy * (sy * o.half.y) + o.uz * (sz * o.half.z);
                                pts.Add($"[{N(p.x)},{N(p.z)}]"); top = Math.Max(top, p.y);
                            }
                    Add($"{{\"t\":\"box\",\"n\":\"{o.n}\",\"p\":[{string.Join(",", pts)}],\"top\":{N(top)}}}");
                }
            }
            // benches and bins mapped in OpenStreetMap (drawn by the street furniture): a bench as a cylinder of 1 m (its direction is unknown)
            foreach (var s in g.furniture ?? new string[0])
            {
                int at = s.IndexOf('@'); var kind = s.Substring(0, at); var xy = s.Substring(at + 1).Split(',');
                float x = float.Parse(xy[0], ci), z = float.Parse(xy[1], ci), gy = ground.Height(x, z) + 0.04f;
                if (kind == "bench") Add($"{{\"t\":\"cap\",\"n\":\"Bank (OSM)\",\"a\":[{N(x)},{N(z)},{N(gy + 0.5f)}],\"b\":[{N(x)},{N(z)},{N(gy + 0.5f)}],\"r\":1.00}}");
                else Add($"{{\"t\":\"cap\",\"n\":\"{kind}\",\"a\":[{N(x)},{N(z)},{N(gy + 0.05f)}],\"b\":[{N(x)},{N(z)},{N(gy + 0.85f)}],\"r\":0.25}}");
            }
            // trees within 25 m of the outline's box: trunk (capsule) and crown (ellipsoid), as tools/film/whoop_line/src/World.cs
            float minx = float.MaxValue, maxx = float.MinValue, minz = float.MaxValue, maxz = float.MinValue;
            for (int i = 0; i + 1 < g.outline.Length; i += 2) { minx = Math.Min(minx, g.outline[i]); maxx = Math.Max(maxx, g.outline[i]); minz = Math.Min(minz, g.outline[i + 1]); maxz = Math.Max(maxz, g.outline[i + 1]); }
            int nt = 0;
            foreach (var t in trees)
            {
                float x = t[0], z = t[2], h = t[3];
                if (x < minx - 25 || x > maxx + 25 || z < minz - 25 || z > maxz + 25 || Cleared(x, z)) continue;
                float s = Math.Clamp(h / 10f, 0.35f, 3f), gy = ground.Height(x, z), trunkR = 0.3f * s * 1.15f;
                Add($"{{\"t\":\"cap\",\"n\":\"Baumstamm\",\"a\":[{N(x)},{N(z)},{N(gy)}],\"b\":[{N(x)},{N(z)},{N(gy + 5f * s)}],\"r\":{N(trunkR)}}}");
                Add($"{{\"t\":\"ell\",\"n\":\"Baumkrone\",\"c\":[{N(x)},{N(z)}],\"r\":[{N(3.7f * s * 1.15f)},{N(3.7f * s * 1.15f)}],\"y\":{N(gy + 6.5f * s - 3.0f * s)}}}");
                nt++;
            }
            sb.Append("\n]\n");
            File.WriteAllText(Path.Combine(args[3], "hindernisse_" + g.id + ".json"), sb.ToString());
            Console.WriteLine($"{g.id}: {m.Obs.Count} Teile, {nt} Bäume, {(g.furniture ?? new string[0]).Length} Möbel, {m.Triangles} Dreiecke (Geräte und Zäune)");
            totalTris += m.Triangles;
            files++;
        }
        Console.WriteLine($"{files} Dateien, {totalTris} Dreiecke zusammen");
        return 0;
    }

    /// <summary>As PlaygroundImporter.FootprintY: the highest ground under an item's footprint.</summary>
    static float FootprintY(Terrain t, PlayItem it)
    {
        float best = t.Height(it.x, it.z);
        if (it.type == "log")
        {
            float dx = PlayMesh.P(it, 0, 0f), dz = PlayMesh.P(it, 1, 0f);
            best = Math.Max(best, Math.Max(t.Height(it.x + dx * 0.5f, it.z + dz * 0.5f), t.Height(it.x + dx, it.z + dz)));
            return best;
        }
        float r = Math.Min(PlayItems.Radius(it), 3.2f) * 0.8f;
        if (r > 0.6f) for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; best = Math.Max(best, t.Height(it.x + Mathf.Cos(a) * r, it.z + Mathf.Sin(a) * r)); }
        return best;
    }
}
