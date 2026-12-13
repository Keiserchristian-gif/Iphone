using System;
using System.Collections.Generic;
using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Finds where the facade details of <see cref="FacadeDetail"/> go (Agent haeuser). Every facade wall of the tile
    /// meshes is a planar polygon whose uv is the facade texture in metres (u along the wall, v above the building's
    /// foot), so the painted windows, doors and shop fronts of its style (FacadeGen.Layout) are known in uv. A part
    /// is placed where its whole outline lies on the wall; the long parts (plinth, cornice, floor bands) run along the
    /// wall's horizontal extent at their height; quoins and the corner pieces of the long parts go only to outer
    /// corners (found from the wall that meets the end). The result is a compact list (walls + items, FacadeDetail.Write).
    /// </summary>
    public static class FacadeDetailImport
    {
        public sealed class WallG
        {
            public int building, sub; public FacadeGen.Style style;
            public Vector3 O, E, N; public float k;
            public readonly List<Vector2> uv = new List<Vector2>();   // three per triangle
            public float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            public int index = -1;
        }

        public sealed class Stats
        {
            public int walls, skipped, windows, shutters, flowers, doors, shops, awnings, runs, quoins, items;
            public int roofPlanes, roofWindows, antennas, dishes, roofUnits;
            public override string ToString() =>
                $"Wände {walls} (ohne Zuordnung {skipped}), Fenster {windows} (Fensterläden {shutters}, Blumenkästen {flowers}), " +
                $"Türen {doors}, Schaufenster {shops} (Markisen {awnings}), Sockel/Gesimse/Bänder {runs}, Eckquader {quoins}, " +
                $"Dachflächen {roofPlanes} (Dachfenster {roofWindows}, Antennen {antennas}, Satellitenschüsseln {dishes}, " +
                $"Klima-/Lüftungsgeräte {roofUnits}), Einträge {items}";
        }

        const float Eps = 0.004f;

        // ------------------------------------------------------------------------------------------ walls

        /// <summary>The facade walls of one tile mesh: triangles joined by shared vertices, one uv mapping each.</summary>
        public static List<WallG> Walls(Mesh mesh, string[] subStyle, Stats st)
        {
            var res = new List<WallG>();
            var pos = mesh.vertices; var nrm = mesh.normals; var uv = mesh.uv;
            var ids = new List<Vector2>();
            mesh.GetUVs(BuildingCheck.UvChannel, ids);
            if (ids.Count != pos.Length) return res;
            var parent = new int[pos.Length];
            for (int s = 0; s < mesh.subMeshCount && s < subStyle.Length; s++)
            {
                if (subStyle[s] == null) continue;
                var style = FacadeGen.Find(subStyle[s]);
                if (style.kind != 0) continue;   // churches and rubble walls keep their painted openings
                var tris = mesh.GetTriangles(s);
                for (int i = 0; i < tris.Length; i++) parent[tris[i]] = tris[i];
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = Find(parent, tris[t]);
                    parent[Find(parent, tris[t + 1])] = a;
                    parent[Find(parent, tris[t + 2])] = a;
                }
                var byRoot = new Dictionary<int, WallG>();
                var bad = new HashSet<int>();
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    int root = Find(parent, i0);
                    if (bad.Contains(root)) continue;
                    // the uv -> world mapping of this triangle: P = O + U u + V v
                    Vector2 d1 = uv[i1] - uv[i0], d2 = uv[i2] - uv[i0];
                    float det = d1.x * d2.y - d2.x * d1.y;
                    if (Mathf.Abs(det) < 1e-7f) continue;
                    Vector3 e1 = pos[i1] - pos[i0], e2 = pos[i2] - pos[i0];
                    Vector3 U = (e1 * d2.y - e2 * d1.y) / det, V = (e2 * d1.x - e1 * d2.x) / det;
                    if ((V - Vector3.up).sqrMagnitude > 1e-4f || Mathf.Abs(U.y) > 1e-3f || U.sqrMagnitude < 0.01f) { bad.Add(root); continue; }
                    Vector3 O = pos[i0] - U * uv[i0].x - V * uv[i0].y;
                    if (!byRoot.TryGetValue(root, out var w))
                    {
                        float k = U.magnitude;
                        var n = nrm[i0] + nrm[i1] + nrm[i2]; n.y = 0f;
                        if (n.sqrMagnitude < 1e-6f) { bad.Add(root); continue; }
                        w = new WallG { building = (int)ids[i0].x, sub = s, style = style, O = O, E = U / k, k = k, N = n.normalized };
                        byRoot[root] = w;
                    }
                    else if ((U - w.E * w.k).sqrMagnitude > 1e-5f || (O - w.O).sqrMagnitude > 4e-4f) { bad.Add(root); continue; }
                    foreach (int i in new[] { i0, i1, i2 })
                    {
                        var q = uv[i];
                        w.uv.Add(q);
                        w.u0 = Mathf.Min(w.u0, q.x); w.u1 = Mathf.Max(w.u1, q.x);
                        w.v0 = Mathf.Min(w.v0, q.y); w.v1 = Mathf.Max(w.v1, q.y);
                    }
                }
                foreach (var kv in byRoot)
                {
                    if (bad.Contains(kv.Key)) { st.skipped++; continue; }
                    if ((kv.Value.u1 - kv.Value.u0) * kv.Value.k < 0.8f) continue;
                    // the normal points out of the building, the texture's u along E: make N horizontal and square to E
                    var w = kv.Value;
                    var n = Vector3.Cross(w.E, Vector3.up);
                    w.N = Vector3.Dot(n, w.N) >= 0f ? n.normalized : -n.normalized;
                    res.Add(w);
                }
            }
            st.walls += res.Count;
            return res;
        }

        static int Find(int[] p, int x)
        {
            while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; }
            return x;
        }

        // ------------------------------------------------------------------------------------------ uv queries

        /// <summary>True if (u, v) lies on the wall (within tol metres of texture).</summary>
        public static bool Inside(WallG w, float u, float v, float tol = Eps)
        {
            if (u < w.u0 - tol || u > w.u1 + tol || v < w.v0 - tol || v > w.v1 + tol) return false;
            var p = new Vector2(u, v);
            for (int t = 0; t < w.uv.Count; t += 3)
                if (InTri(p, w.uv[t], w.uv[t + 1], w.uv[t + 2], tol)) return true;
            return false;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c, float tol)
        {
            float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (Mathf.Abs(area) < 1e-9f) return false;
            float s = Mathf.Sign(area);
            return s * Edge(a, b, p) >= -tol * (b - a).magnitude && s * Edge(b, c, p) >= -tol * (c - b).magnitude && s * Edge(c, a, p) >= -tol * (a - c).magnitude;
        }

        static float Edge(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        /// <summary>True if the rectangle lies on the wall (corners, edge midpoints and centre, inset a little).</summary>
        public static bool RectInside(WallG w, float u0, float u1, float v0, float v1)
        {
            const float In = 0.006f;
            u0 += In; u1 -= In; v0 += In; v1 -= In;
            float um = (u0 + u1) * 0.5f, vm = (v0 + v1) * 0.5f;
            return Inside(w, u0, v0) && Inside(w, u1, v0) && Inside(w, u1, v1) && Inside(w, u0, v1) &&
                   Inside(w, um, v0) && Inside(w, um, v1) && Inside(w, u0, vm) && Inside(w, u1, vm) && Inside(w, um, vm);
        }

        /// <summary>The parts of the horizontal line at v that lie on the wall, as sorted, merged [a, b] intervals.</summary>
        public static List<Vector2> Runs(WallG w, float v)
        {
            var iv = new List<Vector2>();
            for (int t = 0; t < w.uv.Count; t += 3)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int e = 0; e < 3; e++)
                {
                    Vector2 a = w.uv[t + e], b = w.uv[t + (e + 1) % 3];
                    if ((a.y - v) * (b.y - v) > 0f || Mathf.Abs(a.y - b.y) < 1e-7f) continue;
                    float x = a.x + (b.x - a.x) * (v - a.y) / (b.y - a.y);
                    lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
                }
                if (hi > lo) iv.Add(new Vector2(lo, hi));
            }
            iv.Sort((a, b) => a.x.CompareTo(b.x));
            var res = new List<Vector2>();
            foreach (var x in iv)
            {
                if (res.Count > 0 && x.x <= res[res.Count - 1].y + 0.002f) res[res.Count - 1] = new Vector2(res[res.Count - 1].x, Mathf.Max(res[res.Count - 1].y, x.y));
                else res.Add(x);
            }
            return res;
        }

        /// <summary>Intersection of two interval lists.</summary>
        static List<Vector2> Cut(List<Vector2> a, List<Vector2> b)
        {
            var res = new List<Vector2>();
            foreach (var x in a)
                foreach (var y in b)
                {
                    float lo = Mathf.Max(x.x, y.x), hi = Mathf.Min(x.y, y.y);
                    if (hi > lo + 0.01f) res.Add(new Vector2(lo, hi));
                }
            return res;
        }

        /// <summary>Highest v of the wall above (u, vFrom) without leaving it.</summary>
        static float TopAt(WallG w, float u, float vFrom)
        {
            float v = vFrom;
            while (v + 0.1f <= w.v1 + 0.01f && Inside(w, u, v + 0.1f)) v += 0.1f;
            return v;
        }

        static Vector3 World(WallG w, float u, float v) => w.O + w.E * (u * w.k) + Vector3.up * v;

        /// <summary>
        /// The kind of the corner at the end of a wall (world point x on the corner, out = direction beyond the end):
        /// +1 outer corner (the meeting wall faces along out), -1 inner corner, 0 none found (party wall, open end).
        /// </summary>
        static int Corner(List<WallG> all, Dictionary<int, List<WallG>> byCell, WallG w, Vector3 x, Vector3 dirOut)
        {
            foreach (var o in Near(byCell, x))
            {
                if (o == w) continue;
                float dn = Vector3.Dot(o.N, dirOut);
                if (Mathf.Abs(dn) < 0.5f) continue;
                if (Mathf.Abs(Vector3.Dot(x - o.O, o.N)) > 0.08f) continue;
                float u = Vector3.Dot(x - o.O, o.E) / o.k, v = x.y - o.O.y;
                if (!Inside(o, u, v, 0.1f / o.k)) continue;
                return dn > 0f ? 1 : -1;
            }
            return 0;
        }

        /// <summary>True if another wall continues this one in the same plane beyond the end point x.</summary>
        static bool Continues(Dictionary<int, List<WallG>> byCell, WallG w, Vector3 x, Vector3 dirOut)
        {
            var y = x + dirOut * 0.1f;
            foreach (var o in Near(byCell, y))
            {
                if (o == w || Vector3.Dot(o.N, w.N) < 0.995f) continue;
                if (Mathf.Abs(Vector3.Dot(y - o.O, o.N)) > 0.05f) continue;
                float u = Vector3.Dot(y - o.O, o.E) / o.k, v = y.y - o.O.y;
                if (Inside(o, u, v, 0.02f)) return true;
            }
            return false;
        }

        const float GridM = 16f;
        static int GridKey(float x, float z) => ((Mathf.FloorToInt(x / GridM) + 32768) << 16) | ((Mathf.FloorToInt(z / GridM) + 32768) & 0xffff);

        static IEnumerable<WallG> Near(Dictionary<int, List<WallG>> byCell, Vector3 p)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (byCell.TryGetValue(GridKey(p.x + dx * GridM, p.z + dz * GridM), out var l))
                        foreach (var w in l) yield return w;
        }

        static Dictionary<int, List<WallG>> Grid(List<WallG> walls)
        {
            var g = new Dictionary<int, List<WallG>>();
            foreach (var w in walls)
            {
                var a = World(w, w.u0, 0f); var b = World(w, w.u1, 0f);
                var keys = new HashSet<int>();
                float len = Vector3.Distance(a, b);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / (GridM * 0.5f)));
                for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); keys.Add(GridKey(p.x, p.z)); }
                foreach (int k in keys) { if (!g.TryGetValue(k, out var l)) g[k] = l = new List<WallG>(); l.Add(w); }
            }
            return g;
        }

        static float Hash(int a, int b, int c = 0)
        {
            uint h = 2166136261u;
            h = (h ^ (uint)a) * 16777619u; h = (h ^ (uint)b) * 16777619u; h = (h ^ (uint)c) * 16777619u;
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xffffff) / (float)0x1000000;
        }

        // ------------------------------------------------------------------------------------------ items

        /// <summary>The items of all walls of one tile, appended to the lists.</summary>
        public static void Items(List<WallG> walls, Func<Vector3, float> ground, List<FacadeDetail.Wall> outWalls,
                                 List<FacadeDetail.Item> outItems, Stats st)
        {
            var grid = Grid(walls);
            var layouts = new Dictionary<string, (float[] tone, float[] curtain, int[] shop)>();
            foreach (var w in walls)
            {
                var s = w.style;
                if (!layouts.TryGetValue(s.name, out var lay))
                {
                    FacadeGen.Layout(s, out var tone, out var curtain, out var shop);
                    layouts[s.name] = lay = (tone, curtain, shop);
                }
                int before = outItems.Count;
                int wi = outWalls.Count;
                AddWall(w, wi, lay.curtain, lay.shop, walls, grid, ground, outItems, st);
                if (outItems.Count > before)
                {
                    w.index = wi;
                    outWalls.Add(new FacadeDetail.Wall { o = w.O, e = w.E, n = w.N, s = Vector3.up, k = w.k });
                }
            }
        }

        static void AddWall(WallG w, int wi, float[] curtain, int[] shopKind, List<WallG> all, Dictionary<int, List<WallG>> grid,
                            Func<Vector3, float> ground, List<FacadeDetail.Item> items, Stats st)
        {
            var s = w.style;
            bool modern = s.name == "Nachkrieg" || s.name == "Moderne";
            float bayW = FacadeGen.WidthM / s.bays, hw = s.winW * 0.5f;
            int b = w.building;
            // the stone of this house: white painted or sandstone surrounds (old town), sandstone (baroque, Gründerzeit,
            // palace), plain white bands and metal or stone sills (post-war)
            byte stone = (byte)(s.name == "Altstadt" ? (Hash(b, 1) < 0.55f ? FacadeDetail.MatWhite : FacadeDetail.MatSandstone)
                              : modern ? FacadeDetail.MatWhite : FacadeDetail.MatSandstone);
            float fd = s.name == "Altstadt" ? 0.035f : s.name == "Barock" ? 0.05f : s.name == "Schloss" ? 0.065f : 0.055f;
            bool metalSills = modern && Hash(b, 2) < 0.6f;
            int shutterRegion = s.name == "Altstadt" ? (Hash(b, 3) < 0.6f ? 0 : 1) : (Hash(b, 3) < 0.65f ? 1 : 0);
            int topRow = FacadeGen.TopFloorRow(s);
            int k0 = Mathf.FloorToInt(w.u0 / bayW) - 1, k1 = Mathf.CeilToInt(w.u1 / bayW) + 1;
            var doors = new List<float>();
            for (int k = k0; k <= k1; k++)
            {
                float c = (k + 0.5f) * bayW;
                int bay = ((k % s.bays) + s.bays) % s.bays;
                // upper floors
                for (int f = 0; f <= topRow; f++)
                {
                    float sill = s.groundH + 0.35f + f * s.floorH + 0.85f, top = sill + s.winH;
                    if (sill - 0.2f > w.v1) break;
                    float ext = s.shutters ? hw + 0.04f + hw * 0.92f : modern ? hw + 0.11f : hw + (s.lintel ? 0.26f : 0.17f);
                    float vt = top + (s.lintel ? 0.45f : modern ? 0.02f : 0.17f);
                    if (!RectInside(w, c - ext, c + ext, sill - 0.08f, vt)) continue;
                    int wiTex = Mathf.Min(curtain.Length - 1, f * s.bays + bay);
                    int fl = 0;
                    if (modern) fl |= metalSills ? FacadeDetail.FMetalSill : 0;
                    else fl |= FacadeDetail.FFrame;
                    if (s.lintel) fl |= FacadeDetail.FLintel;
                    if (s.shutters) { fl |= FacadeDetail.FShutters; if (shutterRegion == 1) fl |= FacadeDetail.FShutterGrey; st.shutters++; }
                    if (FacadeGen.HasFlowers(s, curtain, wiTex)) { fl |= FacadeDetail.FFlower; st.flowers++; }
                    items.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TWindow, mat = stone, flags = (ushort)fl,
                                                      a = c, b = sill, c = top, d = hw, f = fd, g = hw * 0.92f });
                    st.windows++;
                }
                // ground floor
                int kind = shopKind[bay];
                if (kind == 1)
                {
                    float top = 2.62f;
                    if (!RectInside(w, c - 0.85f, c + 0.95f, 0.05f, top + 0.24f)) continue;
                    doors.Add(c);
                    int fl = FacadeDetail.FNumber | (s.arches ? FacadeDetail.FArch : 0);
                    var foot = World(w, c, 0f) + w.N * 0.4f;
                    float g = ground(foot) - w.O.y;
                    if (g > -0.4f && g < 0.35f) fl |= FacadeDetail.FStep;
                    items.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TDoor, mat = stone, flags = (ushort)fl,
                                                      a = c, b = top, c = g, d = c + 0.72f, f = Hash(b, k, 7), g = 0f });
                    st.doors++;
                }
                else if (kind == 0)
                {
                    float shw = bayW * 0.38f, bottom = 0.65f, top = s.groundH - 0.75f;
                    if (!RectInside(w, c - shw - 0.13f, c + shw + 0.13f, bottom - 0.12f, top + (s.arches ? (shw + 0.08f) * 0.6f + 0.05f : 0.1f))) continue;
                    int fl = s.arches ? FacadeDetail.FArch : 0;
                    float hk = Hash(b, k, 11);
                    if (!s.arches && hk < 0.38f) { fl |= FacadeDetail.FAwning; st.awnings++; }
                    items.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TShop, mat = stone, flags = (ushort)fl,
                                                      a = c, b = shw, c = bottom, d = top, f = Hash(b, k, 13), g = 0f });
                    st.shops++;
                }
                else
                {
                    float sill = 1.3f, top = s.groundH - 1.1f;
                    if (!RectInside(w, c - hw - 0.11f, c + hw + 0.11f, sill - 0.08f, top + 0.09f)) continue;
                    items.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TWindow, mat = stone,
                                                      flags = (ushort)(FacadeDetail.FFrame | FacadeDetail.FPlain), a = c, b = sill, c = top, d = hw, f = 0.045f, g = 0f });
                    st.windows++;
                }
            }

            // the long parts: basalt plinth (broken at the doors), the cornice over the ground floor, floor bands
            AddRuns(w, wi, FacadeDetail.TPlinth, FacadeDetail.MatBasalt, 0f, 0.55f, Cut(Runs(w, 0.03f), Runs(w, 0.52f)), doors, all, grid, items, st);
            if (modern)
                AddRuns(w, wi, FacadeDetail.TFlatBand, stone, s.groundH + 0.05f, 0.22f, Cut(Runs(w, s.groundH + 0.07f), Runs(w, s.groundH + 0.25f)), null, all, grid, items, st);
            else
                AddRuns(w, wi, FacadeDetail.TCornice, stone, s.groundH, 0.35f, Cut(Runs(w, s.groundH + 0.02f), Runs(w, s.groundH + 0.33f)), null, all, grid, items, st);
            if (s.floorBands)
                for (int f = 1; f <= topRow + 1; f++)
                {
                    float v = s.groundH + 0.35f + f * s.floorH;
                    if (v + 0.5f > w.v1) break;
                    AddRuns(w, wi, FacadeDetail.TBand, stone, v, 0.18f, Cut(Runs(w, v + 0.02f), Runs(w, v + 0.16f)), null, all, grid, items, st);
                }

            // quoins at the outer corners
            bool quoins = s.name == "Barock" || s.name == "Gruenderzeit" || s.name == "Schloss" || (s.name == "Altstadt" && Hash(b, 5) < 0.35f);
            if (quoins)
            {
                float v0 = s.groundH + 0.35f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float ue = side > 0 ? w.u1 : w.u0;
                    float uin = ue - side * 0.06f / w.k;
                    if (!Inside(w, uin, v0 + 0.5f)) continue;
                    float top = TopAt(w, uin, v0 + 0.5f) - 0.35f;
                    if (top - v0 < 2f) continue;
                    var x = World(w, ue, v0 + 1f);
                    if (Corner(all, grid, w, x, w.E * side) != 1) continue;
                    int fl = side > 0 ? FacadeDetail.FExtEnd : 0;
                    items.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TQuoin, mat = stone, flags = (ushort)fl,
                                                      a = ue, b = v0, c = top, d = side, f = 0f, g = 0f });
                    st.quoins++;
                }
            }
        }

        /// <summary>Long parts along the intervals, split into pieces of at most 12 m, gaps at the doors.</summary>
        static void AddRuns(WallG w, int wi, byte type, byte mat, float v, float h, List<Vector2> runs, List<float> doors,
                            List<WallG> all, Dictionary<int, List<WallG>> grid, List<FacadeDetail.Item> items, Stats st)
        {
            if (doors != null)
                foreach (float c in doors)
                {
                    var cut = new List<Vector2>();
                    foreach (var r in runs)
                    {
                        if (c + 0.66f <= r.x || c - 0.66f >= r.y) { cut.Add(r); continue; }
                        if (c - 0.66f > r.x + 0.05f) cut.Add(new Vector2(r.x, c - 0.66f));
                        if (c + 0.66f < r.y - 0.05f) cut.Add(new Vector2(c + 0.66f, r.y));
                    }
                    runs = cut;
                }
            float piece = 12f / w.k;
            foreach (var r in runs)
            {
                if ((r.y - r.x) * w.k < 0.3f) continue;
                // ends of the run: an outer corner gets a corner piece (only at the u max end: the wall meeting it there
                // starts its own run at the corner), a run continued by a wall in the same plane no end face
                float vm = v + h * 0.5f;
                bool endCorner = Mathf.Abs(r.y - w.u1) < 0.02f && Corner(all, grid, w, World(w, r.y, vm), w.E) == 1;
                bool endCont = Continues(grid, w, World(w, r.y, vm), w.E);
                bool startCont = Continues(grid, w, World(w, r.x, vm), -w.E);
                int n = Mathf.Max(1, Mathf.CeilToInt((r.y - r.x) / piece));
                for (int i = 0; i < n; i++)
                {
                    float a = r.x + (r.y - r.x) * i / n, b = r.x + (r.y - r.x) * (i + 1) / n;
                    int fl = 0;
                    if (i == 0 && !startCont) fl |= FacadeDetail.FCapStart;
                    if (i == n - 1)
                    {
                        if (endCorner) fl |= FacadeDetail.FExtEnd | FacadeDetail.FCapEnd;
                        else if (!endCont) fl |= FacadeDetail.FCapEnd;
                    }
                    items.Add(new FacadeDetail.Item { wall = wi, type = type, mat = mat, flags = (ushort)fl, a = a, b = b, c = v, d = h });
                    st.runs++;
                }
            }
        }

        // ------------------------------------------------------------------------------------------ roofs

        sealed class Plane
        {
            public int building; public Vector3 n, O, E, S; public float area;
            public readonly List<Vector3> pts = new List<Vector3>();   // three per triangle (world)
            public readonly List<Vector2> uv = new List<Vector2>();    // the same in the plane's (u, v)
            public float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
        }

        /// <summary>
        /// Things on the roofs of one tile: roof windows in the slopes, a TV aerial on some ridges, a satellite dish
        /// on some slopes facing south, air conditioning and ventilation units on flat roofs. They keep clear of the
        /// dormers, chimneys and eaves of the house (the attachments of the pipeline) and of the roof's edges.
        /// </summary>
        public static void RoofItems(Mesh mesh, int roofSub, int flatSub, List<FacadeDetail.Wall> outWalls, List<FacadeDetail.Item> outItems, Stats st)
        {
            var pos = mesh.vertices;
            var ids = new List<Vector2>();
            mesh.GetUVs(BuildingCheck.UvChannel, ids);
            if (ids.Count != pos.Length) return;
            var att = new Dictionary<int, List<Vector3>>();   // points on the attachments: corners, edge middles, centres
            var planes = new Dictionary<(int, int, int, int, int), Plane>();
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                var tris = mesh.GetTriangles(sm);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    var id = ids[tris[t]];
                    int bid = (int)id.x;
                    Vector3 a = pos[tris[t]], b = pos[tris[t + 1]], c = pos[tris[t + 2]];
                    if (id.y > BuildingCheck.KindDetail - 0.5f)
                    {
                        if (!att.TryGetValue(bid, out var l)) att[bid] = l = new List<Vector3>();
                        l.Add(a); l.Add(b); l.Add(c); l.Add((a + b) * 0.5f); l.Add((b + c) * 0.5f); l.Add((c + a) * 0.5f); l.Add((a + b + c) / 3f);
                        continue;
                    }
                    if (sm != roofSub && sm != flatSub) continue;
                    var cr = Vector3.Cross(b - a, c - a);
                    float ar = cr.magnitude * 0.5f;
                    if (ar < 1e-4f) continue;
                    var n = cr.normalized;
                    if (n.y < 0f) n = -n;
                    if (n.y < 0.3f) continue;
                    var key = (bid, Mathf.RoundToInt(n.x * 25f), Mathf.RoundToInt(n.y * 25f), Mathf.RoundToInt(n.z * 25f), Mathf.RoundToInt(Vector3.Dot(n, a) * 3f));
                    if (!planes.TryGetValue(key, out var pl)) planes[key] = pl = new Plane { building = bid, n = n, O = a };
                    pl.area += ar;
                    pl.pts.Add(a); pl.pts.Add(b); pl.pts.Add(c);
                }
            }
            var antennaDone = new HashSet<int>();
            var dishDone = new HashSet<int>();
            var unitArea = new Dictionary<int, float>();
            foreach (var pl in planes.Values)
            {
                if (pl.area < 10f) continue;
                bool flat = pl.n.y > 0.97f;
                if (!flat && pl.n.y > 0.95f) continue;
                var n = flat ? Vector3.up : pl.n;
                var e = flat ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
                var sdir = Vector3.Cross(n, e).normalized;
                if (!flat && sdir.y < 0f) { e = -e; sdir = -sdir; }
                pl.n = n; pl.E = e; pl.S = sdir;
                foreach (var p in pl.pts)
                {
                    var q = new Vector2(Vector3.Dot(p - pl.O, e), Vector3.Dot(p - pl.O, sdir));
                    pl.uv.Add(q);
                    pl.u0 = Mathf.Min(pl.u0, q.x); pl.u1 = Mathf.Max(pl.u1, q.x);
                    pl.v0 = Mathf.Min(pl.v0, q.y); pl.v1 = Mathf.Max(pl.v1, q.y);
                }
                int b = pl.building;
                att.TryGetValue(b, out var obst);
                var placed = new List<Vector4>();   // u0, v0, u1, v1 of what stands on this plane
                int wi = outWalls.Count;
                int before = outItems.Count;
                if (flat)
                {
                    // units on flat roofs: in a row through the middle of the roof, clear of the parapet
                    if (Hash(b, 51) > 0.55f || pl.area < 50f) continue;
                    unitArea.TryGetValue(b, out float done);
                    if (done > 0f) continue;
                    unitArea[b] = pl.area;
                    int want = 1 + (pl.area > 200f ? 1 : 0) + (pl.area > 500f ? 1 : 0) + (pl.area > 1200f ? 1 : 0);
                    float um = (pl.u0 + pl.u1) * 0.5f, vm = (pl.v0 + pl.v1) * 0.5f;
                    for (int i = 0; i < 40 && placed.Count < want; i++)
                    {
                        float du = ((i % 8) - 3.5f) * 1.7f, dv = ((i / 8) - 2f) * 1.6f;
                        float hu = 0.5f + 0.3f * Hash(b, i, 52), d = 0.6f + 0.3f * Hash(b, i, 53);
                        var r = new Vector4(um + du - hu, vm + dv, um + du + hu, vm + dv + d);
                        if (!Free(pl, r, 0.9f, obst, placed)) continue;
                        placed.Add(r);
                        outItems.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TRoofUnit, mat = FacadeDetail.MatAtlas,
                            a = (r.x + r.z) * 0.5f, b = r.y, c = r.z - r.x, d = r.w - r.y, f = 0.6f + 0.5f * Hash(b, i, 54) });
                        st.roofUnits++;
                    }
                }
                else
                {
                    // roof windows: on about half of the houses, one or two per slope, low in the middle
                    if (Hash(b, 40) < 0.5f)
                    {
                        int want = pl.area > 70f && Hash(b, 42) < 0.6f ? 2 : 1;
                        float span = pl.v1 - pl.v0;
                        for (int i = 0; i < 60 && placed.Count < want; i++)
                        {
                            float frac = 0.22f + 0.05f * (i / 12);
                            float du = ((i % 12) / 2) * 0.7f * ((i & 1) == 0 ? 1f : -1f);
                            float um = (pl.u0 + pl.u1) * 0.5f + du + (Hash(b, 44) - 0.5f) * 2f;
                            bool big = Hash(b, 45) < 0.3f;
                            float hw = big ? 0.57f : 0.39f, len = big ? 1.40f : 1.18f;
                            var r = new Vector4(um - hw, pl.v0 + span * frac, um + hw, pl.v0 + span * frac + len);
                            if (!Free(pl, r, 0.5f, obst, placed, 1.2f)) continue;
                            placed.Add(r);
                            outItems.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TRoofWindow, mat = FacadeDetail.MatAtlas,
                                a = um, b = r.y, c = hw * 2f, d = len });
                            st.roofWindows++;
                        }
                    }
                    // a satellite dish on a slope facing south (z is north)
                    if (!dishDone.Contains(b) && pl.n.z < -0.25f && Hash(b, 43) < 0.08f)
                    {
                        float span = pl.v1 - pl.v0;
                        for (int i = 0; i < 20; i++)
                        {
                            float uu = pl.u0 + 1.2f + i * 0.6f, vv = pl.v0 + span * 0.35f;
                            var r = new Vector4(uu - 0.45f, vv - 0.45f, uu + 0.45f, vv + 0.45f);
                            if (!Free(pl, r, 0.3f, obst, placed)) continue;
                            placed.Add(r);
                            dishDone.Add(b);
                            outItems.Add(new FacadeDetail.Item { wall = wi, type = FacadeDetail.TDish, mat = FacadeDetail.MatAtlas, a = uu, b = vv });
                            st.dishes++;
                            break;
                        }
                    }
                }
                if (outItems.Count > before)
                {
                    outWalls.Add(new FacadeDetail.Wall { o = pl.O, e = pl.E, n = pl.n, s = pl.S, k = 1f });
                    st.roofPlanes++;
                }
                // a TV aerial on the ridge of some houses (one per house): at the top edge of the slope, a little in
                if (!flat && !antennaDone.Contains(b) && Hash(b, 47) < 0.09f && pl.area > 25f)
                {
                    float best = float.MinValue; Vector3 top = default;
                    foreach (var p in pl.pts) if (p.y > best) { best = p.y; top = p; }
                    float um = (pl.u0 + pl.u1) * 0.5f, ut = Vector3.Dot(top - pl.O, pl.E);
                    var pt = top + pl.E * Mathf.Clamp(um - ut, -1.5f, 1.5f);
                    antennaDone.Add(b);
                    int aw = outWalls.Count;
                    outWalls.Add(new FacadeDetail.Wall { o = pt, e = Vector3.right, n = Vector3.forward, s = Vector3.up, k = 1f });
                    outItems.Add(new FacadeDetail.Item { wall = aw, type = FacadeDetail.TAntenna, mat = FacadeDetail.MatAtlas,
                        c = 2.2f + 1.2f * Hash(b, 48), f = Hash(b, 49), g = Hash(b, 50) * Mathf.PI });
                    st.antennas++;
                }
            }
        }

        static bool InPlane(Plane pl, float u, float v)
        {
            var p = new Vector2(u, v);
            for (int t = 0; t < pl.uv.Count; t += 3)
                if (InTri(p, pl.uv[t], pl.uv[t + 1], pl.uv[t + 2], 0.001f)) return true;
            return false;
        }

        /// <summary>True if rectangle r (u0, v0, u1, v1) with margin m lies on the plane, clear of the house's
        /// attachments and of what already stands there (gap apart).</summary>
        static bool Free(Plane pl, Vector4 r, float m, List<Vector3> obst, List<Vector4> placed, float gap = 0.6f)
        {
            float a = r.x - m, b = r.y - m, c = r.z + m, d = r.w + m;
            float um = (a + c) * 0.5f, vm = (b + d) * 0.5f;
            if (!(InPlane(pl, a, b) && InPlane(pl, c, b) && InPlane(pl, c, d) && InPlane(pl, a, d) &&
                  InPlane(pl, um, b) && InPlane(pl, um, d) && InPlane(pl, a, vm) && InPlane(pl, c, vm) && InPlane(pl, um, vm))) return false;
            foreach (var q in placed)
                if (r.x < q.z + gap && r.z > q.x - gap && r.y < q.w + gap && r.w > q.y - gap) return false;
            if (obst != null)
                foreach (var o in obst)
                {
                    var q = o - pl.O;
                    float h = Vector3.Dot(q, pl.n);
                    if (h < -0.5f || h > 4f) continue;
                    float u = Vector3.Dot(q, pl.E), v = Vector3.Dot(q, pl.S);
                    if (u > r.x - 0.6f && u < r.z + 0.6f && v > r.y - 0.6f && v < r.w + 0.6f) return false;
                }
            return true;
        }

        // ------------------------------------------------------------------------------------------ assets

        /// <summary>
        /// Builds the detail data for all tiles, its materials and the scene object (child of the buildings' root).
        /// subStyle: facade style per building submesh (null where the submesh is no facade).
        /// </summary>
        public static FacadeDetail Build(IList<Mesh> meshes, string[] subStyle, int roofSub, int flatSub, Func<Vector3, float> ground, Transform parent, string gen, out Stats st)
        {
            st = new Stats();
            var outWalls = new List<FacadeDetail.Wall>();
            var outItems = new List<FacadeDetail.Item>();
            foreach (var mesh in meshes)
            {
                var walls = Walls(mesh, subStyle, st);
                Items(walls, ground, outWalls, outItems, st);
                RoofItems(mesh, roofSub, flatSub, outWalls, outItems, st);
            }
            st.items = outItems.Count;
            string path = gen + "/Fassadendetails.bytes";
            using (var fs = File.Create(path))
            using (var bw = new BinaryWriter(fs))
                FacadeDetail.Write(bw, outWalls, outItems);
            AssetDatabase.ImportAsset(path);
            var go = new GameObject("Fassadendetails");
            go.transform.SetParent(parent, false);
            var fdc = go.AddComponent<FacadeDetail>();
            fdc.data = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            fdc.materials = Materials(gen);
            return fdc;
        }

        public static Material[] Materials(string gen)
        {
            var mats = new Material[FacadeDetail.MatCount];
            var sand = StreetImporter.LoadCc0("Concrete012_Color.jpg", false);
            var sandN = StreetImporter.LoadCc0("Concrete012_Normal.jpg", true);
            mats[FacadeDetail.MatSandstone] = Stone(gen, "Detail_Sandstein", new Color(1.02f, 0.94f, 0.80f), sand, sandN, 1.4f, 0.14f);
            mats[FacadeDetail.MatWhite] = Stone(gen, "Detail_Weiss", new Color(1.42f, 1.40f, 1.34f), sand, sandN, 1.6f, 0.10f);
            var bas = StreetImporter.LoadCc0("Granite002A_Color.jpg", false);
            var basN = StreetImporter.LoadCc0("Granite002A_Normal.jpg", true);
            mats[FacadeDetail.MatBasalt] = Stone(gen, "Detail_Basalt", new Color(0.50f, 0.50f, 0.52f), bas, basN, 1.0f, 0.16f);
            Atlas(gen, out var atlas, out var atlasN);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Detail_Atlas" };
            m.SetTexture("_BaseMap", atlas);
            m.SetTexture("_BumpMap", atlasN);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            AssetDatabase.CreateAsset(m, gen + "/Detail_Atlas.mat");
            mats[FacadeDetail.MatAtlas] = m;
            return mats;
        }

        static Material Stone(string gen, string name, Color tint, Texture2D tex, Texture2D nrm, float tileM, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", tint);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(1f / tileM, 1f / tileM)); }
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 0.8f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_EnvironmentReflections", 1f);
            AssetDatabase.CreateAsset(m, $"{gen}/{name}.mat");
            return m;
        }

        // ------------------------------------------------------------------------------------------ atlas

        const int AS = 1024;

        /// <summary>
        /// The detail atlas, painted here: louvred shutters (green, grey, brown), a flower box with geraniums, zinc,
        /// eight enamel house number plates, four awning cloths and wood. Alpha = smoothness. Plus a normal map.
        /// </summary>
        public static void Atlas(string gen, out Texture2D albedo, out Texture2D normal)
        {
            string ap = gen + "/Detail_Atlas.png", np = gen + "/Detail_Atlas_N.png";
            var col = new Color[AS * AS];
            var hgt = new float[AS * AS];
            Shutter(col, hgt, FacadeDetail.AtlasShutterGreen, new Color(0.24f, 0.36f, 0.24f));
            Shutter(col, hgt, FacadeDetail.AtlasShutterGrey, new Color(0.50f, 0.52f, 0.52f));
            Shutter(col, hgt, FacadeDetail.AtlasShutterBrown, new Color(0.36f, 0.24f, 0.16f));
            Flowers(col, hgt, FacadeDetail.AtlasFlowers);
            Fill(col, hgt, FacadeDetail.AtlasMetal, (x, y) =>
            {
                float n = Noise(x * 40f, y * 3f, 3) * 0.06f;
                return (new Color(0.55f + n, 0.57f + n, 0.58f + n, 0.45f), 0.5f);
            });
            Numbers(col, hgt, FacadeDetail.AtlasNumber);
            Awning(col, hgt, FacadeDetail.AtlasAwningRed, new Color(0.62f, 0.10f, 0.09f), new Color(0.90f, 0.88f, 0.82f));
            Awning(col, hgt, FacadeDetail.AtlasAwningGreen, new Color(0.10f, 0.32f, 0.20f), new Color(0.90f, 0.88f, 0.82f));
            Awning(col, hgt, FacadeDetail.AtlasAwningBeige, new Color(0.78f, 0.68f, 0.50f), new Color(0.70f, 0.58f, 0.40f));
            Awning(col, hgt, FacadeDetail.AtlasAwningBlue, new Color(0.12f, 0.20f, 0.40f), new Color(0.88f, 0.87f, 0.84f));
            Fill(col, hgt, FacadeDetail.AtlasWood, (x, y) =>
            {
                float g = Noise(x * 6f, y * 60f, 9) * 0.1f;
                return (new Color(0.34f + g, 0.22f + g * 0.7f, 0.13f + g * 0.5f, 0.2f), 0.5f + g);
            });
            Fill(col, hgt, FacadeDetail.AtlasRoofWindow, (x, y) =>
            {
                // roof window: anthracite aluminium frame, dark glass that mirrors the sky, a handle bar at the top
                float fx = Mathf.Min(x, 1f - x), fy = Mathf.Min(y, 1f - y);
                bool frame = fx < 0.12f || fy < 0.09f;
                if (frame)
                {
                    float n = Noise(x * 20f, y * 20f, 61) * 0.04f;
                    return (new Color(0.22f + n, 0.23f + n, 0.24f + n, 0.45f), fx < 0.04f || fy < 0.03f ? 0.6f : 0.8f);
                }
                if (y > 0.84f && y < 0.89f) return (new Color(0.30f, 0.31f, 0.32f, 0.5f), 0.85f);
                float g = 0.05f + 0.05f * y;
                return (new Color(g * 0.9f, g, g * 1.2f, 0.95f), 0.5f);
            });
            Fill(col, hgt, FacadeDetail.AtlasGrille, (x, y) =>
            {
                // top of an outdoor unit: two round fans behind a grille in grey sheet metal
                float lx = x * 2f, cx = Mathf.Floor(lx) + 0.5f;
                float dx = (lx - cx) * 2f, dy = (y - 0.5f) * 2f;
                float rr = Mathf.Sqrt(dx * dx + dy * dy);
                var sheet = new Color(0.62f, 0.63f, 0.62f, 0.35f);
                if (rr > 0.86f) return (sheet, 0.6f);
                bool ring = Mathf.Repeat(rr * 9f, 1f) < 0.3f;
                if (rr < 0.12f) return (new Color(0.2f, 0.2f, 0.2f, 0.3f), 0.55f);
                return ring ? (new Color(0.45f, 0.46f, 0.46f, 0.4f), 0.55f) : (new Color(0.06f, 0.06f, 0.06f, 0.1f), 0.2f);
            });
            var a = new Texture2D(AS, AS, TextureFormat.RGBA32, true);
            a.SetPixels(col); a.Apply();
            File.WriteAllBytes(ap, a.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(a);
            var nc = new Color[AS * AS];
            for (int y = 0; y < AS; y++)
                for (int x = 0; x < AS; x++)
                {
                    float l = hgt[y * AS + Mathf.Max(0, x - 1)], r = hgt[y * AS + Mathf.Min(AS - 1, x + 1)];
                    float d = hgt[Mathf.Max(0, y - 1) * AS + x], u = hgt[Mathf.Min(AS - 1, y + 1) * AS + x];
                    var n = new Vector3((l - r) * 4f, (d - u) * 4f, 1f).normalized;
                    nc[y * AS + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            var nt = new Texture2D(AS, AS, TextureFormat.RGBA32, true);
            nt.SetPixels(nc); nt.Apply();
            File.WriteAllBytes(np, nt.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(nt);
            AssetDatabase.ImportAsset(ap); AssetDatabase.ImportAsset(np);
            foreach (var (p, isN) in new[] { (ap, false), (np, true) })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                imp.textureType = isN ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !isN;
                imp.alphaIsTransparency = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = AS;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
        }

        static void Fill(Color[] col, float[] hgt, Vector4 r, Func<float, float, (Color, float)> f)
        {
            int x0 = Mathf.FloorToInt((r.x - 0.005f) * AS), x1 = Mathf.CeilToInt((r.z + 0.005f) * AS);
            int y0 = Mathf.FloorToInt((r.y - 0.005f) * AS), y1 = Mathf.CeilToInt((r.w + 0.005f) * AS);
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(AS, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(AS, x1); x++)
                {
                    float fx = Mathf.Clamp01(((x + 0.5f) / AS - r.x) / (r.z - r.x)), fy = Mathf.Clamp01(((y + 0.5f) / AS - r.y) / (r.w - r.y));
                    var (c, h) = f(fx, fy);
                    col[y * AS + x] = c; hgt[y * AS + x] = h;
                }
        }

        static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy) - 0.5f;
        }

        static void Shutter(Color[] col, float[] hgt, Vector4 r, Color paint)
        {
            Fill(col, hgt, r, (x, y) =>
            {
                // stiles and rails, a middle rail, louvres between them; paint worn a little, dirt at the foot
                float n = Noise(x * 12f, y * 30f, 5) * 0.08f + Noise(x * 70f, y * 140f, 6) * 0.05f;
                bool frame = x < 0.09f || x > 0.91f || y < 0.05f || y > 0.95f || Mathf.Abs(y - 0.5f) < 0.025f;
                float h, shade = 1f;
                if (frame) { h = 0.8f; }
                else
                {
                    float sl = Mathf.Repeat(y * 24f, 1f);   // 24 louvres over the height
                    h = 0.35f + 0.45f * sl;
                    shade = 0.62f + 0.45f * sl;
                }
                float dirt = Mathf.Clamp01(0.25f - y) * 0.6f;
                var c = paint * (shade + n) * (1f - dirt);
                c.a = 0.32f;
                return (c, h);
            });
        }

        static void Flowers(Color[] col, float[] hgt, Vector4 r)
        {
            Fill(col, hgt, r, (x, y) =>
            {
                // lower part: the trough (terracotta, rim on top); above it geranium leaves with red, pink and white
                // blossoms hanging over the rim; the top strip (the box seen from above) is leaves and blossoms
                float leafEdge = 0.36f + Noise(x * 14f, 3f, 21) * 0.22f;
                if (y < leafEdge && y < 0.42f)
                {
                    float n = Noise(x * 30f, y * 30f, 22) * 0.06f;
                    bool rim = y > 0.36f;
                    var c = new Color(0.55f + n, 0.28f + n, 0.18f + n, 0.15f) * (rim ? 0.85f : 1f) * (0.8f + 0.2f * y / 0.42f);
                    return (c, rim ? 0.75f : 0.5f);
                }
                float l = Noise(x * 26f, y * 22f, 23) + Noise(x * 60f, y * 50f, 24) * 0.5f;
                float g = 0.12f + 0.2f * (l + 0.5f);
                var leaf = new Color(g * 0.55f, g * 1.05f, g * 0.30f, 0.25f);
                float bl = Noise(x * 18f, y * 14f, 25) + Noise(x * 45f, y * 40f, 26) * 0.6f;
                if (bl > 0.22f && y > 0.40f)
                {
                    float k = Hash(Mathf.FloorToInt(x * 6f), Mathf.FloorToInt(y * 4f), 27);
                    var bc = k < 0.55f ? new Color(0.78f, 0.07f, 0.08f) : k < 0.8f ? new Color(0.86f, 0.32f, 0.50f) : new Color(0.92f, 0.90f, 0.86f);
                    bc *= 0.8f + 0.4f * (bl - 0.22f);
                    bc.a = 0.2f;
                    return (bc, 0.9f);
                }
                return (leaf, 0.6f + l * 0.3f);
            });
        }

        // 3 x 5 digits
        static readonly string[] Digit =
        {
            "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
            "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111",
        };

        static void Numbers(Color[] col, float[] hgt, Vector4 r)
        {
            // 4 x 2 plates of blue enamel with a white rim and a white number
            int[] nums = { 7, 12, 3, 24, 15, 9, 31, 18 };
            Fill(col, hgt, r, (x, y) =>
            {
                int cx = Mathf.Min(3, (int)(x * 4f)), cy = Mathf.Min(1, (int)(y * 2f));
                float px = x * 4f - cx, py = y * 2f - cy;
                var blue = new Color(0.08f, 0.18f, 0.45f, 0.75f);
                var white = new Color(0.92f, 0.92f, 0.90f, 0.75f);
                if (px < 0.07f || px > 0.93f || py < 0.07f || py > 0.93f) return (blue, 0.6f);
                if (px < 0.12f || px > 0.88f || py < 0.12f || py > 0.88f) return (white, 0.65f);
                string s = nums[cy * 4 + cx].ToString();
                float w = 0.18f * s.Length + 0.06f * (s.Length - 1);
                float gx = (px - (0.5f - w * 0.5f)) / 0.24f;
                float gy = (py - 0.25f) / 0.5f;
                int di = Mathf.FloorToInt(gx);
                float fx = (gx - di) / 0.75f;
                if (di >= 0 && di < s.Length && fx < 1f && gy >= 0f && gy < 1f)
                {
                    int col3 = Mathf.Clamp((int)(fx * 3f), 0, 2), row = Mathf.Clamp(4 - (int)(gy * 5f), 0, 4);
                    if (Digit[s[di] - '0'][row * 3 + col3] == '1') return (white, 0.65f);
                }
                return (blue, 0.6f);
            });
        }

        static void Awning(Color[] col, float[] hgt, Vector4 r, Color a, Color b)
        {
            Fill(col, hgt, r, (x, y) =>
            {
                // stripes along the fall; the valance (y < 0.2) with a wavy edge; weathered, darker at the folds
                bool stripe = Mathf.Repeat(x * 9f, 1f) < 0.5f;
                var c = stripe ? a : b;
                float n = Noise(x * 20f, y * 8f, 31) * 0.08f;
                float fold = 0.92f + 0.08f * Mathf.Cos(x * 9f * Mathf.PI * 2f);
                c *= fold + n;
                if (y < 0.2f && y < 0.05f + 0.04f * Mathf.Abs(Mathf.Sin(x * 30f))) c *= 0.55f;
                c.a = 0.12f;
                return (c, 0.5f + 0.05f * fold);
            });
        }
    }
}
