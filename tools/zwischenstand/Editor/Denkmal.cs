using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The Kaiser-Wilhelm-Denkmal at the Deutsches Eck, built from simple shapes. Position, heights and orientation come
    /// from the official surface model (DOM1) and the aerial image (DOP20, both LVermGeo RP); the terrain (DGM1) lacks it:
    ///   - terrace at 12 m and the stairs down to the plaza at 5 m (heights relative to 60 m a.s.l.). The elevation model
    ///     has both, but as terrain they were a heap with the aerial image smeared over it. The pipeline levels the ground
    ///     under them (streets.py, flatten_denkmal: same centre, yaw and arc as here), and BuildTerrace() builds them in stone
    ///   - statue centre (-55.5, -56), top of the statue 39.7 m, pedestal top about 25 m; the hall under it stands on a great
    ///     block about 27 m wide with rounded front corners (the photos; the surface model shows it as a round platform
    ///     of about 13.4 m radius), its axis points north-east towards the forecourt and the tip (about 35 deg)
    ///   - the terrace ends to the south-west in a half-round retaining wall: centre (-59, -58), radius 33 m,
    ///     from 128 to 290 deg, top about 16.5 m
    /// The stone is granite ashlar, the statue is bronze with a green patina (DenkmalFigur.cs: a lofted horse, rider and genius).
    /// One mesh collider for the stone, rough boxes for the bronze group.
    /// </summary>
    public static class Denkmal
    {
        static readonly Vector3 Centre = new Vector3(-55.5f, 0f, -56f);
        const float Yaw = 35f;              // the horse looks towards the forecourt and the Eck
        const float Terrace = 12f;
        const float PedestalTop = 25f;
        static readonly Vector3 ArcCentre = new Vector3(-59f, 0f, -58f);
        const float ArcR = 33f, ArcFrom = 128f, ArcTo = 290f;
        // the front, in the monument's own axes (x across, z along its axis towards the forecourt):
        // the terrace ends at TerraceFront; from there two flights beside the round bastion go down to a landing,
        // and one flight over the whole width from the landing to the plaza
        const float TerraceFront = 7.5f, LandingFront = 20.4f, StairFoot = 24f, StairHalf = 26.5f;
        const float Landing = 6.6f, Plaza = 4.75f, Deep = 3.0f;
        // the slab under the group: 9.8 m across (the genius's wing reaches 5 m from the horse's axis), 13 m along; the group
        // stands on it a little off the monument's axis (the horse right of it, the genius left, photo deutsches_eck_00)
        const float SlabW = 9.8f, SlabL = 13.0f, SlabH = 0.84f, StatueTop = 39.7f - (PedestalTop + SlabH);
        static readonly Vector2 FigShift = new Vector2(0.76f, -0.25f);
        static Vector3 figOrigin; static float figScale;
        static MeshB figLod0, figLod1;
        const float FineDetail = 1.6f, CoarseDetail = 0.5f;

        /// <summary>True where a tree trunk would stand inside the monument (the importer leaves those trees out).</summary>
        public static bool Covers(float x, float z)
        {
            float dc = new Vector2(x - Centre.x, z - Centre.z).magnitude;
            if (dc < 14f) return true;
            float da = new Vector2(x - ArcCentre.x, z - ArcCentre.z).magnitude;
            if (da < ArcR + 2f) return true;                                    // the terrace
            var l = Quaternion.Euler(0f, -Yaw, 0f) * new Vector3(x - Centre.x, 0f, z - Centre.z);
            if (Mathf.Abs(l.x) < StairHalf + 0.8f && l.z > -6f && l.z < StairFoot + 0.8f) return true;   // the stairs in front
            float ang = Mathf.Repeat(Mathf.Atan2(x - ArcCentre.x, z - ArcCentre.z) * Mathf.Rad2Deg, 360f);
            return Mathf.Abs(da - ArcR) < 2.5f && ang > ArcFrom - 3f && ang < ArcTo + 3f;
        }

        public static void Build(string folder)
        {
            // stone = dark ashlar (walls, bastion, pedestal), steps = lighter granite slabs (stairs, terrace floor, the
            // slab under the statue), bronze = the statue
            // dark = the inside of the hall, which is dark in every photo: lit from the ground, its ceiling was lighter than the front
            var stone = new MeshB(); var steps = new MeshB(); var dark = new MeshB();
            var rot = Quaternion.Euler(0f, Yaw, 0f);
            var basePos = new Vector3(Centre.x, 0f, Centre.z);
            Vector3 L(float x, float y, float z) => basePos + rot * new Vector3(x, 0f, z) + Vector3.up * y;

            // ---------------- the great block between the two flights of stairs (photos deutsches_eck_02, _04): a
            // rectangle with rounded front corners, as wide as two halls, standing on the landing and reaching into the
            // ground. A plinth, a battered wall of ashlar, a projecting cornice; on its front the relief of an eagle.
            const float BlockHalf = 13.4f, BlockTop = 14.6f, WallFoot = 7.8f, WallTop = 13.6f, Batter = 0.5f;
            List<Vector2> Outline(float g)
            {
                float hw = BlockHalf + g, fz = BlockHalf + g, rad = 3.4f + g;
                var pts = new List<Vector2>();
                void Add(float x, float z) { var w = L(x, 0f, z); pts.Add(new Vector2(w.x, w.z)); }
                Add(-hw, -BlockHalf);
                for (int i = 0; i <= 12; i++) { float an = Mathf.PI * (1f - i / 24f); Add(-hw + rad + Mathf.Cos(an) * rad, fz - rad + Mathf.Sin(an) * rad); }
                for (int i = 0; i <= 12; i++) { float an = Mathf.PI * (0.5f - i / 24f); Add(hw - rad + Mathf.Cos(an) * rad, fz - rad + Mathf.Sin(an) * rad); }
                Add(hw, -BlockHalf);
                return pts;
            }
            Loft(stone, Outline(Batter + 0.3f), Outline(Batter + 0.3f), Deep, Landing + 0.9f);       // plinth
            Loft(stone, Outline(Batter + 0.3f), Outline(Batter), Landing + 0.9f, WallFoot);          // its chamfer
            // the battered wall in courses of rough ashlar (photos dk_08, deutsches_eck_00): every course a little proud of its joint, with
            // a bevel above and below, so that the joints throw shadows; the courses differ in height and in how far they stand out
            {
                float G(float y) => Batter * (WallTop - y) / (WallTop - WallFoot);
                float y0 = WallFoot; int ci = 0;
                while (y0 < WallTop - 0.05f)
                {
                    float h = Mathf.Min(WallTop - y0, 0.62f + 0.34f * Hash01(ci, 3)), y1 = y0 + h;
                    float out0 = 0.01f + 0.03f * Hash01(ci, 7);           // how far this course stands out
                    float bev = Mathf.Min(0.05f, h * 0.15f);
                    Loft(stone, Outline(G(y0) - 0.04f), Outline(G(y0 + bev) + out0), y0, y0 + bev);
                    Loft(stone, Outline(G(y0 + bev) + out0), Outline(G(y1 - bev) + out0), y0 + bev, y1 - bev);
                    Loft(stone, Outline(G(y1 - bev) + out0), Outline(G(y1) - 0.04f), y1 - bev, y1);
                    y0 = y1; ci++;
                }
            }
            Loft(stone, Outline(0f), Outline(0.4f), WallTop, WallTop + 0.25f);                       // cornice: a cove ...
            Loft(stone, Outline(0.4f), Outline(0.4f), WallTop + 0.25f, WallTop + 0.6f);              // ... and a fascia
            stone.Prism(Outline(0.4f), WallTop + 0.58f, WallTop + 0.6f);
            Loft(stone, Outline(-0.15f), Outline(-0.15f), WallTop + 0.6f, BlockTop);                 // blocking course
            stone.Prism(Outline(-0.15f), BlockTop - 0.02f, BlockTop);
            Loft(stone, Outline(-1.3f), Outline(-1.3f), BlockTop, 15.4f);
            stone.Prism(Outline(-1.3f), 15.38f, 15.4f);
            // the eagle with spread wings, in high relief on the front (in stone, as the block)
            {
                float Front(float y) => BlockHalf + Batter * Mathf.InverseLerp(WallTop, WallFoot, y) - 0.06f;
                void Piece(float x, float y, Vector3 r, float turn) => stone.Ellipsoid(L(x, y, Front(y)), rot * Quaternion.Euler(0f, 0f, turn), r, 16, 10);
                Piece(0f, 10.35f, new Vector3(0.80f, 1.35f, 0.34f), 0f);                   // body
                Piece(0.05f, 11.85f, new Vector3(0.40f, 0.50f, 0.30f), 0f);                // head
                Piece(0.48f, 11.80f, new Vector3(0.30f, 0.13f, 0.20f), -20f);              // beak
                foreach (float sd in new[] { -1f, 1f })
                {
                    for (int k = 0; k < 8; k++)                                            // wing feathers, fanned out nearly flat (photo dk_09)
                    {
                        float ang = Mathf.Lerp(9f, -26f, k / 7f) * Mathf.Deg2Rad, len = Mathf.Lerp(6.4f, 3.0f, k / 7f);
                        float cx = sd * (0.7f + Mathf.Cos(ang) * len * 0.5f), cy = 10.9f - 0.2f * k + Mathf.Sin(ang) * len * 0.5f;
                        Piece(cx, cy, new Vector3(len * 0.5f, 0.24f, 0.2f), sd * ang * Mathf.Rad2Deg);
                    }
                    for (int sn = 0; sn < 2; sn++)                                         // the serpents coiling out from under the eagle
                    {
                        Vector3 prev = Vector3.zero;
                        for (int q = 0; q <= 9; q++)
                        {
                            float tq = q / 9f, xq = sd * (0.9f + tq * (3.4f + sn * 1.6f));
                            float yq = 8.6f - sn * 0.7f + 0.35f * Mathf.Sin(tq * 9f + sn * 2f) - 0.5f * tq;
                            var pt = L(xq, yq, Front(yq) - 0.02f);
                            if (q > 0) stone.Capsule(prev, pt, 0.16f * (1.1f - tq * 0.6f), 0.16f * (1.1f - (tq + 0.11f) * 0.6f));
                            prev = pt;
                        }
                    }
                    Piece(sd * 0.55f, 8.75f, new Vector3(0.16f, 0.55f, 0.18f), sd * 18f);  // legs
                    Piece(sd * 0.42f, 8.9f, new Vector3(0.22f, 0.75f, 0.20f), sd * -14f);  // tail feathers
                }
                Piece(0f, 8.85f, new Vector3(0.24f, 0.85f, 0.22f), 0f);
            }

            // the carved inscription across the top of the wall (photo dk_09): a raised border and block letters of different widths
            {
                float Fr(float y) => BlockHalf + Batter * Mathf.InverseLerp(WallTop, WallFoot, y) + 0.02f;
                float yb = WallTop - 1.45f;
                stone.Box(L(0f, yb + 0.72f, Fr(yb)), rot, new Vector3(19.6f, 0.12f, 0.12f));
                stone.Box(L(0f, yb - 0.72f, Fr(yb)), rot, new Vector3(19.6f, 0.12f, 0.12f));
                float xl = -9.2f;
                for (int q = 0; xl < 8.6f; q++)
                {
                    float wq = 0.55f + 0.45f * Hash01(q, 41);
                    if (Hash01(q, 5) > 0.17f) stone.Box(L(xl + wq * 0.5f, yb, Fr(yb)), rot, new Vector3(wq, 0.95f, 0.07f));
                    xl += wq + 0.28f + 0.3f * Hash01(q, 9) * (Hash01(q, 17) > 0.8f ? 3f : 1f);
                }
            }

            // ---------------- three steps of ashlar on the bastion (photos deutsches_eck_00, _04)
            const float Wh = 13.4f, Lh = 16.0f;   // the hall, across and along the horse
            float[] grow = { 3.4f, 2.4f, 1.2f };
            for (int k = 0; k < 3; k++)
            {
                float top = 16.0f + 0.6f * k;
                stone.Box(L(0f, (15.0f + top) * 0.5f, 0f), rot, new Vector3(Wh + grow[k], top - 15.0f, Lh + grow[k] - (k == 0 ? 0.5f : 0.2f)));
            }

            // ---------------- the hall under the statue: massive corner piers, two pillars between them on every side,
            // open in between (one looks through it), a core in the middle
            const float floor = 17.2f, eaves = 21.2f, pier = 3.0f;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    stone.Box(L(sx * (Wh - pier) * 0.5f, (floor + eaves) * 0.5f, sz * (Lh - pier) * 0.5f), rot, new Vector3(pier, eaves - floor, pier));
            float pw = (Wh - 2f * pier) / 5f, pl = (Lh - 2f * pier) / 5f;    // three openings and two pillars of the same width
            foreach (float s in new[] { -1f, 1f })
                foreach (float e in new[] { -1f, 1f })
                {
                    stone.Box(L(e * pw, (floor + eaves) * 0.5f, s * (Lh * 0.5f - 0.65f)), rot, new Vector3(pw, eaves - floor, 1.3f));
                    stone.Box(L(s * (Wh * 0.5f - 0.65f), (floor + eaves) * 0.5f, e * pl), rot, new Vector3(1.3f, eaves - floor, pl));
                }
            // heraldic shields on the corner piers, a crest above each (photos dk_00 and deutsches_eck_00: shields of the German states, lions' heads)
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    float px = sx * (Wh - pier) * 0.5f, pz = sz * (Lh - pier) * 0.5f;
                    stone.Box(L(px, 18.9f, sz * (Lh * 0.5f + 0.05f)), rot, new Vector3(1.9f, 2.5f, 0.12f));
                    stone.Box(L(sx * (Wh * 0.5f + 0.05f), 18.9f, pz), rot, new Vector3(0.12f, 2.5f, 1.9f));
                    stone.Box(L(px, 18.9f, sz * (Lh * 0.5f + 0.12f)), rot, new Vector3(1.4f, 1.9f, 0.1f));
                    stone.Box(L(sx * (Wh * 0.5f + 0.12f), 18.9f, pz), rot, new Vector3(0.1f, 1.9f, 1.4f));
                    stone.Ellipsoid(L(px, 20.45f, sz * (Lh * 0.5f + 0.05f)), rot, new Vector3(0.55f, 0.5f, 0.28f), 14, 8);
                    stone.Ellipsoid(L(sx * (Wh * 0.5f + 0.05f), 20.45f, pz), rot, new Vector3(0.28f, 0.5f, 0.55f), 14, 8);
                }
            dark.Box(L(0f, (floor + eaves) * 0.5f, 0f), rot, new Vector3(3.6f, eaves - floor, 5.0f));
            dark.Box(L(0f, eaves - 0.04f, 0f), rot, new Vector3(Wh - 0.3f, 0.08f, Lh - 0.3f));     // the ceiling
            dark.Box(L(0f, floor + 0.03f, 0f), rot, new Vector3(Wh - 2.8f, 0.06f, Lh - 2.8f));     // the floor inside the pillars
            // frieze, cornice in two courses
            stone.Box(L(0f, 21.85f, 0f), rot, new Vector3(Wh, 1.3f, Lh));
            stone.Box(L(0f, 22.675f, 0f), rot, new Vector3(Wh + 0.7f, 0.35f, Lh + 0.7f));
            stone.Box(L(0f, 23.025f, 0f), rot, new Vector3(Wh + 1.4f, 0.35f, Lh + 1.4f));
            // attic with three small slots on every side
            float Wa = Wh - 0.6f, La = Lh - 0.6f;
            stone.Box(L(0f, 23.55f, 0f), rot, new Vector3(Wa - 1.0f, 0.7f, La - 1.0f));
            stone.Box(L(0f, 23.275f, 0f), rot, new Vector3(Wa, 0.15f, La));
            stone.Box(L(0f, 23.8f, 0f), rot, new Vector3(Wa, 0.2f, La));
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side % 2 == 0;
                float half = (alongX ? Wa : La) * 0.5f, off = (alongX ? La : Wa) * 0.5f - 0.25f, sgn = side < 2 ? 1f : -1f;
                float[] cuts = { -half, -2.55f, -1.85f, -0.35f, 0.35f, 1.85f, 2.55f, half };
                for (int k = 0; k < 8; k += 2)
                {
                    float mid = (cuts[k] + cuts[k + 1]) * 0.5f, len = cuts[k + 1] - cuts[k];
                    if (alongX) stone.Box(L(mid, 23.525f, sgn * off), rot, new Vector3(len, 0.35f, 0.5f));
                    else stone.Box(L(sgn * off, 23.525f, mid), rot, new Vector3(0.5f, 0.35f, len));
                }
            }
            // stepped roof up to the slab under the statue
            for (int k = 0; k < 4; k++)
            {
                float f = k / 3f;
                stone.Box(L(0f, 23.9f + 0.275f * (k + 0.5f), 0f), rot,
                          new Vector3(Mathf.Lerp(Wa - 0.8f, SlabW, f), 0.275f, Mathf.Lerp(La - 0.8f, SlabL, f)));
            }

            // ---------------- equestrian statue (bronze): the lofted group of DenkmalFigur.cs on a light stone slab as wide as the
            // top step (photo deutsches_eck_00: horse, emperor and genius stand on one slab). The group is scaled so its highest
            // point, the tip of the plume, reaches the surface model's 39.7 m.
            steps.Box(basePos + Vector3.up * (PedestalTop + SlabH * 0.5f), rot, new Vector3(SlabW, SlabH, SlabL - 0.1f));
            // two levels of detail: the fine group (about 85 000 triangles) and a coarse one for far away (about 20 000)
            var figFine = DenkmalFigur.Build(FineDetail);
            float figTop = 0f;
            foreach (var p in figFine.V) figTop = Mathf.Max(figTop, p.y);
            float fs = StatueTop / figTop;
            figOrigin = basePos + Vector3.up * (PedestalTop + SlabH) + rot * new Vector3(FigShift.x, 0f, FigShift.y);
            figScale = fs;
            figLod0 = new MeshB(); figLod1 = new MeshB();
            void Place(FigMesh f, MeshB into)
            {
                for (int i = 0; i < f.V.Count; i++)
                {
                    into.v.Add(figOrigin + rot * (f.V[i] * fs));
                    into.n.Add((rot * f.N[i]).normalized);
                    into.uv.Add(new Vector2(f.UV[i].x, 0.25f + 0.5f * f.UV[i].y));       // u = patina, v = the ramp's plain or worn row
                }
                into.t.AddRange(f.T);
            }
            Place(figFine, figLod0);
            Place(DenkmalFigur.Build(CoarseDetail), figLod1);
            DenkmalFigur.Detail = 1f;

            // ---------------- the pillared hall in a half-round to the south-west, on the terrace's retaining wall
            TerraceWall(stone);
            // ---------------- the terrace itself and the stairs down to the plaza
            BuildTerrace(steps, basePos, rot);

            var parts = new[] { stone, steps, dark };
            var mesh = new Mesh { name = "Denkmal", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            Combine(mesh, parts);
            AssetDatabase.CreateAsset(mesh, folder + "/DenkmalMesh.asset");
            // the collision mesh: the stone only; the bronze group gets a few boxes and a capsule (rough is enough)
            var colMesh = new Mesh { name = "DenkmalKollision", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            Combine(colMesh, new[] { stone, steps, dark });
            AssetDatabase.CreateAsset(colMesh, folder + "/DenkmalKollision.asset");

            var go = new GameObject("Deutsches Eck – Kaiser-Wilhelm-Denkmal");
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var noise = StreetImporter.Noise(folder);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                StreetImporter.SurfaceMaterial("denkmal", folder, noise),
                StreetImporter.SurfaceMaterial("denkmal_stufen", folder, noise),
                DarkMaterial(folder)
            };
            FigureObject(go.transform, folder);
            go.AddComponent<MeshCollider>().sharedMesh = colMesh;
            FigureColliders(go.transform, rot);
            Debug.Log($"FPV Sim: Denkmal am Deutschen Eck – {mesh.vertexCount} Ecken, {mesh.triangles.Length / 3} Dreiecke (Bronzegruppe {figLod0.t.Count / 3} und {figLod1.t.Count / 3} als Stufe 2, Maßstab {fs:F3})");

            Flags(folder);
        }

        /// <summary>
        /// A wall between two outlines of the same number of points (world x/z), the lower at y0 and the upper at y1:
        /// battered where the upper one is smaller. Smooth round the outlines' corners; uv are metres along and up.
        /// </summary>
        static void Loft(MeshB m, IList<Vector2> lower, IList<Vector2> upper, float y0, float y1)
        {
            int k = lower.Count;
            var mid = Vector2.zero;
            foreach (var p in lower) mid += p / k;
            Vector2 EdgeNormal(int i)
            {
                Vector2 a = lower[(i + k) % k], b = lower[(i + 1) % k];
                var d = (b - a).normalized; var nr = new Vector2(d.y, -d.x);
                return Vector2.Dot(nr, a - mid) < 0f ? -nr : nr;
            }
            float run = 0f;
            for (int i = 0; i < k; i++)
            {
                int j = (i + 1) % k;
                float len = (lower[j] - lower[i]).magnitude;
                if (len < 1e-3f) continue;
                int s0 = m.v.Count;
                foreach (int c in new[] { i, j })
                {
                    // the corner's normal: between its two walls, unless they meet at a sharp angle
                    Vector2 e0 = EdgeNormal(c - 1), e1 = EdgeNormal(c), own = EdgeNormal(i);
                    var flat = Vector2.Dot(e0, e1) > 0.8f ? (e0 + e1).normalized : own;
                    float lean = Vector2.Dot(lower[c] - upper[c], flat) / Mathf.Max(0.01f, y1 - y0);
                    var nn = new Vector3(flat.x, lean, flat.y).normalized;
                    float slant = Mathf.Sqrt((upper[c] - lower[c]).sqrMagnitude + (y1 - y0) * (y1 - y0));
                    float u = c == i ? run : run + len;
                    m.v.Add(new Vector3(lower[c].x, y0, lower[c].y)); m.n.Add(nn); m.uv.Add(new Vector2(u, y0));
                    m.v.Add(new Vector3(upper[c].x, y1, upper[c].y)); m.n.Add(nn); m.uv.Add(new Vector2(u, y0 + slant));
                }
                var face = EdgeNormal(i);
                var cr = Vector3.Cross(m.v[s0 + 2] - m.v[s0], m.v[s0 + 1] - m.v[s0]);
                if (Vector3.Dot(cr, new Vector3(face.x, 0f, face.y)) > 0f) { m.t.Add(s0); m.t.Add(s0 + 2); m.t.Add(s0 + 1); m.t.Add(s0 + 1); m.t.Add(s0 + 2); m.t.Add(s0 + 3); }
                else { m.t.Add(s0); m.t.Add(s0 + 1); m.t.Add(s0 + 2); m.t.Add(s0 + 1); m.t.Add(s0 + 3); m.t.Add(s0 + 2); }
                run += len;
            }
        }

        static float Hash01(int i, int salt)
        {
            uint h = (uint)(i * 73856093) ^ (uint)(salt * 19349663); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        static void Combine(Mesh mesh, IList<MeshB> parts)
        {
            var verts = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>();
            var tris = new List<List<int>>();
            foreach (var p in parts)
            {
                int b = verts.Count;
                verts.AddRange(p.v); nrm.AddRange(p.n); uv.AddRange(p.uv);
                var t = new List<int>(p.t.Count);
                foreach (int i in p.t) t.Add(i + b);
                tris.Add(t);
            }
            mesh.SetVertices(verts); mesh.SetNormals(nrm); mesh.SetUVs(0, uv);
            mesh.subMeshCount = parts.Count;
            for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }

        // ------------------------------------------------------------------ flags

        // plain colours of a flag's stripes, top to bottom (indices into Palette); no arms, no lettering
        static readonly Color[] Palette =
        {
            new Color(0.03f, 0.03f, 0.03f), new Color(0.72f, 0.05f, 0.05f), new Color(0.95f, 0.72f, 0.05f), new Color(0.90f, 0.90f, 0.88f),
            new Color(0.05f, 0.22f, 0.60f), new Color(0.05f, 0.42f, 0.16f), new Color(0.80f, 0.81f, 0.82f), new Color(0.35f, 0.36f, 0.38f)
        };
        static readonly int[][] Stripes =
        {
            new[] { 0, 1, 2 }, new[] { 0, 2 }, new[] { 3, 4 }, new[] { 1, 3, 1 }, new[] { 1, 3 }, new[] { 3, 1 },
            new[] { 4, 3, 1 }, new[] { 5, 3, 1 }, new[] { 3, 5 }, new[] { 2, 0 }, new[] { 4, 2, 1 }, new[] { 0, 1, 2 }
        };

        /// <summary>
        /// The rows of flag poles along both edges of the forecourt and one at the tip (aerial image: a pole about
        /// every 7 m, on the light ground a few metres inside the quay's edge; photo deutsches_eck_01). Poles of 11 m, cloth 3 x 1.8 m in the wind.
        /// </summary>
        static void Flags(string folder)
        {
            var m = new MeshB();
            var feet = new List<Vector3>();
            for (int i = 0; i < 8; i++) feet.Add(Vector3.Lerp(new Vector3(2.0f, 0f, -13f), new Vector3(15.0f, 0f, 39f), i / 7f));      // Rhine side
            for (int i = 0; i < 8; i++) feet.Add(Vector3.Lerp(new Vector3(-38.9f, 0f, 12.2f), new Vector3(7.1f, 0f, 44.0f), i / 7f));  // Mosel side
            feet.Add(new Vector3(12f, 0f, 45.5f));                                                                                  // the tip
            var wind = new Vector3(0.83f, 0f, 0.56f); var side = new Vector3(-0.56f, 0f, 0.83f);
            const float poleH = 11f, len = 3.0f, hgt = 1.8f;
            Vector2 Cell(int i) => new Vector2((i + 0.5f) / Palette.Length, 0.5f);

            var go = new GameObject("Deutsches Eck – Fahnen");
            go.isStatic = true;
            for (int f = 0; f < feet.Count; f++)
            {
                var foot = feet[f] + Vector3.up * Plaza;
                int b = m.v.Count;
                m.Cone(foot + Vector3.down * 1.5f, foot + Vector3.up * poleH, 0.075f, 0.05f, 10);
                m.Ellipsoid(foot + Vector3.up * poleH, Quaternion.identity, Vector3.one * 0.09f, 8, 6);
                m.Paint(b, Cell(6));
                var col = go.AddComponent<CapsuleCollider>();
                col.center = foot + Vector3.up * poleH * 0.5f; col.radius = 0.08f; col.height = poleH; col.direction = 1;

                var stripes = f == feet.Count - 1 ? Stripes[0] : Stripes[f % Stripes.Length];
                float phase = f * 1.7f, top = poleH - 0.15f;
                const int segs = 10;
                Vector3 P(float u, float w)      // u along the cloth, w down from its top edge
                {
                    float wave = Mathf.Sin(u * 7.5f + phase) * 0.16f * Mathf.Sqrt(u) + Mathf.Sin(u * 3.1f + phase * 0.6f) * 0.10f * u;
                    return foot + Vector3.up * (top - w * hgt - 0.28f * u * u) + wind * (0.06f + u * len * 0.96f) + side * wave;
                }
                for (int s = 0; s < stripes.Length; s++)
                    for (int k = 0; k < segs; k++)
                    {
                        float u0 = (float)k / segs, u1 = (k + 1f) / segs, w0 = (float)s / stripes.Length, w1 = (s + 1f) / stripes.Length;
                        m.Quad2(P(u0, w0), P(u1, w0), P(u1, w1), P(u0, w1), Cell(stripes[s]));
                    }
            }
            var mesh = new Mesh { name = "Fahnen" };
            Combine(mesh, new[] { m });
            AssetDatabase.CreateAsset(mesh, folder + "/FahnenMesh.asset");

            var tex = new Texture2D(Palette.Length, 1, TextureFormat.RGBA32, false) { name = "FahnenFarben", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(Palette); tex.Apply();
            AssetDatabase.CreateAsset(tex, folder + "/FahnenFarben.asset");
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Fahnen" };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(mat, folder + "/Fahnen.mat");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ------------------------------------------------------------------ statue

        /// <summary>The bronze group as a child object with two levels of detail (LODGroup), one mesh each, one material.</summary>
        static void FigureObject(Transform parent, string folder)
        {
            if (Denkmal3Figur.TryBuild(parent, folder, figOrigin, Quaternion.Euler(0f, Yaw, 0f))) return;   // Blender model (tools/denkmal3), else the generator below
            var fig = new GameObject("Reiterstandbild");
            fig.transform.SetParent(parent, false);
            var bronzeMat = BronzeMaterial(folder);
            var renderers = new Renderer[2];
            for (int lod = 0; lod < 2; lod++)
            {
                var src = lod == 0 ? figLod0 : figLod1;
                var mesh = new Mesh { name = "Reiterstandbild_LOD" + lod, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                Combine(mesh, new[] { src });
                AssetDatabase.CreateAsset(mesh, folder + "/DenkmalFigur" + lod + ".asset");
                var child = new GameObject("LOD" + lod);
                child.transform.SetParent(fig.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = bronzeMat;
                renderers[lod] = mr;
            }
            var group = fig.AddComponent<LODGroup>();
            // the group is 14 m high: 3.5 % of the screen's height is about 400 m away at a 60 degree view
            group.SetLODs(new[] { new LOD(0.035f, new[] { renderers[0] }), new LOD(0.0015f, new[] { renderers[1] }) });
            group.RecalculateBounds();
        }

        /// <summary>
        /// Rough colliders for the bronze group, in a child of the monument placed at the group's origin and scaled like it:
        /// the horse's body, neck and head, the legs, the rider with his cloak, the genius with her wings.
        /// </summary>
        static void FigureColliders(Transform parent, Quaternion rot)
        {
            if (Denkmal3Figur.Active) { Denkmal3Figur.Colliders(parent, figOrigin, rot); return; }
            var c = new GameObject("Reiterstandbild Kollision");
            c.transform.SetParent(parent, false);
            c.transform.position = figOrigin; c.transform.rotation = rot; c.transform.localScale = Vector3.one * figScale;
            c.isStatic = true;
            void Box(float x, float y, float z, float sx, float sy, float sz)
            {
                var b = c.AddComponent<BoxCollider>(); b.center = new Vector3(x, y, z); b.size = new Vector3(sx, sy, sz);
            }
            Box(0f, 6.1f, -0.2f, 2.8f, 4.2f, 8.6f);                    // horse's barrel
            Box(-0.1f, 9.3f, 4.6f, 1.7f, 3.4f, 3.0f);                  // neck and head
            Box(0.95f, 2.2f, 2.8f, 0.9f, 4.4f, 1.1f);                  // right fore
            Box(-0.95f, 3.8f, 4.5f, 0.9f, 3.8f, 1.6f);                 // left fore, raised
            Box(-0.95f, 2.2f, -3.4f, 1.0f, 4.4f, 1.4f);                // left hind
            Box(0.95f, 2.2f, -4.4f, 1.0f, 4.4f, 1.6f);                 // right hind
            Box(0f, 10.2f, 0.1f, 2.6f, 5.2f, 2.4f);                    // the rider
            Box(2.7f, 6.2f, -1.9f, 1.3f, 8.4f, 3.0f);                  // cloak, right
            Box(-2.7f, 6.2f, -1.9f, 1.3f, 8.4f, 3.0f);                 // cloak, left
            var g = c.AddComponent<CapsuleCollider>();                 // the genius
            g.center = new Vector3(-3.3f, 4.6f, 2.3f); g.radius = 1.15f; g.height = 9.2f; g.direction = 1;
            Box(-4.4f, 8.0f, 1.6f, 2.4f, 2.4f, 1.6f);                  // her wings
        }

        // ------------------------------------------------------------------ colonnade

        /// <summary>
        /// The retaining wall round the terrace and, on it, the pillared hall (photos deutsches_eck_01, _02, _04): two
        /// rows of heavy square pillars under an entablature as high as the openings, and a tower at either end.
        /// </summary>
        static void TerraceWall(MeshB m)
        {
            // from the terrace up: a low base, the pillars, an entablature as high as the openings (architrave, frieze
            // with a block over every pair of pillars, projecting cornice, attic), as in photos deutsches_eck_01, _02
            const float bottom = 3.5f, thick = 2.2f, sill = Terrace + 0.3f, beam = sill + 2.5f, frieze = beam + 0.7f, cornice = frieze + 0.95f, top = cornice + 0.85f;
            float a0 = ArcFrom * Mathf.Deg2Rad, a1 = ArcTo * Mathf.Deg2Rad;
            Vector3 At(float a, float r, float y) => new Vector3(ArcCentre.x + Mathf.Sin(a) * r, y, ArcCentre.z + Mathf.Cos(a) * r);
            int segs = 48;
            for (int i = 0; i < segs; i++)
            {
                float a = Mathf.Lerp(a0, a1, (i + 0.5f) / segs);
                var q = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                float step = (a1 - a0) / segs, w = step * ArcR + 0.08f;
                m.Box(At(a, ArcR, (bottom + sill) * 0.5f), q, new Vector3(w, sill - bottom, thick + 0.3f));
                m.Box(At(a, ArcR, (beam + frieze) * 0.5f), q, new Vector3(w, frieze - beam, thick));                        // architrave
                m.Box(At(a, ArcR, (frieze + cornice) * 0.5f), q, new Vector3(w, cornice - frieze, thick - 0.25f));          // frieze
                m.Box(At(a, ArcR, cornice + 0.15f), q, new Vector3(step * (ArcR + 0.5f) + 0.08f, 0.3f, thick + 0.8f));      // cornice
                m.Box(At(a, ArcR, (cornice + 0.3f + top) * 0.5f), q, new Vector3(w, top - cornice - 0.3f, thick - 0.5f));   // attic
                m.Box(At(a, ArcR, top + 0.1f), q, new Vector3(w + 0.04f, 0.2f, thick - 0.2f));                              // coping
            }
            // heavy square pillars in pairs, about every 2.9 m, each on a base and under a cap; a block in the frieze over them
            int bays = Mathf.RoundToInt((a1 - a0) * ArcR / 2.9f);
            for (int i = 1; i < bays; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / bays);
                var q = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                foreach (float dr in new[] { -0.62f, 0.62f })
                {
                    m.Box(At(a, ArcR + dr, (sill + beam) * 0.5f), q, new Vector3(0.92f, beam - sill, 0.92f));
                    m.Box(At(a, ArcR + dr, sill + 0.15f), q, new Vector3(1.1f, 0.3f, 1.1f));
                    m.Box(At(a, ArcR + dr, beam - 0.12f), q, new Vector3(1.1f, 0.24f, 1.1f));
                }
                m.Box(At(a, ArcR, (frieze + cornice) * 0.5f), q, new Vector3(1.0f, cornice - frieze - 0.16f, thick + 0.1f));
            }
            // buttresses on the outside, about every 8 m, up to the sill
            int n = Mathf.RoundToInt((a1 - a0) * ArcR / 8f);
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / n);
                var q = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                m.Box(At(a, ArcR + thick * 0.5f + 0.5f, (bottom + sill - 0.4f) * 0.5f), q, new Vector3(1.6f, sill - 0.4f - bottom, 1.0f));
            }
            // the end blocks: towers taller than the hall, with a cornice and a stepped cap
            foreach (float a in new[] { a0, a1 })
            {
                var q = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                m.Box(At(a, ArcR, (bottom + top + 1.2f) * 0.5f), q, new Vector3(4.6f, top + 1.2f - bottom, 4.6f));
                m.Box(At(a, ArcR, cornice + 0.15f), q, new Vector3(5.2f, 0.3f, 5.2f));
                m.Box(At(a, ArcR, top + 1.45f), q, new Vector3(5.4f, 0.5f, 5.4f));
                m.Box(At(a, ArcR, top + 2.0f), q, new Vector3(4.0f, 0.6f, 4.0f));
                m.Box(At(a, ArcR, top + 2.6f), q, new Vector3(2.8f, 0.6f, 2.8f));
                m.Box(At(a, ArcR, top + 3.15f), q, new Vector3(1.6f, 0.5f, 1.6f));
            }
        }

        /// <summary>
        /// The terrace as a block of stone inside its retaining wall, straight across at the front, and the stairs:
        /// two flights beside the bastion up from a landing, one flight over the whole width below it. Every step is
        /// a slab reaching into the ground.
        /// </summary>
        static void BuildTerrace(MeshB m, Vector3 basePos, Quaternion rot)
        {
            // outline: along the inside of the retaining wall, then the two front corners
            var outline = new List<Vector2>();
            const int segs = 40;
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.Lerp(ArcFrom, ArcTo, (float)i / segs) * Mathf.Deg2Rad;
                outline.Add(new Vector2(ArcCentre.x + Mathf.Sin(a) * (ArcR - 0.6f), ArcCentre.z + Mathf.Cos(a) * (ArcR - 0.6f)));
            }
            foreach (float sx in new[] { -StairHalf, StairHalf })
            {
                var p = basePos + rot * new Vector3(sx, 0f, TerraceFront);
                outline.Add(new Vector2(p.x, p.z));
            }
            m.Prism(outline, Deep, Terrace);

            // the landing, under the upper flights as well
            float mid = (TerraceFront + LandingFront) * 0.5f;
            m.Box(basePos + rot * new Vector3(0f, 0f, mid) + Vector3.up * ((Deep + Landing) * 0.5f), rot,
                  new Vector3(StairHalf * 2f, Landing - Deep, LandingFront - TerraceFront));
            // lower flight, over the whole width
            const int lower = 10;
            float run = (StairFoot - LandingFront) / lower, rise = (Landing - Plaza) / lower;
            for (int k = 0; k < lower - 1; k++)      // the last rise is the plaza itself
            {
                float top = Landing - (k + 1) * rise;
                var c = basePos + rot * new Vector3(0f, 0f, LandingFront + (k + 0.5f) * run);
                m.Box(new Vector3(c.x, (Deep + top) * 0.5f, c.z), rot, new Vector3(StairHalf * 2f, top - Deep, run));
            }
            // upper flights, left and right of the bastion (radius 13.4 m)
            const int upper = 30; const float upperLen = 9f, inner = 12.6f;
            run = upperLen / upper; rise = (Terrace - Landing) / upper;
            for (int k = 0; k < upper - 1; k++)      // the last rise is the landing
            {
                float top = Terrace - (k + 1) * rise;
                foreach (float side in new[] { -1f, 1f })
                {
                    var c = basePos + rot * new Vector3(side * (inner + StairHalf) * 0.5f, 0f, TerraceFront + (k + 0.5f) * run);
                    m.Box(new Vector3(c.x, (Landing + top) * 0.5f, c.z), rot, new Vector3(StairHalf - inner, top - Landing, run));
                }
            }
        }

        // ------------------------------------------------------------------ materials

        static Material DarkMaterial(string folder)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "DenkmalInnen" };
            m.SetColor("_BaseColor", new Color(0.035f, 0.033f, 0.030f));
            m.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(m, folder + "/DenkmalInnen.mat");
            return m;
        }

        /// <summary>
        /// Bronze from a colour ramp (DenkmalFigur.RampColour): the mesh's uv.x says how green a point is (rain, hollows, noise are in
        /// the vertices), uv.y whether it is polished metal on a worn edge; so the horse is chocolate brown, the cloak and the genius
        /// green, edges light, as in photos deutsches_eck_00 and _04.
        /// </summary>
        static Material BronzeMaterial(string folder)
        {
            const int w = 128;
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, false) { name = "DenkmalBronzeRamp", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int row = 0; row < 2; row++)
                for (int x = 0; x < w; x++)
                {
                    var c = DenkmalFigur.RampColour(x / (w - 1f), row);
                    tex.SetPixel(x, row, new Color(c.x, c.y, c.z, 1f));
                }
            tex.Apply(false, false);
            AssetDatabase.CreateAsset(tex, folder + "/DenkmalBronzeRamp.asset");
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Bronze" };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0.22f);
            m.SetFloat("_Smoothness", 0.34f);
            AssetDatabase.CreateAsset(m, folder + "/Bronze.mat");
            return m;
        }

        // ------------------------------------------------------------------ mesh builder

        /// <summary>Collects boxes, ellipsoids, capsules and cones; UVs are box-projected in world metres.</summary>
        internal sealed class MeshB
        {
            public const float TexM = 4f;
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            static Vector2 Project(Vector3 p, Vector3 nrm)
            {
                var a = new Vector3(Mathf.Abs(nrm.x), Mathf.Abs(nrm.y), Mathf.Abs(nrm.z));
                if (a.y >= a.x && a.y >= a.z) return new Vector2(p.x, p.z);
                return a.x >= a.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }

            public void Box(Vector3 c, Quaternion q, Vector3 size)
            {
                var h = size * 0.5f;
                Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var d in dirs)
                {
                    // two axes spanning the face, ordered so the triangles wind clockwise seen from outside
                    var u = d.y != 0f ? Vector3.right : Vector3.up;
                    var w = Vector3.Cross(d, u);
                    var fc = Vector3.Scale(d, h);
                    var hu = Vector3.Scale(u, h); var hw = Vector3.Scale(w, h);
                    var wn = (q * d).normalized;
                    int b = v.Count;
                    foreach (var corner in new[] { fc - hu - hw, fc + hu - hw, fc + hu + hw, fc - hu + hw })
                    {
                        var p = c + q * corner;
                        v.Add(p); n.Add(wn);
                        // box faces get their own planar UVs along the face (keeps joints straight on rotated blocks)
                        Vector2 uvp;
                        if (d.y != 0f) uvp = Project(p, Vector3.up);
                        else
                        {
                            var right = q * w; float along = Vector3.Dot(p, right.normalized);
                            uvp = new Vector2(along, p.y);
                        }
                        uv.Add(uvp);
                    }
                    var tri = Vector3.Cross(q * (hu * 2f), q * (hw * 2f));
                    // Unity's front face: Cross(b - a, c - a) points outwards
                    if (Vector3.Dot(tri, wn) > 0f) { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
                    else { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
                }
            }

            /// <summary>Gives every vertex from <paramref name="from"/> on the same uv (one cell of a colour palette).</summary>
            public void Paint(int from, Vector2 cell)
            {
                for (int i = from; i < uv.Count; i++) uv[i] = cell;
            }

            /// <summary>A quad seen from both sides (cloth), all of one palette cell.</summary>
            public void Quad2(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 cell)
            {
                var nr = Vector3.Cross(b - a, d - a).normalized;
                for (int sideIdx = 0; sideIdx < 2; sideIdx++)
                {
                    int s0 = v.Count;
                    var nn = sideIdx == 0 ? nr : -nr;
                    foreach (var p in new[] { a, b, c, d }) { v.Add(p); n.Add(nn); uv.Add(cell); }
                    if (sideIdx == 0) { t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2); t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 3); }
                    else { t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 1); t.Add(s0); t.Add(s0 + 3); t.Add(s0 + 2); }
                }
            }

            /// <summary>An upright block over a convex outline (world x/z, any direction round), from y0 up to y1: sides and top.</summary>
            public void Prism(IList<Vector2> outline, float y0, float y1)
            {
                int k = outline.Count;
                var mid = Vector2.zero;
                foreach (var p in outline) mid += p / k;
                for (int i = 0; i < k; i++)
                {
                    Vector2 a = outline[i], b = outline[(i + 1) % k];
                    var d = b - a;
                    if (d.sqrMagnitude < 1e-6f) continue;
                    // the side's normal points away from the middle
                    var nr = new Vector3(d.y, 0f, -d.x).normalized;
                    if (Vector3.Dot(nr, new Vector3(a.x - mid.x, 0f, a.y - mid.y)) < 0f) nr = -nr;
                    var right = Vector3.Cross(Vector3.up, nr);
                    int s0 = v.Count;
                    foreach (var p in new[] { new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y) })
                    {
                        v.Add(p); n.Add(nr); uv.Add(new Vector2(Vector3.Dot(p, right), p.y));
                    }
                    if (Vector3.Dot(Vector3.Cross(v[s0 + 1] - v[s0], v[s0 + 2] - v[s0]), nr) > 0f)
                    { t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2); t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 3); }
                    else { t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 1); t.Add(s0); t.Add(s0 + 3); t.Add(s0 + 2); }
                }
                int c = v.Count;
                v.Add(new Vector3(mid.x, y1, mid.y)); n.Add(Vector3.up); uv.Add(mid);
                foreach (var p in outline) { v.Add(new Vector3(p.x, y1, p.y)); n.Add(Vector3.up); uv.Add(p); }
                for (int i = 0; i < k; i++)
                {
                    int i0 = c + 1 + i, i1 = c + 1 + (i + 1) % k;
                    var cr = Vector3.Cross(v[i0] - v[c], v[i1] - v[c]);
                    if (cr.y > 0f) { t.Add(c); t.Add(i0); t.Add(i1); } else { t.Add(c); t.Add(i1); t.Add(i0); }
                }
            }

            public void Ellipsoid(Vector3 c, Quaternion q, Vector3 r, int seg = 18, int rings = 12)
            {
                int start = v.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float th = Mathf.PI * i / rings;
                    for (int j = 0; j <= seg; j++)
                    {
                        float ph = Mathf.PI * 2f * j / seg;
                        var s = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        var p = c + q * Vector3.Scale(s, r);
                        var nn = (q * new Vector3(s.x / r.x, s.y / r.y, s.z / r.z)).normalized;
                        v.Add(p); n.Add(nn); uv.Add(Project(p, nn));
                    }
                }
                Grid(start, rings, seg);
            }

            /// <summary>Capsule-like tube from a to b with radii ra and rb and rounded caps.</summary>
            public void Capsule(Vector3 a, Vector3 b, float ra, float rb, int seg = 14)
            {
                Cone(a, b, ra, rb, seg);
                Ellipsoid(a, Quaternion.identity, Vector3.one * ra, seg, 8);
                Ellipsoid(b, Quaternion.identity, Vector3.one * rb, seg, 8);
            }

            /// <summary>Upright cylinder standing on <paramref name="bottom"/>, with a top cap.</summary>
            public void Cylinder(Vector3 bottom, float r, float h, int seg)
            {
                var top = bottom + Vector3.up * h;
                Cone(bottom, top, r, r, seg);
                int c = v.Count;
                v.Add(top); n.Add(Vector3.up); uv.Add(new Vector2(top.x, top.z));
                for (int j = 0; j <= seg; j++)
                {
                    float ph = Mathf.PI * 2f * j / seg;
                    var p = top + new Vector3(Mathf.Cos(ph), 0f, Mathf.Sin(ph)) * r;
                    v.Add(p); n.Add(Vector3.up); uv.Add(new Vector2(p.x, p.z));
                }
                for (int j = 0; j < seg; j++)
                {
                    // Cross(b - a, c - a) must point up: going round clockwise seen from above
                    int i0 = c + 1 + j, i1 = c + 2 + j;
                    var cr = Vector3.Cross(v[i1] - v[c], v[i0] - v[c]);
                    if (cr.y > 0f) { t.Add(c); t.Add(i1); t.Add(i0); } else { t.Add(c); t.Add(i0); t.Add(i1); }
                }
            }

            public void Cone(Vector3 a, Vector3 b, float ra, float rb, int seg)
            {
                var axis = (b - a).normalized;
                var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var fwd = Vector3.Cross(side, axis);
                float slope = (ra - rb) / Mathf.Max(0.001f, (b - a).magnitude);
                int start = v.Count;
                for (int i = 0; i <= 1; i++)
                {
                    var c = i == 0 ? a : b; float r = i == 0 ? ra : rb;
                    for (int j = 0; j <= seg; j++)
                    {
                        float ph = Mathf.PI * 2f * j / seg;
                        var d = side * Mathf.Cos(ph) + fwd * Mathf.Sin(ph);
                        var p = c + d * r;
                        var nn = (d + axis * slope).normalized;
                        v.Add(p); n.Add(nn); uv.Add(new Vector2((float)j / seg * 2f * Mathf.PI * Mathf.Max(ra, rb), Vector3.Dot(p, axis)));
                    }
                }
                Grid(start, 1, seg, true);
            }

            /// <summary>Quads of a (rows+1) x (cols+1) vertex grid; flip picks the winding that faces outwards.</summary>
            void Grid(int start, int rows, int cols, bool flip = false)
            {
                int w = cols + 1;
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)
                    {
                        int a = start + i * w + j, b = a + 1, c = a + w, d = c + 1;
                        if (!flip) { t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c); }
                        else { t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d); }
                    }
            }
        }
    }
}
