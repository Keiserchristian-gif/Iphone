using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using FPVSim.EditorTools;
using FPVSim.Game;

namespace FPVSim.Tests
{
    /// <summary>Facade details as geometry (window surrounds, doors, cornices ...; Agent haeuser).</summary>
    public class FacadeDetailTests
    {
        /// <summary>One facade wall 8 m wide and 14 m high, facing +z, with the facade uv in metres (u from u0).</summary>
        static Mesh Wall(float u0, float k = 1f)
        {
            var m = new Mesh();
            float w = 8f * k;
            m.SetVertices(new List<Vector3> { new Vector3(0, 0, 0), new Vector3(w, 0, 0), new Vector3(w, 14, 0), new Vector3(0, 14, 0) });
            m.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            m.SetUVs(0, new List<Vector2> { new Vector2(u0, 0), new Vector2(u0 + 8, 0), new Vector2(u0 + 8, 14), new Vector2(u0, 14) });
            var id = new Vector2(7, 0);
            m.SetUVs(BuildingCheck.UvChannel, new List<Vector2> { id, id, id, id });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            return m;
        }

        static (List<FacadeDetail.Wall>, List<FacadeDetail.Item>, FacadeDetailImport.Stats) Items(Mesh m, string style)
        {
            var st = new FacadeDetailImport.Stats();
            var walls = FacadeDetailImport.Walls(m, new[] { style }, st);
            var ow = new List<FacadeDetail.Wall>(); var oi = new List<FacadeDetail.Item>();
            FacadeDetailImport.Items(walls, p => 0f, ow, oi, st);
            return (ow, oi, st);
        }

        [Test]
        public void SyntheticWall_GetsWindowsDoorAndCornice_InFrontOfTheWall()
        {
            foreach (var style in new[] { "Altstadt", "Gruenderzeit", "Barock", "Nachkrieg" })
                foreach (float k in new[] { 1f, 1.3f })
                {
                    var (walls, items, st) = Items(Wall(16f, k), style);
                    Assert.AreEqual(1, walls.Count, style);
                    Assert.AreEqual(k, walls[0].k, 1e-3f, style);
                    Assert.Greater(st.windows, 4, $"{style}: {st}");
                    Assert.Greater(st.runs, 1, $"{style}: {st}");
                    var s = FacadeGen.Find(style);
                    // windows lie on the painted openings: centre of a bay, sill at the painted height
                    float bayW = FacadeGen.WidthM / s.bays;
                    foreach (var it in items)
                    {
                        if (it.type != FacadeDetail.TWindow || (it.flags & FacadeDetail.FPlain) != 0) continue;
                        float bay = it.a / bayW - 0.5f;
                        Assert.AreEqual(Mathf.Round(bay), bay, 1e-3f, $"{style}: Fenster nicht in Achsmitte");
                        float f = (it.b - s.groundH - 0.35f - 0.85f) / s.floorH;
                        Assert.AreEqual(Mathf.Round(f), f, 1e-3f, $"{style}: Fensterbank nicht auf Geschosshöhe");
                    }
                    // geometry: in front of the wall (never more than 1 cm behind it) and on the wall's width
                    var B = new FacadeDetail.Buffers();
                    foreach (var it in items) FacadeDetail.Emit(B, walls[it.wall], it);
                    Assert.Greater(B.Triangles, 100, style);
                    float w = 8f * k;
                    foreach (var v in B.V)
                    {
                        Assert.GreaterOrEqual(v.z, -0.0101f, $"{style}: Teil steckt in der Wand");
                        Assert.LessOrEqual(v.z, 1.2f, $"{style}: Teil steht zu weit vor");
                        Assert.GreaterOrEqual(v.x, -0.2f, $"{style}: Teil ragt über die Wand hinaus");
                        Assert.LessOrEqual(v.x, w + 0.2f, $"{style}: Teil ragt über die Wand hinaus");
                    }
                    // every triangle faces the way its normal says (nothing is seen from behind)
                    for (int m = 0; m < FacadeDetail.MatCount; m++)
                    {
                        var I = B.I[m];
                        for (int t = 0; t < I.Count; t += 3)
                        {
                            Vector3 a = B.V[I[t]], b = B.V[I[t + 1]], c = B.V[I[t + 2]];
                            var n = Vector3.Cross(b - a, c - a);
                            if (n.sqrMagnitude < 1e-12f) continue;
                            Assert.Greater(Vector3.Dot(n, B.N[I[t]]), 0f, $"{style}: Dreieck verkehrt herum");
                        }
                    }
                }
        }

