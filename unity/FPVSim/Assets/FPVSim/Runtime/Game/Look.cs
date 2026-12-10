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
            ca.postExposure.Override(-0.15f);
            ca.contrast.Override(8f);
            ca.saturation.Override(10f);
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
            DynamicGI.UpdateEnvironment();
            SkyReflection();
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
