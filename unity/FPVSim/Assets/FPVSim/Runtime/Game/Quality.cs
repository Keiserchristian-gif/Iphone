using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// Three graphics presets for the MacBook Air (no fan, so it should not run at the limit): render resolution with
    /// FSR upscaling, edge smoothing, shadows, ambient occlusion, haze, tree and terrain detail. Chosen in the menu, saved, or set with the
    /// command-line argument -quality 0|1|2. In the built app the URP asset is cloned first, so the project's own asset
    /// is never changed; in the editor only the scene-side settings (terrain, LOD) are applied.
    /// </summary>
    public static class Quality
    {
        public static readonly string[] Names = { "Niedrig", "Mittel", "Hoch" };
        const string Key = "fpvsim.quality";

        struct Preset
        {
            public float renderScale, shadowDistance, treeDistance, treeNear, lodBias, pixelError;
            public int cascades, shadowRes, msaa;
            public bool ssao, smaa, haze;
        }

        static readonly Preset[] Presets =
        {
            new Preset { renderScale = 0.67f, shadowDistance = 70f,  cascades = 1, shadowRes = 1024, msaa = 1, ssao = false, smaa = false, haze = false, treeDistance = 250f, treeNear = 70f, lodBias = 0.7f, pixelError = 6f },
            new Preset { renderScale = 0.85f, shadowDistance = 160f, cascades = 2, shadowRes = 2048, msaa = 2, ssao = true,  smaa = true,  haze = true,  treeDistance = 600f, treeNear = 120f, lodBias = 1.2f, pixelError = 3f },
            new Preset { renderScale = 1.0f,  shadowDistance = 260f, cascades = 4, shadowRes = 4096, msaa = 4, ssao = true,  smaa = false, haze = true,  treeDistance = 900f, treeNear = 200f, lodBias = 2.0f, pixelError = 1.5f },
        };

        public static int Level { get; private set; } = 2;
        public static float CurrentRenderScale => Asset != null ? Asset.renderScale : 1f;
        static UniversalRenderPipelineAsset Asset => QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                                                    ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        static bool cloned, hooked;

        /// <summary>Reads the saved level (or -quality) and applies it. Safe to call more than once.</summary>
        public static void Init()
        {
            int lvl = PlayerPrefs.GetInt(Key, 2);
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-quality" && int.TryParse(args[i + 1], out var q)) lvl = q;
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => ApplyScene(); }
            Set(lvl, save: false);
        }

        public static void Set(int level, bool save = true)
        {
            Level = Mathf.Clamp(level, 0, Presets.Length - 1);
            if (save) PlayerPrefs.SetInt(Key, Level);
            ApplyPipeline();
            ApplyScene();
        }

        /// <summary>A whole-number test switch from the command line ("-dbgMsaa 1"), or -1 when it is not given.</summary>
        public static int DebugArg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && int.TryParse(args[i + 1], out var v)) return v;
            return -1;
        }

        static void ApplyPipeline()
        {
            if (Application.isEditor) return;   // never touch the project's pipeline asset from play mode
            var src = Asset;
            if (src == null) return;
            if (!cloned)
            {
                var copy = Object.Instantiate(src);
                copy.name = src.name + " (Laufzeit)";
                QualitySettings.renderPipeline = copy;
                cloned = true;
            }
            var a = Asset;
            var p = Presets[Level];
            // test switches for measuring what each effect costs: -dbgMsaa n, -dbgSsao 0|1, -dbgAoHalf 0|1, -dbgHaze 0|1
            if (DebugArg("-dbgMsaa") > 0) p.msaa = DebugArg("-dbgMsaa");
            if (DebugArg("-dbgSsao") >= 0) p.ssao = DebugArg("-dbgSsao") > 0;
            if (DebugArg("-dbgHaze") >= 0) p.haze = DebugArg("-dbgHaze") > 0;
            // The screen can have far more pixels than the Air draws smoothly (2560 x 1664 in native full screen): above
            // about two million pixels the picture is rendered smaller and scaled up. 1440 x 900 is not affected.
            float scale = p.renderScale;
            float pixels = OutputPixels > 0 ? OutputPixels : (float)Screen.width * Screen.height;
            if (!NoPixelBudget && pixels * scale * scale > PixelBudget) scale = Mathf.Sqrt(PixelBudget / pixels);
            lastW = Screen.width; lastH = Screen.height;
            a.renderScale = scale;
            a.upscalingFilter = scale < 0.99f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
            a.fsrOverrideSharpness = true;
            a.fsrSharpness = 0.85f;
            a.shadowDistance = p.shadowDistance;
            a.shadowCascadeCount = p.cascades;
            if (p.cascades == 2) a.cascade2Split = 0.3f;
            if (p.cascades == 3) a.cascade3Split = new Vector2(0.12f, 0.4f);
            if (p.cascades == 4) a.cascade4Split = new Vector3(0.06f, 0.18f, 0.45f);
            a.mainLightShadowmapResolution = p.shadowRes;
            foreach (var rd in a.rendererDataList)
            {
                if (rd == null) continue;
                foreach (var f in rd.rendererFeatures)
                {
                    if (f is ScreenSpaceAmbientOcclusion)
                    {
                        f.SetActive(p.ssao);
                        if (DebugArg("-dbgAoHalf") >= 0) SetAoHalfSize(f, DebugArg("-dbgAoHalf") > 0);
                    }
                    else if (f is FullScreenPassRendererFeature && f.name == HazeFeature) f.SetActive(p.haze);
                }
            }
            a.supportsCameraOpaqueTexture = true;      // only cameras that ask for it copy the colour (Look: at night, for the river)
            a.msaaSampleCount = p.msaa;
            RenderSettings.fog = !HazePassActive;
        }

        /// <summary>Test switch -dbgAoHalf 0|1: the ambient occlusion on the half-size or on the full image (the
        /// setting has no public door, hence the detour).</summary>
        static void SetAoHalfSize(ScriptableRendererFeature f, bool half)
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            object settings = f.GetType().GetField("m_Settings", Any)?.GetValue(f);
            var field = settings?.GetType().GetField("Downsample", Any);
            if (field == null) { Debug.LogWarning("FPV Sim: -dbgAoHalf ohne Wirkung (Feld nicht gefunden)"); return; }
            field.SetValue(settings, half);
        }

        const float PixelBudget = 1728f * 1117f;
        static int lastW, lastH;

        /// <summary>
        /// The picture's size in pixels when it is not the window's: the benchmark at 3840 x 2160 draws into a texture
        /// of that size (the Air's own screen is smaller). 0 = the window. The pixel budget then counts these pixels.
        /// </summary>
        public static int OutputPixels { get; private set; }

        /// <summary>Film mode (Kino.cs): the picture is drawn at the preset's full render scale whatever its size.</summary>
        public static bool NoPixelBudget { get; private set; }

        public static void LiftPixelBudget() { NoPixelBudget = true; ApplyPipeline(); }

        public static void SetOutputSize(int width, int height)
        {
            OutputPixels = width * height;
            ApplyPipeline();
        }

        /// <summary>Call once per frame: applies the settings again when the window or screen size has changed.</summary>
        public static void WatchScreen()
        {
            if (Screen.width == lastW && Screen.height == lastH) return;
            lastW = Screen.width; lastH = Screen.height;
            ApplyPipeline();
        }

        public const string HazeFeature = "Dunst";

        /// <summary>True while the renderer draws the haze as its own full-screen pass (see Shaders/Dunst.shader).</summary>
        public static bool HazePassActive
        {
            get
            {
                var a = Asset;
                if (a == null) return false;
                foreach (var rd in a.rendererDataList)
                {
                    if (rd == null) continue;
                    foreach (var f in rd.rendererFeatures)
                        if (f is FullScreenPassRendererFeature fs && f.name == HazeFeature && f.isActive && fs.passMaterial != null) return true;
                }
                return false;
            }
        }

        static void ApplyScene()
        {
            var p = Presets[Level];
            QualitySettings.lodBias = p.lodBias;
            foreach (var t in Terrain.activeTerrains)
            {
                t.treeDistance = p.treeDistance;
                t.heightmapPixelError = p.pixelError;
            }
            TreeField.InstallAll(p.treeDistance, p.treeNear, p.shadowDistance);
            foreach (var cam in Camera.allCameras)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data == null) continue;
                // "Hoch" smooths edges with 4x MSAA (which also softens the cut-out leaves), the others in post
                data.antialiasing = p.smaa ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                                  : p.msaa >= 4 ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
            }
        }
    }
}
