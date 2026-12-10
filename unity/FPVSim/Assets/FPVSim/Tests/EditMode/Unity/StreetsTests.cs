using System.IO;
using System.Linq;
using FPVSim.Game;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>The imported streets (tools/citypipeline/streets.py): surfaces, bridges, furniture, traffic on the decks.</summary>
    public class StreetsTests
    {
        const string Scene = "Assets/FPVSim/Scenes/Koblenz.unity";

        static void Open()
        {
            if (!File.Exists(Scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            Physics.SyncTransforms();
        }

        [Test]
        public void Koblenz_StreetTilesHaveColliders()
        {
            Open();
            var root = GameObject.Find(GroundProbe.StreetRoot);
            Assert.IsNotNull(root, "keine Straßen");
            Assert.Greater(root.transform.childCount, 50);
            foreach (Transform t in root.transform)
            {
                var mc = t.GetComponent<MeshCollider>();
                Assert.IsNotNull(mc, t.name + " ohne Collider");
                Assert.IsNotNull(mc.sharedMesh);
            }
            // the Rhine-side road by the Deutsches Eck: a street surface a few centimetres above the terrain
            int onStreet = 0, n = 0;
            for (float x = -800; x <= -100; x += 7.3f)
                for (float z = -900; z <= -100; z += 7.9f)
                {
                    n++;
                    if (GroundProbe.SurfaceHeight(x, z, false, out float y))
                    {
                        var t = Terrain.activeTerrain;
                        float g = t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y;
                        Assert.Less(Mathf.Abs(y - g), 0.6f, $"Straße bei {x:F0}/{z:F0} liegt {y - g:F2} m über dem Gelände");
                        onStreet++;
                    }
                }
            Assert.Greater(onStreet, n / 10, "kaum Straßenflächen in der Altstadt");
        }

        [Test]
        public void Koblenz_BridgesStandAboveTheRivers()
        {
            Open();
            var root = GameObject.Find(GroundProbe.BridgeRoot);
            Assert.IsNotNull(root, "keine Brücken");
            Assert.GreaterOrEqual(root.transform.childCount, 3);
            foreach (Transform t in root.transform) Assert.IsNotNull(t.GetComponent<MeshCollider>(), t.name + " ohne Collider");
            Assert.IsTrue(root.GetComponentsInChildren<Transform>().Any(t => t.name == "Balduinbrücke"), "Balduinbrücke fehlt");
            // middle of the Balduinbrücke over the Moselle, middle of the Pfaffendorfer Brücke over the Rhine
            var terrain = Terrain.activeTerrain;
            foreach (var (x, z) in new[] { (-956f, -20f), (-160f, -1272f) })
            {
                Assert.IsTrue(GroundProbe.SurfaceHeight(x, z, true, out float deck), $"keine Brücke bei {x}/{z}");
                float g = terrain.SampleHeight(new Vector3(x, 0, z)) + terrain.transform.position.y;
                Assert.Greater(deck - g, 6f, $"Brücke bei {x}/{z} zu niedrig");
            }
            // the traffic drives on the decks, not on the water
            var traffic = Object.FindAnyObjectByType<Traffic>();
            Assert.IsNotNull(traffic);
            int bridges = 0;
            foreach (var r in traffic.data.roads)
            {
                if (!r.bridge || r.pts.Length < 3) continue;
                var mid = r.pts[r.pts.Length / 2];
                float g = terrain.SampleHeight(mid) + terrain.transform.position.y;
                if (mid.y - g > 4f) bridges++;
                // the deck surface nearest to the lane (the highest hit can be a parapet next to a footway)
                float best = float.MaxValue;
                foreach (var h in Physics.RaycastAll(new Vector3(mid.x, mid.y + 30f, mid.z), Vector3.down, 80f))
                    if (GroundProbe.IsStreet(h.collider)) best = Mathf.Min(best, Mathf.Abs(h.point.y - mid.y));
                Assert.Less(best, 0.8f, $"Fahrspur ({r.kind}) bei {mid.x:F0}/{mid.z:F0} nicht auf der Brücke");
            }
            Assert.Greater(bridges, 2, "keine Straße auf einer Brücke");
        }

        [Test]
        public void Koblenz_StreetFurnitureHasColliders()
        {
            Open();
            var sp = Object.FindAnyObjectByType<StreetProps>();
            Assert.IsNotNull(sp, "keine Stadtmöbel");
            Assert.Greater(sp.Count, 1500);
            Assert.AreEqual(sp.Count, sp.transform.childCount);
            foreach (Transform t in sp.transform) Assert.IsNotNull(t.GetComponent<BoxCollider>(), t.name + " ohne Collider");
            // every model builds and has geometry
            for (int k = 0; k < StreetProps.KindCount; k++)
            {
                var m = StreetProps.Build((StreetProps.Kind)k, out var slots);
                Assert.Greater(m.vertexCount, 8, ((StreetProps.Kind)k).ToString());
                Assert.AreEqual(m.subMeshCount, slots.Length);
                Object.DestroyImmediate(m);
            }
        }
    }
}
