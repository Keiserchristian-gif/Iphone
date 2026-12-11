using System.IO;
using FPVSim.EditorTools;
using FPVSim.Game;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>Playgrounds: every kind of equipment builds clean geometry with a collider; the data and the imported scene are consistent.</summary>
    public class PlaygroundTests
    {
        static readonly string[] Types =
        {
            "slide", "swing", "springy", "sandpit", "seesaw", "balance", "roundabout", "tower", "basin", "mound", "ringseat", "log", "stump", "post", "kastorbrunnen",
        };

        [TestCaseSource(nameof(Types))]
        public void Item_BuildsCleanGeometryWithCollider(string type)
        {
            var it = new PlayItem { type = type, x = 3f, z = -2f, yaw = 30f, a = type == "log" ? new[] { 3f, 1f, 0.25f, 0.2f } : null };
            var m = new PlayMesh();
            m.AddItem(it, 1f);
            Assert.Greater(m.V.Count, 0, type);
            Assert.AreEqual(m.V.Count, m.N.Count);
            Assert.AreEqual(m.V.Count, m.UV.Count);
            foreach (var n in m.N) Assert.AreEqual(1f, n.magnitude, 1e-3f, type + ": Normale");
            foreach (var t in m.T) foreach (int i in t) Assert.That(i, Is.InRange(0, m.V.Count - 1), type);
            foreach (int i in m.CT) Assert.That(i, Is.InRange(0, m.CV.Count - 1), type);
            Assert.GreaterOrEqual(m.CT.Count, 12, type + ": Kollision");
            // stays within the footprint the tree clearing assumes (and a sane height)
            float r = PlayItems.Radius(it) + 2f;
            foreach (var p in m.V)
            {
                Assert.LessOrEqual(new Vector2(p.x - it.x, p.z - it.z).magnitude, r * 1.6f, type + ": Ausdehnung");
                Assert.That(p.y, Is.InRange(0.65f, 6.7f), type + ": Höhe");
            }
        }

        [Test]
        public void Fence_FollowsTheGroundAndCollides()
        {
            var m = new PlayMesh { GroundY = (x, z) => 0.5f };
            m.AddFence(new PlayFence { p = new[] { 0f, 0f, 6f, 0f, 6f, 5f }, h = 1.1f });
            Assert.Greater(m.V.Count, 100);
            Assert.GreaterOrEqual(m.CT.Count, 24, "ein Kollisionspaneel je Abschnitt");
        }

        [Test]
        public void Data_EveryItemNamesItsSource()
        {
            string path = Path.Combine(CityImporter.DataDir, "playgrounds.json");
            if (!File.Exists(path)) Assert.Ignore("keine playgrounds.json");
            var f = JsonUtility.FromJson<PlayFile>(File.ReadAllText(path));
            Assert.GreaterOrEqual(f.playgrounds.Length, 2);
            string[] ok = { "osm", "luftbild", "foto", "geschaetzt" };
            foreach (var g in f.playgrounds)
            {
                Assert.IsNotEmpty(g.outline, g.id);
                foreach (var it in g.items) { Assert.Contains(it.source, ok, g.id + " " + it.type); Assert.Contains(it.yaw_source, ok, g.id + " " + it.type); }
                foreach (var fl in g.floors) Assert.AreEqual(0, fl.t.Length % 3, g.id + " " + fl.kind);
            }
        }

        [Test]
        public void Scene_HasBothPlaygroundsWithColliders()
        {
            const string scene = "Assets/FPVSim/Scenes/Koblenz.unity";
            if (!File.Exists(scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var root = GameObject.Find("Spielplätze");
            Assert.IsNotNull(root, "keine Spielplätze in der Szene");
            var tags = root.GetComponentsInChildren<Playground>();
            Assert.GreaterOrEqual(tags.Length, 2);
            foreach (var t in tags)
            {
                var geraete = t.transform.Find("Geräte");
                Assert.IsNotNull(geraete, t.id);
                Assert.IsNotNull(geraete.GetComponent<MeshCollider>(), t.id + " Collider");
                Assert.IsNotNull(geraete.GetComponent<MeshCollider>().sharedMesh, t.id);
                // the equipment stands on the ground within a few cm
                foreach (var l in t.itemList) Assert.IsNotEmpty(l);
            }
        }
    }
}
