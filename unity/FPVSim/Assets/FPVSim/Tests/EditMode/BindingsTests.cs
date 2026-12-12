using System;
using System.Collections.Generic;
using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    public class BindingsTests
    {
        static ChannelBinding Sw(string action, string path, float rest, float level, BindKind kind = BindKind.Switch2)
        {
            var b = new ChannelBinding { action = action, path = path, rest = rest, level = level, Kind = kind };
            b.Rebuild();
            return b;
        }

        static BindingSet Of(params ChannelBinding[] bs)
        {
            var s = new BindingSet();
            foreach (var b in bs) s.Set(b);
            return s;
        }

        // a fake radio: one dictionary of channel values
        sealed class Radio
        {
            public readonly Dictionary<string, float> v = new Dictionary<string, float>();
            public float Read(string p) => v.TryGetValue(p, out var x) ? x : 0f;
        }

        [Test]
        public void Range_SwitchIsActiveBeyondTheMiddle()
        {
            var b = Sw(Actions.Arm, "a", -1f, 1f);
            Assert.IsFalse(b.InRange(-1f));
            Assert.IsFalse(b.InRange(-0.1f));
            Assert.IsTrue(b.InRange(0.2f));
            Assert.IsTrue(b.InRange(1f));
            var down = Sw(Actions.Arm, "a", 1f, -1f);     // inverted switch: down is on
            Assert.IsTrue(down.InRange(-1f));
            Assert.IsFalse(down.InRange(1f));
        }

        [Test]
        public void Range_ThreeStagePositions()
        {
            var lo = Sw(Actions.Angle, "a", -1f, -1f, BindKind.Switch3);
            var mid = Sw(Actions.Turtle, "a", -1f, 0f, BindKind.Switch3);
            var hi = Sw(Actions.Night, "a", -1f, 1f, BindKind.Switch3);
            Assert.AreEqual(0, lo.Position); Assert.AreEqual(1, mid.Position); Assert.AreEqual(2, hi.Position);
            foreach (float v in new[] { -1f, 0f, 1f })
            {
                int n = (lo.InRange(v) ? 1 : 0) + (mid.InRange(v) ? 1 : 0) + (hi.InRange(v) ? 1 : 0);
                Assert.AreEqual(1, n, "exactly one position is active at " + v);
            }
            var set = Of(lo, mid, hi);
            Assert.AreEqual(0, set.Conflicts().Count, "three positions of one switch are no conflict");
        }

        [Test]
        public void Conflicts_SameSwitchSamePosition()
        {
            var set = Of(Sw(Actions.Arm, "a", -1f, 1f), Sw(Actions.Record, "a", -1f, 1f), Sw(Actions.Night, "b", -1f, 1f));
            var c = set.Conflicts();
            Assert.AreEqual(1, c.Count);
            CollectionAssert.AreEquivalent(new[] { Actions.Arm, Actions.Record }, new[] { c[0].a, c[0].b });
            CollectionAssert.AreEqual(new[] { Actions.Record }, set.ConflictsOf(Actions.Arm));
            Assert.AreEqual(0, set.ConflictsOf(Actions.Night).Count);
        }

        [Test]
        public void Evaluator_ButtonGivesOneEdgePerPress()
        {
            var r = new Radio(); r.v["b"] = 0f;
            var set = Of(Sw(Actions.Restart, "b", 0f, 1f, BindKind.Button));
            var ev = new BindingEvaluator();
            float t = 0f;
            void Step(float value) { r.v["b"] = value; t += 0.016f; ev.Update(set, r.Read, t); }
            int presses = 0;
            void Frames(float value, int n) { for (int i = 0; i < n; i++) { Step(value); if (ev.Pressed(Actions.Restart)) presses++; } }
            Frames(0f, 5); Assert.AreEqual(0, presses);
            Frames(1f, 12);                       // held for 12 frames: one press
            Assert.IsTrue(ev.Active(Actions.Restart));
            Frames(0f, 12);
            Frames(1f, 12);                       // a second press
            Assert.AreEqual(2, presses);
        }

        [Test]
        public void Evaluator_DebounceIgnoresGlitch()
        {
            var r = new Radio(); r.v["b"] = 0f;
            var set = Of(Sw(Actions.Restart, "b", 0f, 1f, BindKind.Button));
            var ev = new BindingEvaluator();
            ev.Update(set, r.Read, 0f);
            r.v["b"] = 1f; ev.Update(set, r.Read, 0.016f);     // one frame only
            r.v["b"] = 0f; ev.Update(set, r.Read, 0.032f);
            for (float t = 0.05f; t < 0.3f; t += 0.016f) { ev.Update(set, r.Read, t); Assert.IsFalse(ev.Pressed(Actions.Restart)); }
        }

        [Test]
        public void Evaluator_Hysteresis_NoFlutterAtTheEdge()
        {
            var b = Sw(Actions.Arm, "a", -1f, 1f);   // lo = 0
            var set = Of(b);
            var r = new Radio(); r.v["a"] = 1f;
            var ev = new BindingEvaluator { Debounce = 0f };
            ev.Update(set, r.Read, 0f);
            Assert.IsTrue(ev.Active(Actions.Arm));
            r.v["a"] = -0.02f; ev.Update(set, r.Read, 0.1f);   // just below lo, inside the hysteresis
            Assert.IsTrue(ev.Active(Actions.Arm));
            r.v["a"] = -0.2f; ev.Update(set, r.Read, 0.2f);
            Assert.IsFalse(ev.Active(Actions.Arm));
        }

        [Test]
        public void Record_SwitchOnAtStart_DoesNotStartUntilOffAndOnAgain()
        {
            var r = new Radio(); r.v["s"] = 1f;     // switch already "on" when the game starts
            var set = Of(Sw(Actions.Record, "s", -1f, 1f));
            var ev = new BindingEvaluator();
            bool rec = false; float t = 0f;
            var kind = set.Get(Actions.Record).Kind;
            void Frame(float dt = 0.016f)
            {
                t += dt; ev.Update(set, r.Read, t);
                rec = ToggleLogic.Resolve(kind, ev.Pressed(Actions.Record), ev.Released(Actions.Record), rec);
            }
            for (int i = 0; i < 20; i++) Frame();
            Assert.IsFalse(rec, "no recording at start");
            Assert.IsTrue(ev.Waiting(Actions.Record), "the page can show a hint");
            r.v["s"] = -1f; for (int i = 0; i < 20; i++) Frame();
            Assert.IsFalse(rec);
            Assert.IsFalse(ev.Waiting(Actions.Record));
            r.v["s"] = 1f; for (int i = 0; i < 20; i++) Frame();
            Assert.IsTrue(rec, "on again: recording starts");
            r.v["s"] = -1f; for (int i = 0; i < 20; i++) Frame();
            Assert.IsFalse(rec, "off: recording stops");
        }

        [Test]
        public void Record_SwitchWiggleUnderDebounceDoesNothing()
        {
            var r = new Radio(); r.v["s"] = -1f;
            var set = Of(Sw(Actions.Record, "s", -1f, 1f));
            var ev = new BindingEvaluator();
            bool rec = false; float t = 0f;
            void Frame(float dt)
            {
                t += dt; ev.Update(set, r.Read, t);
                rec = ToggleLogic.Resolve(set.Get(Actions.Record).Kind, ev.Pressed(Actions.Record), ev.Released(Actions.Record), rec);
            }
            Frame(0.016f);
            r.v["s"] = 1f; Frame(0.03f); Frame(0.03f);
            r.v["s"] = -1f; for (int i = 0; i < 20; i++) Frame(0.016f);
            Assert.IsFalse(rec, "a 60 ms wiggle is not a recording");
        }

        [Test]
        public void Toggle_ButtonFlipsSwitchSets()
        {
            Assert.IsTrue(ToggleLogic.Resolve(BindKind.Button, true, false, false));
            Assert.IsFalse(ToggleLogic.Resolve(BindKind.Button, true, false, true));
            Assert.IsTrue(ToggleLogic.Resolve(BindKind.Button, false, true, true), "the release of a button changes nothing");
            Assert.IsTrue(ToggleLogic.Resolve(BindKind.Switch2, true, false, true));
            Assert.IsFalse(ToggleLogic.Resolve(BindKind.Switch2, false, true, true));
            Assert.IsTrue(ToggleLogic.Resolve(BindKind.Switch3, true, false, false));
        }

        [Test]
        public void RecordGate_DiscardsUnderHalfSecond()
        {
            var g = new RecordGate();
            g.Start(10f);
            Assert.IsFalse(g.Stop(10.3f));
            Assert.IsFalse(g.Recording);
            g.Start(20f);
            Assert.IsTrue(g.Stop(20.5f));
            Assert.IsFalse(g.Stop(21f), "nothing was recording");
        }

        [Test]
        public void RestartTap_OneTapHere_TwoTapsStart()
        {
            var t = new RestartTap();
            Assert.AreEqual(RestartKind.None, t.Press(1f));
            Assert.AreEqual(RestartKind.None, t.Poll(1.2f));
            Assert.AreEqual(RestartKind.Here, t.Poll(1.36f));
            Assert.AreEqual(RestartKind.None, t.Poll(2f));
            Assert.AreEqual(RestartKind.None, t.Press(5f));
            Assert.AreEqual(RestartKind.Start, t.Press(5.2f));
            Assert.AreEqual(RestartKind.None, t.Poll(6f), "the second tap is used up");
        }

        [Test]
        public void RestartTap_OptionOff_AlwaysHere()
        {
            var t = new RestartTap { DoubleTap = false };
            Assert.AreEqual(RestartKind.Here, t.Press(1f));
            Assert.AreEqual(RestartKind.Here, t.Press(1.1f));
        }

        [Test]
        public void Learner_HeldSwitch_IsSwitch()
        {
            var rest = new Dictionary<string, float> { ["a"] = -1f, ["b"] = 0f };
            var l = new BindingLearner(Actions.Arm, rest);
            var v = new Dictionary<string, float>(rest);
            float t = 0f;
            for (int i = 0; i < 10; i++) { t += 0.016f; l.Feed(v, t); }
            Assert.IsFalse(l.Done);
            v["a"] = 1f;
            for (int i = 0; i < 60 && !l.Done; i++) { t += 0.016f; l.Feed(v, t); }
            Assert.IsTrue(l.Done);
            Assert.AreEqual("a", l.Result.path);
            Assert.AreEqual(BindKind.Switch2, l.Result.Kind);
            Assert.IsTrue(l.Result.InRange(1f)); Assert.IsFalse(l.Result.InRange(-1f));
        }

        [Test]
        public void Learner_Pulse_IsButton_AndIgnoresSticks()
        {
            var rest = new Dictionary<string, float> { ["stick"] = 0f, ["btn"] = 0f };
            var l = new BindingLearner(Actions.Restart, rest, new[] { "stick" });
            var v = new Dictionary<string, float>(rest);
            float t = 0f;
            v["stick"] = 1f; l.Feed(v, t += 0.016f);
            Assert.IsNull(l.Candidate, "the ignored stick is not learned");
            v["stick"] = 0f; v["btn"] = 1f; l.Feed(v, t += 0.016f); l.Feed(v, t += 0.016f);
            Assert.IsFalse(l.Done);
            v["btn"] = 0f; l.Feed(v, t += 0.016f);
            Assert.IsTrue(l.Done);
            Assert.AreEqual("btn", l.Result.path);
            Assert.AreEqual(BindKind.Button, l.Result.Kind);
        }

        [Test]
        public void Learner_SwitchChangedToThreeStage_UsesTheLearnedThird()
        {
            var rest = new Dictionary<string, float> { ["a"] = -1f };
            var l = new BindingLearner(Actions.Turtle, rest);
            var v = new Dictionary<string, float> { ["a"] = 0f };     // middle position
            float t = 0f;
            for (int i = 0; i < 60 && !l.Done; i++) { t += 0.016f; l.Feed(v, t); }
            Assert.IsTrue(l.Done);
            var b = l.Result.Clone(); b.Kind = BindKind.Switch3; b.Rebuild();
            Assert.IsTrue(b.InRange(0f)); Assert.IsFalse(b.InRange(1f)); Assert.IsFalse(b.InRange(-1f));
        }

        [Test]
        public void Migration_LegacyProfile_BecomesBindings()
        {
            var set = new BindingSet();
            Assert.AreEqual(0, set.version);
            set.MigrateLegacy(new LegacySwitch("arm/x", -1f, 1f), new LegacySwitch("angle/x", 0f, 1f),
                new LegacySwitch("", 0f, 1f), new LegacySwitch("btn", 0f, 1f));
            Assert.AreEqual(BindingSet.CurrentVersion, set.version);
            Assert.IsNotNull(set.Get(Actions.Arm));
            Assert.IsNotNull(set.Get(Actions.Angle));
            Assert.IsNull(set.Get(Actions.Turtle), "an unset legacy switch stays unset");
            var re = set.Get(Actions.Restart);
            Assert.AreEqual(BindKind.Button, re.Kind);
            Assert.AreEqual("btn", re.path);
            // same decision as the old code: the value closer to "on" than to "off" is on
            var arm = set.Get(Actions.Arm);
            Assert.IsTrue(arm.InRange(1f)); Assert.IsTrue(arm.InRange(0.3f)); Assert.IsFalse(arm.InRange(-0.3f)); Assert.IsFalse(arm.InRange(-1f));
        }

        [Test]
        public void Migration_DoesNotOverwriteNewBindings_UnlessAsked()
        {
            var set = new BindingSet();
            set.Set(Sw(Actions.Arm, "new", 0f, 1f));
            set.MigrateLegacy(new LegacySwitch("old", -1f, 1f), default, default, default);
            Assert.AreEqual("new", set.Get(Actions.Arm).path);
            set.MigrateLegacy(new LegacySwitch("old", -1f, 1f), default, default, default, true);
            Assert.AreEqual("old", set.Get(Actions.Arm).path);
        }

        [Test]
        public void KeyMap_DefaultsConflictsAndJson()
        {
            var k = new KeyMap();
            Assert.AreEqual("R", k.Get(Actions.Restart));
            Assert.AreEqual("I", k.Get(Actions.SpawnSet));
            Assert.AreEqual("F9", k.Get(Actions.Record));
            foreach (var a in Actions.All) Assert.AreEqual(0, k.ConflictsOf(a.id).Count, "default keys clash: " + a.id);
            k.Set(Actions.Night, "R");
            CollectionAssert.AreEqual(new[] { Actions.Night }, k.ConflictsOf(Actions.Restart));
            k.Set(Actions.Osd, "");
            var k2 = KeyMap.FromJson(k.ToJson());
            Assert.AreEqual("R", k2.Get(Actions.Night));
            Assert.AreEqual("", k2.Get(Actions.Osd));
            Assert.AreEqual("I", k2.Get(Actions.SpawnSet));
            Assert.IsTrue(k2.IsDefault(Actions.SpawnSet));
            Assert.IsFalse(k2.IsDefault(Actions.Night));
            k2.ResetAll();
            Assert.AreEqual("N", k2.Get(Actions.Night));
            Assert.AreEqual(0, KeyMap.FromJson("kaputt{").ConflictsOf(Actions.Arm).Count);
        }

        [Test]
        public void Actions_IdsAreUnique_AndRecordSupportsBothKinds()
        {
            var seen = new HashSet<string>();
            foreach (var a in Actions.All) Assert.IsTrue(seen.Add(a.id), a.id);
            Assert.AreEqual(ActionKind.Toggle, Actions.KindOf(Actions.Record));
        }
    }

    public class StartPointTests
    {
        [Test]
        public void CustomNames_CountUp()
        {
            var l = StartPointList.CreateDefaults("Wiese", new StartPoint { name = "Testwiese Start", x = 0, z = -3 });
            Assert.AreEqual(1, l.Count);
            Assert.AreEqual("Eigener Punkt 1", l.Add(1, 0, 2, 90).name);
            Assert.AreEqual("Eigener Punkt 2", l.Add(1, 0, 2, 90).name);
            l.Remove(1);
            Assert.AreEqual("Eigener Punkt 3", l.Add(1, 0, 2, 90).name, "numbers are not reused while a higher one exists");
        }

        [Test]
        public void Selection_WrapsAndSurvivesRemoval()
        {
            var l = StartPointList.CreateDefaults("Koblenz", new StartPoint { name = "Start" });
            int playgrounds = new List<StartPoint>(StartPointList.KoblenzPlaygrounds()).Count;
            Assert.AreEqual(6 + playgrounds, l.Count);
            l.Prev(); Assert.AreEqual(5 + playgrounds, l.active);
            l.Next(); Assert.AreEqual(0, l.active);
            l.SetActive(3);
            l.Remove(1);
            Assert.AreEqual("Altstadt Florinsmarkt", l.Active.name, "the active point stays the same one");
            l.Remove(l.active);
            Assert.IsNotNull(l.Active);
            while (l.Count > 1) l.Remove(0);
            Assert.IsFalse(l.Remove(0), "the last point stays");
        }

        [Test]
        public void Rename_TrimsAndKeepsOldNameWhenEmpty()
        {
            var l = StartPointList.CreateDefaults("Wiese", new StartPoint { name = "A" });
            l.Rename(0, "  Wiese Mitte ");
            Assert.AreEqual("Wiese Mitte", l.points[0].name);
            l.Rename(0, "   ");
            Assert.AreEqual("Wiese Mitte", l.points[0].name);
            l.Rename(0, new string('x', 80));
            Assert.AreEqual(40, l.points[0].name.Length);
        }

        [Test]
        public void Json_RoundTrip_KeepsEverything()
        {
            var l = StartPointList.CreateDefaults("Koblenz", new StartPoint { name = "Start \"Eck\"", x = 1.5f, y = 4.25f, z = -2f, hasY = true, yaw = 30f });
            l.Add(10.5f, 7.125f, -20.75f, -90f, 1.5f);
            l.SetActive(2);
            var l2 = StartPointList.FromJson(l.ToJson(), "Koblenz");
            Assert.IsNotNull(l2);
            Assert.AreEqual(l.Count, l2.Count);
            Assert.AreEqual(2, l2.active);
            Assert.AreEqual("Start \"Eck\"", l2.points[0].name);
            Assert.AreEqual(4.25f, l2.points[0].y, 1e-4f);
            Assert.IsTrue(l2.points[0].hasY);
            Assert.IsFalse(l2.points[1].hasY);
            int last = l2.Count - 1;      // the point added last (after the built-in ones)
            Assert.AreEqual(270f, l2.points[last].yaw, 1e-3f);
            Assert.AreEqual(1.5f, l2.points[last].height, 1e-4f);
            Assert.AreEqual("Eigener Punkt 1", l2.points[last].name);
        }

        [Test]
        public void Json_Garbage_GivesNull_AndBadActiveIsClamped()
        {
            Assert.IsNull(StartPointList.FromJson("", "Wiese"));
            Assert.IsNull(StartPointList.FromJson("{ nope", "Wiese"));
            Assert.IsNull(StartPointList.FromJson("{\"points\": []}", "Wiese"));
            var l = StartPointList.FromJson("{\"active\": 99, \"points\": [{\"name\":\"A\",\"x\":1,\"z\":2}]}", "Wiese");
            Assert.AreEqual(0, l.active);
            Assert.AreEqual("A", l.Active.name);
        }

        [Test]
        public void Defaults_Koblenz_HasTheFivePlacesAfterTheSceneStart()
        {
            var l = StartPointList.CreateDefaults("Koblenz", new StartPoint { name = "Bisheriger Start" });
            Assert.AreEqual("Bisheriger Start", l.points[0].name);
            string all = string.Join("|", l.points.ConvertAll(p => p.name));
            foreach (var n in new[] { "Deutsches Eck", "Rheinufer", "Florinsmarkt", "Wasserspielplatz", "Seilbahn" }) StringAssert.Contains(n, all);
            Assert.AreEqual(1, StartPointList.CreateDefaults("Wiese", new StartPoint { name = "Start" }).Count);
        }

        [Test]
        public void YawTo_PointsNorthEastSouthWest()
        {
            Assert.AreEqual(0f, StartPointList.YawTo(0, 0, 0, 10), 1e-3f);
            Assert.AreEqual(90f, StartPointList.YawTo(0, 0, 10, 0), 1e-3f);
            Assert.AreEqual(180f, StartPointList.YawTo(0, 0, 0, -10), 1e-3f);
            Assert.AreEqual(270f, StartPointList.YawTo(0, 0, -10, 0), 1e-3f);
            Assert.AreEqual(350f, StartPointList.Norm(-10f), 1e-3f);
        }

        [Test]
        public void SpawnCheck_Judge()
        {
            Assert.AreEqual(SpawnVerdict.Ok, SpawnCheck.Judge(4f, 2.4f, false));
            Assert.AreEqual(SpawnVerdict.Water, SpawnCheck.Judge(-3f, 2.4f, false));
            Assert.AreEqual(SpawnVerdict.Ok, SpawnCheck.Judge(2.4f, 2.4f, false), "right at the surface line is a quay, not water");
            Assert.AreEqual(SpawnVerdict.Blocked, SpawnCheck.Judge(4f, 2.4f, true));
            Assert.AreEqual(SpawnVerdict.Ok, SpawnCheck.Judge(-3f, float.NaN, false), "no water on the meadow");
        }

        [Test]
        public void SpawnCheck_FindsNearestFreeSpot()
        {
            // a river for x < 0 and a building around (5, 0) with radius 3
            SpawnVerdict Judge(float x, float z)
            {
                if (x < 0f) return SpawnVerdict.Water;
                return (x - 5f) * (x - 5f) + z * z < 9f ? SpawnVerdict.Blocked : SpawnVerdict.Ok;
            }
            Assert.IsTrue(SpawnCheck.FindNearest(20f, 0f, Judge, 1f, 10f, out float fx, out float fz, out var first));
            Assert.AreEqual(SpawnVerdict.Ok, first); Assert.AreEqual(20f, fx);
            Assert.IsTrue(SpawnCheck.FindNearest(5f, 0f, Judge, 1f, 10f, out fx, out fz, out first));
            Assert.AreEqual(SpawnVerdict.Blocked, first);
            Assert.AreEqual(SpawnVerdict.Ok, Judge(fx, fz));
            Assert.LessOrEqual((fx - 5f) * (fx - 5f) + fz * fz, 4.5f * 4.5f, "found within a few metres");
            Assert.IsFalse(SpawnCheck.FindNearest(-30f, 0f, (x, z) => SpawnVerdict.Water, 1f, 5f, out _, out _, out first));
            Assert.AreEqual(SpawnVerdict.Water, first);
        }
    }

    public class RecMathTests
    {
        [Test]
        public void Crop_SixteenTenIsCroppedTopAndBottom_SixteenNineStays()
        {
            RecMath.CropToFill(1440, 900, out float x0, out float y0, out float w, out float h);
            Assert.AreEqual(0f, x0, 1e-4f); Assert.AreEqual(1f, w, 1e-4f);
            Assert.AreEqual(0.9f, h, 1e-3f); Assert.AreEqual(0.05f, y0, 1e-3f);
            RecMath.CropToFill(1920, 1080, out x0, out y0, out w, out h);
            Assert.AreEqual(1f, w, 1e-4f); Assert.AreEqual(1f, h, 1e-4f);
            RecMath.CropToFill(3440, 1440, out x0, out y0, out w, out h);   // ultrawide: sides cut
            Assert.AreEqual(1f, h, 1e-4f); Assert.Less(w, 0.8f); Assert.AreEqual((1f - w) * 0.5f, x0, 1e-4f);
        }

        [Test]
        public void FitSize_KeepsTheShape_AtMost1080p()
        {
            RecMath.FitSize(1440, 900, out int w, out int h);
            Assert.AreEqual(1728, w); Assert.AreEqual(1080, h);
            RecMath.FitSize(1920, 1080, out w, out h);
            Assert.AreEqual(1920, w); Assert.AreEqual(1080, h);
            RecMath.FitSize(3440, 1440, out w, out h);
            Assert.AreEqual(1920, w); Assert.AreEqual(804, h);
            RecMath.FitSize(2560, 1664, out w, out h);
            Assert.LessOrEqual(w, 1920); Assert.AreEqual(1080, h); Assert.AreEqual(0, w % 2);
        }

        [Test]
        public void FrameIndex_SkipsDuplicatesAndNames()
        {
            Assert.AreEqual(0, RecMath.FrameIndex(0.0, 30));
            Assert.AreEqual(1, RecMath.FrameIndex(1.0 / 30, 30));
            Assert.AreEqual(RecMath.FrameIndex(0.040, 30), RecMath.FrameIndex(0.0499, 30));
            Assert.AreEqual("FPV Koblenz 2026-12-12 14-30-05.mp4", RecMath.FileName(new DateTime(2026, 12, 12, 14, 30, 5)));
            Assert.AreEqual("01:05", RecMath.Clock(65.9));
            Assert.Greater(RecMath.BitrateKbps(60), RecMath.BitrateKbps(30));
        }

        [Test]
        public void MiniJson_ParsesNestedAndEscapes()
        {
            var o = MiniJson.Parse("{\"a\": [1, 2.5, true, null, \"x\\n\\u0041\"], \"b\": {\"c\": -3e2}}") as Dictionary<string, object>;
            var a = (List<object>)o["a"];
            Assert.AreEqual(5, a.Count);
            Assert.AreEqual(2.5, (double)a[1]);
            Assert.AreEqual("x\nA", (string)a[4]);
            Assert.AreEqual(-300.0, MiniJson.GetNum((Dictionary<string, object>)o["b"], "c"));
            Assert.IsNull(MiniJson.TryParse("[1, 2"));
            Assert.AreEqual("\"a\\\"b\"", MiniJson.Quote("a\"b"));
        }
    }
}

namespace FPVSim.Tests
{
    public class RecPathsTests
    {
        [Test]
        public void Default_IsICloud_FallbackWhenMissing()
        {
            const string home = "/Users/pilot";
            string p = FPVSim.Core.RecPaths.Resolve("", home, d => true, out bool fb);
            Assert.AreEqual("/Users/pilot/Library/Mobile Documents/com~apple~CloudDocs/CLAUDE/FPV Koblenz/Aufnahmen", p);
            Assert.IsFalse(fb);
            p = FPVSim.Core.RecPaths.Resolve(null, home, d => false, out fb);
            Assert.AreEqual("/Users/pilot/Movies/FPV Koblenz", p);
            Assert.IsTrue(fb);
            p = FPVSim.Core.RecPaths.Resolve(" /tmp/x ", home, d => false, out fb);
            Assert.AreEqual("/tmp/x", p);
            Assert.IsFalse(fb);
            StringAssert.StartsWith("/Users/pilot/Movies/FPV Koblenz/", FPVSim.Core.RecPaths.Staging(home));
        }
    }
}
