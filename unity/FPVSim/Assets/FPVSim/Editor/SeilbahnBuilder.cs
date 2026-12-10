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
            var steel = new Denkmal.MeshB(); var glass = new Denkmal.MeshB(); var concrete = new Denkmal.MeshB();
            StationBuilding(steel, glass, concrete, P(0), Flat(P(1) - P(0)), p[0].ground);
            StationBuilding(steel, glass, concrete, P(m - 1), Flat(P(m - 2) - P(m - 1)), p[m - 1].ground);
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
            var bau = ToMesh("SeilbahnBauwerke", folder, steel, glass, concrete);
            var go = new GameObject("Stationen und Stützen"); go.isStatic = true;
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = bau;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.steel, mats.glass, mats.concrete };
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

        /// <summary>Glass hall on a concrete base, open towards the line, with the bullwheel at the back.</summary>
        static void StationBuilding(Denkmal.MeshB steel, Denkmal.MeshB glass, Denkmal.MeshB concrete, Vector3 node, Vector3 toLine, float ground)
        {
            var q = Quaternion.LookRotation(toLine);
            float rope = node.y;
            var front = node + toLine * 12f;
            var back = front - toLine * StationLength;
            float halfW = Gauge + 6f;
            float rearEnd = -(StationLength + Gauge + 3f), frontEnd = 1f;   // along the axis, from the entry
            float len = frontEnd - rearEnd;
            var mid = front + toLine * ((frontEnd + rearEnd) * 0.5f);
            float floor = ground + 1.1f, roofLo = rope + 2.6f, roofHi = rope + 3.3f;

            Vector3 At(float along, float y, float side) { var c = front + toLine * along + q * Vector3.right * side; c.y = y; return c; }

            // base and platforms
            concrete.Box(new Vector3(mid.x, (ground - 8f + floor) * 0.5f, mid.z), q, new Vector3(halfW * 2f, floor - ground + 8f, len));
            // roof with overhang
            steel.Box(new Vector3(mid.x, (roofLo + roofHi) * 0.5f, mid.z), q, new Vector3(halfW * 2f + 3f, roofHi - roofLo, len + 3f));
            // columns along both sides and across the back
            int cols = Mathf.CeilToInt(len / 8f);
            for (int i = 0; i <= cols; i++)
            {
                float along = Mathf.Lerp(rearEnd, frontEnd, (float)i / cols);
                foreach (float side in new[] { -halfW, halfW })
                    steel.Box(At(along, (floor + roofLo) * 0.5f, side), q, new Vector3(0.4f, roofLo - floor, 0.4f));
            }
            for (int i = 1; i < 4; i++)
                steel.Box(At(rearEnd, (floor + roofLo) * 0.5f, Mathf.Lerp(-halfW, halfW, i / 4f)), q, new Vector3(0.4f, roofLo - floor, 0.4f));
            // glass on the long sides and at the back, a steel band at the floor and under the roof
            foreach (float side in new[] { -halfW, halfW })
            {
                glass.Box(At((frontEnd + rearEnd) * 0.5f, (floor + roofLo) * 0.5f, side), q, new Vector3(0.12f, roofLo - floor - 0.6f, len));
                steel.Box(At((frontEnd + rearEnd) * 0.5f, roofLo - 0.25f, side), q, new Vector3(0.3f, 0.5f, len));
                steel.Box(At((frontEnd + rearEnd) * 0.5f, floor + 0.05f, side), q, new Vector3(0.3f, 0.3f, len));
            }
            glass.Box(At(rearEnd, (floor + roofLo) * 0.5f, 0f), q, new Vector3(halfW * 2f, roofLo - floor - 0.6f, 0.12f));
            // the open entry: a portal beam that carries the rope saddles
            steel.Box(At(frontEnd, rope + 1.8f, 0f), q, new Vector3(halfW * 2f, 1.6f, 0.8f));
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
        }

        /// <summary>Steel portal tower: two legs, a cross beam above the ropes and saddles hung below it, one per track.</summary>
        static void Tower(Denkmal.MeshB steel, Denkmal.MeshB concrete, Vector3 top, Vector3 u, Vector3 r, float ground)
        {
            var q = Quaternion.LookRotation(u);
            float rope = top.y, legX = Gauge + 2.6f, beamY = rope + 4.6f;
            foreach (float side in new[] { -1f, 1f })
            {
                var foot = new Vector3(top.x, ground, top.z) + r * side * legX;
                concrete.Box(foot + Vector3.up * 0.2f, q, new Vector3(3f, 1.6f, 3f));
                steel.Cone(foot + Vector3.down * 1f, foot + Vector3.up * (beamY - ground + 0.5f), 0.8f, 0.5f, 12);
                // saddle hung from the beam: two struts outside the carriage, two rails under the ropes
                var c = new Vector3(top.x, 0f, top.z) + r * side * Gauge;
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
            }
            steel.Box(new Vector3(top.x, beamY, top.z), q, new Vector3(2f * legX + 1.6f, 1.1f, 1.6f));
            // a second beam well below the cabins on tall towers
            if (rope - ground > 16f)
            {
                float y = rope - CabinDrop - 3f;
                steel.Box(new Vector3(top.x, y, top.z), q, new Vector3(2f * legX, 0.9f, 1.0f));
            }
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

        struct Mats { public Material steel, glass, concrete, rope, cabin; }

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
                steel = Make("Seilbahn_Stahl", new Color(0.66f, 0.68f, 0.70f), 0.4f, 0.45f),
                glass = Make("Seilbahn_Glas", new Color(0.10f, 0.13f, 0.15f), 0.93f, 0.25f),
                concrete = Make("Seilbahn_Beton", new Color(0.60f, 0.60f, 0.58f), 0.15f, 0f),
                rope = Make("Seilbahn_Seil", new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.6f),
                cabin = Make("Seilbahn_Kabine", new Color(0.80f, 0.81f, 0.83f), 0.6f, 0.45f),
            };
        }
    }
}
