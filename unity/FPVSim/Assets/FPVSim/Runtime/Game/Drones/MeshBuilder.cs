using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Small procedural mesh writer for the drone models: flat-shaded boxes, cylinders, rings, extruded plates
    /// and propeller blades, sorted into sub-meshes by material id. Faces are written with an "outward" hint,
    /// so the winding is always right and no part ever shows its back side.
    /// </summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> norms = new List<Vector3>();
        readonly Dictionary<int, List<int>> subs = new Dictionary<int, List<int>>();
        readonly List<Color32> cols = new List<Color32>();
        List<int> cur;

        /// <summary>When set, the faces that follow get a baked light-and-shadow vertex colour from their normal (for unlit tinted materials that ignore the lights).</summary>
        public bool BakeShade;
        bool anyBake;

        static Color32 Shade(Vector3 n)
        {
            float t = n.y * 0.60f + n.x * 0.25f + n.z * 0.20f;
            byte v = (byte)(Mathf.Clamp(0.78f + 0.28f * t, 0.55f, 1f) * 255f);
            return new Color32(v, v, v, 255);
        }

        /// <summary>Transform applied to everything added afterwards (no mirroring, please).</summary>
        public Matrix4x4 X = Matrix4x4.identity;

        public int TriangleCount
        {
            get { int n = 0; foreach (var kv in subs) n += kv.Value.Count / 3; return n; }
        }

        /// <summary>Choose the material id (palette index) for the faces that follow.</summary>
        public MeshBuilder Mat(int id)
        {
            if (!subs.TryGetValue(id, out cur)) { cur = new List<int>(); subs[id] = cur; }
            return this;
        }

        public Mesh ToMesh(string name, Material[] palette, out Material[] mats)
        {
            var ids = new List<int>(subs.Keys);
            ids.Sort();
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetNormals(norms);
            if (anyBake) m.SetColors(cols);
            m.subMeshCount = ids.Count;
            mats = new Material[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                m.SetTriangles(subs[ids[i]], i);
                mats[i] = palette[ids[i]];
            }
            m.RecalculateBounds();
            return m;
        }

        // ---------------------------------------------------------------- faces

        /// <summary>A planar quad given around its perimeter; the side that faces "outward" is the front.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            if (cur == null) Mat(0);
            a = X.MultiplyPoint3x4(a); b = X.MultiplyPoint3x4(b);
            c = X.MultiplyPoint3x4(c); d = X.MultiplyPoint3x4(d);
            outward = X.MultiplyVector(outward);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-16f)
            {
                n = Vector3.Cross(c - a, d - a);
                if (n.sqrMagnitude < 1e-16f) return;
            }
            bool flip = Vector3.Dot(n, outward) < 0f;
            n.Normalize();
            if (flip) n = -n;
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            Color32 sh = BakeShade ? Shade(n) : new Color32(255, 255, 255, 255);
            anyBake |= BakeShade;
            cols.Add(sh); cols.Add(sh); cols.Add(sh); cols.Add(sh);
            if (!flip) { cur.Add(i); cur.Add(i + 1); cur.Add(i + 2); cur.Add(i); cur.Add(i + 2); cur.Add(i + 3); }
            else { cur.Add(i); cur.Add(i + 3); cur.Add(i + 2); cur.Add(i); cur.Add(i + 2); cur.Add(i + 1); }
        }

        /// <summary>Same quad visible from both sides (thin blades).</summary>
        public void QuadBoth(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            Quad(a, b, c, d, n);
            Quad(a, b, c, d, -n);
        }

        /// <summary>A single upward-facing quad, used for solder pads and cracks (2 triangles).</summary>
        public void Flat(Vector3 c, float w, float d)
        {
            float hx = w * 0.5f, hz = d * 0.5f;
            Quad(new Vector3(c.x - hx, c.y, c.z - hz), new Vector3(c.x + hx, c.y, c.z - hz),
                 new Vector3(c.x + hx, c.y, c.z + hz), new Vector3(c.x - hx, c.y, c.z + hz), Vector3.up);
        }

        /// <summary>A thin upward-facing strip from a to b (crack lines).</summary>
        public void Strip(Vector3 a, Vector3 b, float width)
        {
            Vector3 dir = b - a; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-12f) return;
            dir.Normalize();
            Vector3 p = new Vector3(-dir.z, 0f, dir.x) * (width * 0.5f);
            Quad(a - p, a + p, b + p, b - p, Vector3.up);
        }

        // ---------------------------------------------------------------- solids

        public void Box(Vector3 c, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            float x0 = c.x - h.x, x1 = c.x + h.x, y0 = c.y - h.y, y1 = c.y + h.y, z0 = c.z - h.z, z1 = c.z + h.z;
            Quad(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.up);
            Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.down);
            Quad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward);
            Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), Vector3.back);
            Quad(new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.right);
            Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.left);
        }

        /// <summary>Upright (Y axis) cylinder or cone frustum; r0 at the bottom, r1 at the top.</summary>
        public void Cyl(Vector3 c, float r0, float r1, float h, int seg, bool capTop = true, bool capBottom = true)
        {
            float y0 = c.y - h * 0.5f, y1 = c.y + h * 0.5f;
            Vector3 top = new Vector3(c.x, y1, c.z), bot = new Vector3(c.x, y0, c.z);
            for (int k = 0; k < seg; k++)
            {
                float u0 = k * Mathf.PI * 2f / seg, u1 = (k + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(u0), 0f, Mathf.Sin(u0));
                Vector3 d1 = new Vector3(Mathf.Cos(u1), 0f, Mathf.Sin(u1));
                Vector3 b0 = new Vector3(c.x + d0.x * r0, y0, c.z + d0.z * r0);
                Vector3 b1 = new Vector3(c.x + d1.x * r0, y0, c.z + d1.z * r0);
                Vector3 t0 = new Vector3(c.x + d0.x * r1, y1, c.z + d0.z * r1);
                Vector3 t1 = new Vector3(c.x + d1.x * r1, y1, c.z + d1.z * r1);
                Quad(b0, b1, t1, t0, d0 + d1);
                if (capTop && r1 > 1e-6f) Quad(top, t0, t1, t1, Vector3.up);
                if (capBottom && r0 > 1e-6f) Quad(bot, b0, b1, b1, Vector3.down);
            }
        }

        /// <summary>Extrude a convex-ish outline (x,z pairs, star-shaped around its centre) between two heights.</summary>
        public void Slab(IList<Vector2> p, float y0, float y1, bool bottom = true)
        {
            int n = p.Count;
            Vector2 cen = Vector2.zero;
            for (int i = 0; i < n; i++) cen += p[i];
            cen /= n;
            Vector3 ct = new Vector3(cen.x, y1, cen.y), cb = new Vector3(cen.x, y0, cen.y);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % n];
                Vector3 at = new Vector3(a.x, y1, a.y), bt = new Vector3(b.x, y1, b.y);
                Vector3 ab = new Vector3(a.x, y0, a.y), bb = new Vector3(b.x, y0, b.y);
                Quad(ct, at, bt, bt, Vector3.up);
                if (bottom) Quad(cb, ab, bb, bb, Vector3.down);
                Vector2 mid = (a + b) * 0.5f - cen;
                Quad(ab, bb, bt, at, new Vector3(mid.x, 0f, mid.y));
            }
        }

        /// <summary>Box from a to b (long axis along a-b, kept level with the world up axis).</summary>
        public void Beam(Vector3 a, Vector3 b, float width, float height)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-6f) return;
            Vector3 up = Mathf.Abs(d.y / len) > 0.98f ? Vector3.forward : Vector3.up;
            var old = X;
            X = old * Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(d / len, up), Vector3.one);
            Box(Vector3.zero, new Vector3(width, height, len));
            X = old;
        }

        /// <summary>Thin round rod from a to b.</summary>
        public void Rod(Vector3 a, Vector3 b, float r, int seg = 6)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-6f) return;
            var old = X;
            X = old * Matrix4x4.TRS((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d / len), Vector3.one);
            Cyl(Vector3.zero, r, r, len, seg);
            X = old;
        }

        /// <summary>Ring (or arc of a ring) around an upright axis: duct walls, guards.</summary>
        public void Ring(Vector3 c, float rOut, float rIn, float h, int seg, float a0Deg = 0f, float a1Deg = 360f, bool bottom = true)
        {
            float y0 = c.y - h * 0.5f, y1 = c.y + h * 0.5f;
            bool full = Mathf.Abs(a1Deg - a0Deg) >= 359.9f;
            for (int k = 0; k < seg; k++)
            {
                float u0 = Mathf.Lerp(a0Deg, a1Deg, k / (float)seg) * Mathf.Deg2Rad;
                float u1 = Mathf.Lerp(a0Deg, a1Deg, (k + 1) / (float)seg) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Cos(u0), 0f, Mathf.Sin(u0));
                Vector3 d1 = new Vector3(Mathf.Cos(u1), 0f, Mathf.Sin(u1));
                Vector3 mid = d0 + d1;
                Quad(Rd(c, d0, rOut, y0), Rd(c, d1, rOut, y0), Rd(c, d1, rOut, y1), Rd(c, d0, rOut, y1), mid);
                Quad(Rd(c, d0, rIn, y0), Rd(c, d1, rIn, y0), Rd(c, d1, rIn, y1), Rd(c, d0, rIn, y1), -mid);
                Quad(Rd(c, d0, rIn, y1), Rd(c, d0, rOut, y1), Rd(c, d1, rOut, y1), Rd(c, d1, rIn, y1), Vector3.up);
                if (bottom) Quad(Rd(c, d0, rIn, y0), Rd(c, d0, rOut, y0), Rd(c, d1, rOut, y0), Rd(c, d1, rIn, y0), Vector3.down);
                if (!full)
                {
                    if (k == 0)
                        Quad(Rd(c, d0, rIn, y0), Rd(c, d0, rOut, y0), Rd(c, d0, rOut, y1), Rd(c, d0, rIn, y1), new Vector3(Mathf.Sin(u0), 0f, -Mathf.Cos(u0)));
                    if (k == seg - 1)
                        Quad(Rd(c, d1, rIn, y0), Rd(c, d1, rOut, y0), Rd(c, d1, rOut, y1), Rd(c, d1, rIn, y1), new Vector3(-Mathf.Sin(u1), 0f, Mathf.Cos(u1)));
                }
            }
        }

        /// <summary>Flat ring (washer) facing up, e.g. the rim of a duct.</summary>
        public void Annulus(Vector3 c, float rOut, float rIn, int seg, float a0Deg = 0f, float a1Deg = 360f)
        {
            for (int k = 0; k < seg; k++)
            {
                float u0 = Mathf.Lerp(a0Deg, a1Deg, k / (float)seg) * Mathf.Deg2Rad;
                float u1 = Mathf.Lerp(a0Deg, a1Deg, (k + 1) / (float)seg) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Cos(u0), 0f, Mathf.Sin(u0));
                Vector3 d1 = new Vector3(Mathf.Cos(u1), 0f, Mathf.Sin(u1));
                Quad(Rd(c, d0, rIn, c.y), Rd(c, d0, rOut, c.y), Rd(c, d1, rOut, c.y), Rd(c, d1, rIn, c.y), Vector3.up);
            }
        }

        static Vector3 Rd(Vector3 c, Vector3 d, float r, float y) => new Vector3(c.x + d.x * r, y, c.z + d.z * r);

        // ---------------------------------------------------------------- propeller

        // blade stations along the radius (fraction of R) and the chord there (fraction of the widest chord): narrow root,
        // widest part at about 55 % of the radius, a rounded and slightly swept tip like a real freestyle prop
        static readonly float[] StationT = { 0.10f, 0.22f, 0.38f, 0.55f, 0.72f, 0.86f, 0.95f, 1.00f };
        static readonly float[] StationW = { 0.42f, 0.74f, 0.92f, 1.00f, 0.95f, 0.76f, 0.48f, 0.16f };

        // the broad paddle blade of a 31 mm three-blade whoop prop: narrow neck, widest at 60 %, a long blunt tip pulled backwards
        static readonly float[] StationWP = { 0.30f, 0.60f, 0.86f, 1.00f, 1.00f, 0.88f, 0.62f, 0.26f };

        static float Table(float t, float[] w = null)
        {
            w = w ?? StationW;
            if (t <= StationT[0]) return w[0];
            for (int i = 1; i < StationT.Length; i++)
                if (t <= StationT[i])
                    return Mathf.Lerp(w[i - 1], w[i], (t - StationT[i - 1]) / (StationT[i] - StationT[i - 1]));
            return w[w.Length - 1];
        }

        /// <summary>
        /// Propeller centred on the origin in the XZ plane, the hub's middle at y = 0. dir = +1 for a prop that turns clockwise seen
        /// from above (positive rotation about +Y in Unity), -1 for counter-clockwise: the leading edge is on the side it turns toward.
        /// lenFrac gives the remaining length of each blade (1 = whole, 0 = snapped off at the hub).
        /// Slim: blades are thin lens-shaped solids (1.6 mm at the root of a 5" prop, half a millimetre at the tip), twisted from
        /// 26 degrees at the root to 9 degrees at the tip, so the whole prop is only a few millimetres tall; the hub is a small disc.
        /// </summary>
        public void Prop(int blades, float D, float dir, float[] lenFrac, float chordScale = 1f, bool paddle = false)
        {
            float R = D * 0.5f;
            bool small = D < 0.06f;                                  // whoop props have a proportionally big hub
            float hubR = D * (small ? 0.090f : 0.042f);
            float hubH = Mathf.Max(0.0016f, D * (small ? 0.10f : 0.022f));
            Cyl(Vector3.zero, hubR, hubR * 0.86f, hubH, small ? 8 : 10);
            if (small) Cyl(new Vector3(0f, hubH * 0.5f + 0.0010f, 0f), hubR * 0.62f, hubR * 0.50f, 0.0022f, 8);   // the bulb on top of a clear whoop hub
            float chordK = blades <= 2 ? 0.098f : blades == 3 ? 0.086f : blades == 4 ? 0.072f : 0.062f;
            float maxC = D * chordK * chordScale;
            float thick0 = Mathf.Max(0.0004f, 0.0016f * D / 0.13f);
            var lead = new List<Vector3>();
            var mid = new List<Vector3>();
            var trail = new List<Vector3>();
            var nrm = new List<Vector3>();
            var thk = new List<float>();
            for (int bi = 0; bi < blades; bi++)
            {
                float L = lenFrac == null || lenFrac.Length == 0 ? 1f : lenFrac[bi % lenFrac.Length];
                if (L < StationT[0] + 0.03f) continue;
                float phi = bi * Mathf.PI * 2f / blades;
                Vector3 rad = new Vector3(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
                Vector3 tan = new Vector3(Mathf.Sin(phi), 0f, -Mathf.Cos(phi)) * dir;
                lead.Clear(); mid.Clear(); trail.Clear(); nrm.Clear(); thk.Clear();
                for (int s = 0; s < StationT.Length; s++)
                {
                    float t = StationT[s];
                    float w = (paddle ? StationWP[s] : StationW[s]) * maxC;
                    bool end = false;
                    if (t >= L) { t = L; w = Table(L, paddle ? StationWP : null) * maxC; end = true; }
                    float tw = Mathf.Lerp(26f, 9f, t) * Mathf.Deg2Rad;
                    float cl = w * 0.40f;                              // the leading edge is the shorter part of the chord
                    float ct = end && L < 0.999f ? -w * 0.05f : -w * 0.60f;   // snapped blades end in a slanted break
                    Vector3 axis = rad * (t * R) - tan * ((paddle ? 0.16f : 0.05f) * R * t * t);   // a little backward sweep towards the tip
                    Vector3 u = tan * Mathf.Cos(tw) + Vector3.up * Mathf.Sin(tw);   // chord direction, trailing to leading edge
                    Vector3 n = new Vector3(-Mathf.Sin(tw) * tan.x, Mathf.Cos(tw), -Mathf.Sin(tw) * tan.z);
                    lead.Add(axis + u * cl);
                    trail.Add(axis + u * ct);
                    mid.Add(axis + u * ((cl + ct) * 0.5f));
                    nrm.Add(n);
                    thk.Add(thick0 * Mathf.Lerp(1f, 0.35f, t));
                    if (end) break;
                }
                for (int s = 0; s + 1 < lead.Count; s++)
                {
                    Vector3 mt0 = mid[s] + nrm[s] * (thk[s] * 0.5f), mt1 = mid[s + 1] + nrm[s + 1] * (thk[s + 1] * 0.5f);
                    Vector3 mb0 = mid[s] - nrm[s] * (thk[s] * 0.5f), mb1 = mid[s + 1] - nrm[s + 1] * (thk[s + 1] * 0.5f);
                    Vector3 up = nrm[s] + nrm[s + 1];
                    Quad(lead[s], mt0, mt1, lead[s + 1], up);
                    Quad(mt0, trail[s], trail[s + 1], mt1, up);
                    Quad(lead[s], mb0, mb1, lead[s + 1], -up);
                    Quad(mb0, trail[s], trail[s + 1], mb1, -up);
                }
                // close the blade at its tip
                int e = lead.Count - 1;
                Quad(lead[e], mid[e] + nrm[e] * (thk[e] * 0.5f), mid[e] - nrm[e] * (thk[e] * 0.5f), lead[e], rad);
                Quad(trail[e], mid[e] + nrm[e] * (thk[e] * 0.5f), mid[e] - nrm[e] * (thk[e] * 0.5f), trail[e], rad);
            }
        }
    }
}
