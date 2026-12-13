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
        public void Levels_AreTheFiveProfiles_SavedNumbersKeepTheirMeaning()
        {
            // 0..2 were Niedrig, Mittel, Hoch: a saved level stays the same profile under its new name
            Assert.AreEqual(new[] { "Performance", "Balanced", "High", "Ultra", "Cinematic" }, Quality.Names);
            Assert.AreEqual(4, Quality.CinematicLevel);
        }

        [Test]
        public void Sun_StartsWhereThePanoramaShowsIt()
        {
            float e = Look.SunElevation, y = Look.SunYaw;
            Assert.AreEqual(Look.PanoramaSunElevation, e, 0.001f);
            var q = Look.SunRotation;
            Assert.AreEqual(Quaternion.Euler(e, y, 0f), q);
        }

        [Test]
        public void EdgeSmoothing_EveryModeHasAName()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(Quality.Aa)).Length, Quality.AaNames.Length);
            Assert.AreEqual("Auto", Quality.AaNames[(int)Quality.Aa.Auto]);
            Assert.AreEqual("TAA", Quality.AaNames[(int)Quality.Aa.Taa]);
        }

        [Test]
        public void High_SmoothsTemporallyWithoutMsaa()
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
