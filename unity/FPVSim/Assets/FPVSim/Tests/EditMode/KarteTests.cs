using System;
using System.Collections.Generic;
using System.IO;
using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    /// <summary>The map of the menu page "Karte": world to map picture and back, pan and zoom, and the data file
    /// (Textures/Karte/Resources/karte_daten.json from tools/citypipeline/karte_data.py). Pure C#: runs in Unity and in unity/CoreTests.</summary>
    public class KarteTests
    {
        const int Px = 4096;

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

        static string FindMapData()
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var d = new DirectoryInfo(start);
                for (int i = 0; i < 10 && d != null; i++, d = d.Parent)
                    foreach (var rel in new[] { "Assets/FPVSim/Textures/Karte/Resources/karte_daten.json", "unity/FPVSim/Assets/FPVSim/Textures/Karte/Resources/karte_daten.json" })
                    {
                        string p = Path.Combine(d.FullName, rel);
                        if (File.Exists(p)) return p;
                    }
            }
            return null;
        }

        static MapData Data()
        {
            string p = FindMapData();
            if (p == null) Assert.Ignore("keine karte_daten.json");
            var d = MapData.FromJson(File.ReadAllText(p));
            Assert.IsNotNull(d, "karte_daten.json unlesbar");
            return d;
        }

        // the frame as city.json defines it: the region corner (EPSG:25832) minus the origin of the game world, and the region size
        static MapFrame FrameFromCityJson()
        {
            string p = FindData("city.json");
            if (p == null) Assert.Ignore("keine data/citydata/city.json");
            var c = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(p));
            var o = (List<object>)c["origin_epsg25832"]; var sw = (List<object>)c["region_sw"];
            return new MapFrame((double)sw[0] - (double)o[0], (double)sw[1] - (double)o[1], (double)c["size"]);
        }

        [Test]
        public void Frame_CornersAndRoundtrip()
        {
            var f = new MapFrame(-1400, -1404, 2304);
            Assert.AreEqual(0.0, f.Col(-1400, Px), 1e-9);          // west edge = left
            Assert.AreEqual(0.0, f.Row(-1404 + 2304, Px), 1e-9);   // north edge = top row
            Assert.AreEqual(Px, f.Col(-1400 + 2304, Px), 1e-9);    // east edge = right
            Assert.AreEqual(Px, f.Row(-1404, Px), 1e-9);           // south edge = bottom row
            var rnd = new Random(7);
            for (int i = 0; i < 200; i++)
            {
                double x = f.x0 + rnd.NextDouble() * f.size, z = f.z0 + rnd.NextDouble() * f.size;
                Assert.AreEqual(x, f.XOfCol(f.Col(x, Px), Px), 1e-7);
                Assert.AreEqual(z, f.ZOfRow(f.Row(z, Px), Px), 1e-7);
                Assert.AreEqual(f.U(x), f.Col(x, Px) / Px, 1e-12);
                Assert.AreEqual(f.V(z), 1.0 - f.Row(z, Px) / Px, 1e-12);
            }
        }

        // five known places: pixel of the 4096 picture, computed by hand from (x - x0) / size and (z0 + size - z) / size
        // (the numbers were written out with a separate Python script from the world coordinates in the game's data)
        [TestCase("Denkmal", -55.0, -56.6, 2391.111, 1700.622)]
        [TestCase("Seilbahn-Talstation", -101.64, -299.56, 2308.196, 2132.551)]
        [TestCase("Liebfrauenkirche", -745.3, -414.5, 1163.911, 2336.889)]
        [TestCase("Europabruecke", -1299.2, 100.0, 179.2, 1422.222)]
        [TestCase("P2 Peter-Altmeier-Ufer", -357.16, -219.54, 1853.938, 1990.293)]
        public void KnownPlaces_LandOnTheirPixel(string name, double x, double z, double col, double row)
        {
            var f = new MapFrame(-1400, -1404, 2304);
            Assert.AreEqual(col, f.Col(x, Px), 0.01, name + " column");
            Assert.AreEqual(row, f.Row(z, Px), 0.01, name + " row");
            Assert.AreEqual(x, f.XOfCol(col, Px), 0.01, name + " x back");
            Assert.AreEqual(z, f.ZOfRow(row, Px), 0.01, name + " z back");
        }

        [Test]
        public void Frame_MatchesCityJson()
        {
            var f = FrameFromCityJson();
            Assert.AreEqual(-1400.0, f.x0, 1e-6);
            Assert.AreEqual(-1404.0, f.z0, 1e-6);
            Assert.AreEqual(2304.0, f.size, 1e-6);
            var d = Data();
            Assert.AreEqual(f.x0, d.frame.x0, 1e-6, "karte_daten.json frame x0");
            Assert.AreEqual(f.z0, d.frame.z0, 1e-6, "karte_daten.json frame z0");
            Assert.AreEqual(f.size, d.frame.size, 1e-6, "karte_daten.json frame size");
        }

        [Test]
        public void View_ZoomKeepsThePointUnderThePointer()
        {
            var v = new MapView(new MapFrame(-1400, -1404, 2304));
            v.SetViewport(456, 384);
            Assert.AreEqual(1f, v.zoom);
            v.ScreenToWorld(300, 120, out double wx, out double wz);
            v.ZoomAt(300, 120, 3f);
            Assert.AreEqual(3f, v.zoom, 1e-4);
            v.WorldToScreen(wx, wz, out float sx, out float sy);
            Assert.AreEqual(300f, sx, 0.5f);
            Assert.AreEqual(120f, sy, 0.5f);
            v.ZoomAt(10, 10, 1000f);
            Assert.AreEqual(MapView.MaxZoom, v.zoom, 1e-4);
            v.ZoomAt(10, 10, 1e-6f);
            Assert.AreEqual(MapView.MinZoom, v.zoom, 1e-4);
        }

        [Test]
        public void View_WholeMapIsCentredAndPanStaysInside()
        {
            var f = new MapFrame(-1400, -1404, 2304);
            var v = new MapView(f);
            v.SetViewport(456, 384);
            v.PanScreen(500, -500);                       // nothing to pan while the whole map is visible
            Assert.AreEqual(f.x0 + f.size / 2, v.cx, 0.01);
            Assert.AreEqual(f.z0 + f.size / 2, v.cz, 0.01);
            v.CenterOn(-55, -57, 6f);
            for (int i = 0; i < 50; i++) v.PanScreen(-400, 400);     // drag far towards the north-east corner
            v.WorldToScreen(f.x0 + f.size, f.z0 + f.size, out float sx, out float sy);
            Assert.LessOrEqual(sx, 456f + 0.5f);
            Assert.GreaterOrEqual(sx, 456f - 0.5f);
            Assert.LessOrEqual(sy, 0.5f);
            Assert.GreaterOrEqual(sy, -0.5f);
        }

        [Test]
        public void View_VisiblePartMatchesTheViewport()
        {
            var f = new MapFrame(-1400, -1404, 2304);
            var v = new MapView(f);
            v.SetViewport(456, 384);
            Assert.IsTrue(v.VisiblePart(out float u0, out float v0, out float u1, out float v1, out float sx0, out float sy0, out float sx1, out float sy1));
            Assert.AreEqual(0f, u0, 1e-5); Assert.AreEqual(1f, u1, 1e-5); Assert.AreEqual(0f, v0, 1e-5); Assert.AreEqual(1f, v1, 1e-5);
            Assert.AreEqual(384f, sx1 - sx0, 0.5f);      // the whole map fits the smaller side
            Assert.AreEqual(384f, sy1 - sy0, 0.5f);
            v.CenterOn(-55, -57, 8f);
            Assert.IsTrue(v.VisiblePart(out u0, out v0, out u1, out v1, out sx0, out sy0, out sx1, out sy1));
            Assert.AreEqual(0f, sx0, 0.5f); Assert.AreEqual(456f, sx1, 0.5f);
            // the texture rectangle is as big as the metres it stands for
            Assert.AreEqual((456f / v.Ppm) / 2304f, u1 - u0, 1e-4);
            Assert.AreEqual((384f / v.Ppm) / 2304f, v1 - v0, 1e-4);
        }

        [Test]
        public void Labels_AppearByZoomAndLength()
        {
            Assert.IsTrue(MapLabels.Visible(0, 1f, 0f, 0.1f, 60f));
            Assert.IsFalse(MapLabels.Visible(3, 2f, 200f, 0.5f, 60f));
            Assert.IsTrue(MapLabels.Visible(3, 8f, 200f, 0.5f, 60f));
            Assert.IsFalse(MapLabels.Visible(3, 8f, 50f, 0.5f, 60f));     // the street is shorter than its name on the screen
        }

        // ---- the data file ----

        [Test]
        public void Data_CategoriesAndEntriesAreConsistent()
        {
            var d = Data();
            Assert.GreaterOrEqual(d.categories.Count, 5);
            var shapes = new HashSet<string>(); var colours = new HashSet<string>(); var ids = new HashSet<string>();
            foreach (var c in d.categories) { Assert.IsTrue(shapes.Add(c.shape), "shape used twice: " + c.shape); Assert.IsTrue(colours.Add(c.colour), "colour used twice: " + c.colour); }
            foreach (var e in d.entries)
            {
                Assert.IsTrue(ids.Add(e.id), "double id " + e.id);
                Assert.IsNotNull(d.Category(e.cat), e.id + ": unknown category " + e.cat);
                Assert.IsTrue(d.frame.Contains(e.x, e.z), e.id + " lies outside the map");
                Assert.IsNotEmpty(e.text, e.id + " has no text");
                Assert.IsNotEmpty(e.tip, e.id + " has no tip");
                Assert.IsNotEmpty(MapQuality.Name(e.quality), e.id + ": unknown quality tag " + e.quality);
                if (e.start != null) Assert.IsTrue(d.frame.Contains(e.start.x, e.start.z), e.id + ": start outside the map");
                else Assert.IsNotEmpty(e.noStart, e.id + ": no start and no reason");
                Assert.IsFalse(e.text.Contains("{") || e.tip.Contains("{"), e.id + ": placeholder left in the text");
            }
            foreach (var l in d.labels) Assert.IsTrue(d.frame.Contains(l.x, l.z), "label outside the map: " + l.text);
            Assert.Greater(d.labels.Count, 100);
        }

        [Test]
        public void Data_HasAllPlaygroundsOfTheGame()
        {
            var d = Data();
            foreach (var s in PlaygroundStarts.All)
            {
                var e = d.Find(s.id);
                Assert.IsNotNull(e, s.id + " fehlt auf der Karte");
                Assert.AreEqual("spiel", e.cat);
                Assert.IsNotNull(e.start);
                Assert.AreEqual(s.x, e.start.x, 0.06f, s.id + " start x");
                Assert.AreEqual(s.z, e.start.z, 0.06f, s.id + " start z");
                Assert.GreaterOrEqual(e.devices, 0);
            }
            int n = 0; foreach (var e in d.entries) if (e.cat == "spiel") n++;
            Assert.AreEqual(PlaygroundStarts.All.Length, n);
        }

        [Test]
        public void Data_PlaygroundDeviceCountsMatchPlaygroundsJson()
        {
            string p = FindData("playgrounds.json");
            if (p == null) Assert.Ignore("keine data/citydata/playgrounds.json");
            var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(p));
            var d = Data();
            foreach (var o in (List<object>)root["playgrounds"])
            {
                var g = (Dictionary<string, object>)o;
                string id = (string)g["id"];
                var e = d.Find(id);
                Assert.IsNotNull(e, id);
                Assert.AreEqual(((List<object>)g["items"]).Count, e.devices, id + " Gerätezahl");
                Assert.AreEqual((double)g["cx"], e.x, 0.06, id + " x");
                Assert.AreEqual((double)g["cz"], e.z, 0.06, id + " z");
            }
        }

        [Test]
        public void Data_KnownLandmarksAreThere()
        {
            var d = Data();
            foreach (var id in new[] { "deutsches_eck", "liebfrauenkirche", "kastor", "kastorbrunnen", "florinskirche", "schloss", "alte_burg", "deutschherrenhaus", "festung",
                                       "seilbahn_tal", "seilbahn_berg", "seilbahn_seil", "europabruecke", "pfaffendorfer" })
            {
                var e = d.Find(id);
                Assert.IsNotNull(e, id);
                Assert.AreEqual("sehen", e.cat, id);
            }
            // places from the game's own data files
            var tal = d.Find("seilbahn_tal"); var berg = d.Find("seilbahn_berg");
            Assert.AreEqual(-101.64, tal.x, 0.01); Assert.AreEqual(-299.56, tal.z, 0.01);
            Assert.AreEqual(638.42, berg.x, 0.01); Assert.AreEqual(275.28, berg.z, 0.01);
            Assert.IsNotNull(d.Find("seilbahn_seil").line);
            Assert.IsTrue(d.Find("europabruecke").start.IsDeck);
            Assert.IsTrue(d.Find("pfaffendorfer").start.IsDeck);
        }

        [Test]
        public void StartPoint_ForAnEntryUsesTheExistingStartSystem()
        {
            var d = Data();
            var sp = MapData.ToStartPoint(d.Find("P2"));
            Assert.IsNotNull(sp);
            Assert.IsFalse(sp.trusted, "unsicherer Punkt: der Startpunkt-Manager schiebt ihn auf freien Boden");
            Assert.IsFalse(sp.hasY);
            Assert.AreEqual(0.3f, sp.height, 1e-4f);
            var deck = MapData.ToStartPoint(d.Find("europabruecke"));
            Assert.IsTrue(deck.hasY);
            Assert.Greater(deck.y, 10f);
            Assert.IsNull(MapData.ToStartPoint(new MapEntry()));
        }

        [Test]
        public void Data_StartPointsOfThePlaygroundsAreNotMovedByTheMapPage()
        {
            // the entries carry the same start as PlaygroundStarts, so "Dorthin starten" and the start point list agree
            var d = Data();
            foreach (var s in PlaygroundStarts.All)
            {
                var sp = MapData.ToStartPoint(d.Find(s.id));
                float dy = Math.Abs(StartPointList.Norm(s.yaw) - sp.yaw); if (dy > 180f) dy = 360f - dy;
                Assert.LessOrEqual(dy, 0.6f, s.id + " yaw");
                Assert.AreEqual(PlaygroundStarts.Height, sp.height, 1e-4f);
            }
        }
    }
}
