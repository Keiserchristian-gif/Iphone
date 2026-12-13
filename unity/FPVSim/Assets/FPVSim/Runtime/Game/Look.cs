using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FPVSim.Game
{
    /// <summary>Camera and post-processing defaults shared by the game, the scene builders and the screenshot tool.</summary>
    public static class Look
    {
        /// <summary>URP cameras created from code have post-processing off; without it there is no tonemapping and bright stone clips to white.</summary>
        public static void Setup(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            Quality.ApplyCamera(cam);     // the edge smoothing of the graphics preset (or of the menu)
            InitNight();
            data.requiresColorOption = Night ? CameraOverrideOption.On : CameraOverrideOption.Off;
        }

        // ---- sky: a 360° HDR panorama (Art/Sky, Poly Haven "Kloofendal 48d Partly Cloudy (Pure Sky)", CC0) ----
        /// <summary>Where the sun stands in the panorama: horizontal position 0..1 and height above the horizon.</summary>
        public const float SkySunU = 0.5952f, PanoramaSunElevation = 47.9f;
        /// <summary>Heading the sunlight travels towards (the sun stands in the south-east, like the shadows in the aerial image).</summary>
        public const float PanoramaSunYaw = -35f;
        /// <summary>
        /// The sun's height and heading now: by default where the panorama shows it. A later time-of-day cycle sets
        /// them with SetSun (the panorama turns with the heading; its painted sun keeps its own height).
        /// </summary>
        public static float SunElevation { get; private set; } = PanoramaSunElevation;
        public static float SunYaw { get; private set; } = PanoramaSunYaw;

        /// <summary>Moves the sun (degrees above the horizon, heading of its light) and relights sky, ambient light and haze.</summary>
        public static void SetSun(float elevation, float yaw)
        {
            SunElevation = Mathf.Clamp(elevation, -10f, 90f);
            SunYaw = yaw;
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Rotation")) ApplySky(RenderSettings.skybox);
            RefreshAmbient();
        }
        public const float SkyExposure = 1.0f;
        /// <summary>The panorama's colour just above the horizon: haze and the sky below the horizon take it.</summary>
        public static readonly Color Horizon = new Color(0.45f, 0.485f, 0.585f);
        /// <summary>The haze at night: the warm glow of the city over the horizon (linear light).</summary>
        public static readonly Color NightHaze = new Color(0.105f, 0.075f, 0.090f);

        public static Quaternion SunRotation => Quaternion.Euler(SunElevation, SunYaw, 0f);

        // ---- night: the same world lit by the moon, windows, lamps and car lights ----
        const string NightKey = "fpvsim.night";
        static bool nightInit;
        /// <summary>True while the night look is on. Chosen in the menu (saved), with N, or with -night / -day on the command line.</summary>
        public static bool Night { get; private set; }
        /// <summary>Heading the moonlight travels towards and its height: the moon stands in the north-west over the Moselle.</summary>
        public const float MoonYaw = 150f, MoonElevation = 36f;
        public static Quaternion MoonRotation => Quaternion.Euler(MoonElevation, MoonYaw, 0f);

        static void InitNight()
        {
            if (nightInit) return;
            nightInit = true;
            Night = PlayerPrefs.GetInt(NightKey, 0) == 1;
            foreach (var a in System.Environment.GetCommandLineArgs())
            {
                if (a == "-night") Night = true;
                else if (a == "-day") Night = false;
            }
        }

        /// <summary>Day or night at runtime: light, sky, haze, colour grading and the glow of windows and lamps follow.</summary>
        public static void SetNight(bool on, bool save = true)
        {
            InitNight();
            Night = on;
            if (save) PlayerPrefs.SetInt(NightKey, on ? 1 : 0);
            RefreshAmbient();
            foreach (var cam in Camera.allCameras) Setup(cam);
        }

        /// <summary>Turns the panorama so that its sun stands where the sunlight comes from.</summary>
        public static float SkyRotation
        {
            get
            {
                var toSun = -(SunRotation * Vector3.forward);
                float world = Mathf.Atan2(toSun.z, toSun.x) * Mathf.Rad2Deg;
                float inPanorama = 360f * (0.5f - SkySunU);
                return Mathf.Repeat(world - inPanorama, 360f);
            }
        }

        public static void ApplySky(Material sky)
        {
            sky.SetFloat("_Exposure", SkyExposure);
            sky.SetFloat("_Rotation", SkyRotation);
            sky.SetVector("_GroundColor", Horizon * SkyExposure);   // linear light, hence a vector
        }

        /// <summary>Filmic look: ACES tonemapping, a little contrast, soft bloom on bright highlights.</summary>
        public static VolumeProfile CreateProfile()
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            Apply(p);
            return p;
        }

        /// <summary>
        /// A value of the Grafik 2 look, or a test value from the command line ("-lkSun 1.7"): the look can be
        /// tuned on photo runs without a new build. Only values from 0 up can be given this way.
        /// </summary>
        static float Tune(string name, float value)
        {
            float v = Quality.DebugFloat("-lk" + name);
            return v >= 0f ? v : value;
        }

        public static void Apply(VolumeProfile p)
        {
            InitNight();
            if (Quality.Grafik2) { if (Night) ApplyNight2(p); else ApplyDay2(p); return; }
            OldLook(p);
            if (Night) { ApplyNight(p); return; }
            var tm = Get<Tonemapping>(p);
            tm.mode.Override(TonemappingMode.ACES);
            var ca = Get<ColorAdjustments>(p);
            ca.postExposure.Override(0.45f);    // ACES renders mid-tones darker than they are
            ca.contrast.Override(8f);
            ca.saturation.Override(10f);
            ca.colorFilter.Override(Color.white);
            var wb = Get<WhiteBalance>(p);
            wb.temperature.Override(4f);
            wb.tint.Override(0f);
            // lift the deepest shadows a touch: on a laptop screen pure black under trees and cliffs reads as holes
            var lgg = Get<LiftGammaGain>(p);
            lgg.lift.Override(new Vector4(1f, 1f, 1f, 0.015f));
            var bloom = Get<Bloom>(p);
            bloom.threshold.Override(1.35f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.62f);
            bloom.tint.Override(Color.white);
            var vig = Get<Vignette>(p);
            vig.intensity.Override(0.2f);
        }

        /// <summary>Night grading: lifted exposure, rich colour, a warm cast, strong soft bloom so lamps and windows glow.</summary>
        static void ApplyNight(VolumeProfile p)
        {
            var tm = Get<Tonemapping>(p);
            tm.mode.Override(TonemappingMode.ACES);
            var ca = Get<ColorAdjustments>(p);
            ca.postExposure.Override(1.05f);
            ca.contrast.Override(14f);
            ca.saturation.Override(24f);
            ca.colorFilter.Override(new Color(1f, 0.96f, 0.93f));
            var wb = Get<WhiteBalance>(p);
            wb.temperature.Override(9f);
            wb.tint.Override(4f);
            var lgg = Get<LiftGammaGain>(p);      // shadows lean a little towards violet, so the dark is not flat grey
            lgg.lift.Override(new Vector4(1.0f, 1.0f, 1.02f, 0.0f));
            var bloom = Get<Bloom>(p);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.88f, 0.75f));
            var vig = Get<Vignette>(p);
            vig.intensity.Override(0.32f);
        }

        /// <summary>What Grafik 2 adds to the profile is switched off again for the former look (-dbgGrafik 0).</summary>
        static void OldLook(VolumeProfile p)
        {
            if (p.TryGet<ShadowsMidtonesHighlights>(out var smh)) smh.active = false;
            if (p.TryGet<Bloom>(out var b)) { b.dirtTexture.overrideState = false; b.dirtIntensity.overrideState = false; b.highQualityFiltering.overrideState = false; }
            if (p.TryGet<Vignette>(out var v)) v.smoothness.overrideState = false;
        }

        /// <summary>
        /// Grafik 2, day: like a drone camera on a clear day. Stronger sun against the sky light (Atmosphere), so
        /// shadows have depth; natural contrast, colour a little richer, cool shadows and warm light very slightly
        /// apart; bloom only on real highlights (sun, glints on glass and water) with a faint lens dirt.
        /// </summary>
        static void ApplyDay2(VolumeProfile p)
        {
            Get<Tonemapping>(p).mode.Override(TonemappingMode.ACES);
            var ca = Get<ColorAdjustments>(p);
            ca.postExposure.Override(Tune("Exp", 0.5f));
            ca.contrast.Override(Tune("Con", 12f));
            ca.saturation.Override(Tune("Sat", 8f));
            ca.colorFilter.Override(Color.white);
            var wb = Get<WhiteBalance>(p);
            wb.temperature.Override(Tune("Temp", 2f));
            wb.tint.Override(Tune("Tint", 1f));
            var lgg = Get<LiftGammaGain>(p);
            lgg.lift.Override(new Vector4(1f, 1f, 1f, Tune("Lift", 0.01f)));
            var smh = Get<ShadowsMidtonesHighlights>(p);
            smh.active = true;
            float split = Tune("Split", 1f);
            smh.shadows.Override(new Vector4(1f - 0.02f * split, 1f, 1f + 0.04f * split, 0f));
            smh.highlights.Override(new Vector4(1f + 0.03f * split, 1f + 0.005f * split, 1f - 0.03f * split, 0f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            var bloom = Get<Bloom>(p);
            bloom.threshold.Override(Tune("BloomTh", 1.1f));
            bloom.intensity.Override(Tune("Bloom", 0.28f));
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(Color.white);
            bloom.highQualityFiltering.Override(true);
            bloom.dirtTexture.Override(LensDirt);
            bloom.dirtIntensity.Override(Tune("Dirt", 1.2f));
            var vig = Get<Vignette>(p);
            vig.intensity.Override(Tune("Vig", 0.18f));
            vig.smoothness.Override(0.45f);
        }

        /// <summary>
        /// Grafik 2, night: the night look as before (the player's favourite), with the lens dirt lighting up
        /// around lamps and a touch more depth in the darkest parts.
        /// </summary>
        static void ApplyNight2(VolumeProfile p)
        {
            ApplyNight(p);
            var ca = Get<ColorAdjustments>(p);
            ca.postExposure.Override(Tune("NExp", 1.05f));
            ca.contrast.Override(Tune("NCon", 14f));
            ca.saturation.Override(Tune("NSat", 24f));
            var smh = Get<ShadowsMidtonesHighlights>(p);
            smh.active = false;
            var bloom = Get<Bloom>(p);
            bloom.intensity.Override(Tune("NBloom", 0.85f));
            bloom.highQualityFiltering.Override(true);
            bloom.dirtTexture.Override(LensDirt);
            bloom.dirtIntensity.Override(Tune("NDirt", 1.5f));
        }

        static Texture2D lensDirt;
        /// <summary>
        /// Faint smudges and dust on the lens (procedural): only seen where bloom is, i.e. around the sun, glints
        /// and lamps. 512 x 288, mostly black.
        /// </summary>
        static Texture2D LensDirt
        {
            get
            {
                if (lensDirt != null) return lensDirt;
                const int W = 512, H = 288;
                var px = new Color32[W * H];
                var acc = new float[W * H];
                var rnd = new System.Random(1913);
                // soft smudges of different size, a few brighter dust specks and two wipe marks
                for (int k = 0; k < 70; k++)
                {
                    float cx = (float)rnd.NextDouble() * W, cy = (float)rnd.NextDouble() * H;
                    bool speck = k >= 52;
                    float r = speck ? 2f + (float)rnd.NextDouble() * 4f : 14f + (float)rnd.NextDouble() * 46f;
                    float a = speck ? 0.35f + 0.4f * (float)rnd.NextDouble() : 0.06f + 0.12f * (float)rnd.NextDouble();
                    int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(W - 1, (int)(cx + r));
                    int y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(H - 1, (int)(cy + r));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                            if (d < 1f) acc[y * W + x] += a * (1f - d * d) * (speck ? 1f : 0.6f + 0.4f * d);   // smudges: a little brighter at the rim
                        }
                }
                for (int k = 0; k < 2; k++)
                {
                    float y0 = H * (0.25f + 0.5f * (float)rnd.NextDouble()), slope = -0.3f + 0.6f * (float)rnd.NextDouble();
                    for (int x = 0; x < W; x++)
                    {
                        float yc = y0 + slope * (x - W * 0.5f);
                        for (int dy = -10; dy <= 10; dy++)
                        {
                            int y = (int)yc + dy;
                            if (y < 0 || y >= H) continue;
                            acc[y * W + x] += 0.05f * (1f - Mathf.Abs(dy) / 10f) * (0.5f + 0.5f * Mathf.Sin(x * 0.05f + k));
                        }
                    }
                }
                for (int i = 0; i < acc.Length; i++)
                {
                    byte v = (byte)Mathf.Clamp(acc[i] * 255f, 0f, 255f);
                    px[i] = new Color32(v, v, (byte)Mathf.Min(255, v + v / 12), 255);
                }
                lensDirt = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Linsenschmutz", wrapMode = TextureWrapMode.Clamp };
                lensDirt.SetPixels32(px);
                lensDirt.Apply(false, true);
                return lensDirt;
            }
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (p.TryGet<T>(out var c)) return c;
            return p.Add<T>(true);
        }

        /// <summary>Ambient light from the sky is only computed when asked; without it shadows turn black-blue.</summary>
        public static void RefreshAmbient()
        {
            Atmosphere();
            DynamicGI.UpdateEnvironment();
            SkyReflection();
            Spiegelungen.Refresh();
            Water.Setup();
            Strahler.Ensure();
        }

        /// <summary>
        /// Light and sky at runtime, so the look can be tuned without re-importing the maps: the panorama sky turned
        /// to the sun, warm sunlight, light from the sky, haze in the panorama's horizon colour, cloud shadows.
        /// </summary>
        static void Atmosphere()
        {
            InitNight();
            bool night = Night;
            var sky = RenderSettings.skybox;
            bool panorama = sky != null && sky.shader != null && sky.shader.name == "FPVSim/Himmel";
            if (panorama)
            {
                if (sky.name != "Himmel (Laufzeit)") sky = new Material(sky) { name = "Himmel (Laufzeit)" };
                ApplySky(sky);
                sky.SetFloat("_Night", night ? 1f : 0f);
                var toMoon = -(MoonRotation * Vector3.forward);
                sky.SetVector("_MoonDir", new Vector4(toMoon.x, toMoon.y, toMoon.z, 0f));
                if (night) sky.SetVector("_GroundColor", NightHaze);
                RenderSettings.skybox = sky;
            }
            else if (sky != null && sky.shader != null && sky.shader.name == "Skybox/Procedural")
            {
                // maps imported before the panorama sky
                sky = new Material(sky) { name = "Himmel (Laufzeit)" };
                sky.SetFloat("_AtmosphereThickness", 1.05f);
                sky.SetFloat("_Exposure", 1.25f);
                sky.SetColor("_SkyTint", new Color(0.42f, 0.5f, 0.66f));
                sky.SetColor("_GroundColor", new Color(0.62f, 0.66f, 0.7f));
                sky.SetFloat("_SunSize", 0.04f);
                RenderSettings.skybox = sky;
            }
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                if (night)
                {
                    // the sun light becomes the moon: cool and dim, still casting soft shadows
                    sun.color = new Color(0.58f, 0.68f, 1f);
                    sun.intensity = 0.40f;
                    sun.shadowStrength = 0.7f;
                    sun.transform.rotation = MoonRotation;
                }
                else if (Quality.Grafik2)
                {
                    // Grafik 2: the sun a little stronger and warmer against the sky (about 2.6 : 1 on level ground,
                    // the panorama's sky is partly cloudy), shadows nearly as deep as the sky light makes them
                    sun.color = new Color(1f, Tune("SunG", 0.935f), Tune("SunB", 0.835f));
                    sun.intensity = Tune("Sun", 1.65f);
                    sun.shadowStrength = Tune("Shadow", 0.95f);
                    if (panorama) sun.transform.rotation = SunRotation;
                }
                else
                {
                    sun.color = new Color(1f, 0.945f, 0.86f);
                    sun.intensity = 1.4f;       // sun to sky as measured in the panorama (about 2 : 1 on level ground)
                    sun.shadowStrength = 0.88f;
                    if (panorama) sun.transform.rotation = SunRotation;
                }
                if (panorama && Application.isPlaying)
                {
                    var cs = sun.GetComponent<Wolkenschatten>();
                    if (cs == null && !night) cs = sun.gameObject.AddComponent<Wolkenschatten>();
                    if (cs != null) cs.enabled = !night;      // clouds cast no visible shadows in the moonlight
                }
            }
            if (night)
            {
                // warm ground bounce and cool sky: the dark has colour, shadows are not flat blue
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.09f, 0.12f, 0.22f);
                RenderSettings.ambientEquatorColor = new Color(0.19f, 0.14f, 0.13f);
                RenderSettings.ambientGroundColor = new Color(0.16f, 0.09f, 0.06f);
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.reflectionIntensity = 0.7f;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = panorama ? (Quality.Grafik2 ? Tune("Amb", 0.9f) : 1.0f) : 1.2f;
                RenderSettings.reflectionIntensity = 1f;
            }
            Shader.SetGlobalFloat("_Night", night ? 1f : 0f);

            // haze: a full-screen pass with height where the renderer has it, the built-in distance fog otherwise
            var haze = night ? NightHaze : panorama ? Horizon * SkyExposure : new Color(0.74f, 0.81f, 0.88f);
            RenderSettings.fogColor = haze.gamma;   // colours set from code are read as sRGB
            Shader.SetGlobalVector("_DunstColor", haze);
            Shader.SetGlobalVector("_DunstSunColor", night ? new Vector4(0.30f, 0.34f, 0.62f, 0.35f) : new Vector4(1.05f, 0.93f, 0.76f, 0.55f));
            // density at river level: a tenth of the view is gone after 480 m, half after 3 km; thinner with height
            Shader.SetGlobalVector("_DunstParams", night ? new Vector4(0.00030f, 1f / 380f, 2f, 0.9f) : new Vector4(0.00022f, 1f / 420f, 2f, 0.93f));
            var toSun = sun != null ? -sun.transform.forward : Vector3.up;
            Shader.SetGlobalVector("_DunstSunDir", toSun);
            // Grafik 2: aerial perspective, the middle distance turns bluer before it fades into the horizon's haze
            Shader.SetGlobalVector("_DunstBlau", new Vector4(night || !Quality.Grafik2 ? 0f : Tune("Blau", 1f), 0f, 0f, 0f));
            // where the land ends (the Umland's border) it dissolves into the haze over the last 900 m
            var world = new Vector4(0f, 0f, 1e7f, 1e7f);
            var umland = GameObject.Find("Umland");
            if (umland != null)
            {
                var rs = umland.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    world = new Vector4(b.center.x, b.center.z, b.extents.x, b.extents.z);
                }
            }
            Shader.SetGlobalVector("_DunstWorld", world);
            Shader.SetGlobalVector("_DunstEdge", new Vector4(900f, 0f, 0f, 0f));
            RenderSettings.fog = !Quality.HazePassActive;

            // colour grading from code too (v.profile is a per-scene copy, the asset stays untouched)
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!v.isGlobal || v.sharedProfile == null) continue;
                // a profile rebuilt earlier in the same editor session can still list destroyed overrides;
                // cloning those throws, and that must never stop the sim from starting
                v.sharedProfile.components.RemoveAll(c => c == null);
                try { Apply(v.profile); }
                catch (System.Exception e) { Debug.LogWarning("FPV Sim: Farbkorrektur übersprungen – " + e.Message); }
            }
        }

        /// <summary>
        /// The built app has no baked lighting data, so its default reflection is black and the river looks like dark
        /// grass. One realtime probe that sees only the sky, rendered once, gives water and glass their sky reflection.
        /// </summary>
        static void SkyReflection()
        {
            var existing = Object.FindAnyObjectByType<ReflectionProbe>();
            if (existing != null) { existing.RenderProbe(); return; }     // day and night: mirror the sky that is up now
            var go = new GameObject("Himmelsspiegelung");
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(20000f, 4000f, 20000f);
            probe.cullingMask = 0;            // sky only: cheap, and no city mirrored at the wrong place
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.resolution = 256;      // the clouds mirror in river and windows
            probe.hdr = true;
            probe.importance = 0;
            probe.RenderProbe();
        }
    }
}
