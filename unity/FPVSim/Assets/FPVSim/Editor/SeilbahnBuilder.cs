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
        public const float CabinDrop = 6.6f;      // cabin floor below the rope, m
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
            // a station stands level on the highest ground under it: the rope runs STATION_ROPE above that floor
            foreach (int i in new[] { 0, m - 1 })
            {
                var node = new Vector3(p[i].x, 0f, p[i].z);
                var toLine = Flat(P(i == 0 ? 1 : m - 2) - P(i));
                var side = new Vector3(toLine.z, 0f, -toLine.x);
                float gmax = float.MinValue;
                for (float a = RearEnd + 12f; a <= FrontEnd + 12f; a += 2f)
                    for (float sd = -HalfW; sd <= HalfW; sd += 2f)
                        gmax = Mathf.Max(gmax, Ground(node + toLine * a + side * sd));
                float lift = Mathf.Max(0f, gmax - p[i].ground);
                p[i].ground += lift; p[i].rope += lift;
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
            StationBuilding(steel, shell, concrete, gravel, P(0), Flat(P(1) - P(0)), p[0].ground, Ground);
            StationBuilding(steel, shell, concrete, gravel, P(m - 1), Flat(P(m - 2) - P(m - 1)), p[m - 1].ground, Ground);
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
            var bau = ToMesh("SeilbahnBauwerke", folder, steel, shell, concrete, gravel);
            var go = new GameObject("Stationen und Stützen"); go.isStatic = true;
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = bau;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.steel, mats.shell, mats.concrete, mats.gravel };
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
                hb.center = new Vector3(0f, -2.0f, 0f); hb.size = new Vector3(0.4f, 4.4f, 4.6f);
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
        const float HalfW = Gauge + 6f, RearEnd = -(StationLength + Gauge + 3f), FrontEnd = 1f;
        const float ShellRear = RearEnd - 2f, ShellA = HalfW + 1.5f, ShellB = -ShellRear * 0.5f, ApronWidth = 6f;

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

        /// <summary>
        /// The station as it stands (photos seilbahn_01, _04, _05): one deep, rounded shell of silver metal, closed
        /// round the back and the sides and drawn up to a thin rim over the entry, a smaller shell lapping over it
        /// at the back; under it concrete piers between the tracks and a few slim steel columns. The platform is a
        /// low concrete plinth in the roof's outline with steel railings and stairs; round it light sandy gravel,
        /// lying on the terrain as it falls. The bullwheel hangs under the roof at the back.
        /// </summary>
        static void StationBuilding(Denkmal.MeshB steel, Denkmal.MeshB shell, Denkmal.MeshB concrete, Denkmal.MeshB gravel,
                                    Vector3 node, Vector3 toLine, float ground, Func<Vector3, float> terrainAt)
        {
            var q = Quaternion.LookRotation(toLine);
            float rope = node.y;
            var front = node + toLine * 12f;
            var back = front - toLine * StationLength;
            float floor = ground + 1.1f;
            // the shell hangs from above the carriages (3.4 m over the rope) down to just over the cabins' roofs
            float hi = rope + 3.4f, ceil = hi - 0.7f, lo = rope - 2.6f, rim = hi - 1.4f;

            Vector3 At(float along, float y, float side) { var c = front + toLine * along + q * Vector3.right * side; c.y = y; return c; }
            var c0 = At(ShellRear * 0.5f, 0f, 0f);
            Vector3 OnOval(float a, float b, float t, float y) { var o = Oval(a, b, t, out _); var w = c0 + q * new Vector3(o.x, 0f, o.y); w.y = y; return w; }

            // the plinth, in the roof's outline, reaching into the ground
            var outline = new List<Vector2>();
            for (int j = 0; j < 64; j++) { var w = OnOval(ShellA - 0.6f, ShellB - 0.6f, Mathf.PI * 2f * j / 64f, 0f); outline.Add(new Vector2(w.x, w.z)); }
            concrete.Prism(outline, ground - 8f, floor);

            Shell(shell, steel, c0, q, ShellA, ShellB, lo, rim, ceil, hi, 1.4f);
            Shell(shell, steel, At(ShellRear * 0.5f - ShellB * 0.40f, 0f, 0f), q, ShellA * 0.78f, ShellB * 0.52f, hi - 0.5f, hi - 0.5f, hi + 0.9f, hi + 1.9f, 0.9f);

            // what carries the roof: two concrete piers between the tracks, three slim steel columns along either side
            foreach (float along in new[] { -9f, -24f })
                concrete.Box(At(along, (floor + ceil) * 0.5f, 0f), q, new Vector3(1.9f, ceil - floor, 4.4f));
            foreach (float along in new[] { -6f, ShellRear * 0.5f, -37f })
                foreach (float side in new[] { -1f, 1f })
                    steel.Cone(At(along, floor, side * (ShellA - 1.9f)), At(along, ceil, side * (ShellA - 1.9f)), 0.2f, 0.2f, 14);

            // railing along the plinth's edge, open at the entry and at the stairs on the two long sides
            const float stairHalf = 1.7f;
            Vector3 last = default; bool run = false; float walked = 0f; Vector3 lastPost = default;
            for (int j = 0; j <= 400; j++)
            {
                float t = Mathf.PI * 2f * j / 400f;
                var w = OnOval(ShellA - 0.75f, ShellB - 0.75f, t, floor);
                float along = Vector3.Dot(w - c0, toLine);
                bool open = Mathf.Sin(t) > 0.80f || Mathf.Abs(along) < stairHalf;
                if (open) { if (run) { RailSpan(steel, lastPost, last); run = false; } continue; }
                if (!run) { run = true; lastPost = w; walked = 0f; Post(steel, w); }
                else
                {
                    walked += (w - last).magnitude;
                    if (walked >= 2.2f) { RailSpan(steel, lastPost, w); Post(steel, w); lastPost = w; walked = 0f; }
                }
                last = w;
            }
            if (run) RailSpan(steel, lastPost, last);
            // stairs down from the plinth on either long side: slabs reaching into the ground (it falls away differently on every side)
            foreach (float sd in new[] { -1f, 1f })
                for (int k = 0; k < 14; k++)
                {
                    float top = floor - 0.17f * (k + 1);
                    var c = At(ShellRear * 0.5f, top - 1.5f, sd * (ShellA - 0.6f + 0.3f * (k + 0.5f)));
                    concrete.Box(c, q, new Vector3(0.3f, 3f, stairHalf * 2f));
                }

            // guide rails along each track, hung from the roof; bullwheel at the back
            foreach (float side in new[] { -Gauge, Gauge })
            {
                foreach (float o in new[] { -0.45f, 0.45f })
                    steel.Box(At(-StationLength * 0.5f + 0.5f, rope - 0.05f, side + o), q, new Vector3(0.2f, 0.3f, StationLength + 1f));
                for (int i = 0; i <= 5; i++)
                    foreach (float o in new[] { -0.9f, 0.9f })
                        steel.Box(At(-StationLength * i / 5f - 0.6f, (rope + ceil) * 0.5f, side + o), q, new Vector3(0.15f, ceil - rope, 0.15f));
            }
            steel.Cylinder(new Vector3(back.x, rope + 0.7f, back.z), Gauge + 0.35f, 0.4f, 32);   // above the carriages
            steel.Box(new Vector3(back.x, (rope + 1.1f + ceil) * 0.5f, back.z), q, new Vector3(1.2f, ceil - rope - 1.1f, 1.2f));
            // boarding platform between the tracks
            concrete.Box(At(-StationLength * 0.5f, floor + 0.1f, 0f), q, new Vector3(2f * Gauge - 3.2f, 0.2f, StationLength - 6f));

            // the ground round the station: light, sandy gravel, lying on the terrain; its rim dips into the ground
            float ga = ShellA + ApronWidth, gb = ShellB + ApronWidth;
            const float cell = 1f;
            int nx = Mathf.CeilToInt(ga * 1.08f / cell), nz = Mathf.CeilToInt(gb * 1.08f / cell), wdt = 2 * nx + 1, start = gravel.v.Count;
            var e = new float[(2 * nz + 1) * wdt];
            for (int iz = -nz; iz <= nz; iz++)
                for (int ix = -nx; ix <= nx; ix++)
                {
                    float f = Mathf.Pow(ix * cell / ga, 4f) + Mathf.Pow(iz * cell / gb, 4f);
                    var w = c0 + q * new Vector3(ix * cell, 0f, iz * cell);
                    w.y = terrainAt(w) + Mathf.Lerp(0.045f, -0.15f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1.02f, f)));
                    e[(iz + nz) * wdt + ix + nx] = f;
                    gravel.v.Add(w); gravel.n.Add(Vector3.up); gravel.uv.Add(new Vector2(w.x, w.z));
                }
            for (int iz = 0; iz < 2 * nz; iz++)
                for (int ix = 0; ix < 2 * nx; ix++)
                {
                    int i0 = iz * wdt + ix, i1 = i0 + 1, i2 = i1 + wdt, i3 = i0 + wdt;
                    if (Mathf.Max(Mathf.Max(e[i0], e[i1]), Mathf.Max(e[i2], e[i3])) > 1.16f) continue;
                    Face(gravel, start + i0, start + i1, start + i2, start + i3, Vector3.up);
                }
        }

        static void Post(Denkmal.MeshB steel, Vector3 foot) =>
            steel.Box(foot + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0.07f, 1.3f, 0.07f));

        /// <summary>Handrail and two rails below it between two posts.</summary>
        static void RailSpan(Denkmal.MeshB steel, Vector3 a, Vector3 b)
        {
            if ((b - a).sqrMagnitude < 0.01f) return;
            foreach (float y in new[] { 0.35f, 0.8f, 1.3f })
                steel.Cone(a + Vector3.up * y, b + Vector3.up * y, y > 1f ? 0.035f : 0.02f, y > 1f ? 0.035f : 0.02f, 6);
        }

        /// <summary>A point on a rounded rectangle (superellipse of the 4th degree) and the outward direction there.</summary>
        static Vector2 Oval(float a, float b, float t, out Vector2 outward)
        {
            float c = Mathf.Cos(t), sn = Mathf.Sin(t);
            float x = a * Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)), z = b * Mathf.Sign(sn) * Mathf.Sqrt(Mathf.Abs(sn));
            outward = new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(x / a), 3f) / a, Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(z / b), 3f) / b).normalized;
            return new Vector2(x, z);
        }

        /// <summary>
        /// A rounded shell roof round an oval: a deep band that bulges outwards, from <paramref name="lo"/> up to
        /// <paramref name="hi"/> round the back and the sides; towards the front (the entry, local +z) its lower lip
        /// rises to <paramref name="rim"/>, so that only a thin rim spans the entry. The band has an inner wall up
        /// to the ceiling at <paramref name="ceil"/> (drawn into <paramref name="under"/>) and a low dome on top.
        /// </summary>
        static void Shell(Denkmal.MeshB m, Denkmal.MeshB under, Vector3 centre, Quaternion q, float a, float b, float lo, float rim, float ceil, float hi, float bulge)
        {
            const int seg = 128, rows = 11; const float th = 0.55f;
            int start = m.v.Count;
            float arc = 0f; var prev = Oval(a, b, 0f, out _);
            for (int j = 0; j <= seg; j++)
            {
                float t = Mathf.PI * 2f * j / seg;
                var o = Oval(a, b, t, out var dir);
                arc += (o - prev).magnitude; prev = o;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.95f, Mathf.Sin(t)));
                float l = Mathf.Lerp(lo, rim, w), h = hi - l, bg = Mathf.Lerp(bulge, bulge * 0.45f, w);
                // the band's section: distance outwards and height, from the ceiling down the inner wall, round the
                // lower lip, up the outside and over on to the roof
                var prof = new[]
                {
                    new Vector2(-th, Mathf.Max(ceil, l + 0.35f)), new Vector2(-th, l + 0.30f), new Vector2(-th * 0.6f, l + 0.06f), new Vector2(-0.05f, l),
                    new Vector2(bg * 0.45f, l + h * 0.07f), new Vector2(bg * 0.85f, l + h * 0.26f), new Vector2(bg, l + h * 0.52f),
                    new Vector2(bg * 0.90f, l + h * 0.76f), new Vector2(bg * 0.60f, l + h * 0.92f), new Vector2(bg * 0.15f, hi - 0.02f), new Vector2(-1.2f, hi + 0.12f)
                };
                float along = 0f;
                for (int k = 0; k < rows; k++)
                {
                    var tan = prof[Mathf.Min(k + 1, rows - 1)] - prof[Mathf.Max(k - 1, 0)];
                    var pn = new Vector2(tan.y, -tan.x).normalized;       // the section's normal: outwards for a rising line
                    var pos = centre + q * new Vector3(o.x + dir.x * prof[k].x, 0f, o.y + dir.y * prof[k].x);
                    pos.y = prof[k].y;
                    if (k > 0) along += (prof[k] - prof[k - 1]).magnitude;
                    m.v.Add(pos);
                    m.n.Add((q * new Vector3(dir.x * pn.x, 0f, dir.y * pn.x) + Vector3.up * pn.y).normalized);
                    m.uv.Add(new Vector2(arc, along));
                }
            }
            for (int j = 0; j < seg; j++)
                for (int k = 0; k + 1 < rows; k++)
                {
                    int i0 = start + j * rows + k, i1 = i0 + rows, i2 = i1 + 1, i3 = i0 + 1;
                    Face(m, i0, i1, i2, i3, m.n[i0] + m.n[i2]);
                }
            // the low dome on top (seen from above) and the ceiling (seen from below)
            foreach (bool top in new[] { false, true })
            {
                var mb = top ? m : under;
                int c = mb.v.Count, row = top ? rows - 1 : 0;
                var mid = centre; mid.y = top ? hi + 0.55f : ceil;
                var nn = top ? Vector3.up : Vector3.down;
                mb.v.Add(mid); mb.n.Add(nn); mb.uv.Add(new Vector2(mid.x, mid.z));
                for (int j = 0; j <= seg; j++)
                {
                    var p = m.v[start + j * rows + row];
                    mb.v.Add(p); mb.n.Add(top ? (Vector3.up + (p - mid).normalized * 0.12f).normalized : nn); mb.uv.Add(new Vector2(p.x, p.z));
                }
                for (int j = 0; j < seg; j++)
                {
                    int i0 = c + 1 + j, i1 = c + 2 + j;
                    if (Vector3.Dot(Vector3.Cross(mb.v[i0] - mb.v[c], mb.v[i1] - mb.v[c]), nn) > 0f) { mb.t.Add(c); mb.t.Add(i0); mb.t.Add(i1); }
                    else { mb.t.Add(c); mb.t.Add(i1); mb.t.Add(i0); }
                }
            }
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
            var neck = new[]
            {
                new Vector3(0f, -0.45f, 0f), new Vector3(0f, -1.0f, -0.12f), new Vector3(0f, -1.7f, -0.42f), new Vector3(0f, -2.5f, -0.6f),
                new Vector3(0f, -3.1f, -0.52f), new Vector3(0f, -3.55f, -0.28f), new Vector3(0f, top + 0.1f, 0f)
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

        struct Mats { public Material steel, glass, concrete, rope, cabin, cabinDark, shell, gravel; }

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
                // sRGB values, 1.19 and 1.45 lift it by 1.5 and 2.35)
                steel = Make("Seilbahn_Stahl", new Color(1.19f, 1.20f, 1.22f), 0.32f, 0.45f, "Metal009", 1.2f),
                glass = Make("Seilbahn_Glas", new Color(0.035f, 0.04f, 0.045f), 0.93f, 0.25f),
                // fair-faced concrete and the sandy gravel round the stations: photo scans in their real size
                concrete = StreetImporter.SurfaceMaterial("seilbahn_beton", folder, StreetImporter.Noise(folder)),
                gravel = StreetImporter.SurfaceMaterial("seilbahn_kies", folder, StreetImporter.Noise(folder)),
                // the shell roofs: silver-white coated metal sheets (the same scan, lifted to a light silver)
                shell = Make("Seilbahn_Schale", new Color(1.45f, 1.455f, 1.47f), 0.55f, 0.5f, "Metal009", 2.4f),
                rope = Make("Seilbahn_Seil", new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.6f),
                // the cabins: silver lower body, black roof and window posts
                cabin = Make("Seilbahn_Kabine", new Color(0.66f, 0.67f, 0.69f), 0.62f, 0.6f),
                cabinDark = Make("Seilbahn_KabineDunkel", new Color(0.035f, 0.035f, 0.04f), 0.55f, 0.2f),
            };
        }
    }
}
