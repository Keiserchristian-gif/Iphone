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
            StationBuilding(steel, shell, concrete, gravel, panel, dark, P(0), Flat(P(1) - P(0)), p[0].ground, Ground);
            StationBuilding(steel, shell, concrete, gravel, panel, dark, P(m - 1), Flat(P(m - 2) - P(m - 1)), p[m - 1].ground, Ground);
            for (int i = 1; i < m - 1; i++) Tower(steel, concrete, P(i), u, r, p[i].ground);

            var rope = new Denkmal.MeshB();
            foreach (float side in new[] { -1f, 1f })
                foreach (float off in new[] { -0.3f, 0.3f })
                {
                    var pts = new List<Vector3>();
                    foreach (var q in line) pts.Add(q + r * (side * Gauge + off));
                    Tube(rope, pts, 0.035f);
                }
            var haul = new List<Vector3>();
            foreach (var q in loop) haul.Add(q + Vector3.down * 0.45f);
            haul.Add(haul[0]);
            Tube(rope, haul, 0.025f);

            var root = new GameObject("Rheinseilbahn");
            var mats = Materials(folder);
            var bau = ToMesh("SeilbahnBauwerke", folder, steel, shell, concrete, gravel, panel, dark);
            var go = new GameObject("Stationen und Stützen"); go.isStatic = true;
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = bau;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.steel, mats.shell, mats.concrete, mats.gravel, mats.panel, mats.cabinDark };
            go.AddComponent<MeshCollider>().sharedMesh = bau;

            var ropeMesh = ToMesh("SeilbahnSeile", folder, rope);
            var rg = new GameObject("Seile"); rg.isStatic = true;
            rg.transform.SetParent(root.transform, false);
            rg.AddComponent<MeshFilter>().sharedMesh = ropeMesh;
            var rr = rg.AddComponent<MeshRenderer>(); rr.sharedMaterial = mats.rope;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // thin capsules round each track, so a drone that hits the ropes crashes
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i + 1 < line.Count; i += 4)
                {
                    var a = line[i] + r * side * Gauge; var b = line[Mathf.Min(i + 4, line.Count - 1)] + r * side * Gauge;
                    var cg = new GameObject("Seil"); cg.isStatic = true;
                    cg.transform.SetParent(rg.transform, false);
                    cg.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, b - a));
                    var cc = cg.AddComponent<CapsuleCollider>();
                    cc.direction = 1; cc.radius = 0.4f; cc.height = (b - a).magnitude + 0.8f;
                }

            // ---------------- cabins
            var cabinMesh = CabinMesh(folder);
            var gondeln = root.AddComponent<Gondeln>();
            gondeln.loop = loop.ToArray();
            gondeln.inStation = station.ToArray();
            gondeln.cabins = new Rigidbody[Cabins];
            for (int i = 0; i < Cabins; i++)
            {
                var c = new GameObject($"Kabine {i + 1}");
                c.transform.SetParent(root.transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = cabinMesh;
                c.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.cabin, mats.glass, mats.steel, mats.cabinDark };
                var bc = c.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, -(CabinDrop - 1.35f), 0f); bc.size = new Vector3(2.6f, 2.7f, 4.0f);
                var hb = c.AddComponent<BoxCollider>();
                float hang = CabinDrop - 2.6f;          // the hanger, from the carriage down to the cabin's roof
                hb.center = new Vector3(0f, 0.1f - hang * 0.5f, 0f); hb.size = new Vector3(0.4f, hang + 0.2f, 4.6f);
                var rb = c.AddComponent<Rigidbody>();
                rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
                gondeln.cabins[i] = rb;
            }
            gondeln.Prepare();
            for (int i = 0; i < Cabins; i++)
            {
                gondeln.Sample(gondeln.Period * i / Cabins, out var pos, out var d);
                d.y = 0f;
                gondeln.cabins[i].transform.SetPositionAndRotation(pos, Quaternion.LookRotation(d.sqrMagnitude > 1e-6f ? d : u));
            }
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
        const float RoofC = ShellRear * 0.5f;         // the roof oval's middle on the axis
        const float Mouth = -4.5f;                    // the roof ends here, cut straight and open towards the line
        const float DomeRise = 4.2f, RimWidth = 0.4f, NicheDepth = 2.8f, Lean = 1.6f;
        const float SkirtIn = Gauge + 1.7f;           // the deck's deep rim begins this far from the axis: outside the cabins
        const float SkirtDrop = 1.3f;                 // its underside below the rope: the height of the hall's opening

        /// <summary>A point on a superellipse of degree <paramref name="deg"/> with the half axes a and b.</summary>
        static Vector2 Super(float a, float b, float deg, float t)
        {
            float c = Mathf.Cos(t), sn = Mathf.Sin(t), e = 2f / deg;
            return new Vector2(a * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), b * Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), e));
        }

        /// <summary>
        /// The station as it stands (photos seilbahn_04 from the line's side, seilbahn_07 from below): at ground level,
        /// a platform with no plinth and no steps, fenced with steel bars; over it a deck on a concrete core and
        /// slanting steel struts. Along either side the deck is a deep band with a flat underside four metres over the
        /// platform; between the two bands, over the tracks, it is thin and the rails hang under it (the carriages
        /// and the hangers run up between the bands). On the deck the roof, a shell of silver sheets in three lapping
        /// scales, closed round the back and cut open towards the line: a thin rim round a deep niche lined with
        /// panels. Round the platform light sandy gravel, lying on the terrain.
        /// </summary>
        static void StationBuilding(Denkmal.MeshB steel, Denkmal.MeshB shell, Denkmal.MeshB concrete, Denkmal.MeshB gravel,
                                    Denkmal.MeshB panel, Denkmal.MeshB dark, Vector3 node, Vector3 toLine, float level, Func<Vector3, float> terrainAt)
        {
            var q = Quaternion.LookRotation(toLine);
            var right = q * Vector3.right;
            float rope = node.y;
            var front = node + toLine * 12f;
            var back = front - toLine * StationLength;
            // the deck lies over the bullwheel, which turns over the carriages
            float floor = level + SlabTop, ceil = rope + 1.2f, deck = ceil + 0.3f;
            // the shell springs from the height of the hall's opening (photo seilbahn_04: one flat oval from the lip
            // over the cabins to the crown), the deck lies inside it
            float skirt = rope - SkirtDrop, stilt = deck - skirt, zw = Mouth - NicheDepth;

            Vector3 At(float along, float y, float side) { var c = front + toLine * along + right * side; c.y = y; return c; }
            Vector2 Plan(float along, float side) { var c = At(along, 0f, side); return new Vector2(c.x, c.z); }
            float HalfAt(float z) { float u = Mathf.Abs((z - RoofC) / ShellB); return u >= 1f ? 0f : ShellA * Mathf.Pow(1f - u * u * u * u, 0.25f); }
            float RiseAt(float z) { float u = Mathf.Clamp01((Mouth - z) / (Mouth - ShellRear)); return stilt + DomeRise * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u * u * u)); }
            // half the width inside the shell at a height
            float Inner(float z, float y) { float d = (y - skirt) / RiseAt(z); return d >= 1f ? 0f : HalfAt(z) * Mathf.Sqrt(1f - d * d) - 0.08f; }

            // the platform, reaching into the ground
            var slab = new List<Vector2>();
            for (int j = 0; j < 72; j++) { var o = Super(SlabA, SlabB, 6f, Mathf.PI * 2f * j / 72f); slab.Add(Plan(SlabC + o.y, o.x)); }
            concrete.Prism(slab, level - 8f, floor);

            // the deck: as wide as the shell is at its height, from behind the niche's back wall
            var roof = new List<Vector2>();
            const int Round = 36;
            var rows = new List<float>();
            for (int i = 0; i <= Round; i++)
            {
                float z = Mathf.Lerp(zw - 0.05f, ShellRear + 0.02f, Mathf.Sin(Mathf.PI * 0.5f * i / Round));
                if (Inner(z, deck + 0.1f) > 0.3f) rows.Add(z);
            }
            foreach (float z in rows) roof.Add(Plan(z, Inner(z, deck + 0.1f)));
            for (int i = rows.Count - 1; i >= 0; i--) roof.Add(Plan(rows[i], -Inner(rows[i], deck + 0.1f)));
            shell.Prism(roof, ceil, deck);
            // the underside of an outline (a prism has none)
            void Underside(List<Vector2> outline, float y)
            {
                int c = steel.v.Count;
                var mid2 = Vector2.zero;
                foreach (var o in outline) mid2 += o / outline.Count;
                var mid = new Vector3(mid2.x, y, mid2.y);
                steel.v.Add(mid); steel.n.Add(Vector3.down); steel.uv.Add(mid2);
                foreach (var o in outline) { steel.v.Add(new Vector3(o.x, y, o.y)); steel.n.Add(Vector3.down); steel.uv.Add(o); }
                for (int i = 0; i < outline.Count; i++)
                {
                    int i0 = c + 1 + i, i1 = c + 1 + (i + 1) % outline.Count;
                    if (Vector3.Cross(steel.v[i0] - mid, steel.v[i1] - mid).y < 0f) { steel.t.Add(c); steel.t.Add(i0); steel.t.Add(i1); }
                    else { steel.t.Add(c); steel.t.Add(i1); steel.t.Add(i0); }
                }
            }
            Underside(roof, ceil);
            // the soffit (photo seilbahn_07: flat, of panels), open between the tracks where the hangers pass; the
            // slot has walls up to the deck, and the niche a floor with a thin lip
            float zIn = -StationLength - SkirtIn;
            foreach (float sd in new[] { -1f, 1f })
            {
                var soffit = new List<Vector2>();
                float zEnd = RoofC - ShellB * Mathf.Pow(1f - Mathf.Pow(SkirtIn / ShellA, 4f), 0.25f);     // where the oval is as narrow as the slot
                for (int i = 0; i <= Round; i++) { float z = Mathf.Lerp(Mouth, zEnd, Mathf.Sin(Mathf.PI * 0.5f * i / Round)); soffit.Add(Plan(z, sd * Mathf.Max(SkirtIn, HalfAt(z)))); }
                soffit.Add(Plan(Mouth, sd * SkirtIn));
                Underside(soffit, skirt);
                shell.Box(At((zw - 0.05f + zIn) * 0.5f, (skirt + ceil) * 0.5f, sd * (SkirtIn + 0.15f)), q, new Vector3(0.3f, ceil - skirt, zw - 0.05f - zIn));
                var lip = new List<Vector2>
                {
                    Plan(Mouth, sd * SkirtIn), Plan(Mouth, sd * (HalfAt(Mouth) - 0.05f)), Plan(zw, sd * (HalfAt(zw) - 0.05f)), Plan(zw, sd * SkirtIn)
                };
                shell.Prism(lip, skirt - 0.02f, skirt + 0.05f);
            }
            {
                // and behind the bullwheel
                var soffit = new List<Vector2>();
                for (int i = 0; i <= 12; i++)
                {
                    float x = Mathf.Lerp(-SkirtIn, SkirtIn, i / 12f);
                    soffit.Add(Plan(RoofC - ShellB * Mathf.Pow(1f - Mathf.Pow(x / ShellA, 4f), 0.25f), x));
                }
                soffit.Add(Plan(zIn, SkirtIn)); soffit.Add(Plan(zIn, -SkirtIn));
                Underside(soffit, skirt);
                shell.Box(At(zIn - 0.15f, (skirt + ceil) * 0.5f, 0f), q, new Vector3(2f * SkirtIn + 0.6f, ceil - skirt, 0.3f));
            }

            // the shell: a vault of half ellipses from the soffit's edge. inset draws it in (the inner face), lean tips the
            // open end forward at the top, fading out over reach metres behind it
            const int Arc = 32;
            var heart = At(RoofC, skirt, 0f);
            Vector3 OnVault(float z, float theta, float grow, float inset, float lean)
            {
                float h = Mathf.Max(0.02f, HalfAt(z) - inset), r = Mathf.Max(0.02f, RiseAt(z) * grow - inset), sn = Mathf.Sin(theta);
                return At(z + lean * sn, skirt + r * sn, h * Mathf.Cos(theta));
            }
            void Vault(Denkmal.MeshB m, float za, float zb, int rowCount, bool dense, float grow, float inset, float lean, float reach, bool inside)
            {
                int start = m.v.Count, cols = Arc + 1;
                for (int i = 0; i <= rowCount; i++)
                {
                    float f = (float)i / rowCount;
                    float z = Mathf.Lerp(za, zb, dense ? Mathf.Sin(f * Mathf.PI * 0.5f) : f);
                    float ln = lean * Mathf.Clamp01(1f - (za - z) / reach);
                    for (int k = 0; k <= Arc; k++)
                    {
                        float th = Mathf.PI * k / Arc;
                        m.v.Add(OnVault(z, th, grow, inset, ln)); m.n.Add(Vector3.up); m.uv.Add(new Vector2(ShellA * th, z));
                    }
                }
                for (int i = 0; i <= rowCount; i++)
                    for (int k = 0; k <= Arc; k++)
                    {
                        int c = start + i * cols + k;
                        var dz = m.v[start + Mathf.Min(i + 1, rowCount) * cols + k] - m.v[start + Mathf.Max(i - 1, 0) * cols + k];
                        var dk = m.v[start + i * cols + Mathf.Min(k + 1, Arc)] - m.v[start + i * cols + Mathf.Max(k - 1, 0)];
                        var nn = Vector3.Cross(dz, dk);
                        if (nn.sqrMagnitude < 1e-10f) nn = m.v[c] - heart;
                        nn.Normalize();
                        if (Vector3.Dot(nn, m.v[c] - heart) < 0f) nn = -nn;
                        m.n[c] = inside ? -nn : nn;
                    }
                for (int i = 0; i < rowCount; i++)
                    for (int k = 0; k < Arc; k++)
                    {
                        int i0 = start + i * cols + k, i1 = i0 + cols, i2 = i1 + 1, i3 = i0 + 1;
                        Face(m, i0, i1, i2, i3, m.n[i0] + m.n[i2]);
                    }
            }
            // a band between two arches at the same place along the axis, facing the line
            void Band(Denkmal.MeshB m, float z, float growOut, float insetOut, float growIn, float insetIn, float lean)
            {
                var nrm = (toLine * DomeRise - Vector3.up * lean).normalized;
                int start = m.v.Count;
                for (int k = 0; k <= Arc; k++)
                {
                    float th = Mathf.PI * k / Arc;
                    foreach (bool outer in new[] { true, false })
                    {
                        var w = OnVault(z, th, outer ? growOut : growIn, outer ? insetOut : insetIn, lean);
                        m.v.Add(w); m.n.Add(nrm); m.uv.Add(new Vector2(ShellA * th, outer ? 0f : RimWidth));
                    }
                }
                for (int k = 0; k < Arc; k++) Face(m, start + 2 * k, start + 2 * k + 1, start + 2 * k + 3, start + 2 * k + 2, nrm);
            }

            // three scales, each a little higher than the one before and lapping over it with a lip
            float[] seam = { Mouth, -15f, -28f, ShellRear };
            const float Lip = 0.9f, Step = 0.09f;
            for (int k = 0; k < 3; k++)
            {
                float za = k == 0 ? Mouth : seam[k] + Lip, zb = seam[k + 1], grow = 1f + Step * k;
                Vault(shell, za, zb, k == 2 ? 26 : Mathf.CeilToInt((za - zb) / 0.8f), k == 2, grow, 0f, k == 0 ? Lean : 0f, 5f, false);
                if (k > 0) Band(shell, za, grow, 0f, grow - Step, 0f, 0f);
            }
            // the open end: a thin rim, behind it the shell's inner face and the niche's back wall of panels
            Band(shell, Mouth, 1f, 0f, 1f, RimWidth, Lean);
            Vault(panel, Mouth, zw, 5, false, 1f, RimWidth, Lean, NicheDepth, true);
            Vault(panel, zw, ShellRear, 36, true, 1f, 0.06f, 0f, 5f, true);     // the lining: nothing shows the sky from inside
            {
                // the back wall in upright strips from the lip to the arch; over the tracks it begins above the hangers
                var foot = At(zw, skirt, 0f);
                float hw = HalfAt(zw) - RimWidth, hr = RiseAt(zw) - RimWidth, slotTop = rope + 0.62f;
                float Crest(float x) => skirt + hr * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (hw * hw)));
                var xs = new List<float> { -SkirtIn, SkirtIn };
                for (int k = 0; k <= 64; k++) xs.Add(-hw * Mathf.Cos(Mathf.PI * k / 64f));
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k++)
                {
                    float xa = xs[k], xb = xs[k + 1];
                    if (xb - xa < 1e-4f) continue;
                    float lo = Mathf.Abs((xa + xb) * 0.5f) < SkirtIn ? slotTop : skirt;
                    int c = panel.v.Count;
                    foreach (var w in new[] { At(zw, Mathf.Min(lo, Crest(xa)), xa), At(zw, Mathf.Min(lo, Crest(xb)), xb), At(zw, Crest(xb), xb), At(zw, Crest(xa), xa) })
                    {
                        panel.v.Add(w); panel.n.Add(toLine); panel.uv.Add(new Vector2(Vector3.Dot(w - foot, right), w.y - skirt));
                    }
                    Face(panel, c, c + 1, c + 2, c + 3, toLine);
                }
                // the joints between the panels, upright and 2.2 m apart
                for (float x = -8.8f; x <= 8.81f; x += 2.2f)
                {
                    if (Mathf.Abs(x) >= hw - 0.3f) continue;
                    float lo = Mathf.Abs(x) < SkirtIn ? slotTop : skirt, top = Crest(x);
                    dark.Box(At(zw + 0.02f, (lo + top) * 0.5f, x), q, new Vector3(0.035f, top - lo, 0.03f));
                }
            }

            // what carries the deck: a concrete core between the tracks at the open end, a smaller one further back,
            // and two pairs of slanting steel struts along either side
            concrete.Box(At(-9f, (floor + ceil) * 0.5f, 0f), q, new Vector3(2.4f, ceil - floor, 3.2f));
            concrete.Box(At(-25f, (floor + ceil) * 0.5f, 0f), q, new Vector3(2.0f, ceil - floor, 2.6f));
            foreach (float along in new[] { -13f, -30f })
                foreach (float side in new[] { -1f, 1f })
                {
                    var foot = At(along, floor, side * (HalfAt(along) - 3.1f));
                    concrete.Box(foot + Vector3.up * 0.15f, q, new Vector3(0.8f, 0.3f, 0.8f));
                    foreach (float o in new[] { -3.2f, 3.2f })
                        steel.Cone(foot + Vector3.up * 0.25f, At(along + o, skirt, side * (HalfAt(along + o) - 1.1f)), 0.16f, 0.13f, 14);
                }

            // guide rails along each track, hung from the deck; bullwheel at the back
            foreach (float side in new[] { -Gauge, Gauge })
            {
                foreach (float o in new[] { -0.45f, 0.45f })
                    dark.Box(At(-StationLength * 0.5f + 0.25f, rope - 0.05f, side + o), q, new Vector3(0.2f, 0.3f, StationLength + 1f));
                for (int i = 0; i <= 8; i++)
                    foreach (float o in new[] { -0.9f, 0.9f })
                        dark.Box(At(Mathf.Lerp(zw - 0.5f, -StationLength - 0.4f, i / 8f), (rope + ceil) * 0.5f, side + o), q, new Vector3(0.15f, ceil - rope, 0.15f));
            }
            dark.Cylinder(new Vector3(back.x, rope + 0.7f, back.z), Gauge + 0.35f, 0.4f, 32);   // above the carriages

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
                // under either end a frame of tubes outside the carriage, and the two rope shoes of the track on it
                var c = axis + r * side * Gauge;
                foreach (float a in new[] { -2.2f, 2.2f })
                {
                    Vector3 Shoe(float o) { var s = c + r * o + u * a; s.y = rope - 0.45f; return s; }
                    foreach (float o in new[] { -0.95f, 0.95f })
                        steel.Cone(Shoe(o), Low(side * Gauge + o, Mathf.Sign(a)), 0.07f, 0.07f, 8);
                    // ties in to the shoes; the middle stays free for the cabins' hangers
                    foreach (float o in new[] { -1f, 1f })
                        steel.Cone(Shoe(o * 0.95f), Shoe(o * 0.3f), 0.07f, 0.07f, 8);
                }
                foreach (float o in new[] { -0.95f, 0.95f })
                {
                    // crossed braces in the frame's two long sides
                    Vector3 Foot(float a) { var s = c + r * o + u * a; s.y = rope - 0.45f; return s; }
                    steel.Cone(Foot(-2.2f), Low(side * Gauge + o, 1f), 0.04f, 0.04f, 6);
                    steel.Cone(Foot(2.2f), Low(side * Gauge + o, -1f), 0.04f, 0.04f, 6);
                    steel.Cone(Foot(-2.2f), Foot(2.2f), 0.06f, 0.06f, 8);
                }
                foreach (float o in new[] { -0.3f, 0.3f })
                {
                    var s = c + r * o;
                    steel.Box(new Vector3(s.x, rope - 0.2f, s.z), q, new Vector3(0.18f, 0.22f, 6.5f));
                }
            }
        }

        /// <summary>Round tube along a polyline.</summary>
        static void Tube(Denkmal.MeshB mb, List<Vector3> pts, float radius)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
                if ((pts[i + 1] - pts[i]).sqrMagnitude > 1e-4f) mb.Cone(pts[i], pts[i + 1], radius, radius, 6);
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

        struct Mats { public Material steel, glass, concrete, rope, cabin, cabinDark, shell, gravel, panel; }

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
                // the panels inside the roof's open end: the same sheets, matt and a shade warmer and darker
                panel = Make("Seilbahn_Paneel", new Color(1.02f, 0.99f, 0.93f), 0.22f, 0.3f, "Metal009", 1.6f),
                rope = Make("Seilbahn_Seil", new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.6f),
                // the cabins: silver lower body, black roof and window posts
                cabin = Make("Seilbahn_Kabine", new Color(0.66f, 0.67f, 0.69f), 0.62f, 0.6f),
                cabinDark = Make("Seilbahn_KabineDunkel", new Color(0.035f, 0.035f, 0.04f), 0.55f, 0.2f),
            };
        }
    }
}
