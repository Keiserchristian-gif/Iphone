using System;
using System.Collections.Generic;
using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;
using MeshB = FPVSim.EditorTools.Denkmal.MeshB;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The grounds of the Deutsches Eck around the monument, from data/citydata/eck.json (tools/eck/eck_geometrie.py,
    /// measured in the official aerial image DOP20 and terrain model DGM1):
    ///   - the tip's quay wall along its real outline (two straight quays and the round nose): a battered ashlar face from
    ///     the river bed up, light granite coping in single stones with joints, round stone posts every 6 m with an iron
    ///     railing between them, iron ladders in the wall, a wet, dark band of algae at the water line
    ///   - the four round bastions (Rondelle) with stepped bases, drum, dome and bronze masks
    ///   - the lower quays on the Rhine and the Moselle: a flight of steps from the plaza down to a paved promenade
    ///     about 1.4 m above the river, a revetment into the water, mooring bollards
    ///   - the forecourt in front of the monument's stairs in grey setts with a granite border
    ///   - 16 flags of the German states along the Moselle and the national flag at the tip (Fahnenwind waves them),
    ///     lamps along the Rhine, benches and bins (as street furniture, StreetProps)
    /// The street tiles' own quay walls and plaza edges (OSM, about 1 to 2 m off) are cut back where these replace them.
    /// Everything stone and iron has one mesh collider; the poles have capsules.
    /// </summary>
    public static class EckAnlage
    {
        [Serializable] class Lower { public string name; public float y; public bool steps; public float[] top, foot, outer, ledge; public float ledgeY; }
        [Serializable] class EckFile { public float plaza; public float[] edge, nose, moselDir, rheinDir, rondelle; public Lower[] lower; }
        [Serializable] class SubsFile { public string[] subs; }

        public const string RootName = "Deutsches Eck – Anlage";
        public const string FlagsName = "Deutsches Eck – Fahnen";
        const float Water = 0.75f, Bottom = -2.2f, Batter = 0.185f;
        // the coping: 6 cm over the face, 1.66 m into the plaza, 3 cm above it, a face of 25 cm
        const float CopingOut = 0.06f, CopingIn = 1.66f, CopingTop = 0.03f, CopingFace = 0.25f;
        const float PostIn = 1.0f, PostSpacing = 6f;
        // the forecourt in front of the stairs, in the monument's own axes (Denkmal.cs: centre, yaw, the stairs' foot at 24 m)
        static readonly Vector3 MonCentre = new Vector3(-55.5f, 0f, -56f);
        const float MonYaw = 35f, CourtHalf = 26.5f, CourtFrom = 24.15f, CourtTo = 45f, CourtCorner = 7f;

        /// <summary>A station of a path: origin on the ground, the profile's x axis (horizontal), the path's tangent, distance along it, base height.</summary>
        struct St { public Vector3 p, dir, tan; public float s, y; }

        public static void Build(string dir, string gen)
        {
            string path = Path.Combine(dir, "eck.json");
            if (!File.Exists(path)) { Debug.Log("FPV Sim: keine Eck-Daten (tools/eck/eck_geometrie.py)"); return; }
            var d = JsonUtility.FromJson<EckFile>(File.ReadAllText(path));
            Physics.SyncTransforms();

            var quay = new MeshB(); var coping = new MeshB(); var granite = new MeshB(); var sett = new MeshB();
            var algae = new MeshB(); var joint = new MeshB(); var iron = new MeshB(); var stone = new MeshB();
            var bronze = new MeshB(); var court = new MeshB();

            // ---------------- the tip's quay: stations every half metre along the top of the wall
            var edge = Pairs(d.edge);
            var est = Stations(edge, 0.5f, true, d.plaza);
            Smooth(est, 10);
            BuildQuayEdge(est, quay, coping, joint, algae, granite, iron);

            // ---------------- the lower quays
            var lowerPolys = new List<List<Vector2>>();
            var lowerTops = new List<List<Vector2>>();
            foreach (var l in d.lower)
                BuildLower(l, d.plaza, quay, coping, granite, sett, algae, iron, lowerPolys, lowerTops);

            // ---------------- the round bastions
            for (int i = 0; i + 2 < d.rondelle.Length; i += 3)
                Rondell(new Vector3(d.rondelle[i], 0f, d.rondelle[i + 1]), stone, granite, bronze);

            // ---------------- the forecourt in setts
            Forecourt(court, coping);
            bronze.Paint(0, new Vector2(0.78f, 0.3f));      // the bronze ramp's green patina (Denkmal.BronzeMaterial)

            // the street tiles' quays and plaza edges where ours replace them
            ClipStreets(dir, est, lowerPolys, lowerTops);

            // ---------------- one object, one collider
            var parts = new[] { quay, coping, granite, sett, algae, joint, iron, stone, bronze, court };
            var mesh = new Mesh { name = "EckAnlage", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            Denkmal.Combine(mesh, parts);
            AssetDatabase.CreateAsset(mesh, gen + "/EckAnlage.asset");
            var colMesh = new Mesh { name = "EckAnlageKollision", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            Denkmal.Combine(colMesh, new[] { quay, coping, granite, sett, iron, stone, bronze, court });
            AssetDatabase.CreateAsset(colMesh, gen + "/EckAnlageKollision.asset");

            var go = new GameObject(RootName) { isStatic = true };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var noise = StreetImporter.Noise(gen);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                StreetImporter.SurfaceMaterial("quay", gen, noise),
                StreetImporter.SurfaceMaterial("coping", gen, noise),
                StreetImporter.SurfaceMaterial("denkmal_stufen", gen, noise),
                StreetImporter.SurfaceMaterial("sett", gen, noise),
                StreetImporter.SurfaceMaterial("eck_algen", gen, noise),
                LitMaterial(gen, "EckFuge", new Color(0.10f, 0.095f, 0.09f), 0.1f, 0f),
                LitMaterial(gen, "EckEisen", new Color(0.075f, 0.08f, 0.085f), 0.45f, 0.55f),
                StreetImporter.SurfaceMaterial("denkmal", gen, noise),
                BronzeMaterial(gen),
                StreetImporter.SurfaceMaterial("square", gen, noise),
            };
            go.AddComponent<MeshCollider>().sharedMesh = colMesh;

            int flags = Flags(est, d, gen);
            int furniture = Furniture(est);
            Debug.Log($"FPV Sim: Deutsches Eck – Kai {est[est.Count - 1].s:F0} m, {d.lower.Length} untere Kais, {d.rondelle.Length / 3} Rondelle, " +
                      $"{flags} Fahnen, {furniture} Stadtmöbel, {mesh.vertexCount} Ecken, {mesh.triangles.Length / 3} Dreiecke");
        }

        // ------------------------------------------------------------------ paths

        static List<Vector2> Pairs(float[] a)
        {
            var r = new List<Vector2>();
            for (int i = 0; i + 1 < a.Length; i += 2) r.Add(new Vector2(a[i], a[i + 1]));
            return r;
        }

        /// <summary>
        /// Stations every <paramref name="step"/> metres along a polyline. dir points to the right of the path (into the
        /// plaza for the quay's top, which runs from the Moselle round the tip to the Rhine with the plaza on its right).
        /// The base height is the plaza's surface 2.5 m inside (street colliders), else <paramref name="fallback"/>.
        /// </summary>
        static List<St> Stations(List<Vector2> line, float step, bool right, float fallback)
        {
            var cum = new List<float> { 0f };
            for (int i = 1; i < line.Count; i++) cum.Add(cum[i - 1] + (line[i] - line[i - 1]).magnitude);
            float total = cum[cum.Count - 1];
            int n = Mathf.Max(2, Mathf.CeilToInt(total / step) + 1);
            var res = new List<St>(n);
            int seg = 0;
            for (int k = 0; k < n; k++)
            {
                float s = total * k / (n - 1);
                while (seg < line.Count - 2 && cum[seg + 1] < s) seg++;
                float f = Mathf.InverseLerp(cum[seg], cum[seg + 1], s);
                var p = Vector2.Lerp(line[seg], line[seg + 1], f);
                res.Add(new St { p = new Vector3(p.x, 0f, p.y), s = s });
            }
            for (int k = 0; k < n; k++)
            {
                var a = res[Mathf.Max(0, k - 1)].p; var b = res[Mathf.Min(n - 1, k + 1)].p;
                var t = (b - a); t.y = 0f; t.Normalize();
                var st = res[k];
                st.tan = t;
                st.dir = right ? new Vector3(t.z, 0f, -t.x) : new Vector3(-t.z, 0f, t.x);
                var probe = st.p + st.dir * 2.5f;
                st.y = PlazaHeight(probe.x, probe.z, fallback);
                res[k] = st;
            }
            return res;
        }

        static float PlazaHeight(float x, float z, float fallback)
        {
            float best = float.MaxValue, y = fallback;
            foreach (var h in Physics.RaycastAll(new Vector3(x, 60f, z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!GroundProbe.IsStreet(h.collider)) continue;
                if (h.point.y < 3.5f || h.point.y > 6.5f) continue;     // the upper level only
                float sc = Mathf.Abs(h.point.y - fallback);
                if (sc < best) { best = sc; y = h.point.y; }
            }
            return y;
        }

        /// <summary>Moving average of the base heights over ±w stations (the plaza is laid level, the street mesh is not).</summary>
        static void Smooth(List<St> st, int w)
        {
            var y = new float[st.Count];
            for (int k = 0; k < st.Count; k++)
            {
                float sum = 0f; int c = 0;
                for (int j = Mathf.Max(0, k - w); j <= Mathf.Min(st.Count - 1, k + w); j++) { sum += st[j].y; c++; }
                y[k] = sum / c;
            }
            for (int k = 0; k < st.Count; k++) { var s = st[k]; s.y = y[k]; st[k] = s; }
        }

        static St At(List<St> st, float s)
        {
            if (s <= st[0].s) return st[0];
            for (int k = 0; k < st.Count - 1; k++)
                if (st[k + 1].s >= s)
                {
                    float f = Mathf.InverseLerp(st[k].s, st[k + 1].s, s);
                    return new St
                    {
                        p = Vector3.Lerp(st[k].p, st[k + 1].p, f), dir = Vector3.Slerp(st[k].dir, st[k + 1].dir, f).normalized,
                        tan = Vector3.Slerp(st[k].tan, st[k + 1].tan, f).normalized, s = s, y = Mathf.Lerp(st[k].y, st[k + 1].y, f)
                    };
                }
            return st[st.Count - 1];
        }

        /// <summary>The stations from s0 to s1: both ends and the ones between.</summary>
        static List<St> Range(List<St> st, float s0, float s1)
        {
            var r = new List<St> { At(st, s0) };
            foreach (var x in st) if (x.s > s0 + 0.02f && x.s < s1 - 0.02f) r.Add(x);
            r.Add(At(st, s1));
            return r;
        }

        // ------------------------------------------------------------------ geometry

        /// <summary>
        /// A profile swept along stations: points (x along the station's dir, y absolute), one strip per profile segment
        /// with hard edges. The profile runs so that the solid is on its right: its normal is (-dy, dx) in (x, y).
        /// uv: metres along the path and height (upright faces), metres along and across (flat faces).
        /// </summary>
        static void Loft(MeshB m, IList<St> st, Func<St, Vector2[]> prof)
        {
            var P = new Vector2[st.Count][];
            for (int k = 0; k < st.Count; k++) P[k] = prof(st[k]);
            int np = P[0].Length;
            for (int j = 0; j < np - 1; j++)
                for (int k = 0; k < st.Count - 1; k++)
                {
                    Vector3 W(int kk, int jj) => st[kk].p + st[kk].dir * P[kk][jj].x + Vector3.up * P[kk][jj].y;
                    Vector3 N(int kk)
                    {
                        var e = P[kk][j + 1] - P[kk][j];
                        var n2 = new Vector2(-e.y, e.x).normalized;
                        return (st[kk].dir * n2.x + Vector3.up * n2.y).normalized;
                    }
                    Vector3 a = W(k, j), b = W(k + 1, j), c = W(k + 1, j + 1), dd = W(k, j + 1);
                    if ((a - dd).sqrMagnitude < 1e-8f && (b - c).sqrMagnitude < 1e-8f) continue;
                    Vector3 na = N(k), nb = N(k + 1);
                    bool flat = Mathf.Abs(na.y) > 0.7f;
                    Vector2 U(int kk, int jj, Vector3 w) => flat ? new Vector2(st[kk].s, P[kk][jj].x) : new Vector2(st[kk].s, w.y);
                    Quad(m, a, b, c, dd, na, nb, nb, na, U(k, j, a), U(k + 1, j, b), U(k + 1, j + 1, c), U(k, j + 1, dd));
                }
        }

        static void Quad(MeshB m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd,
                         Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int s = m.v.Count;
            m.v.Add(a); m.v.Add(b); m.v.Add(c); m.v.Add(d);
            m.n.Add(na); m.n.Add(nb); m.n.Add(nc); m.n.Add(nd);
            m.uv.Add(ua); m.uv.Add(ub); m.uv.Add(uc); m.uv.Add(ud);
            var nn = na + nb + nc + nd;
            // Unity's front face: Cross(b - a, c - a) points outwards
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) >= 0f) { m.t.Add(s); m.t.Add(s + 1); m.t.Add(s + 2); m.t.Add(s); m.t.Add(s + 2); m.t.Add(s + 3); }
            else { m.t.Add(s); m.t.Add(s + 2); m.t.Add(s + 1); m.t.Add(s); m.t.Add(s + 3); m.t.Add(s + 2); }
        }

        static void Quad(MeshB m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm)
        {
            var r = Vector3.Cross(nrm, Vector3.up).sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, nrm).normalized : Vector3.right;
            Vector2 U(Vector3 p) => Mathf.Abs(nrm.y) > 0.7f ? new Vector2(p.x, p.z) : new Vector2(Vector3.Dot(p, r), p.y);
            Quad(m, a, b, c, d, nrm, nrm, nrm, nrm, U(a), U(b), U(c), U(d));
        }

        /// <summary>The end of a lofted profile: a fan round point <paramref name="apex"/> (the polygon must be star-shaped round it).</summary>
        static void Cap(MeshB m, St st, Vector2[] poly, int apex, bool atStart)
        {
            var nrm = atStart ? -st.tan : st.tan;
            int s0 = m.v.Count;
            foreach (var q in poly)
            {
                var w = st.p + st.dir * q.x + Vector3.up * q.y;
                m.v.Add(w); m.n.Add(nrm); m.uv.Add(new Vector2(q.x, q.y));
            }
            int k = poly.Length;
            for (int i = 1; i < k - 1; i++)
            {
                int a = s0 + apex, b = s0 + (apex + i) % k, c = s0 + (apex + i + 1) % k;
                if (Vector3.Dot(Vector3.Cross(m.v[b] - m.v[a], m.v[c] - m.v[a]), nrm) >= 0f) { m.t.Add(a); m.t.Add(b); m.t.Add(c); }
                else { m.t.Add(a); m.t.Add(c); m.t.Add(b); }
            }
        }

        /// <summary>A body of revolution: profile (radius, height above the base) from the bottom up, closed at the top where its radius is 0.</summary>
        static void Lathe(MeshB m, Vector3 c, IList<Vector2> prof, int seg)
        {
            for (int j = 0; j < prof.Count - 1; j++)
            {
                var e = prof[j + 1] - prof[j];
                if (e.sqrMagnitude < 1e-10f) continue;
                var n2 = new Vector2(e.y, -e.x).normalized;           // going up: outwards; going in over the top: up
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 2f * i / seg, a1 = Mathf.PI * 2f * (i + 1) / seg;
                    var r0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var r1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 P(Vector3 r, Vector2 q) => c + r * q.x + Vector3.up * q.y;
                    Vector3 Nn(Vector3 r) => (r * n2.x + Vector3.up * n2.y).normalized;
                    float rr = Mathf.Max(prof[j].x, prof[j + 1].x, 0.05f);
                    Quad(m, P(r0, prof[j]), P(r1, prof[j]), P(r1, prof[j + 1]), P(r0, prof[j + 1]), Nn(r0), Nn(r1), Nn(r1), Nn(r0),
                         new Vector2(a0 * rr, prof[j].y + c.y), new Vector2(a1 * rr, prof[j].y + c.y),
                         new Vector2(a1 * rr, prof[j + 1].y + c.y), new Vector2(a0 * rr, prof[j + 1].y + c.y));
                }
            }
        }

        /// <summary>A round bar along a polyline (rails), 6 sides.</summary>
        static void Bar(MeshB m, IList<Vector3> pts, float r)
        {
            for (int i = 0; i + 1 < pts.Count; i++) m.Cone(pts[i], pts[i + 1], r, r, 6);
        }

        static float Hash01(int i, int salt)
        {
            uint h = (uint)(i * 73856093) ^ (uint)(salt * 19349663); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        // ------------------------------------------------------------------ the tip's quay

        static void BuildQuayEdge(List<St> est, MeshB quay, MeshB coping, MeshB joint, MeshB algae, MeshB granite, MeshB iron)
        {
            float total = est[est.Count - 1].s;
            // the battered face from the river bed up under the coping (x into the plaza)
            Vector2[] Face(St s)
            {
                float top = s.y + CopingTop - CopingFace;
                return new[] { new Vector2(-Batter * (top - Bottom), Bottom), new Vector2(0f, top) };
            }
            Loft(quay, est, Face);
            // the wet band at the water line: the face's stones, dark and green, a centimetre in front of it
            Loft(algae, est, s =>
            {
                float y0 = Water - 0.45f, y1 = Water + 0.5f + 0.25f * Mathf.PerlinNoise(s.s * 0.13f, 3.1f);
                float top = s.y + CopingTop - CopingFace;
                float X(float y) => -Batter * (top - y) - 0.012f;
                return new[] { new Vector2(X(y0), y0), new Vector2(X(y1), y1) };
            });
            // the mortar bed under the coping (seen in its joints)
            Loft(joint, est, s => new[] { new Vector2(-CopingOut + 0.004f, s.y + CopingTop - 0.004f), new Vector2(CopingIn - 0.004f, s.y + CopingTop - 0.004f) });
            // the coping in single stones 0.9 to 1.5 m long with 8 mm joints, each a little different in height and tilt
            Vector2[] Cop(St s, float lift)
            {
                float y = s.y + CopingTop + lift, f = s.y + CopingTop - CopingFace;
                return new[]
                {
                    new Vector2(-CopingOut, f), new Vector2(-CopingOut, y - 0.012f), new Vector2(-CopingOut + 0.012f, y),
                    new Vector2(CopingIn - 0.02f, y), new Vector2(CopingIn, y - 0.02f), new Vector2(CopingIn, s.y - 0.12f),
                };
            }
            float s0 = 0f; int piece = 0;
            while (s0 < total - 0.05f)
            {
                float len = 0.9f + 0.6f * Hash01(piece, 11);
                float s1 = Mathf.Min(total, s0 + len);
                if (total - s1 < 0.5f) s1 = total;
                float lift = 0.004f * (Hash01(piece, 13) - 0.5f);
                var r = Range(est, s0 + (piece > 0 ? 0.004f : 0f), s1 - (s1 < total ? 0.004f : 0f));
                Loft(coping, r, s => Cop(s, lift));
                var c0 = Cop(r[0], lift); var c1 = Cop(r[r.Count - 1], lift);
                Cap(coping, r[0], Close(c0, r[0].y - 0.12f), 0, true);
                Cap(coping, r[r.Count - 1], Close(c1, r[r.Count - 1].y - 0.12f), 0, false);
                s0 = s1; piece++;
            }

            // round stone posts every 6 m and an iron railing between them (photos deutsches_eck_03; aerial image: the
            // posts' shadows 1 m inside the edge)
            int posts = Mathf.Max(2, Mathf.RoundToInt((total - 3f) / PostSpacing) + 1);
            float first = 1.5f, step = (total - 3f) / (posts - 1);
            var postAt = new List<Vector3>();
            for (int i = 0; i < posts; i++)
            {
                var s = At(est, first + step * i);
                var c = s.p + s.dir * PostIn + Vector3.up * (s.y + CopingTop);
                postAt.Add(c);
                Lathe(granite, c, new[]
                {
                    new Vector2(0.31f, 0f), new Vector2(0.31f, 0.09f), new Vector2(0.28f, 0.12f), new Vector2(0.255f, 0.15f),
                    new Vector2(0.255f, 0.70f), new Vector2(0.285f, 0.72f), new Vector2(0.285f, 0.78f), new Vector2(0.265f, 0.79f),
                    new Vector2(0.255f, 0.84f), new Vector2(0.235f, 0.93f), new Vector2(0.19f, 1.00f), new Vector2(0.12f, 1.04f),
                    new Vector2(0.0f, 1.06f),
                }, 20);
            }
            // the railing follows the edge between the posts: a round handrail at 1 m, a flat middle bar, uprights every 2 m
            for (int i = 0; i + 1 < posts; i++)
            {
                float a = first + step * i + 0.27f, b = first + step * (i + 1) - 0.27f;
                var top = new List<Vector3>(); var mid = new List<Vector3>(); var low = new List<Vector3>();
                int n = Mathf.Max(2, Mathf.CeilToInt((b - a) / 0.8f));
                for (int k = 0; k <= n; k++)
                {
                    var s = At(est, Mathf.Lerp(a, b, (float)k / n));
                    var basePt = s.p + s.dir * PostIn + Vector3.up * (s.y + CopingTop);
                    top.Add(basePt + Vector3.up * 0.98f); mid.Add(basePt + Vector3.up * 0.52f); low.Add(basePt + Vector3.up * 0.10f);
                }
                Bar(iron, top, 0.026f); Bar(iron, mid, 0.014f); Bar(iron, low, 0.014f);
                for (int k = 1; k <= 2; k++)
                {
                    var s = At(est, Mathf.Lerp(first + step * i, first + step * (i + 1), k / 3f));
                    var basePt = s.p + s.dir * PostIn + Vector3.up * (s.y + CopingTop);
                    iron.Box(basePt + Vector3.up * 0.49f, Quaternion.LookRotation(s.tan), new Vector3(0.028f, 0.98f, 0.028f));
                }
            }

            // iron ladders in the face every 35 m, with a grab hoop over the coping
            for (float s = 9f; s < total - 4f; s += 35f)
            {
                var st = At(est, s);
                float topY = st.y + CopingTop - CopingFace;
                var rot = Quaternion.LookRotation(st.tan);
                foreach (float side in new[] { -0.22f, 0.22f })
                {
                    var pts = new List<Vector3>();
                    for (float y = Water - 1.2f; y <= topY + 0.001f; y += (topY - Water + 1.2f) / 6f)
                        pts.Add(st.p + st.tan * side + st.dir * (-Batter * (topY - y) - 0.14f) + Vector3.up * y);
                    Bar(iron, pts, 0.02f);
                    // the hoop: up over the coping and back down into it
                    var h0 = st.p + st.tan * side + st.dir * -0.14f + Vector3.up * topY;
                    var hoop = new List<Vector3> { h0 };
                    for (int k = 0; k <= 6; k++)
                    {
                        float an = Mathf.PI * k / 6f;
                        hoop.Add(st.p + st.tan * side + st.dir * (0.28f - 0.42f * Mathf.Cos(an)) + Vector3.up * (st.y + CopingTop + 0.75f * Mathf.Sin(an) + (k == 6 ? 0f : 0.0f)));
                    }
                    Bar(iron, hoop, 0.02f);
                }
                for (float y = Water - 1.05f; y < topY - 0.1f; y += 0.30f)
                {
                    var c = st.p + st.dir * (-Batter * (topY - y) - 0.14f) + Vector3.up * y;
                    iron.Box(c, rot * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.44f, 0.03f, 0.03f));
                }
            }
        }

        /// <summary>A coping profile closed at the bottom for its end faces.</summary>
        static Vector2[] Close(Vector2[] p, float bottom)
        {
            var r = new List<Vector2>(p);
            r.Add(new Vector2(p[p.Length - 1].x, p[0].y));
            return r.ToArray();
        }

        // ------------------------------------------------------------------ the lower quays

        static void BuildLower(Lower l, float plazaFallback, MeshB quay, MeshB coping, MeshB granite, MeshB sett, MeshB algae, MeshB iron,
                               List<List<Vector2>> polys, List<List<Vector2>> tops)
        {
            var T = Pairs(l.top); var F = Pairs(l.foot); var O = Pairs(l.outer); var L = Pairs(l.ledge);
            int n = Mathf.Min(Mathf.Min(T.Count, F.Count), Mathf.Min(O.Count, L.Count));
            if (n < 3) return;
            // the top line is ragged round the bastions: smooth it over seven sections, keep the others in order
            var Ts = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                var sum = Vector2.zero; int c = 0;
                for (int j = Mathf.Max(0, i - 3); j <= Mathf.Min(n - 1, i + 3); j++) { sum += T[j]; c++; }
                Ts.Add(sum / c);
            }
            var st = new List<St>(); var xs = new List<Vector3>();     // x of foot, ledge, outer along the section
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                var u = (O[i] - Ts[i]).normalized;
                float xf = Vector2.Dot(F[i] - Ts[i], u), xl = Vector2.Dot(L[i] - Ts[i], u), xo = Vector2.Dot(O[i] - Ts[i], u);
                xf = Mathf.Max(xf, 0.4f); xl = Mathf.Max(xl, xf + 0.8f); xo = Mathf.Max(xo, xl + 0.3f);
                if (i > 0) run += (Ts[i] - Ts[i - 1]).magnitude;
                var inner = Ts[i] - u * 1.2f;
                st.Add(new St { p = new Vector3(Ts[i].x, 0f, Ts[i].y), dir = new Vector3(u.x, 0f, u.y), s = run, y = PlazaHeight(inner.x, inner.y, plazaFallback) });
                xs.Add(new Vector3(xf, xl, xo));
            }
            for (int i = 0; i < n; i++)
            {
                var a = st[Mathf.Max(0, i - 1)].p; var b = st[Mathf.Min(n - 1, i + 1)].p;
                var s = st[i]; s.tan = (b - a).normalized; st[i] = s;
            }
            Smooth(st, 4);
            // smooth the foot, ledge and outer distances too (the sections' x differ by the aerial image's pixels)
            var xsm = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                var sum = Vector3.zero; int c = 0;
                for (int j = Mathf.Max(0, i - 2); j <= Mathf.Min(n - 1, i + 2); j++) { sum += xs[j]; c++; }
                xsm.Add(sum / c);
            }
            float y = l.y;
            // one number of steps for the whole flight: about 17 cm, treads at least 30 cm deep
            var fs = new List<float>(); foreach (var x in xsm) fs.Add(x.x);
            fs.Sort();
            float medF = fs[fs.Count / 2], drop = st[n / 2].y - y;
            int steps = Mathf.Clamp(Mathf.RoundToInt(drop / 0.17f), 2, Mathf.Max(2, Mathf.FloorToInt(medF / 0.30f) + 1));
            Vector2[] StepProf(St s, Vector3 x)
            {
                // a granite edge 0.6 m wide on the plaza's level first (it covers the plaza's cut edge), then the steps
                var pts = new List<Vector2> { new Vector2(-0.6f, s.y - 0.06f), new Vector2(-0.6f, s.y + 0.015f), new Vector2(0f, s.y + 0.015f) };
                float rise = (s.y - y) / steps, w = x.x / (steps - 1);
                for (int k = 0; k < steps; k++)
                {
                    pts.Add(new Vector2(k * w, s.y - k * rise));
                    pts.Add(new Vector2(k * w, s.y - (k + 1) * rise));
                }
                return pts.ToArray();
            }
            var idx = new Dictionary<float, int>();
            for (int i = 0; i < n; i++) idx[st[i].s] = i;
            Vector3 Xof(St s) => xsm[idx[s.s]];
            Loft(granite, st, s => StepProf(s, Xof(s)));
            // the promenade in setts, with a granite kerb at its edge
            Loft(sett, st, s => { var x = Xof(s); return new[] { new Vector2(x.x, y), new Vector2(x.y - 0.35f, y) }; });
            Loft(coping, st, s =>
            {
                var x = Xof(s);
                return new[] { new Vector2(x.y - 0.35f, y - 0.01f), new Vector2(x.y - 0.34f, y + 0.02f), new Vector2(x.y - 0.01f, y + 0.02f), new Vector2(x.y, y - 0.01f) };
            });
            // the revetment down into the river
            Loft(quay, st, s => { var x = Xof(s); return new[] { new Vector2(x.y, y - 0.01f), new Vector2(x.z, Water - 0.25f), new Vector2(x.z + 0.9f, Bottom) }; });
            Loft(algae, st, s =>
            {
                var x = Xof(s);
                float X(float yy) => x.y + (x.z - x.y) * (y - yy) / (y - (Water - 0.25f));
                float y0 = Water - 0.2f, y1 = Mathf.Min(y - 0.25f, Water + 0.55f);
                var nrm = new Vector2(y - (Water - 0.25f), x.z - x.y).normalized * 0.012f;
                return new[] { new Vector2(X(y0) + nrm.x, y0 + nrm.y), new Vector2(X(y1) + nrm.x, y1 + nrm.y) };
            });
            // the ends: the steps' and the quay's profile down to the river bed
            foreach (bool start in new[] { true, false })
            {
                var s = st[start ? 0 : n - 1]; var x = xsm[start ? 0 : n - 1];
                var poly = new List<Vector2>(StepProf(s, x));
                poly.Add(new Vector2(x.y, y)); poly.Add(new Vector2(x.z, Water - 0.25f)); poly.Add(new Vector2(x.z + 0.9f, Bottom));
                poly.Add(new Vector2(0f, Bottom));
                Cap(quay, s, poly.ToArray(), poly.Count - 1, start);
            }
            // mooring bollards on the promenade's edge every 22 m
            for (float s = 6f; s < st[n - 1].s - 3f; s += 22f)
            {
                var a = At(st, s); var x = xsm[Mathf.Clamp(Mathf.RoundToInt(s / Mathf.Max(0.01f, st[n - 1].s) * (n - 1)), 0, n - 1)];
                var c = a.p + a.dir * (x.y - 0.6f) + Vector3.up * y;
                Lathe(iron, c, new[]
                {
                    new Vector2(0.20f, 0f), new Vector2(0.20f, 0.05f), new Vector2(0.14f, 0.08f), new Vector2(0.13f, 0.40f),
                    new Vector2(0.19f, 0.44f), new Vector2(0.19f, 0.50f), new Vector2(0.12f, 0.56f), new Vector2(0f, 0.58f),
                }, 14);
            }
            // the zone (for cutting the street tiles' quay) and its top line
            var poly2 = new List<Vector2>(); var top = new List<Vector2>();
            for (int i = 0; i < n; i++) { var u = new Vector2(st[i].dir.x, st[i].dir.z); poly2.Add(Ts[i] - u * 0.6f); top.Add(Ts[i]); }
            for (int i = n - 1; i >= 0; i--) { var u = new Vector2(st[i].dir.x, st[i].dir.z); poly2.Add(Ts[i] + u * (xsm[i].z + 4f)); }
            polys.Add(poly2); tops.Add(top);
            Debug.Log($"FPV Sim: {l.name} – {n} Schnitte, {steps} Stufen zu {(st[n / 2].y - y) / steps * 100f:F0} cm, Promenade {y:F2} m");
        }

        // ------------------------------------------------------------------ round bastions

        /// <summary>
        /// A Rondell: two round steps, a stone drum with a moulded cornice, a shallow dome with a knob, and four bronze
        /// lions' masks on the drum (photo deutsches_eck_03; DGM1: the platform 0.45 m above the paving, the dome's top 3.2 m).
        /// </summary>
        static void Rondell(Vector3 at, MeshB stone, MeshB granite, MeshB bronze)
        {
            float y = PlazaHeight(at.x + 3.5f, at.z + 3.5f, 4.8f);
            float y2 = PlazaHeight(at.x - 3.5f, at.z - 3.5f, y);
            y = Mathf.Min(y, y2);
            var c = new Vector3(at.x, y - 0.3f, at.z);
            Lathe(granite, c, new[] { new Vector2(2.75f, 0f), new Vector2(2.75f, 0.52f), new Vector2(2.50f, 0.52f), new Vector2(2.50f, 0.74f), new Vector2(0f, 0.74f) }, 40);
            Lathe(stone, c + Vector3.up * 0.74f, new[]
            {
                new Vector2(1.62f, 0f), new Vector2(1.62f, 0.22f), new Vector2(1.52f, 0.30f), new Vector2(1.52f, 1.45f),
                new Vector2(1.60f, 1.50f), new Vector2(1.74f, 1.58f), new Vector2(1.74f, 1.72f), new Vector2(1.60f, 1.76f),
                new Vector2(1.50f, 1.82f), new Vector2(1.42f, 2.05f), new Vector2(1.25f, 2.28f), new Vector2(0.98f, 2.46f),
                new Vector2(0.62f, 2.58f), new Vector2(0.20f, 2.63f), new Vector2(0.16f, 2.70f), new Vector2(0.20f, 2.80f),
                new Vector2(0.12f, 2.90f), new Vector2(0f, 2.92f),
            }, 36);
            for (int k = 0; k < 4; k++)
            {
                float an = (45f + 90f * k) * Mathf.Deg2Rad;
                var r = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an));
                var mc = c + Vector3.up * 1.62f + r * 1.55f;
                var q = Quaternion.LookRotation(r);
                bronze.Ellipsoid(mc, q, new Vector3(0.26f, 0.30f, 0.12f), 12, 8);                         // the mane
                bronze.Ellipsoid(mc + r * 0.07f + Vector3.down * 0.03f, q, new Vector3(0.14f, 0.16f, 0.09f), 10, 6); // the face
                bronze.Ellipsoid(mc + r * 0.13f + Vector3.down * 0.08f, q, new Vector3(0.06f, 0.05f, 0.05f), 8, 5);  // the muzzle
                var ring = new List<Vector3>();
                for (int j = 0; j <= 10; j++)
                {
                    float b = Mathf.PI * 2f * j / 10f;
                    ring.Add(mc + r * 0.16f + Vector3.down * (0.24f + 0.09f * (1f - Mathf.Cos(b))) + Vector3.Cross(r, Vector3.up) * 0.09f * Mathf.Sin(b));
                }
                Bar(bronze, ring, 0.015f);                                                                   // the ring in its mouth
            }
        }

        // ------------------------------------------------------------------ forecourt

        static Vector3 Mon(float x, float z) => MonCentre + Quaternion.Euler(0f, MonYaw, 0f) * new Vector3(x, 0f, z);

        /// <summary>The forecourt's outline in the monument's axes: the stairs' foot straight across, the far corners rounded (aerial image).</summary>
        static List<Vector2> CourtOutline(float grow)
        {
            var pts = new List<Vector2>();
            float h = CourtHalf + grow, z0 = CourtFrom - grow, z1 = CourtTo + grow, r = CourtCorner + grow;
            pts.Add(new Vector2(-h, z0)); pts.Add(new Vector2(h, z0));
            for (int i = 0; i <= 8; i++) { float a = Mathf.PI * 0.5f * i / 8f; pts.Add(new Vector2(h - r + r * Mathf.Cos(a), z1 - r + r * Mathf.Sin(a))); }
            for (int i = 0; i <= 8; i++) { float a = Mathf.PI * (0.5f + 0.5f * i / 8f); pts.Add(new Vector2(-h + r + r * Mathf.Cos(a), z1 - r + r * Mathf.Sin(a))); }
            return pts;
        }

        static void Forecourt(MeshB court, MeshB border)
        {
            var outline = CourtOutline(-0.3f);
            const float cell = 1.5f;
            int nx = Mathf.CeilToInt(CourtHalf * 2f / cell), nz = Mathf.CeilToInt((CourtTo - CourtFrom) / cell);
            var grid = new Vector3[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    var q = ClampInto(new Vector2(-CourtHalf + i * cell, CourtFrom + j * cell), outline);
                    var w = Mon(q.x, q.y);
                    grid[i, j] = new Vector3(w.x, PlazaHeight(w.x, w.z, 4.75f) + 0.012f, w.z);
                }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    Vector3 a = grid[i, j], b = grid[i + 1, j], c = grid[i + 1, j + 1], d = grid[i, j + 1];
                    if (Vector3.Cross(b - a, d - a).sqrMagnitude < 1e-6f && Vector3.Cross(c - b, d - b).sqrMagnitude < 1e-6f) continue;
                    Quad(court, a, b, c, d, Vector3.up);
                }
            // granite border round it, 30 cm, flush (2 cm proud)
            var o = CourtOutline(0f);
            var st = new List<St>();
            float run = 0f;
            for (int i = 0; i <= o.Count; i++)
            {
                var p = o[i % o.Count];
                if (i > 0) run += (p - o[(i - 1) % o.Count]).magnitude;
                var w = Mon(p.x, p.y);
                st.Add(new St { p = w, s = run, y = PlazaHeight(w.x, w.z, 4.75f) });
            }
            for (int i = 0; i < st.Count; i++)
            {
                var a = st[(i - 1 + st.Count - 1) % (st.Count - 1)].p; var b = st[(i + 1) % (st.Count - 1)].p;
                var t = (b - a); t.y = 0f; t.Normalize();
                var s = st[i]; s.tan = t; s.dir = new Vector3(-t.z, 0f, t.x);     // the outline runs anticlockwise: dir points inwards
                st[i] = s;
            }
            Loft(border, st, s => new[]
            {
                new Vector2(-0.02f, s.y - 0.06f), new Vector2(-0.02f, s.y + 0.012f), new Vector2(0f, s.y + 0.022f),
                new Vector2(0.30f, s.y + 0.022f), new Vector2(0.32f, s.y + 0.012f), new Vector2(0.32f, s.y - 0.06f),
            });
        }

        /// <summary>The nearest point inside a convex polygon.</summary>
        static Vector2 ClampInto(Vector2 p, List<Vector2> poly)
        {
            if (Inside(p, poly)) return p;
            float best = float.MaxValue; var r = p;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                var q = a + ab * t; float dd = (q - p).sqrMagnitude;
                if (dd < best) { best = dd; r = q; }
            }
            return r;
        }

        static bool Inside(Vector2 p, List<Vector2> poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }

        // ------------------------------------------------------------------ the street tiles

        /// <summary>
        /// Takes the street tiles' quay walls and coping out where the measured quay replaces them, moves their plaza's
        /// edge (OSM, up to 1.7 m beyond the real wall at the nose) back behind the coping and out of the lower quays,
        /// and lays the forecourt's triangles as they were (the setts lie 1 cm above them).
        /// </summary>
        static void ClipStreets(string dir, List<St> est, List<List<Vector2>> lowerPolys, List<List<Vector2>> lowerTops)
        {
            var rootGo = GameObject.Find(GroundProbe.StreetRoot);
            if (rootGo == null) return;
            var subs = JsonUtility.FromJson<SubsFile>(File.ReadAllText(Path.Combine(dir, "streets.json"))).subs;
            int quayI = Array.IndexOf(subs, "quay"), copingI = Array.IndexOf(subs, "coping");
            var edge = new List<Vector2>(); foreach (var s in est) edge.Add(new Vector2(s.p.x, s.p.z));
            int removed = 0, moved = 0;
            var region = new Rect(-160f, -130f, 200f, 200f);

            // signed distance into the plaza from the quay's top (negative: over the water), and whether p is beside it
            float EdgeIn(Vector2 p, out bool beside, out Vector2 dirIn)
            {
                float best = float.MaxValue, sd = 0f; beside = false; dirIn = Vector2.zero;
                for (int i = 0; i + 1 < edge.Count; i++)
                {
                    var a = edge[i]; var ab = edge[i + 1] - a;
                    float t = Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude);
                    float tc = Mathf.Clamp01(t);
                    var q = a + ab * tc; float dd = (p - q).sqrMagnitude;
                    if (dd < best)
                    {
                        best = dd;
                        var inward = new Vector2(ab.y, -ab.x).normalized;
                        sd = Vector2.Dot(p - q, inward);
                        beside = (i > 0 || t >= 0f) && (i + 2 < edge.Count || t <= 1f);
                        dirIn = inward;
                    }
                }
                return sd;
            }
            foreach (Transform t in rootGo.transform)
            {
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                var b = mesh.bounds;
                if (!region.Overlaps(new Rect(b.min.x, b.min.z, b.size.x, b.size.z))) continue;
                var verts = mesh.vertices;
                bool changed = false;
                // the quay and coping triangles
                for (int si = 0; si < mesh.subMeshCount; si++)
                {
                    if (si != quayI && si != copingI) continue;
                    var tris = mesh.GetTriangles(si);
                    var keep = new List<int>(tris.Length);
                    for (int k = 0; k < tris.Length; k += 3)
                    {
                        var c3 = (verts[tris[k]] + verts[tris[k + 1]] + verts[tris[k + 2]]) / 3f;
                        var c = new Vector2(c3.x, c3.z);
                        bool cut = false;
                        if (region.Contains(c))
                        {
                            float sd = EdgeIn(c, out bool beside, out _);
                            if (beside && sd > -9f && sd < 2.2f) cut = true;
                            foreach (var poly in lowerPolys) if (!cut && Inside(c, poly)) cut = true;
                        }
                        if (cut) { removed++; continue; }
                        keep.Add(tris[k]); keep.Add(tris[k + 1]); keep.Add(tris[k + 2]);
                    }
                    if (keep.Count != tris.Length) { mesh.SetTriangles(keep, si); changed = true; }
                }
                // the upper level's vertices beyond the wall or over the lower quays: back behind the coping
                for (int i = 0; i < verts.Length; i++)
                {
                    var p = verts[i];
                    if (p.y < 3.3f) continue;
                    var c = new Vector2(p.x, p.z);
                    if (!region.Contains(c)) continue;
                    float sd = EdgeIn(c, out bool beside, out var dirIn);
                    if (beside && sd < 0.3f && sd > -9f)
                    {
                        c += dirIn * (0.3f - sd); verts[i] = new Vector3(c.x, p.y, c.y); moved++; changed = true; continue;
                    }
                    for (int pi = 0; pi < lowerPolys.Count; pi++)
                    {
                        if (!Inside(c, lowerPolys[pi])) continue;
                        // the nearest point of the top line, then 0.3 m behind it
                        var top = lowerTops[pi];
                        float best = float.MaxValue; Vector2 q = c, back = Vector2.zero;
                        for (int k = 0; k + 1 < top.Count; k++)
                        {
                            var a = top[k]; var ab = top[k + 1] - a;
                            float tt = Mathf.Clamp01(Vector2.Dot(c - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                            var qq = a + ab * tt; float dd = (qq - c).sqrMagnitude;
                            if (dd < best) { best = dd; q = qq; back = (lowerPolys[pi][0] - top[0]).normalized; }
                        }
                        c = q + back * 0.3f; verts[i] = new Vector3(c.x, p.y, c.y); moved++; changed = true;
                        break;
                    }
                }
                if (!changed) continue;
                mesh.vertices = verts;
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                var mc = t.GetComponent<MeshCollider>();
                if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = mesh; }
            }
            Physics.SyncTransforms();
            Debug.Log($"FPV Sim: Deutsches Eck – {removed} Dreiecke der alten Kaimauer entfernt, {moved} Ecken des Platzrands zurückgesetzt");
        }

        // ------------------------------------------------------------------ flags

        // the 16 states in alphabetical order and the Federal Republic (flags as the states fly them; the arms simplified)
        static readonly string[] States =
        {
            "Baden-Württemberg", "Bayern", "Berlin", "Brandenburg", "Bremen", "Hamburg", "Hessen", "Mecklenburg-Vorpommern",
            "Niedersachsen", "Nordrhein-Westfalen", "Rheinland-Pfalz", "Saarland", "Sachsen", "Sachsen-Anhalt", "Schleswig-Holstein",
            "Thüringen", "Bundesrepublik Deutschland",
        };
        const int AtlasCols = 4, CellW = 256, CellH = 154, AtlasSize = 1024;
        const float FlagLen = 2.5f, FlagHgt = 1.5f, PoleH = 10f;

        /// <summary>
        /// Flag poles: the states' flags along the Moselle side of the tip, 2.2 m inside the coping, the national flag on a
        /// taller pole at the tip. The cloth is waved at runtime (Fahnenwind); poles are a static mesh with capsule colliders.
        /// </summary>
        static int Flags(List<St> est, EckFile d, string gen)
        {
            var feet = new List<Vector3>(); var heights = new List<float>();
            var edge = Pairs(d.edge);
            float mosel = (edge[1] - edge[0]).magnitude;
            for (int i = 0; i < 16; i++)
            {
                // from the tip towards the bastion (alphabetical order away from the tip)
                var s = At(est, mosel - 4f - (mosel - 9f) * i / 15f);
                feet.Add(s.p + s.dir * 2.2f + Vector3.up * s.y); heights.Add(PoleH);
            }
            {
                var apex = new Vector2(d.moselDir[0] + d.rheinDir[0], d.moselDir[1] + d.rheinDir[1]).normalized;
                var c = new Vector2(d.nose[0], d.nose[1]) + apex * (d.nose[2] - 3.4f);
                feet.Add(new Vector3(c.x, PlazaHeight(c.x, c.y, d.plaza), c.y)); heights.Add(PoleH + 2f);
            }
            var poles = new MeshB(); var knobs = new MeshB();
            var root = new GameObject(FlagsName);
            var mastGo = new GameObject("Fahnenmasten") { isStatic = true };
            mastGo.transform.SetParent(root.transform, false);
            var anchors = new Vector3[feet.Count]; var cells = new Vector4[feet.Count];
            for (int f = 0; f < feet.Count; f++)
            {
                var foot = feet[f]; float h = heights[f];
                Lathe(poles, foot, new[] { new Vector2(0.16f, 0f), new Vector2(0.16f, 0.08f), new Vector2(0.09f, 0.12f), new Vector2(0.075f, 0.3f), new Vector2(0.045f, h), new Vector2(0f, h) }, 12);
                knobs.Ellipsoid(foot + Vector3.up * (h + 0.07f), Quaternion.identity, Vector3.one * 0.08f, 10, 6);
                var col = mastGo.AddComponent<CapsuleCollider>();
                col.center = foot + Vector3.up * h * 0.5f; col.radius = 0.08f; col.height = h; col.direction = 1;
                anchors[f] = foot + Vector3.up * (h - 0.12f);
                int ci = f % AtlasCols, ri = f / AtlasCols;
                cells[f] = new Vector4((ci * CellW + 1f) / AtlasSize, 1f - (ri * CellH + 1f) / AtlasSize,
                                       ((ci + 1) * CellW - 1f) / AtlasSize, 1f - ((ri + 1) * CellH - 1f) / AtlasSize);
            }
            var pm = new Mesh { name = "Fahnenmasten" };
            Denkmal.Combine(pm, new[] { poles, knobs });
            AssetDatabase.CreateAsset(pm, gen + "/Fahnenmasten.asset");
            mastGo.AddComponent<MeshFilter>().sharedMesh = pm;
            mastGo.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                LitMaterial(gen, "FahnenmastAlu", new Color(0.70f, 0.71f, 0.72f), 0.55f, 0.7f),
                LitMaterial(gen, "FahnenmastKnauf", new Color(0.80f, 0.62f, 0.25f), 0.6f, 0.9f),
            };

            var tex = FlagAtlas();
            AssetDatabase.CreateAsset(tex, gen + "/FahnenAtlas.asset");
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Fahnen", enableInstancing = false };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.18f);
            AssetDatabase.CreateAsset(mat, gen + "/Fahnen.mat");
            var cloth = new GameObject("Fahnentuch");
            cloth.transform.SetParent(root.transform, false);
            cloth.AddComponent<MeshFilter>();
            cloth.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var fw = cloth.AddComponent<Fahnenwind>();
            fw.anchors = anchors; fw.cells = cells; fw.length = FlagLen; fw.height = FlagHgt;
            fw.Rebuild();
            return feet.Count;
        }

        /// <summary>The flags, drawn: stripes as the states fly them, the arms as simple shields and figures.</summary>
        static Texture2D FlagAtlas()
        {
            var px = new Color32[AtlasSize * AtlasSize];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 128, 255);
            Color32 C(float r, float g, float b) => new Color32((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), 255);
            var black = C(0.03f, 0.03f, 0.03f); var red = C(0.80f, 0.06f, 0.08f); var gold = C(1.0f, 0.80f, 0.0f);
            var white = C(0.96f, 0.96f, 0.95f); var blue = C(0.0f, 0.30f, 0.62f); var green = C(0.0f, 0.52f, 0.24f);
            var lblue = C(0.0f, 0.58f, 0.86f); var yellow = C(1.0f, 0.84f, 0.0f); var brred = C(0.86f, 0.0f, 0.0f);
            for (int f = 0; f < States.Length; f++)
            {
                int ci = f % AtlasCols, ri = f / AtlasCols;
                var cell = new FlagCell(px, ci * CellW, ri * CellH);
                switch (f)
                {
                    case 0: cell.Stripes(black, gold); break;
                    case 1: cell.Lozenges(white, lblue); break;
                    case 2:
                        cell.Stripes(new[] { red, white, white, white, red });
                        cell.Bear(0.42f, 0.5f, 0.62f, black, red); break;
                    case 3:
                        cell.Stripes(red, white);
                        cell.Shield(0.5f, 0.5f, 0.2f, 0.58f, white, red);
                        cell.Eagle(0.5f, 0.49f, 0.15f, red, gold); break;
                    case 4: cell.Bremen(red, white); break;
                    case 5:
                        cell.Fill(red);
                        cell.Castle(0.5f, 0.5f, white, red); break;
                    case 6: cell.Stripes(red, white); break;
                    case 7: cell.Stripes(new[] { blue, blue, blue, blue, white, yellow, yellow, white, red, red, red, red }); break;
                    case 8:
                        cell.Stripes(black, brred, gold);
                        cell.Shield(0.5f, 0.5f, 0.2f, 0.56f, brred, brred);
                        cell.Horse(0.5f, 0.5f, 0.15f, white); break;
                    case 9: cell.Stripes(green, white, red); break;
                    case 10:
                        cell.Stripes(black, brred, gold);
                        // the arms in the upper hoist: Trier's cross, Mainz's wheel, the Palatinate's lion under the crown of vine leaves
                        cell.Crown(0.2f, 0.17f, 0.12f, gold);
                        cell.QuarterShield(0.2f, 0.47f, 0.15f, 0.42f, new[] { white, red, black, black }, new[] { 1, 2, 0, 0 }, new[] { red, white, gold, gold });
                        cell.Ellipse(0.2f, 0.6f, 0.06f, 0.08f, gold); cell.Ellipse(0.19f, 0.52f, 0.035f, 0.04f, gold); break;
                    case 11:
                        cell.Stripes(black, brred, gold);
                        // Saarbrücken, Trier, Lorraine, Pfalz-Zweibrücken
                        cell.QuarterShield(0.5f, 0.5f, 0.18f, 0.5f, new[] { blue, white, gold, black }, new[] { 4, 1, 3, 4 }, new[] { white, red, red, gold }); break;
                    case 12: cell.Stripes(white, green); break;
                    case 13:
                        cell.Stripes(black, gold);
                        cell.Shield(0.5f, 0.5f, 0.18f, 0.52f, gold, black);
                        cell.Rect(0.42f, 0.27f, 0.58f, 0.5f, black, 5, gold);
                        cell.Rect(0.43f, 0.52f, 0.57f, 0.7f, white, 0, white);
                        cell.Bear(0.5f, 0.6f, 0.22f, black, white); break;
                    case 14: cell.Stripes(blue, white, red); break;
                    case 15: cell.Stripes(white, red); break;
                    case 16: cell.Stripes(black, brred, gold); break;
                }
            }
            var tex = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, true) { name = "FahnenAtlas", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>Draws into one cell of the atlas; u from the hoist (0) to the fly (1), v from the top (0) down (1).</summary>
        sealed class FlagCell
        {
            readonly Color32[] px; readonly int x0, y0;
            public FlagCell(Color32[] px, int x0, int y0) { this.px = px; this.x0 = x0; this.y0 = y0; }
            void Set(int x, int y, Color32 c)
            {
                if (x < 0 || y < 0 || x >= CellW || y >= CellH) return;
                px[(AtlasSize - 1 - (y0 + y)) * AtlasSize + x0 + x] = c;
            }
            void Each(Func<float, float, Color32?> f)
            {
                for (int y = 0; y < CellH; y++)
                    for (int x = 0; x < CellW; x++)
                    {
                        var c = f((x + 0.5f) / CellW, (y + 0.5f) / CellH);
                        if (c.HasValue) Set(x, y, c.Value);
                    }
            }
            // distances in the cloth are measured in heights (the cell is 5:3)
            const float Aspect = CellW / (float)CellH;
            public void Fill(Color32 c) => Each((u, v) => c);
            public void Stripes(params Color32[] cs) => Each((u, v) => cs[Mathf.Min(cs.Length - 1, (int)(v * cs.Length))]);
            public void Lozenges(Color32 a, Color32 b) => Each((u, v) =>
            {
                float x = u * Aspect * 6.2f, y = v * 6.2f * 0.8f;
                int i = Mathf.FloorToInt(x + y), j = Mathf.FloorToInt(x - y + 100f);
                return ((i + j) & 1) == 0 ? a : b;
            });
            public void Bremen(Color32 r, Color32 w) => Each((u, v) =>
            {
                int row = (int)(v * 8f);
                float sq = (1f / 8f) / Aspect;            // a square as wide as a stripe is high
                if (u < 2f * sq) { int col = (int)(u / sq); return ((row + col) & 1) == 0 ? r : w; }
                return (row & 1) == 0 ? r : w;
            });
            bool InEllipse(float u, float v, float cu, float cv, float ru, float rv)
            {
                float a = (u - cu) * Aspect / ru, b = (v - cv) / rv;
                return a * a + b * b <= 1f;
            }
            public void Ellipse(float cu, float cv, float ru, float rv, Color32 c) => Each((u, v) => InEllipse(u, v, cu, cv, ru, rv) ? c : (Color32?)null);
            public void Rect(float u0, float v0, float u1, float v1, Color32 c, int stripes, Color32 c2) => Each((u, v) =>
            {
                if (u < u0 || u > u1 || v < v0 || v > v1) return null;
                if (stripes > 0 && ((int)((v - v0) / (v1 - v0) * stripes) & 1) == 1) return c2;
                return c;
            });
            bool InShield(float u, float v, float cu, float cv, float w, float h)
            {
                float x = (u - cu) * Aspect / w, y = (v - (cv - h * 0.5f)) / h;   // x in -1..1 (half widths), y 0..1 from the top
                if (y < 0f || y > 1f) return false;
                if (y < 0.55f) return Mathf.Abs(x) <= 1f;
                float k = (y - 0.55f) / 0.45f;
                return Mathf.Abs(x) <= Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
            }
            public void Shield(float cu, float cv, float w, float h, Color32 field, Color32 rim) => Each((u, v) =>
            {
                if (!InShield(u, v, cu, cv, w, h)) return null;
                return InShield(u, v, cu, cv, w * 0.9f, h * 0.92f) ? field : rim;
            });
            /// <summary>A quartered shield: per quarter (top left, top right, bottom left, bottom right) a field and a charge (0 none, 1 cross, 2 wheel, 3 bend, 4 lion).</summary>
            public void QuarterShield(float cu, float cv, float w, float h, Color32[] field, int[] kind, Color32[] charge) => Each((u, v) =>
            {
                if (!InShield(u, v, cu, cv, w, h)) return null;
                int q = (v < cv ? 0 : 2) + (u < cu ? 0 : 1);
                // the quarter's own coordinates, -1..1
                float lu = ((u - cu) * Aspect / w) * 2f + (q % 2 == 0 ? 1f : -1f), lv = ((v - cv) / h) * 4f + (q < 2 ? 1f : -1f);
                switch (kind[q])
                {
                    case 1: if (Mathf.Abs(lu) < 0.18f || Mathf.Abs(lv) < 0.18f) return charge[q]; break;
                    case 2: { float r = Mathf.Sqrt(lu * lu + lv * lv); if ((r > 0.45f && r < 0.62f) || (r < 0.45f && (Mathf.Abs(lu) < 0.06f || Mathf.Abs(lv) < 0.06f))) return charge[q]; break; }
                    case 3: if (Mathf.Abs(lu - lv) < 0.25f) return charge[q]; break;
                    case 4: if (lu * lu * 1.6f + (lv - 0.1f) * (lv - 0.1f) < 0.32f || (lu + 0.15f) * (lu + 0.15f) * 5f + (lv + 0.5f) * (lv + 0.5f) * 5f < 0.3f) return charge[q]; break;
                }
                return field[q];
            });
            public void Crown(float cu, float cv, float w, Color32 c) => Each((u, v) =>
            {
                float x = (u - cu) * Aspect / w, y = (v - cv) / (w * 0.6f);
                if (Mathf.Abs(x) > 1f || y > 0.5f || y < -0.7f) return null;
                if (y > 0.1f) return c;
                float leaf = Mathf.Abs(Mathf.Repeat(x * 2.5f + 0.5f, 1f) - 0.5f);
                return y > -0.7f + leaf * 1.4f ? c : (Color32?)null;
            });
            public void Bear(float cu, float cv, float s, Color32 c, Color32 tongue)
            {
                // rampant, facing the hoist: body, head, snout, legs raised, legs standing
                Ellipse(cu, cv + 0.02f * s / 0.6f, 0.11f * s / 0.6f, 0.21f * s / 0.6f, c);
                Ellipse(cu - 0.02f * s / 0.6f, cv - 0.24f * s / 0.6f, 0.07f * s / 0.6f, 0.07f * s / 0.6f, c);
                Ellipse(cu - 0.06f * s / 0.6f, cv - 0.22f * s / 0.6f, 0.06f * s / 0.6f, 0.035f * s / 0.6f, c);
                Ellipse(cu + 0.0f, cv - 0.31f * s / 0.6f, 0.025f * s / 0.6f, 0.03f * s / 0.6f, c);
                Ellipse(cu - 0.075f * s / 0.6f, cv - 0.06f * s / 0.6f, 0.11f * s / 0.6f, 0.035f * s / 0.6f, c);
                Ellipse(cu - 0.06f * s / 0.6f, cv + 0.06f * s / 0.6f, 0.10f * s / 0.6f, 0.035f * s / 0.6f, c);
                Ellipse(cu - 0.02f * s / 0.6f, cv + 0.25f * s / 0.6f, 0.04f * s / 0.6f, 0.11f * s / 0.6f, c);
                Ellipse(cu + 0.06f * s / 0.6f, cv + 0.24f * s / 0.6f, 0.04f * s / 0.6f, 0.11f * s / 0.6f, c);
                Ellipse(cu - 0.1f * s / 0.6f, cv - 0.205f * s / 0.6f, 0.02f * s / 0.6f, 0.012f * s / 0.6f, tongue);
            }
            public void Eagle(float cu, float cv, float s, Color32 c, Color32 beak)
            {
                Ellipse(cu, cv + 0.02f, 0.05f * s / 0.15f, 0.12f * s / 0.15f, c);
                Ellipse(cu, cv - 0.13f * s / 0.15f, 0.03f * s / 0.15f, 0.045f * s / 0.15f, c);
                Ellipse(cu - 0.025f, cv - 0.13f * s / 0.15f, 0.015f, 0.015f, beak);
                for (int k = 0; k < 4; k++)
                {
                    float off = (0.045f + 0.012f * k) * s / 0.15f;
                    Ellipse(cu - off, cv - 0.02f + 0.04f * k * s / 0.15f, 0.07f * s / 0.15f, 0.022f * s / 0.15f, c);
                    Ellipse(cu + off, cv - 0.02f + 0.04f * k * s / 0.15f, 0.07f * s / 0.15f, 0.022f * s / 0.15f, c);
                }
                Ellipse(cu, cv + 0.15f * s / 0.15f, 0.04f * s / 0.15f, 0.05f * s / 0.15f, c);
            }
            public void Horse(float cu, float cv, float s, Color32 c)
            {
                float k = s / 0.15f;
                Ellipse(cu + 0.01f * k, cv + 0.03f * k, 0.09f * k, 0.07f * k, c);                 // body
                Ellipse(cu - 0.035f * k, cv - 0.06f * k, 0.035f * k, 0.09f * k, c);               // neck, rearing
                Ellipse(cu - 0.06f * k, cv - 0.15f * k, 0.045f * k, 0.03f * k, c);                // head
                Ellipse(cu - 0.06f * k, cv + 0.0f * k, 0.06f * k, 0.018f * k, c);                 // forelegs raised
                Ellipse(cu - 0.075f * k, cv + 0.05f * k, 0.05f * k, 0.016f * k, c);
                Ellipse(cu + 0.02f * k, cv + 0.14f * k, 0.02f * k, 0.08f * k, c);                 // hind legs
                Ellipse(cu + 0.07f * k, cv + 0.13f * k, 0.02f * k, 0.08f * k, c);
                Ellipse(cu + 0.11f * k, cv + 0.0f * k, 0.02f * k, 0.07f * k, c);                  // tail
            }
            public void Castle(float cu, float cv, Color32 c, Color32 back)
            {
                Rect(cu - 0.2f, cv - 0.02f, cu + 0.2f, cv + 0.3f, c, 0, c);           // wall
                Rect(cu - 0.06f, cv - 0.3f, cu + 0.06f, cv + 0.02f, c, 0, c);         // middle tower
                Rect(cu - 0.17f, cv - 0.18f, cu - 0.09f, cv, c, 0, c);                // side towers
                Rect(cu + 0.09f, cv - 0.18f, cu + 0.17f, cv, c, 0, c);
                for (int k = 0; k < 5; k++) Rect(cu - 0.2f + k * 0.09f, cv - 0.06f, cu - 0.17f + k * 0.09f, cv - 0.02f, c, 0, c);  // battlements
                Ellipse(cu, cv - 0.34f, 0.035f, 0.05f, c);                             // its roof
                Ellipse(cu - 0.13f, cv - 0.21f, 0.025f, 0.04f, c); Ellipse(cu + 0.13f, cv - 0.21f, 0.025f, 0.04f, c);
                Rect(cu - 0.04f, cv + 0.12f, cu + 0.04f, cv + 0.3f, back, 0, back);    // the gate
                Ellipse(cu, cv + 0.12f, 0.04f, 0.04f, back);
            }
        }

        // ------------------------------------------------------------------ street furniture

        /// <summary>Lamps along the Rhine side every 12 m, benches and bins between them, as StreetProps with their colliders.</summary>
        static int Furniture(List<St> est)
        {
            var root = GameObject.Find("Stadtmöbel");
            var sp = root != null ? root.GetComponent<StreetProps>() : null;
            if (sp == null) return 0;
            var data = new List<float>(sp.props);
            var cols = new (Vector3 size, Vector3 centre)[StreetProps.KindCount][];
            for (int k = 0; k < cols.Length; k++) cols[k] = StreetProps.Colliders((StreetProps.Kind)k);
            int n = 0;
            void Add(StreetProps.Kind kind, St s, float inward, float yaw)
            {
                var p = s.p + s.dir * inward;
                float y = PlazaHeight(p.x, p.z, s.y);
                data.Add(p.x); data.Add(y); data.Add(p.z); data.Add(yaw); data.Add((int)kind);
                var go = new GameObject(kind.ToString());
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.Euler(0f, yaw, 0f));
                foreach (var (size, centre) in cols[(int)kind]) { var bc = go.AddComponent<BoxCollider>(); bc.size = size; bc.center = centre; }
                go.isStatic = true;
                n++;
            }
            float total = est[est.Count - 1].s;
            // the Rhine quay is the last straight: from the nose's end to the bastion
            float rheinFrom = total;
            for (int k = est.Count - 2; k > 0; k--)
                if (Vector3.Angle(est[k].tan, est[est.Count - 1].tan) > 3f) { rheinFrom = est[k].s; break; }
            int i = 0;
            for (float s = total - 4f; s > rheinFrom + 2f; s -= 12f, i++)
            {
                var st = At(est, s);
                float inYaw = Mathf.Atan2(st.dir.x, st.dir.z) * Mathf.Rad2Deg;      // the lamp's arm over the plaza
                Add(StreetProps.Kind.LampMast, st, 2.1f, inYaw);
                if (i % 2 == 1)
                {
                    var sb = At(est, s + 6f);
                    Add(StreetProps.Kind.Bench, sb, 3.0f, inYaw + 180f);
                    Add(StreetProps.Kind.Bin, At(est, s + 7.6f), 2.6f, inYaw + 180f);
                }
            }
            sp.props = data.ToArray();
            return n;
        }

        // ------------------------------------------------------------------ materials

        static Material LitMaterial(string gen, string name, Color c, float smooth, float metal)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            AssetDatabase.CreateAsset(m, $"{gen}/{name}.mat");
            return m;
        }

        static Material BronzeMaterial(string gen)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(gen + "/Bronze.mat");
            return m != null ? m : LitMaterial(gen, "EckBronze", new Color(0.24f, 0.36f, 0.30f), 0.35f, 0.3f);
        }
    }
}
