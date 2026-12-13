using System.Collections.Generic;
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
            var cabin = g.cabins[0].transform;
            var carriage = g.carriages[0];
            // the cabin's own colliders (body and hanger), not the carriage's: that runs on the ropes and rails by design
            var own = new List<Collider>();
            foreach (var c in cabin.GetComponentsInChildren<Collider>())
                if (!c.transform.IsChildOf(carriage)) own.Add(c);
            Assert.GreaterOrEqual(own.Count, 2, "Kabine ohne Kollider");
            for (float t = 0f; t < g.Period; t += 1f)
            {
                g.Pose(t, out var joint, out var rot, out _);
                cabin.SetPositionAndRotation(joint, rot);
                Physics.SyncTransforms();
                float floor = joint.y - (SeilbahnBuilder.CabinDrop - SeilbahnBuilder.HingeDown);
                float ground = terrain.SampleHeight(joint) + terrain.transform.position.y;
                Assert.Greater(floor, ground + 0.8f, $"Kabine im Boden bei {joint}");
                foreach (var c in own)
                    if (Physics.ComputePenetration(c, c.transform.position, c.transform.rotation, bau, bau.transform.position, bau.transform.rotation,
                                                   out _, out float depth))
                        Assert.Less(depth, 0.05f, $"{c.name} stößt bei {joint} um {depth:0.00} m an Station oder Stütze");
            }
        }

        [Test]
        public void Cabins_KeepEvenSpacing()
        {
            var g = Open();
            int n = g.cabins.Length;
            // on the open line the cabins follow one another every period/n seconds, at line speed
            float gap = g.Period / n;
            Assert.Greater(gap, 25f, "Abstand zu klein");
            Assert.Less(gap, 50f, "Abstand zu groß");
            g.PlaceAt(0f);
            for (int i = 0; i < n; i++)
                Assert.AreEqual(gap, g.CabinTime((i + 1) % n, 0f) - g.CabinTime(i, 0f) + (i + 1 == n ? g.Period : 0f), 0.01f);
        }

        [Test]
        public void Cabins_HaveLevelsOfDetailAndTightColliders()
        {
            var g = Open();
            var cabin = g.cabins[0].gameObject;
            var lg = cabin.GetComponent<LODGroup>();
            Assert.IsNotNull(lg, "keine LODGroup an der Kabine");
            var lods = lg.GetLODs();
            Assert.AreEqual(3, lods.Length);
            int Tris(LOD l) { int s = 0; foreach (var r in l.renderers) if (r != null) s += r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3; return s; }
            Assert.Greater(Tris(lods[0]), 20000, "Nahstufe zu grob");
            Assert.Less(Tris(lods[2]), 3000, "Fernstufe zu fein");

            // the cabin model stands upright, long along the travel, its floor 4.7 m under the joint, the hanger outward (+x)
            var body = cabin.transform.Find("Kabine_L0").GetComponent<MeshFilter>().sharedMesh;
            var b = body.bounds;
            Assert.Greater(b.size.z, b.size.x + 1f, "Kabine liegt quer zur Fahrt");
            Assert.AreEqual(-(SeilbahnBuilder.CabinDrop - SeilbahnBuilder.HingeDown), b.min.y, 0.1f, "Kabinenboden nicht 4,7 m unter dem Gelenk");
            Assert.Less(b.max.y, 0.4f);
            float sx = 0f; int k = 0;
            foreach (var v in body.vertices) if (v.y < -1.0f && v.y > -1.5f) { sx += v.x; k++; }
            Assert.Greater(k, 0);
            Assert.Greater(sx / k, 0.5f, "Gehänge hängt nicht nach außen");

            // no oversized invisible colliders: each fits in the cabin's own size
            foreach (var c in cabin.GetComponentsInChildren<Collider>())
            {
                var e = c.bounds.extents;
                Assert.Less(Mathf.Max(e.x, e.z), 2.6f, $"{c.name} zu groß");
                Assert.Less(e.y, 1.6f, $"{c.name} zu hoch");
            }
            foreach (var cc in Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None))
                if (cc.name == "Tragseil" || cc.name == "Zugseil")
                    Assert.LessOrEqual(cc.radius, 0.1f, "Seilkollider zu dick");
        }
    }
}
