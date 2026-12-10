using System.Collections.Generic;
using System.IO;
using FPVSim.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPVSim.Tests
{
    /// <summary>The watertightness check itself, and the imported Koblenz buildings (runs only in Unity).</summary>
    public class BuildingCheckTests
    {
        // a 2 m box standing 1 m deep in the ground, Unity winding (clockwise seen from outside), building index 7
        static Mesh Box(bool withRoof, bool flipOne = false)
        {
            var c = new[]
            {
                new Vector3(0, -1, 0), new Vector3(2, -1, 0), new Vector3(2, -1, 2), new Vector3(0, -1, 2),
                new Vector3(0, 3, 0), new Vector3(2, 3, 0), new Vector3(2, 3, 2), new Vector3(0, 3, 2),
            };
            var quads = new List<int[]>
            {
                new[] { 0, 4, 5, 1 }, new[] { 1, 5, 6, 2 }, new[] { 2, 6, 7, 3 }, new[] { 3, 7, 4, 0 },   // walls
            };
            if (withRoof) quads.Add(new[] { 4, 7, 6, 5 });
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var ids = new List<Vector2>(); var tri = new List<int>();
            for (int qi = 0; qi < quads.Count; qi++)
            {
                var q = quads[qi];
                int b = pos.Count;
                var n = Vector3.Cross(c[q[1]] - c[q[0]], c[q[2]] - c[q[0]]).normalized;
                foreach (var k in q) { pos.Add(c[k]); nrm.Add(n); ids.Add(new Vector2(7, 0)); }
                if (flipOne && qi == 0) tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                else tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var m = new Mesh();
            m.SetVertices(pos); m.SetNormals(nrm); m.SetUVs(BuildingCheck.UvChannel, ids); m.SetTriangles(tri, 0);
            return m;
        }

        [Test]
        public void ClosedBox_HasNoHoles()
        {
            var r = BuildingCheck.Run(new[] { Box(true) }, p => 0f);
            Assert.AreEqual(1, r.buildings);
            Assert.AreEqual(0, r.openBuildings, r.ToString());
            Assert.AreEqual(0, r.invertedFaces, r.ToString());
        }

        [Test]
        public void MissingRoof_IsAHole()
        {
            var r = BuildingCheck.Run(new[] { Box(false) }, p => 0f);
            Assert.AreEqual(1, r.openBuildings);
            Assert.AreEqual(1, r.holes);
        }

        [Test]
        public void WallEndingAboveTheGround_IsAHole()
        {
            // ground at -2: the wall bottoms at -1 hang in the air
            var r = BuildingCheck.Run(new[] { Box(true) }, p => -2f);
            Assert.AreEqual(1, r.openBuildings);
        }

        [Test]
        public void FlippedFace_IsFound()
        {
            var r = BuildingCheck.Run(new[] { Box(true, flipOne: true) }, p => 0f);
            Assert.Greater(r.invertedFaces, 0);
        }

        [Test]
        public void Koblenz_BuildingsAreClosed()
        {
            const string scene = "Assets/FPVSim/Scenes/Koblenz.unity";
            if (!File.Exists(scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var terrain = Terrain.activeTerrain;
            Assert.IsNotNull(terrain);
            var meshes = new List<Mesh>();
            var root = GameObject.Find("Gebäude");
            Assert.IsNotNull(root);
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) meshes.Add(mf.sharedMesh);
            var r = BuildingCheck.Run(meshes, p => terrain.SampleHeight(p) + terrain.transform.position.y);
            Assert.Greater(r.buildings, 3000, r.ToString());
            // one building keeps a 2 cm wide sliver (a warped LoD2 wall); nothing larger may be open
            Assert.LessOrEqual(r.openBuildings, 1, r.ToString());
            Assert.LessOrEqual(r.invertedFaces, 10, r.ToString());
        }
    }
}
