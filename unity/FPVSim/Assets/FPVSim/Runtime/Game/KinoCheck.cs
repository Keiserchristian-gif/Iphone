using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The path check of the film cameras and the drone ("no collision with anything"): along the whole path, in steps of 1/120 s, the
    /// camera's envelope (a sphere of radius R) is tested against every collider of the scene (buildings = MeshColliders of the same
    /// mesh that is drawn, trees' trunks, street furniture, bridges, the cable car, cars, terrain, the water's thin box) with an
    /// overlap test and a sphere sweep from the previous point; the free distance to the nearest surface is taken with 26 rays (up to
    /// 60 m); and the crowns of the trees, which have no collider, are tested as ellipsoids from the tree instances of the terrain.
    /// The result goes into the clip's json (pfadcheck). Run with -kinocheck 1 it checks without rendering.
    /// </summary>
    public sealed class KinoCheck
    {
        public sealed class Result
        {
            public string id = "";
            public float camR, droneR;
            public float minDist = 1e9f, minT, droneMinDist = 1e9f, droneMinT, leafMin = 1e9f, leafMinT, waterMin = 1e9f;
            public Vector3 minPos, droneMinPos;
            public int camHits, droneHits, samples;
            public readonly List<string> hits = new List<string>();
            public bool droneChecked;
            public int occl, occlSamples;      // line of sight camera -> drone blocked by a collider or a crown
            public float occlFirst = -1, occlLast = -1;
            /// <summary>The hits grouped by who and what: from when to when, how many samples, the deepest overlap (m below the envelope).</summary>
            public sealed class Group { public string who, why; public float t0, t1, deepest; public int n; public Vector3 pos; }
            public readonly List<Group> groups = new List<Group>();
            public void Note(string who, string why, float t, Vector3 pos, float depth)
            {
                foreach (var g in groups)
                    if (g.who == who && g.why == why) { g.t1 = t; g.n++; if (depth > g.deepest) { g.deepest = depth; g.pos = pos; } return; }
                groups.Add(new Group { who = who, why = why, t0 = t, t1 = t, n = 1, deepest = depth, pos = pos });
            }
            public string GroupLines()
            {
                var sb = new StringBuilder();
                foreach (var g in groups)
                    sb.Append($"{g.who} {g.why}: t={g.t0.ToString("F2", CultureInfo.InvariantCulture)} bis {g.t1.ToString("F2", CultureInfo.InvariantCulture)} s, {g.n} Proben, am tiefsten {g.deepest.ToString("F2", CultureInfo.InvariantCulture)} m unter der Huelle bei ({g.pos.x:F1}, {g.pos.y:F1}, {g.pos.z:F1})\n");
                return sb.ToString();
            }

            public string Json()
            {
                var sb = new StringBuilder();
                string F(float v) => (v > 1e8f ? "null" : v.ToString("F2", CultureInfo.InvariantCulture));
                sb.Append("{\n");
                sb.Append($"  \"pruefhuelle_kamera_m\": {camR.ToString("F2", CultureInfo.InvariantCulture)}, \"pruefhuelle_drohne_m\": {(droneChecked ? droneR.ToString("F2", CultureInfo.InvariantCulture) : "null")},\n");
                sb.Append("  \"verfahren\": \"Ueberlappung und Sphere-Sweep gegen alle Collider (Gebaeude: MeshCollider des gezeichneten Meshes), 26 Strahlen bis 60 m fuer den freien Abstand, Baumkronen als Ellipsoide, Schritt 1/120 s\",\n");
                sb.Append($"  \"proben\": {samples}, \"kleinster_abstand_kamera_m\": {F(minDist)}, \"bei_t\": {minT.ToString("F2", CultureInfo.InvariantCulture)}, \"bei_pos\": \"{minPos.x:F1} {minPos.y:F1} {minPos.z:F1}\",\n");
                sb.Append($"  \"treffer_kamera\": {camHits}, \"kleinster_abstand_laub_m\": {F(leafMin)}, \"kleinster_abstand_wasser_m\": {F(waterMin)},\n");
                sb.Append($"  \"sicht_verdeckt_anteil\": {(occlSamples > 0 ? ((float)occl / occlSamples).ToString("F3", CultureInfo.InvariantCulture) : "null")},\n");
                sb.Append($"  \"kleinster_abstand_drohne_m\": {(droneChecked ? F(droneMinDist) : "null")}, \"treffer_drohne\": {(droneChecked ? droneHits.ToString() : "null")},\n");
                sb.Append("  \"trefferbereiche\": [" + (groups.Count > 0 ? "\"" + GroupLines().TrimEnd('\n').Replace("\n", "\", \"") + "\"" : "") + "],\n");
                sb.Append("  \"treffer\": [" + (hits.Count > 0 ? "\"" + string.Join("\", \"", hits.GetRange(0, Math.Min(hits.Count, 20))) + "\"" : "") + "]\n}\n");
                return sb.ToString();
            }

            public string Line() =>
                $"KINO: CHECK {id}: Kamera kleinster Abstand {(minDist > 1e8f ? "-" : minDist.ToString("F2", CultureInfo.InvariantCulture))} m (t={minT:F2}), Treffer {camHits} (Huelle {camR:F2} m)"
                + (droneChecked ? $"; Drohne {droneMinDist:F2} m, Treffer {droneHits} (Huelle {droneR:F2} m)" : "")
                + (occlSamples > 0 ? $"; Sicht verdeckt {100f * occl / occlSamples:F1} %" : "")
                + $"; Laub {(leafMin > 1e8f ? "-" : leafMin.ToString("F2", CultureInfo.InvariantCulture))} m; Wasser {(waterMin > 1e8f ? "-" : waterMin.ToString("F2", CultureInfo.InvariantCulture))} m";
        }

        // ---- the trees' crowns ----
        const float Cell = 24f;
        readonly Dictionary<Vector2Int, List<int>> grid = new Dictionary<Vector2Int, List<int>>();
        readonly List<Vector4> trees = new List<Vector4>();     // x, y, z of the foot, scale
        Bounds crown;

        public KinoCheck(Terrain terrain)
        {
            if (terrain == null || terrain.terrainData == null) return;
            var data = terrain.terrainData;
            try { crown = TreeMeshes.Near(0, 1000).bounds; } catch { crown = new Bounds(new Vector3(0, 8, 0), new Vector3(8, 12, 8)); }
            var o = terrain.transform.position;
            foreach (var inst in data.treeInstances)
            {
                var p = o + Vector3.Scale(inst.position, data.size);
                int idx = trees.Count;
                trees.Add(new Vector4(p.x, p.y, p.z, inst.heightScale));
                var key = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
                if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>();
                l.Add(idx);
            }
            Debug.Log($"KINO: Pfadcheck kennt {trees.Count} Baeume, Kronenkasten {crown.size}");
        }

        /// <summary>Distance from p to the nearest tree crown (an ellipsoid 90 % of the mesh's bounds); negative inside.</summary>
        public float LeafDistance(Vector3 p)
        {
            float best = 1e9f;
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    if (!grid.TryGetValue(new Vector2Int(cx + i, cz + j), out var l)) continue;
                    foreach (int idx in l)
                    {
                        var t = trees[idx];
                        float sc = Mathf.Max(0.2f, t.w);
                        var c = new Vector3(t.x, t.y, t.z) + crown.center * sc;
                        var r = crown.extents * (0.9f * sc);
                        var d = p - c;
                        float n = Mathf.Sqrt(d.x * d.x / (r.x * r.x) + d.y * d.y / (r.y * r.y) + d.z * d.z / (r.z * r.z));
                        float dist = (n - 1f) * Mathf.Min(r.x, Mathf.Min(r.y, r.z));
                        if (dist < best) best = dist;
                    }
                }
            return best;
        }

        // ---- crowns as dense-enough foliage: the length of a line of sight inside the crowns ----

        /// <summary>A crown's ellipsoid (centre, semi-axes).</summary>
        public struct Crown { public Vector3 c, r; public float rmax; }

        /// <summary>The crowns whose centre is within radius of p (for the planner, which asks many questions about one place).</summary>
        public List<Crown> CrownsNear(Vector3 p, float radius)
        {
            var res = new List<Crown>();
            int n = Mathf.CeilToInt(radius / Cell) + 1;
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (int i = -n; i <= n; i++)
                for (int j = -n; j <= n; j++)
                {
                    if (!grid.TryGetValue(new Vector2Int(cx + i, cz + j), out var l)) continue;
                    foreach (int idx in l)
                    {
                        var t = trees[idx];
                        float sc = Mathf.Max(0.2f, t.w);
                        var cr = new Crown { c = new Vector3(t.x, t.y, t.z) + crown.center * sc, r = crown.extents * (0.9f * sc) };
                        cr.rmax = Mathf.Max(cr.r.x, Mathf.Max(cr.r.y, cr.r.z));
                        if ((cr.c - p).sqrMagnitude < (radius + cr.rmax) * (radius + cr.rmax)) res.Add(cr);
                    }
                }
            return res;
        }

        /// <summary>The length (m) of the segment a to b that lies inside the crowns' ellipsoids (summed over crowns).</summary>
        public static float CrownChord(List<Crown> crowns, Vector3 a, Vector3 b)
        {
            var d = b - a; float len = d.magnitude;
            if (len < 1e-4f) return 0f;
            float total = 0f;
            foreach (var cr in crowns)
            {
                // quick reject: distance of the crown's centre to the segment
                float tc = Mathf.Clamp01(Vector3.Dot(cr.c - a, d) / (len * len));
                if ((a + d * tc - cr.c).sqrMagnitude > cr.rmax * cr.rmax) continue;
                var o = a - cr.c;
                var o2 = new Vector3(o.x / cr.r.x, o.y / cr.r.y, o.z / cr.r.z);
                var d2 = new Vector3(d.x / cr.r.x, d.y / cr.r.y, d.z / cr.r.z);
                float A = Vector3.Dot(d2, d2), B = 2f * Vector3.Dot(o2, d2), C = Vector3.Dot(o2, o2) - 1f;
                float disc = B * B - 4f * A * C;
                if (disc <= 0f) continue;
                float sq = Mathf.Sqrt(disc);
                float t1 = Mathf.Clamp01((-B - sq) / (2f * A)), t2 = Mathf.Clamp01((-B + sq) / (2f * A));
                total += (t2 - t1) * len;
            }
            return total;
        }

        /// <summary>The line of sight from a to b is blocked: a collider on the way (trunks, buildings, fences, street furniture) or
        /// at least `chordLimit` metres of it inside crowns (a plane tree's crown is not a solid ball: a thin edge lets the picture through).</summary>
        public bool Occluded(List<Crown> crowns, Vector3 a, Vector3 b, float chordLimit = 1.2f)
        {
            if (Physics.Linecast(a, b, Mask, QueryTriggerInteraction.Ignore)) return true;
            return CrownChord(crowns, a, b) >= chordLimit;
        }

        static readonly Vector3[] Dirs = MakeDirs();
        static Vector3[] MakeDirs()
        {
            var l = new List<Vector3>();
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                    if (x != 0 || y != 0 || z != 0) l.Add(new Vector3(x, y, z).normalized);
            return l.ToArray();
        }

        const int Mask = ~(1 << 2);

        /// <summary>Tests one point (the envelope's centre) and adds it to the result. who: "Kamera" or "Drohne".</summary>
        public void Point(Result r, Vector3 pos, float R, float t, bool drone, bool havePrev, Vector3 prev)
        {
            bool hit = false; string why = "";
            bool overlap = Physics.CheckSphere(pos, R, Mask, QueryTriggerInteraction.Ignore);
            if (overlap) { hit = true; why = "Huelle ueberlappt"; }
            else if (havePrev)
            {
                var d = pos - prev; float len = d.magnitude;
                if (len > 1e-4f && Physics.SphereCast(prev, R, d / len, out var sh, len, Mask, QueryTriggerInteraction.Ignore)) { hit = true; why = "Sweep trifft " + sh.collider.name; }
            }
            float clear = 1e9f; string near = "";
            foreach (var dir in Dirs)
                if (Physics.Raycast(pos, dir, out var h, 60f, Mask, QueryTriggerInteraction.Ignore) && h.distance < clear) { clear = h.distance; near = h.collider.name; }
            if (Physics.Raycast(pos, Vector3.down, out var wh, 300f, Mask, QueryTriggerInteraction.Ignore) && wh.collider.name.Contains("Rhein"))
                r.waterMin = Mathf.Min(r.waterMin, wh.distance);
            float leaf = LeafDistance(pos);
            if (!drone) r.leafMin = Mathf.Min(r.leafMin, leaf);
            string who = drone ? "Drohne" : "Kamera";
            if (leaf < R) { hit = true; r.Note(who, "Laub (Baumkrone, Ellipsoid)", t, pos, R - leaf); if (why.Length == 0) why = "Laub (Baumkrone)"; }
            if (clear < R || overlap) { hit = true; if (why.Length == 0) why = "Abstand " + clear.ToString("F2") + " m zu " + near; r.Note(who, (why.StartsWith("Sweep") ? why : "feste Flaeche " + near), t, pos, R - Mathf.Min(clear, R)); }
            else if (why.StartsWith("Sweep")) r.Note(who, why, t, pos, 0f);
            if (drone)
            {
                r.droneChecked = true;
                if (clear < r.droneMinDist) { r.droneMinDist = clear; r.droneMinT = t; r.droneMinPos = pos; }
                if (hit) { r.droneHits++; if (r.hits.Count < 40) r.hits.Add($"Drohne t={t:F2} bei ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}): {why}"); }
            }
            else
            {
                r.samples++;
                if (clear < r.minDist) { r.minDist = clear; r.minT = t; r.minPos = pos; }
                if (hit) { r.camHits++; if (r.hits.Count < 40) r.hits.Add($"Kamera t={t:F2} bei ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}): {why}"); }
            }
        }

        /// <summary>The whole path of a shot (camera, and the drone if the shot flies one), from -handle to duration + handle.</summary>
        public Result Run(KinoShot s, float camR, float droneR, Func<float, Vector3?> dronePos, float handle, float step = 1f / 120f)
        {
            var r = new Result { id = s.id, camR = camR, droneR = droneR };
            bool havePrev = false, haveDPrev = false; Vector3 prev = Vector3.zero, dprev = Vector3.zero;
            for (float t = -handle; t <= s.duration + handle + 1e-4f; t += step)
            {
                var pose = s.Sample(t);
                var p = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
                Point(r, p, camR, t, false, havePrev, prev);
                prev = p; havePrev = true;
                var dp = dronePos?.Invoke(t);
                if (dp.HasValue)
                {
                    Point(r, dp.Value, droneR, t, true, haveDPrev, dprev);
                    if (t >= 0f && t <= s.duration)
                    {
                        // is the drone visible? a collider or a tree's crown on the way from the camera to the drone
                        r.occlSamples++;
                        bool blocked = Physics.Linecast(p, dp.Value, Mask, QueryTriggerInteraction.Ignore);
                        if (!blocked)
                        {
                            float len = Vector3.Distance(p, dp.Value);
                            for (float d = 0.3f; d < len - 0.1f && !blocked; d += 0.25f)
                                if (LeafDistance(Vector3.Lerp(p, dp.Value, d / len)) < 0f) blocked = true;
                        }
                        if (blocked) { r.occl++; if (r.occlFirst < 0) r.occlFirst = t; r.occlLast = t; }
                    }
                    dprev = dp.Value; haveDPrev = true;
                }
            }
            return r;
        }
    }
}
