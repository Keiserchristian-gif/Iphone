using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The geometry of the cars. A car body is one rounded shell instead of stacked boxes: cross-sections along the car
    /// (sill, flank, shoulder, side glass, roof edge, centre line) follow a side profile (bonnet, windscreen, roof, tail)
    /// and are joined with smooth normals. Windscreen, rear screen and side windows go to the glass, pillars and panels
    /// to the paint. Around it: wheels with rims in dark arches, bumpers, grille, lights, number plates and mirrors.
    /// Origin on the road under the middle of the car, +z is forward. Uses nothing of Unity but vectors, so it can be
    /// built and looked at outside the editor (tools/carpreview).
    /// </summary>
    public static class CarBody
    {
        /// <summary>Sub-meshes of a car: paint, glass, tyres and dark plastic, silver (rims, plates), tail lights, headlights.</summary>
        public const int Paint = 0, Glass = 1, Dark = 2, Silver = 3, TailLight = 4, HeadLight = 5, SubMeshes = 6;

        const int Ring = 13;   // points per cross-section: 6 right, centre line, 6 left

        /// <summary>
        /// A whole car into the lists. style: 0 hatchback, 1 saloon, 2 panel van, 3 city bus.
        /// simple: the far model, a few hundred triangles.
        /// </summary>
        public static void BuildCar(List<Vector3> v, List<Vector3> nrm, List<int>[] tris,
                                    int style, float length, float width, float height, bool simple)
        {
            float hl = length * 0.5f, hw = width * 0.5f;
            float wheelR = style == 3 ? 0.48f : style == 2 ? 0.35f : 0.31f;
            float wheelW = style == 3 ? 0.3f : 0.22f;
            float floor = wheelR * 0.75f;
            float axleF, axleR;
            switch (style)
            {
                case 0: axleF = hl - 0.78f; axleR = -hl + 0.7f; break;
                case 1: axleF = hl - 0.9f; axleR = -hl + 0.95f; break;
                case 2: axleF = hl - 0.95f; axleR = -hl + 1.2f; break;
                default: axleF = hl - 2.7f; axleR = -hl + 3.4f; break;
            }

            if (style == 3)
            {
                float belt = 1.3f, roof = 2.55f;
                Box(v, nrm, tris[Paint], -hl, hl, floor, belt, hw, 0.03f, 0.03f, 0f);
                Box(v, nrm, tris[Glass], -hl + 0.03f, hl - 0.03f, belt, roof, hw - 0.02f, 0.12f, 0.03f, 0.03f);
                Box(v, nrm, tris[Paint], -hl + 0.04f, hl - 0.13f, roof, height, hw - 0.04f, 0.08f, 0.04f, 0.1f);
                // window posts across the glass
                if (!simple)
                    for (float z = -hl + 1.2f; z < hl - 0.8f; z += 1.45f)
                        Box(v, nrm, tris[Paint], z - 0.05f, z + 0.05f, belt, roof, hw - 0.012f, 0f, 0f, 0.012f);
            }
            else
            {
                Shell(v, nrm, tris[Paint], tris[Glass], style, length, width, height, floor, simple ? 10f : 0.14f);
            }

            Details(v, nrm, tris, style, hl, hw, height, floor, axleF, axleR, wheelR, simple);

            float wx = hw - wheelW * 0.5f + 0.02f;
            foreach (float z in new[] { axleF, axleR })
                foreach (float side in new[] { -1f, 1f })
                {
                    Wheel(v, nrm, tris[Dark], tris[Silver], new Vector3(side * wx, wheelR, z), wheelR, wheelW, simple ? 8 : 16, style == 3);
                    if (!simple && style != 3) Arch(v, nrm, tris[Dark], side * (hw + 0.004f), z, wheelR, floor);
                }
        }

        /// <summary>The body shell of a car (styles 0 to 2). step: the largest distance between two cross-sections.</summary>
        static void Shell(List<Vector3> v, List<Vector3> nrm, List<int> paint, List<int> glass,
                          int style, float length, float width, float height, float floor, float step)
        {
            float hl = length * 0.5f, hw = width * 0.5f;
            bool van = style == 2;
            float belt = Belt(style);
            float tumble = van ? 0.07f : 0.17f;

            // side profile: height of the top line along the car, from the tail to the nose
            float[] pz, py;
            float screen0, screen1, rear0, rear1, side0, side1, pillar;
            switch (style)
            {
                case 0:
                    pz = new[] { -hl, -hl + 0.10f, -hl + 0.52f, hl - 1.80f, hl - 1.05f, hl - 0.18f, hl };
                    py = new[] { 0.90f, 0.98f, height, height, belt + 0.03f, 0.78f, 0.71f };
                    screen0 = hl - 1.78f; screen1 = hl - 1.08f; rear0 = -hl + 0.06f; rear1 = -hl + 0.50f;
                    side0 = -hl + 0.58f; side1 = hl - 1.22f; pillar = -0.22f;
                    break;
                case 1:
                    pz = new[] { -hl, -hl + 0.12f, -hl + 0.80f, -hl + 1.40f, hl - 1.95f, hl - 1.20f, hl - 0.18f, hl };
                    py = new[] { 0.80f, 0.86f, belt + 0.05f, height, height, belt + 0.03f, 0.76f, 0.69f };
                    screen0 = hl - 1.93f; screen1 = hl - 1.23f; rear0 = -hl + 0.84f; rear1 = -hl + 1.38f;
                    side0 = -hl + 1.18f; side1 = hl - 1.42f; pillar = -0.12f;
                    break;
                default:
                    pz = new[] { -hl, -hl + 0.06f, hl - 1.42f, hl - 0.80f, hl - 0.14f, hl };
                    py = new[] { height - 0.05f, height, height, belt + 0.08f, 1.02f, 0.90f };
                    screen0 = hl - 1.40f; screen1 = hl - 0.83f; rear0 = 1f; rear1 = 0f;   // no rear screen
                    side0 = hl - 1.86f; side1 = hl - 0.98f; pillar = 1e9f;
                    break;
            }

            // stations: every profile corner, the edges of the glass, and at most a step apart
            var zs = new List<float>(pz);
            foreach (float z in new[] { screen0, screen1, rear0, rear1, side0, side1, pillar - 0.06f, pillar + 0.06f })
                if (z > -hl && z < hl) zs.Add(z);
            zs.Sort();
            var st = new List<float>();
            for (int i = 0; i < zs.Count; i++)
            {
                if (i > 0 && zs[i] - st[st.Count - 1] < 0.015f) continue;
                if (st.Count > 0)
                {
                    float a = st[st.Count - 1], gap = zs[i] - a;
                    int n = Mathf.CeilToInt(gap / step);
                    for (int k = 1; k < n; k++) st.Add(a + gap * k / n);
                }
                st.Add(zs[i]);
            }
            int ns = st.Count;
            var top = new float[ns];
            for (int i = 0; i < ns; i++) top[i] = Profile(pz, py, st[i]);
            // round the corners of the profile a little (only where the stations are close together)
            if (step < 1f)
                for (int pass = 0; pass < 2; pass++)
                {
                    var t = (float[])top.Clone();
                    for (int i = 1; i < ns - 1; i++) top[i] = 0.25f * t[i - 1] + 0.5f * t[i] + 0.25f * t[i + 1];
                }

            int baseIndex = v.Count;
            for (int i = 0; i < ns; i++)
            {
                float z = st[i], h = top[i];
                // seen from above the corners are rounded
                float e = Mathf.Clamp01((Mathf.Abs(z) - (hl - 0.5f)) / 0.5f);
                float w = hw - 0.07f * e * e;
                float shoulder = Mathf.Min(belt, h - 0.03f);
                float g = Mathf.Clamp01((h - shoulder) / (height - belt));      // how much glass house stands here
                float wTop = w - tumble * g;
                var p = new Vector2[7];
                p[0] = new Vector2(w - 0.07f, floor);
                p[1] = new Vector2(w, floor + 0.14f);
                p[2] = new Vector2(w, shoulder - 0.10f);
                p[3] = new Vector2(w - 0.035f, shoulder);
                p[4] = Vector2.Lerp(new Vector2(w - 0.09f, h - 0.012f), new Vector2(wTop + 0.02f, h - 0.05f), g);
                p[5] = Vector2.Lerp(new Vector2(w - 0.20f, h), new Vector2(wTop - 0.10f, h), g);
                p[6] = new Vector2(0f, h + 0.025f);
                for (int k = 0; k < Ring; k++)
                {
                    var q = k <= 6 ? p[k] : p[12 - k];
                    v.Add(new Vector3(k <= 6 ? q.x : -q.x, q.y, z));
                    nrm.Add(Vector3.zero);
                }
            }

            // skin between neighbouring stations
            for (int i = 0; i < ns - 1; i++)
            {
                float zm = (st[i] + st[i + 1]) * 0.5f;
                bool inSide = zm > side0 && zm < side1 && Mathf.Abs(zm - pillar) > 0.06f;
                bool inScreen = (zm > screen0 && zm < screen1) || (zm > rear0 && zm < rear1);
                var inside = new Vector3(0f, floor + 0.3f, zm);
                for (int k = 0; k < Ring - 1; k++)
                {
                    bool sideStrip = k == 3 || k == 8;                 // shoulder to the top of the side glass
                    bool roofStrip = k == 5 || k == 6;                 // roof edge to the centre line
                    var list = (sideStrip && inSide) || (roofStrip && inScreen) ? glass : paint;
                    int a = baseIndex + i * Ring + k, b = a + 1, c = b + Ring, d = a + Ring;
                    SmoothQuad(v, nrm, list, a, b, c, d, inside);
                }
            }
            for (int i = baseIndex; i < baseIndex + ns * Ring; i++) nrm[i] = nrm[i].normalized;

            // underside and the two ends (flat)
            for (int i = 0; i < ns - 1; i++)
            {
                Vector3 a = v[baseIndex + i * Ring], b = v[baseIndex + i * Ring + Ring - 1];
                Vector3 c = v[baseIndex + (i + 1) * Ring + Ring - 1], d = v[baseIndex + (i + 1) * Ring];
                Quad(v, nrm, paint, a, b, c, d, new Vector3(0f, floor + 0.3f, a.z));
            }
            foreach (int i in new[] { 0, ns - 1 })
            {
                var centre = new Vector3(0f, (floor + top[i]) * 0.5f, st[i]);
                var inside = new Vector3(0f, centre.y, 0f);
                for (int k = 0; k < Ring; k++)
                {
                    Vector3 a = v[baseIndex + i * Ring + k], b = v[baseIndex + i * Ring + (k + 1) % Ring];
                    Quad(v, nrm, paint, centre, a, b, centre, inside);
                }
            }
        }

        static float Belt(int style) => style == 2 ? 1.12f : style == 0 ? 0.86f : 0.84f;

        /// <summary>
        /// Lower grilles and sills in dark plastic, headlights and number plates in silver, tail lights, mirrors in the
        /// paint: the bits that make a shape read as a car from a few metres away.
        /// </summary>
        static void Details(List<Vector3> v, List<Vector3> nrm, List<int>[] tris, int style, float hl, float hw,
                            float height, float floor, float axleF, float axleR, float wheelR, bool simple)
        {
            bool bus = style == 3, van = style == 2;
            if (bus)
            {
                float top = floor + 0.45f;
                Box(v, nrm, tris[Dark], hl - 0.05f, hl + 0.05f, floor - 0.02f, top, hw + 0.01f, 0f, 0f, 0f);
                Box(v, nrm, tris[Dark], -hl - 0.05f, -hl + 0.05f, floor - 0.02f, top, hw + 0.01f, 0f, 0f, 0f);
                Box(v, nrm, tris[Dark], -hl + 0.5f, hl - 0.5f, floor - 0.02f, floor + 0.12f, hw + 0.015f, 0f, 0f, 0f);
                foreach (float side in new[] { -1f, 1f })
                {
                    Slab(v, nrm, tris[HeadLight], side * (hw - 0.4f), side * (hw - 0.06f), top + 0.06f, top + 0.3f, hl - 0.02f, hl + 0.02f);
                    Slab(v, nrm, tris[TailLight], side * (hw - 0.3f), side * (hw - 0.06f), top + 0.06f, top + 0.42f, -hl - 0.02f, -hl + 0.02f);
                }
                Slab(v, nrm, tris[Dark], -(hw - 0.42f), hw - 0.42f, top + 0.06f, top + 0.28f, hl - 0.015f, hl + 0.025f);
                // the line display above the windscreen
                Slab(v, nrm, tris[Dark], -(hw - 0.3f), hw - 0.3f, 2.2f, 2.5f, hl - 0.1f, hl - 0.015f);
                return;
            }

            float noseTop = van ? 0.90f : style == 0 ? 0.71f : 0.69f;
            float tailTop = van ? height - 0.05f : style == 0 ? 0.90f : 0.80f;
            float we = hw - 0.07f;                       // half width at the two ends
            // air intake under the bumper, the grille between the headlights, a dark strip under the tail
            Slab(v, nrm, tris[Dark], -(we - 0.22f), we - 0.22f, floor + 0.03f, floor + 0.16f, hl - 0.02f, hl + 0.014f);
            Slab(v, nrm, tris[Dark], -(we - 0.36f), we - 0.36f, noseTop - 0.15f, noseTop - 0.05f, hl - 0.02f, hl + 0.012f);
            Slab(v, nrm, tris[Dark], -(we - 0.05f), we - 0.05f, floor - 0.015f, floor + 0.10f, -hl - 0.014f, -hl + 0.03f);
            // sills between the wheels
            Box(v, nrm, tris[Dark], axleR + wheelR + 0.1f, axleF - wheelR - 0.1f, floor - 0.02f, floor + 0.07f, hw - 0.025f, 0f, 0f, 0f);
            foreach (float side in new[] { -1f, 1f })
            {
                // headlights at the corners of the nose
                Slab(v, nrm, tris[HeadLight], side * (we - 0.34f), side * (we - 0.03f), noseTop - 0.16f, noseTop - 0.04f, hl - 0.02f, hl + 0.016f);
                // tail lights: tall on the van, a band at the corners on the cars
                if (van) Slab(v, nrm, tris[TailLight], side * (we - 0.13f), side * (we - 0.02f), 0.85f, 1.35f, -hl - 0.014f, -hl + 0.02f);
                else Slab(v, nrm, tris[TailLight], side * (we - 0.30f), side * (we - 0.03f), tailTop - 0.17f, tailTop - 0.04f, -hl - 0.014f, -hl + 0.02f);
            }
            // number plates
            float plateY = van ? 0.62f : floor + 0.22f;
            Slab(v, nrm, tris[Silver], -0.26f, 0.26f, plateY, plateY + 0.11f, hl - 0.02f, hl + 0.02f);
            float rearPlateY = van ? 0.62f : tailTop - 0.34f;
            Slab(v, nrm, tris[Silver], -0.26f, 0.26f, rearPlateY, rearPlateY + 0.11f, -hl - 0.018f, -hl + 0.02f);
            // the gap between the van's two rear doors
            if (van && !simple) Slab(v, nrm, tris[Dark], -0.008f, 0.008f, 0.80f, tailTop - 0.12f, -hl - 0.004f, -hl + 0.02f);
            if (simple) return;
            // mirrors at the front of the side windows
            float belt = Belt(style);
            float mirrorZ = van ? hl - 1.02f : style == 0 ? hl - 1.26f : hl - 1.46f;
            foreach (float side in new[] { -1f, 1f })
                Slab(v, nrm, tris[Paint], side * (hw - 0.07f), side * (hw + 0.13f), belt, belt + 0.12f, mirrorZ - 0.07f, mirrorZ + 0.07f);
            // door handles: small dark bars under the shoulder
            if (!van)
                foreach (float side in new[] { -1f, 1f })
                    foreach (float z in new[] { mirrorZ - 0.95f, mirrorZ - 1.95f })
                        Slab(v, nrm, tris[Dark], side * (hw - 0.01f), side * (hw + 0.012f), belt - 0.17f, belt - 0.14f, z - 0.08f, z + 0.08f);
        }

        /// <summary>The dark gap of a wheel arch: part of a disc on the flank around the wheel.</summary>
        static void Arch(List<Vector3> v, List<Vector3> nrm, List<int> tris, float x, float axleZ, float wheelR, float floor)
        {
            float r = wheelR + 0.07f;
            float a0 = Mathf.Acos(Mathf.Clamp((floor - wheelR) / r, -1f, 1f));
            const int steps = 10;
            var centre = new Vector3(x, Mathf.Max(floor, wheelR * 0.9f), axleZ);
            var inside = new Vector3(0f, centre.y, axleZ);
            for (int k = 0; k < steps; k++)
            {
                float b0 = -a0 + 2f * a0 * k / steps, b1 = -a0 + 2f * a0 * (k + 1) / steps;
                var p0 = new Vector3(x, wheelR + r * Mathf.Cos(b0), axleZ + r * Mathf.Sin(b0));
                var p1 = new Vector3(x, wheelR + r * Mathf.Cos(b1), axleZ + r * Mathf.Sin(b1));
                Quad(v, nrm, tris, centre, p0, p1, centre, inside);
            }
        }

        /// <summary>Tyre (axis along x) into the tyre list, the rim on the outside into the rim list.</summary>
        static void Wheel(List<Vector3> v, List<Vector3> nrm, List<int> tyre, List<int> rim, Vector3 centre,
                          float radius, float width, int sides, bool darkRim)
        {
            float hx = width * 0.5f, rr = radius * 0.64f;
            float outer = centre.x >= 0f ? 1f : -1f;
            bool dished = sides > 8;
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(0f, Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector3(0f, Mathf.Cos(a1), Mathf.Sin(a1));
                Vector3 left = new Vector3(-hx, 0f, 0f), right = new Vector3(hx, 0f, 0f);
                Quad(v, nrm, tyre, centre + left + d0 * radius, centre + right + d0 * radius, centre + right + d1 * radius, centre + left + d1 * radius, centre);
                var face = centre + new Vector3(outer * hx, 0f, 0f);
                // tyre wall from the tread to the rim, then the rim, a little dished
                Quad(v, nrm, tyre, face + d0 * rr, face + d0 * radius, face + d1 * radius, face + d1 * rr, centre);
                var hub = face - new Vector3(outer * (dished ? 0.012f : 0f), 0f, 0f);   // stays in front of the arch
                Quad(v, nrm, darkRim ? tyre : rim, hub, face + d0 * rr, face + d1 * rr, hub, centre);
                if (!dished) continue;
                // the inner side only shows from below and behind: one flat disc
                var back = centre - new Vector3(outer * hx, 0f, 0f);
                Quad(v, nrm, tyre, back, back + d0 * radius, back + d1 * radius, back, centre);
            }
        }

        static float Profile(float[] z, float[] y, float at)
        {
            if (at <= z[0]) return y[0];
            for (int i = 1; i < z.Length; i++)
                if (at <= z[i]) return Mathf.Lerp(y[i - 1], y[i], (at - z[i - 1]) / Mathf.Max(z[i] - z[i - 1], 1e-5f));
            return y[y.Length - 1];
        }

        /// <summary>Quad over shared vertices; its normal is added to them (normalise afterwards). Faces away from inside.</summary>
        static void SmoothQuad(List<Vector3> v, List<Vector3> nrm, List<int> tris, int a, int b, int c, int d, Vector3 inside)
        {
            // Unity front faces are clockwise: the normal is cross(b - a, c - a)
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]) + Vector3.Cross(v[c] - v[a], v[d] - v[a]);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, (v[a] + v[b] + v[c] + v[d]) * 0.25f - inside) < 0f)
            {
                int t = b; b = d; d = t;
                n = -n;
            }
            nrm[a] += n; nrm[b] += n; nrm[c] += n; nrm[d] += n;
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }

        /// <summary>Plain box between two x, two y and two z.</summary>
        static void Slab(List<Vector3> v, List<Vector3> nrm, List<int> tris, float xa, float xb, float y0, float y1, float z0, float z1)
        {
            float x0 = Mathf.Min(xa, xb), x1 = Mathf.Max(xa, xb);
            float cx = (x0 + x1) * 0.5f;
            int start = v.Count;
            Box(v, nrm, tris, z0, z1, y0, y1, (x1 - x0) * 0.5f, 0f, 0f, 0f);
            for (int i = start; i < v.Count; i++) v[i] += new Vector3(cx, 0f, 0f);
        }

        /// <summary>Box whose top face can be pulled in at the front, at the back and on the sides.</summary>
        static void Box(List<Vector3> v, List<Vector3> nrm, List<int> tris, float z0, float z1, float y0, float y1,
            float halfW, float topFront, float topBack, float topSide)
        {
            float tw = halfW - topSide;
            Vector3 a = new Vector3(-halfW, y0, z0), b = new Vector3(halfW, y0, z0);
            Vector3 c = new Vector3(halfW, y0, z1), d = new Vector3(-halfW, y0, z1);
            Vector3 e = new Vector3(-tw, y1, z0 + topBack), f = new Vector3(tw, y1, z0 + topBack);
            Vector3 g = new Vector3(tw, y1, z1 - topFront), h = new Vector3(-tw, y1, z1 - topFront);
            Vector3 mid = (a + b + c + d + e + f + g + h) / 8f;
            Quad(v, nrm, tris, a, b, c, d, mid); // bottom
            Quad(v, nrm, tris, e, f, g, h, mid); // top
            Quad(v, nrm, tris, a, b, f, e, mid); // back
            Quad(v, nrm, tris, d, c, g, h, mid); // front
            Quad(v, nrm, tris, a, d, h, e, mid); // left
            Quad(v, nrm, tris, b, c, g, f, mid); // right
        }

        /// <summary>Flat-shaded quad with its own vertices, wound so that it faces away from inside. a == d gives a triangle.</summary>
        static void Quad(List<Vector3> v, List<Vector3> nrm, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            // Unity front faces are clockwise: the normal is cross(b - a, c - a)
            Vector3 n = Vector3.Cross(b - a, c - a);
            bool triangle = n.sqrMagnitude >= 1e-12f && Vector3.Cross(c - a, d - a).sqrMagnitude < 1e-12f;
            if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n = n.normalized;
            if (Vector3.Dot(n, (a + b + c + d) * 0.25f - inside) < 0f)
            {
                Vector3 t = b;
                if (triangle) { b = c; c = t; }
                else { b = d; d = t; }
                n = -n;
            }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            nrm.Add(n); nrm.Add(n); nrm.Add(n);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            if (triangle) return;
            v.Add(d); nrm.Add(n);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
    }
}
