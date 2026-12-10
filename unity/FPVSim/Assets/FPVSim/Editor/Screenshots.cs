using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Renders still images from fixed camera poses through the real URP pipeline (batch mode).
    /// -executeMethod FPVSim.EditorTools.Screenshots.CaptureFromCommandLine -shotDir &lt;dir&gt;
    /// </summary>
    public static class Screenshots
    {
        struct Shot
        {
            public string scene, name; public Vector3 pos, look; public float hfov, roll; public bool agl;
            public Shot(string s, string n, Vector3 p, Vector3 l, float f, float r = 0, bool aboveGround = false) { scene = s; name = n; pos = p; look = l; hfov = f; roll = r; agl = aboveGround; }
        }

        static readonly Shot[] Shots =
        {
            new Shot("Koblenz", "koblenz_eck_fpv", new Vector3(-10, 1.5f, 22), new Vector3(-60, 8, -45), 110, -4, true),
            new Shot("Koblenz", "koblenz_eck_boden", new Vector3(-10, 4f, 22), new Vector3(-10.5f, 0f, 24f), 90, 0, true),
            new Shot("Koblenz", "koblenz_rheinufer_fpv", new Vector3(-38, 2.5f, -150), new Vector3(-95, 3, -420), 110, 5, true),
            new Shot("Koblenz", "koblenz_eck_hoch", new Vector3(120, 70, 120), new Vector3(-80, 0, -80), 95, 0),
            new Shot("Koblenz", "koblenz_festung", new Vector3(-120, 45, 40), new Vector3(450, 60, -150), 100, 6),
            new Shot("Koblenz", "koblenz_altstadt", new Vector3(-250, 35, -300), new Vector3(-450, 10, -420), 110, -8),
            new Shot("Wiese", "wiese_gates", new Vector3(-2, 1.6f, -4), new Vector3(8, 1.5f, 30), 110, 3),
        };

        public static void CaptureFromCommandLine()
        {
            string dir = "Screenshots";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shotDir") dir = args[i + 1];
            Directory.CreateDirectory(dir);
            string current = null;
            foreach (var s in Shots)
            {
                string path = $"Assets/FPVSim/Scenes/{s.scene}.unity";
                if (!File.Exists(path)) continue;
                if (current != s.scene) { EditorSceneManager.OpenScene(path); current = s.scene; Look.RefreshAmbient(); }
                Render(s, Path.Combine(dir, s.name + ".png"));
            }
            EditorApplication.Exit(0);
        }

        /// <summary>Debug: renders the plaza from above with 100 % paving, in three terrain render variants.</summary>
        public static void ProbeTerrain()
        {
            string dir = "screens_ci";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/FPVSim/Scenes/Koblenz.unity");
            Look.RefreshAmbient();
            var ter = Object.FindAnyObjectByType<Terrain>();
            var td = ter.terrainData;
            var shot = new Shot("Koblenz", "probe", new Vector3(-10, 4f, 22), new Vector3(-10.5f, 0f, 24f), 90, 0, true);
            var lp = new Vector3(-10, 0, 22) - ter.transform.position;
            int cx = (int)(lp.x / td.size.x * td.alphamapWidth), cz = (int)(lp.z / td.size.z * td.alphamapHeight);
            const int r = 20;
            var a = new float[2 * r, 2 * r, td.alphamapLayers];
            for (int y = 0; y < 2 * r; y++) for (int x = 0; x < 2 * r; x++) a[y, x, 1] = 1f;
            td.SetAlphamaps(cx - r, cz - r, a);
            Render(shot, Path.Combine(dir, "probe_a_instanced.png"));
            ter.basemapDistance = 20000f;
            var paveLayer = td.terrainLayers[1];
            var paveTex = paveLayer.diffuseTexture;
            Debug.Log($"FPV Sim: Pflaster-Textur format={paveTex.format} mips={paveTex.mipmapCount} wrap={paveTex.wrapMode} filter={paveTex.filterMode} graphicsFormat={paveTex.graphicsFormat}");
            // 1) aerial image on layer 1
            paveLayer.diffuseTexture = td.terrainLayers[0].diffuseTexture;
            paveLayer.tileSize = new Vector2(2048, 2048);
            Render(shot, Path.Combine(dir, "probe_b_orthoOnLayer1.png"));
            // 2) uncompressed paving texture made at runtime
            var raw = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            raw.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(paveTex)));
            raw.wrapMode = TextureWrapMode.Repeat;
            paveLayer.diffuseTexture = raw;
            paveLayer.tileSize = new Vector2(3.2f, 3.2f);
            Render(shot, Path.Combine(dir, "probe_c_rawPaving.png"));
            // 3) the imported paving texture on layer 0
            paveLayer.diffuseTexture = paveTex;
            var l0 = td.terrainLayers[0];
            var orthoTex = l0.diffuseTexture;
            l0.diffuseTexture = paveTex; l0.tileSize = new Vector2(3.2f, 3.2f);
            var a0 = new float[2 * r, 2 * r, td.alphamapLayers];
            for (int y = 0; y < 2 * r; y++) for (int x = 0; x < 2 * r; x++) a0[y, x, 0] = 1f;
            td.SetAlphamaps(cx - r, cz - r, a0);
            Render(shot, Path.Combine(dir, "probe_d_pavingOnLayer0.png"));
            Debug.Log("FPV Sim: Probe fertig, Shader " + (ter.materialTemplate ? ter.materialTemplate.shader.name : "Standard der Pipeline"));
            EditorApplication.Exit(0);
        }

        static void Render(Shot s, string file)
        {
            const int w = 1920, h = 1080;
            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            var pos = s.pos;
            if (s.agl)
            {
                // pos.y and look.y are heights above whatever is below (ground, plaza, roof)
                Physics.SyncTransforms();
                float g = Physics.Raycast(new Vector3(pos.x, 1000f, pos.z), Vector3.down, out var hit, 2000f) ? hit.point.y : 0f;
                Debug.Log($"FPV Sim: {s.name} steht auf '{(hit.collider ? hit.collider.name : "nichts")}' bei y={g:F1}");
                var ter = hit.collider ? hit.collider.GetComponent<Terrain>() : null;
                if (ter != null)
                {
                    var td = ter.terrainData;
                    var lp = ter.transform.InverseTransformPoint(hit.point);
                    int ax = Mathf.Clamp((int)(lp.x / td.size.x * td.alphamapWidth), 0, td.alphamapWidth - 1);
                    int az = Mathf.Clamp((int)(lp.z / td.size.z * td.alphamapHeight), 0, td.alphamapHeight - 1);
                    var aw = td.GetAlphamaps(ax, az, 1, 1);
                    string ws = "";
                    for (int l = 0; l < td.alphamapLayers; l++) ws += aw[0, 0, l].ToString("F2") + " ";
                    var all = td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight);
                    string avg = "";
                    for (int l = 0; l < td.alphamapLayers; l++)
                    {
                        double sum = 0;
                        for (int yy = 0; yy < td.alphamapHeight; yy += 4)
                            for (int xx = 0; xx < td.alphamapWidth; xx += 4) sum += all[yy, xx, l];
                        avg += (sum / (td.alphamapHeight / 4 * (td.alphamapWidth / 4))).ToString("F3") + " ";
                    }
                    Debug.Log($"FPV Sim: Mittel über die Karte: {avg}");
                    foreach (var tl in td.terrainLayers)
                        Debug.Log($"FPV Sim: Layer '{(tl ? tl.name : "null")}' tex={(tl && tl.diffuseTexture ? tl.diffuseTexture.name + " " + tl.diffuseTexture.width + "px" : "KEINE")} tile={(tl ? tl.tileSize.x : 0)} pfad={(tl ? AssetDatabase.GetAssetPath(tl) : "")}");
                    Debug.Log($"FPV Sim: Splat-Texturen {td.alphamapTextureCount}, drawInstanced={ter.drawInstanced}, Kamera-Abstand basemap={ter.basemapDistance}, QualitySettings.terrainBasemapDistance? lod={QualitySettings.GetQualityLevel()}");
                    Debug.Log($"FPV Sim: Terrain {td.terrainLayers.Length} Layer, Alphamap {td.alphamapWidth}px, Gewichte hier: {ws}, Material {(ter.materialTemplate ? ter.materialTemplate.shader.name : "-")}, basemap {ter.basemapDistance}");
                }
                pos.y += g;
                s.look.y += g;
            }
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(s.look - pos, Vector3.up) * Quaternion.Euler(0, 0, s.roll);
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(s.hfov, (float)w / h);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 4000f;
            Look.Setup(cam);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render(); // second pass lets temporal effects and shadows settle
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            Debug.Log("FPV Sim: Bild " + file);
        }
    }
}
