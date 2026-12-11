using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>Checks of the statue mesh that need no Unity: valid indices, unit normals, closed surface, winding, size.</summary>
    public static class DenkmalFigurCheck
    {
        public const int MaxTriangles = 110000;    // the fine level; the whole monument stays within about 150 000 (stone included)

        /// <summary>Runs every check; each failure is reported through <paramref name="log"/>. True when all pass.</summary>
        public static bool Run(FigMesh m, Action<string> log)
        {
            bool ok = true;
            void Fail(string s) { ok = false; log("FEHLER: " + s); }
            int n = m.V.Count;
            if (n == 0 || m.N.Count != n || m.UV.Count != n) Fail("vertex arrays differ in length");
            foreach (var p in m.V) if (float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z)) { Fail("NaN or infinity in a vertex"); break; }
            foreach (var q in m.N) if (Mathf.Abs(q.magnitude - 1f) > 1e-3f) { Fail("a normal is not unit length"); break; }
            foreach (int i in m.T) if (i < 0 || i >= n) { Fail("index out of range"); break; }
            if (m.T.Count % 3 != 0) Fail("index count not a multiple of three");
            if (m.Triangles > MaxTriangles) Fail($"{m.Triangles} triangles, more than {MaxTriangles}");

            // size: on the slab, 14 m tall (plume tip), within the footprint the plinth carries
            Vector3 lo = new Vector3(1e9f, 1e9f, 1e9f), hi = -lo;
            foreach (var p in m.V) { lo = new Vector3(Mathf.Min(lo.x, p.x), Mathf.Min(lo.y, p.y), Mathf.Min(lo.z, p.z)); hi = new Vector3(Mathf.Max(hi.x, p.x), Mathf.Max(hi.y, p.y), Mathf.Max(hi.z, p.z)); }
            if (lo.y < -1.5f || hi.y < 13.0f || hi.y > 14.6f) Fail($"height {lo.y:F2}..{hi.y:F2} m, expected -1.5 (buried ends) to about 14.5 m");
            if (lo.x < -9.8f || hi.x > 4.3f || lo.z < -6.5f || hi.z > 6.5f) Fail($"outside the slab: x {lo.x:F1}..{hi.x:F1}, z {lo.z:F1}..{hi.z:F1}");
            log($"bounds x {lo.x:F2}..{hi.x:F2}  y {lo.y:F2}..{hi.y:F2}  z {lo.z:F2}..{hi.z:F2}");

            // closed surface: welded edges seen once are open; only the deliberately buried rings may be
            var weld = new Dictionary<(int, int, int), int>();
            int Id(Vector3 p)
            {
                var k = ((int)Mathf.Floor(p.x * 500f + 0.5f), (int)Mathf.Floor(p.y * 500f + 0.5f), (int)Mathf.Floor(p.z * 500f + 0.5f));
                if (!weld.TryGetValue(k, out int g)) { g = weld.Count; weld[k] = g; }
                return g;
            }
            var edges = new Dictionary<long, int>();
            int bad = 0, flipped = 0, total = 0;
            for (int t = 0; t < m.T.Count; t += 3)
            {
                var a = m.V[m.T[t]]; var b = m.V[m.T[t + 1]]; var c = m.V[m.T[t + 2]];
                var fn = Vector3.Cross(b - a, c - a);
                if (fn.sqrMagnitude < 1e-14f) { bad++; continue; }
                total++;
                var vn = m.N[m.T[t]] + m.N[m.T[t + 1]] + m.N[m.T[t + 2]];
                if (Vector3.Dot(fn.normalized, vn.normalized) < 0.0f) flipped++;
                for (int e = 0; e < 3; e++)
                {
                    int i0 = Id(m.V[m.T[t + e]]), i1 = Id(m.V[m.T[t + (e + 1) % 3]]);
                    if (i0 == i1) continue;
                    long key = i0 < i1 ? ((long)i0 << 32) | (uint)i1 : ((long)i1 << 32) | (uint)i0;
                    edges.TryGetValue(key, out int cnt); edges[key] = cnt + 1;
                }
            }
            int open = 0, over = 0;
            foreach (var kv in edges) { if (kv.Value == 1) open++; else if (kv.Value > 2) over++; }
            log($"triangles {m.Triangles}, degenerate {bad}, against the normals {flipped}, open edges {open} (allowed {m.OpenEdges}), shared by more than two {over}");
            if (bad > 0) Fail($"{bad} degenerate triangles");
            if (flipped > total / 100) Fail($"{flipped} of {total} triangles wind against their normals");
            if (open > m.OpenEdges) Fail($"{open} open edges, only {m.OpenEdges} are deliberate");
            return ok;
        }
    }
}
