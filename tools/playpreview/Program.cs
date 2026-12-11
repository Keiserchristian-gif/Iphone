// Builds the playground models outside Unity: checks their geometry and writes them as JSON for render.py.
// Use: dotnet run -c Release --project tools/playpreview -- <output folder> [playgrounds.json]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FPVSim.Game;
using UnityEngine;

static class Program
{
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;

    static string Dump(PlayMesh m)
    {
        var sb = new StringBuilder("{\"v\":[");
        for (int i = 0; i < m.V.Count; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F3},{1:F3},{2:F3}]", m.V[i].x, m.V[i].y, m.V[i].z));
        sb.Append("],\"n\":[");
        for (int i = 0; i < m.N.Count; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F3},{1:F3},{2:F3}]", m.N[i].x, m.N[i].y, m.N[i].z));
        sb.Append("],\"tris\":[");
        for (int s = 0; s < m.T.Length; s++) sb.Append(s > 0 ? "," : "").Append('[').Append(string.Join(",", m.T[s])).Append(']');
        sb.Append("],\"cv\":[");
        for (int i = 0; i < m.CV.Count; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F3},{1:F3},{2:F3}]", m.CV[i].x, m.CV[i].y, m.CV[i].z));
        sb.Append("],\"ct\":[").Append(string.Join(",", m.CT)).Append("]}");
        return sb.ToString();
    }

    /// <summary>Every index valid, every normal of length one, no NaN, collision present, within the stated size.</summary>
    static bool Check(string name, PlayMesh m, float maxExtent, bool needCollision)
    {
        bool ok = m.V.Count > 0;
        foreach (var p in m.V) ok &= !(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z));
        foreach (var q in m.N) ok &= Mathf.Abs(q.sqrMagnitude - 1f) < 1e-3f;
        foreach (var t in m.T) foreach (int i in t) ok &= i >= 0 && i < m.V.Count;
        foreach (int i in m.CT) ok &= i >= 0 && i < m.CV.Count;
        if (needCollision) ok &= m.CT.Count >= 12;
        float mx = 0f;
        foreach (var p in m.V) mx = Mathf.Max(mx, Mathf.Max(Mathf.Abs(p.x), Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(p.z))));
        ok &= mx < maxExtent;
        Console.WriteLine($"{name}: {m.V.Count} vertices, {m.Triangles} triangles, collision {m.CT.Count / 3}, extent {mx:F2} {(ok ? "" : "FEHLER")}");
        return ok;
    }

    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);
        bool failed = false;
        var items = new (string name, PlayItem it, float extent)[]
        {
            ("slide", new PlayItem { type = "slide" }, 8f), ("slide_low", new PlayItem { type = "slide", a = new[] { 0.9f, 1f } }, 8f),
            ("swing", new PlayItem { type = "swing" }, 6f), ("springy", new PlayItem { type = "springy" }, 2f),
            ("sandpit", new PlayItem { type = "sandpit" }, 4f), ("seesaw", new PlayItem { type = "seesaw" }, 3f),
            ("balance", new PlayItem { type = "balance" }, 4f), ("roundabout", new PlayItem { type = "roundabout" }, 2f),
            ("tower", new PlayItem { type = "tower" }, 4f), ("basin", new PlayItem { type = "basin" }, 4f),
            ("mound", new PlayItem { type = "mound" }, 4f), ("ringseat", new PlayItem { type = "ringseat" }, 3f),
            ("log", new PlayItem { type = "log", a = new[] { 3f, 1f } }, 5f), ("stump", new PlayItem { type = "stump" }, 1f), ("post", new PlayItem { type = "post" }, 2f), ("kastorbrunnen", new PlayItem { type = "kastorbrunnen" }, 6f),
        };
        foreach (var (name, it, extent) in items)
        {
            var m = new PlayMesh();
            m.AddItem(it, 0f);
            failed |= !Check(name, m, extent, true);
            File.WriteAllText(Path.Combine(outDir, name + ".json"), Dump(m));
        }
        // a fence
        {
            var m = new PlayMesh { GroundY = (x, z) => 0f };
            m.AddFence(new PlayFence { p = new[] { 0f, 0f, 8f, 0f, 8f, 5f }, h = 1.1f });
            failed |= !Check("fence", m, 12f, true);
            File.WriteAllText(Path.Combine(outDir, "fence.json"), Dump(m));
        }
        // a whole playground from playgrounds.json, if given
        if (args.Length > 1)
        {
            var file = JsonUtility_FromJson(File.ReadAllText(args[1]));
            foreach (var pg in file.playgrounds)
            {
                var m = new PlayMesh { GroundY = (x, z) => 0f };
                float cx = pg.cx, cz = pg.cz;
                foreach (var it in pg.items)
                {
                    var c = new PlayItem { type = it.type, x = it.x - cx, z = it.z - cz, yaw = it.yaw, s = it.s, a = it.a, source = it.source };
                    m.AddItem(c, 0f);
                }
                if (pg.fences != null)
                    foreach (var f in pg.fences)
                    {
                        var q = (float[])f.p.Clone();
                        for (int i = 0; i < q.Length; i += 2) { q[i] -= cx; q[i + 1] -= cz; }
                        m.AddFence(new PlayFence { p = q, h = f.h });
                    }
                failed |= !Check(pg.id, m, 200f, pg.items.Length > 0);
                File.WriteAllText(Path.Combine(outDir, pg.id + ".json"), Dump(m));
            }
        }
        return failed ? 1 : 0;
    }

    // minimal reader for playgrounds.json (only what the preview needs), through System.Text.Json
    static PlayFile JsonUtility_FromJson(string json)
    {
        var opts = new System.Text.Json.JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };
        return System.Text.Json.JsonSerializer.Deserialize<PlayFile>(json, opts);
    }
}
