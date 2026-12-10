using System.IO;
using FPVSim.EditorTools;
using FPVSim.Game;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>The Rheinseilbahn: cabins on a closed loop, clear of the ground and of their own towers and stations.</summary>
    public class SeilbahnTests
    {
        Gondeln Open()
        {
            const string scene = "Assets/FPVSim/Scenes/Koblenz.unity";
            if (!File.Exists(scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var root = GameObject.Find("Rheinseilbahn");
            Assert.IsNotNull(root, "keine Rheinseilbahn in der Szene");
            var g = root.GetComponent<Gondeln>();
            Assert.IsNotNull(g);
            g.Prepare();
            Physics.SyncTransforms();
            return g;
        }

        [Test]
        public void Cabins_RunOnAClosedLoop()
        {
            var g = Open();
            Assert.AreEqual(SeilbahnBuilder.Cabins, g.cabins.Length);
            float len = 0f;
            for (int i = 0; i < g.loop.Length; i++)
            {
                float d = Vector3.Distance(g.loop[i], g.loop[(i + 1) % g.loop.Length]);
                Assert.Less(d, 8f, $"Sprung in der Bahn bei Punkt {i}");
                len += d;
            }
            Assert.Greater(len, 1700f, "zwei Seilstrecken von gut 850 m");
            // one round trip takes several minutes
            Assert.Greater(g.Period, 400f);
            Assert.Less(g.Period, 1200f);
        }

        [Test]
        public void Cabins_StayClearOfGroundTowersAndStations()
        {
            var g = Open();
            var terrain = Terrain.activeTerrain;
            var bau = GameObject.Find("Stationen und Stützen").GetComponent<Collider>();
            for (float t = 0f; t < g.Period; t += 1f)
            {
                g.Sample(t, out var p, out var dir);
                dir.y = 0f;
                var rot = Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : Vector3.forward);
                float floor = p.y - SeilbahnBuilder.CabinDrop;
                float ground = terrain.SampleHeight(p) + terrain.transform.position.y;
                Assert.Greater(floor, ground + 0.8f, $"Kabine im Boden bei {p}");
                // cabin body and hanger, a little smaller than drawn
                var body = p + rot * new Vector3(0f, -(SeilbahnBuilder.CabinDrop - 1.35f), 0f);
                var hanger = p + rot * new Vector3(0f, -2.0f, 0f);
                foreach (var c in Physics.OverlapBox(body, new Vector3(1.2f, 1.25f, 1.9f), rot))
                    Assert.AreNotEqual(bau, c, $"Kabine stößt bei {p} an Station oder Stütze");
                foreach (var c in Physics.OverlapBox(hanger, new Vector3(0.1f, 1.9f, 0.15f), rot))
                    Assert.AreNotEqual(bau, c, $"Gehänge stößt bei {p} an Station oder Stütze");
            }
        }
    }
}
