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
            public string scene, name; public Vector3 pos, look; public float hfov, roll;
            public Shot(string s, string n, Vector3 p, Vector3 l, float f, float r = 0) { scene = s; name = n; pos = p; look = l; hfov = f; roll = r; }
        }

        static readonly Shot[] Shots =
        {
            new Shot("Koblenz", "koblenz_eck_fpv", new Vector3(-10, 6, 22), new Vector3(-60, 14, -45), 110, -4),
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
                if (current != s.scene) { EditorSceneManager.OpenScene(path); current = s.scene; }
                Render(s, Path.Combine(dir, s.name + ".png"));
            }
            EditorApplication.Exit(0);
        }

        static void Render(Shot s, string file)
        {
            const int w = 1920, h = 1080;
            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            cam.transform.position = s.pos;
            cam.transform.rotation = Quaternion.LookRotation(s.look - s.pos, Vector3.up) * Quaternion.Euler(0, 0, s.roll);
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
