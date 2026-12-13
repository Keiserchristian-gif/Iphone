using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    // ---------------------------------------------------------------------------------------------------------------
    // Playgrounds (Spielplätze): data (tools/citypipeline/playgrounds.py -> data/citydata/playgrounds.json) and the
    // procedural models of the equipment. This file uses only Vector2/Vector3/Quaternion/Mathf, so it builds without the
    // editor too (tools/playpreview draws the models, the tests check them).
    //
    // A playground is a record: outline, floors (surface regions), items (equipment, logs, stumps ...), fences.
    // Every item carries `source`: "osm" (position and kind mapped in OpenStreetMap), "luftbild" (read from the 25 cm
    // aerial image), "foto" (read from a free photo) or "geschaetzt" (assumed). `yaw_source` says the same for the
    // direction the item faces. The importer (Editor/PlaygroundImporter.cs) bakes one mesh and one mesh collider per
    // playground.
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>Material slots of a playground mesh (one sub-mesh each).</summary>
    public static class PlaySlot
    {
        public const int Wood = 0, WoodDark = 1, Steel = 2, Chute = 3, Red = 4, Blue = 5, Yellow = 6, Green = 7,
            Rubber = 8, Sand = 9, Stone = 10, Pebble = 11, Mound = 12, Chain = 13, Basalt = 14,
            Rope = 15, Concrete = 16, White = 17, Orange = 18, Epdm = 19, Count = 20;
        public static readonly string[] Names =
        {
            "Holz", "HolzDunkel", "Stahl", "Rutsche", "Rot", "Blau", "Gelb", "Gruen", "Gummi", "Sand", "Stein", "Kiesel", "Huegel", "Kette", "Basalt",
            "Seil", "Beton", "Weiss", "Orange", "EPDM",
        };
    }

    [Serializable]
    public class PlayItem
    {
        public string type;                 // a key of PlayItems.Types (slide, swing, combo, goal ...), see PlayItems and PlaygroundGeoKit.cs
        public float x, z, yaw, s = 1f;     // centre (Unity metres), heading in degrees (front = +z turned by yaw), scale
        public float[] a;                   // type specific numbers, see PlayItems
        public string source = "geschaetzt", yaw_source = "geschaetzt", note = "";
    }

    [Serializable]
    public class PlayFloor
    {
        public string kind;                 // pflaster, sand, erde, epdm, gummi, kies, rasen, mulch, asphalt, beton, tartan, kunstrasen
        public string source;
        public float[] v;                   // x, z pairs
        public int[] t;                     // triangle indices into v (pairs), counter-clockwise seen from above
        public string edge;                 // sand areas: "holz" (timber beams) or "stein" (kerb stones) along the outline, see PlayMesh.AddEdge; empty = none
        public PlayRing[] rings;            // the outline of every piece of the floor (x, z pairs), where it has an edge
    }

    [Serializable]
    public class PlayFence
    {
        public float[] p;                   // x, z pairs of the polyline
        public float h = 1f;
        public string kind = "staketen", source = "osm";   // staketen (pickets), stabmatte (welded mesh, pitches), holz (timber rails)
    }

    [Serializable]
    public class PlayGround
    {
        public string id, name, osm, surface, access, op;
        public string kind = "spielplatz";  // spielplatz, bolzplatz, skatepark, calisthenics, spielpunkte
        public string note;                 // what is special or left out (clipped at the map's edge ...)
        public float cx, cz, area;
        public float[] start;               // the start point at its edge: x, z, yaw (degrees), see PlaygroundStarts.cs
        public float[] outline;             // x, z pairs (the largest part)
        public PlayRing[] parts;            // further parts of a playground of several (P3), x, z pairs each
        public PlayFloor[] floors;
        public PlayItem[] items;
        public PlayFence[] fences;
        public string[] furniture;          // OSM benches, bins ... inside, drawn by the street furniture (listed here for the record)
    }

    [Serializable]
    public sealed class PlayRing { public float[] p; }

    /// <summary>A collision primitive in world space (PlayMesh.Obs): box (c, half, axes ux uy uz), capsule (a, b, r) or upright cylinder (c, r, y0, y1).</summary>
    public sealed class PlayObs
    {
        public string t, n;
        public Vector3 c, half, ux, uy, uz, a, b;
        public float r, y0, y1;
    }

    [Serializable]
    public class PlayFile { public PlayGround[] playgrounds; public PlayItem[] props; }   // props: single landmarks (Kastorbrunnen) built like equipment

    /// <summary>Collects the triangles of the models: a visual mesh (normals, uv, one list per material slot) and a collision mesh.</summary>
    public sealed class PlayMesh
    {
        public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int>[] T = new List<int>[PlaySlot.Count];
        public readonly List<Vector3> CV = new List<Vector3>();
        public readonly List<int> CT = new List<int>();
        /// <summary>Ground height at x/z (world); used by items that follow the ground (fences). Default: flat at the frame's y.</summary>
        public Func<float, float, float> GroundY;
        /// <summary>When set, every collision primitive is also kept here as a simple shape in world space (box, capsule,
        /// upright cylinder), named after the item it belongs to: the obstacle files of the whoop line tool (tools/playpreview).</summary>
        public List<PlayObs> Obs;
        /// <summary>German name of the item being built (for Obs).</summary>
        public string Part = "";

        Vector3 org; Quaternion rot = Quaternion.identity; float sc = 1f;

        public PlayMesh() { for (int i = 0; i < T.Length; i++) T[i] = new List<int>(); }

        /// <summary>The frame of the next primitives: origin (world), heading in degrees, uniform scale.</summary>
        public void Frame(Vector3 origin, float yawDeg, float scale = 1f)
        {
            org = origin; rot = Quaternion.Euler(0f, yawDeg, 0f); sc = scale;
        }

        Vector3 W(Vector3 p) => org + rot * (p * sc);
        Vector3 WD(Vector3 d) => rot * d;

        void ObsBox(Vector3 c, Vector3 size, Quaternion q)
        {
            if (Obs == null) return;
            Obs.Add(new PlayObs { t = "box", n = Part, c = W(c), half = size * (0.5f * sc), ux = WD(q * Vector3.right), uy = WD(q * Vector3.up), uz = WD(q * Vector3.forward) });
        }
        void ObsCap(Vector3 a, Vector3 b, float r) { if (Obs != null) Obs.Add(new PlayObs { t = "cap", n = Part, a = W(a), b = W(b), r = r * sc }); }
        void ObsCyl(Vector3 c, float r, float h) { if (Obs != null) { var w = W(c); Obs.Add(new PlayObs { t = "cyl", n = Part, c = w, r = r * sc, y0 = w.y, y1 = w.y + h * sc }); } }

        public int Triangles { get { int n = 0; foreach (var t in T) n += t.Count / 3; return n; } }

        // -------------------------------------------------------------------------------------- low level

        /// <summary>One flat or smooth piece: local positions, normals, uv and triangles (front face: Cross(b - a, c - a) along the normal).</summary>
        struct Shape { public List<Vector3> P, N; public List<Vector2> UV; public List<int> T; }

        static Shape NewShape() => new Shape { P = new List<Vector3>(), N = new List<Vector3>(), UV = new List<Vector2>(), T = new List<int>() };

        static void Tri(Shape s, int a, int b, int c, Vector3 nrm)
        {
            // wind the triangle so that its front face looks along the normal
            if (Vector3.Dot(Vector3.Cross(s.P[b] - s.P[a], s.P[c] - s.P[a]), nrm) >= 0f) { s.T.Add(a); s.T.Add(b); s.T.Add(c); }
            else { s.T.Add(a); s.T.Add(c); s.T.Add(b); }
        }

        static void AddQuad(Shape s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = s.P.Count;
            s.P.Add(a); s.P.Add(b); s.P.Add(c); s.P.Add(d);
            for (int k = 0; k < 4; k++) s.N.Add(nrm);
            s.UV.Add(ua); s.UV.Add(ub); s.UV.Add(uc); s.UV.Add(ud);
            Tri(s, i, i + 1, i + 2, nrm); Tri(s, i, i + 2, i + 3, nrm);
        }

        void Put(int slot, Shape s)
        {
            int i0 = V.Count;
            for (int i = 0; i < s.P.Count; i++)
            {
                V.Add(W(s.P[i])); N.Add(WD(s.N[i]).normalized); UV.Add(s.UV[i] * sc);
            }
            var t = T[slot];
            foreach (int k in s.T) t.Add(i0 + k);
        }

        void PutCol(Shape s)
        {
            int i0 = CV.Count;
            foreach (var p in s.P) CV.Add(W(p));
            foreach (int k in s.T) CT.Add(i0 + k);
        }

        // -------------------------------------------------------------------------------------- primitives (local coordinates)

        static Shape BoxShape(Vector3 c, Vector3 size, Quaternion q)
        {
            var s = NewShape();
            var h = size * 0.5f;
            Vector3[] ax = { q * Vector3.right, q * Vector3.up, q * Vector3.forward };
            float[] hs = { h.x, h.y, h.z };
            for (int k = 0; k < 3; k++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    var nrm = ax[k] * sg;
                    int k1 = (k + 1) % 3, k2 = (k + 2) % 3;
                    // grain along the longer in-plane axis: u = that axis
                    int ku = hs[k1] >= hs[k2] ? k1 : k2, kv = ku == k1 ? k2 : k1;
                    var u = ax[ku] * hs[ku]; var v = ax[kv] * hs[kv];
                    var f = c + nrm * hs[k];
                    var pa = f - u - v; var pb = f + u - v; var pc = f + u + v; var pd = f - u + v;
                    float lu = hs[ku] * 2f, lv = hs[kv] * 2f;
                    // uv in metres, anchored at the box's own corner so a plank shows its grain from one end
                    AddQuad(s, pa, pb, pc, pd, nrm, new Vector2(0, 0), new Vector2(lu, 0), new Vector2(lu, lv), new Vector2(0, lv));
                }
            return s;
        }

        static Shape CylShape(Vector3 a, Vector3 b, float r0, float r1, int seg, bool caps, float phase = 0f)
        {
            var s = NewShape();
            var d = b - a; float len = d.magnitude;
            if (len < 1e-6f) return s;
            d = d / len;
            Vector3 e1 = Vector3.Cross(Mathf.Abs(d.y) > 0.95f ? Vector3.right : Vector3.up, d).normalized;
            Vector3 e2 = Vector3.Cross(d, e1);
            float slope = (r0 - r1) / len;
            float circ = 2f * Mathf.PI * Mathf.Max(r0, r1);
            for (int i = 0; i <= seg; i++)
            {
                float ang = i * 2f * Mathf.PI / seg + phase;
                var rad = e1 * Mathf.Cos(ang) + e2 * Mathf.Sin(ang);
                var nrm = (rad + d * slope).normalized;
                float v = circ * i / seg;
                s.P.Add(a + rad * r0); s.N.Add(nrm); s.UV.Add(new Vector2(0f, v));
                s.P.Add(b + rad * r1); s.N.Add(nrm); s.UV.Add(new Vector2(len, v));
            }
            for (int i = 0; i < seg; i++)
            {
                int k = i * 2;
                // quad (a_i, b_i, b_i+1, a_i+1)
                var nrm = s.N[k] + s.N[k + 2];
                Tri(s, k, k + 1, k + 3, nrm); Tri(s, k, k + 3, k + 2, nrm);
            }
            if (caps)
                for (int end = 0; end < 2; end++)
                {
                    float r = end == 0 ? r0 : r1;
                    if (r < 1e-4f) continue;
                    var c = end == 0 ? a : b; var nrm = end == 0 ? -d : d;
                    int ci = s.P.Count;
                    s.P.Add(c); s.N.Add(nrm); s.UV.Add(Vector2.zero);
                    for (int i = 0; i <= seg; i++)
                    {
                        float ang = i * 2f * Mathf.PI / seg + phase;
                        var rad = e1 * Mathf.Cos(ang) + e2 * Mathf.Sin(ang);
                        s.P.Add(c + rad * r); s.N.Add(nrm); s.UV.Add(new Vector2(rad.x * r, rad.z * r));
                    }
                    for (int i = 0; i < seg; i++) Tri(s, ci, ci + 1 + i, ci + 2 + i, nrm);
                }
            return s;
        }

        /// <summary>Upright annulus (a ring wall) from y0 to y1, closed on top.</summary>
        static Shape RingShape(Vector3 c, float rIn, float rOut, float h, int seg)
        {
            var s = NewShape();
            for (int i = 0; i <= seg; i++)
            {
                float ang = i * 2f * Mathf.PI / seg;
                var rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                float uo = ang * rOut, ui = ang * rIn;
                s.P.Add(c + rad * rOut); s.N.Add(rad); s.UV.Add(new Vector2(uo, 0f));
                s.P.Add(c + rad * rOut + Vector3.up * h); s.N.Add(rad); s.UV.Add(new Vector2(uo, h));
                s.P.Add(c + rad * rIn); s.N.Add(-rad); s.UV.Add(new Vector2(ui, 0f));
                s.P.Add(c + rad * rIn + Vector3.up * h); s.N.Add(-rad); s.UV.Add(new Vector2(ui, h));
            }
            for (int i = 0; i < seg; i++)
            {
                int k = i * 4;
                Tri(s, k, k + 1, k + 5, s.N[k]); Tri(s, k, k + 5, k + 4, s.N[k]);                    // outer wall
                Tri(s, k + 2, k + 3, k + 7, s.N[k + 2]); Tri(s, k + 2, k + 7, k + 6, s.N[k + 2]);    // inner wall
            }
            int t0 = s.P.Count;                                                                         // top (flat, own vertices)
            for (int i = 0; i <= seg; i++)
            {
                float ang = i * 2f * Mathf.PI / seg;
                var rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                s.P.Add(c + rad * rOut + Vector3.up * h); s.N.Add(Vector3.up); s.UV.Add(new Vector2(rad.x * rOut, rad.z * rOut));
                s.P.Add(c + rad * rIn + Vector3.up * h); s.N.Add(Vector3.up); s.UV.Add(new Vector2(rad.x * rIn, rad.z * rIn));
            }
            for (int i = 0; i < seg; i++)
            {
                int k = t0 + i * 2;
                Tri(s, k, k + 1, k + 3, Vector3.up); Tri(s, k, k + 3, k + 2, Vector3.up);
            }
            return s;
        }

        /// <summary>A flat-topped dome: spherical cap of radius r and height h, rings steps from the rim to the top.</summary>
        static Shape DomeShape(Vector3 c, float r, float h, int seg, int rings)
        {
            var s = NewShape();
            // cap profile: y = h * (1 - (d / r)^2) is a paraboloid, close enough to a heaped sand cap
            for (int j = 0; j <= rings; j++)
            {
                float d = r * (1f - (float)j / rings);
                float y = h * (1f - (d / r) * (d / r));
                float dyd = -2f * h * d / (r * r);
                for (int i = 0; i <= seg; i++)
                {
                    float ang = i * 2f * Mathf.PI / seg;
                    var rad = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    s.P.Add(c + rad * d + Vector3.up * y);
                    s.N.Add((Vector3.up - rad * dyd).normalized);
                    s.UV.Add(new Vector2(rad.x * d, rad.z * d));
                }
            }
            int row = seg + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int k = j * row + i;
                    Tri(s, k, k + row, k + row + 1, Vector3.up); Tri(s, k, k + row + 1, k + 1, Vector3.up);
                }
            return s;
        }

        /// <summary>A rough boulder: a squashed sphere with a deterministic bumpy surface (seed), its flat bottom at c.y.</summary>
        static Shape BoulderShape(Vector3 c, float r, int seed, int seg, int rings)
        {
            var s = NewShape();
            int hash(int i, int j) { unchecked { int h = seed * 73856093 ^ i * 19349663 ^ j * 83492791; h ^= h >> 13; h *= 1274126177; h ^= h >> 16; return h; } }
            float noise(int i, int j) => ((hash(i % seg, j) & 0xffff) / 65535f - 0.5f) * 0.07f;
            for (int j = 0; j <= rings; j++)
            {
                float phi = 0.5f * Mathf.PI * j / rings;               // 0 at the top, 90 degrees at the base
                for (int i = 0; i <= seg; i++)
                {
                    float ang = i * 2f * Mathf.PI / seg;
                    float k = 1f + noise(i, j);
                    var dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(ang), Mathf.Cos(phi) * 0.75f, Mathf.Sin(phi) * Mathf.Sin(ang));
                    s.P.Add(c + dir * (r * k));
                    s.N.Add(new Vector3(dir.x, dir.y / 0.75f, dir.z).normalized);
                    s.UV.Add(new Vector2(dir.x * r, dir.z * r + dir.y * r));
                }
            }
            int row = seg + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int k = j * row + i;
                    var nrm = s.N[k] + s.N[k + row + 1];
                    Tri(s, k, k + row, k + row + 1, nrm); Tri(s, k, k + row + 1, k + 1, nrm);
                }
            return s;
        }

        // -------------------------------------------------------------------------------------- public primitives

        /// <summary>Box with its centre, size and orientation (local frame).</summary>
        public void Box(int slot, Vector3 c, Vector3 size, bool col = true) => Box(slot, c, size, Quaternion.identity, col);

        public void Box(int slot, Vector3 c, Vector3 size, Quaternion q, bool col = true)
        {
            var s = BoxShape(c, size, q);
            Put(slot, s);
            if (col) { PutCol(s); ObsBox(c, size, q); }
        }

        /// <summary>A collision-only box (no visible geometry): panels that stand for rails and balusters.</summary>
        public void ColBox(Vector3 c, Vector3 size, Quaternion? q = null)
        {
            PutCol(BoxShape(c, size, q ?? Quaternion.identity));
            ObsBox(c, size, q ?? Quaternion.identity);
        }

        /// <summary>A bar of rectangular section from a to b: w across (horizontal), t thick.</summary>
        public void Beam(int slot, Vector3 a, Vector3 b, float w, float t, bool col = true)
        {
            var d = b - a; float len = d.magnitude;
            if (len < 1e-5f) return;
            Box(slot, (a + b) * 0.5f, new Vector3(w, t, len), AlongRotation(d), col);
        }

        /// <summary>Rotation with local z along d and local x horizontal.</summary>
        public static Quaternion AlongRotation(Vector3 d)
        {
            d = d.normalized;
            Vector3 up = Mathf.Abs(d.y) > 0.98f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(d, up);
        }

        /// <summary>Round bar from a to b (radius r0 at a, r1 at b).</summary>
        public void Cyl(int slot, Vector3 a, Vector3 b, float r0, float r1, int seg = 10, bool caps = true, bool col = true)
        {
            // a four-sided one is a pyramid or post with its corners on the diagonals
            float phase = seg == 4 ? 0.25f * Mathf.PI : 0f;
            Put(slot, CylShape(a, b, r0, r1, seg, caps, phase));
            if (col) { PutCol(CylShape(a, b, r0, r1, Mathf.Min(seg, 8), caps, phase)); ObsCap(a, b, Mathf.Max(r0, r1)); }
        }

        public void Ring(int slot, Vector3 c, float rIn, float rOut, float h, int seg = 24, bool col = true)
        {
            Put(slot, RingShape(c, rIn, rOut, h, seg));
            if (col) { PutCol(RingShape(c, rIn, rOut, h, Mathf.Min(seg, 16))); ObsCyl(c, rOut, h); }
        }

        public void Dome(int slot, Vector3 c, float r, float h, int seg = 24, int rings = 4, bool col = true)
        {
            Put(slot, DomeShape(c, r, h, seg, rings));
            if (col) { PutCol(DomeShape(c, r, h, Mathf.Min(seg, 16), Mathf.Min(rings, 3))); ObsCyl(c, r, h); }
        }

        public void Boulder(int slot, Vector3 c, float r, int seed, bool col = true)
        {
            Put(slot, BoulderShape(c, r, seed, 10, 4));
            if (col) { PutCol(BoulderShape(c, r, seed, 6, 2)); ObsCap(c, c, r); }
        }

        /// <summary>A flat horizontal rectangle facing up (sand surface, mats).</summary>
        public void FlatPlane(int slot, Vector3 c, float w, float d, bool col = true)
        {
            var s = NewShape();
            float hw = w * 0.5f, hd = d * 0.5f;
            AddQuad(s, c + new Vector3(-hw, 0, -hd), c + new Vector3(-hw, 0, hd), c + new Vector3(hw, 0, hd), c + new Vector3(hw, 0, -hd), Vector3.up,
                new Vector2(-hw, -hd), new Vector2(-hw, hd), new Vector2(hw, hd), new Vector2(hw, -hd));
            Put(slot, s);
            if (col) { PutCol(s); ObsBox(c, new Vector3(w, 0.02f, d), Quaternion.identity); }
        }

        /// <summary>A round bar swept along a polyline (rails, ropes, chutes' edges): rings at every point, turned with the path.
        /// inside: the surface faces inwards too (a tube one can fly through: both faces drawn and colliding).</summary>
        public void Sweep(int slot, IList<Vector3> path, float r, int seg = 8, bool col = true, bool inside = false)
        {
            if (path.Count < 2) return;
            var outer = SweepShape(path, r, seg, false);
            Put(slot, outer);
            if (inside)
            {
                Put(slot, SweepShape(path, r * 0.92f, seg, true));
                // the rims at both open ends: rings between the outer and the inner surface
                for (int e = 0; e < 2; e++)
                {
                    var p0 = e == 0 ? path[0] : path[path.Count - 1];
                    var p1 = e == 0 ? path[1] : path[path.Count - 2];
                    var ax = (p0 - p1).normalized;
                    var ring = new List<Vector3>();
                    var u = Vector3.Cross(Mathf.Abs(ax.y) > 0.95f ? Vector3.right : Vector3.up, ax).normalized; var v = Vector3.Cross(ax, u);
                    var rs = NewShape();
                    for (int k = 0; k <= seg; k++)
                    {
                        float ang = k * 2f * Mathf.PI / seg; var rad = u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
                        rs.P.Add(p0 + rad * r); rs.N.Add(ax); rs.UV.Add(new Vector2(ang * r, 0f));
                        rs.P.Add(p0 + rad * (r * 0.92f)); rs.N.Add(ax); rs.UV.Add(new Vector2(ang * r, 0.08f * r));
                    }
                    for (int k = 0; k < seg; k++) { int a = k * 2; Tri(rs, a, a + 1, a + 3, ax); Tri(rs, a, a + 3, a + 2, ax); }
                    Put(slot, rs);
                }
            }
            if (col)
            {
                PutCol(SweepShape(path, r, Mathf.Min(seg, 8), false));
                if (inside) PutCol(SweepShape(path, r * 0.92f, Mathf.Min(seg, 8), true));
                for (int i = 0; i + 1 < path.Count; i++) ObsCap(path[i], path[i + 1], inside ? 0.04f : r);
            }
        }

        static Shape SweepShape(IList<Vector3> path, float r, int seg, bool inward)
        {
            var s = NewShape();
            int n = path.Count;
            // frames: parallel transport of a normal along the path (no twist)
            var t0 = (path[1] - path[0]).normalized;
            Vector3 nrm = Vector3.Cross(Mathf.Abs(t0.y) > 0.95f ? Vector3.right : Vector3.up, t0).normalized;
            float len = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = i == 0 ? (path[1] - path[0]) : i == n - 1 ? (path[n - 1] - path[n - 2]) : (path[i + 1] - path[i - 1]);
                t = t.normalized;
                nrm = (nrm - t * Vector3.Dot(nrm, t)).normalized;
                var bin = Vector3.Cross(t, nrm);
                if (i > 0) len += (path[i] - path[i - 1]).magnitude;
                for (int k = 0; k <= seg; k++)
                {
                    float ang = k * 2f * Mathf.PI / seg;
                    var rad = nrm * Mathf.Cos(ang) + bin * Mathf.Sin(ang);
                    s.P.Add(path[i] + rad * r); s.N.Add(inward ? -rad : rad); s.UV.Add(new Vector2(len, ang * r));
                }
            }
            int row = seg + 1;
            for (int i = 0; i + 1 < n; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a = i * row + k;
                    var nn = s.N[a] + s.N[a + row + 1];
                    Tri(s, a, a + row, a + row + 1, nn); Tri(s, a, a + row + 1, a + 1, nn);
                }
            return s;
        }

        /// <summary>A flat polygon (convex, in order) with a thickness: deck boards, ramps' faces, sculpted panels. Local frame.</summary>
        public void Slab(int slot, IList<Vector3> top, float thick, bool col = true)
        {
            var s = NewShape();
            int n = top.Count;
            var nrm = Vector3.Cross(top[1] - top[0], top[2] - top[0]).normalized;
            if (nrm.y < 0f) nrm = -nrm;
            var dn = -nrm * thick;
            int i0 = s.P.Count;
            for (int i = 0; i < n; i++) { s.P.Add(top[i]); s.N.Add(nrm); s.UV.Add(new Vector2(top[i].x, top[i].z)); }
            for (int i = 1; i + 1 < n; i++) Tri(s, i0, i0 + i, i0 + i + 1, nrm);
            int i1 = s.P.Count;
            for (int i = 0; i < n; i++) { s.P.Add(top[i] + dn); s.N.Add(-nrm); s.UV.Add(new Vector2(top[i].x, top[i].z)); }
            for (int i = 1; i + 1 < n; i++) Tri(s, i1, i1 + i, i1 + i + 1, -nrm);
            for (int i = 0; i < n; i++)
            {
                var a = top[i]; var b = top[(i + 1) % n];
                var side = Vector3.Cross(b - a, nrm).normalized;
                if (Vector3.Dot(side, a - Centroid(top)) < 0f) side = -side;
                float l = (b - a).magnitude;
                AddQuad(s, a, b, b + dn, a + dn, side, new Vector2(0, 0), new Vector2(l, 0), new Vector2(l, thick), new Vector2(0, thick));
            }
            Put(slot, s);
            if (col)
            {
                PutCol(s);
                if (Obs != null)
                {
                    var c = Centroid(top); float rmax = 0f;
                    foreach (var p in top) rmax = Mathf.Max(rmax, (p - c).magnitude);
                    ObsCap(c + dn * 0.5f, c + dn * 0.5f, Mathf.Max(rmax * 0.7f, thick));
                }
            }
        }

        /// <summary>Quads (four corners each, in order) of a surface that faces up: mounds, the curve of a quarter pipe. Flat shaded per quad,
        /// the vertices of neighbouring quads coincide, so the surface is closed. One upright cylinder stands for it among the obstacles.</summary>
        public void HeightCells(int slot, List<Vector3[]> quads, bool col = true)
        {
            if (quads.Count == 0) return;
            var s = NewShape();
            var lo = new Vector3(1e9f, 1e9f, 1e9f); var hi = new Vector3(-1e9f, -1e9f, -1e9f);
            foreach (var q in quads)
            {
                var nrm = Vector3.Cross(q[2] - q[0], q[1] - q[3]).normalized;
                if (nrm.y < 0f) nrm = -nrm;
                if (nrm.sqrMagnitude < 0.5f) nrm = Vector3.up;
                AddQuad(s, q[0], q[1], q[2], q[3], nrm, new Vector2(q[0].x, q[0].z), new Vector2(q[1].x, q[1].z), new Vector2(q[2].x, q[2].z), new Vector2(q[3].x, q[3].z));
                foreach (var p in q) { lo = new Vector3(Mathf.Min(lo.x, p.x), Mathf.Min(lo.y, p.y), Mathf.Min(lo.z, p.z)); hi = new Vector3(Mathf.Max(hi.x, p.x), Mathf.Max(hi.y, p.y), Mathf.Max(hi.z, p.z)); }
            }
            Put(slot, s);
            if (col)
            {
                PutCol(s);
                var c = (lo + hi) * 0.5f;
                ObsCyl(new Vector3(c.x, lo.y, c.z), 0.5f * Mathf.Max(hi.x - lo.x, hi.z - lo.z) * 0.85f, hi.y - lo.y);
            }
        }

        /// <summary>An arch over a path on the ground (a tunnel): a half tube of radius r, drawn and colliding inside and outside.</summary>
        public void HalfTube(int slot, IList<Vector3> path, float r, int seg)
        {
            foreach (bool inward in new[] { false, true })
            {
                var s = NewShape();
                float rr = inward ? r : r + 0.06f;
                for (int i = 0; i < path.Count; i++)
                    for (int k = 0; k <= seg; k++)
                    {
                        float a = Mathf.PI * k / seg;
                        var rad = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        s.P.Add(path[i] + rad * rr); s.N.Add(inward ? -rad : rad); s.UV.Add(new Vector2(path[i].z, a * rr));
                    }
                int row = seg + 1;
                for (int i = 0; i + 1 < path.Count; i++)
                    for (int k = 0; k < seg; k++)
                    {
                        int a = i * row + k; var nn = s.N[a] + s.N[a + row + 1];
                        Tri(s, a, a + row, a + row + 1, nn); Tri(s, a, a + row + 1, a + 1, nn);
                    }
                Put(slot, s);
                PutCol(s);
            }
        }

        static Vector3 Centroid(IList<Vector3> pts) { var c = Vector3.zero; foreach (var p in pts) c = c + p; return c / pts.Count; }

        // -------------------------------------------------------------------------------------- items

        public static float P(PlayItem it, int i, float def) => it.a != null && it.a.Length > i && !float.IsNaN(it.a[i]) ? it.a[i] : def;

        /// <summary>Builds an item; origin = (x, y, z) in world metres (y = the ground).</summary>
        public void AddItem(PlayItem it, float y)
        {
            Frame(new Vector3(it.x, y, it.z), it.yaw, it.s <= 0f ? 1f : it.s);
            if (!PlayItems.Types.TryGetValue(it.type ?? "", out var def)) throw new ArgumentException("unbekanntes Spielplatzgerät: " + it.type);
            Part = def.name;
            def.build(this, it);
        }

        /// <summary>A fence along a polyline: posts every 2.5 m, two rails, pickets and one collision panel per segment.</summary>
        /// <summary>
        /// A low border along the outline of a floor (sand areas): timber beams (about 14 cm wide, 12 cm above the sand, in pieces
        /// of up to 1.4 m with slightly different heights) or kerb stones. It follows the ground and has no collider (a few
        /// centimetres: the drone rolls over it). Each piece reaches a little into the next one, so the curve has no gaps.
        /// </summary>
        public void AddEdge(PlayFloor fl)
        {
            if (fl == null || fl.rings == null || string.IsNullOrEmpty(fl.edge)) return;
            Frame(Vector3.zero, 0f, 1f);
            Part = "Einfassung";
            bool stone = fl.edge == "stein";
            int slot = stone ? PlaySlot.Stone : PlaySlot.Wood;
            float w = stone ? 0.17f : 0.14f, h = stone ? 0.13f : 0.12f, maxLen = stone ? 0.9f : 1.4f, sink = 0.04f;
            Func<float, float, float> gy = GroundY ?? ((x, z) => 0f);
            foreach (var ring in fl.rings)
            {
                if (ring == null || ring.p == null || ring.p.Length < 6) continue;
                int n = ring.p.Length / 2;
                // cumulative length of the closed ring
                var cum = new float[n + 1];
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    float dx = ring.p[j * 2] - ring.p[i * 2], dz = ring.p[j * 2 + 1] - ring.p[i * 2 + 1];
                    cum[i + 1] = cum[i] + Mathf.Sqrt(dx * dx + dz * dz);
                }
                float total = cum[n];
                if (total < 1.5f) continue;
                int pieces = Mathf.Max(6, Mathf.CeilToInt(total / maxLen));
                var pts = new Vector3[pieces];
                int seg = 0;
                for (int k = 0; k < pieces; k++)
                {
                    float s = total * k / pieces;
                    while (seg < n - 1 && cum[seg + 1] < s) seg++;
                    int j = (seg + 1) % n;
                    float f = cum[seg + 1] > cum[seg] ? (s - cum[seg]) / (cum[seg + 1] - cum[seg]) : 0f;
                    float x = Mathf.Lerp(ring.p[seg * 2], ring.p[j * 2], f), z = Mathf.Lerp(ring.p[seg * 2 + 1], ring.p[j * 2 + 1], f);
                    pts[k] = new Vector3(x, gy(x, z), z);
                }
                for (int k = 0; k < pieces; k++)
                {
                    var a = pts[k]; var b = pts[(k + 1) % pieces];
                    // height varies a little from piece to piece (and keeps overlapping tops from z-fighting)
                    float hh = h + (((k * 37 + (int)(total * 10f)) % 5) - 2) * 0.007f;
                    var d = b - a;
                    var lift = Vector3.up * ((hh - sink) * 0.5f);
                    var a2 = a - d * 0.03f + lift; var b2 = b + d * 0.03f + lift;      // 3 % of overlap at each end
                    Beam(slot, a2, b2, w, hh + sink, false);
                }
            }
        }

        public void AddFence(PlayFence f)
        {
            Frame(Vector3.zero, 0f, 1f);
            Part = "Zaun";
            if (f.kind == "stabmatte") { PlayKit.MeshFence(this, f); return; }
            int n = f.p.Length / 2;
            float h = f.h > 0f ? f.h : 1f;
            Func<float, float, float> gy = GroundY ?? ((x, z) => 0f);
            for (int i = 0; i + 1 < n; i++)
            {
                float x0 = f.p[i * 2], z0 = f.p[i * 2 + 1], x1 = f.p[i * 2 + 2], z1 = f.p[i * 2 + 3];
                float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
                if (len < 0.05f) continue;
                int parts = Mathf.Max(1, Mathf.CeilToInt(len / 2.5f));
                for (int k = 0; k < parts; k++)
                {
                    float ta = (float)k / parts, tb = (float)(k + 1) / parts;
                    var a = new Vector3(Mathf.Lerp(x0, x1, ta), 0f, Mathf.Lerp(z0, z1, ta));
                    var b = new Vector3(Mathf.Lerp(x0, x1, tb), 0f, Mathf.Lerp(z0, z1, tb));
                    a.y = gy(a.x, a.z); b.y = gy(b.x, b.z);
                    // post at the start of the section (the last one closes the line)
                    Cyl(PlaySlot.Steel, a + Vector3.down * 0.1f, a + Vector3.up * (h + 0.04f), 0.035f, 0.035f, 6, true, false);
                    if (k == parts - 1 && i == n - 2) Cyl(PlaySlot.Steel, b + Vector3.down * 0.1f, b + Vector3.up * (h + 0.04f), 0.035f, 0.035f, 6, true, false);
                    // rails
                    Beam(PlaySlot.Steel, a + Vector3.up * 0.25f, b + Vector3.up * 0.25f, 0.04f, 0.04f, false);
                    Beam(PlaySlot.Steel, a + Vector3.up * (h - 0.08f), b + Vector3.up * (h - 0.08f), 0.04f, 0.04f, false);
                    // pickets: 4 cm bars every 12 cm, the section's own length
                    float sl = (b - a).magnitude;
                    int pk = Mathf.Max(2, Mathf.CeilToInt(sl / 0.12f));
                    for (int q = 0; q <= pk; q++)
                    {
                        var p = Vector3.Lerp(a, b, (float)q / pk);
                        Cyl(PlaySlot.Steel, p, p + Vector3.up * h, 0.011f, 0.011f, 4, false, false);
                    }
                    // collision: one thin panel along the section, from the lower to the higher end
                    float lo = Mathf.Min(a.y, b.y);
                    var dirv = new Vector3(b.x - a.x, 0f, b.z - a.z);
                    ColBox(new Vector3((a.x + b.x) * 0.5f, lo + h * 0.5f, (a.z + b.z) * 0.5f), new Vector3(0.05f, h, sl), Quaternion.LookRotation(dirv.normalized, Vector3.up));
                }
            }
        }
    }

    /// <summary>The equipment models. Local frame: standing on y = 0, front = +z. Numbers in `a` per type are listed at each model.</summary>
    public static class PlayItems
    {
        static float P(PlayItem it, int i, float def) => PlayMesh.P(it, i, def);

        /// <summary>One kind of equipment: its German name, the model and its footprint radius. A new kind is one Add(...)
        /// line here or in PlayKit.Register (PlaygroundGeoKit.cs) and a model function; nothing else needs to change.</summary>
        /// <summary>A kind of equipment: its builder, its footprint radius, and (optional) its own test whether a tree at x/z stands
        /// in its way (a shade sail only needs room at its masts; default: within the radius + 0.7 m).</summary>
        public sealed class PlayType { public string id, name; public Action<PlayMesh, PlayItem> build; public Func<PlayItem, float> radius; public Func<PlayItem, float, float, bool> clears; }

        public static readonly Dictionary<string, PlayType> Types = new Dictionary<string, PlayType>();

        public static void Add(string id, string name, Action<PlayMesh, PlayItem> build, Func<PlayItem, float> radius,
                               Func<PlayItem, float, float, bool> clears = null) =>
            Types[id] = new PlayType { id = id, name = name, build = build, radius = radius, clears = clears };

        /// <summary>Whether a tree standing at x/z (world) must give way to the item.</summary>
        public static bool ClearsTree(PlayItem it, float x, float z)
        {
            if (it != null && it.type != null && Types.TryGetValue(it.type, out var d) && d.clears != null) return d.clears(it, x, z);
            float r = Radius(it) + 0.7f, dx = x - it.x, dz = z - it.z;
            return dx * dx + dz * dz < r * r;
        }

        /// <summary>A point of the item's own frame (x right, z forward) in world x/z (rotation by yaw about y, as the builder does).</summary>
        public static Vector2 ToWorld(PlayItem it, float lx, float lz)
        {
            float a = it.yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(it.x + lx * c + lz * s, it.z - lx * s + lz * c);
        }

        static float Sc(PlayItem it) => it.s <= 0f ? 1f : it.s;

        static PlayItems()
        {
            Add("slide", "Rutsche", Slide, it => (1.2f + 1.7f * P(it, 0, 1.3f) + 1.2f) * Sc(it) * 0.75f);
            Add("swing", "Schaukel", Swing, it => (P(it, 0, 2f) * 0.5f + 1.6f) * Sc(it));
            Add("springy", "Federwippe", Springy, it => 0.7f * Sc(it));
            Add("sandpit", "Sandkasten", Sandpit, it => 0.5f * Mathf.Max(P(it, 0, 3f), P(it, 1, 3f)) * 1.1f * Sc(it));
            Add("seesaw", "Wippe", Seesaw, it => 1.5f * Sc(it));
            Add("balance", "Balancierbalken", Balance, it => 0.5f * P(it, 0, 3f) * Sc(it) + 0.3f);
            Add("roundabout", "Karussell", Roundabout, it => 1.1f * Sc(it));
            Add("tower", "Spielturm", Tower, it => 1.7f * Sc(it));
            Add("basin", "Becken", Basin, it => P(it, 0, 3f) + 0.2f);
            Add("mound", "Sandbeet", Mound, it => P(it, 0, 2f) + 0.1f);
            Add("ringseat", "Ringsitz", RingSeat, it => P(it, 0, 1.7f) + 0.1f);
            Add("log", "Holzstamm", Log, it => 0.5f * Mathf.Sqrt(P(it, 0, 3f) * P(it, 0, 3f) + P(it, 1, 0f) * P(it, 1, 0f)) + 0.3f);
            Add("stump", "Baumstumpf", (m, it) => Stump(m, it, 0.30f, 0.16f), it => 0.35f);
            Add("post", "Holzpfosten", (m, it) => Stump(m, it, 1.0f, 0.09f), it => 0.3f);
            Add("kastorbrunnen", "Kastorbrunnen", Kastorbrunnen, it => 3.2f * Sc(it));
            PlayKit.Register();
        }

        /// <summary>Footprint radius (metres, around x/z) used to keep trees away from an item.</summary>
        public static float Radius(PlayItem it) => it != null && it.type != null && Types.TryGetValue(it.type, out var d) ? d.radius(it) : 1f;

        /// <summary>German name of a kind of equipment (the type itself when unknown).</summary>
        public static string NameOf(string type) => type != null && Types.TryGetValue(type, out var d) ? d.name : type;

        // ---------------------------------------------------------------------------------------------- slide
        // a[0] platform height (1.3), a[1] colour of the side rails (0 steel, 1 red, 2 blue, 3 yellow, 4 green).
        // The platform stands at the origin, the slide runs towards +z, the ladder is at the back.
        public static void Slide(PlayMesh m, PlayItem it)
        {
            float h = P(it, 0, 1.3f);
            int rail = new[] { PlaySlot.Steel, PlaySlot.Red, PlaySlot.Blue, PlaySlot.Yellow, PlaySlot.Green }[Mathf.Clamp((int)P(it, 1, 0f), 0, 4)];
            const float hw = 0.55f;                                   // half width of the platform
            // posts (the four corner posts reach 1 m above the deck)
            foreach (float sx in new[] { -hw + 0.05f, hw - 0.05f })
                foreach (float sz in new[] { -hw + 0.05f, hw - 0.05f })
                    m.Cyl(PlaySlot.Wood, new Vector3(sx, -0.1f, sz), new Vector3(sx, h + 1.0f, sz), 0.065f, 0.065f, 8);
            // deck of boards with a frame beneath
            m.Box(PlaySlot.Wood, new Vector3(0, h - 0.03f, 0), new Vector3(hw * 2f, 0.05f, hw * 2f));
            m.Box(PlaySlot.WoodDark, new Vector3(0, h - 0.13f, hw - 0.1f), new Vector3(hw * 2f, 0.14f, 0.07f));
            m.Box(PlaySlot.WoodDark, new Vector3(0, h - 0.13f, -hw + 0.1f), new Vector3(hw * 2f, 0.14f, 0.07f));
            // guards: left, right, and short pieces at the back (ladder gap) and the front (chute gap)
            Guard(m, new Vector3(-hw + 0.05f, h, -hw + 0.05f), new Vector3(-hw + 0.05f, h, hw - 0.05f));
            Guard(m, new Vector3(hw - 0.05f, h, -hw + 0.05f), new Vector3(hw - 0.05f, h, hw - 0.05f));
            Guard(m, new Vector3(-hw + 0.05f, h, -hw + 0.05f), new Vector3(-0.22f, h, -hw + 0.05f));
            Guard(m, new Vector3(0.22f, h, -hw + 0.05f), new Vector3(hw - 0.05f, h, -hw + 0.05f));
            Guard(m, new Vector3(-hw + 0.05f, h, hw - 0.05f), new Vector3(-0.28f, h, hw - 0.05f));
            Guard(m, new Vector3(0.28f, h, hw - 0.05f), new Vector3(hw - 0.05f, h, hw - 0.05f));
            // ladder at the back: two stringers and rungs every 25 cm
            float ladderRun = h * 0.35f;
            var top = new Vector3(0f, h, -hw); var foot = new Vector3(0f, 0f, -hw - ladderRun);
            foreach (float sx in new[] { -0.22f, 0.22f })
                m.Beam(PlaySlot.Wood, foot + new Vector3(sx, 0, 0), top + new Vector3(sx, 0, 0), 0.05f, 0.08f);
            int rungs = Mathf.Max(2, Mathf.FloorToInt(h / 0.25f));
            for (int i = 1; i <= rungs; i++)
            {
                float t = (float)i / (rungs + 0.5f);
                var p = Vector3.Lerp(foot, top, t);
                m.Cyl(PlaySlot.Steel, p + new Vector3(-0.22f, 0.02f, 0), p + new Vector3(0.22f, 0.02f, 0), 0.015f, 0.015f, 6, true, true);
            }
            // chute: from the front edge, 36 degrees down, then a level run-out
            float drop = h - 0.22f, ang = 36f * Mathf.PI / 180f;
            float run = drop / Mathf.Tan(ang);
            var e = new Vector3(0f, h + 0.01f, hw);
            var f = new Vector3(0f, 0.23f, hw + run);
            var g = new Vector3(0f, 0.23f, hw + run + 0.7f);
            m.Beam(PlaySlot.Chute, e, f, 0.5f, 0.03f);
            m.Beam(PlaySlot.Chute, f, g, 0.5f, 0.03f);
            foreach (float sx in new[] { -0.26f, 0.26f })
            {
                m.Beam(rail, e + new Vector3(sx, 0.07f, 0), f + new Vector3(sx, 0.07f, 0), 0.04f, 0.15f);
                m.Beam(rail, f + new Vector3(sx, 0.07f, 0), g + new Vector3(sx, 0.07f, 0), 0.04f, 0.15f);
            }
            // two supports under the chute
            foreach (float t in new[] { 0.45f, 0.85f })
            {
                var p = Vector3.Lerp(e, f, t);
                m.Cyl(PlaySlot.Wood, new Vector3(-0.2f, -0.1f, p.z), new Vector3(-0.2f, p.y - 0.03f, p.z), 0.05f, 0.05f, 6);
                m.Cyl(PlaySlot.Wood, new Vector3(0.2f, -0.1f, p.z), new Vector3(0.2f, p.y - 0.03f, p.z), 0.05f, 0.05f, 6);
            }
        }

        internal static void Guard(PlayMesh m, Vector3 a, Vector3 b)
        {
            const float gh = 0.95f;
            float len = (b - a).magnitude;
            m.Beam(PlaySlot.Wood, a + Vector3.up * gh, b + Vector3.up * gh, 0.07f, 0.05f, false);
            m.Beam(PlaySlot.Wood, a + Vector3.up * (gh * 0.5f), b + Vector3.up * (gh * 0.5f), 0.05f, 0.04f, false);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.14f));
            for (int i = 1; i < n; i++)
            {
                var p = Vector3.Lerp(a, b, (float)i / n);
                m.Cyl(PlaySlot.Wood, p + Vector3.up * 0.05f, p + Vector3.up * gh, 0.014f, 0.014f, 5, false, false);
            }
            var mid = (a + b) * 0.5f;
            var dir = (b - a).normalized;
            m.ColBox(mid + Vector3.up * (gh * 0.5f), new Vector3(0.05f, gh, len), Quaternion.LookRotation(dir, Vector3.up));
        }

        // ---------------------------------------------------------------------------------------------- swing
        // a[0] number of seats (2), a[1] height of the top bar (2.4). The seats swing along z.
        public static void Swing(PlayMesh m, PlayItem it)
        {
            int seats = Mathf.Max(1, (int)P(it, 0, 2f));
            float H = P(it, 1, 2.4f);
            float half = (seats * 0.95f + 0.4f) * 0.5f;
            foreach (float ex in new[] { -half, half })
            {
                m.Cyl(PlaySlot.Wood, new Vector3(ex, -0.1f, -1.15f), new Vector3(ex, H - 0.02f, -0.04f), 0.07f, 0.07f, 8);
                m.Cyl(PlaySlot.Wood, new Vector3(ex, -0.1f, 1.15f), new Vector3(ex, H - 0.02f, 0.04f), 0.07f, 0.07f, 8);
                m.Beam(PlaySlot.Wood, new Vector3(ex, 0.65f, -0.62f), new Vector3(ex, 0.65f, 0.62f), 0.06f, 0.06f);   // the A's cross bar
            }
            m.Cyl(PlaySlot.Steel, new Vector3(-half - 0.14f, H, 0f), new Vector3(half + 0.14f, H, 0f), 0.065f, 0.065f, 10);
            for (int i = 0; i < seats; i++)
            {
                float x = (i - (seats - 1) * 0.5f) * 0.95f;
                m.Box(PlaySlot.Rubber, new Vector3(x, 0.52f, 0f), new Vector3(0.44f, 0.05f, 0.18f));
                foreach (float cx in new[] { -0.2f, 0.2f })
                    m.Cyl(PlaySlot.Chain, new Vector3(x + cx, H - 0.05f, 0f), new Vector3(x + cx, 0.54f, 0f), 0.01f, 0.01f, 5, false, true);
            }
        }

        // ---------------------------------------------------------------------------------------------- springy
        // a[0] colour (0 yellow, 1 green, 2 red, 3 blue). Spring rider: base plate, coil spring, animal-like seat.
        public static void Springy(PlayMesh m, PlayItem it)
        {
            int body = new[] { PlaySlot.Yellow, PlaySlot.Green, PlaySlot.Red, PlaySlot.Blue }[Mathf.Clamp((int)P(it, 0, 0f), 0, 3)];
            m.Box(PlaySlot.Steel, new Vector3(0, 0.025f, 0), new Vector3(0.5f, 0.05f, 0.5f));
            // coil: 5.5 turns, 12 pieces each (visual); one cylinder stands for it in the collision mesh
            const int turns = 5, per = 12;
            float r = 0.1f, y0 = 0.06f, y1 = 0.46f;
            int total = turns * per;
            for (int i = 0; i < total; i++)
            {
                float t0 = (float)i / total, t1 = (float)(i + 1) / total;
                float a0 = t0 * turns * 2f * Mathf.PI, a1 = t1 * turns * 2f * Mathf.PI;
                var p0 = new Vector3(Mathf.Cos(a0) * r, Mathf.Lerp(y0, y1, t0), Mathf.Sin(a0) * r);
                var p1 = new Vector3(Mathf.Cos(a1) * r, Mathf.Lerp(y0, y1, t1), Mathf.Sin(a1) * r);
                m.Cyl(PlaySlot.Steel, p0, p1, 0.014f, 0.014f, 5, false, false);
            }
            m.ColBox(new Vector3(0, (y0 + y1) * 0.5f, 0), new Vector3(0.22f, y1 - y0, 0.22f));
            // seat and animal
            m.Box(body, new Vector3(0, 0.52f, 0), new Vector3(0.3f, 0.06f, 0.66f));
            m.Box(body, new Vector3(0, 0.62f, -0.3f), new Vector3(0.3f, 0.22f, 0.07f));                  // back rest
            m.Cyl(body, new Vector3(0, 0.62f, 0.26f), new Vector3(0, 0.78f, 0.46f), 0.085f, 0.07f, 8);   // neck and head
            m.Box(body, new Vector3(0, 0.82f, 0.5f), new Vector3(0.12f, 0.1f, 0.14f));                    // muzzle
            m.Box(body, new Vector3(-0.055f, 0.9f, 0.4f), new Vector3(0.04f, 0.1f, 0.04f));               // ears
            m.Box(body, new Vector3(0.055f, 0.9f, 0.4f), new Vector3(0.04f, 0.1f, 0.04f));
            m.Cyl(PlaySlot.Steel, new Vector3(-0.13f, 0.7f, 0.22f), new Vector3(0.13f, 0.7f, 0.22f), 0.013f, 0.013f, 6, true, true);   // handle bar
            foreach (float sx in new[] { -0.17f, 0.17f })
                m.Box(PlaySlot.Rubber, new Vector3(sx, 0.36f, 0.12f), new Vector3(0.05f, 0.025f, 0.14f));                              // foot rests
        }

        // ---------------------------------------------------------------------------------------------- sandpit
        // a[0] width (x, 3.0), a[1] depth (z, 3.0). A frame of timbers with a coping, sand inside.
        public static void Sandpit(PlayMesh m, PlayItem it)
        {
            float w = P(it, 0, 3f), d = P(it, 1, 3f);
            const float hh = 0.32f, th = 0.12f;
            m.Box(PlaySlot.WoodDark, new Vector3(0, hh * 0.5f, -(d * 0.5f - th * 0.5f)), new Vector3(w, hh, th));
            m.Box(PlaySlot.WoodDark, new Vector3(0, hh * 0.5f, d * 0.5f - th * 0.5f), new Vector3(w, hh, th));
            m.Box(PlaySlot.WoodDark, new Vector3(-(w * 0.5f - th * 0.5f), hh * 0.5f, 0), new Vector3(th, hh, d - 2f * th));
            m.Box(PlaySlot.WoodDark, new Vector3(w * 0.5f - th * 0.5f, hh * 0.5f, 0), new Vector3(th, hh, d - 2f * th));
            // coping boards on top, wider than the timbers (a seat for the children)
            m.Box(PlaySlot.Wood, new Vector3(0, hh + 0.02f, -(d * 0.5f - 0.1f)), new Vector3(w, 0.04f, 0.22f), false);
            m.Box(PlaySlot.Wood, new Vector3(0, hh + 0.02f, d * 0.5f - 0.1f), new Vector3(w, 0.04f, 0.22f), false);
            m.Box(PlaySlot.Wood, new Vector3(-(w * 0.5f - 0.1f), hh + 0.02f, 0), new Vector3(0.22f, 0.04f, d - 0.44f), false);
            m.Box(PlaySlot.Wood, new Vector3(w * 0.5f - 0.1f, hh + 0.02f, 0), new Vector3(0.22f, 0.04f, d - 0.44f), false);
            // sand a hand's breadth below the rim
            m.FlatPlane(PlaySlot.Sand, new Vector3(0, hh - 0.09f, 0), w - 2f * th, d - 2f * th, true);
        }

        // ---------------------------------------------------------------------------------------------- seesaw
        // a[0] length of the board (2.4). The board swings around x.
        public static void Seesaw(PlayMesh m, PlayItem it)
        {
            float len = P(it, 0, 2.4f);
            m.Box(PlaySlot.Steel, new Vector3(0, 0.15f, 0), new Vector3(0.1f, 0.3f, 0.5f));
            m.Box(PlaySlot.Steel, new Vector3(-0.3f, 0.02f, 0), new Vector3(0.05f, 0.04f, 0.9f));
            m.Box(PlaySlot.Steel, new Vector3(0.3f, 0.02f, 0), new Vector3(0.05f, 0.04f, 0.9f));
            m.Box(PlaySlot.Wood, new Vector3(0, 0.42f, 0), new Vector3(0.26f, 0.06f, len));
            foreach (float sz in new[] { -len * 0.5f + 0.35f, len * 0.5f - 0.35f })
            {
                m.Cyl(PlaySlot.Steel, new Vector3(-0.12f, 0.45f, sz), new Vector3(0.12f, 0.45f, sz), 0.012f, 0.012f, 6, true, true);
                m.Cyl(PlaySlot.Steel, new Vector3(0f, 0.45f, sz), new Vector3(0f, 0.7f, sz), 0.012f, 0.012f, 6, true, true);
                m.Cyl(PlaySlot.Steel, new Vector3(-0.12f, 0.7f, sz), new Vector3(0.12f, 0.7f, sz), 0.012f, 0.012f, 6, true, true);
            }
        }

        // ---------------------------------------------------------------------------------------------- balance
        // a[0] length (3.0), a[1] height of the beam (0.35). A log on posts, along z.
        public static void Balance(PlayMesh m, PlayItem it)
        {
            float len = P(it, 0, 3f), hgt = P(it, 1, 0.35f);
            m.Cyl(PlaySlot.Wood, new Vector3(0, hgt, -len * 0.5f), new Vector3(0, hgt, len * 0.5f), 0.1f, 0.1f, 10);
            int posts = Mathf.Max(2, Mathf.CeilToInt(len / 1.2f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float z = -len * 0.5f + 0.15f + (len - 0.3f) * i / (posts - 1);
                m.Cyl(PlaySlot.WoodDark, new Vector3(0, -0.1f, z), new Vector3(0, hgt - 0.08f, z), 0.07f, 0.07f, 8);
            }
        }

        // ---------------------------------------------------------------------------------------------- roundabout
        // a[0] radius of the disc (0.9)
        public static void Roundabout(PlayMesh m, PlayItem it)
        {
            float r = P(it, 0, 0.9f);
            m.Cyl(PlaySlot.Steel, new Vector3(0, 0f, 0), new Vector3(0, 0.3f, 0), 0.14f, 0.09f, 10);
            m.Cyl(PlaySlot.Rubber, new Vector3(0, 0.3f, 0), new Vector3(0, 0.34f, 0), r, r, 20);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 0.5f * Mathf.PI + 0.4f;
                var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                var q = new Vector3(-d.z, 0, d.x);
                var c = d * (r * 0.62f);
                m.Cyl(PlaySlot.Steel, c - q * 0.28f + Vector3.up * 0.34f, c - q * 0.28f + Vector3.up * 0.74f, 0.012f, 0.012f, 6, true, true);
                m.Cyl(PlaySlot.Steel, c + q * 0.28f + Vector3.up * 0.34f, c + q * 0.28f + Vector3.up * 0.74f, 0.012f, 0.012f, 6, true, true);
                m.Cyl(PlaySlot.Steel, c - q * 0.28f + Vector3.up * 0.74f, c + q * 0.28f + Vector3.up * 0.74f, 0.012f, 0.012f, 6, true, true);
            }
        }

        // ---------------------------------------------------------------------------------------------- tower
        // a[0] platform height (1.4). A four-post tower with a roof, a ladder at the back and guards.
        public static void Tower(PlayMesh m, PlayItem it)
        {
            float h = P(it, 0, 1.4f);
            const float hw = 0.7f;
            foreach (float sx in new[] { -hw + 0.06f, hw - 0.06f })
                foreach (float sz in new[] { -hw + 0.06f, hw - 0.06f })
                    m.Cyl(PlaySlot.Wood, new Vector3(sx, -0.1f, sz), new Vector3(sx, h + 1.55f, sz), 0.075f, 0.075f, 8);
            m.Box(PlaySlot.Wood, new Vector3(0, h - 0.03f, 0), new Vector3(hw * 2f, 0.05f, hw * 2f));
            Guard(m, new Vector3(-hw + 0.06f, h, -hw + 0.06f), new Vector3(-hw + 0.06f, h, hw - 0.06f));
            Guard(m, new Vector3(hw - 0.06f, h, -hw + 0.06f), new Vector3(hw - 0.06f, h, hw - 0.06f));
            Guard(m, new Vector3(-hw + 0.06f, h, hw - 0.06f), new Vector3(hw - 0.06f, h, hw - 0.06f));
            Guard(m, new Vector3(-hw + 0.06f, h, -hw + 0.06f), new Vector3(-0.25f, h, -hw + 0.06f));
            Guard(m, new Vector3(0.25f, h, -hw + 0.06f), new Vector3(hw - 0.06f, h, -hw + 0.06f));
            // roof: a four-sided pyramid in colour
            m.Cyl(PlaySlot.Red, new Vector3(0, h + 1.5f, 0), new Vector3(0, h + 2.15f, 0), 1.05f, 0.04f, 4, true, true);
            float run = h * 0.3f;
            var top = new Vector3(0f, h, -hw); var foot = new Vector3(0f, 0f, -hw - run);
            foreach (float sx in new[] { -0.25f, 0.25f }) m.Beam(PlaySlot.Wood, foot + new Vector3(sx, 0, 0), top + new Vector3(sx, 0, 0), 0.05f, 0.08f);
            int rungs = Mathf.Max(2, Mathf.FloorToInt(h / 0.25f));
            for (int i = 1; i <= rungs; i++)
            {
                var p = Vector3.Lerp(foot, top, (float)i / (rungs + 0.5f));
                m.Cyl(PlaySlot.Steel, p + new Vector3(-0.25f, 0.02f, 0), p + new Vector3(0.25f, 0.02f, 0), 0.015f, 0.015f, 6, true, true);
            }
        }

        // ---------------------------------------------------------------------------------------------- Kastorbrunnen
        // a[0] width (3.0), a[1] depth (2.4), a[2] height (4.6). The Kastorbrunnen of 1812 (photo kastor_01): a block of dark basalt
        // ashlar with a stepped cap, a shallow basin on its front (+z) at the foot, on two low steps.
        public static void Kastorbrunnen(PlayMesh m, PlayItem it)
        {
            float w = P(it, 0, 3f), d = P(it, 1, 2.4f), h = P(it, 2, 4.6f);
            m.Box(PlaySlot.Stone, new Vector3(0, 0.08f - 0.1f, 0), new Vector3(w + 1.4f, 0.36f, d + 1.4f));
            m.Box(PlaySlot.Stone, new Vector3(0, 0.24f, 0), new Vector3(w + 0.7f, 0.16f, d + 0.7f));
            float bodyH = h - 0.32f - 0.55f;
            m.Box(PlaySlot.Basalt, new Vector3(0, 0.32f + bodyH * 0.5f, 0), new Vector3(w, bodyH, d));
            // courses: thin ledges every 0.7 m, so the block reads as ashlar
            for (float y = 1.0f; y < bodyH; y += 0.7f)
                m.Box(PlaySlot.Basalt, new Vector3(0, 0.32f + y, 0), new Vector3(w + 0.04f, 0.04f, d + 0.04f), false);
            m.Box(PlaySlot.Basalt, new Vector3(0, h - 0.43f, 0), new Vector3(w + 0.25f, 0.25f, d + 0.25f));
            m.Box(PlaySlot.Basalt, new Vector3(0, h - 0.15f, 0), new Vector3(w + 0.1f, 0.3f, d + 0.1f));
            // the basin: a stone dish on the front face, half sunk into the block
            var c = new Vector3(0, 1.0f, d * 0.5f + 0.15f);
            m.Cyl(PlaySlot.Basalt, c + Vector3.down * 0.25f, c + Vector3.up * 0.05f, 0.6f, 0.95f, 16, true, true);
            m.Ring(PlaySlot.Basalt, c + Vector3.up * 0.02f, 0.8f, 0.98f, 0.1f, 16);
        }

        // ---------------------------------------------------------------------------------------------- water play (P1)
        // basin: a[0] radius (3.0). A round stone-lined basin, pebbles inside, a few boulders.
        public static void Basin(PlayMesh m, PlayItem it)
        {
            float r = P(it, 0, 3f);
            m.Ring(PlaySlot.Stone, new Vector3(0, -0.1f, 0), r - 0.3f, r, 0.46f, 28);
            m.Cyl(PlaySlot.Pebble, new Vector3(0, -0.3f, 0), new Vector3(0, 0.05f, 0), r - 0.28f, r - 0.28f, 28, true, true);
            // boulders in the basin (positions fixed by the radius, not random)
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 1.047f + 0.5f, rr = r * (i % 2 == 0 ? 0.35f : 0.62f);
                m.Boulder(PlaySlot.Stone, new Vector3(Mathf.Cos(ang) * rr, 0.04f, Mathf.Sin(ang) * rr), 0.3f + 0.04f * (i % 3), 11 + i);
            }
        }

        // mound: a[0] radius (2.0), a[1] height (0.25). A heaped round bed of sand with a timber edge.
        public static void Mound(PlayMesh m, PlayItem it)
        {
            float r = P(it, 0, 2f), h = P(it, 1, 0.25f);
            m.Dome(PlaySlot.Mound, new Vector3(0, 0.05f, 0), r - 0.08f, h, 24, 4);
            m.Ring(PlaySlot.WoodDark, new Vector3(0, -0.1f, 0), r - 0.14f, r, 0.22f, 24);
        }

        // ringseat: a[0] outer radius (1.7). A ring of timber to sit on, around a small mound.
        public static void RingSeat(PlayMesh m, PlayItem it)
        {
            float r = P(it, 0, 1.7f);
            m.Ring(PlaySlot.Wood, Vector3.zero, r - 0.35f, r, 0.42f, 22);
            m.Dome(PlaySlot.Mound, new Vector3(0, 0.1f, 0), r - 0.36f, 0.14f, 20, 3);
        }

        // log: a[0], a[1] the other end of the log relative to the item (x, z; yaw is 0), a[2] diameter (0.26), a[3] height of its axis (0.3)
        public static void Log(PlayMesh m, PlayItem it)
        {
            float dx = P(it, 0, 3f), dz = P(it, 1, 0f), dia = P(it, 2, 0.26f), hgt = P(it, 3, 0.3f);
            var a = new Vector3(0, hgt, 0); var b = new Vector3(dx, hgt, dz);
            m.Cyl(PlaySlot.Wood, a, b, dia * 0.5f, dia * 0.5f, 10);
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            int posts = Mathf.Max(2, Mathf.CeilToInt(len / 2f) + 1);
            for (int i = 0; i < posts; i++)
            {
                var p = Vector3.Lerp(a, b, (float)i / (posts - 1));
                m.Cyl(PlaySlot.WoodDark, new Vector3(p.x, -0.1f, p.z), new Vector3(p.x, hgt - dia * 0.3f, p.z), 0.06f, 0.06f, 6);
            }
        }

        // stump / post: a short or tall round timber. a[0] height, a[1] radius override.
        public static void Stump(PlayMesh m, PlayItem it, float defHeight, float defRadius)
        {
            float h = P(it, 0, defHeight), r = P(it, 1, defRadius);
            m.Cyl(PlaySlot.Wood, new Vector3(0, -0.12f, 0), new Vector3(0, h, 0), r * 1.06f, r, 9);
        }
    }
}
