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
            ca.postExposure.Override(0f);
            ca.contrast.Override(10f);
            ca.saturation.Override(8f);
            var wb = Get<WhiteBalance>(p);
            wb.temperature.Override(2f);
            // lift the deepest shadows a touch: on a laptop screen pure black under trees and cliffs reads as holes
            var lgg = Get<LiftGammaGain>(p);
            lgg.lift.Override(new Vector4(1f, 1f, 1f, 0.04f));
            var bloom = Get<Bloom>(p);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.25f);
            var vig = Get<Vignette>(p);
            vig.intensity.Override(0.18f);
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
        /// Light and sky at runtime, so the look can be tuned without re-importing the maps: a paler, hazier summer
        /// sky instead of the deep navy of the default procedural sky, warmer sun, haze matched to the horizon.
        /// </summary>
        static void Atmosphere()
        {
            var sky = RenderSettings.skybox;
            if (sky != null && sky.shader != null && sky.shader.name == "Skybox/Procedural")
            {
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
                sun.color = new Color(1f, 0.93f, 0.83f);
                sun.intensity = 1.45f;
                sun.shadowStrength = 0.8f;
            }
            RenderSettings.ambientIntensity = 1.2f;
            RenderSettings.fogColor = new Color(0.74f, 0.81f, 0.88f);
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
            probe.resolution = 128;
            probe.hdr = true;
            probe.importance = 0;
            probe.RenderProbe();
        }
    }
}
