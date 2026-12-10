using System;
using System.Collections.Generic;
using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Builds the Koblenz scene from the city pipeline output (tools/citypipeline/export_unity.py):
    /// terrain with the aerial image, LoD2 buildings with facades and aerial-image roofs, trees, water.
    /// Data folder: data/citydata in the repository (override with EditorPrefs "FPVSim.CityData").
    /// </summary>
    public static class CityImporter
    {
        const string Gen = "Assets/FPVSim/Generated/City";
        const string ScenePath = "Assets/FPVSim/Scenes/Koblenz.unity";

        [Serializable] class TerrainInfo { public int resolution; public float size, x0, z0, hmin, hmax; }
        [Serializable] class TileInfo { public int i, j, verts, tris; }
        [Serializable] class CityInfo { public float[] spawn; public float size = 2048f; public float water_level; public int wall_colours; public TileInfo[] tiles; public string attribution; }
        [Serializable] class Features { public float[][] trees; }

        public static string DataDir
        {
            get
            {
                var p = EditorPrefs.GetString("FPVSim.CityData", "");
                if (!string.IsNullOrEmpty(p)) return p;
                // repository copy (data/citydata), else FPV-Sim/citydata next to the repository
                var inRepo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../data/citydata"));
                if (File.Exists(Path.Combine(inRepo, "city.json"))) return inRepo;
                return Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../citydata"));
            }
        }

        [MenuItem("FPV Sim/Koblenz importieren")]
        public static void Import()
        {
            string dir = DataDir;
            if (!File.Exists(Path.Combine(dir, "city.json")))
            {
                Debug.LogError("FPV Sim: keine Stadtdaten in " + dir + " (tools/citypipeline/export_unity.py ausführen)");
                return;
            }
            Directory.CreateDirectory(Gen);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            ProjectSettingsSetup.Apply();

            var city = JsonUtility.FromJson<CityInfo>(File.ReadAllText(Path.Combine(dir, "city.json")));
            var tinfo = JsonUtility.FromJson<TerrainInfo>(File.ReadAllText(Path.Combine(dir, "terrain.json")));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneBuilder.Environment(0.0009f);

            // aerial image
            string orthoAsset = Gen + "/ortho.jpg";
            File.Copy(Path.Combine(dir, "ortho.jpg"), orthoAsset, true);
            AssetDatabase.ImportAsset(orthoAsset);
            var ti = (TextureImporter)AssetImporter.GetAtPath(orthoAsset);
            ti.maxTextureSize = 8192;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            // URP's terrain shader samples every layer with layer 0's sampler, so this wrap mode also
            // applies to the tiling detail layers: it must be Repeat (the aerial image itself spans 0..1)
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 8;
            ti.SaveAndReimport();
            var ortho = AssetDatabase.LoadAssetAtPath<Texture2D>(orthoAsset);

            var terrain = BuildTerrain(dir, tinfo, ortho);
            var treeSpots = BuildTrees(dir, tinfo, terrain);
            GroundDetail.UnderTrees(terrain.terrainData, treeSpots);
            BuildBuildings(dir, city, ortho);
            TrafficImporter.Build(dir, Gen); // car traffic ("Verkehr"), see TrafficImporter.cs
            BuildWater(riverSurface);

            // spawn: on top of whatever is there (plaza, roof, ground)
            var spawn = new GameObject("Spawn").transform;
            var sp = new Vector3(city.spawn[0], 400f, city.spawn[2]);
            Physics.SyncTransforms();
            float y = terrain.SampleHeight(sp) + terrain.transform.position.y;
            if (Physics.Raycast(sp, Vector3.down, out var hit, 800f)) y = Mathf.Max(y, hit.point.y);
            spawn.position = new Vector3(sp.x, y + 0.02f, sp.z);
            spawn.rotation = Quaternion.Euler(0f, city.spawn.Length > 3 ? city.spawn[3] : 0f, 0f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 4000f;
            Look.Setup(cam);
            camGo.AddComponent<AudioListener>();
            var sim = new GameObject("FPV Sim").AddComponent<SimManager>();
            sim.spawnPoint = spawn;
            sim.losCameraPosition = spawn.position + spawn.rotation * new Vector3(-3f, 1.7f, -6f);
            sim.attribution = city.attribution;

            EditorSceneManager.SaveScene(scene, ScenePath);
            SceneBuilder.RegisterScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("FPV Sim: Koblenz importiert -> " + ScenePath);
        }

        public static void ImportFromCommandLine()
        {
            Import();
            EditorApplication.Exit(0);
        }

        static float riverSurface;

        static Terrain BuildTerrain(string dir, TerrainInfo t, Texture2D ortho)
        {
            int n = t.resolution;
            var raw = File.ReadAllBytes(Path.Combine(dir, "terrain.raw"));
            // the terrain reaches a few metres below the lowest data point, so the river bed can lie well under the
            // water plane: with only ~1 m of water the coarser terrain LOD in the distance poked through the surface
            const float BedDepth = 3.5f;
            float wMin = t.hmin - BedDepth;
            float hRange = Mathf.Max(1f, t.hmax - wMin);
            float dataRange = t.hmax - t.hmin;
            var h = new float[n, n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    int k = (r * n + c) * 2;
                    h[r, c] = (t.hmin - wMin + (raw[k] | (raw[k + 1] << 8)) / 65535f * dataRange) / hRange;
                }
            var data = new TerrainData { heightmapResolution = n };
            data.size = new Vector3(t.size, hRange, t.size);

            // Rivers. The elevation model has the Rhine's surface (rippled, ~1.1-2.0 m here) but not the Moselle's: the
            // laser gets no returns from water and the gaps are interpolated as ramps. So the river areas come from
            // OpenStreetMap (water_mask.png, tools/citypipeline/water_mask.py), and the water level from the Rhine:
            // histogram of the lowest 3 m, the river is a tall peak; its top is where the peak has died away.
            bool[] mask = null;
            string maskPath = Path.Combine(dir, "water_mask.png");
            if (File.Exists(maskPath))
            {
                var mt = new Texture2D(2, 2);
                if (mt.LoadImage(File.ReadAllBytes(maskPath)) && mt.width == n && mt.height == n)
                {
                    var px = mt.GetPixels32();   // row 0 = bottom = south = terrain row 0
                    mask = new bool[n * n];
                    for (int i = 0; i < px.Length; i++) mask[i] = px[i].r > 127;
                }
                else Debug.LogWarning("FPV Sim: water_mask.png passt nicht zum Gelände, nehme nur die Höhen");
                UnityEngine.Object.DestroyImmediate(mt);
            }
            float hMinWorld = float.MaxValue;
            for (int r = 0; r < n; r += 4) for (int c = 0; c < n; c += 4) hMinWorld = Mathf.Min(hMinWorld, wMin + h[r, c] * hRange);
            const int Bins = 60; const float BinM = 0.05f;
            var hist = new int[Bins];
            for (int r = 0; r < n; r += 4) for (int c = 0; c < n; c += 4)
            {
                int bi = (int)((wMin + h[r, c] * hRange - hMinWorld) / BinM);
                if (bi >= 0 && bi < Bins) hist[bi]++;
            }
            int peak = 0;
            for (int i = 1; i < Bins; i++) if (hist[i] > hist[peak]) peak = i;
            int knee = peak;
            while (knee < Bins - 1 && hist[knee] >= 0.02f * hist[peak]) knee++;
            float riverTop = hMinWorld + knee * BinM + 0.1f;
            riverSurface = riverTop + 0.08f;
            float bed = (riverTop - 1.2f - wMin) / hRange;          // low spots outside the mapped rivers
            float deepBed = (riverSurface - BedDepth - wMin) / hRange; // the mapped rivers
            int nRiver = 0;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    bool mapped = mask != null && mask[r * n + c];
                    float world = wMin + h[r, c] * hRange;
                    if (mapped) { h[r, c] = Mathf.Min(h[r, c], deepBed); nRiver++; }
                    else if (world < riverTop) { h[r, c] = bed; nRiver++; }
                }
            Debug.Log($"FPV Sim: Fluss – Wasserspiegel {riverSurface:F2} m, {100f * nRiver / (n * n):F1} % der Fläche" +
                      (mask != null ? ", Umrisse aus OpenStreetMap" : ""));
            data.SetHeights(0, 0, h);

            var layer = new TerrainLayer { diffuseTexture = ortho, tileSize = new Vector2(t.size, t.size), tileOffset = Vector2.zero };
            // Unity 6 can read smoothness from the diffuse alpha; a JPG has alpha = 1, which turns the ground into a mirror
            layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            AssetDatabase.CreateAsset(layer, Gen + "/Luftbild.terrainlayer");
            data.terrainLayers = new[] { layer };
            float bedNorm = bed;
            var weights = GroundDetail.Apply(data, layer, ortho, Gen, (u, v) => data.GetInterpolatedHeight(u, v) / hRange <= bedNorm + 0.002f);
            AssetDatabase.CreateAsset(data, Gen + "/Gelaende.asset");
            GroundDetail.Persist(data, weights);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Gelände";
            go.transform.position = new Vector3(t.x0, wMin, t.z0);
            go.isStatic = true;
            var terrain = go.GetComponent<Terrain>();
            var sh = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (sh != null)
            {
                var m = new Material(sh);
                AssetDatabase.CreateAsset(m, Gen + "/Gelaende.mat");
                terrain.materialTemplate = m;
            }
            terrain.heightmapPixelError = 3f;
            terrain.basemapDistance = 3000f;
            terrain.treeDistance = 600f;
            terrain.treeBillboardDistance = 600f;
            terrain.detailObjectDistance = 0f;
            terrain.drawInstanced = true;
            return terrain;
        }

        /// <returns>Each tree as (x, z normalised on the terrain, crown radius in metres).</returns>
        static List<Vector3> BuildTrees(string dir, TerrainInfo t, Terrain terrain)
        {
            var spots = new List<Vector3>();
            var path = Path.Combine(dir, "features.json");
            if (!File.Exists(path)) return spots;
            // JsonUtility cannot read jagged arrays: parse the "trees" list by hand
            string json = File.ReadAllText(path);
            var trees = ParseTreeArray(json);
            var prefab = TreePrefab();
            var data = terrain.terrainData;
            data.treePrototypes = new[] { new TreePrototype { prefab = prefab } };
            var list = new List<TreeInstance>(trees.Count);
            var rnd = new System.Random(5);
            foreach (var tr in trees)
            {
                float nx = (tr[0] - t.x0) / t.size, nz = (tr[2] - t.z0) / t.size;
                if (nx < 0 || nx > 1 || nz < 0 || nz > 1) continue;
                float s = Mathf.Clamp(tr[3] / 10f, 0.35f, 3f);
                float g = 0.8f + 0.2f * (float)rnd.NextDouble();
                spots.Add(new Vector3(nx, nz, 2.6f * s));
                list.Add(new TreeInstance
                {
                    position = new Vector3(nx, 0f, nz),
                    heightScale = s,
                    widthScale = s * (0.85f + 0.3f * (float)rnd.NextDouble()),
                    rotation = (float)rnd.NextDouble() * Mathf.PI * 2f,
                    color = new Color(g, g, g, 1f),
                    lightmapColor = Color.white,
                    prototypeIndex = 0,
                });
            }
            data.SetTreeInstances(list.ToArray(), true);
            Debug.Log($"FPV Sim: {list.Count} Bäume");
            return spots;
        }

        static List<float[]> ParseTreeArray(string json)
        {
            var result = new List<float[]>();
            int i = json.IndexOf("\"trees\"", StringComparison.Ordinal);
            if (i < 0) return result;
            i = json.IndexOf('[', i) + 1;
            int depth = 1;
            var num = new System.Text.StringBuilder();
            var cur = new List<float>();
            for (; i < json.Length && depth > 0; i++)
            {
                char ch = json[i];
                if (ch == '[') { depth++; cur.Clear(); }
                else if (ch == ']' || ch == ',')
                {
                    if (num.Length > 0) { cur.Add(float.Parse(num.ToString(), System.Globalization.CultureInfo.InvariantCulture)); num.Clear(); }
                    if (ch == ']') { depth--; if (depth == 1 && cur.Count >= 4) result.Add(cur.ToArray()); }
                }
                else if (!char.IsWhiteSpace(ch)) num.Append(ch);
            }
            return result;
        }

        /// <summary>Low-poly deciduous tree, 10 m tall, with a trunk collider.</summary>
        static GameObject TreePrefab()
        {
            string path = Gen + "/Baum.prefab";
            var mesh = new Mesh { name = "Baum" };
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var tris0 = new List<int>(); var tris1 = new List<int>();
            // trunk: hexagonal prism 0..4 m
            for (int k = 0; k < 6; k++)
            {
                float a0 = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
                var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.22f;
                var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.22f;
                int b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p1 * 0.7f + Vector3.up * 4.5f); v.Add(p0 * 0.7f + Vector3.up * 4.5f);
                var n = ((p0 + p1) * 0.5f).normalized;
                for (int q = 0; q < 4; q++) nrm.Add(n);
                tris0.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            // crown: two stacked squashed icosahedra
            AddIco(v, nrm, tris1, new Vector3(0, 6.6f, 0), new Vector3(3.0f, 2.8f, 3.0f));
            AddIco(v, nrm, tris1, new Vector3(0.5f, 8.4f, -0.3f), new Vector3(2.1f, 1.7f, 2.1f));
            mesh.SetVertices(v); mesh.SetNormals(nrm);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris0, 0); mesh.SetTriangles(tris1, 1);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Gen + "/BaumMesh.asset");

            var bark = SceneBuilder.SaveMat("City_Bark", new Color(0.3f, 0.23f, 0.17f), 0.1f, null, null, Gen);
            var leaf = SceneBuilder.SaveMat("City_Leaves", new Color(0.21f, 0.33f, 0.14f), 0.08f, null, null, Gen);

            var go = new GameObject("Baum");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { bark, leaf };
            var cap = go.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0, 2.5f, 0); cap.height = 5f; cap.radius = 0.3f;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        static void AddIco(List<Vector3> v, List<Vector3> nrm, List<int> tris, Vector3 c, Vector3 s)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int k = 0; k < f.Length; k += 3)
            {
                // flat shaded: own vertices per face; flip to Unity clockwise winding
                var a = Vector3.Scale(p[f[k]].normalized, s) + c;
                var b = Vector3.Scale(p[f[k + 2]].normalized, s) + c;
                var d = Vector3.Scale(p[f[k + 1]].normalized, s) + c;
                var n = Vector3.Cross(b - a, d - a).normalized;
                if (Vector3.Dot(n, (a + b + d) / 3f - c) < 0) { var tmp = b; b = d; d = tmp; n = -n; }
                int i0 = v.Count;
                v.Add(a); v.Add(b); v.Add(d);
                nrm.Add(n); nrm.Add(n); nrm.Add(n);
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            }
        }

        static void BuildBuildings(string dir, CityInfo city, Texture2D ortho)
        {
            // plaster colours typical for the Koblenz old town
            Color[] plaster =
            {
                new Color(0.93f, 0.88f, 0.76f), new Color(0.90f, 0.78f, 0.55f), new Color(0.95f, 0.93f, 0.88f),
                new Color(0.80f, 0.80f, 0.78f), new Color(0.92f, 0.74f, 0.64f), new Color(0.86f, 0.82f, 0.70f),
                new Color(0.95f, 0.86f, 0.66f), new Color(0.88f, 0.70f, 0.62f),
            };
            var mats = new Material[city.wall_colours + 1];
            for (int i = 0; i < city.wall_colours; i++)
            {
                // colours and facade styles combined so neighbours rarely look alike
                var style = FacadeGen.Styles[(i * 3) % FacadeGen.Styles.Length];
                mats[i] = FacadeGen.Material("Fassade_" + i, plaster[i % plaster.Length], style, Gen);
            }
            var roofs = SceneBuilder.SaveMat("Daecher", Color.white, 0.15f, ortho, Vector2.one, Gen);
            FacadeGen.RoofDetail(Gen, out var roofDetail, out var roofDetailN);
            float roofTiling = city.size / FacadeGen.RoofTileM;    // roof UV spans the whole map
            roofs.SetTexture("_DetailAlbedoMap", roofDetail);
            roofs.SetTextureScale("_DetailAlbedoMap", new Vector2(roofTiling, roofTiling));
            roofs.SetFloat("_DetailAlbedoMapScale", 1f);
            roofs.SetTexture("_DetailNormalMap", roofDetailN);
            roofs.SetFloat("_DetailNormalMapScale", 0.6f);
            roofs.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(roofs);
            mats[city.wall_colours] = roofs;

            var root = new GameObject("Gebäude").transform;
            foreach (var t in city.tiles)
            {
                var mesh = ReadCityMesh(Path.Combine(dir, $"tile_{t.i}_{t.j}.citymesh"));
                if (mesh == null) continue;
                mesh.name = $"Gebaeude_{t.i}_{t.j}";
                AssetDatabase.CreateAsset(mesh, $"{Gen}/{mesh.name}.asset");
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }
        }

        static Mesh ReadCityMesh(string path)
        {
            if (!File.Exists(path)) return null;
            using var br = new BinaryReader(File.OpenRead(path));
            if (new string(br.ReadChars(4)) != "FPVC") return null;
            br.ReadInt32(); // version
            int nv = br.ReadInt32(), ns = br.ReadInt32();
            var counts = new int[ns];
            for (int i = 0; i < ns; i++) counts[i] = br.ReadInt32();
            var pos = new Vector3[nv]; var nrm = new Vector3[nv]; var uv = new Vector2[nv];
            for (int i = 0; i < nv; i++) pos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) nrm[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.vertices = pos; mesh.normals = nrm; mesh.uv = uv;
            mesh.subMeshCount = ns;
            for (int s = 0; s < ns; s++)
            {
                var idx = new int[counts[s]];
                for (int k = 0; k < idx.Length; k++) idx[k] = (int)br.ReadUInt32();
                mesh.SetTriangles(idx, s, false);
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static void BuildWater(float level)
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Rhein und Mosel";
            water.transform.position = new Vector3(0f, level, 0f);
            water.transform.localScale = new Vector3(400f, 1f, 400f);
            UnityEngine.Object.DestroyImmediate(water.GetComponent<MeshCollider>());
            var m = SceneBuilder.SaveMat("Wasser", new Color(0.16f, 0.22f, 0.21f), 0.93f, null, null, Gen);
            water.GetComponent<Renderer>().sharedMaterial = m;
            water.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // flying into the river ends the flight like in real life: a thin trigger-free collider at the surface
            var col = water.AddComponent<BoxCollider>();
            col.size = new Vector3(10f, 0.02f, 10f);
            col.center = new Vector3(0f, -0.01f, 0f);
            water.isStatic = true;
        }
    }
}
