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
    /// tracks, 18 cabins for 35 people, glass stations and steel portal towers. Station and tower positions come from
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
                for (float a = -(StationLength + Gauge + 3f) + 12f; a <= 13f; a += 2f)
                    for (float sd = -(Gauge + 6f); sd <= Gauge + 6f; sd += 2f)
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
            StationBuilding(steel, shell, concrete, gravel, P(0), Flat(P(1) - P(0)), p[0].ground);
            StationBuilding(steel, shell, concrete, gravel, P(m - 1), Flat(P(m - 2) - P(m - 1)), p[m - 1].ground);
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
                c.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.cabin, mats.glass, mats.steel };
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

        /// <summary>
        /// The station as it stands (photos seilbahn_01, _04, _05): a big rounded shell roof of silver-white metal on
        /// concrete columns, open underneath, a smaller shell lapping over it at the back; a concrete platform with
        /// steel railings; light sandy gravel around. The bullwheel hangs under the roof at the back.
        /// </summary>
        static void StationBuilding(Denkmal.MeshB steel, Denkmal.MeshB shell, Denkmal.MeshB concrete, Denkmal.MeshB gravel,
                                    Vector3 node, Vector3 toLine, float ground)
        {
            var q = Quaternion.LookRotation(toLine);
            float rope = node.y;
            var front = node + toLine * 12f;
            var back = front - toLine * StationLength;
            float halfW = Gauge + 6f;
            float rearEnd = -(StationLength + Gauge + 3f), frontEnd = 1f;   // along the axis, from the entry
            float len = frontEnd - rearEnd;
            var mid = front + toLine * ((frontEnd + rearEnd) * 0.5f);
            float floor = ground + 1.1f, roofLo = rope + 2.6f;

            Vector3 At(float along, float y, float side) { var c = front + toLine * along + q * Vector3.right * side; c.y = y; return c; }

            // base and platforms
            concrete.Box(new Vector3(mid.x, (ground - 8f + floor) * 0.5f, mid.z), q, new Vector3(halfW * 2f, floor - ground + 8f, len));
            // the shell: it ends over the entry, where the ropes still run level (further out the carriages climb)
            float shellRear = rearEnd - 2f, shellB = -shellRear * 0.5f, shellA = halfW + 1.5f;
            Shell(shell, At(shellRear * 0.5f, 0f, 0f), q, shellA, shellB, rope + 1.4f, roofLo, rope + 4.6f, 1.1f);
            Shell(shell, At(shellRear * 0.5f - shellB * 0.42f, 0f, 0f), q, shellA * 0.80f, shellB * 0.56f, rope + 4.0f, rope + 4.5f, rope + 6.3f, 0.9f);
            // round concrete columns under the roof, inside its rounded corners
            float colSide = halfW - 2.5f;
            int cols = Mathf.CeilToInt(len / 8f);
            for (int i = 0; i <= cols; i++)
            {
                float along = Mathf.Lerp(rearEnd + 1.5f, frontEnd - 1.5f, (float)i / cols);
                foreach (float side in new[] { -colSide, colSide })
                    concrete.Cone(At(along, floor - 0.2f, side), At(along, roofLo + 0.1f, side), 0.42f, 0.42f, 16);
            }
            // railings of steel on the platform's long sides and at the back
            Railing(steel, At(frontEnd - 0.3f, floor, -halfW + 0.15f), At(rearEnd + 0.15f, floor, -halfW + 0.15f));
            Railing(steel, At(rearEnd + 0.15f, floor, -halfW + 0.15f), At(rearEnd + 0.15f, floor, halfW - 0.15f));
            Railing(steel, At(rearEnd + 0.15f, floor, halfW - 0.15f), At(frontEnd - 0.3f, floor, halfW - 0.15f));
            // the open entry: a portal beam that carries the rope saddles
            steel.Box(At(frontEnd, rope + 1.8f, 0f), q, new Vector3(halfW * 2f - 3f, 1.6f, 0.8f));
            // guide rails along each track, hung from the roof; bullwheel at the back
            foreach (float side in new[] { -Gauge, Gauge })
            {
                foreach (float o in new[] { -0.45f, 0.45f })
                    steel.Box(At(-StationLength * 0.5f + 0.5f, rope - 0.05f, side + o), q, new Vector3(0.2f, 0.3f, StationLength + 1f));
                for (int i = 0; i <= 5; i++)
                    foreach (float o in new[] { -0.9f, 0.9f })
                        steel.Box(At(-StationLength * i / 5f, (rope + roofLo) * 0.5f, side + o), q, new Vector3(0.15f, roofLo - rope, 0.15f));
            }
            steel.Cylinder(new Vector3(back.x, rope + 0.7f, back.z), Gauge + 0.35f, 0.4f, 32);   // above the carriages
            steel.Box(new Vector3(back.x, (rope + 1.1f + roofLo) * 0.5f, back.z), q, new Vector3(1.2f, roofLo - rope - 1.1f, 1.2f));
            // boarding platforms between and beside the tracks
            concrete.Box(At(-StationLength * 0.5f, floor + 0.1f, 0f), q, new Vector3(2f * Gauge - 3.2f, 0.2f, StationLength - 6f));

            // the ground round the station: light, sandy gravel, a rounded apron 6 m wide, reaching into the ground
            var apron = new List<Vector2>();
            var c0 = At(shellRear * 0.5f, 0f, 0f);
            for (int j = 0; j < 40; j++)
            {
                var o = Oval(shellA + 6f, shellB + 6f, Mathf.PI * 2f * j / 40f, out _);
                var w = c0 + q * new Vector3(o.x, 0f, o.y);
                apron.Add(new Vector2(w.x, w.z));
            }
            gravel.Prism(apron, ground - 3f, ground + 0.24f);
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
        /// A rounded shell roof: a band that bulges outwards round an oval, from <paramref name="lo"/> to
        /// <paramref name="hi"/>, with a flat ceiling at <paramref name="ceil"/> inside and a deck on top.
        /// </summary>
        static void Shell(Denkmal.MeshB m, Vector3 centre, Quaternion q, float a, float b, float lo, float ceil, float hi, float bulge)
        {
            const int seg = 64;
            // the band's section: distance outwards and height, from the ceiling's rim round the outside up to the deck
            float h = hi - lo;
            var prof = new[]
            {
                new Vector2(-0.25f, ceil), new Vector2(-0.05f, lo + 0.05f), new Vector2(bulge * 0.35f, lo + h * 0.04f), new Vector2(bulge * 0.80f, lo + h * 0.22f),
                new Vector2(bulge, lo + h * 0.50f), new Vector2(bulge * 0.85f, lo + h * 0.78f), new Vector2(bulge * 0.45f, lo + h * 0.95f), new Vector2(0f, hi)
            };
            int rows = prof.Length, start = m.v.Count;
            for (int j = 0; j <= seg; j++)
            {
                var o = Oval(a, b, Mathf.PI * 2f * j / seg, out var dir);
                for (int k = 0; k < rows; k++)
                {
                    var tan = prof[Mathf.Min(k + 1, rows - 1)] - prof[Mathf.Max(k - 1, 0)];
                    var pn = new Vector2(tan.y, -tan.x).normalized;       // the section's normal: outwards for a rising line
                    var pos = centre + q * new Vector3(o.x + dir.x * prof[k].x, 0f, o.y + dir.y * prof[k].x);
                    pos.y = prof[k].y;
                    m.v.Add(pos);
                    m.n.Add((q * new Vector3(dir.x * pn.x, 0f, dir.y * pn.x) + Vector3.up * pn.y).normalized);
                    m.uv.Add(new Vector2(j, k));
                }
            }
            for (int j = 0; j < seg; j++)
                for (int k = 0; k + 1 < rows; k++)
                {
                    int i0 = start + j * rows + k, i1 = i0 + rows, i2 = i1 + 1, i3 = i0 + 1;
                    Face(m, i0, i1, i2, i3, m.n[i0] + m.n[i2]);
                }
            // ceiling (seen from below) and deck (seen from above)
            foreach (bool top in new[] { false, true })
            {
                int c = m.v.Count, row = top ? rows - 1 : 0;
                var mid = centre; mid.y = top ? hi : ceil;
                var nn = top ? Vector3.up : Vector3.down;
                m.v.Add(mid); m.n.Add(nn); m.uv.Add(Vector2.zero);
                for (int j = 0; j <= seg; j++) { m.v.Add(m.v[start + j * rows + row]); m.n.Add(nn); m.uv.Add(new Vector2(j, 0f)); }
                for (int j = 0; j < seg; j++)
                {
                    int i0 = c + 1 + j, i1 = c + 2 + j;
                    if (Vector3.Dot(Vector3.Cross(m.v[i0] - m.v[c], m.v[i1] - m.v[c]), nn) > 0f) { m.t.Add(c); m.t.Add(i0); m.t.Add(i1); }
                    else { m.t.Add(c); m.t.Add(i1); m.t.Add(i0); }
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

        /// <summary>A steel railing from a to b: posts about every 2.4 m, a handrail and two rails below it.</summary>
        static void Railing(Denkmal.MeshB steel, Vector3 a, Vector3 b)
        {
            const float h = 1.3f;
            float len = (b - a).magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f));
            for (int i = 0; i <= n; i++)
            {
                var foot = Vector3.Lerp(a, b, (float)i / n);
                steel.Box(foot + Vector3.up * h * 0.5f, Quaternion.identity, new Vector3(0.07f, h, 0.07f));
            }
            foreach (float y in new[] { 0.35f, 0.8f, h })
                steel.Cone(a + Vector3.up * y, b + Vector3.up * y, y == h ? 0.035f : 0.02f, y == h ? 0.035f : 0.02f, 6);
        }

        /// <summary>
        /// A tower as it stands (photos seilbahn_05, _07): one lattice mast of steel tubes between the two tracks, four
        /// legs drawing together towards the top, rings and crossed braces in every panel; on top a cross beam with a
        /// saddle hung from it over either track.
        /// </summary>
        static void Tower(Denkmal.MeshB steel, Denkmal.MeshB concrete, Vector3 top, Vector3 u, Vector3 r, float ground)
        {
            var q = Quaternion.LookRotation(u);
            float rope = top.y, beamY = rope + 4.6f, h = beamY - ground;
            var axis = new Vector3(top.x, 0f, top.z);
            // half widths across and along the line: slim where the cabins pass (they hang 1.3 m wide at 4.2 m from the axis)
            const float topR = 1.25f, topU = 1.5f;
            float botR = Mathf.Min(topR + 0.085f * h, 3.4f), botU = topU + 0.12f * h;
            Vector3 Leg(int k, float t)
            {
                float sr = k == 0 || k == 3 ? -1f : 1f, su = k < 2 ? -1f : 1f;
                return axis + r * (sr * Mathf.Lerp(botR, topR, t)) + u * (su * Mathf.Lerp(botU, topU, t)) + Vector3.up * (ground + t * h);
            }
            int panels = Mathf.Max(2, Mathf.RoundToInt(h / 5.5f));
            for (int k = 0; k < 4; k++)
            {
                var foot = Leg(k, 0f);
                concrete.Box(foot + Vector3.down * 0.5f, q, new Vector3(1.6f, 1.8f, 1.6f));
                steel.Cone(foot + Vector3.down * 0.3f, Leg(k, 1f), 0.27f, 0.22f, 12);
                for (int i = 0; i < panels; i++)
                {
                    float t0 = (float)i / panels, t1 = (i + 1f) / panels;
                    int k2 = (k + 1) % 4;
                    steel.Cone(Leg(k, t0), Leg(k2, t1), 0.10f, 0.10f, 8);
                    steel.Cone(Leg(k2, t0), Leg(k, t1), 0.10f, 0.10f, 8);
                    steel.Cone(Leg(k, t1), Leg(k2, t1), 0.12f, 0.12f, 8);
                }
            }
            foreach (float side in new[] { -1f, 1f })
            {
                // saddle hung from the beam: two struts outside the carriage, two rails under the ropes
                var c = axis + r * side * Gauge;
                foreach (float o in new[] { -0.95f, 0.95f })
                    foreach (float a in new[] { -2.2f, 2.2f })
                    {
                        var s = c + r * o + u * a;
                        steel.Box(new Vector3(s.x, (rope - 0.6f + beamY) * 0.5f, s.z), q, new Vector3(0.3f, beamY - rope + 0.6f, 0.4f));
                    }
                foreach (float o in new[] { -0.3f, 0.3f })
                {
                    var s = c + r * o;
                    steel.Box(new Vector3(s.x, rope - 0.2f, s.z), q, new Vector3(0.22f, 0.25f, 6.5f));
                }
                foreach (float o in new[] { -1f, 1f })
                    foreach (float a in new[] { -2.2f, 2.2f })
                    {
                        var s = c + r * (o * 0.6f) + u * a;
                        steel.Box(new Vector3(s.x, rope - 0.45f, s.z), q, new Vector3(0.75f, 0.2f, 0.4f));
                    }
                // the cross beam's two chords along the line, tied to the mast's head
                foreach (float a in new[] { -2.2f, 2.2f })
                    steel.Cone(axis + u * a + Vector3.up * beamY, c + r * (side * 1.3f) + u * a + Vector3.up * beamY, 0.2f, 0.2f, 10);
            }
            steel.Box(new Vector3(top.x, beamY, top.z), q, new Vector3(2f * Gauge + 3.2f, 0.9f, 1.4f));
        }

        /// <summary>Round tube along a polyline.</summary>
        static void Tube(Denkmal.MeshB mb, List<Vector3> pts, float radius)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
                if ((pts[i + 1] - pts[i]).sqrMagnitude > 1e-4f) mb.Cone(pts[i], pts[i + 1], radius, radius, 6);
        }

        /// <summary>The cabin, origin on the rope: carriage, hanger and a 35-seat cabin with wide windows.</summary>
        static Mesh CabinMesh(string folder)
        {
            var body = new Denkmal.MeshB(); var glass = new Denkmal.MeshB(); var steel = new Denkmal.MeshB();
            var id = Quaternion.identity;
            // carriage with its wheel sets on the two track ropes, the grip below
            steel.Box(new Vector3(0f, 0.3f, 0f), id, new Vector3(1.0f, 0.45f, 4.6f));
            foreach (float z in new[] { -1.7f, 1.7f })
                foreach (float x in new[] { -0.3f, 0.3f })
                    steel.Box(new Vector3(x, 0.05f, z), id, new Vector3(0.18f, 0.5f, 1.1f));
            steel.Box(new Vector3(0f, -0.25f, 0f), id, new Vector3(0.3f, 0.6f, 0.6f));
            // hanger down to the cabin roof
            steel.Box(new Vector3(0f, -2.1f, 0f), id, new Vector3(0.24f, 3.4f, 0.36f));
            steel.Box(new Vector3(0f, -3.85f, 0f), id, new Vector3(1.6f, 0.2f, 0.5f));
            // cabin: roof, window band, lower body, floor
            float top = -(CabinDrop - 2.6f);
            body.Box(new Vector3(0f, top - 0.15f, 0f), id, new Vector3(2.5f, 0.3f, 3.9f));
            glass.Box(new Vector3(0f, top - 0.95f, 0f), id, new Vector3(2.44f, 1.3f, 3.84f));
            foreach (float z in new[] { -1.9f, 0f, 1.9f })
                foreach (float x in new[] { -1.24f, 1.24f })
                    body.Box(new Vector3(x, top - 0.95f, z), id, new Vector3(0.06f, 1.3f, 0.1f));
            body.Box(new Vector3(0f, top - 2.05f, 0f), id, new Vector3(2.56f, 0.9f, 4.0f));
            steel.Box(new Vector3(0f, top - 2.55f, 0f), id, new Vector3(2.3f, 0.1f, 3.7f));
            return ToMesh("SeilbahnKabine", folder, body, glass, steel);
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

        struct Mats { public Material steel, glass, concrete, rope, cabin, shell, gravel; }

        static Mats Materials(string folder)
        {
            Material Make(string name, Color c, float smooth, float metal)
            {
                var m = SceneBuilder.SaveMat(name, c, smooth, null, null, folder);
                m.SetFloat("_Metallic", metal);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }
            return new Mats
            {
                // galvanised steel: grey, matt
                steel = Make("Seilbahn_Stahl", new Color(0.56f, 0.58f, 0.60f), 0.35f, 0.5f),
                glass = Make("Seilbahn_Glas", new Color(0.10f, 0.13f, 0.15f), 0.93f, 0.25f),
                // fair-faced concrete and the sandy gravel round the stations: photo scans in their real size
                concrete = StreetImporter.SurfaceMaterial("seilbahn_beton", folder, StreetImporter.Noise(folder)),
                gravel = StreetImporter.SurfaceMaterial("seilbahn_kies", folder, StreetImporter.Noise(folder)),
                // the shell roofs: silver-white coated metal
                shell = Make("Seilbahn_Schale", new Color(0.74f, 0.75f, 0.77f), 0.5f, 0.55f),
                rope = Make("Seilbahn_Seil", new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.6f),
                cabin = Make("Seilbahn_Kabine", new Color(0.80f, 0.81f, 0.83f), 0.6f, 0.45f),
            };
        }
    }
}
