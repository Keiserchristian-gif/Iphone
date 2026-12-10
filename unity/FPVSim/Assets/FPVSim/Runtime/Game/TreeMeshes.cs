using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Generated deciduous trees (lime, plane, chestnut look) for the city: a slightly bent trunk with a few branch
    /// stubs and a crown built from 7-9 lumpy leaf clumps. Normals are bent towards the crown's outside, so the crown
    /// shades softly as one volume instead of showing every facet. Size at scale 1: about 10 m tall, crown ~6 m wide,
    /// the same box as the terrain's tree prefab (its colliders stay in use). Submesh 0 = bark, 1 = leaves.
    /// </summary>
    public static class TreeMeshes
    {
        public static Mesh Near(int seed) => Build(seed, false);
        public static Mesh Far(int seed) => Build(seed, true);

        static Mesh Build(int seed, bool far)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var v = new List<Vector3>(); var n = new List<Vector3>();
            var bark = new List<int>(); var leaves = new List<int>();

            float crownY = 6.6f + (R() - 0.5f) * 1.2f;
            var crownC = new Vector3((R() - 0.5f) * 0.5f, crownY, (R() - 0.5f) * 0.5f);
            var crownS = new Vector3(3.1f + R() * 0.5f, 2.7f + R() * 0.6f, 3.1f + R() * 0.5f);

            if (!far)
            {
                // trunk: 7-sided, tapering, gently bent towards the crown centre
                var top = new Vector3(crownC.x, crownY - 0.6f, crownC.z);
                Tube(v, n, bark, Vector3.zero, top, 0.24f, 0.13f, 7, 4);
                // three branch stubs into the crown
                for (int b = 0; b < 3; b++)
                {
                    float a = (b + R() * 0.6f) * Mathf.PI * 2f / 3f;
                    var start = Vector3.Lerp(Vector3.zero, top, 0.75f + R() * 0.15f);
                    var end = crownC + new Vector3(Mathf.Cos(a) * 1.8f, -0.4f + R() * 0.8f, Mathf.Sin(a) * 1.8f);
                    Tube(v, n, bark, start, end, 0.09f, 0.05f, 5, 1);
                }
            }

            // crown clumps
            int clumps = far ? 1 : 7 + rnd.Next(3);
            for (int k = 0; k < clumps; k++)
            {
                Vector3 c; float r;
                if (k == 0) { c = crownC + Vector3.up * 0.2f; r = far ? 1f : 0.62f; }
                else
                {
                    float a = R() * Mathf.PI * 2f;
                    float up = (R() - 0.35f) * 0.9f;
                    c = crownC + new Vector3(Mathf.Cos(a) * crownS.x * 0.55f, up * crownS.y, Mathf.Sin(a) * crownS.z * 0.55f);
                    r = 0.42f + R() * 0.18f;
                }
                var scale = far ? crownS : crownS * r;
                Clump(v, n, leaves, c, scale, crownC, crownS, rnd, 1);
            }

            var m = new Mesh { name = far ? "BaumFern" : "Baum" };
            m.SetVertices(v); m.SetNormals(n);
            m.subMeshCount = 2;
            m.SetTriangles(bark, 0);
            m.SetTriangles(leaves, 1);
            m.RecalculateBounds();
            return m;
        }

        static void Tube(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, float r0, float r1, int sides, int rings)
        {
            var axis = (b - a).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var fwd = Vector3.Cross(side, axis);
            int start = v.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float f = (float)ring / rings;
                var c = Vector3.Lerp(a, b, f);
                float r = Mathf.Lerp(r0, r1, f);
                for (int s = 0; s < sides; s++)
                {
                    float ang = s * Mathf.PI * 2f / sides;
                    var d = side * Mathf.Cos(ang) + fwd * Mathf.Sin(ang);
                    v.Add(c + d * r); n.Add(d);
                }
            }
            for (int ring = 0; ring < rings; ring++)
                for (int s = 0; s < sides; s++)
                {
                    int i0 = start + ring * sides + s, i1 = start + ring * sides + (s + 1) % sides;
                    int j0 = i0 + sides, j1 = i1 + sides;
                    // Unity: clockwise seen from outside
                    t.Add(i0); t.Add(j0); t.Add(i1);
                    t.Add(i1); t.Add(j0); t.Add(j1);
                }
        }

        /// <summary>A lumpy, subdivided icosphere; normals blended towards the whole crown's outward direction.</summary>
        static void Clump(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 c, Vector3 s, Vector3 crownC, Vector3 crownS,
                          System.Random rnd, int subdiv)
        {
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var pts = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            for (int i = 0; i < pts.Count; i++) pts[i] = pts[i].normalized;
            var faces = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int it = 0; it < subdiv; it++)
            {
                var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int idx)) return idx;
                    pts.Add(((pts[a] + pts[b]) * 0.5f).normalized);
                    return mid[key] = pts.Count - 1;
                }
                var nf = new List<int>(faces.Count * 4);
                for (int f = 0; f < faces.Count; f += 3)
                {
                    int a = faces[f], b = faces[f + 1], d = faces[f + 2];
                    int ab = Mid(a, b), bd = Mid(b, d), da = Mid(d, a);
                    nf.AddRange(new[] { a, ab, da, b, bd, ab, d, da, bd, ab, bd, da });
                }
                faces = nf;
            }
            int start = v.Count;
            foreach (var p in pts)
            {
                // lumpy: push each vertex in or out a little (deterministic per clump)
                float bump = 1f + ((float)rnd.NextDouble() - 0.5f) * 0.28f;
                var pos = c + Vector3.Scale(p * bump, s);
                v.Add(pos);
                var crownN = Vector3.Scale(pos - crownC, new Vector3(1f / crownS.x, 1f / crownS.y, 1f / crownS.z)).normalized;
                n.Add((p * 0.45f + crownN * 0.55f).normalized);
            }
            // in this face list Cross(b - a, c - a) points outwards, which is Unity's front face
            for (int f = 0; f < faces.Count; f++) t.Add(start + faces[f]);
        }
    }
}
