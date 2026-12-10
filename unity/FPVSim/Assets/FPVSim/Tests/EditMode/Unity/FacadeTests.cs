using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using FPVSim.EditorTools;
using FPVSim.Game;

namespace FPVSim.Tests
{
    /// <summary>Facade styles, materials and the building details of step 4.</summary>
    public class FacadeTests
    {
        [Test]
        public void ExportedStyles_MatchFacadeGen()
        {
            var exported = CityImporter.ExportedFacadeStyles();
            if (exported == null) Assert.Ignore("city.json nicht gefunden");
            Assert.IsNotEmpty(exported, "city.json hat keine facade_styles");
            foreach (var e in exported)
            {
                var s = FacadeGen.Find(e.name);
                Assert.AreEqual(e.name, s.name, $"Stil {e.name} fehlt in FacadeGen.Styles");
                Assert.AreEqual(e.bays, s.bays, $"{e.name}: Fensterachsen");
                Assert.AreEqual(e.groundH, s.groundH, 1e-3f, $"{e.name}: Erdgeschosshöhe");
                Assert.AreEqual(e.floorH, s.floorH, 1e-3f, $"{e.name}: Geschosshöhe");
                Assert.AreEqual(e.winW, s.winW, 1e-3f, $"{e.name}: Fensterbreite");
                Assert.AreEqual(e.winH, s.winH, 1e-3f, $"{e.name}: Fensterhöhe");
            }
        }

        [Test]
        public void Koblenz_FacadesHaveDepthAndBuildingsHaveDetails()
        {
            const string scene = "Assets/FPVSim/Scenes/Koblenz.unity";
            if (!File.Exists(scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var root = GameObject.Find("Gebäude");
            Assert.IsNotNull(root);
            int facades = 0, details = 0;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                foreach (var m in mr.sharedMaterials)
                {
                    if (m == null || m.shader == null || m.shader.name != "FPVSim/Facade") continue;
                    facades++;
                    Assert.IsTrue(m.IsKeywordEnabled("_PARALLAXMAP"), $"{m.name}: Fenstertiefe (Parallax) aus");
                    Assert.IsNotNull(m.GetTexture("_ParallaxMap"), $"{m.name}: keine Tiefenkarte");
                }
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                var uv2 = new System.Collections.Generic.List<Vector2>();
                mesh.GetUVs(BuildingCheck.UvChannel, uv2);
                foreach (var k in uv2) if (k.y > BuildingCheck.KindDetail - 0.5f) { details++; break; }
            }
            Assert.Greater(facades, 0, "keine Fassade nutzt den FPVSim/Facade-Shader");
            Assert.Greater(details, 10, "kaum Kacheln mit Dachüberständen, Gauben, Schornsteinen …");
        }
    }
}
