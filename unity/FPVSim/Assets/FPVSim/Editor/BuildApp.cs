using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Builds the standalone Mac app (Apple Silicon). Menu "FPV Sim/Mac-App bauen", or from the command line with
    /// -executeMethod FPVSim.EditorTools.BuildApp.BuildFromCommandLine [-buildPath "/path/FPV Sim Koblenz.app"].
    /// Without -buildPath the app goes to a "Build" folder next to the repository checkout.
    /// </summary>
    public static class BuildApp
    {
        const string AppName = "FPV Sim Koblenz";
        const string IconPath = "Assets/FPVSim/Generated/AppIcon.png";

        [MenuItem("FPV Sim/Mac-App bauen")]
        public static void BuildMenu()
        {
            var report = Build(DefaultPath());
            if (report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(report.summary.outputPath);
        }

        public static void BuildFromCommandLine()
        {
            string path = DefaultPath();
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-buildPath") path = args[i + 1];
            var report = Build(path);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        static string DefaultPath()
        {
            // <checkout>/unity/FPVSim/Assets -> <checkout>/../Build
            string checkout = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            return Path.Combine(Path.GetDirectoryName(checkout), "Build", AppName + ".app");
        }

        static BuildReport Build(string path)
        {
            ProjectSettingsSetup.Apply();
            SceneBuilder.RegisterScenes();
            KeepRuntimeShaderVariants();

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "de.fpvsim.koblenz");
            PlayerSettings.productName = AppName;
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.enableFrameTimingStats = true;      // CPU/GPU frame times for the benchmark
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.macRetinaSupport = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { Icon() }, IconKind.Any);
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;

            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled && File.Exists(s.path)) scenes.Add(s.path);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            var sm = report.summary;
            Debug.Log($"FPV Sim: Mac-App {sm.result}: {sm.outputPath}, {sm.totalSize / (1024f * 1024f):F0} MB, {sm.totalErrors} Fehler, {sm.totalTime.TotalSeconds:F0} s, Szenen: {string.Join(", ", scenes)}");
            return report;
        }

        /// <summary>App icon drawn from code: a quad seen from above on a dusk-blue rounded square.</summary>
        static Texture2D Icon()
        {
            const int n = 1024;
            var px = new Color[n * n];
            var top = new Color(0.10f, 0.16f, 0.30f);
            var bottom = new Color(0.02f, 0.05f, 0.12f);
            var arm = new Color(0.86f, 0.88f, 0.92f);
            var prop = new Color(0.35f, 0.80f, 1.00f, 0.55f);
            var accent = new Color(1.00f, 0.55f, 0.12f);
            float c = n / 2f, rCorner = n * 0.22f, inset = n * 0.06f;
            Vector2[] motors = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // rounded square mask (macOS icon grid)
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - c) - (c - inset - rCorner), 0f);
                    float qy = Mathf.Max(Mathf.Abs(y + 0.5f - c) - (c - inset - rCorner), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - rCorner;
                    float mask = Mathf.Clamp01(0.5f - d);
                    if (mask <= 0f) { px[y * n + x] = Color.clear; continue; }
                    var col = Color.Lerp(bottom, top, y / (float)n);
                    var p = new Vector2(x + 0.5f - c, y + 0.5f - c) / (n * 0.5f);
                    // X frame
                    float a1 = Mathf.Abs(p.x - p.y) / 1.4142f, a2 = Mathf.Abs(p.x + p.y) / 1.4142f;
                    bool inArm = (a1 < 0.045f || a2 < 0.045f) && p.magnitude < 0.62f;
                    foreach (var m in motors)
                    {
                        float dm = (p - m * 0.42f).magnitude;
                        if (dm < 0.25f && dm > 0.205f) col = Color.Lerp(col, prop, prop.a);      // prop disk ring
                        else if (dm < 0.205f) col = Color.Lerp(col, prop, 0.18f);
                        if (dm < 0.06f) col = arm;                                                   // motor
                    }
                    if (inArm) col = arm;
                    if (Mathf.Abs(p.x) < 0.12f && Mathf.Abs(p.y) < 0.16f) col = Color.Lerp(arm, Color.gray, 0.3f);  // body
                    if (Mathf.Abs(p.x) < 0.06f && p.y > 0.08f && p.y < 0.2f) col = accent;          // camera
                    col.a = mask;
                    px[y * n + x] = col;
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels(px); t.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
            File.WriteAllBytes(IconPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(IconPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        }
    
        /// <summary>
        /// The water gets ripple normal maps at runtime (Water.cs). Unity strips shader variants no material uses, so
        /// the water material asset must carry the normal-map keywords already, or the built app shows it flat.
        /// </summary>
        static void KeepRuntimeShaderVariants()
        {
            var water = AssetDatabase.LoadAssetAtPath<Material>("Assets/FPVSim/Generated/City/Wasser.mat");
            if (water != null)
            {
                water.EnableKeyword("_NORMALMAP");
                water.EnableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(water);
            }
            // tree crowns get a little emission at runtime (TreeField.cs)
            var leaves = AssetDatabase.LoadAssetAtPath<Material>("Assets/FPVSim/Generated/City/City_Leaves.mat");
            if (leaves != null)
            {
                leaves.EnableKeyword("_EMISSION");
                leaves.SetColor("_EmissionColor", Color.black);
                leaves.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(leaves);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
