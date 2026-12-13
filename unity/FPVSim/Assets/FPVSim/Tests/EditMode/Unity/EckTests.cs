using System.IO;
using FPVSim.EditorTools;
using FPVSim.Game;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>The Deutsches Eck's grounds (Editor/EckAnlage.cs) and the monument's inscriptions (Editor/Inschrift.cs).</summary>
    public class EckTests
    {
        const string Scene = "Assets/FPVSim/Scenes/Koblenz.unity";
        // the nose's apex (eck.json: nose centre 8.96/38.05, radius 9.6; the apex lies between the two quays' directions)
        static readonly Vector2 NoseCentre = new Vector2(8.96f, 38.05f), Apex = new Vector2(0.557f, 0.830f);
        const float NoseR = 9.6f;

        static void Open()
        {
            if (!File.Exists(Scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            Physics.SyncTransforms();
        }

        static bool Down(Vector2 p, out RaycastHit hit) =>
            Physics.Raycast(new Vector3(p.x, 60f, p.y), Vector3.down, out hit, 80f, ~0, QueryTriggerInteraction.Ignore);

        [Test]
        public void Inschrift_LinesFitTheirFields()
        {
            // the band's line in letter heights: 19.6 m / 0.77 m letters leave room for about 25
            float w = Inschrift.LineWidth("WILHELM DEM GROSSEN");
            Assert.Greater(w, 10f);
            Assert.Less(w, 22f);
        }

        [Test]
        public void Koblenz_EckHasQuayCopingAndNoInvisibleLedge()
        {
            Open();
            var go = GameObject.Find(EckAnlage.RootName);
            Assert.IsNotNull(go, "Eck-Anlage fehlt");
            var mc = go.GetComponent<MeshCollider>();
            Assert.IsNotNull(mc); Assert.IsNotNull(mc.sharedMesh);
            Assert.Greater(mc.sharedMesh.vertexCount, 1000);
            // on the coping at the tip: the Eck's own collider, at the plaza's level
            var on = NoseCentre + Apex * (NoseR - 0.5f);
            Assert.IsTrue(Down(on, out var h), "nichts unter der Abdeckung an der Spitze");
            Assert.AreEqual(go, h.collider.gameObject, $"an der Spitze trifft man {h.collider.name}, nicht die Abdeckung");
            Assert.That(h.point.y, Is.InRange(4.3f, 5.4f));
            // 1.2 m beyond the top of the wall: nothing until the river (the street tile's old quay is cut away there)
            var off = NoseCentre + Apex * (NoseR + 1.2f);
            if (Down(off, out var h2)) Assert.Less(h2.point.y, 1.0f, $"über dem Wasser hängt {h2.collider.name} in {h2.point.y:F2} m");
        }

        [Test]
        public void Koblenz_LowerRhineQuayIsWalkable()
        {
            Open();
            // the promenade on the Rhine below the plaza (DGM1: 2.2 m between x 5 and 7 at z -25)
            Assert.IsTrue(Down(new Vector2(6.0f, -25.5f), out var h), "kein unterer Rheinkai");
            Assert.That(h.point.y, Is.InRange(1.9f, 2.6f), $"unterer Rheinkai in {h.point.y:F2} m ({h.collider.name})");
        }

        [Test]
        public void Koblenz_EckFlagsWave()
        {
            Open();
            var root = GameObject.Find(EckAnlage.FlagsName);
            Assert.IsNotNull(root, "keine Fahnen");
            var fw = root.GetComponentInChildren<Fahnenwind>();
            Assert.IsNotNull(fw);
            Assert.AreEqual(17, fw.anchors.Length, "16 Länder und der Bund");
            Assert.AreEqual(17, fw.cells.Length);
            Assert.AreEqual(17, root.GetComponentsInChildren<CapsuleCollider>().Length, "jeder Mast hat einen Collider");
            foreach (var a in fw.anchors) Assert.That(a.y, Is.InRange(13f, 18f));
        }

        [Test]
        public void Koblenz_MonumentHasItsInscriptions()
        {
            Open();
            foreach (var name in new[] { "Inschrift_Wilhelm", "Inschrift_Reich" })
            {
                var go = GameObject.Find(name);
                Assert.IsNotNull(go, name + " fehlt");
                var mr = go.GetComponent<MeshRenderer>();
                Assert.IsNotNull(mr.sharedMaterial);
                Assert.IsTrue(mr.sharedMaterial.IsKeywordEnabled("_ALPHATEST_ON"), name + ": ohne Alphatest wäre es eine Tafel");
                Assert.IsNotNull(mr.sharedMaterial.GetTexture("_BumpMap"));
            }
        }
    }
}
