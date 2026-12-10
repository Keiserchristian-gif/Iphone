// Builds the car models of the game outside Unity and writes them as JSON for render.py.
// Use: dotnet run --project tools/carpreview -- <output folder>
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FPVSim.Game;
using UnityEngine;

static class Program
{
    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);
        var models = new (string name, float l, float w, float h, int style)[]
        {
            ("kleinwagen", 3.9f, 1.74f, 1.46f, 0), ("limousine", 4.65f, 1.82f, 1.44f, 1),
            ("transporter", 5.3f, 1.98f, 2.2f, 2), ("bus", 12f, 2.55f, 3.05f, 3),
        };
        var ci = CultureInfo.InvariantCulture;
        bool failed = false;
        foreach (var m in models)
            foreach (bool simple in new[] { false, true })
            {
                var v = new List<Vector3>(); var n = new List<Vector3>();
                var tris = new List<int>[CarBody.SubMeshes];
                for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();
                CarBody.BuildCar(v, n, tris, m.style, m.l, m.w, m.h, simple);
                // sanity: the model fills its box, every normal has length one, every index is valid
                float minZ = 1e9f, maxZ = -1e9f, maxY = -1e9f, minY = 1e9f;
                foreach (var p in v) { minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); maxY = Mathf.Max(maxY, p.y); minY = Mathf.Min(minY, p.y); }
                bool ok = Mathf.Abs(maxZ - minZ - m.l) < 0.15f && maxY < m.h + 0.05f && maxY > m.h - 0.1f && minY > -0.001f && minY < 0.01f;
                foreach (var q in n) ok &= Mathf.Abs(q.sqrMagnitude - 1f) < 1e-3f;
                foreach (var list in tris) foreach (int i in list) ok &= i >= 0 && i < v.Count;
                if (!ok) { System.Console.WriteLine($"{m.name}: FEHLER in der Geometrie"); failed = true; }
                var sb = new StringBuilder("{\"v\":[");
                for (int i = 0; i < v.Count; i++)
                    sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F4},{1:F4},{2:F4}]", v[i].x, v[i].y, v[i].z));
                sb.Append("],\"n\":[");
                for (int i = 0; i < n.Count; i++)
                    sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F4},{1:F4},{2:F4}]", n[i].x, n[i].y, n[i].z));
                sb.Append("],\"tris\":[");
                int count = 0;
                for (int s = 0; s < tris.Length; s++)
                {
                    sb.Append(s > 0 ? "," : "").Append('[').Append(string.Join(",", tris[s])).Append(']');
                    count += tris[s].Count / 3;
                }
                sb.Append("]}");
                string file = Path.Combine(outDir, m.name + (simple ? "_fern" : "") + ".json");
                File.WriteAllText(file, sb.ToString());
                System.Console.WriteLine($"{Path.GetFileName(file)}: {v.Count} vertices, {count} triangles");
            }
        return failed ? 1 : 0;
    }
}
