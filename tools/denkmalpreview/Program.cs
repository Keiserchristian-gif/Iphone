// Builds the bronze group of the Kaiser-Wilhelm-Denkmal outside Unity, checks it and writes it as JSON for render.py.
// Use: dotnet run -c Release --project tools/denkmalpreview -- <output folder>
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FPVSim.EditorTools;
using UnityEngine;

static class Program
{
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;

    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var m = DenkmalFigur.Build(float.Parse(Environment.GetEnvironmentVariable("DETAIL") ?? "1", System.Globalization.CultureInfo.InvariantCulture));
        sw.Stop();
        bool ok = DenkmalFigurCheck.Run(m, Console.WriteLine);
        Console.WriteLine($"{m.V.Count} vertices, {m.Triangles} triangles, built in {sw.ElapsedMilliseconds} ms");

        var sb = new StringBuilder("{\"v\":[");
        for (int i = 0; i < m.V.Count; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F3},{1:F3},{2:F3}]", m.V[i].x, m.V[i].y, m.V[i].z));
        sb.Append("],\"n\":[");
        for (int i = 0; i < m.N.Count; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F3},{1:F3},{2:F3}]", m.N[i].x, m.N[i].y, m.N[i].z));
        sb.Append("],\"uv\":[");
        for (int i = 0; i < m.UV.Count; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(ci, "[{0:F3},{1:F3}]", m.UV[i].x, m.UV[i].y));
        sb.Append("],\"t\":[").Append(string.Join(",", m.T)).Append("]}");
        File.WriteAllText(Path.Combine(outDir, "figur.json"), sb.ToString());
        return ok ? 0 : 1;
    }
}
