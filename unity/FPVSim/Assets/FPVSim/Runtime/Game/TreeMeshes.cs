using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Generated deciduous trees for the city in four shapes (lime, plane, chestnut, a tall narrow one), each in four
    /// levels of detail (about 2000, 300, 130 and 40 triangles: 25 000 trees are in view from above). A bent, textured trunk with branches carries a crown of dark, lumpy cores; on and around the
    /// cores sit leaf cards: slightly domed squares that each show one spray of leaves from the leaf atlas
    /// (Art/Trees/laub_atlas.png, one cell per shape). Normals are bent towards the crown's outside, so the crown
    /// shades softly as one volume. Size at scale 1: about 10 m tall, the same box as the terrain's tree prefab
    /// (its colliders stay in use).
    /// Submesh 0 = bark, 1 = cores, 2 = leaf cards. Away from the camera fewer materials are worth their draw calls:
    /// from level 1 on the cores, from level 2 on the trunk too, are part of submesh 2 and take a dark green from
    /// the closed middle of the spray's picture (see <see cref="CoreUv"/>). Vertex colour (for the shader FPVSim/Laub): r = open to the sky
    /// (dark inside the crown), g = tint variation, b = flutter phase, a = flutter weight.
    /// </summary>
    public static class TreeMeshes
    {
        public const int Shapes = 4;
        public const int Levels = 4;          // 0 = close by, 1 = near, 2 = middle distance, 3 = far
        public const float LeafTexM = 1.6f;   // one repeat of the leaf texture on the cores
        public const float BarkTexM = 1.5f;   // one repeat of the bark texture up the trunk
        /// <summary>Radius of the closed middle of each spray in the atlas that cores may sample, as a share of the
        /// cell (tools/treeatlas/build_atlas.py closes 0.13).</summary>
        const float CoreUv = 0.085f;

        public static Mesh Near(int shape, int seed) => Build(shape, seed, 0);
        public static Mesh Far(int shape, int seed) => Build(shape, seed, Levels - 1);
        public static Mesh Level(int shape, int seed, int level) => Build(shape, seed, Mathf.Clamp(level, 0, Levels - 1));

        struct ShapeDef { public Vector3 crown; public float crownY; public int clumps; public float spread; }

        static readonly ShapeDef[] Defs =
        {
            new ShapeDef { crown = new Vector3(3.0f, 3.0f, 3.0f), crownY = 6.5f, clumps = 8, spread = 0.55f },  // lime: round
            new ShapeDef { crown = new Vector3(3.7f, 2.6f, 3.7f), crownY = 6.9f, clumps = 9, spread = 0.62f },  // plane: wide, high trunk
            new ShapeDef { crown = new Vector3(3.3f, 3.1f, 3.3f), crownY = 6.2f, clumps = 9, spread = 0.5f },   // chestnut: dense dome
            new ShapeDef { crown = new Vector3(2.2f, 3.8f, 2.2f), crownY = 6.9f, clumps = 7, spread = 0.5f },   // tall and narrow
        };

        // per level: leaf cards per clump, their size factor, how much of the clump the dark core fills
        static readonly int[] CardsPerClump = { 18, 6, 2, 1 };
        static readonly float[] CardSize = { 1.0f, 1.75f, 2.7f, 3.6f };
        static readonly float[] CoreFill = { 0.7f, 0.78f, 0.86f, 0.9f };

        static Mesh Build(int shape, int seed, int level)
        {
            shape = ((shape % Shapes) + Shapes) % Shapes;
            var def = Defs[shape];
            var rnd = new System.Random(seed);                    // the tree's build: the same on every level
            var rndCards = new System.Random(seed * 7 + level);   // the leaf cards: their own on every level
            float R() => (float)rnd.NextDouble();
            float RC() => (float)rndCards.NextDouble();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color32>();
            var bark = new List<int>(); var cores = new List<int>(); var cards = new List<int>();

            float crownY = def.crownY + (R() - 0.5f) * 0.8f;
            var crownC = new Vector3((R() - 0.5f) * 0.5f, crownY, (R() - 0.5f) * 0.5f);
            var crownS = def.crown + new Vector3(R(), R(), R()) * 0.4f;
            var bend = new Vector3((R() - 0.5f) * 0.35f, 0f, (R() - 0.5f) * 0.35f);
            var top = new Vector3(crownC.x, crownY - crownS.y * 0.15f, crownC.z);

            // the clumps the crown is made of: one in the middle, the others around it
            int clumps = def.clumps + rnd.Next(2);
            var clumpC = new List<Vector3>(); var clumpS = new List<Vector3>();
            for (int k = 0; k < clumps; k++)
            {
                Vector3 c; float r;
                if (k == 0) { c = crownC + Vector3.up * 0.2f; r = 0.62f; }
                else
                {
                    float a = R() * Mathf.PI * 2f;
                    float up = (R() - 0.35f) * 0.9f;
                    c = crownC + new Vector3(Mathf.Cos(a) * crownS.x * def.spread, up * crownS.y, Mathf.Sin(a) * crownS.z * def.spread);
                    r = 0.42f + R() * 0.2f;
                }
                clumpC.Add(c); clumpS.Add(crownS * r);
            }

            var cell = new Rect((shape % 2) * 0.5f, shape < 2 ? 0.5f : 0f, 0.5f, 0.5f);   // the atlas has cell 0 top left
            Rect? none = null;
            // trunk: a tapering, gently bent tube, its top hidden in the crown; fewer sides and rings further away,
            // and from level 2 on just a dark line drawn with the leaves
            if (level == 0) Tube(v, n, uv, col, bark, new Vector3(0f, -0.3f, 0f), top, 0.17f, 0.08f, 8, 6, bend, 0.1f, none);
            else if (level == 1) Tube(v, n, uv, col, bark, new Vector3(0f, -0.3f, 0f), top, 0.17f, 0.08f, 5, 3, bend, 0.06f, none);
            else if (level == 2) Tube(v, n, uv, col, cards, new Vector3(0f, -0.3f, 0f), top, 0.2f, 0.11f, 4, 1, Vector3.zero, 0f, cell);
            else Tube(v, n, uv, col, cards, new Vector3(0f, -0.3f, 0f), top, 0.24f, 0.13f, 3, 1, Vector3.zero, 0f, cell);

            // main branches from the upper trunk to the outer clumps' centres, so their ends are always in leaves
            if (level == 0)
                for (int k = 1; k < clumps && k <= 5; k++)
                {
                    var start = Vector3.Lerp(new Vector3(0f, top.y * 0.6f, 0f), top, R() * 0.7f);
                    Tube(v, n, uv, col, bark, start, Vector3.Lerp(start, clumpC[k], 0.85f), 0.07f, 0.03f, 5, 1, Vector3.zero, 0f, none);
                }

            // dark cores: what one sees between the sprays of leaves. Far away one core for the whole crown.
            if (level >= 2) Clump(v, n, uv, col, cards, crownC, crownS * CoreFill[level], crownC, crownS, seed * 31, 0.62f, level == 2, cell);
            else
                for (int k = 0; k < clumps; k++)
                {
                    if (level == 0) Clump(v, n, uv, col, cores, clumpC[k], clumpS[k] * CoreFill[0], crownC, crownS, seed * 31 + k, 0.75f, true, none);
                    else Clump(v, n, uv, col, cards, clumpC[k], clumpS[k] * CoreFill[1], crownC, crownS, seed * 31 + k, 0.62f, false, cell);
                }

            // leaf cards on and just outside the clumps, most of them on the crown's outside
            for (int k = 0; k < clumps; k++)
            {
                int count = CardsPerClump[level] + (k == 0 || level == 3 ? 0 : rndCards.Next(2));
                if (k == 0) count = Mathf.Max(1, count / 2);       // the middle clump is mostly hidden
                for (int i = 0; i < count; i++)
                {
                    var dir = Random3(rndCards);
                    var outward = clumpC[k] - crownC; outward.y = outward.y * 0.5f + 0.25f * crownS.y;
                    if (Vector3.Dot(dir, outward) < 0f && RC() < 0.8f) dir = -dir;
                    var p = clumpC[k] + Vector3.Scale(dir, clumpS[k]) * (0.82f + RC() * 0.26f);
                    var crownN = Vector3.Scale(p - crownC, new Vector3(1f / crownS.x, 1f / crownS.y, 1f / crownS.z)).normalized;
                    var shade = (crownN * 0.65f + dir * 0.35f).normalized;
                    // turned away from the surface at random, so the cards do not all stand like shields
                    var facing = (dir + Random3(rndCards) * 0.9f).normalized;
                    float size = (1.15f + RC() * 0.6f) * CardSize[level];
                    Card(v, n, uv, col, cards, p, facing, shade, size, RC() * 360f, cell, rndCards, crownC, crownS, level == 0);
                }
            }

            var m = new Mesh { name = level == 0 ? "Baum" : "Baum LOD" + level };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(col);
            m.subMeshCount = 3;
            m.SetTriangles(bark, 0);
            m.SetTriangles(cores, 1);
            m.SetTriangles(cards, 2);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        /// <summary>How open a point in the crown is to the sky: dark deep inside and at the crown's underside.</summary>
        static float Open(Vector3 p, Vector3 crownC, Vector3 crownS)
        {
            var q = p - crownC;
            float rho = new Vector3(q.x / crownS.x, q.y / crownS.y, q.z / crownS.z).magnitude;
            float outside = Mathf.SmoothStep(0.42f, 1f, Mathf.InverseLerp(0.3f, 1.05f, rho));
            float up = Mathf.Clamp01(q.y / crownS.y * 0.5f + 0.5f);
            return Mathf.Clamp01(Mathf.Lerp(0.42f, 1f, outside) * Mathf.Lerp(0.72f, 1f, up));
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
        static void Tube(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color32> col, List<int> t, Vector3 a, Vector3 b,
                         float r0, float r1, int sides, int rings, Vector3 bend, float flare, Rect? atlasCell)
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
                    if (atlasCell.HasValue)
                    {
                        // drawn with the leaves: a dark line, coloured from the closed middle of the spray's picture
                        uv.Add(atlasCell.Value.center);
                        col.Add(new Color32(70, 128, 0, 0));
                    }
                    else
                    {
                        uv.Add(new Vector2((float)s / sides, len / BarkTexM + (a.x + a.z) * 0.37f));
                        col.Add(new Color32(255, 128, 0, 0));
                    }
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
        /// A lumpy icosphere, once subdivided when <paramref name="fine"/>. Each face takes the texture from the side it faces (box mapping, in
        /// metres); positions and normals are shared between faces, so the clump shades smoothly. Normals are blended towards the whole crown's outward direction.
        /// </summary>
        static void Clump(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color32> col, List<int> t, Vector3 c, Vector3 s,
                          Vector3 crownC, Vector3 crownS, int seed, float dark, bool fine, Rect? atlasCell)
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
            if (fine)   // 80 faces close by, the plain 20 further away
            {
                var nf = new List<int>(faces.Count * 4);
                for (int f = 0; f < faces.Count; f += 3)
                {
                    int a = faces[f], b = faces[f + 1], d = faces[f + 2];
                    int ab = Mid(a, b), bd = Mid(b, d), da = Mid(d, a);
                    nf.AddRange(new[] { a, ab, da, b, bd, ab, d, da, bd, ab, bd, da });
                }
                faces = nf;
            }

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
            // in this face list Cross(b - a, c - a) points outwards, which is Unity's front face.
            // A point gets one vertex per projection axis it is used with (faces of the same axis share it).
            var made = new Dictionary<int, int>();
            for (int f = 0; f < faces.Count; f += 3)
            {
                int ia = faces[f], ib = faces[f + 1], ic = faces[f + 2];
                var fn = Vector3.Cross(pos[ib] - pos[ia], pos[ic] - pos[ia]);
                var an = new Vector3(Mathf.Abs(fn.x), Mathf.Abs(fn.y), Mathf.Abs(fn.z));
                int axis = an.y >= an.x && an.y >= an.z ? 1 : an.x >= an.z ? 0 : 2;
                foreach (int i in new[] { ia, ib, ic })
                {
                    int key = i * 3 + axis;
                    if (!made.TryGetValue(key, out int vi))
                    {
                        var p = pos[i];
                        Vector2 q = axis == 1 ? new Vector2(p.x, p.z) : axis == 0 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                        vi = v.Count;
                        v.Add(p); n.Add(nrm[i]);
                        if (atlasCell.HasValue)
                        {
                            // drawn with the leaves: the box mapping folded into the closed middle of the spray's picture
                            var c0 = atlasCell.Value;
                            float fu = Mathf.PingPong(q.x / LeafTexM, 1f) * 2f - 1f, fv = Mathf.PingPong(q.y / LeafTexM, 1f) * 2f - 1f;
                            uv.Add(c0.center + new Vector2(fu * c0.width, fv * c0.height) * (CoreUv * 0.7f));
                        }
                        else uv.Add(q / LeafTexM);
                        col.Add(new Color32((byte)(Open(p, crownC, crownS) * dark * 255f), (byte)((i * 53) % 256), (byte)((i * 97) % 256), 40));
                        made[key] = vi;
                    }
                    t.Add(vi);
                }
            }
        }

        /// <summary>
        /// A square spray of leaves facing <paramref name="facing"/>, drawn from both sides (the material culls
        /// nothing). Domed (its middle pushed out) when <paramref name="domed"/>, so it never reads as a flat board.
        /// </summary>
        static void Card(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color32> col, List<int> t, Vector3 c, Vector3 facing,
                         Vector3 shadeNormal, float size, float spinDeg, Rect cell, System.Random rnd, Vector3 crownC, Vector3 crownS, bool domed)
        {
            var nn = facing.normalized;
            var a = Vector3.Cross(nn, Mathf.Abs(nn.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var b = Vector3.Cross(nn, a);
            var q = Quaternion.AngleAxis(spinDeg, nn);
            a = q * a * (size * 0.5f); b = q * b * (size * 0.5f);
            // the spray's picture turned by a quarter turn at random and mirrored at random
            int turn = rnd.Next(4); bool mirror = rnd.Next(2) == 0;
            byte tint = (byte)rnd.Next(256), phase = (byte)rnd.Next(256);
            const float inset = 0.012f;
            int s = v.Count;
            int g = domed ? 3 : 2;   // grid points per side
            for (int j = 0; j < g; j++)
                for (int i = 0; i < g; i++)
                {
                    float fx = i / (float)(g - 1), fy = j / (float)(g - 1);   // 0..1 across the card
                    float dx = fx * 2f - 1f, dy = fy * 2f - 1f;
                    float dome = domed ? (1f - Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy))) * size * 0.16f : 0f;
                    var p = c + a * dx + b * dy + nn * dome;
                    v.Add(p);
                    // shaded like the crown around it, a little rounder across the card
                    n.Add((shadeNormal + (a * dx + b * dy) / size * 0.7f).normalized);
                    float u = fx, w = fy;
                    if (mirror) u = 1f - u;
                    for (int k = 0; k < turn; k++) { float tmp = u; u = 1f - w; w = tmp; }
                    uv.Add(new Vector2(cell.x + cell.width * Mathf.Lerp(inset, 1f - inset, u), cell.y + cell.height * Mathf.Lerp(inset, 1f - inset, w)));
                    byte flutter = (byte)(dx == 0f && dy == 0f ? 110 : 255);
                    col.Add(new Color32((byte)(Open(p, crownC, crownS) * 255f), tint, phase, flutter));
                }
            for (int j = 0; j < g - 1; j++)
                for (int i = 0; i < g - 1; i++)
                {
                    int i0 = s + j * g + i, i1 = i0 + 1, j0 = i0 + g, j1 = j0 + 1;
                    t.Add(i0); t.Add(j0); t.Add(i1);
                    t.Add(i1); t.Add(j0); t.Add(j1);
                }
        }
    }
}
