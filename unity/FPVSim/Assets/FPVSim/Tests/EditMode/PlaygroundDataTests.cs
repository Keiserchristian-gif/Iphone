using System;
using System.Collections.Generic;
using System.IO;
using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    /// <summary>The playgrounds as data (data/citydata/playgrounds.json, tools/citypipeline/playgrounds.py) and their start points
    /// (PlaygroundStarts.cs): every playground lies in the map, its items inside its outline and outside the buildings, its start
    /// point at a free spot. Pure C#: runs in Unity and in unity/CoreTests.</summary>
    public class PlaygroundDataTests
    {
        const float MapX0 = -1400f, MapX1 = 904f, MapZ0 = -1404f, MapZ1 = 900f;
        static readonly string[] Sources = { "osm", "luftbild", "foto", "geschaetzt" };

        /// <summary>
        /// The data of this checkout: FPVSIM_CITYDATA if set (the Mac ci project, which has no checkout around it),
        /// else the first data/citydata above the working directory that belongs to a checkout (tools/citypipeline
        /// beside it), so that a stale copy of the data elsewhere on the disk is not tested.
        /// </summary>
        static string FindData(string name)
        {
            string env = Environment.GetEnvironmentVariable("FPVSIM_CITYDATA");
            if (!string.IsNullOrEmpty(env) && File.Exists(Path.Combine(env, name))) return Path.Combine(env, name);
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var d = new DirectoryInfo(start);
                for (int i = 0; i < 10 && d != null; i++, d = d.Parent)
                {
                    string p = Path.Combine(d.FullName, "data", "citydata", name);
                    if (File.Exists(p) && Directory.Exists(Path.Combine(d.FullName, "tools", "citypipeline"))) return p;
                }
            }
            return null;
        }

        static List<Dictionary<string, object>> Playgrounds()
        {
            string path = FindData("playgrounds.json");
            if (path == null) Assert.Ignore("keine data/citydata/playgrounds.json");
            var root = MiniJson.TryParse(File.ReadAllText(path)) as Dictionary<string, object>;
            Assert.IsNotNull(root, "playgrounds.json unlesbar");
            var l = new List<Dictionary<string, object>>();
            foreach (var o in (List<object>)root["playgrounds"]) l.Add((Dictionary<string, object>)o);
            return l;
        }

        static float[] Floats(object o)
        {
            var l = (List<object>)o;
            var a = new float[l.Count];
            for (int i = 0; i < a.Length; i++) a[i] = (float)(double)l[i];
            return a;
        }

        static List<float[]> Rings(Dictionary<string, object> g, string key)
        {
            var l = new List<float[]>();
            if (g.TryGetValue(key, out var o) && o is List<object> list)
                foreach (var r in list) l.Add(Floats(((Dictionary<string, object>)r)["p"]));
            return l;
        }

        static bool Inside(float[] ring, float x, float z)
        {
            bool inside = false;
            int n = ring.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = ring[i * 2], zi = ring[i * 2 + 1], xj = ring[j * 2], zj = ring[j * 2 + 1];
                if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) inside = !inside;
            }
            return inside;
        }

        static float EdgeDistance(float[] ring, float x, float z)
        {
            float best = float.MaxValue;
            int n = ring.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ax = ring[j * 2], az = ring[j * 2 + 1], bx = ring[i * 2], bz = ring[i * 2 + 1];
                float dx = bx - ax, dz = bz - az, len2 = dx * dx + dz * dz;
                float t = len2 > 0f ? Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (z - az) * dz) / len2)) : 0f;
                float px = ax + t * dx - x, pz = az + t * dz - z;
                best = Math.Min(best, (float)Math.Sqrt(px * px + pz * pz));
            }
            return best;
        }

        static bool InMap(float x, float z) => x > MapX0 && x < MapX1 && z > MapZ0 && z < MapZ1;

        [Test]
        public void Data_MoreThanEighteenPlaygrounds_AllInTheMap()
        {
            var all = Playgrounds();
            Assert.GreaterOrEqual(all.Count, 19, "über 18 Orte");
            var ids = new HashSet<string>();
            foreach (var g in all)
            {
                string id = MiniJson.GetString(g, "id");
                Assert.IsTrue(ids.Add(id), "doppelt: " + id);
                var outline = Floats(g["outline"]);
                Assert.GreaterOrEqual(outline.Length, 6, id);
                for (int i = 0; i < outline.Length; i += 2) Assert.IsTrue(InMap(outline[i], outline[i + 1]), id + " Umriss außerhalb der Karte");
                Assert.IsNotEmpty(MiniJson.GetString(g, "name"), id);
            }
        }

        [Test]
        public void Data_ItemsLieInsideTheOutline_AndOutsideTheBuildings_AndNameTheirSource()
        {
            foreach (var g in Playgrounds())
            {
                string id = MiniJson.GetString(g, "id");
                var rings = new List<float[]> { Floats(g["outline"]) };
                rings.AddRange(Rings(g, "parts"));
                var buildings = Rings(g, "buildings");
                foreach (var o in (List<object>)g["items"])
                {
                    var it = (Dictionary<string, object>)o;
                    float x = (float)MiniJson.GetNum(it, "x"), z = (float)MiniJson.GetNum(it, "z");
                    string what = id + " " + MiniJson.GetString(it, "type") + " @" + x + "," + z;
                    bool ok = false;
                    foreach (var r in rings) ok |= Inside(r, x, z) || EdgeDistance(r, x, z) < 0.5f;
                    Assert.IsTrue(ok, what + ": außerhalb des Umrisses");
                    foreach (var b in buildings) Assert.IsFalse(Inside(b, x, z), what + ": in einem Gebäude");
                    CollectionAssert.Contains(Sources, MiniJson.GetString(it, "source"), what);
                    CollectionAssert.Contains(Sources, MiniJson.GetString(it, "yaw_source"), what);
                }
                foreach (var o in (List<object>)g["floors"])
                    Assert.AreEqual(0, ((List<object>)((Dictionary<string, object>)o)["t"]).Count % 3, id + " Boden");
            }
        }

        [Test]
        public void Starts_AreFreeSpotsInTheMap_AndMatchTheData()
        {
            var byId = new Dictionary<string, PlaygroundStarts.Site>();
            foreach (var s in PlaygroundStarts.All) byId[s.id] = s;
            List<float[]> trees = null;
            string fpath = FindData("features.json");
            if (fpath != null && MiniJson.TryParse(File.ReadAllText(fpath)) is Dictionary<string, object> f && f["trees"] is List<object> tl)
            {
                trees = new List<float[]>();
                foreach (var t in tl) trees.Add(Floats(t));
            }
            foreach (var g in Playgrounds())
            {
                string id = MiniJson.GetString(g, "id");
                Assert.IsTrue(byId.TryGetValue(id, out var s), id + " fehlt in PlaygroundStarts.cs (playgrounds.py --cs)");
                var st = Floats(g["start"]);
                Assert.AreEqual(st[0], s.x, 0.02f, id + " PlaygroundStarts.cs ist nicht aktuell");
                Assert.AreEqual(st[1], s.z, 0.02f, id);
                Assert.IsTrue(InMap(s.x, s.z), id + " Start außerhalb der Karte");
                foreach (var b in Rings(g, "buildings")) Assert.IsFalse(Inside(b, s.x, s.z), id + " Start in einem Gebäude");
                // at the playground: inside its outline (or one of its parts), within 2 m of the edge
                var rings = new List<float[]> { Floats(g["outline"]) };
                rings.AddRange(Rings(g, "parts"));
                float edge = float.MaxValue; bool inside = false;
                foreach (var r in rings) { inside |= Inside(r, s.x, s.z); edge = Math.Min(edge, EdgeDistance(r, s.x, s.z)); }
                Assert.IsTrue(inside && edge < 2.0f, id + " Start nicht am Rand des Platzes");
                if (trees != null)
                    foreach (var t in trees)
                    {
                        float dx = t[0] - s.x, dz = t[2] - s.z;
                        Assert.Greater(dx * dx + dz * dz, 1.0f, id + " Start an einem Baum");
                    }
                Assert.AreEqual(7, s.whoop.Length, id); Assert.AreEqual(7, s.hoch.Length, id);
                Assert.That(s.whoop[2], Is.InRange(0.5f, 1.2f), id + " Whoop-Höhe");
            }
        }

        [Test]
        public void Defaults_Koblenz_HaveOneStartPerPlayground()
        {
            var l = StartPointList.CreateDefaults("Koblenz", new StartPoint { name = "Start" });
            var names = new HashSet<string>();
            foreach (var p in l.points) Assert.IsTrue(names.Add(p.name), "doppelter Name " + p.name);
            Assert.IsTrue(names.Contains("Spielplatz Peter-Altmeier-Ufer"));
            int n = 0;
            foreach (var p in StartPointList.KoblenzPlaygrounds())
            {
                n++;
                Assert.AreEqual(0.3f, p.height, 1e-4f, p.name);
                Assert.IsFalse(p.hasY, p.name + ": the ground is found at runtime");
                Assert.IsTrue(InMap(p.x, p.z), p.name);
            }
            Assert.GreaterOrEqual(n, 18);
        }

        [Test]
        public void OldFile_GetsTheNewBuiltInPoints_AndKeepsItsOwn()
        {
            const string v1 = "{\"version\": 1, \"map\": \"Koblenz\", \"active\": 1, \"points\": [" +
                              "{\"name\":\"Rheinufer\",\"x\":-36.5,\"z\":-156,\"yaw\":192}," +
                              "{\"name\":\"Eigener Punkt 1\",\"x\":3,\"y\":12,\"z\":4,\"hasY\":true,\"trusted\":true,\"yaw\":90}]}";
            var l = StartPointList.FromJson(v1, "Koblenz");
            Assert.AreEqual(1, l.fileVersion);
            var defaults = StartPointList.CreateDefaults("Koblenz", null);
            int added = l.AddMissingDefaults(defaults);
            Assert.AreEqual(defaults.Count - 1, added, "all but Rheinufer");
            Assert.AreEqual("Eigener Punkt 1", l.points[1].name, "the pilot's own point stays where it was");
            Assert.AreEqual(1, l.active);
            Assert.AreEqual(0, l.AddMissingDefaults(defaults), "a second time adds nothing");
            var l2 = StartPointList.FromJson(l.ToJson(), "Koblenz");
            Assert.AreEqual(StartPointList.DefaultsVersion, l2.fileVersion);
            Assert.AreEqual(l.Count, l2.Count);
        }
    }
}
