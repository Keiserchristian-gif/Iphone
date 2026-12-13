using System;
using System.Collections.Generic;
using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Playgrounds (Spielplätze) from data/citydata/playgrounds.json (tools/citypipeline/playgrounds.py): per playground the
    /// floors (paving, sand, earth, EPDM ...) as thin meshes that follow the ground, one merged mesh of all equipment
    /// (PlaygroundGeo.cs) with one mesh collider, and fences. Trees stay out of the way of the equipment (ClearsTree).
    /// The floors have no collider: the streets or the terrain below carry the drone and the wheels.
    /// </summary>
    public static class PlaygroundImporter
    {
        const string RootName = "Spielplätze";
        const string Tex = "Assets/FPVSim/Textures/CC0";
        static PlayFile cache; static string cacheDir; static DateTime cacheStamp;

        static PlayFile Load(string dir)
        {
            string path = Path.Combine(dir, "playgrounds.json");
            var stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            if (cache != null && cacheDir == dir && cacheStamp == stamp) return cache;
            cacheStamp = stamp;
            cache = File.Exists(path) ? JsonUtility.FromJson<PlayFile>(File.ReadAllText(path)) : new PlayFile { playgrounds = new PlayGround[0] };
            if (cache.playgrounds == null) cache.playgrounds = new PlayGround[0];
            cacheDir = dir;
            return cache;
        }

        /// <summary>True where a tree trunk would stand in the way of a playground's equipment (the tree importer leaves it out).</summary>
        public static bool ClearsTree(string dir, float x, float z)
        {
            foreach (var g in Load(dir).playgrounds)
            {
                if (g.items == null) continue;
                if (Mathf.Abs(x - g.cx) > 60f || Mathf.Abs(z - g.cz) > 60f) continue;
                foreach (var it in g.items)
                    if (PlayItems.ClearsTree(it, x, z)) return true;
            }
            if (cache.props != null)
                foreach (var it in cache.props)
                    if (PlayItems.ClearsTree(it, x, z)) return true;
            return false;
        }

        // surface kind -> Strasse material (StreetImporter.Surfaces), and how much later it is drawn than the one below
        static readonly string[] FloorKinds = { "rasen", "asphalt", "beton", "kunstrasen", "tartan", "fallschutz", "mulch",
                                                     "pflaster", "sand", "erde", "epdm", "gummi", "kies" };
        // the first seven are base grounds of the newer playgrounds: drawn before the older six (whose order among themselves is kept), all after the streets (-499)

        /// <summary>Beyond this distance (m) a playground's equipment is not drawn (LODGroup).</summary>
        public const float CullDistance = 400f;

        public static void Build(string dir, string gen)
        {
            var file = Load(dir);
            if (file.playgrounds.Length == 0 && (file.props == null || file.props.Length == 0)) { Debug.Log("FPV Sim: keine Spielplätze (playgrounds.py)"); return; }
            var root = new GameObject(RootName);
            var noise = StreetImporter.Noise(gen);
            var floorMats = new Dictionary<string, Material>();
            foreach (var k in FloorKinds)
            {
                var m = StreetImporter.SurfaceMaterial("spiel_" + (k == "pflaster" ? "pflaster" : k), gen, noise);
                m.renderQueue = (int)RenderQueue.Transparent - 498 + Array.IndexOf(FloorKinds, k);
                EditorUtility.SetDirty(m);
                floorMats[k] = m;
            }
            var mats = PlayMaterials(gen);
            int items = 0, tris = 0;
            foreach (var g in file.playgrounds)
            {
                var go = new GameObject($"{g.id} {g.name}");
                go.transform.SetParent(root.transform, false);
                var tag = go.AddComponent<Playground>();
                tag.id = g.id; tag.playgroundName = g.name; tag.osm = g.osm; tag.kind = g.kind;
                BuildFloors(g, go.transform, floorMats, gen);
                tris += BuildEquipment(g, go.transform, mats, gen, tag);
                items += g.items != null ? g.items.Length : 0;
                go.isStatic = true;
            }
            root.isStatic = true;
            BuildProps(file, mats, gen);
            Physics.SyncTransforms();
            Debug.Log($"FPV Sim: Spielplätze – {file.playgrounds.Length} Plätze, {items} Teile, {tris} Dreiecke");
        }

        /// <summary>Single landmarks (Kastorbrunnen): one mesh and one mesh collider each, under "Wahrzeichen".</summary>
        static void BuildProps(PlayFile file, Material[] mats, string gen)
        {
            if (file.props == null || file.props.Length == 0) return;
            var root = new GameObject("Wahrzeichen");
            int k = 0;
            foreach (var it in file.props)
            {
                var pm = new PlayMesh();
                pm.AddItem(it, FootprintY(it));
                var mesh = new Mesh { name = $"Wahrzeichen_{k}_{it.type}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(pm.V); mesh.SetNormals(pm.N); mesh.SetUVs(0, pm.UV);
                var used = new List<int>();
                for (int s = 0; s < PlaySlot.Count; s++) if (pm.T[s].Count > 0) used.Add(s);
                mesh.subMeshCount = used.Count;
                var mm = new Material[used.Count];
                for (int j = 0; j < used.Count; j++) { mesh.SetTriangles(pm.T[used[j]], j); mm[j] = mats[used[j]]; }
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, $"{gen}/{mesh.name}.asset");
                var go = new GameObject(char.ToUpper(it.type[0]) + it.type.Substring(1));
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mm;
                var col = new Mesh { name = mesh.name + "_Kollision", indexFormat = IndexFormat.UInt32 };
                col.SetVertices(pm.CV); col.SetTriangles(pm.CT, 0);
                AssetDatabase.CreateAsset(col, $"{gen}/{col.name}.asset");
                go.AddComponent<MeshCollider>().sharedMesh = col;
                go.isStatic = true;
                k++;
            }
            root.isStatic = true;
        }

        // ------------------------------------------------------------------ floors

        static void BuildFloors(PlayGround g, Transform parent, Dictionary<string, Material> floorMats, string gen)
        {
            if (g.floors == null || g.floors.Length == 0) return;
            var verts = new List<Vector3>(); var uv = new List<Vector2>(); var nrm = new List<Vector3>();
            var subs = new List<List<int>>(); var subMats = new List<Material>();
            for (int f = 0; f < g.floors.Length; f++)
            {
                var fl = g.floors[f];
                if (fl.v == null || fl.t == null || fl.t.Length < 3) continue;
                int n = fl.v.Length / 2, i0 = verts.Count;
                // each floor lies a little above the one before; the draw order of the materials does the rest
                float lift = 0.03f + 0.004f * f;
                for (int i = 0; i < n; i++)
                {
                    float x = fl.v[i * 2], z = fl.v[i * 2 + 1];
                    float y = FloorY(x, z);
                    verts.Add(new Vector3(x, y + lift, z)); uv.Add(new Vector2(x, z)); nrm.Add(Vector3.up);
                }
                var tl = new List<int>(fl.t.Length);
                // the pipeline writes the triangles counter-clockwise seen from above; Unity's front face is clockwise
                for (int i = 0; i + 2 < fl.t.Length; i += 3)
                {
                    int a = i0 + fl.t[i], b = i0 + fl.t[i + 1], c = i0 + fl.t[i + 2];
                    var cr = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    if (cr.y >= 0f) { tl.Add(a); tl.Add(b); tl.Add(c); } else { tl.Add(a); tl.Add(c); tl.Add(b); }
                }
                subs.Add(tl); subMats.Add(floorMats.TryGetValue(fl.kind, out var m) ? m : floorMats["erde"]);
            }
            if (verts.Count == 0) return;
            var mesh = new Mesh { name = $"Spielplatz_{g.id}_Boden", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetNormals(nrm); mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{gen}/{mesh.name}.asset");
            var go = new GameObject("Boden");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = subMats.ToArray();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
        }

        /// <summary>
        /// Floor height at a vertex: the highest ground within half a floor cell (0.75 m), at most 0.25 m above the
        /// vertex itself. The floor cells (1.5 m) are coarser than the terrain, whose bumps would otherwise poke
        /// through the flat triangles (grass veins on the skate park P20 in the first photo tour).
        /// </summary>
        static float FloorY(float x, float z)
        {
            GroundProbe.SurfaceHeight(x, z, false, out float y0);
            float y = y0;
            const float r = 0.75f;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                GroundProbe.SurfaceHeight(x + r * Mathf.Cos(a), z + r * Mathf.Sin(a), false, out float yk);
                if (yk > y) y = yk;
            }
            return Mathf.Min(y, y0 + 0.25f);
        }

        // ------------------------------------------------------------------ equipment

        static int BuildEquipment(PlayGround g, Transform parent, Material[] mats, string gen, Playground tag)
        {
            var pm = new PlayMesh();
            pm.GroundY = (x, z) => { GroundProbe.SurfaceHeight(x, z, false, out float y); return y + 0.04f; };
            var list = new List<string>();
            if (g.items != null)
                foreach (var it in g.items)
                {
                    pm.AddItem(it, FootprintY(it) + 0.04f);
                    list.Add(it.type + " " + it.source);
                }
            if (g.fences != null) foreach (var f in g.fences) if (f.p != null && f.p.Length >= 4) pm.AddFence(f);
            if (g.floors != null) foreach (var fl in g.floors) if (!string.IsNullOrEmpty(fl.edge)) pm.AddEdge(fl);     // borders of the sand areas
            tag.items = g.items != null ? g.items.Length : 0; tag.itemList = list.ToArray();
            if (pm.V.Count == 0) return 0;

            var mesh = new Mesh { name = $"Spielplatz_{g.id}", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(pm.V); mesh.SetNormals(pm.N); mesh.SetUVs(0, pm.UV);
            var used = new List<int>();
            for (int s = 0; s < PlaySlot.Count; s++) if (pm.T[s].Count > 0) used.Add(s);
            mesh.subMeshCount = used.Count;
            var mm = new Material[used.Count];
            for (int k = 0; k < used.Count; k++) { mesh.SetTriangles(pm.T[used[k]], k); mm[k] = mats[used[k]]; }
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{gen}/{mesh.name}.asset");

            var go = new GameObject("Geräte");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mm;
            mr.shadowCastingMode = ShadowCastingMode.On;
            // cull the equipment beyond about 400 m (the floors stay): one level, its transition height from the group's size.
            // Relative screen height = size / (2 d tan(vfov/2)), here for a vertical field of view of 70 degrees.
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.5f, new Renderer[] { mr }) });
            lod.RecalculateBounds();
            lod.SetLODs(new[] { new LOD(Mathf.Clamp(lod.size / (2f * CullDistance * Mathf.Tan(35f * Mathf.Deg2Rad)), 0.002f, 0.5f), new Renderer[] { mr }) });
            if (pm.CV.Count > 0)
            {
                var col = new Mesh { name = $"Spielplatz_{g.id}_Kollision", indexFormat = IndexFormat.UInt32 };
                col.SetVertices(pm.CV); col.SetTriangles(pm.CT, 0);
                col.RecalculateBounds();
                AssetDatabase.CreateAsset(col, $"{gen}/{col.name}.asset");
                go.AddComponent<MeshCollider>().sharedMesh = col;
            }
            go.isStatic = true;
            return pm.Triangles;
        }

        /// <summary>The highest ground under an item's footprint (centre and a ring round it, the ends of a log): the item is never buried.</summary>
        static float FootprintY(PlayItem it)
        {
            float best = float.MinValue;
            void probe(float x, float z) { GroundProbe.SurfaceHeight(x, z, false, out float y); if (y > best) best = y; }
            probe(it.x, it.z);
            if (it.type == "log")
            {
                float dx = PlayMesh.P(it, 0, 0f), dz = PlayMesh.P(it, 1, 0f);
                probe(it.x + dx * 0.5f, it.z + dz * 0.5f); probe(it.x + dx, it.z + dz);
            }
            else
            {
                float r = Mathf.Min(PlayItems.Radius(it), 3.2f) * 0.8f;
                if (r > 0.6f)
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        probe(it.x + Mathf.Cos(a) * r, it.z + Mathf.Sin(a) * r);
                    }
            }
            return best;
        }

        // ------------------------------------------------------------------ materials

        /// <summary>Play sand (Ground101, ambientCG CC0): the scan is a light cream, so the tint brings it down to a natural tan (linear albedo about 0.30 0.23 0.14).</summary>
        internal static readonly Color SandTint = new Color(0.38f, 0.35f, 0.31f);

        static Material[] PlayMaterials(string gen)
        {
            var m = new Material[PlaySlot.Count];
            m[PlaySlot.Wood] = Mat(gen, "Spiel_Holz", new Color(1.1f, 1.04f, 0.97f), 0.12f, "Wood062");
            m[PlaySlot.WoodDark] = Mat(gen, "Spiel_HolzDunkel", new Color(0.9f, 0.85f, 0.8f), 0.14f, "Wood060");
            m[PlaySlot.Steel] = Mat(gen, "Spiel_Stahl", new Color(0.58f, 0.60f, 0.61f), 0.55f, null, 0.6f);
            m[PlaySlot.Chute] = Mat(gen, "Spiel_Rutsche", new Color(0.72f, 0.74f, 0.75f), 0.7f, null, 0.8f);
            m[PlaySlot.Red] = Mat(gen, "Spiel_Rot", new Color(0.72f, 0.09f, 0.07f), 0.35f);
            m[PlaySlot.Blue] = Mat(gen, "Spiel_Blau", new Color(0.08f, 0.26f, 0.62f), 0.35f);
            m[PlaySlot.Yellow] = Mat(gen, "Spiel_Gelb", new Color(0.93f, 0.72f, 0.08f), 0.35f);
            m[PlaySlot.Green] = Mat(gen, "Spiel_Gruen", new Color(0.12f, 0.46f, 0.20f), 0.35f);
            m[PlaySlot.Rubber] = Mat(gen, "Spiel_Gummi", new Color(0.10f, 0.10f, 0.11f), 0.2f);
            m[PlaySlot.Sand] = Mat(gen, "Spiel_Sand", SandTint, 0.04f, "Ground101");
            m[PlaySlot.Stone] = Mat(gen, "Spiel_Stein", new Color(0.50f, 0.49f, 0.46f), 0.2f, "Granite002A");
            m[PlaySlot.Pebble] = Mat(gen, "Spiel_Kiesel", new Color(0.58f, 0.56f, 0.52f), 0.25f, "Gravel022");
            m[PlaySlot.Mound] = Mat(gen, "Spiel_Huegel", new Color(0.36f, 0.30f, 0.26f), 0.08f, "Ground101");
            m[PlaySlot.Chain] = Mat(gen, "Spiel_Kette", new Color(0.34f, 0.35f, 0.36f), 0.5f, null, 0.8f);
            m[PlaySlot.Basalt] = Mat(gen, "Wahrzeichen_Basalt", new Color(0.60f, 0.60f, 0.62f), 0.22f, "Granite002A");
            m[PlaySlot.Rope] = Mat(gen, "Spiel_Seil", new Color(0.62f, 0.52f, 0.36f), 0.15f);
            m[PlaySlot.Concrete] = Mat(gen, "Spiel_Beton", new Color(0.92f, 0.92f, 0.90f), 0.18f, "Concrete034");
            m[PlaySlot.White] = Mat(gen, "Spiel_Weiss", new Color(0.86f, 0.87f, 0.86f), 0.35f);
            m[PlaySlot.Orange] = Mat(gen, "Spiel_Orange", new Color(0.92f, 0.42f, 0.06f), 0.35f);
            m[PlaySlot.Epdm] = Mat(gen, "Spiel_EPDM", new Color(0.70f, 0.22f, 0.17f), 0.08f);
            return m;
        }

        static Material Mat(string gen, string name, Color c, float smooth, string tex = null, float metallic = 0f)
        {
            Texture2D albedo = null, normal = null;
            if (tex != null) { albedo = StreetImporter.LoadCc0(tex + "_Color.jpg", false); normal = StreetImporter.LoadCc0(tex + "_Normal.jpg", true); }
            var m = SceneBuilder.SaveMat(name, c, smooth, albedo, tex != null ? new Vector2(0.7f, 0.7f) : (Vector2?)null, gen);
            m.SetFloat("_Metallic", metallic);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
