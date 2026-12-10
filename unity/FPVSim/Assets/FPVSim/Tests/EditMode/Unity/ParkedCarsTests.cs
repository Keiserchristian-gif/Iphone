using System.IO;
using FPVSim.Game;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>The imported parked cars: drawn by one component, one collider each, standing on the ground.</summary>
    public class ParkedCarsTests
    {
        [Test]
        public void Koblenz_ParkedCarsHaveCollidersAndStandOnTheGround()
        {
            const string scene = "Assets/FPVSim/Scenes/Koblenz.unity";
            if (!File.Exists(scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var pc = Object.FindAnyObjectByType<ParkedCars>();
            Assert.IsNotNull(pc, "keine parkenden Autos");
            Assert.Greater(pc.Count, 500);
            var boxes = pc.GetComponentsInChildren<BoxCollider>();
            Assert.AreEqual(pc.Count, boxes.Length);
            Physics.SyncTransforms();
            int floating = 0;
            for (int i = 0; i < pc.Count; i++)
            {
                var p = new Vector3(pc.cars[i * 6], pc.cars[i * 6 + 1], pc.cars[i * 6 + 2]);
                GroundProbe.SurfaceHeight(p.x, p.z, false, out float g);   // the street surface (or terrain)
                if (p.y > g + 0.05f) floating++;
            }
            Assert.AreEqual(0, floating, "Autos schweben über dem Boden");
        }
    }
}
