using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Builds the test meadow scene from code, so nothing has to be clicked together by hand.
    /// Menu: FPV Sim > Testwiese bauen. Batch: -executeMethod FPVSim.EditorTools.SceneBuilder.BuildFromCommandLine
    /// </summary>
    public static class SceneBuilder
    {
        const string Root = "Assets/FPVSim/Generated";
        const string ScenePath = "Assets/FPVSim/Scenes/Wiese.unity";

        [MenuItem("FPV Sim/Testwiese bauen")]
        public static void Build()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            ProjectSettingsSetup.Apply();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rnd = new System.Random(7);

            // --- materials
            var grassTex = MakeGrassTexture();
            var grass = SaveMat("Grass", new Color(1f, 1f, 1f), 0.15f, grassTex, new Vector2(400, 400));
            var concrete = SaveMat("Concrete", new Color(0.62f, 0.62f, 0.6f), 0.2f);
            var darkConcrete = SaveMat("ConcreteDark", new Color(0.38f, 0.38f, 0.37f), 0.15f);
            var gateA = SaveMat("GateOrange", new Color(1f, 0.42f, 0.05f), 0.35f);
            var gateB = SaveMat("GateBlue", new Color(0.1f, 0.35f, 0.95f), 0.35f);
            var bark = SaveMat("Bark", new Color(0.28f, 0.2f, 0.14f), 0.1f);
            var leaves = SaveMat("Leaves", new Color(0.18f, 0.36f, 0.12f), 0.1f);
            var leaves2 = SaveMat("Leaves2", new Color(0.24f, 0.42f, 0.14f), 0.1f);
            var pad = SaveMat("LaunchPad", new Color(0.12f, 0.12f, 0.13f), 0.3f);
            var wood = SaveMat("Wood", new Color(0.55f, 0.42f, 0.28f), 0.2f);

            Environment(0.0022f);

            // --- ground (1 x 1 km)
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Wiese";
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            ground.GetComponent<Renderer>().sharedMaterial = grass;
            ground.isStatic = true;

            // --- launch pad and spawn
            var padGo = Box("Startplatz", new Vector3(0, 0.01f, 0), new Vector3(1.2f, 0.02f, 1.2f), pad);
            var spawn = new GameObject("Spawn").transform;
            spawn.position = new Vector3(0, 0.02f, 0);

            // --- race gates in a loop
            var gates = new GameObject("Gates").transform;
            Vector3[] gp = { new(0, 0, 14), new(12, 0, 30), new(0, 0, 46), new(-14, 0, 34), new(-10, 0, 12) };
            float[] gy = { 0, 50, 90, 200, 250 };
            for (int i = 0; i < gp.Length; i++)
                Gate(gates, gp[i], gy[i], i % 2 == 0 ? gateA : gateB, i == 2 ? 2.2f : 1.6f);

            // --- "bando": open concrete structure for close-quarters / whoop practice
            var bando = new GameObject("Bando").transform;
            bando.position = new Vector3(28, 0, -18);
            float fh = 3.2f;
            for (int fl = 0; fl < 3; fl++)
            {
                float y = fl * fh;
                Box("Decke", new Vector3(0, y + fh, 0), new Vector3(14, 0.25f, 10), concrete, bando);
                for (int c = 0; c < 4; c++)
                    for (int d = 0; d < 3; d++)
                        Box("Säule", new Vector3(-6.5f + c * 4.33f, y + fh / 2, -4.5f + d * 4.5f), new Vector3(0.4f, fh, 0.4f), darkConcrete, bando);
                // half walls with window gaps
                Box("Wand", new Vector3(0, y + 0.5f, 5), new Vector3(14, 1f, 0.2f), darkConcrete, bando);
                Box("Wand", new Vector3(-7, y + fh * 0.5f, 0), new Vector3(0.2f, fh, 6f), darkConcrete, bando);
            }
            Box("Boden", new Vector3(0, 0.05f, 0), new Vector3(14, 0.1f, 10), concrete, bando);
            Box("Treppe", new Vector3(5.5f, fh * 0.5f, 3.5f), new Vector3(2f, 0.2f, 5f), concrete, bando).transform.localRotation = Quaternion.Euler(-35, 0, 0);

            // --- poles and a low bar for slalom
            var slalom = new GameObject("Slalom").transform;
            for (int i = 0; i < 6; i++)
                Cyl("Stange", new Vector3(-30, 2.5f, 5 + i * 7), new Vector3(0.25f, 2.5f, 0.25f), i % 2 == 0 ? gateA : gateB, slalom);

            // --- pallets / wooden stacks
            for (int i = 0; i < 5; i++)
                Box("Palette", new Vector3(8 + i * 1.4f, 0.4f + (i % 2) * 0.4f, -6), new Vector3(1.2f, 0.8f + (i % 2) * 0.8f, 0.8f), wood);

            // --- trees: a tree line and scattered trees
            var trees = new GameObject("Bäume").transform;
            for (int i = 0; i < 160; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float r = i < 60 ? 70f + (float)rnd.NextDouble() * 25f : 25f + (float)rnd.NextDouble() * 200f;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (Mathf.Abs(p.x - 28) < 12 && Mathf.Abs(p.z + 18) < 10) continue;
                Tree(trees, p, 0.7f + (float)rnd.NextDouble() * 0.8f, bark, rnd.NextDouble() > 0.5 ? leaves : leaves2, rnd);
            }

            // --- sim
            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cam.AddComponent<Camera>();
            camera.farClipPlane = 2000f;
            Look.Setup(camera);
            cam.AddComponent<AudioListener>();
            cam.transform.position = new Vector3(0, 1.5f, -3);
            var sim = new GameObject("FPV Sim").AddComponent<SimManager>();
            sim.spawnPoint = spawn;

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("FPV Sim: Testwiese gebaut -> " + ScenePath);
        }

        /// <summary>Used when the editor is started from the command line: opens the test meadow (building it first if needed).</summary>
        public static void OpenWiese()
        {
            if (!File.Exists(ScenePath)) Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>Opens the Koblenz scene in the editor (menu, and when the editor is started from the command line).</summary>
        [MenuItem("FPV Sim/Koblenz öffnen")]
        public static void OpenKoblenz()
        {
            const string p = "Assets/FPVSim/Scenes/Koblenz.unity";
            if (File.Exists(p) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(p);
        }

        [MenuItem("FPV Sim/Testwiese öffnen")]
        public static void OpenWieseMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) OpenWiese();
        }

        public static void BuildFromCommandLine()
        {
            Build();
            EditorApplication.Exit(0);
        }

        public static void RegisterScenes()
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (var p in new[] { ScenePath, "Assets/FPVSim/Scenes/Koblenz.unity" })
                if (File.Exists(p)) list.Add(new EditorBuildSettingsScene(p, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        /// <summary>Sun, sky, ambient light and haze shared by all maps (the runtime side is Look.Atmosphere).</summary>
        public static void Environment(float fogDensity)
        {
            Directory.CreateDirectory(Root);
            var sun = new GameObject("Sonne").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;   // full-strength shadows read as black holes under trees on a small screen
            sun.transform.rotation = Look.SunRotation;
            // the sky: a panorama with real clouds; a plain procedural sky only where the panorama is missing
            var sky = RenderSetup.SkyMaterial();
            if (sky == null)
            {
                sky = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Sky.mat");
                if (sky == null)
                {
                    sky = new Material(Shader.Find("Skybox/Procedural"));
                    sky.SetFloat("_SunSize", 0.035f);
                    sky.SetFloat("_AtmosphereThickness", 0.9f);
                    sky.SetColor("_GroundColor", new Color(0.45f, 0.48f, 0.4f));
                    AssetDatabase.CreateAsset(sky, Root + "/Sky.mat");
                }
            }
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogColor = (Look.Horizon * Look.SkyExposure).gamma;

            // global post-processing (tonemapping keeps light stone and sunlit roofs from clipping to white)
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root + "/Look.asset");
            if (profile == null)
            {
                profile = Look.CreateProfile();
                AssetDatabase.CreateAsset(profile, Root + "/Look.asset");
                foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            }
            else Look.Apply(profile);   // keep the shared profile in step with the code
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            var vol = new GameObject("Look").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>Plaster facade with a window grid. One texture repeat = 6 m x 6 m (2 storeys, 2 window axes).</summary>
        public static Texture2D FacadeTexture(string folder)
        {
            string path = folder + "/FassadeTex.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int n = 512;
            var t = new Texture2D(n, n, TextureFormat.RGB24, true);
            var rnd = new System.Random(9);
            float px = n / 6f; // pixels per metre
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float mx = x / px, my = y / px;
                    float lx = mx % 3f, ly = my % 3f;
                    bool window = lx > 0.95f && lx < 2.05f && ly > 0.85f && ly < 2.45f;
                    bool frame = window && (lx < 1.03f || lx > 1.97f || ly < 0.93f || ly > 2.37f || Mathf.Abs(lx - 1.5f) < 0.03f);
                    bool sill = !window && lx > 0.85f && lx < 2.15f && ly > 0.72f && ly < 0.85f;
                    float noise = 0.94f + 0.06f * (float)rnd.NextDouble();
                    Color c;
                    if (frame) c = new Color(0.95f, 0.95f, 0.93f);
                    else if (window) { float g = 0.13f + 0.12f * (ly - 0.85f) / 1.6f; c = new Color(g * 0.9f, g, g * 1.15f); }
                    else if (sill) c = new Color(0.78f, 0.76f, 0.72f);
                    else c = new Color(noise, noise, noise);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 8;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Material SaveMat(string name, Color c, float smooth, Texture2D tex, Vector2? tiling, string folder)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            AssetDatabase.CreateAsset(m, $"{folder}/{name}.mat");
            return m;
        }

        static Material SaveMat(string name, Color c, float smooth, Texture2D tex = null, Vector2? tiling = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            AssetDatabase.CreateAsset(m, $"{Root}/{name}.mat");
            return m;
        }

        static Texture2D MakeGrassTexture()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGB24, true);
            var rnd = new System.Random(3);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float big = Mathf.PerlinNoise(x * 0.03f, y * 0.03f);
                    float fine = (float)rnd.NextDouble();
                    float v = 0.75f + 0.25f * big + 0.12f * (fine - 0.5f);
                    t.SetPixel(x, y, new Color(0.26f * v, 0.42f * v, 0.14f * v * (0.9f + 0.2f * big)));
                }
            t.Apply();
            var path = Root + "/GrassTex.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 8;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static GameObject Box(string name, Vector3 pos, Vector3 size, Material m, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            if (parent) g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.isStatic = true;
            return g;
        }

        static GameObject Cyl(string name, Vector3 pos, Vector3 size, Material m, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            if (parent) g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.isStatic = true;
            return g;
        }

        static void Gate(Transform parent, Vector3 pos, float yaw, Material m, float size)
        {
            var g = new GameObject("Gate").transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            g.localRotation = Quaternion.Euler(0, yaw, 0);
            float t = 0.12f, h = size + 0.6f;
            Box("Pfosten L", new Vector3(-size / 2 - t / 2, h / 2, 0), new Vector3(t, h, t), m, g);
            Box("Pfosten R", new Vector3(size / 2 + t / 2, h / 2, 0), new Vector3(t, h, t), m, g);
            Box("Oben", new Vector3(0, h - t / 2, 0), new Vector3(size + 2 * t, t, t), m, g);
            Box("Unten", new Vector3(0, 0.6f - t / 2, 0), new Vector3(size + 2 * t, t, t), m, g);
        }

        static void Tree(Transform parent, Vector3 p, float s, Material bark, Material leaf, System.Random rnd)
        {
            var t = new GameObject("Baum").transform;
            t.SetParent(parent, false);
            t.localPosition = p;
            float h = 5f * s;
            Cyl("Stamm", new Vector3(0, h * 0.35f, 0), new Vector3(0.35f * s, h * 0.35f, 0.35f * s), bark, t);
            for (int k = 0; k < 3; k++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                c.name = "Krone";
                c.transform.SetParent(t, false);
                float r = (2.2f + (float)rnd.NextDouble()) * s;
                c.transform.localPosition = new Vector3(((float)rnd.NextDouble() - 0.5f) * s, h * 0.75f + k * 0.8f * s, ((float)rnd.NextDouble() - 0.5f) * s);
                c.transform.localScale = new Vector3(r, r * 0.9f, r);
                c.GetComponent<Renderer>().sharedMaterial = leaf;
                c.isStatic = true;
            }
        }
    }
}
