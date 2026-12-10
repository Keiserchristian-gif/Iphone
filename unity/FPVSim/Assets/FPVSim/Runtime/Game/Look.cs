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
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;
        }

        // ---- sky: a 360° HDR panorama (Art/Sky, Poly Haven "Kloofendal 48d Partly Cloudy (Pure Sky)", CC0) ----
        /// <summary>Where the sun stands in the panorama: horizontal position 0..1 and height above the horizon.</summary>
        public const float SkySunU = 0.5952f, SunElevation = 47.9f;
        /// <summary>Heading the sunlight travels towards (the sun stands in the south-east, like the shadows in the aerial image).</summary>
        public const float SunYaw = -35f;
        public const float SkyExposure = 1.0f;
        /// <summary>The panorama's colour just above the horizon: haze and the sky below the horizon take it.</summary>
        public static readonly Color Horizon = new Color(0.45f, 0.485f, 0.585f);

        public static Quaternion SunRotation => Quaternion.Euler(SunElevation, SunYaw, 0f);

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

        public static void Apply(VolumeProfile p)
        {
            var tm = Get<Tonemapping>(p);
            tm.mode.Override(TonemappingMode.ACES);
            var ca = Get<ColorAdjustments>(p);
            ca.postExposure.Override(0.45f);    // ACES renders mid-tones darker than they are
            ca.contrast.Override(8f);
            ca.saturation.Override(10f);
            var wb = Get<WhiteBalance>(p);
            wb.temperature.Override(4f);
            // lift the deepest shadows a touch: on a laptop screen pure black under trees and cliffs reads as holes
            var lgg = Get<LiftGammaGain>(p);
            lgg.lift.Override(new Vector4(1f, 1f, 1f, 0.015f));
            var bloom = Get<Bloom>(p);
            bloom.threshold.Override(1.35f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.62f);
            var vig = Get<Vignette>(p);
            vig.intensity.Override(0.2f);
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
            Water.Setup();
        }

        /// <summary>
        /// Light and sky at runtime, so the look can be tuned without re-importing the maps: the panorama sky turned
        /// to the sun, warm sunlight, light from the sky, haze in the panorama's horizon colour, cloud shadows.
        /// </summary>
        static void Atmosphere()
        {
            var sky = RenderSettings.skybox;
            bool panorama = sky != null && sky.shader != null && sky.shader.name == "FPVSim/Himmel";
            if (panorama)
            {
                sky = new Material(sky) { name = "Himmel (Laufzeit)" };
                ApplySky(sky);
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
                sun.color = new Color(1f, 0.945f, 0.86f);
                sun.intensity = 1.4f;       // sun to sky as measured in the panorama (about 2 : 1 on level ground)
                sun.shadowStrength = 0.88f;
                if (panorama)
                {
                    sun.transform.rotation = SunRotation;
                    if (Application.isPlaying && sun.GetComponent<Wolkenschatten>() == null)
                        sun.gameObject.AddComponent<Wolkenschatten>();
                }
            }
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = panorama ? 1.0f : 1.2f;
            RenderSettings.reflectionIntensity = 1f;

            // haze: a full-screen pass with height where the renderer has it, the built-in distance fog otherwise
            var haze = panorama ? Horizon * SkyExposure : new Color(0.74f, 0.81f, 0.88f);
            RenderSettings.fogColor = haze.gamma;   // colours set from code are read as sRGB
            Shader.SetGlobalVector("_DunstColor", haze);
            Shader.SetGlobalVector("_DunstSunColor", new Vector4(1.05f, 0.93f, 0.76f, 0.55f));
            // density at river level: a tenth of the view is gone after 480 m, half after 3 km; thinner with height
            Shader.SetGlobalVector("_DunstParams", new Vector4(0.00022f, 1f / 420f, 2f, 0.93f));
            var toSun = sun != null ? -sun.transform.forward : Vector3.up;
            Shader.SetGlobalVector("_DunstSunDir", toSun);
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
            if (Object.FindAnyObjectByType<ReflectionProbe>() != null) return;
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
