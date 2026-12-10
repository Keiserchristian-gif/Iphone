using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Generated deciduous trees for the city in four shapes (lime, plane, chestnut, a tall narrow one): a bent,
    /// textured trunk with branches, a crown of lumpy leaf clumps and, for the near version, leaf cards (alpha-cut
    /// sprays of leaves) on the crown's surface that break up its outline. The crown's normals are bent towards the
    /// crown's outside, so it shades softly as one volume. Size at scale 1: about 10 m tall, the same box as the
    /// terrain's tree prefab (its colliders stay in use).
    /// Submesh 0 = bark, 1 = leaf clumps, 2 = leaf cards (near only). UVs are in units of <see cref="LeafTexM"/>
    /// metres on the clumps, 0..1 per card, and around x up the trunk.
    /// </summary>
    public static class TreeMeshes
    {
        public const int Shapes = 4;
        public const float LeafTexM = 1.6f;   // one repeat of the leaf texture on the clumps
        public const float BarkTexM = 1.5f;   // one repeat of the bark texture up the trunk

        public static Mesh Near(int shape, int seed) => Build(shape, seed, false);
        public static Mesh Far(int shape, int seed) => Build(shape, seed, true);

        struct ShapeDef { public Vector3 crown; public float crownY; public int clumps; public float spread; }

        static readonly ShapeDef[] Defs =
        {
            new ShapeDef { crown = new Vector3(3.0f, 3.0f, 3.0f), crownY = 6.5f, clumps = 8, spread = 0.55f },  // lime: round
            new ShapeDef { crown = new Vector3(3.7f, 2.6f, 3.7f), crownY = 6.9f, clumps = 9, spread = 0.62f },  // plane: wide, high trunk
            new ShapeDef { crown = new Vector3(3.3f, 3.1f, 3.3f), crownY = 6.2f, clumps = 9, spread = 0.5f },   // chestnut: dense dome
            new ShapeDef { crown = new Vector3(2.2f, 3.8f, 2.2f), crownY = 6.9f, clumps = 7, spread = 0.5f },   // tall and narrow
        };

        static Mesh Build(int shape, int seed, bool far)
        {
            var def = Defs[((shape % Shapes) + Shapes) % Shapes];
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var bark = new List<int>(); var leaves = new List<int>(); var cards = new List<int>();

            float crownY = def.crownY + (R() - 0.5f) * 0.8f;
            var crownC = new Vector3((R() - 0.5f) * 0.5f, crownY, (R() - 0.5f) * 0.5f);
            var crownS = def.crown + new Vector3(R(), R(), R()) * 0.4f;

            if (!far)
            {
                // trunk: one 8-sided tube, tapering and gently bent, its top hidden in the crown
                var top = new Vector3(crownC.x, crownY - crownS.y * 0.15f, crownC.z);
                var bend = new Vector3((R() - 0.5f) * 0.35f, 0f, (R() - 0.5f) * 0.35f);
                Tube(v, n, uv, bark, new Vector3(0f, -0.3f, 0f), top, 0.17f, 0.08f, 8, 6, bend, 0.1f);
            }

            // crown clumps
            int clumps = far ? 1 : def.clumps + rnd.Next(2);
            var clumpC = new List<Vector3>(); var clumpS = new List<Vector3>();
            for (int k = 0; k < clumps; k++)
            {
                Vector3 c; float r;
                if (k == 0) { c = crownC + Vector3.up * 0.2f; r = far ? 1f : 0.62f; }
                else
                {
                    float a = R() * Mathf.PI * 2f;
                    float up = (R() - 0.35f) * 0.9f;
                    c = crownC + new Vector3(Mathf.Cos(a) * crownS.x * def.spread, up * crownS.y, Mathf.Sin(a) * crownS.z * def.spread);
                    r = 0.42f + R() * 0.2f;
                }
                var scale = far ? crownS : crownS * r;
                Clump(v, n, uv, leaves, c, scale, crownC, crownS, seed * 31 + k);
                clumpC.Add(c); clumpS.Add(scale);
            }

            // main branches from the upper trunk to the outer clumps' centres, so their ends are always in leaves
            if (!far)
            {
                var top = new Vector3(crownC.x, crownY - crownS.y * 0.15f, crownC.z);
                for (int k = 1; k < clumps && k <= 5; k++)
                {
                    var start = Vector3.Lerp(new Vector3(0f, top.y * 0.6f, 0f), top, R() * 0.7f);
                    Tube(v, n, uv, bark, start, Vector3.Lerp(start, clumpC[k], 0.85f), 0.07f, 0.03f, 5, 1, Vector3.zero, 0f);
                }
            }

            // leaf cards on the outer clumps' surfaces
            if (!far)
            {
                for (int k = 1; k < clumps; k++)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        // a point on the clump's outer half
                        var dir = Random3(rnd);
                        var outward = clumpC[k] - crownC; outward.y *= 0.5f;
                        if (Vector3.Dot(dir, outward) < 0f) dir = -dir;
                        var p = clumpC[k] + Vector3.Scale(dir, clumpS[k]) * 0.86f;
                        var crownN = Vector3.Scale(p - crownC, new Vector3(1f / crownS.x, 1f / crownS.y, 1f / crownS.z)).normalized;
                        // tilted away from the surface a little, so the cards do not all stand like shields
                        var facing = (crownN + Random3(rnd) * 0.7f).normalized;
                        Card(v, n, uv, cards, p, facing, crownN, 0.9f + R() * 0.6f, R() * 360f);
                    }
                }
                // a few on top
                for (int i = 0; i < 3; i++)
                {
                    float a = R() * Mathf.PI * 2f;
                    var p = crownC + new Vector3(Mathf.Cos(a) * crownS.x * 0.3f, crownS.y * 0.92f, Mathf.Sin(a) * crownS.z * 0.3f);
                    Card(v, n, uv, cards, p, (Vector3.up + Random3(rnd) * 0.5f).normalized, Vector3.up, 1.1f + R() * 0.5f, R() * 360f);
                }
            }

            var m = new Mesh { name = far ? "BaumFern" : "Baum" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = far ? 2 : 3;
            m.SetTriangles(bark, 0);
            m.SetTriangles(leaves, 1);
            if (!far) m.SetTriangles(cards, 2);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        static Vector3 Random3(System.Random rnd)
        {
            for (;;)
            {
                var p = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f);
                float l = p.sqrMagnitude;
                if (l > 0.05f && l <= 1f) return p / Mathf.Sqrt(l);
            }
        }

        /// <summary>A tapering tube from a to b, its middle pushed sideways by <paramref name="bend"/> (a smooth arc),
        /// with a root flare of <paramref name="flare"/> metres at the bottom that fades out over the first metre.</summary>
        static void Tube(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, float r0, float r1,
                         int sides, int rings, Vector3 bend, float flare)
        {
            var axis = (b - a).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var fwd = Vector3.Cross(side, axis);
            int start = v.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float f = (float)ring / rings;
                // rings closer together at the bottom, where the flare is
                float fr = flare > 0f ? f * f * 0.35f + f * 0.65f : f;
                var c = Vector3.Lerp(a, b, fr) + bend * Mathf.Sin(fr * Mathf.PI);
                float len = (b - a).magnitude * fr;
                float r = Mathf.Lerp(r0, r1, fr) + flare * Mathf.Clamp01(1f - len / 1.3f);
                for (int s = 0; s <= sides; s++)   // one extra column: the texture's seam
                {
                    float ang = s * Mathf.PI * 2f / sides;
                    var d = side * Mathf.Cos(ang) + fwd * Mathf.Sin(ang);
                    v.Add(c + d * r); n.Add(d);
                    uv.Add(new Vector2((float)s / sides, len / BarkTexM + (a.x + a.z) * 0.37f));
                }
            }
            int w = sides + 1;
            for (int ring = 0; ring < rings; ring++)
                for (int s = 0; s < sides; s++)
                {
                    int i0 = start + ring * w + s, i1 = i0 + 1;
                    int j0 = i0 + w, j1 = i1 + w;
                    // Unity: clockwise seen from outside
                    t.Add(i0); t.Add(j0); t.Add(i1);
                    t.Add(i1); t.Add(j0); t.Add(j1);
                }
        }

        /// <summary>
        /// A lumpy, once subdivided icosphere. Every face has its own three vertices so each face can take the texture
        /// from the side it faces (box mapping, in metres); positions and normals are still shared, so the clump shades
        /// smoothly. Normals are blended towards the whole crown's outward direction.
        /// </summary>
        static void Clump(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 c, Vector3 s,
                          Vector3 crownC, Vector3 crownS, int seed)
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

            // shared positions and normals per sphere point; the bumps are deterministic per point
            var pos = new Vector3[pts.Count]; var nrm = new Vector3[pts.Count];
            var rnd = new System.Random(seed);
            for (int i = 0; i < pts.Count; i++)
            {
                float bump = 1f + ((float)rnd.NextDouble() - 0.5f) * 0.34f;
                pos[i] = c + Vector3.Scale(pts[i] * bump, s);
                var crownN = Vector3.Scale(pos[i] - crownC, new Vector3(1f / crownS.x, 1f / crownS.y, 1f / crownS.z)).normalized;
                nrm[i] = (pts[i] * 0.45f + crownN * 0.55f).normalized;
            }
            // in this face list Cross(b - a, c - a) points outwards, which is Unity's front face
            for (int f = 0; f < faces.Count; f += 3)
            {
                int ia = faces[f], ib = faces[f + 1], ic = faces[f + 2];
                var fn = Vector3.Cross(pos[ib] - pos[ia], pos[ic] - pos[ia]);
                var an = new Vector3(Mathf.Abs(fn.x), Mathf.Abs(fn.y), Mathf.Abs(fn.z));
                int start = v.Count;
                foreach (int i in new[] { ia, ib, ic })
                {
                    var p = pos[i];
                    Vector2 q = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    v.Add(p); n.Add(nrm[i]); uv.Add(q / LeafTexM);
                }
                t.Add(start); t.Add(start + 1); t.Add(start + 2);
            }
        }

        /// <summary>A square card of leaves facing <paramref name="facing"/>, drawn from both sides (the material culls nothing).</summary>
        static void Card(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 c, Vector3 facing, Vector3 shadeNormal,
                         float size, float spinDeg)
        {
            var nn = facing.normalized;
            var a = Vector3.Cross(nn, Mathf.Abs(nn.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var b = Vector3.Cross(nn, a);
            var q = Quaternion.AngleAxis(spinDeg, nn);
            a = q * a * (size * 0.5f); b = q * b * (size * 0.5f);
            int s = v.Count;
            v.Add(c - a - b); v.Add(c + a - b); v.Add(c + a + b); v.Add(c - a + b);
            for (int i = 0; i < 4; i++) n.Add(shadeNormal);   // shaded like the crown around it
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
            var cr = Vector3.Cross(v[s + 1] - v[s], v[s + 2] - v[s]);
            if (Vector3.Dot(cr, nn) > 0f) { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); }
            else { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2); }
        }
    }
}
