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
            var tm = p.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var ca = p.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.15f);
            ca.contrast.Override(6f);
            ca.saturation.Override(8f);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.25f);
            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.18f);
            return p;
        }
    }
}