        /// <summary>A house with a 40 degree slope facing south (10 m along the eaves, 6 m up the slope) and a flat roof of 20 x 20 m.</summary>
        static Mesh Roofs(int building)
        {
            var m = new Mesh();
            float c = Mathf.Cos(40f * Mathf.Deg2Rad) * 6f, h = Mathf.Sin(40f * Mathf.Deg2Rad) * 6f;
            var v = new List<Vector3>
            {
                new Vector3(0, 10, 0), new Vector3(10, 10, 0), new Vector3(10, 10 + h, c), new Vector3(0, 10 + h, c),
                new Vector3(30, 12, 0), new Vector3(50, 12, 0), new Vector3(50, 12, 20), new Vector3(30, 12, 20),
            };
            m.SetVertices(v);
            var n = new List<Vector3>();
            var slope = Vector3.Cross(v[2] - v[1], v[0] - v[1]).normalized;
            if (slope.y < 0f) slope = -slope;
            for (int i = 0; i < 4; i++) n.Add(slope);
            for (int i = 0; i < 4; i++) n.Add(Vector3.up);
            m.SetNormals(n);
            var id = new Vector2(building, 1);
            m.SetUVs(BuildingCheck.UvChannel, new List<Vector2> { id, id, id, id, id, id, id, id });
            m.subMeshCount = 2;
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            m.SetTriangles(new[] { 4, 6, 5, 4, 7, 6 }, 1);
            return m;
        }

        [Test]
        public void Roofs_GetWindowsAerialsDishesAndUnits_OnTheRoof()
        {
            var st = new FacadeDetailImport.Stats();
            int checkedVerts = 0;
            for (int b = 0; b < 120; b++)
            {
                var walls = new List<FacadeDetail.Wall>(); var items = new List<FacadeDetail.Item>();
                FacadeDetailImport.RoofItems(Roofs(b), 0, 1, walls, items, st);
                foreach (var it in items)
                {
                    var B = new FacadeDetail.Buffers();
                    var w = walls[it.wall];
                    FacadeDetail.Emit(B, w, it);
                    Assert.Greater(B.Triangles, 0);
                    if (it.type != FacadeDetail.TRoofWindow && it.type != FacadeDetail.TRoofUnit) continue;
                    // lies on its plane: never more than 5 cm under it, inside the roof's outline
                    foreach (var p in B.V)
                    {
                        Assert.GreaterOrEqual(Vector3.Dot(p - w.o, w.n), -0.06f, "Teil steckt mehr als 6 cm im Dach");
                        bool onSlope = p.x > 0.2f && p.x < 9.8f, onFlat = p.x > 30.2f && p.x < 49.8f && p.z > 0.2f && p.z < 19.8f;
                        Assert.IsTrue(onSlope || onFlat, $"Teil ragt über das Dach hinaus: {p}");
                        checkedVerts++;
                    }
                }
            }
            Assert.Greater(st.roofWindows, 20, st.ToString());
            Assert.Greater(st.antennas, 2, st.ToString());
            Assert.Greater(st.dishes, 1, st.ToString());
            Assert.Greater(st.roofUnits, 20, st.ToString());
            Assert.Greater(checkedVerts, 100);
        }

        [Test]
        public void ChurchWall_GetsNoDetails()
        {
            var (walls, items, _) = Items(Wall(0f), "Kirche");
            Assert.AreEqual(0, walls.Count);
            Assert.AreEqual(0, items.Count);
        }

        [Test]
        public void Data_RoundTrips()
        {
            var (walls, items, _) = Items(Wall(3f), "Barock");
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms)) FacadeDetail.Write(bw, walls, items);
            Assert.IsTrue(FacadeDetail.Read(ms.ToArray(), out var w2, out var i2));
            Assert.AreEqual(walls.Count, w2.Length);
            Assert.AreEqual(items.Count, i2.Length);
            Assert.AreEqual(items[3].a, i2[3].a);
            Assert.AreEqual(walls[0].k, w2[0].k);
        }

        [Test]
        public void Koblenz_HasFacadeDetailsNearTheOldTown()
        {
            const string scene = "Assets/FPVSim/Scenes/Koblenz.unity";
            if (!File.Exists(scene)) Assert.Ignore("Koblenz ist nicht importiert");
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var fd = Object.FindFirstObjectByType<FacadeDetail>();
            Assert.IsNotNull(fd, "keine Fassadendetails in der Szene");
            Assert.IsNotNull(fd.data);
            Assert.IsTrue(fd.Init(), "Fassadendetails nicht lesbar");
            Assert.Greater(fd.items.Length, 50000, "zu wenige Fassadendetails");
            // Florinsmarkt: the cells around it are built at once and give real geometry
            fd.Stream(new Vector3(-657f, 8f, -235f), true);
            Assert.Greater(fd.ActiveCells, 4);
            Assert.Greater(fd.BuiltTriangles, 20000, "am Florinsmarkt kaum Fassadendetails");
            Object.DestroyImmediate(fd.gameObject);
        }
    }
}
