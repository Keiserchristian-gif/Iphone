using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// Five graphics profiles: Performance, Balanced, High (the MacBook Air's own: it has no fan, so it should not run at
    /// the limit), Ultra for machines with room to spare and Cinematic for screenshots and trailers (may be slow). Each
    /// sets render resolution with FSR upscaling, edge smoothing, texture filtering, shadows, ambient occlusion, haze,
    /// reflections, tree and terrain detail. Chosen in the menu, saved, or set with the command-line argument
    /// -quality 0..4. The saved number keeps its meaning: the former Niedrig, Mittel and Hoch are now Performance,
    /// Balanced and High. In the built app the URP asset is cloned first, so the project's own asset is never changed;
    /// in the editor only the scene-side settings (terrain, LOD) are applied.
    /// </summary>
    public static class Quality
    {
        public static readonly string[] Names = { "Performance", "Balanced", "High", "Ultra", "Cinematic" };
        public const int CinematicLevel = 4;
        /// <summary>True on the Cinematic profile: full resolution and more, the adaptive resolution stays off.</summary>
        public static bool Cinematic => Level == CinematicLevel;
        const string Key = "fpvsim.quality";

        /// <summary>Edge smoothing ("Kantenglättung"): Auto follows the graphics preset, the others win over it.</summary>
        public enum Aa { Auto, Aus, Fxaa, Smaa, Msaa2, Msaa4, Taa }
        public static readonly string[] AaNames = { "Auto", "Aus", "FXAA", "SMAA", "MSAA 2x", "MSAA 4x", "TAA" };
        const string AaKey = "fpvsim.aa";

        struct Preset
        {
            public float renderScale, shadowDistance, treeDistance, treeNear, lodBias, pixelError, treeShadow;
            public int cascades, shadowRes, msaa;
            public bool ssao, smaa, haze;
            public Aa aa;                 // the preset's own edge smoothing (Grafik 2)
            public int probeRes;          // local reflection probes (Spiegelungen.cs): cube size, 0 = sky only
            public TemporalAAQuality taaQuality;
            public int anisoMin, anisoMax;  // texture filtering at grazing angles (roads, roofs, the ground from low flight)
        }

        // Hoch = High (until Grafik 2): 2x MSAA and three shadow cascades (were 4x and four). Measured on the M4 Air at 15 places, A/B in one run:
        // 4x -> without MSAA +15 % fps, four -> three cascades +5 %, soft shadow quality no difference
        // (docs/performance/MESSUNG.md). Grafik 2 (docs/performance/GRAFIK2.md): edges are smoothed per level as in
        // Aa (Balanced and High temporal: it also calms thin wires, railings and leaves, which MSAA leaves flickering, and
        // costs less than 2x MSAA), local reflection probes from Balanced up, anisotropic filtering 4x to 16x; Ultra adds
        // four cascades, tree shadows to 260 m, a longer shadow reach and sharper probes for machines with room to
        // spare; Cinematic draws 1.5 times the pixels (supersampling) with the finest temporal smoothing and the
        // longest shadows and trees, without the adaptive resolution.
        static readonly Preset[] Presets =
        {
            new Preset { renderScale = 0.67f, shadowDistance = 70f,  cascades = 1, shadowRes = 1024, msaa = 1, ssao = false, smaa = false, haze = false, treeShadow = 70f,  treeDistance = 250f, treeNear = 70f, lodBias = 0.7f, pixelError = 6f,
                         aa = Aa.Fxaa, probeRes = 0, taaQuality = TemporalAAQuality.Medium, anisoMin = 2, anisoMax = 4 },
            new Preset { renderScale = 0.85f, shadowDistance = 160f, cascades = 2, shadowRes = 2048, msaa = 2, ssao = true,  smaa = true,  haze = true,  treeShadow = 110f, treeDistance = 600f, treeNear = 120f, lodBias = 1.2f, pixelError = 3f,
                         aa = Aa.Taa, probeRes = 64, taaQuality = TemporalAAQuality.Medium, anisoMin = 4, anisoMax = 8 },
            new Preset { renderScale = 1.0f,  shadowDistance = 260f, cascades = 3, shadowRes = 4096, msaa = 2, ssao = true,  smaa = false, haze = true,  treeShadow = 150f, treeDistance = 900f, treeNear = 200f, lodBias = 2.0f, pixelError = 1.5f,
                         aa = Aa.Taa, probeRes = 128, taaQuality = TemporalAAQuality.High, anisoMin = 8, anisoMax = 16 },
            new Preset { renderScale = 1.0f,  shadowDistance = 340f, cascades = 4, shadowRes = 4096, msaa = 2, ssao = true,  smaa = false, haze = true,  treeShadow = 260f, treeDistance = 1100f, treeNear = 260f, lodBias = 2.5f, pixelError = 1f,
                         aa = Aa.Taa, probeRes = 256, taaQuality = TemporalAAQuality.VeryHigh, anisoMin = 16, anisoMax = 16 },
            new Preset { renderScale = 1.5f,  shadowDistance = 420f, cascades = 4, shadowRes = 4096, msaa = 1, ssao = true,  smaa = false, haze = true,  treeShadow = 340f, treeDistance = 1500f, treeNear = 320f, lodBias = 3.5f, pixelError = 1f,
                         aa = Aa.Taa, probeRes = 256, taaQuality = TemporalAAQuality.VeryHigh, anisoMin = 16, anisoMax = 16 },
        };

        /// <summary>
        /// Grafik 2 (edge smoothing per level, local reflections, new light and colour). -dbgGrafik 0 draws as before
        /// (for the before/after comparison; the benchmark's A/B mode can switch it at runtime).
        /// </summary>
        public static bool Grafik2 => DebugArg("-dbgGrafik") != 0;

        /// <summary>The edge smoothing chosen in the menu (saved), or with -aa auto|aus|fxaa|smaa|msaa2|msaa4|taa.</summary>
        public static Aa AaChoice
        {
            get
            {
                if (!aaInit)
                {
                    aaInit = true;
                    aaChoice = (Aa)Mathf.Clamp(PlayerPrefs.GetInt(AaKey, 0), 0, AaNames.Length - 1);
                    var args = System.Environment.GetCommandLineArgs();
                    for (int i = 0; i < args.Length - 1; i++)
                        if (args[i] == "-aa")
                            for (int k = 0; k < AaNames.Length; k++)
                                if (string.Equals(AaNames[k].Replace(" ", ""), args[i + 1].Replace(" ", ""), System.StringComparison.OrdinalIgnoreCase)) aaChoice = (Aa)k;
                }
                return aaChoice;
            }
        }
        static Aa aaChoice; static bool aaInit;

        public static void SetAa(Aa mode)
        {
            aaChoice = mode; aaInit = true;
            PlayerPrefs.SetInt(AaKey, (int)mode);
            Set(Level, save: false);
        }

        /// <summary>The edge smoothing in effect now (the menu's choice, else the preset's).</summary>
        public static Aa AaActive { get; private set; } = Aa.Msaa2;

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

        /// <summary>Test switches set at runtime (the benchmark's A/B mode); they win over the command line.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, float> TestOverrides = new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>A decimal test switch from the command line ("-dbgScale 0.8"), or -1 when it is not given.</summary>
        public static float DebugFloat(string name)
        {
            if (TestOverrides.TryGetValue(name, out var o)) return o;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
            return -1f;
        }

        /// <summary>A whole-number test switch from the command line ("-dbgMsaa 1"), or -1 when it is not given.</summary>
        public static int DebugArg(string name)
        {
            if (TestOverrides.TryGetValue(name, out var o)) return Mathf.RoundToInt(o);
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
            var p = Current();
            // The screen can have far more pixels than the Air draws smoothly (2560 x 1664 in native full screen): above
            // about two million pixels the picture is rendered smaller and scaled up. 1440 x 900 is not affected.
            float scale = p.renderScale;
            float pixels = OutputPixels > 0 ? OutputPixels : (float)Screen.width * Screen.height;
            float budget = Cinematic ? PixelBudget * 4f : PixelBudget;     // Cinematic: up to 3456 x 2234 drawn, then scaled down
            if ((!NoPixelBudget || Cinematic) && pixels * scale * scale > budget) scale = Mathf.Sqrt(budget / pixels);
            lastW = Screen.width; lastH = Screen.height;
            BaseRenderScale = scale;
            ApplyScale();
            BaseShadowDistance = p.shadowDistance;
            a.shadowDistance = p.shadowDistance * AdaptiveResolution.ShadowFactor;
            a.shadowCascadeCount = p.cascades;
            if (p.cascades == 2) a.cascade2Split = 0.3f;
            if (p.cascades == 3) a.cascade3Split = new Vector2(0.07f, 0.3f);   // the first cascade nearly as near as with four: crisp shadows close by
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
            ApplyTextureFiltering(p);
            a.supportsCameraOpaqueTexture = true;      // only cameras that ask for it copy the colour (Look: at night, for the river)
            a.msaaSampleCount = p.msaa;
            RenderSettings.fog = !HazePassActive;
        }

        /// <summary>The preset of the current level with the test switches of the command line (or the benchmark's A/B mode).</summary>
        static Preset Current()
        {
            var p = Presets[Level];
            if (!Grafik2)
            {
                // as before Grafik 2: MSAA (with SMAA on Balanced), FXAA on Performance, the sky as the only reflection
                if (Level >= 3) p = Presets[2];
                p.aa = p.msaa >= 2 ? (p.smaa ? Aa.Smaa : Aa.Msaa2) : Aa.Fxaa;
                p.probeRes = 0;
            }
            else if (AaChoice != Aa.Auto) p.aa = AaChoice;
            // -dbgAA n: the edge smoothing by number (Aa: 1 Aus, 2 FXAA, 3 SMAA, 4 MSAA 2x, 5 MSAA 4x, 6 TAA)
            if (DebugArg("-dbgAA") > 0) p.aa = (Aa)Mathf.Clamp(DebugArg("-dbgAA"), 1, AaNames.Length - 1);
            if (Grafik2 || DebugArg("-dbgAA") > 0)
            {
                p.msaa = p.aa == Aa.Msaa4 ? 4 : p.aa == Aa.Msaa2 ? 2 : 1;
                p.smaa = p.aa == Aa.Smaa;
            }
            if (DebugArg("-dbgProbes") >= 0) p.probeRes = DebugArg("-dbgProbes");
            // photos and film are drawn offline, frame by frame: there Hoch keeps the former, slower settings
            // (4x MSAA, four cascades, tree shadows to 260 m), so their pictures stay exactly as before
            // (-photolive: the pictures show the live preset)
            if (Level == 2 && ((PhotoTour.Requested && !PhotoTour.Live) || Kino.Requested)) { p.msaa = 4; p.cascades = 4; p.treeShadow = 260f; p.aa = Aa.Msaa4; }
            // test switches for measuring what each effect costs: -dbgMsaa n, -dbgSmaa 0|1, -dbgSsao 0|1, -dbgAoHalf 0|1, -dbgHaze 0|1
            if (DebugArg("-dbgMsaa") > 0) p.msaa = DebugArg("-dbgMsaa");
            if (DebugArg("-dbgSmaa") >= 0) p.smaa = DebugArg("-dbgSmaa") > 0;
            if (DebugArg("-dbgSsao") >= 0) p.ssao = DebugArg("-dbgSsao") > 0;
            if (DebugArg("-dbgHaze") >= 0) p.haze = DebugArg("-dbgHaze") > 0;
            // -dbgScale f, -dbgShadowRes n, -dbgCascades n, -dbgShadowDist m: render scale and sun shadows
            if (DebugFloat("-dbgScale") > 0f) p.renderScale = DebugFloat("-dbgScale");
            if (DebugArg("-dbgShadowRes") > 0) p.shadowRes = DebugArg("-dbgShadowRes");
            if (DebugArg("-dbgCascades") > 0) p.cascades = DebugArg("-dbgCascades");
            if (DebugFloat("-dbgShadowDist") >= 0f) p.shadowDistance = DebugFloat("-dbgShadowDist");
            return p;
        }

        /// <summary>
        /// Anisotropic filtering: roads, roofs and the ground seen at a flat angle stay sharp instead of blurring into
        /// the distance. Forced on all textures with at least anisoMin samples (-dbgAniso n sets both limits, 0 = off).
        /// </summary>
        static void ApplyTextureFiltering(Preset p)
        {
            int min = p.anisoMin, max = p.anisoMax;
            if (DebugArg("-dbgAniso") >= 0) min = max = DebugArg("-dbgAniso");
            if (max <= 1)
            {
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                return;
            }
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(Mathf.Clamp(min, 1, 16), Mathf.Clamp(max, 1, 16));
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

        /// <summary>The render scale of the preset (after the pixel budget), before the adaptive resolution lowers it.</summary>
        public static float BaseRenderScale { get; private set; } = 1f;

        /// <summary>The sun shadows' reach of the preset, before the adaptive resolution shortens it.</summary>
        public static float BaseShadowDistance { get; private set; } = 100f;

        /// <summary>
        /// Sets the pipeline's render scale: the preset's, or lower while the adaptive resolution needs it to hold the
        /// frame rate. A picture drawn smaller is scaled up with FSR (edge-aware upscaling and sharpening).
        /// </summary>
        public static void ApplyScale()
        {
            if (Application.isEditor) return;
            var a = Asset;
            if (a == null || !cloned) return;
            float scale = Mathf.Min(BaseRenderScale, AdaptiveResolution.Scale);
            a.shadowDistance = BaseShadowDistance * AdaptiveResolution.ShadowFactor;   // no reallocation, cheap to change
            if (Mathf.Abs(a.renderScale - scale) < 0.001f && a.upscalingFilter == (scale < 0.99f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto)) return;
            a.renderScale = scale;
            a.upscalingFilter = scale < 0.99f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
            a.fsrOverrideSharpness = true;
            a.fsrSharpness = 0.85f;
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
            AdaptiveResolution.Tick();
            TaaTick();
            Spiegelungen.Tick();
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
            var p = Current();
            QualitySettings.lodBias = p.lodBias;
            foreach (var t in Terrain.activeTerrains)
            {
                t.treeDistance = p.treeDistance;
                t.heightmapPixelError = p.pixelError;
            }
            // trees cast shadows only in the nearer part of the shadow range: a tree's shadow 150 m away is a few pixels, but
            // 24 000 trees in the far cascades were most of the shadow casters (see docs/performance/MESSUNG.md)
            float treeShadow = DebugFloat("-dbgTreeShadowDist") >= 0f ? DebugFloat("-dbgTreeShadowDist") : p.treeShadow;
            TreeField.InstallAll(p.treeDistance, p.treeNear, Mathf.Min(treeShadow, p.shadowDistance));
            // test switch -dbgSoft 0 (hard sun shadows) or 1..3 (soft shadow filter low, medium, high)
            int soft = DebugArg("-dbgSoft");
            var sun = RenderSettings.sun;
            if (soft >= 0 && sun != null)
            {
                sun.shadows = soft == 0 ? LightShadows.Hard : LightShadows.Soft;
                var ld = sun.GetComponent<UniversalAdditionalLightData>();
                if (ld != null && soft > 0) ld.softShadowQuality = (SoftShadowQuality)soft;
            }
            else if (sun != null && Grafik2 && sun.TryGetComponent<UniversalAdditionalLightData>(out var sunData))
            {
                // Ultra and Cinematic: the widest soft shadow filter (smoother shadow edges, no stair steps on facades)
                sunData.softShadowQuality = Level >= 3 ? SoftShadowQuality.High : SoftShadowQuality.UsePipelineSettings;
            }
            if (Application.isPlaying && Grafik2) CrossFadeLods();
            AaActive = p.msaa >= 4 ? Aa.Msaa4 : p.msaa >= 2 && !p.smaa ? Aa.Msaa2 : p.aa;
            current = p;
            foreach (var cam in Camera.allCameras) ApplyCamera(cam);
            Spiegelungen.Apply(p.probeRes);
        }

        static Preset current;

        /// <summary>
        /// LOD groups switch with a short dithered cross-fade instead of a jump (no pop-in on the monument, the
        /// playgrounds' equipment, the drones), where all their shaders can dither (URP Lit and the city's own shaders
        /// can; a group with another shader keeps the hard switch, it would otherwise draw both versions at once).
        /// Under TAA the dither averages out into a smooth blend.
        /// </summary>
        static void CrossFadeLods()
        {
            int faded = 0;
            foreach (var g in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                if (g.fadeMode == LODFadeMode.CrossFade) { faded++; continue; }
                if (g.fadeMode != LODFadeMode.None || !CanDither(g)) continue;
                g.fadeMode = LODFadeMode.CrossFade;
                g.animateCrossFading = true;
                faded++;
            }
            LodCrossFades = faded;
        }

        /// <summary>LOD groups that blend over (for the benchmark report).</summary>
        public static int LodCrossFades { get; private set; }

        static bool CanDither(LODGroup g)
        {
            foreach (var lod in g.GetLODs())
                foreach (var r in lod.renderers)
                {
                    if (r == null) continue;
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || m.shader == null) continue;
                        if (!m.shader.keywordSpace.FindKeyword("LOD_FADE_CROSSFADE").isValid) return false;
                    }
                }
            return true;
        }

        /// <summary>
        /// The camera's part of the edge smoothing: post-process smoothing (FXAA, SMAA) or the temporal one (TAA,
        /// only without MSAA). MSAA itself is the pipeline's (ApplyPipeline). Look.Setup calls this too, so switching
        /// day and night keeps the choice.
        /// </summary>
        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null) return;
            var p = current;
            if (p.shadowRes == 0) p = Current();     // not applied yet
            bool taa = p.aa == Aa.Taa && p.msaa <= 1;
            data.antialiasing = taa ? AntialiasingMode.TemporalAntiAliasing
                              : p.smaa ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                              : p.aa == Aa.Fxaa || (p.aa == Aa.Auto && p.msaa < 2) ? AntialiasingMode.FastApproximateAntialiasing
                              : AntialiasingMode.None;
            data.antialiasingQuality = Grafik2 ? AntialiasingQuality.High : AntialiasingQuality.Medium;
            if (taa)
            {
                var t = data.taaSettings;
                t.quality = p.taaQuality;
                t.baseBlendFactor = TaaBlendStill;
                t.varianceClampScale = 0.9f;
                // a little sharpening against the softness of the averaged frames; textures one notch sharper
                t.contrastAdaptiveSharpening = TaaSharpen;
                t.mipBias = -0.4f;
                t.jitterScale = 1f;
                data.taaSettings = t;
            }
            taaCam = taa ? cam : null;
        }

        /// <summary>For tests and reports: the camera's edge smoothing and, under TAA, the share of the past frames and the sharpening.</summary>
        public static (string mode, float blend, float sharpen) CameraSmoothing(Camera cam)
        {
            var data = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
            if (data == null) return ("-", 0f, 0f);
            var t = data.taaSettings;
            return (data.antialiasing.ToString(), t.baseBlendFactor, t.contrastAdaptiveSharpening);
        }

        // Temporal smoothing in flight: the more the camera moves, the less of the old frames goes into the new one,
        // so a fast pass or a flick of the yaw stays sharp instead of smearing (URP's TAA itself keeps the same share
        // of the past at any speed). Still: 88 % of the past (smooth, calm edges); at 90 deg/s or 15 m/s: 72 %.
        const float TaaBlendStill = 0.88f, TaaBlendFast = 0.72f, TaaSharpen = 0.35f;
        static Camera taaCam;
        static Vector3 taaLastPos, taaLastFwd;
        static float taaMotion;

        static void TaaTick()
        {
            if (taaCam == null || !taaCam.isActiveAndEnabled) return;
            var tr = taaCam.transform;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float speed = (tr.position - taaLastPos).magnitude / dt;
            float turn = Vector3.Angle(tr.forward, taaLastFwd) / dt;
            taaLastPos = tr.position; taaLastFwd = tr.forward;
            if (speed > 400f || turn > 3000f || dt > 0.25f) speed = turn = 0f;   // a cut (restart, photo view): no motion to judge
            float m = Mathf.Clamp01(Mathf.Max(speed / 15f, turn / 90f));
            taaMotion = m > taaMotion ? m : Mathf.Lerp(taaMotion, m, 0.25f);   // quick to react, slow to calm down
            var data = taaCam.GetUniversalAdditionalCameraData();
            if (data == null || data.antialiasing != AntialiasingMode.TemporalAntiAliasing) return;
            var t = data.taaSettings;
            t.baseBlendFactor = Mathf.Lerp(TaaBlendStill, TaaBlendFast, taaMotion);
            t.varianceClampScale = Mathf.Lerp(0.9f, 0.7f, taaMotion);
            t.contrastAdaptiveSharpening = Mathf.Lerp(TaaSharpen, TaaSharpen + 0.2f, taaMotion);
            data.taaSettings = t;
        }
    }
}
