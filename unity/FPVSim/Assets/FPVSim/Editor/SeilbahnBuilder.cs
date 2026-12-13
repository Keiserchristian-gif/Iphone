using System;
using System.Collections.Generic;
using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The Rheinseilbahn from the Konrad-Adenauer-Ufer to the Festung Ehrenbreitstein: a tricable gondola lift with two
    /// tracks, 18 cabins for 35 people, stations under silver shell roofs and lattice towers of steel tube. Station and tower positions come from
    /// OpenStreetMap, the rope heights at the towers from the official surface model (tools/citypipeline/seilbahn.py,
    /// data in seilbahn.json). The ropes sag between the towers but keep the cabins clear of the slope; the cabins
    /// move with <see cref="Gondeln"/>. Towers, stations and cabins have colliders, the ropes thin capsules.
    /// </summary>
    public static class SeilbahnBuilder
    {
        public const float Gauge = 4.2f;          // half the distance between the two tracks, m
        public const float CabinDrop = 5.0f;      // cabin floor below the rope, m (photo seilbahn_07: the hanger is about as long as the cabin is high)
        public const int Cabins = 18;
        public const float HingeOut = 0.62f, HingeDown = 0.30f;   // the cabin's joint under the carriage (tools/seilbahn/gondel.py)
        public const float TrackHalf = 0.30f;     // half the distance between the two track ropes of a track
        public const float RopeRadius = 0.027f;   // track ropes 54 mm (seilbahn-koblenz.de)
        public const float HaulRadius = 0.024f, HaulDrop = 0.45f;   // haul rope (48 mm, estimated) under the track's middle
        public const float RopeCollider = 0.06f;
        const float BullwheelDrop = 0.80f;        // in the stations the haul rope runs lower, round the bullwheel's rim  // capsule round each rope: a little thicker than the rope, no wider
        const float StationLength = 34f;          // rope length inside a station, from the bullwheel to the entry
        const float Clearance = 6f;               // cabin floor above the terrain at least, m
        const float Sample = 6f;                  // m between rope points on the spans

        [Serializable] class Point { public string kind; public float x, z, ground, rope, top; }
        [Serializable] class Data { public string name; public Point[] points; }

        /// <summary>The ropes and towers of the lift, for the tests: loop of the cabins and the clearance found.</summary>
        public static float LastMinClearance { get; private set; }

        public static GameObject Build(string dir, string folder, Terrain terrain)
        {
            var path = Path.Combine(dir, "seilbahn.json");
            if (!File.Exists(path)) { Debug.LogWarning("FPV Sim: seilbahn.json fehlt, keine Seilbahn"); return null; }
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            var p = data.points;
            stationPoints = null;
            if (p == null || p.Length < 2) return null;
            float Ground(Vector3 q) => terrain.SampleHeight(q) + terrain.transform.position.y;

            int m = p.Length;
            Vector3 P(int i) => new Vector3(p[i].x, p[i].rope, p[i].z);
            // a station stands at ground level (the pipeline levels the terrain under it, streets.py flatten_stations):
            // its floor is the ground along the platform's edge, the highest if that is not level, and the rope
            // runs so high that the cabins pass just over the platform
            foreach (int i in new[] { 0, m - 1 })
            {
                var node = new Vector3(p[i].x, 0f, p[i].z);
                var toLine = Flat(P(i == 0 ? 1 : m - 2) - P(i));
                var side = new Vector3(toLine.z, 0f, -toLine.x);
                float level = float.MinValue;
                for (int j = 0; j < 48; j++)
                {
                    var o = Super(SlabA, SlabB, 6f, Mathf.PI * 2f * j / 48f);
                    level = Mathf.Max(level, Ground(node + toLine * (12f + SlabC + o.y) + side * o.x));
                }
                p[i].ground = level; p[i].rope = level + SlabTop + CabinGap + CabinDrop;
            }
            var u = Flat(P(m - 1) - P(0));                  // up the line
            var r = new Vector3(u.z, 0f, -u.x);             // to the right of it

            // stations: entry towards the line, bullwheel behind
            Vector3 front0, back0, front1, back1;
            Station(P(0), Flat(P(1) - P(0)), out front0, out back0);
            Station(P(m - 1), Flat(P(m - 2) - P(m - 1)), out front1, out back1);

            // the line: station entry, towers, station entry
            var anchors = new List<Vector3> { front0 };
            for (int i = 1; i < m - 1; i++) anchors.Add(P(i));
            anchors.Add(front1);

            // rope centre line with sag, checked against the terrain
            var line = new List<Vector3> { anchors[0] };
            float minClear = float.MaxValue;
            for (int k = 0; k + 1 < anchors.Count; k++)
            {
                var a = anchors[k]; var b = anchors[k + 1];
                float span = Flat2(b - a);
                float sag = span > 100f ? 0.025f * span : 0.004f * span;
                // a cabin on either track must stay clear of the ground
                for (int it = 0; it < 30; it++)
                {
                    float worst = float.MaxValue;
                    for (int s = 1; s < 40; s++)
                    {
                        float t = s / 40f;
                        var q = Rope(a, b, sag, t);
                        foreach (float side in new[] { -1f, 1f })
                            worst = Mathf.Min(worst, q.y - CabinDrop - Ground(q + r * side * Gauge));
                    }
                    if (worst >= Clearance || sag <= 0f) { minClear = Mathf.Min(minClear, worst); break; }
                    sag = Mathf.Max(0f, sag - (Clearance - worst) - 0.5f);
                }
                int n = Mathf.Max(1, Mathf.CeilToInt(span / Sample));
                for (int s = 1; s <= n; s++) line.Add(Rope(a, b, sag, (float)s / n));
            }
            LastMinClearance = minClear;

            // cabin loop: up on the right track, round the top bullwheel, down on the left, round the bottom one
            var loop = new List<Vector3>(); var station = new List<bool>();
            void Add(Vector3 q, bool st) { if (loop.Count == 0 || (q - loop[loop.Count - 1]).sqrMagnitude > 0.01f) { loop.Add(q); station.Add(st); } }
            void Straight(Vector3 a, Vector3 b, bool st) { int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 2f)); for (int s = 0; s <= n; s++) Add(Vector3.Lerp(a, b, (float)s / n), st); }
            void Turn(Vector3 centre, Vector3 from, Vector3 away) { for (int s = 1; s < 16; s++) { float th = Mathf.PI * s / 16f; Add(centre + from * Mathf.Cos(th) + away * Mathf.Sin(th), true); } }

            Straight(back0 + r * Gauge, front0 + r * Gauge, true);
            for (int i = 1; i < line.Count - 1; i++) Add(line[i] + r * Gauge, false);
            Straight(front1 + r * Gauge, back1 + r * Gauge, true);
            Turn(back1, r * Gauge, u * Gauge);
            Straight(back1 - r * Gauge, front1 - r * Gauge, true);
            for (int i = line.Count - 2; i >= 1; i--) Add(line[i] - r * Gauge, false);
            Straight(front0 - r * Gauge, back0 - r * Gauge, true);
            Turn(back0, -r * Gauge, -u * Gauge);

            // ---------------- static parts: stations and towers (steel, glass, concrete), ropes
            var steel = new Denkmal.MeshB(); var shell = new Denkmal.MeshB(); var concrete = new Denkmal.MeshB(); var gravel = new Denkmal.MeshB();
            var panel = new Denkmal.MeshB(); var dark = new Denkmal.MeshB();
            StationBuilding(steel, shell, concrete, gravel, panel, dark, P(0), Flat(P(1) - P(0)), p[0].ground, Ground, true);
            StationBuilding(steel, shell, concrete, gravel, panel, dark, P(m - 1), Flat(P(m - 2) - P(m - 1)), p[m - 1].ground, Ground, false);
            for (int i = 1; i < m - 1; i++) Tower(steel, concrete, P(i), u, r, p[i].ground);

            // the ropes: two track ropes per track, the haul rope under their middle round the whole loop; round tubes
            // with smooth normals, so they stay round from close by
            var rope = new Denkmal.MeshB(); var haulRope = new Denkmal.MeshB();
            foreach (float side in new[] { -1f, 1f })
                foreach (float off in new[] { -TrackHalf, TrackHalf })
                {
                    var pts = new List<Vector3>();
                    foreach (var q in line) pts.Add(q + r * (side * Gauge + off));
                    RopeTube(rope, pts, RopeRadius, 12);
                }
            var haul = new List<Vector3>();
            for (int i = 0; i < loop.Count; i++) haul.Add(loop[i] + Vector3.down * (station[i] ? BullwheelDrop : HaulDrop));
            haul.Add(haul[0]);
            RopeTube(haulRope, haul, HaulRadius, 10);

            var root = new GameObject("Rheinseilbahn");
            var mats = Materials(folder);
            var bau = ToMesh("SeilbahnBauwerke", folder, steel, shell, concrete, gravel, panel, dark);
            var go = new GameObject("Stationen und Stützen"); go.isStatic = true;
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = bau;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.steel, mats.shell, mats.concrete, mats.gravel, mats.panel, mats.cabinDark };
            go.AddComponent<MeshCollider>().sharedMesh = bau;

            var ropeMesh = ToMesh("SeilbahnSeile", folder, rope, haulRope);
            var rg = new GameObject("Seile"); rg.isStatic = true;
            rg.transform.SetParent(root.transform, false);
            rg.AddComponent<MeshFilter>().sharedMesh = ropeMesh;
            var rr = rg.AddComponent<MeshRenderer>(); rr.sharedMaterials = new[] { mats.rope, mats.haul };
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // a thin capsule round every rope on the line (track ropes and haul rope), 12 m each: a drone that
            // touches a rope crashes, one that passes between them does not
            foreach (float side in new[] { -1f, 1f })
                foreach (float off in new[] { -TrackHalf, TrackHalf, 0f })
                    for (int i = 0; i + 1 < line.Count; i += 2)
                    {
                        var drop = off == 0f ? Vector3.down * HaulDrop : Vector3.zero;
                        var a = line[i] + r * (side * Gauge + off) + drop;
                        var b = line[Mathf.Min(i + 2, line.Count - 1)] + r * (side * Gauge + off) + drop;
                        var cg = new GameObject(off == 0f ? "Zugseil" : "Tragseil"); cg.isStatic = true;
                        cg.transform.SetParent(rg.transform, false);
                        cg.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, b - a));
                        var cc = cg.AddComponent<CapsuleCollider>();
                        cc.direction = 1; cc.radius = RopeCollider; cc.height = (b - a).magnitude + 2f * RopeCollider;
                    }

            // ---------------- cabins: the model from Blender (tools/seilbahn), three levels of detail, colliders that
            // follow its outline (the body as a convex hull, the hanger in three thin boxes, the carriage one box)
            var gondeln = root.AddComponent<Gondeln>();
            gondeln.loop = loop.ToArray();
            gondeln.inStation = station.ToArray();
            gondeln.hingeOut = HingeOut; gondeln.hingeDown = HingeDown;
            gondeln.cabins = new Rigidbody[Cabins];
            gondeln.carriages = new Transform[Cabins];
            var model = CabinModel.Load(folder);
            Mesh oldCabin = model == null ? CabinMesh(folder) : null;
            if (model == null) Debug.LogWarning("FPV Sim: Seilbahnmodell fehlt (" + SeilbahnAssets.Fbx + "), einfache Kabinen");
            else { gondeln.glowMats = model.glowMats; gondeln.glowColors = model.glowColors; }
            for (int i = 0; i < Cabins; i++)
            {
                var c = new GameObject($"Kabine {i + 1}");
                c.transform.SetParent(root.transform, false);
                var lw = new GameObject("Laufwerk");
                lw.transform.SetParent(c.transform, false);
                lw.transform.localPosition = new Vector3(-HingeOut, HingeDown, 0f);
                gondeln.carriages[i] = lw.transform;
                if (model != null) model.Dress(c, lw, i + 1);
                else
                {
                    var old = new GameObject("Kabine");
                    old.transform.SetParent(c.transform, false);
                    old.transform.localPosition = new Vector3(-HingeOut, HingeDown, 0f);
                    old.AddComponent<MeshFilter>().sharedMesh = oldCabin;
                    old.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.cabin, mats.glass, mats.steel, mats.cabinDark };
                    var bc = c.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, -(CabinDrop - HingeDown - 1.3f), 0f); bc.size = new Vector3(2.6f, 2.6f, 4.0f);
                }
                var rb = c.AddComponent<Rigidbody>();
                rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
                gondeln.cabins[i] = rb;
            }
            gondeln.Prepare();
            gondeln.PlaceAt(0f);
            Debug.Log($"FPV Sim: Rheinseilbahn – {loop.Count} Bahnpunkte, {Cabins} Kabinen, Umlauf {gondeln.Period:F0} s, " +
                      $"Kabinenboden mindestens {minClear:F1} m über Gelände");
            return root;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }
        static float Flat2(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>A rope between a and b that hangs <paramref name="sag"/> metres below the chord at mid-span.</summary>
        static Vector3 Rope(Vector3 a, Vector3 b, float sag, float t)
        {
            var q = Vector3.Lerp(a, b, t);
            q.y -= 4f * sag * t * (1f - t);
            return q;
        }

        static void Station(Vector3 node, Vector3 toLine, out Vector3 front, out Vector3 back)
        {
            front = node + toLine * 12f;
            back = front - toLine * StationLength;
        }

        // ------------------------------------------------------------------ buildings

        // the shell roof's oval, in the station's own axes (x across, z along the axis towards the line)
        const float HalfW = Gauge + 6f, RearEnd = -(StationLength + Gauge + 3f);
        const float ShellRear = RearEnd - 2f, ShellA = HalfW + 1.5f, ShellB = -ShellRear * 0.5f;

        static Point[] stationPoints;      // the stations' ends of the line, for Covers(): node and the next point

        /// <summary>
        /// True where a tree would stand in a station or its crown would reach into the shell roof
        /// (the importer leaves those trees out). <paramref name="crown"/> is the crown's radius.
        /// </summary>
        public static bool Covers(string dir, float x, float z, float crown)
        {
            if (stationPoints == null)
            {
                var path = Path.Combine(dir, "seilbahn.json");
                var pts = File.Exists(path) ? JsonUtility.FromJson<Data>(File.ReadAllText(path)).points : null;
                stationPoints = pts != null && pts.Length >= 2 ? new[] { pts[0], pts[1], pts[pts.Length - 1], pts[pts.Length - 2] } : new Point[0];
            }
            for (int i = 0; i + 1 < stationPoints.Length; i += 2)
            {
                var node = new Vector3(stationPoints[i].x, 0f, stationPoints[i].z);
                var toLine = Flat(new Vector3(stationPoints[i + 1].x, 0f, stationPoints[i + 1].z) - node);
                var centre = node + toLine * (12f + ShellRear * 0.5f);
                var d = new Vector3(x, 0f, z) - centre;
                float along = Vector3.Dot(d, toLine), across = Vector3.Dot(d, new Vector3(toLine.z, 0f, -toLine.x));
                float a = ShellA + 1.5f + crown, b = ShellB + 1.5f + crown;
                if (Mathf.Pow(across / a, 4f) + Mathf.Pow(along / b, 4f) < 1f) return true;
            }
            return false;
        }

        // the platform: a slab at ground level, a rounded rectangle (superellipse of the 6th degree) round SlabC on the axis
        const float SlabA = 9.2f, SlabB = 23f, SlabC = -18.5f, SlabTop = 0.12f;
        const float CabinGap = 0.30f;                 // cabin floor over the platform
        const float ApronA = ShellA + 6f, ApronB = SlabB + 6f;      // the gravel round the platform (4th degree)
        // the roof in its own axes: x across, z along the axis towards its face, the cut end with the wall of panels
        const float RoofC = ShellRear * 0.5f;         // the roof oval's middle on the axis
        const float Mouth = -4.5f;                    // the face: the roof ends here, cut straight
        const float SoffitUp = 0.75f;                 // the roof's flat underside above the rope: the carriages pass under it
        const float Belly = 2.0f, Corner = 2.0f;      // the shell rounds under: its widest line this far above the soffit, and this far outside it
        const float RoofRise = 5.2f;                  // the crown above the widest line, at the face
        const float RimWidth = 0.5f, NicheDepth = 1.0f, Lean = 1.6f;

        /// <summary>A point on a superellipse of degree <paramref name="deg"/> with the half axes a and b.</summary>
        static Vector2 Super(float a, float b, float deg, float t)
        {
            float c = Mathf.Cos(t), sn = Mathf.Sin(t), e = 2f / deg;
            return new Vector2(a * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), b * Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), e));
        }

        /// <summary>
        /// The station as it stands (photos seilbahn_04: the mountain station from the plateau, seilbahn_01: the valley
        /// station from the bank, seilbahn_07: the mountain station's end towards the line, from below): at ground level,
        /// a platform with no plinth and no steps, fenced with steel bars; concrete piers between the tracks and
        /// slanting steel struts carry the roof. The roof is one closed body above the ropes: a flat underside, and
        /// round it a shell of silver sheets that rounds under at the sides, in three scales that grow smaller away
        /// from the face, each lapping over the next. The face is a wide, flat oval, cut straight and tipped forward
        /// at the crown: a rim all round, and set back in it a wall of perforated panels. The valley station turns
        /// its face to the line (<paramref name="faceLine"/>), the mountain station to the plateau; the other end is
        /// closed round. Round the platform light sandy gravel, lying on the terrain.
        /// </summary>
        static void StationBuilding(Denkmal.MeshB steel, Denkmal.MeshB shell, Denkmal.MeshB concrete, Denkmal.MeshB gravel,
                                    Denkmal.MeshB panel, Denkmal.MeshB dark, Vector3 node, Vector3 toLine, float level, Func<Vector3, float> terrainAt,
                                    bool faceLine)
        {
            var q = Quaternion.LookRotation(toLine);
            var right = q * Vector3.right;
            float rope = node.y;
            var front = node + toLine * 12f;
            var back = front - toLine * StationLength;
            float floor = level + SlabTop, skirt = rope + SoffitUp, eq = skirt + Belly, zw = Mouth - NicheDepth;

            Vector3 At(float along, float y, float side) { var c = front + toLine * along + right * side; c.y = y; return c; }
            Vector2 Plan(float along, float side) { var c = At(along, 0f, side); return new Vector2(c.x, c.z); }
            // the roof's own axis runs towards its face: along the station's, or mirrored about the roof's middle
            float Mirror(float z) => faceLine ? z : Mouth + ShellRear - z;
            var faceDir = faceLine ? toLine : -toLine;
            Vector3 AtR(float z, float y, float side) => At(Mirror(z), y, side);
            float HalfAt(float z) { float u = Mathf.Abs((z - RoofC) / ShellB); return u >= 1f ? 0f : ShellA * Mathf.Pow(1f - u * u * u * u, 0.25f); }
            float FlatAt(float z) { float h = HalfAt(z); return h - Mathf.Min(Corner, 0.3f * h); }     // the soffit's edge
            float RiseAt(float z) { float u = Mathf.Clamp01((Mouth - z) / (Mouth - ShellRear)); return RoofRise * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u * u * u)); }

            // the platform, reaching into the ground
            var slab = new List<Vector2>();
            for (int j = 0; j < 72; j++) { var o = Super(SlabA, SlabB, 6f, Mathf.PI * 2f * j / 72f); slab.Add(Plan(SlabC + o.y, o.x)); }
            concrete.Prism(slab, level - 8f, floor);

            // the roof's section at z, round from the middle of the underside (k = 0) over the right corner, the crown
            // and the left corner back to the middle (k = Loop). grow scales the rise above the widest line, wide the
            // whole width, inset draws the section in, lean tips the crown forward
            const int Arc = 32, Cor = 8, Bot = 3, Loop = 2 * Bot + 2 * Cor + Arc;
            const int EdgeA = Bot, EdgeB = Bot + 2 * Cor + Arc;       // the soffit's two edges: the shell runs between them
            Vector3 OnRoof(float z, int k, float grow, float wide, float inset, float lean)
            {
                float half = HalfAt(z) * wide, flat = FlatAt(z) * wide;
                float h = Mathf.Max(0.03f, half - inset), cx = Mathf.Max(0.01f, h - flat);
                float yb = skirt + inset, ry = eq - yb, r = Mathf.Max(0.03f, RiseAt(z) * grow - inset);
                float x, y, fwd = 0f;
                if (k < Bot) { x = flat * k / Bot; y = yb; }
                else if (k < Bot + Cor) { float a = Mathf.PI * 0.5f * (k - Bot) / Cor; x = flat + cx * Mathf.Sin(a); y = eq - ry * Mathf.Cos(a); }
                else if (k <= Bot + Cor + Arc) { float th = Mathf.PI * (k - Bot - Cor) / Arc; x = h * Mathf.Cos(th); y = eq + r * Mathf.Sin(th); fwd = lean * Mathf.Sin(th); }
                else if (k <= EdgeB) { float a = Mathf.PI * 0.5f * (EdgeB - k) / Cor; x = -(flat + cx * Mathf.Sin(a)); y = eq - ry * Mathf.Cos(a); }
                else { x = -flat * (Loop - k) / Bot; y = yb; }
                return AtR(z + fwd, y, x);
            }
            var heart = AtR(RoofC, eq, 0f);
            // a skin over the sections from za to zb, columns k0 to k1; the lean fades out over reach metres behind za
            void Skin(Denkmal.MeshB m, float za, float zb, int rowCount, bool dense, float grow, float wide, float inset, float lean, float reach, bool inside, int k0, int k1)
            {
                int start = m.v.Count, cols = k1 - k0 + 1;
                for (int i = 0; i <= rowCount; i++)
                {
                    float f = (float)i / rowCount;
                    float z = Mathf.Lerp(za, zb, dense ? Mathf.Sin(f * Mathf.PI * 0.5f) : f);
                    float ln = lean * Mathf.Clamp01(1f - (za - z) / reach);
                    for (int k = k0; k <= k1; k++) { m.v.Add(OnRoof(z, k, grow, wide, inset, ln)); m.n.Add(Vector3.up); m.uv.Add(new Vector2(0.9f * k, z)); }
                }
                for (int i = 0; i <= rowCount; i++)
                    for (int k = 0; k < cols; k++)
                    {
                        int c = start + i * cols + k;
                        var dz = m.v[start + Mathf.Min(i + 1, rowCount) * cols + k] - m.v[start + Mathf.Max(i - 1, 0) * cols + k];
                        var dk = m.v[start + i * cols + Mathf.Min(k + 1, cols - 1)] - m.v[start + i * cols + Mathf.Max(k - 1, 0)];
                        var nn = Vector3.Cross(dz, dk);
                        if (nn.sqrMagnitude < 1e-10f) nn = m.v[c] - heart;
                        nn.Normalize();
                        if (Vector3.Dot(nn, m.v[c] - heart) < 0f) nn = -nn;
                        m.n[c] = inside ? -nn : nn;
                    }
                for (int i = 0; i < rowCount; i++)
                    for (int k = 0; k + 1 < cols; k++)
                    {
                        int i0 = start + i * cols + k, i1 = i0 + cols, i2 = i1 + 1, i3 = i0 + 1;
                        Face(m, i0, i1, i2, i3, m.n[i0] + m.n[i2]);
                    }
            }
            // a band between two sections at the same place along the axis, facing along nrm
            void Band(Denkmal.MeshB m, float z, float growOut, float wideOut, float insetOut, float growIn, float wideIn, float insetIn, float lean, Vector3 nrm, int k0, int k1)
            {
                int start = m.v.Count;
                for (int k = k0; k <= k1; k++)
                    foreach (bool outer in new[] { true, false })
                    {
                        var w = OnRoof(z, k, outer ? growOut : growIn, outer ? wideOut : wideIn, outer ? insetOut : insetIn, lean);
                        m.v.Add(w); m.n.Add(nrm); m.uv.Add(new Vector2(0.9f * k, outer ? 0f : RimWidth));
                    }
                for (int k = 0; k < k1 - k0; k++) Face(m, start + 2 * k, start + 2 * k + 1, start + 2 * k + 3, start + 2 * k + 2, nrm);
            }

            // three scales, each lower and narrower than the one before, which laps over it with a free edge (photo
            // seilbahn_01); under each its part of the flat underside (photo seilbahn_07)
            float[] seam = { Mouth, -15f, -28f, ShellRear };
            const float Lap = 0.9f, Step = 0.14f, Narrow = 0.10f;
            float End(int k) => k < 2 ? seam[k + 1] - Lap : ShellRear;
            float WideAt(float z) => z >= End(0) ? 1f : z >= End(1) ? 1f - Narrow : 1f - 2f * Narrow;
            for (int k = 0; k < 3; k++)
            {
                float za = seam[k], zb = End(k), grow = 1f - Step * k, wide = 1f - Narrow * k;
                Skin(shell, za, zb, k == 2 ? 26 : Mathf.CeilToInt((za - zb) / 0.8f), k == 2, grow, wide, 0f, k == 0 ? Lean : 0f, 5f, false, EdgeA, EdgeB);
                if (k < 2) Band(shell, zb, grow, wide, 0f, grow - Step, wide - Narrow, 0f, 0f, -faceDir, EdgeA, EdgeB);
                // the underside in strips across, from where the scale before ends
                float zu = k == 0 ? Mouth : End(k - 1);
                int rows = k == 2 ? 26 : Mathf.CeilToInt((zu - zb) / 1.5f), c = shell.v.Count;
                for (int i = 0; i <= rows; i++)
                {
                    float f = (float)i / rows, z = Mathf.Lerp(zu, zb, k == 2 ? Mathf.Sin(f * Mathf.PI * 0.5f) : f);
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        var w = AtR(z, skirt, sd * FlatAt(z) * wide);
                        shell.v.Add(w); shell.n.Add(Vector3.down); shell.uv.Add(new Vector2(w.x, w.z));
                    }
                }
                for (int i = 0; i < rows; i++) Face(shell, c + 2 * i, c + 2 * i + 1, c + 2 * i + 3, c + 2 * i + 2, Vector3.down);
            }
            // the face: a rim all round the oval, its reveal, and set back in it the wall of panels
            Band(shell, Mouth, 1f, 1f, 0f, 1f, 1f, RimWidth, Lean, (faceDir * RoofRise - Vector3.up * Lean).normalized, 0, Loop);
            Skin(shell, Mouth, zw, 3, false, 1f, 1f, RimWidth, Lean, NicheDepth, true, 0, Loop);
            {
                // the wall in upright strips between the reveal's floor and its arch
                var foot = AtR(zw, skirt, 0f);
                float hw = HalfAt(zw) - RimWidth, fl = FlatAt(zw), cxw = hw - fl, yb = skirt + RimWidth, ry = eq - yb, hr = RiseAt(zw) - RimWidth;
                float Crest(float x) => eq + hr * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (hw * hw)));
                float Trough(float x) { float d = (Mathf.Abs(x) - fl) / cxw; return d <= 0f ? yb : eq - ry * Mathf.Sqrt(Mathf.Max(0f, 1f - d * d)); }
                var xs = new List<float> { -fl, fl };
                for (int k = 0; k <= 64; k++) xs.Add(-hw * Mathf.Cos(Mathf.PI * k / 64f));
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k++)
                {
                    float xa = xs[k], xb = xs[k + 1];
                    if (xb - xa < 1e-4f) continue;
                    int c = panel.v.Count;
                    foreach (var w in new[] { AtR(zw, Trough(xa), xa), AtR(zw, Trough(xb), xb), AtR(zw, Crest(xb), xb), AtR(zw, Crest(xa), xa) })
                    {
                        panel.v.Add(w); panel.n.Add(faceDir); panel.uv.Add(new Vector2(Vector3.Dot(w - foot, right), w.y - skirt));
                    }
                    Face(panel, c, c + 1, c + 2, c + 3, faceDir);
                }
                // the joints between the nine panels, upright and 2.2 m apart
                for (int i = 0; i < 8; i++)
                {
                    float x = -7.7f + 2.2f * i, lo = Trough(x), top = Crest(x);
                    if (Mathf.Abs(x) >= hw - 0.3f || top - lo < 0.2f) continue;
                    dark.Box(AtR(zw + 0.012f, (lo + top) * 0.5f, x), q, new Vector3(0.025f, top - lo, 0.02f));
                }
            }

            // what carries the roof: two concrete piers between the tracks (photo seilbahn_04: a good metre wide),
            // and two pairs of slanting steel struts along either side
            concrete.Box(At(-9f, (floor + skirt) * 0.5f, 0f), q, new Vector3(1.3f, skirt - floor, 2.2f));
            concrete.Box(At(-25f, (floor + skirt) * 0.5f, 0f), q, new Vector3(1.2f, skirt - floor, 2.0f));
            foreach (float along in new[] { -13f, -30f })
                foreach (float side in new[] { -1f, 1f })
                {
                    var foot = At(along, floor, side * (HalfAt(Mirror(along)) * WideAt(Mirror(along)) - 3.1f));
                    concrete.Box(foot + Vector3.up * 0.15f, q, new Vector3(0.8f, 0.3f, 0.8f));
                    foreach (float o in new[] { -3.2f, 3.2f })
                        steel.Cone(foot + Vector3.up * 0.25f, At(along + o, skirt, side * (FlatAt(Mirror(along + o)) * WideAt(Mirror(along + o)) - 0.5f)), 0.16f, 0.13f, 14);
                }

            // rails under the carriages' wheels (at the track ropes' places), hung from posts on the inner side of each
            // track: every 3.3 m a post comes down from the soffit, a cross piece runs under the track below the grip,
            // and two struts carry the rails; round the back they follow the turn. The bullwheel at the back: a grooved
            // rim on eight spokes round a hub that rises into the drive housing let into the soffit (photo seilbahn_06).
            foreach (float side in new[] { -Gauge, Gauge })
            {
                float sg = Mathf.Sign(side), za = -StationLength, zb = Mouth, low = rope - 0.62f;
                foreach (float o in new[] { -TrackHalf, TrackHalf })
                    steel.Box(At((za + zb) * 0.5f, rope - RopeRadius - 0.07f, side + o), q, new Vector3(0.09f, 0.14f, zb - za));
                for (int i = 0; i <= 9; i++)
                {
                    float al = Mathf.Lerp(-6f, -StationLength + 0.5f, i / 9f);
                    steel.Box(At(al, (skirt + low) * 0.5f, side - sg * 0.9f), q, new Vector3(0.12f, skirt - low, 0.12f));
                    steel.Box(At(al, low, side - sg * 0.3f), q, new Vector3(1.32f, 0.10f, 0.10f));
                    foreach (float o in new[] { -TrackHalf, TrackHalf })
                        steel.Box(At(al, (low + rope - 0.14f) * 0.5f, side + o), q, new Vector3(0.06f, rope - 0.14f - low, 0.06f));
                }
            }
            // round the back: the rails follow the turn, carried like on the straight from posts on the inner side
            Vector3 Turn(float a, float rad, float y) { var w = back + right * (rad * Mathf.Cos(a)) - toLine * (rad * Mathf.Sin(a)); w.y = y; return w; }
            foreach (float rad in new[] { Gauge - TrackHalf, Gauge + TrackHalf })
            {
                const int n = 32;
                float y = rope - RopeRadius - 0.07f;
                for (int k = 0; k < n; k++)
                {
                    Vector3 a0 = Turn(Mathf.PI * k / n, rad, y), a1 = Turn(Mathf.PI * (k + 1) / n, rad, y);
                    steel.Box((a0 + a1) * 0.5f, Quaternion.LookRotation(a1 - a0), new Vector3(0.09f, 0.14f, (a1 - a0).magnitude + 0.01f));
                }
            }
            for (int k = 1; k < 6; k++)
            {
                float a = Mathf.PI * k / 6f, low = rope - 0.62f;
                var radial = Quaternion.LookRotation(Turn(a, 1f, 0f) - Turn(a, 0f, 0f));
                var post = Turn(a, Gauge - 0.9f, (skirt + low) * 0.5f);
                steel.Box(post, radial, new Vector3(0.12f, skirt - low, 0.12f));
                steel.Box(Turn(a, Gauge - 0.3f, low), radial, new Vector3(0.10f, 0.10f, 1.32f));
                foreach (float o in new[] { -TrackHalf, TrackHalf })
                    steel.Box(Turn(a, Gauge + o, (low + rope - 0.14f) * 0.5f), radial, new Vector3(0.06f, rope - 0.14f - low, 0.06f));
            }
            {
                float wy = rope - BullwheelDrop;
                var hub = new Vector3(back.x, wy, back.z);
                var rim = new List<Vector2> { new Vector2(Gauge - 0.30f, -0.08f), new Vector2(Gauge - 0.02f, -0.10f), new Vector2(Gauge + 0.03f, -0.07f),
                                              new Vector2(Gauge + 0.03f, -0.035f), new Vector2(Gauge - 0.01f, 0f), new Vector2(Gauge + 0.03f, 0.035f),
                                              new Vector2(Gauge + 0.03f, 0.07f), new Vector2(Gauge - 0.02f, 0.10f), new Vector2(Gauge - 0.30f, 0.08f) };
                Lathe(steel, hub, rim, 96, true);
                for (int k = 0; k < 8; k++)
                {
                    float a = Mathf.PI * 2f * (k + 0.5f) / 8f;
                    var d = right * Mathf.Cos(a) + toLine * Mathf.Sin(a);
                    steel.Cone(hub + d * 0.45f, hub + d * (Gauge - 0.3f), 0.09f, 0.07f, 10);
                }
                dark.Cylinder(hub + Vector3.down * 0.2f, 0.5f, skirt - wy + 0.2f, 32);
            }
            dark.Cylinder(new Vector3(back.x, rope + SoffitUp - 0.02f, back.z), Gauge + 0.35f, 0.08f, 48);   // the drive housing's disc, flush with the soffit: the carriages run under it

            // steel fences along the platform's edge (posts, two rails, upright bars): closed round the back, open at
            // the end towards the line where the cabins leave, with a gate's width left free on either long side
            {
                const float postEvery = 2.4f;
                Vector3 last = default, lastPost = default; bool run = false; float walked = 0f;
                for (int j = 0; j <= 720; j++)
                {
                    var o = Super(SlabA - 0.3f, SlabB - 0.3f, 6f, Mathf.PI * 2f * j / 720f);
                    float along = SlabC + o.y;
                    var w = At(along, floor, o.x);
                    bool open = along > Mouth + 1f || (along > -13.4f && along < -10.6f);
                    if (open) { if (run) { FencePanel(steel, lastPost, last); FencePost(steel, last); run = false; } continue; }
                    if (!run) { run = true; lastPost = w; walked = 0f; FencePost(steel, w); }
                    else
                    {
                        walked += (w - last).magnitude;
                        if (walked >= postEvery) { FencePanel(steel, lastPost, w); FencePost(steel, w); lastPost = w; walked = 0f; }
                    }
                    last = w;
                }
                if (run) { FencePanel(steel, lastPost, last); FencePost(steel, last); }
            }

            // the ground round the station: light, sandy gravel in rings from under the platform's edge outwards,
            // lying on the terrain; the last ring dips into the ground, so the gravel ends in a clean line
            {
                const int seg = 120;
                float[] ring = { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 0.93f, 1f, 1.035f };
                float[] lift = { 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.02f, -0.15f };
                int start = gravel.v.Count;
                for (int j = 0; j <= seg; j++)
                {
                    float t = Mathf.PI * 2f * j / seg;
                    var a = Super(SlabA - 0.4f, SlabB - 0.4f, 6f, t); var b = Super(ApronA, ApronB, 4f, t);
                    for (int k = 0; k < ring.Length; k++)
                    {
                        var o = Vector2.LerpUnclamped(a, b, ring[k]);
                        var w = At(SlabC + o.y, 0f, o.x);
                        w.y = terrainAt(w) + lift[k];
                        gravel.v.Add(w); gravel.n.Add(Vector3.up); gravel.uv.Add(new Vector2(w.x, w.z));
                    }
                }
                for (int j = 0; j < seg; j++)
                    for (int k = 0; k + 1 < ring.Length; k++)
                    {
                        int i0 = start + j * ring.Length + k, i1 = i0 + ring.Length;
                        Face(gravel, i0, i1, i1 + 1, i0 + 1, Vector3.up);
                    }
            }
        }

        const float FenceHeight = 1.5f;

        static void FencePost(Denkmal.MeshB steel, Vector3 foot) =>
            steel.Box(foot + Vector3.up * (FenceHeight * 0.5f + 0.03f), Quaternion.identity, new Vector3(0.07f, FenceHeight + 0.06f, 0.07f));

        /// <summary>A fence panel between two posts: a rail at the top and one near the ground, upright bars between them.</summary>
        static void FencePanel(Denkmal.MeshB steel, Vector3 a, Vector3 b)
        {
            float len = (b - a).magnitude;
            if (len < 0.2f) return;
            var rot = Quaternion.LookRotation((b - a) / len);
            foreach (float y in new[] { 0.12f, FenceHeight })
                steel.Box((a + b) * 0.5f + Vector3.up * y, rot, new Vector3(0.04f, 0.05f, len));
            int bars = Mathf.Max(1, Mathf.RoundToInt(len / 0.13f));
            for (int i = 1; i < bars; i++)
                steel.Box(Vector3.Lerp(a, b, (float)i / bars) + Vector3.up * ((0.12f + FenceHeight) * 0.5f), rot, new Vector3(0.016f, FenceHeight - 0.12f, 0.016f));
        }

        /// <summary>A point on a rounded rectangle (superellipse of the 4th degree) and the outward direction there.</summary>
        static Vector2 Oval(float a, float b, float t, out Vector2 outward)
        {
            float c = Mathf.Cos(t), sn = Mathf.Sin(t);
            float x = a * Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)), z = b * Mathf.Sign(sn) * Mathf.Sqrt(Mathf.Abs(sn));
            outward = new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(x / a), 3f) / a, Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(z / b), 3f) / b).normalized;
            return new Vector2(x, z);
        }

        /// <summary>Two triangles over four corners in order round the face, wound to face along <paramref name="outward"/>.</summary>
        static void Face(Denkmal.MeshB m, int i0, int i1, int i2, int i3, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(m.v[i1] - m.v[i0], m.v[i2] - m.v[i0]), outward) > 0f)
            { m.t.Add(i0); m.t.Add(i1); m.t.Add(i2); m.t.Add(i0); m.t.Add(i2); m.t.Add(i3); }
            else { m.t.Add(i0); m.t.Add(i2); m.t.Add(i1); m.t.Add(i0); m.t.Add(i3); m.t.Add(i2); }
        }

        /// <summary>
        /// A tower as it stands (photos seilbahn_05, _07): one slender lattice mast of steel tubes between the two
        /// tracks, four legs drawing together towards the top, rings and crossed braces in every panel. Its head is
        /// lattice as well: a cross arm of three chords with a zigzag of struts, and under either end a frame of
        /// tubes that carries the two rope shoes of a track.
        /// </summary>
        static void Tower(Denkmal.MeshB steel, Denkmal.MeshB concrete, Vector3 top, Vector3 u, Vector3 r, float ground)
        {
            var q = Quaternion.LookRotation(u);
            float rope = top.y, beamY = rope + 4.6f, h = beamY - ground;
            var axis = new Vector3(top.x, 0f, top.z);
            // half widths across and along the line: slim where the cabins pass (they hang 1.3 m wide at 4.2 m from the axis)
            const float topR = 1.05f, topU = 1.1f;
            float botR = Mathf.Min(topR + 0.075f * h, 3.2f), botU = topU + 0.11f * h;
            Vector3 Leg(int k, float t)
            {
                float sr = k == 0 || k == 3 ? -1f : 1f, su = k < 2 ? -1f : 1f;
                return axis + r * (sr * Mathf.Lerp(botR, topR, t)) + u * (su * Mathf.Lerp(botU, topU, t)) + Vector3.up * (ground + t * h);
            }
            int panels = Mathf.Max(2, Mathf.RoundToInt(h / 4.5f));
            for (int k = 0; k < 4; k++)
            {
                var foot = Leg(k, 0f);
                concrete.Box(foot + Vector3.down * 0.5f, q, new Vector3(1.4f, 1.8f, 1.4f));
                steel.Cone(foot + Vector3.down * 0.3f, Leg(k, 1f), 0.20f, 0.15f, 12);
                for (int i = 0; i < panels; i++)
                {
                    float t0 = (float)i / panels, t1 = (i + 1f) / panels;
                    int k2 = (k + 1) % 4;
                    steel.Cone(Leg(k, t0), Leg(k2, t1), 0.065f, 0.065f, 8);
                    steel.Cone(Leg(k2, t0), Leg(k, t1), 0.065f, 0.065f, 8);
                    steel.Cone(Leg(k, t1), Leg(k2, t1), 0.08f, 0.08f, 8);
                }
            }
            // the cross arm: two lower chords beside the mast's head, one upper chord over its middle, struts in a zigzag
            float reach = Gauge + 1.35f, lowY = beamY - 0.1f, highY = beamY + 1.25f;
            const float half = 1.1f;                       // the lower chords' distance from the axis, along the line
            Vector3 Low(float across, float sgn) => axis + r * across + u * (sgn * half) + Vector3.up * lowY;
            Vector3 High(float across) => axis + r * across + Vector3.up * (highY - 0.55f * Mathf.Abs(across) / reach);
            foreach (float sgn in new[] { -1f, 1f })
                steel.Capsule(Low(-reach, sgn), Low(reach, sgn), 0.11f, 0.11f, 10);
            steel.Capsule(High(-reach + 0.9f), High(reach - 0.9f), 0.10f, 0.10f, 10);
            const int bays = 8;
            for (int i = 0; i <= bays; i++)
            {
                float x0 = Mathf.Lerp(-reach, reach, (float)i / bays);
                steel.Cone(Low(x0, -1f), Low(x0, 1f), 0.055f, 0.055f, 8);                       // ties between the lower chords
                if (i == bays) break;
                float x1 = Mathf.Lerp(-reach, reach, (i + 1f) / bays), xm = Mathf.Clamp((x0 + x1) * 0.5f, -reach + 0.9f, reach - 0.9f);
                foreach (float sgn in new[] { -1f, 1f })
                {
                    steel.Cone(Low(x0, sgn), High(xm), 0.055f, 0.055f, 8);
                    steel.Cone(High(xm), Low(x1, sgn), 0.055f, 0.055f, 8);
                }
                steel.Cone(Low(x0, i % 2 == 0 ? -1f : 1f), Low(x1, i % 2 == 0 ? 1f : -1f), 0.045f, 0.045f, 6);   // wind bracing
            }
            foreach (float side in new[] { -1f, 1f })
            {
                // the rope shoes of a track hang from the inner side only (3S): the cabins' hangers pass outside the
                // shoes, the carriage runs over them. At either end of the shoes a hanger of two tubes comes down from
                // the arm's lower chords inside the track, carries a cross beam under the track well below the haul
                // rope, and posts from that beam hold the two shoes under the track ropes.
                Vector3 X(float across, float along, float y) { var s0 = axis + r * (side * (Gauge + across)) + u * along; s0.y = y; return s0; }
                float beamLow = rope - 0.70f;
                foreach (float a in new[] { -2.2f, 2.2f })
                {
                    float sg = Mathf.Sign(a);
                    foreach (float da in new[] { -0.25f, 0.25f })
                        steel.Cone(X(-0.95f, a + da, beamLow), Low(side * (Gauge - 0.95f), sg) + u * da, 0.065f, 0.065f, 10);
                    steel.Capsule(X(-1.05f, a, beamLow), X(0.42f, a, beamLow), 0.075f, 0.075f, 10);
                    foreach (float o in new[] { -TrackHalf, TrackHalf })
                        steel.Cone(X(o, a, beamLow), X(o, a, rope - 0.24f), 0.055f, 0.055f, 10);
                }
                // crossed braces between the two hangers, in the inner plane
                steel.Cone(X(-0.95f, -2.2f, beamLow), Low(side * (Gauge - 0.95f), 1f), 0.04f, 0.04f, 8);
                steel.Cone(X(-0.95f, 2.2f, beamLow), Low(side * (Gauge - 0.95f), -1f), 0.04f, 0.04f, 8);
                steel.Cone(X(-0.95f, -2.2f, beamLow), X(-0.95f, 2.2f, beamLow), 0.05f, 0.05f, 8);
                // the shoes: a curved steel beam under each track rope, its top just under the rope
                foreach (float o in new[] { -TrackHalf, TrackHalf })
                {
                    const int n = 12;
                    for (int k = 0; k < n; k++)
                    {
                        float a0 = Mathf.Lerp(-3.3f, 3.3f, (float)k / n), a1 = Mathf.Lerp(-3.3f, 3.3f, (k + 1f) / n);
                        float y0 = rope - RopeRadius - 0.09f - 0.012f * a0 * a0, y1 = rope - RopeRadius - 0.09f - 0.012f * a1 * a1;
                        var p0 = X(o, a0, y0); var p1 = X(o, a1, y1);
                        steel.Box((p0 + p1) * 0.5f, Quaternion.LookRotation(p1 - p0), new Vector3(0.14f, 0.18f, (p1 - p0).magnitude + 0.01f));
                    }
                }
            }
        }

        /// <summary>A body of revolution round the upright axis through c: profile (radius, height), closed round the profile if asked.</summary>
        static void Lathe(Denkmal.MeshB mb, Vector3 c, List<Vector2> prof, int seg, bool closeProfile)
        {
            int np = prof.Count, start = mb.v.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = Mathf.PI * 2f * k / seg;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j < np; j++)
                {
                    var pr = prof[j];
                    var tan = prof[(j + 1) % np] - prof[(j - 1 + np) % np];
                    var n2 = new Vector2(tan.y, -tan.x).normalized;      // outwards for a profile running round counter-clockwise in (r, y)
                    mb.v.Add(c + d * pr.x + Vector3.up * pr.y);
                    mb.n.Add((d * n2.x + Vector3.up * n2.y).normalized);
                    mb.uv.Add(new Vector2(a * pr.x, pr.y));
                }
            }
            int jj = closeProfile ? np : np - 1;
            for (int k = 0; k < seg; k++)
                for (int j = 0; j < jj; j++)
                {
                    int i0 = start + k * np + j, i1 = start + (k + 1) * np + j, i2 = start + (k + 1) * np + (j + 1) % np, i3 = start + k * np + (j + 1) % np;
                    Face(mb, i0, i1, i2, i3, mb.n[i0] + mb.n[i2]);
                }
        }

        /// <summary>Round tube along a polyline.</summary>
        static void Tube(Denkmal.MeshB mb, List<Vector3> pts, float radius)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
                if ((pts[i + 1] - pts[i]).sqrMagnitude > 1e-4f) mb.Cone(pts[i], pts[i + 1], radius, radius, 6);
        }

        /// <summary>
        /// A rope as one smooth tube along a polyline: rings carried along by parallel transport (no twist), normals
        /// straight out from the axis, so it shades round from close by; uv x along the rope in metres, y round it.
        /// </summary>
        static void RopeTube(Denkmal.MeshB mb, List<Vector3> pts, float radius, int sides)
        {
            var p = new List<Vector3>();
            foreach (var q in pts) if (p.Count == 0 || (q - p[p.Count - 1]).sqrMagnitude > 1e-4f) p.Add(q);
            if (p.Count < 2) return;
            var t0 = (p[1] - p[0]).normalized;
            var nrm = Vector3.Cross(t0, Mathf.Abs(t0.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            int start = mb.v.Count, ring = sides + 1;
            float along = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                var t = (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                nrm = (nrm - t * Vector3.Dot(nrm, t)).normalized;
                var bin = Vector3.Cross(t, nrm);
                for (int k = 0; k <= sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    var d = nrm * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    mb.v.Add(p[i] + d * radius); mb.n.Add(d); mb.uv.Add(new Vector2(along, (float)k / sides));
                }
                if (i + 1 < p.Count) along += Vector3.Distance(p[i], p[i + 1]);
            }
            for (int i = 0; i + 1 < p.Count; i++)
                for (int k = 0; k < sides; k++)
                {
                    int i0 = start + i * ring + k, i1 = i0 + ring, i2 = i1 + 1, i3 = i0 + 1;
                    Face(mb, i0, i1, i2, i3, mb.n[i0] + mb.n[i2]);
                }
        }

        /// <summary>
        /// The cabin, origin on the rope (photos seilbahn_00, _09): the carriage, a curved hanger and a rounded
        /// cabin for 35 people, dark glass all round between a black roof and a silver lower body.
        /// </summary>
        static Mesh CabinMesh(string folder)
        {
            var body = new Denkmal.MeshB(); var glass = new Denkmal.MeshB(); var steel = new Denkmal.MeshB(); var dark = new Denkmal.MeshB();
            var id = Quaternion.identity;
            // carriage with its wheel sets on the two track ropes, the grip below
            steel.Box(new Vector3(0f, 0.3f, 0f), id, new Vector3(1.0f, 0.45f, 4.6f));
            foreach (float z in new[] { -1.7f, 1.7f })
                foreach (float x in new[] { -0.3f, 0.3f })
                    steel.Box(new Vector3(x, 0.05f, z), id, new Vector3(0.18f, 0.5f, 1.1f));
            steel.Box(new Vector3(0f, -0.25f, 0f), id, new Vector3(0.3f, 0.6f, 0.6f));
            // the hanger: down from the grip, out in a bow and back in over the roof's middle
            float top = -(CabinDrop - 2.6f);
            // the bow as drawn for a hanger of 3.45 m, drawn together to this one's length
            float sh = (top + 0.1f + 0.45f) / -3.45f;
            Vector3 Bow(float y, float z) => new Vector3(0f, -0.45f + (y + 0.45f) * sh, z * Mathf.Lerp(1f, sh, 0.4f));
            var neck = new[]
            {
                Bow(-0.45f, 0f), Bow(-1.0f, -0.12f), Bow(-1.7f, -0.42f), Bow(-2.5f, -0.6f),
                Bow(-3.1f, -0.52f), Bow(-3.55f, -0.28f), new Vector3(0f, top + 0.1f, 0f)
            };
            for (int i = 0; i + 1 < neck.Length; i++)
                steel.Capsule(neck[i], neck[i + 1], Mathf.Lerp(0.10f, 0.15f, (float)i / (neck.Length - 2)), Mathf.Lerp(0.10f, 0.15f, (i + 1f) / (neck.Length - 2)), 10);
            steel.Box(new Vector3(0f, top + 0.06f, 0f), id, new Vector3(1.3f, 0.12f, 0.5f));
            // the cabin: rounded in plan, bulging a little at the windows' sill
            const float hw = 1.28f, hl = 2.0f;
            Hull(dark, hw, hl, new[] { new Vector2(top, 0.80f), new Vector2(top - 0.10f, 0.93f), new Vector2(top - 0.32f, 0.985f) }, true, false);
            Hull(glass, hw, hl, new[] { new Vector2(top - 0.32f, 0.985f), new Vector2(top - 1.0f, 1.0f), new Vector2(top - 1.72f, 1.0f) }, false, false);
            Hull(dark, hw, hl, new[] { new Vector2(top - 1.72f, 1.005f), new Vector2(top - 1.84f, 1.005f) }, false, false);
            Hull(body, hw, hl, new[] { new Vector2(top - 1.84f, 1.01f), new Vector2(top - 2.2f, 0.99f), new Vector2(top - 2.48f, 0.93f), new Vector2(top - 2.6f, 0.80f) }, false, true);
            // window posts: two beside the doors on either long side, one at every rounded corner
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -0.7f, 0.7f })
                    dark.Box(new Vector3(x * (hw - 0.01f), top - 1.02f, z), id, new Vector3(0.05f, 1.42f, 0.08f));
                foreach (float z in new[] { -1f, 1f })
                    dark.Box(new Vector3(x * hw * 0.845f, top - 1.02f, z * hl * 0.845f), Quaternion.Euler(0f, -x * z * 33f, 0f), new Vector3(0.06f, 1.42f, 0.10f));
            }
            return ToMesh("SeilbahnKabine", folder, body, glass, steel, dark);
        }

        /// <summary>
        /// A rounded hull: rings of the rounded rectangle <paramref name="a"/> x <paramref name="b"/> (half sizes),
        /// each row a height (x) and a scale of the ring (y), from the top row down; optionally closed at either end.
        /// </summary>
        static void Hull(Denkmal.MeshB m, float a, float b, Vector2[] rows, bool capTop, bool capBottom)
        {
            const int seg = 48;
            int start = m.v.Count, n = rows.Length;
            for (int j = 0; j <= seg; j++)
            {
                float t = Mathf.PI * 2f * j / seg;
                for (int k = 0; k < n; k++)
                {
                    var o = Oval(a * rows[k].y, b * rows[k].y, t, out var dir);
                    var d = rows[Mathf.Min(k + 1, n - 1)] - rows[Mathf.Max(k - 1, 0)];      // (height, scale) down the hull
                    var pn = new Vector2(-d.x, d.y * a).normalized;                            // outwards, and up where the hull widens downwards
                    m.v.Add(new Vector3(o.x, rows[k].x, o.y));
                    m.n.Add(new Vector3(dir.x * pn.x, pn.y, dir.y * pn.x).normalized);
                    m.uv.Add(new Vector2(j * 0.25f, rows[k].x));
                }
            }
            for (int j = 0; j < seg; j++)
                for (int k = 0; k + 1 < n; k++)
                {
                    int i0 = start + j * n + k, i1 = i0 + n, i2 = i1 + 1, i3 = i0 + 1;
                    Face(m, i0, i1, i2, i3, m.n[i0] + m.n[i2]);
                }
            foreach (bool top in new[] { true, false })
            {
                if (top ? !capTop : !capBottom) continue;
                int c = m.v.Count, row = top ? 0 : n - 1;
                var nn = top ? Vector3.up : Vector3.down;
                m.v.Add(new Vector3(0f, rows[row].x, 0f)); m.n.Add(nn); m.uv.Add(Vector2.zero);
                for (int j = 0; j <= seg; j++) { var p = m.v[start + j * n + row]; m.v.Add(p); m.n.Add(nn); m.uv.Add(new Vector2(p.x, p.z)); }
                for (int j = 0; j < seg; j++)
                {
                    int i0 = c + 1 + j, i1 = c + 2 + j;
                    if (Vector3.Dot(Vector3.Cross(m.v[i0] - m.v[c], m.v[i1] - m.v[c]), nn) > 0f) { m.t.Add(c); m.t.Add(i0); m.t.Add(i1); }
                    else { m.t.Add(c); m.t.Add(i1); m.t.Add(i0); }
                }
            }
        }

        static Mesh ToMesh(string name, string folder, params Denkmal.MeshB[] parts)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var tris = new List<List<int>>();
            foreach (var part in parts)
            {
                int b = v.Count;
                v.AddRange(part.v); n.AddRange(part.n); uv.AddRange(part.uv);
                var t = new List<int>(part.t.Count);
                foreach (int i in part.t) t.Add(i + b);
                tris.Add(t);
            }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{folder}/{name}.asset");
            return mesh;
        }

        /// <summary>
        /// The haul rope's six strands as a normal map: one strand per tile, laid diagonally; the rope's uv (x along
        /// in metres, y once round) is tiled so that a strand turns once round the rope in 0.32 m (lay length, about
        /// 6.5 times the diameter, estimated).
        /// </summary>
        static Material RopeStrands(Material m, string folder)
        {
            const int N = 64; const float Lay = 0.32f;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = "Seilbahn_Litzen", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color[N * N];
            float H(float x, float y) { float f = Mathf.Repeat(y - x, 1f) * 2f - 1f; return Mathf.Sqrt(Mathf.Max(0f, 1f - f * f)); }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N, e = 1f / N;
                    float dx = (H(u + e, v) - H(u - e, v)) * 0.35f, dy = (H(u, v + e) - H(u, v - e)) * 0.35f;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            tex.SetPixels(px); tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, $"{folder}/Seilbahn_Litzen.asset");
            m.SetTexture("_BumpMap", tex);
            m.SetTextureScale("_BumpMap", new Vector2(6f / Lay, 6f));
            m.SetTextureScale("_BaseMap", new Vector2(6f / Lay, 6f));
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        struct Mats { public Material steel, glass, concrete, rope, haul, cabin, cabinDark, shell, gravel, panel; }

        static Mats Materials(string folder)
        {
            Material Make(string name, Color c, float smooth, float metal, string scan = null, float tile = 1f)
            {
                var m = SceneBuilder.SaveMat(name, c, smooth, null, null, folder);
                m.SetFloat("_Metallic", metal);
                if (scan != null)
                {
                    // a photo scan of the metal, in its real size (the meshes' uv are metres)
                    var albedo = StreetImporter.LoadCc0(scan + "_Color.jpg", false);
                    var normal = StreetImporter.LoadCc0(scan + "_Normal.jpg", true);
                    if (albedo != null) { m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", Vector2.one / tile); }
                    if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
                }
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }
            return new Mats
            {
                // galvanised steel: grey, matt (the scan Metal009 is brushed steel of mid grey, 0.29 linear; the tints are
                // sRGB values, 1.19 and 1.32 lift it by 1.5 and 1.9)
                steel = Make("Seilbahn_Stahl", new Color(1.19f, 1.20f, 1.22f), 0.32f, 0.45f, "Metal009", 1.2f),
                glass = Make("Seilbahn_Glas", new Color(0.035f, 0.04f, 0.045f), 0.93f, 0.25f),
                // fair-faced concrete and the sandy gravel round the stations: photo scans in their real size
                concrete = StreetImporter.SurfaceMaterial("seilbahn_beton", folder, StreetImporter.Noise(folder)),
                gravel = StreetImporter.SurfaceMaterial("seilbahn_kies", folder, StreetImporter.Noise(folder)),
                // the shell roofs: silver-white coated metal sheets (the same scan, lifted to a light silver)
                shell = Make("Seilbahn_Schale", new Color(1.32f, 1.325f, 1.34f), 0.55f, 0.5f, "Metal009", 2.4f),
                // the panels in the roof's face: perforated sheets of a warm grey-brown (the scan SheetMetal004's holes
                // in the brushed steel of Metal009, 0.21 linear; the tint lifts red by 1.5 and lowers blue to 0.8)
                panel = Make("Seilbahn_Paneel", new Color(1.19f, 1.08f, 0.91f), 0.30f, 0.3f, "SheetMetal004", 0.8f),
                // track ropes: full locked coil, smooth and dark with a metal sheen; the haul rope: stranded, a little
                // lighter and rougher (the strands as a normal map along the rope, uv x in metres)
                rope = Make("Seilbahn_Seil", new Color(0.20f, 0.20f, 0.21f), 0.62f, 0.85f),
                haul = RopeStrands(Make("Seilbahn_Zugseil", new Color(0.30f, 0.30f, 0.31f), 0.45f, 0.8f), folder),
                // the cabins: silver lower body, black roof and window posts
                cabin = Make("Seilbahn_Kabine", new Color(0.66f, 0.67f, 0.69f), 0.62f, 0.6f),
                cabinDark = Make("Seilbahn_KabineDunkel", new Color(0.035f, 0.035f, 0.04f), 0.55f, 0.2f),
            };
        }
    }
}
