using FPVSim.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FPVSim.Tests
{
    /// <summary>Grafik 2: graphics levels, edge smoothing choices and what the camera gets from them.</summary>
    public class GrafikTests
    {
        [Test]
        public void Levels_HaveUltraOnTop()
        {
            Assert.AreEqual(new[] { "Niedrig", "Mittel", "Hoch", "Ultra" }, Quality.Names);
        }

        [Test]
        public void EdgeSmoothing_EveryModeHasAName()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(Quality.Aa)).Length, Quality.AaNames.Length);
            Assert.AreEqual("Auto", Quality.AaNames[(int)Quality.Aa.Auto]);
            Assert.AreEqual("TAA", Quality.AaNames[(int)Quality.Aa.Taa]);
        }

        [Test]
        public void Hoch_SmoothsTemporallyWithoutMsaa()
        {
            if (Quality.AaChoice != Quality.Aa.Auto || Quality.Level != 2 || !Quality.Grafik2) Assert.Ignore("Kantenglättung oder Stufe im Editor verstellt");
            var go = new GameObject("Testkamera");
            try
            {
                var cam = go.AddComponent<Camera>();
                Quality.ApplyCamera(cam);
                var data = cam.GetUniversalAdditionalCameraData();
                Assert.AreEqual(AntialiasingMode.TemporalAntiAliasing, data.antialiasing);
                Assert.That(data.taaSettings.baseBlendFactor, Is.InRange(0.7f, 0.95f));
                Assert.That(data.taaSettings.contrastAdaptiveSharpening, Is.GreaterThan(0f));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
