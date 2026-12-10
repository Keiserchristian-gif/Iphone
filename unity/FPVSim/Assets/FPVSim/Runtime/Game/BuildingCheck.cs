using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Watertightness check for the city buildings. Every building mesh vertex carries its building index and face kind
    /// in UV channel 3 (see tools/citypipeline/buildings.py). Per building, vertices are welded on a 2 cm grid and every
    /// directed triangle edge must be used by the opposite edge of another triangle. Edges whose both ends lie below the
    /// ground are allowed (wall bottoms; the ground surface is not exported). The remaining open edges are chained into
    /// loops; a loop that encloses more than 0.01 m² is a hole (a zero-width sliver along a line is not).
    /// The same check runs in Python on the exported data (tools/citypipeline/check_buildings.py).
    /// </summary>
    public static class BuildingCheck
    {
        public const int UvChannel = 3;
        public const float MinHoleArea = 0.01f;
        /// <summary>Face kind of the building details (eaves, gutters, chimneys, dormers, oriels, balconies).</summary>
        public const int KindDetail = 5;

        public struct Result
        {
            public int buildings, openBuildings, holes, invertedFaces;
            public List<int> worst;
            public override string ToString() =>
                $"Gebäude {buildings}, offen {openBuildings}, Löcher {holes}, umgedrehte Flächen {invertedFaces}" +
                (worst != null && worst.Count > 0 ? " (z. B. Gebäude " + string.Join(", ", worst) + ")" : "");
        }

        struct Key : IEquatable<Key>
        {
            public int x, y, z;
            public Key(Vector3 p) { x = Mathf.RoundToInt(p.x * 50f); y = Mathf.RoundToInt(p.y * 50f); z = Mathf.RoundToInt(p.z * 50f); }
            public bool Equals(Key o) => x == o.x && y == o.y && z == o.z;
            public override bool Equals(object o) => o is Key k && Equals(k);
            public override int GetHashCode() => (x * 73856093) ^ (y * 19349663) ^ (z * 83492791);
            public Vector3 P => new Vector3(x, y, z) / 50f;
        }

        /// <param name="meshes">building meshes in world space (the city tiles sit at the origin)</param>
        /// <param name="ground">ground height at a world position</param>
        public static Result Run(IEnumerable<Mesh> meshes, Func<Vector3, float> ground)
        {
            // inverted faces are counted on the hull and on the details; open edges only on the hull
            var per = new Dictionary<int, Dictionary<(Key, Key), int>>();
            int inverted = 0;
            var uv = new List<Vector2>();
            foreach (var mesh in meshes)
            {
                var pos = mesh.vertices; var nrm = mesh.normals;
                mesh.GetUVs(UvChannel, uv);
                if (uv.Count != pos.Length) continue;
                var keys = new Key[pos.Length];
                for (int i = 0; i < pos.Length; i++) keys[i] = new Key(pos[i]);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tri = mesh.GetTriangles(s);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        int a = tri[t], b = tri[t + 1], c = tri[t + 2];
                        var cr = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
                        // Unity's front face is clockwise, and then Cross(b - a, c - a) points along the normal
                        if (Vector3.Dot(cr, nrm[a]) < 0f && cr.magnitude > 2e-3f) inverted++;
                        if (uv[a].y > KindDetail - 0.5f) continue;   // details (eaves, dormers, ...): not the hull
                        int bid = Mathf.RoundToInt(uv[a].x);
                        if (!per.TryGetValue(bid, out var e)) per[bid] = e = new Dictionary<(Key, Key), int>();
                        Add(e, keys[a], keys[b]); Add(e, keys[b], keys[c]); Add(e, keys[c], keys[a]);
                    }
                }
            }

            var r = new Result { buildings = per.Count, invertedFaces = inverted, worst = new List<int>() };
            foreach (var kv in per)
            {
                var e = kv.Value;
                var rest = new List<(Key, Key)>();
                foreach (var ed in e)
                {
                    e.TryGetValue((ed.Key.Item2, ed.Key.Item1), out int back);
                    int k = ed.Value - back;
                    if (k <= 0) continue;
                    Vector3 p = ed.Key.Item1.P, q = ed.Key.Item2.P;
                    if (p.y < ground(p) - 0.05f && q.y < ground(q) - 0.05f) continue;
                    for (int i = 0; i < k; i++) rest.Add(ed.Key);
                }
                if (rest.Count == 0) continue;
                int holes = CountHoles(rest);
                if (holes == 0) continue;
                r.openBuildings++; r.holes += holes;
                if (r.worst.Count < 10) r.worst.Add(kv.Key);
            }
            return r;
        }

        static void Add(Dictionary<(Key, Key), int> e, Key a, Key b)
        {
            if (a.Equals(b)) return;
            e.TryGetValue((a, b), out int n);
            e[(a, b)] = n + 1;
        }

        static int CountHoles(List<(Key, Key)> edges)
        {
            var next = new Dictionary<Key, List<Key>>();
            foreach (var (p, q) in edges)
            {
                if (!next.TryGetValue(p, out var l)) next[p] = l = new List<Key>();
                l.Add(q);
            }
            int holes = 0;
            while (true)
            {
                Key start = default; bool found = false;
                foreach (var kv in next) if (kv.Value.Count > 0) { start = kv.Key; found = true; break; }
                if (!found) break;
                var path = new List<Vector3> { start.P };
                var cur = start;
                while (next.TryGetValue(cur, out var l) && l.Count > 0)
                {
                    cur = l[l.Count - 1]; l.RemoveAt(l.Count - 1);
                    if (cur.Equals(start)) break;
                    path.Add(cur.P);
                }
                // loops and open chains (closed by the ground) alike: judged by the area they enclose
                var area = Vector3.zero;
                for (int i = 0; i < path.Count; i++) area += Vector3.Cross(path[i], path[(i + 1) % path.Count]);
                if (area.magnitude / 2f > MinHoleArea) holes++;
            }
            return holes;
        }
    }
}
