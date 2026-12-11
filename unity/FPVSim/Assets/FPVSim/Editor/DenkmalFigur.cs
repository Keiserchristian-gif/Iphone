using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The bronze group of the Kaiser-Wilhelm-Denkmal (horse, emperor, winged genius) as one mesh, built in code from
    /// lofted cross-sections: every limb, the neck, the cloak, the folds of the gown and every feather is a sweep of an
    /// (elliptic) section along a smooth path. No Unity types beyond Vector2/Vector3/Mathf, so the geometry also builds
    /// (and is checked and drawn) outside Unity: tools/denkmalpreview.
    /// Coordinates are metres on the statue's own axes: origin on the plinth slab under the middle of the horse,
    /// x = the horse's right, y up, z = the way the horse looks. Shapes follow the photos listed in docs/agenten/DENKMAL.md.
    /// </summary>
    public sealed class FigMesh
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();      // x = patina (0 brown .. 1 verdigris), y = wear (light, polished edge)
        public readonly List<float> Base = new List<float>();        // the part's own patina before noise and exposure
        public readonly List<int> T = new List<int>();
        /// <summary>Edges of rings left open on purpose (buried inside another part); the mesh test expects exactly these.</summary>
        public int OpenEdges;
        public int Triangles => T.Count / 3;
    }

    /// <summary>One control section of a sweep: where it is, how wide (x) and deep (y), and how the outline is shaped.</summary>
    public struct Sec
    {
        public Vector3 c;
        public float rx, ry;
        public float roll;          // degrees, turns the outline about the path
        public float pw;            // superellipse power: 2 = ellipse, higher = squarer
        public float bend;          // y += bend * x^2: curves a flat outline round something
        public float rip, ripF, ripP;   // radial ripple: amplitude (fraction of the radius), waves per turn, phase (radians)
        public float low;           // 0..1: pulls the lower part of the outline (below 35 % of its depth) in, to bury it in another part or end a hem
        public float ox, oy;        // offset of the outline's centre in its own axes

        public Sec Bend(float b) { bend = b; return this; }
        public Sec Pw(float p) { pw = p; return this; }
        public Sec Roll(float r) { roll = r; return this; }
        public Sec Rip(float a, float f, float p) { rip = a; ripF = f; ripP = p; return this; }
        public Sec Low(float l) { low = l; return this; }
        public Sec Off(float x, float y) { ox = x; oy = y; return this; }
    }

    public static partial class DenkmalFigur
    {
        /// <summary>The whole group, in statue coordinates, with patina and wear in the uv.</summary>
        /// <summary>Resolution factor for rings and rows of every sweep: 1 = the base mesh, above it a finer one, below it a coarser LOD.</summary>
        public static float Detail = 1f;
        /// <summary>Surface roughness (m) of the sweeps built next: a fur-like noise along the radius, set around the cloak and the like.</summary>
        public static float Rough = 0f, RoughFreq = 3.2f;

        public static FigMesh Build() => Build(1f);

        public static FigMesh Build(float detail)
        {
            Detail = detail; Rough = 0f;
            var m = new FigMesh();
            Horse(m);
            Rider(m);
            Genius(m);
            Finish(m);
            return m;
        }

        /// <summary>The colour ramp the uv points into: u = patina (brown .. verdigris), wear = 1 for polished edges. sRGB.</summary>
        public static Vector3 RampColour(float u, float wear)
        {
            Vector3[] k =
            {
                new Vector3(0.270f, 0.175f, 0.125f), new Vector3(0.250f, 0.205f, 0.150f), new Vector3(0.170f, 0.270f, 0.230f),
                new Vector3(0.220f, 0.410f, 0.350f), new Vector3(0.340f, 0.600f, 0.520f)
            };
            float f = Mathf.Clamp01(u) * (k.Length - 1);
            int i = Mathf.Min((int)f, k.Length - 2);
            var c = Vector3.Lerp(k[i], k[i + 1], f - i);
            return Vector3.Lerp(c, new Vector3(0.58f, 0.42f, 0.22f), 0.55f * Mathf.Clamp01(wear));
        }

        public const float Auto = -1f;       // cap length: a rounded end as long as the section's mean radius

        public static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        public static Sec S(Vector3 c, float rx, float ry) => new Sec { c = c, rx = rx, ry = ry, pw = 2f };
        public static Sec S(float x, float y, float z, float rx, float ry) => S(new Vector3(x, y, z), rx, ry);
        /// <summary>The same section mirrored to the other side (x -> -x), for left/right pairs.</summary>
        public static Sec Mx(Sec s) { s.c.x = -s.c.x; s.ox = -s.ox; return s; }
        public static Vector3 Mx(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        // ------------------------------------------------------------------ interpolation

        static float CR(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static Vector3 CR(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) => new Vector3(CR(a.x, b.x, c.x, d.x, t), CR(a.y, b.y, c.y, d.y, t), CR(a.z, b.z, c.z, d.z, t));

        static Sec Lerp(Sec a, Sec b, float t)
        {
            // linear for the shape terms (a Catmull-Rom overshoot would pinch the tapered ends), cubic only for the path
            return new Sec
            {
                c = Vector3.Lerp(a.c, b.c, t), rx = Mathf.Lerp(a.rx, b.rx, t), ry = Mathf.Lerp(a.ry, b.ry, t), roll = Mathf.Lerp(a.roll, b.roll, t),
                pw = Mathf.Lerp(a.pw, b.pw, t), bend = Mathf.Lerp(a.bend, b.bend, t), rip = Mathf.Lerp(a.rip, b.rip, t), ripF = Mathf.Lerp(a.ripF, b.ripF, t),
                ripP = Mathf.Lerp(a.ripP, b.ripP, t), low = Mathf.Lerp(a.low, b.low, t), ox = Mathf.Lerp(a.ox, b.ox, t), oy = Mathf.Lerp(a.oy, b.oy, t)
            };
        }

        static Sec Smooth(Sec p0, Sec p1, Sec p2, Sec p3, float t)
        {
            // shape terms: smoothstep between the neighbours, so profiles flow without overshoot
            float u = t * t * (3f - 2f * t);
            var s = Lerp(p1, p2, u);
            s.c = CR(p0.c, p1.c, p2.c, p3.c, t);
            return s;
        }

        // ------------------------------------------------------------------ the sweep

        /// <summary>
        /// A closed tube (or flat sheet) through the control sections. <paramref name="xdir"/> is the direction the outline's x
        /// axis is kept near (the frame is carried along the path), so legs get a left/right width and a front/back depth.
        /// capA / capB: 0 = open end (buried in another part), Auto or a length = rounded end of that length.
        /// </summary>
        public static void Sweep(FigMesh m, Sec[] ctrl, int sides, int sub, Vector3 xdir, float patina, float capA = Auto, float capB = Auto, int capRings = 3, float patinaEnd = float.NaN)
        {
            int n = ctrl.Length;
            if (Detail != 1f)
            {
                sides = Math.Max(8, (int)Math.Round(sides * Detail / 2.0) * 2);
                sub = Math.Max(1, (int)Math.Ceiling(sub * Detail));
            }
            var path = new List<Sec>();
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < sub; k++)
                    path.Add(Smooth(ctrl[Math.Max(i - 1, 0)], ctrl[i], ctrl[i + 1], ctrl[Math.Min(i + 2, n - 1)], (float)k / sub));
            path.Add(ctrl[n - 1]);
            int body = path.Count;

            var tan = new Vector3[body];
            for (int i = 0; i < body; i++)
            {
                var d = path[Math.Min(i + 1, body - 1)].c - path[Math.Max(i - 1, 0)].c;
                if (d.sqrMagnitude < 1e-12f) d = i > 0 ? tan[i - 1] : Vector3.forward;
                tan[i] = d.normalized;
            }
            var side = new Vector3[body]; var up = new Vector3[body];
            Vector3 prev = xdir.normalized;
            for (int i = 0; i < body; i++)
            {
                var s = prev - tan[i] * Vector3.Dot(prev, tan[i]);
                if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(tan[i], Mathf.Abs(tan[i].y) < 0.9f ? Vector3.up : Vector3.right);
                s = s.normalized;
                side[i] = s; up[i] = Vector3.Cross(tan[i], s).normalized; prev = s;
            }

            // rings: [start cap rings] body rings [end cap rings]; each is a section with frame and a radius scale
            var rings = new List<(Sec s, Vector3 sd, Vector3 u, float scale, bool tip, int end)>();
            float meanA = 0.5f * (path[0].rx + path[0].ry), meanB = 0.5f * (path[body - 1].rx + path[body - 1].ry);
            float la = capA == Auto ? meanA : capA, lb = capB == Auto ? meanB : capB;
            if (capA != 0f)
                for (int j = capRings + 1; j >= 0; j--)
                {
                    float a = Mathf.PI * 0.5f * j / (capRings + 1);
                    var s = path[0]; s.c = s.c - tan[0] * (la * Mathf.Sin(a));
                    rings.Add((s, side[0], up[0], j == capRings + 1 ? 0f : Mathf.Cos(a), j == capRings + 1, -1));
                }
            for (int i = 0; i < body; i++) rings.Add((path[i], side[i], up[i], 1f, false, 0));
            if (capB != 0f)
                for (int j = 1; j <= capRings + 1; j++)
                {
                    float a = Mathf.PI * 0.5f * j / (capRings + 1);
                    var s = path[body - 1]; s.c = s.c + tan[body - 1] * (lb * Mathf.Sin(a));
                    rings.Add((s, side[body - 1], up[body - 1], j == capRings + 1 ? 0f : Mathf.Cos(a), j == capRings + 1, 1));
                }
            if (capA == 0f) m.OpenEdges += sides;
            if (capB == 0f) m.OpenEdges += sides;

            int R = rings.Count;
            var pos = new Vector3[R, sides];
            for (int i = 0; i < R; i++)
            {
                var r = rings[i]; var s = r.s;
                float cr = Mathf.Cos(s.roll * Mathf.Deg2Rad), sr = Mathf.Sin(s.roll * Mathf.Deg2Rad);
                float e = 2f / Mathf.Max(0.5f, s.pw);
                for (int j = 0; j < sides; j++)
                {
                    float th = 2f * Mathf.PI * j / sides;
                    float c = Mathf.Cos(th), sn = Mathf.Sin(th);
                    float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), y = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), e);
                    if (s.low > 0f && y < -0.35f) { float k = 1f - s.low * Mathf.Min(1f, (-y - 0.35f) * 3f); x *= k; y *= k; }
                    if (s.rip != 0f) { float f = 1f + s.rip * Mathf.Sin(s.ripF * th + s.ripP); x *= f; y *= f; }
                    x *= s.rx * r.scale; y *= s.ry * r.scale;
                    y += s.bend * x * x;
                    float xr = x * cr - y * sr, yr = x * sr + y * cr;
                    xr += s.ox * r.scale; yr += s.oy * r.scale;
                    pos[i, j] = s.c + r.sd * xr + r.u * yr;
                    if (Rough > 0f && r.scale > 0.99f)
                    {
                        var radial = pos[i, j] - s.c; float rl = radial.magnitude;
                        if (rl > 1e-4f) pos[i, j] += radial * (Rough * (Noise3(pos[i, j] * RoughFreq) - 0.5f + 0.5f * (Noise3(pos[i, j] * RoughFreq * 2.7f) - 0.5f)) / rl);
                    }
                }
            }

            // smooth normals from the grid
            var nrm = new Vector3[R, sides];
            double outward = 0;
            for (int i = 0; i < R; i++)
                for (int j = 0; j < sides; j++)
                {
                    var dj = pos[i, (j + 1) % sides] - pos[i, (j + sides - 1) % sides];
                    var di = pos[Math.Min(i + 1, R - 1), j] - pos[Math.Max(i - 1, 0), j];
                    var nn = Vector3.Cross(di, dj);
                    if (nn.sqrMagnitude < 1e-14f && i > 0 && i < R - 1)
                    {
                        di = pos[Math.Min(i + 2, R - 1), j] - pos[Math.Max(i - 2, 0), j];
                        nn = Vector3.Cross(di, dj);
                    }
                    nrm[i, j] = nn;
                    if (nn.sqrMagnitude > 1e-14f && !rings[i].tip) outward += Vector3.Dot(nn.normalized, pos[i, j] - rings[i].s.c);
                }
            float sgn = outward >= 0 ? 1f : -1f;
            for (int i = 0; i < R; i++)
                for (int j = 0; j < sides; j++)
                {
                    var nn = nrm[i, j] * sgn;
                    if (nn.sqrMagnitude < 1e-14f)
                    {
                        // a tip ring: the end cap's direction
                        var tdir = Vector3.Cross(rings[i].sd, rings[i].u) * (rings[i].end < 0 ? -1f : 1f);
                        nn = rings[i].end == 0 ? (pos[i, j] - rings[i].s.c) : tdir;
                        if (nn.sqrMagnitude < 1e-12f) nn = Vector3.up;
                    }
                    nrm[i, j] = nn.normalized;
                }

            int b0 = m.V.Count, w = sides + 1;
            for (int i = 0; i < R; i++)
                for (int j = 0; j <= sides; j++)
                {
                    int jj = j % sides;
                    float pt = float.IsNaN(patinaEnd) ? patina : Mathf.Lerp(patina, patinaEnd, (float)i / Mathf.Max(1, R - 1));
                    m.V.Add(pos[i, jj]); m.N.Add(nrm[i, jj]); m.UV.Add(new Vector2(pt, 0f)); m.Base.Add(pt);
                }
            for (int i = 0; i < R - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = b0 + i * w + j, b = a + 1, c = a + w, d = c + 1;
                    if (sgn > 0f) { Tri(m, a, c, b); Tri(m, b, c, d); }
                    else { Tri(m, a, b, c); Tri(m, b, d, c); }
                }
        }

        static void Tri(FigMesh m, int a, int b, int c)
        {
            var va = m.V[a]; var vb = m.V[b]; var vc = m.V[c];
            if (Vector3.Cross(vb - va, vc - va).sqrMagnitude < 1e-12f) return;     // a collapsed triangle at a tip
            m.T.Add(a); m.T.Add(b); m.T.Add(c);
        }

        // ------------------------------------------------------------------ small shapes

        /// <summary>An ellipsoid: centre, the axis of the long radius, three radii (along the axis, then the two across).</summary>
        public static void Ell(FigMesh m, Vector3 c, Vector3 axis, float ra, float rx, float ry, float patina, int sides = 12, Vector3? xdir = null)
        {
            axis = axis.normalized;
            var sec0 = S(c - axis * 0.0005f, rx, ry); var sec1 = S(c + axis * 0.0005f, rx, ry);
            Sweep(m, new[] { sec0, sec1 }, sides, 1, xdir ?? (Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.up), patina, ra, ra, 2);
        }

        public static void Ball(FigMesh m, Vector3 c, float r, float patina, int sides = 10) => Ell(m, c, Vector3.up, r, r, r, patina, sides);

        /// <summary>A round tube through points with a radius at each (hands, straps, ropes), ends rounded.</summary>
        public static void Tube(FigMesh m, Vector3[] pts, float[] r, float patina, int sides = 8, int sub = 2, bool capStart = true, bool capEnd = true, Vector3? xdir = null)
        {
            var sec = new Sec[pts.Length];
            for (int i = 0; i < pts.Length; i++) sec[i] = S(pts[i], r[Math.Min(i, r.Length - 1)], r[Math.Min(i, r.Length - 1)]);
            Sweep(m, sec, sides, sub, xdir ?? Vector3.right, patina, capStart ? Auto : 0f, capEnd ? Auto : 0f, 2);
        }

        /// <summary>A torus-like ring (crown band, wreath, rein ring): round the axis through c, with a section of rx (in the ring's plane) x ry.</summary>
        public static void Ring(FigMesh m, Vector3 c, Vector3 axis, float R, float rx, float ry, float patina, int segs = 24, int sides = 8, float rip = 0f, float ripF = 0f)
        {
            axis = axis.normalized;
            var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(axis, u);
            int w = sides + 1, b0 = m.V.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = 2f * Mathf.PI * i / segs;
                var radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                float f = 1f + (rip != 0f ? rip * Mathf.Sin(ripF * a) : 0f);
                for (int j = 0; j <= sides; j++)
                {
                    float th = 2f * Mathf.PI * j / sides;
                    var off = radial * (Mathf.Cos(th) * rx * f) + axis * (Mathf.Sin(th) * ry * f);
                    var nrm = (radial * (Mathf.Cos(th) / Mathf.Max(rx, 1e-4f)) + axis * (Mathf.Sin(th) / Mathf.Max(ry, 1e-4f))).normalized;
                    m.V.Add(c + radial * R + off); m.N.Add(nrm); m.UV.Add(new Vector2(patina, 0f)); m.Base.Add(patina);
                }
            }
            for (int i = 0; i < segs; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = b0 + i * w + j, b = a + 1, cc = a + w, d = cc + 1;
                    // checked against the normals below: wind so the face normal agrees with them
                    var fn = Vector3.Cross(m.V[cc] - m.V[a], m.V[b] - m.V[a]);
                    if (Vector3.Dot(fn, m.N[a]) > 0f) { Tri(m, a, cc, b); Tri(m, b, cc, d); } else { Tri(m, a, b, cc); Tri(m, b, d, cc); }
                }
        }

        // ------------------------------------------------------------------ finish: patina and wear

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        static float Noise3(Vector3 p)
        {
            float fx = Mathf.Floor(p.x), fy = Mathf.Floor(p.y), fz = Mathf.Floor(p.z);
            float tx = p.x - fx, ty = p.y - fy, tz = p.z - fz;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty); tz = tz * tz * (3f - 2f * tz);
            int ix = (int)fx, iy = (int)fy, iz = (int)fz;
            float Lx(int dy, int dz) => Mathf.Lerp(Hash(ix, iy + dy, iz + dz), Hash(ix + 1, iy + dy, iz + dz), tx);
            float Ly(int dz) => Mathf.Lerp(Lx(0, dz), Lx(1, dz), ty);
            return Mathf.Lerp(Ly(0), Ly(1), tz);
        }

        /// <summary>
        /// Gives every vertex its patina and wear: the part's own patina, a streaky noise, more green where rain runs
        /// (faces turned up) and in hollows, and light worn metal on convex edges (the mean of the welded neighbours
        /// lies below the vertex there).
        /// </summary>
        public static void Finish(FigMesh m)
        {
            int n = m.V.Count;
            var weld = new Dictionary<long, int>();
            var group = new int[n];
            for (int i = 0; i < n; i++)
            {
                var p = m.V[i];
                long key = ((long)Mathf.Floor(p.x * 100f) * 73856093L) ^ ((long)Mathf.Floor(p.y * 100f) * 19349663L) ^ ((long)Mathf.Floor(p.z * 100f) * 83492791L);
                if (!weld.TryGetValue(key, out int g)) { g = weld.Count; weld[key] = g; }
                group[i] = g;
            }
            int G = weld.Count;
            var sum = new Vector3[G]; var cnt = new int[G]; var nsum = new Vector3[G]; var edge = new float[G];
            for (int t = 0; t < m.T.Count; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = m.T[t + e], b = m.T[t + (e + 1) % 3];
                    sum[group[a]] += m.V[b]; cnt[group[a]]++; edge[group[a]] += (m.V[b] - m.V[a]).magnitude;
                }
            for (int i = 0; i < n; i++) nsum[group[i]] += m.N[i];
            for (int i = 0; i < n; i++)
            {
                int g = group[i];
                float convex = 0f;
                if (cnt[g] > 0)
                {
                    var mean = sum[g] / cnt[g];
                    float avgEdge = Mathf.Max(0.02f, edge[g] / cnt[g]);
                    convex = -Vector3.Dot(mean - m.V[i], nsum[g].normalized) / avgEdge;        // > 0: the vertex stands out
                }
                float wear = Mathf.Clamp01(convex * 3.2f - 0.15f);
                var p = m.V[i];
                float nz = Noise3(p * 0.55f) * 0.62f + Noise3(p * 1.9f) * 0.28f + Noise3(new Vector3(p.x * 3.5f, p.y * 0.6f, p.z * 3.5f)) * 0.10f;   // streaks run down
                float rain = Mathf.Max(0f, m.N[i].y) * 0.16f - (m.N[i].y < -0.3f ? 0.12f : 0f);
                float u = Mathf.Clamp01(m.Base[i] + (nz - 0.5f) * 0.55f + rain - wear * 0.30f);
                m.UV[i] = new Vector2(u, wear);
            }
        }
    }
}
