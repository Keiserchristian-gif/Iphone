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
    /// Data folder: data/citydata in the repository (override with "-cityData FOLDER" on the command line or with
    /// EditorPrefs "FPVSim.CityData").
    /// </summary>
    public static class CityImporter
    {
        const string Gen = "Assets/FPVSim/Generated/City";
        const string ScenePath = "Assets/FPVSim/Scenes/Koblenz.unity";

        [Serializable] class TerrainInfo { public int resolution; public float size, x0, z0, hmin, hmax; }
        [Serializable] class TileInfo { public int i, j, verts, tris; }
        [Serializable] class CityInfo
        {
            public float[] spawn; public float size = 2304f; public float water_level; public int wall_colours; public TileInfo[] tiles;
            public string attribution; public BuildingMat[] building_materials; public FacadeStyleInfo[] facade_styles;
        }
        /// <summary>One building submesh material (tools/citypipeline/facade_detail.py, materials()).</summary>
        [Serializable] public class BuildingMat { public string name, kind, style; public float[] tint; }
        /// <summary>Window layout of a facade style as the pipeline places dormers and oriels (must match FacadeGen.Styles).</summary>
        [Serializable] public class FacadeStyleInfo { public string name; public int bays; public float groundH, floorH, winW, winH; }

        /// <summary>The facade styles city.json was exported with (for the tests).</summary>
        public static FacadeStyleInfo[] ExportedFacadeStyles()
        {
            var path = Path.Combine(DataDir, "city.json");
            if (!File.Exists(path)) return null;
            return JsonUtility.FromJson<CityInfo>(File.ReadAllText(path)).facade_styles;
        }
        [Serializable] class Features { public float[][] trees; }

        public static string DataDir
        {
            get
            {
                // on the command line: -cityData FOLDER
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < args.Length; i++)
                    if (args[i] == "-cityData" && File.Exists(Path.Combine(args[i + 1], "city.json"))) return args[i + 1];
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
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("FPV Sim: Koblenz kann nicht importiert werden, während das Spiel läuft (erst ▶ beenden).");
                return;
            }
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
            // with the Umland around the city the view reaches further: thinner haze (was 0.0009 over open water)
            SceneBuilder.Environment(File.Exists(Path.Combine(dir, "umland.json")) ? 0.00055f : 0.0009f);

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
            GroundDetail.BindWeights(terrain.materialTemplate, terrain.terrainData);
            BuildBuildings(dir, city, ortho);
            Denkmal.Build(Gen);                // Kaiser-Wilhelm-Denkmal at the Deutsches Eck, see Denkmal.cs
            StreetImporter.Build(dir, Gen);  // streets, pavements, markings, bridges, street furniture
            EckAnlage.Build(dir, Gen);       // the Deutsches Eck's quay, bastions, forecourt, flags (EckAnlage.cs, data/citydata/eck.json)
            PlaygroundImporter.Build(dir, Gen);   // playgrounds: floors, equipment with colliders, fences (PlaygroundImporter.cs)
            TrafficImporter.Build(dir, Gen); // car traffic ("Verkehr"), see TrafficImporter.cs
            SeilbahnBuilder.Build(dir, Gen, terrain);   // Rheinseilbahn to the Festung Ehrenbreitstein
            // the country around the city, and the rivers running on through it (see UmlandBuilder.cs)
            var umland = UmlandBuilder.Build(dir, Gen, terrain, riverSurface);
            BuildWater(riverSurface, umland);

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
            cam.farClipPlane = 7000f;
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

        /// <summary>
        /// For opening the editor from the command line with a fresh Koblenz: imports once and leaves the scene open.
        /// Unity calls an -executeMethod target again after every script reload (also when Play is pressed), so the
        /// import is done only once per editor session.
        /// </summary>
        public static void ImportAndOpenFromCommandLine()
        {
            const string key = "FPVSim.ImportAndOpen.done";
            if (SessionState.GetBool(key, false)) return;
            SessionState.SetBool(key, true);
            Import();
        }

        static float riverSurface;

        /// <summary>
        /// Fits the terrain to the street surfaces (terrain_cut.bin of tools/citypipeline/streets.py: sample index
        /// and new height, as in terrain.raw). Lowered under the surfaces: the elevation model has the real kerbs and
        /// edges in it; without the cut they rise through the asphalt between two vertices of a street surface, as
        /// dark, ragged bands. Lifted behind the pavements, to their height: otherwise a pavement stands on the
        /// ground like a plate, with a wall at its back.
        /// </summary>
        static void FitToStreets(byte[] raw, string path)
        {
            if (!File.Exists(path)) return;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length > 2 && bytes[0] == 0x1f && bytes[1] == 0x8b)
            {
                using var gz = new System.IO.Compression.GZipStream(new MemoryStream(bytes), System.IO.Compression.CompressionMode.Decompress);
                using var ms = new MemoryStream();
                gz.CopyTo(ms);
                bytes = ms.ToArray();
            }
            using var br = new BinaryReader(new MemoryStream(bytes));
            int count = br.ReadInt32(), lowered = 0, lifted = 0;
            for (int i = 0; i < count; i++)
            {
                long k = br.ReadUInt32() * 2L;
                ushort h = br.ReadUInt16();
                if (k + 1 >= raw.Length) continue;
                int old = raw[k] | (raw[k + 1] << 8);
                if (h == old) continue;
                if (h < old) lowered++; else lifted++;
                raw[k] = (byte)(h & 0xff); raw[k + 1] = (byte)(h >> 8);
            }
            Debug.Log($"FPV Sim: Gelände an die Straßen angepasst: {lowered} Punkte abgesenkt, {lifted} angehoben");
        }

        static Terrain BuildTerrain(string dir, TerrainInfo t, Texture2D ortho)
        {
            // terrain.raw holds the elevation model at 1 m (t.resolution samples a side); Unity's heightmap must be
            // 2^k+1 samples, so a region that is not 2^k metres is resampled (2304 m -> 2049 samples, 1.125 m)
            int R = t.resolution;
            int n = 33; while (n < 4097 && n < R) n = (n - 1) * 2 + 1;
            if (n > R) n = (n - 1) / 2 + 1;
            var raw = File.ReadAllBytes(Path.Combine(dir, "terrain.raw"));
            FitToStreets(raw, Path.Combine(dir, "terrain_cut.bin"));
            float RawAt(float fr, float fc)
            {
                int r0 = Mathf.Min((int)fr, R - 2), c0 = Mathf.Min((int)fc, R - 2);
                float tr = fr - r0, tc = fc - c0;
                float V(int r, int c) { int k = (r * R + c) * 2; return (raw[k] | (raw[k + 1] << 8)) / 65535f; }
                return Mathf.Lerp(Mathf.Lerp(V(r0, c0), V(r0, c0 + 1), tc), Mathf.Lerp(V(r0 + 1, c0), V(r0 + 1, c0 + 1), tc), tr);
            }
            float step = (R - 1f) / (n - 1f);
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
                    h[r, c] = (t.hmin - wMin + RawAt(r * step, c * step) * dataRange) / hRange;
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
                if (mt.LoadImage(File.ReadAllBytes(maskPath)) && mt.width == R && mt.height == R)
                {
                    var px = mt.GetPixels32();   // row 0 = bottom = south = terrain row 0, 1 m per pixel
                    mask = new bool[n * n];
                    for (int r = 0; r < n; r++)
                        for (int c = 0; c < n; c++)
                            mask[r * n + c] = px[Mathf.RoundToInt(r * step) * R + Mathf.RoundToInt(c * step)].r > 127;
                }
                else Debug.LogWarning("FPV Sim: water_mask.png passt nicht zum Gelände, nehme nur die Höhen");
                UnityEngine.Object.DestroyImmediate(mt);
            }
            // Behind a quay wall (bank_mask.png, tools/citypipeline/quay.py) the terrain goes down to the river bed as
            // well: a heightmap cannot hold a vertical wall, it would stand as a ramp in front of the built one.
            string bankPath = Path.Combine(dir, "bank_mask.png");
            int nBank = 0;
            if (mask != null && File.Exists(bankPath))
            {
                var bt = new Texture2D(2, 2);
                if (bt.LoadImage(File.ReadAllBytes(bankPath)) && bt.width == R && bt.height == R)
                {
                    var px = bt.GetPixels32();
                    for (int r = 0; r < n; r++)
                        for (int c = 0; c < n; c++)
                            if (px[Mathf.RoundToInt(r * step) * R + Mathf.RoundToInt(c * step)].r > 127 && !mask[r * n + c])
                            { mask[r * n + c] = true; nBank++; }
                }
                else Debug.LogWarning("FPV Sim: bank_mask.png passt nicht zum Gelände, Kaimauern ohne abgesenktes Gelände");
                UnityEngine.Object.DestroyImmediate(bt);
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
                      (mask != null ? ", Umrisse aus OpenStreetMap" : "") +
                      (nBank > 0 ? $", {nBank} Geländepunkte hinter Kaimauern abgesenkt" : ""));
            data.SetHeights(0, 0, h);

            var layer = new TerrainLayer { diffuseTexture = ortho, tileSize = new Vector2(t.size, t.size), tileOffset = Vector2.zero };
            // Unity 6 can read smoothness from the diffuse alpha; a JPG has alpha = 1, which turns the ground into a mirror
            layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            AssetDatabase.CreateAsset(layer, Gen + "/Luftbild.terrainlayer");
            data.terrainLayers = new[] { layer };
            float bedNorm = bed;
            var weights = GroundDetail.Apply(data, layer, ortho, Gen, (u, v) => data.GetInterpolatedHeight(u, v) / hRange <= bedNorm + 0.002f,
                                             GroundDetail.GroundHint(Path.Combine(dir, "ground_hint.png")));
            AssetDatabase.CreateAsset(data, Gen + "/Gelaende.asset");
            GroundDetail.Persist(data, weights);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Gelände";
            go.transform.position = new Vector3(t.x0, wMin, t.z0);
            go.isStatic = true;
            var terrain = go.GetComponent<Terrain>();
            // all grounds in one pass, with firm borders, laid like the street surfaces (Shaders/GelaendeForward.hlsl)
            var m = GroundDetail.TerrainMaterial(data, ortho, Gen);
            if (m == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (sh != null)
                {
                    m = new Material(sh);
                    // the detail layers carry normal maps; without the keyword on the asset the built app drops that variant
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            if (m != null)
            {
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
                if (Denkmal.Covers(tr[0], tr[2])) continue;   // no trunk inside the monument's walls
                if (PlaygroundImporter.ClearsTree(dir, tr[0], tr[2])) continue;   // none through a slide or a swing
                // no tree in a cable car station, and none whose crown would reach into its shell roof
                if (SeilbahnBuilder.Covers(dir, tr[0], tr[2], Mathf.Clamp(tr[3] * 0.3f, 1.5f, 6f))) continue;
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

        /// <summary>
        /// The terrain's tree prototype: the same generated tree TreeField draws in play mode (TreeMeshes, shape 0),
        /// with bark, leaf and leaf-card materials, and a trunk collider.
        /// </summary>
        internal static GameObject TreePrefab(string folder = Gen)
        {
            string path = folder + "/Baum.prefab";
            var mesh = FPVSim.Game.TreeMeshes.Near(0, 1000);
            AssetDatabase.CreateAsset(mesh, folder + "/BaumMesh.asset");
            var mats = TreeTextures.Materials(folder);

            var go = new GameObject("Baum");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            var cap = go.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0, 2.5f, 0); cap.height = 5f; cap.radius = 0.3f;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        static void BuildBuildings(string dir, CityInfo city, Texture2D ortho)
        {
            int nsub = 0;
            foreach (var t in city.tiles) { nsub = Math.Max(nsub, SubmeshCount(Path.Combine(dir, $"tile_{t.i}_{t.j}.citymesh"))); break; }
            var defs = city.building_materials;
            if (defs == null || defs.Length == 0) throw new Exception("city.json ohne building_materials: Pipeline neu exportieren");
            var mats = new Material[Math.Max(defs.Length, nsub)];
            for (int i = 0; i < defs.Length; i++) mats[i] = BuildingMaterial(defs[i], ortho, city.size);
            for (int i = defs.Length; i < mats.Length; i++) mats[i] = mats[0];

            int roofSub = Array.FindIndex(defs, d => d.kind == "roof");
            var photo = GroundDetail.Small(ortho, GroundDetail.MapRes);
            int clayRoofs = 0;
            var root = new GameObject("Gebäude").transform;
            var meshes = new List<Mesh>();
            foreach (var t in city.tiles)
            {
                var mesh = ReadCityMesh(Path.Combine(dir, $"tile_{t.i}_{t.j}.citymesh"));
                if (mesh == null) continue;
                clayRoofs += MarkClayRoofs(mesh, roofSub, photo, GroundDetail.MapRes);
                mesh.name = $"Gebaeude_{t.i}_{t.j}";
                AssetDatabase.CreateAsset(mesh, $"{Gen}/{mesh.name}.asset");
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
                meshes.Add(mesh);
            }

            Debug.Log($"FPV Sim: Dächer – {clayRoofs} Gebäude mit Ziegeldach, die übrigen mit Schiefer");

            // every building must be closed: count open edges per building (see BuildingCheck.cs)
            var terrain = Terrain.activeTerrain;
            Physics.SyncTransforms();
            var res = BuildingCheck.Run(meshes, p => terrain.SampleHeight(p) + terrain.transform.position.y);
            File.WriteAllText(Path.Combine(Gen, "building_check.txt"), res.ToString() + "\n");
            if (res.openBuildings > 0 || res.invertedFaces > 0) Debug.LogWarning("FPV Sim: Gebäudeprüfung: " + res);
            else Debug.Log("FPV Sim: Gebäudeprüfung: " + res);

            // window surrounds, sills, shutters, doors, cornices, plinths ... as geometry near the camera (Agent haeuser)
            var subStyle = new string[defs.Length];
            for (int i = 0; i < defs.Length; i++) if (defs[i].kind == "facade") subStyle[i] = defs[i].style;
            FacadeDetailImport.Build(meshes, subStyle, roofSub, Array.FindIndex(defs, d => d.kind == "roof_flat"), p => terrain.SampleHeight(p) + terrain.transform.position.y, root, Gen, out var fst);
            Debug.Log("FPV Sim: Fassadendetails – " + fst);
        }

        // metres the roof scans cover: 8 slate scales of 25 cm across, 22 flat tiles of 16 cm across
        const float SlateScanM = 2.0f, ClayScanM = 3.5f, FlatScanM = 1.5f;

        /// <summary>
        /// Slate or clay tiles: decided per building from the colour of its roof in the aerial image (area-weighted
        /// over the roof's triangles), so a roof never mixes the two. A clay roof gets u + 2 in its uv, which the roof
        /// shader reads (Shaders/DachForward.hlsl); the photo itself lies in 0..1.
        /// </summary>
        static int MarkClayRoofs(Mesh mesh, int roofSub, Color[] photo, int n)
        {
            if (roofSub < 0 || roofSub >= mesh.subMeshCount || photo == null) return 0;
            var ids = new List<Vector2>();
            mesh.GetUVs(BuildingCheck.UvChannel, ids);
            var uv = mesh.uv; var pos = mesh.vertices;
            var tris = mesh.GetTriangles(roofSub);
            if (ids.Count != uv.Length || tris.Length == 0) return 0;
            var sum = new Dictionary<int, Vector4>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                float area = 0.5f * Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]).magnitude;
                Vector2 q = (uv[a] + uv[b] + uv[c]) / 3f;
                int x = Mathf.Clamp((int)(q.x * n), 0, n - 1), y = Mathf.Clamp((int)(q.y * n), 0, n - 1);
                Color col = photo[y * n + x].linear;
                int id = (int)ids[a].x;
                sum.TryGetValue(id, out var v);
                sum[id] = v + new Vector4(col.r, col.g, col.b, 1f) * area;
            }
            var clay = new HashSet<int>();
            foreach (var kv in sum)
            {
                Vector4 v = kv.Value;
                if (v.x > 1.27f * Mathf.Max(v.z, 1e-6f) && v.x > 1.09f * Mathf.Max(v.y, 1e-6f)) clay.Add(kv.Key);
            }
            if (clay.Count == 0) return 0;
            var done = new bool[uv.Length];
            foreach (int i in tris)
                if (!done[i] && clay.Contains((int)ids[i].x)) { uv[i].x += 2f; done[i] = true; }
            mesh.uv = uv;
            return clay.Count;
        }

        /// <summary>
        /// Materials of the building submeshes: facades by style and plaster colour (FacadeGen, FPVSim/Facade shader),
        /// slate and flat roofs (aerial photo with a slate or gravel detail), party walls, stone trim, zinc, chimneys.
        /// </summary>
        static Material BuildingMaterial(BuildingMat d, Texture2D ortho, float size)
        {
            Color tint = d.tint != null && d.tint.Length >= 3 ? new Color(d.tint[0], d.tint[1], d.tint[2]) : Color.white;
            switch (d.kind)
            {
                case "facade":
                    return FacadeGen.Material(d.name, tint, FacadeGen.Find(d.style), Gen);
                case "roof":
                case "roof_flat":
                {
                    bool slate = d.kind == "roof";
                    // the aerial photo already carries sunlight and sky: darken it, slate roofs a lot more
                    var m = SceneBuilder.SaveMat(d.name, slate ? new Color(0.62f, 0.64f, 0.68f) : new Color(0.60f, 0.60f, 0.60f),
                                                 slate ? 0.22f : 0.08f, ortho, Vector2.one, Gen);
                    FacadeGen.RoofDetail(Gen, out var roofDetail, out var roofDetailN);
                    float tiling = size / FacadeGen.RoofTileM;   // roof UV spans the whole map
                    var dach = Shader.Find("FPVSim/Dach");
                    var slateScan = dach != null ? StreetImporter.LoadCc0("RoofingTiles004_Color.jpg", false) : null;
                    var clayScan = dach != null ? StreetImporter.LoadCc0("RoofingTiles014B_Color.jpg", false) : null;
                    var flatScan = dach != null ? StreetImporter.LoadCc0("Gravel022_Color.jpg", false) : null;
                    if (slateScan != null && clayScan != null && flatScan != null)
                    {
                        // flat roofs and the flat faces of the others: a gravel scan at its real size, the photo
                        // gives only the tone (it is a blur with that afternoon's shadows in it)
                        m.SetFloat("_DetailAlbedoMapScale", 1f / FlatScanM);
                        m.SetFloat("_ClearCoatSmoothness", 0.213f);   // mean brightness of the gravel scan (linear)
                        // photo scans of slate scales and of flat clay tiles, laid along every roof face at their
                        // real size (Shaders/DachForward.hlsl); which roof is of clay: MarkClayRoofs
                        m.shader = dach;
                        // (after the shader is set: on the Lit shader the material came with, these three textures
                        // were dropped, and every flat roof was the smooth grey of the default texture)
                        m.SetTexture("_FlatMap", flatScan);
                        m.SetTexture("_FlatNormalMap", StreetImporter.LoadCc0("Gravel022_Normal.jpg", true));
                        var flatWide = StreetImporter.LoadCc0("Asphalt031_Color.jpg", false);
                        if (flatWide != null) m.SetTexture("_FlatWideMap", flatWide);
                        m.SetTexture("_RoofMap", slateScan);
                        m.SetTexture("_BumpMap", StreetImporter.LoadCc0("RoofingTiles004_Normal.jpg", true));
                        m.SetFloat("_BumpScale", 1.2f);
                        m.SetTexture("_ClayMap", clayScan);
                        m.SetTexture("_ClayNormalMap", StreetImporter.LoadCc0("RoofingTiles014B_Normal.jpg", true));
                        m.SetTexture("_NoiseMap", StreetImporter.Noise(Gen));
                        m.SetTextureScale("_DetailAlbedoMap", new Vector2(1f / SlateScanM, 1f / SlateScanM));
                        m.SetTextureOffset("_DetailAlbedoMap", new Vector2(1f / ClayScanM, 1f / ClayScanM));
                        m.SetFloat("_Cutoff", 0.0485f);          // mean brightness of the slate scan (linear)
                        m.SetFloat("_ClearCoatMask", 0.142f);    // and of the clay scan
                    }
                    else if (slate)
                    {
                        m.SetTexture("_DetailAlbedoMap", roofDetail);
                        m.SetTextureScale("_DetailAlbedoMap", new Vector2(tiling, tiling));
                        m.SetFloat("_DetailAlbedoMapScale", 1f);
                        m.SetTexture("_DetailNormalMap", roofDetailN);
                        m.SetFloat("_DetailNormalMapScale", 0.8f);
                        m.EnableKeyword("_DETAIL_MULX2");
                    }
                    else
                    {
                        var g = StreetImporter.LoadCc0("Gravel022_Color.jpg", false);
                        var gn = StreetImporter.LoadCc0("Gravel022_Normal.jpg", true);
                        float gt = size / 3f;
                        m.SetTexture("_DetailAlbedoMap", g);
                        m.SetTextureScale("_DetailAlbedoMap", new Vector2(gt, gt));
                        m.SetFloat("_DetailAlbedoMapScale", 0.35f);
                        m.SetTexture("_DetailNormalMap", gn);
                        m.SetFloat("_DetailNormalMapScale", 0.5f);
                        m.EnableKeyword("_DETAIL_SCALED");
                    }
                    EditorUtility.SetDirty(m);
                    return m;
                }
                case "party":
                    return FacadeGen.PartyWallMaterial(Gen);
                case "trim":
                case "chimney":
                {
                    bool chim = d.kind == "chimney";
                    var tex = StreetImporter.LoadCc0("Concrete034_Color.jpg", false);
                    var nrm = StreetImporter.LoadCc0("Concrete034_Normal.jpg", true);
                    var m = SceneBuilder.SaveMat(d.name, chim ? new Color(0.50f, 0.33f, 0.27f) : new Color(0.93f, 0.91f, 0.86f),
                                                 0.12f, tex, new Vector2(0.5f, 0.5f), Gen);
                    m.SetTexture("_BumpMap", nrm);
                    m.SetFloat("_BumpScale", 0.6f);
                    m.EnableKeyword("_NORMALMAP");
                    EditorUtility.SetDirty(m);
                    return m;
                }
                case "metal":
                {
                    var m = SceneBuilder.SaveMat(d.name, new Color(0.52f, 0.54f, 0.55f), 0.5f, null, null, Gen);
                    m.SetFloat("_Metallic", 0.55f);
                    EditorUtility.SetDirty(m);
                    return m;
                }
                default:
                    return SceneBuilder.SaveMat(d.name, Color.grey, 0.1f, null, null, Gen);
            }
        }

        static int SubmeshCount(string path)
        {
            if (!File.Exists(path)) return 0;
            using var br = new BinaryReader(File.OpenRead(path));
            br.ReadChars(4); br.ReadInt32(); br.ReadInt32();
            return br.ReadInt32();
        }

        internal static Mesh ReadCityMesh(string path)
        {
            if (!File.Exists(path)) return null;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length > 2 && bytes[0] == 0x1f && bytes[1] == 0x8b)   // gzip (streets.py)
            {
                using var gz = new System.IO.Compression.GZipStream(new MemoryStream(bytes), System.IO.Compression.CompressionMode.Decompress);
                using var ms = new MemoryStream();
                gz.CopyTo(ms);
                bytes = ms.ToArray();
            }
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "FPVC") return null;
            int version = br.ReadInt32();
            int nv = br.ReadInt32(), ns = br.ReadInt32();
            var counts = new int[ns];
            for (int i = 0; i < ns; i++) counts[i] = br.ReadInt32();
            var pos = new Vector3[nv]; var nrm = new Vector3[nv]; var uv = new Vector2[nv];
            for (int i = 0; i < nv; i++) pos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) nrm[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            Vector2[] ids = null;   // v2: building index and face kind per vertex
            if (version >= 2)
            {
                ids = new Vector2[nv];
                for (int i = 0; i < nv; i++) ids[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.vertices = pos; mesh.normals = nrm; mesh.uv = uv;
            if (ids != null) mesh.SetUVs(BuildingCheck.UvChannel, ids);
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

        static void BuildWater(float level, Rect? area)
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Rhein und Mosel";
            // one plane at the Rhine's level under everything; with the Umland it reaches as far as that does
            Rect r = area ?? new Rect(-2000f, -2000f, 4000f, 4000f);
            water.transform.position = new Vector3(r.center.x, level, r.center.y);
            water.transform.localScale = new Vector3(r.width / 10f, 1f, r.height / 10f);
            UnityEngine.Object.DestroyImmediate(water.GetComponent<MeshCollider>());
            // the river's own shader (ripples, sky reflection, glitter, soft shore); plain glossy material as a fallback
            var waterShader = Shader.Find("FPVSim/Wasser");
            Material m;
            if (waterShader != null)
            {
                m = new Material(waterShader) { name = "Wasser" };
                AssetDatabase.CreateAsset(m, Gen + "/Wasser.mat");
            }
            else m = SceneBuilder.SaveMat("Wasser", new Color(0.16f, 0.22f, 0.21f), 0.93f, null, null, Gen);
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
