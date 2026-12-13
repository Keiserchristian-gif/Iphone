using System;
using System.Linq;
using FPVSim.Core;
using NUnit.Framework;
using NVec = System.Numerics.Vector3;

namespace FPVSim.Tests
{
    /// <summary>The built-in drones as a set: plausible weight, thrust and hover throttle, no maker names, parts lists, and that they fly.</summary>
    public class PresetTests
    {
        static readonly string[] MakerWords =
        {
            "betafpv", "itsfpv", "it's", "iflight", "t-motor", "tmotor", "axis", "gemfan", "tattu", "lava", "dji", "gnb", "emax", "happymodel",
            "meps", "sz22", "sz51", "sz49", "meteor", "pavo", "nazgul", "air65", "era 5", "o4", "matrix", "caddx", "runcam", "foxeer",
        };

        static float MaxThrustToWeight(QuadSpec spec)
        {
            var d = new QuadDynamics(spec);
            var full = new float[] { 1, 1, 1, 1 };
            for (int k = 0; k < 1500; k++) d.Step(full, NVec.Zero, NVec.Zero, 100f, 0.001f);
            return (d.Thrust[0] + d.Thrust[1] + d.Thrust[2] + d.Thrust[3]) / (spec.TotalMass * QuadDynamics.Gravity);
        }

        [Test]
        public void All_IdsAreUniqueAndTheOldOnesKeepTheirPlaces()
        {
            var ids = Presets.All().Select(p => p.id).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            // the saved drone index (PlayerPrefs) and the menu order stay valid: new drones are only appended
            CollectionAssert.AreEqual(new[] { "meteor75pro", "pavo20", "nazgul5" }, ids.Take(3).ToArray());
            CollectionAssert.Contains(ids, "era5");
            CollectionAssert.Contains(ids, "air65ii");
            foreach (var id in ids) Assert.IsNotNull(Presets.ById(id), id);
        }

        [Test]
        public void All_ThrustToWeightAndMassArePlausibleForTheirClass()
        {
            foreach (var q in Presets.All())
            {
                bool five = Presets.ClassOf(q.id) == "five" || Presets.ClassOf(q.id) == "era5" || Presets.ClassOf(q.id) == "era5meps";
                float twr = MaxThrustToWeight(q);
                if (five)
                {
                    Assert.That(twr, Is.InRange(5f, 12f), q.id + " thrust to weight");
                    Assert.That(q.TotalMass, Is.InRange(0.45f, 0.85f), q.id + " all-up weight (kg)");
                }
                else
                {
                    Assert.That(twr, Is.InRange(2.5f, 7f), q.id + " thrust to weight");
                    Assert.Less(q.TotalMass, 0.2f, q.id + " all-up weight (kg)");
                }
            }
        }

        [Test]
        public void All_HoverThrottleIsBetween10And60Percent()
        {
            foreach (var q in Presets.All())
            {
                float hover = SetupStats.HoverThrottle(q);
                Assert.That(hover, Is.InRange(0.10f, 0.60f), q.id + " hover throttle");
                Assert.AreEqual(100f * hover, q.rates.thrHover, 1f, q.id + " thr_hover is not the real hover point");
                Assert.AreEqual(q.rates.thrMid, q.rates.thrHover, 1e-4f, q.id + " thr_mid = thr_hover");
            }
        }

        [Test]
        public void New_DronesShowNoMakerNames()
        {
            // every drone, every part the workshop offers: no maker or product name anywhere the player can see it
            foreach (var q in Presets.All())
            {
                var parts = new System.Collections.Generic.List<string> { q.displayName, q.frame.name, q.motor.name, q.prop.name, q.battery.name };
                string cls = Presets.ClassOf(q.id);
                foreach (var m in PartsLibrary.Motors(cls)) parts.Add(m.name);
                foreach (var p in PartsLibrary.Props(cls)) parts.Add(p.name);
                foreach (var b in PartsLibrary.Batteries(cls)) parts.Add(b.name);
                var text = string.Join(" | ", parts).ToLowerInvariant();
                foreach (var w in MakerWords) Assert.IsFalse(text.Contains(w), q.id + " shows \"" + w + "\": " + text);
            }
            var names = Presets.All().Select(q => q.displayName).ToArray();
            CollectionAssert.AllItemsAreUnique(names, "every drone needs a name of its own");
            StringAssert.StartsWith("Whoop 65", Presets.ById("air65ii").displayName);
            StringAssert.StartsWith("Freestyle 5\" Carbon", Presets.ById("era5").displayName);
        }

        [Test]
        public void OldSavedPartNames_GetTheirNeutralNames()
        {
            var s = SetupData.From(Presets.Era5Meps());
            s.motor.name = "SZ2207 V2 1950KV"; s.prop.name = "SZ5145 5.1x4.5x3 (rauchschwarz)";
            float kv = s.motor.kv;
            s.NeutralizePartNames();
            Assert.AreEqual("2207 1950KV", s.motor.name);
            Assert.AreEqual("5.1x4.5x3 (rauchschwarz)", s.prop.name);
            Assert.AreEqual(kv, s.motor.kv, "only the name changes");
            Assert.AreEqual("6S 1300mAh", PartsLibrary.NeutralName("6S 1300mAh"));
        }

        [Test]
        public void Air65II_MatchesTheDatasheet()
        {
            var q = Presets.Air65II();
            Assert.AreEqual(0.0178f, q.frame.massWithoutBattery, 1e-6f, "17.8 g without battery");
            Assert.AreEqual(0.0082f, q.battery.mass, 1e-6f, "8.2 g for the 320 mAh 1S pack");
            Assert.AreEqual(1, q.battery.cells);
            Assert.IsTrue(q.battery.highVoltage);
            Assert.AreEqual(25000f, q.motor.kv);
            StringAssert.StartsWith("0702", q.motor.name);
            Assert.AreEqual(0.031f, q.prop.diameter, 1e-5f, "31 mm props");
            Assert.IsTrue(q.frame.propGuards, "ducts");
            // 65 mm wheelbase = distance of diagonal motors
            float diag = 2f * MathF.Sqrt(q.frame.motorOffsetX * q.frame.motorOffsetX + q.frame.motorOffsetZ * q.frame.motorOffsetZ);
            Assert.AreEqual(0.065f, diag, 0.0015f);
            Assert.AreEqual("whoop65", Presets.ClassOf("air65ii"));
        }

        [Test]
        public void Era5_MatchesTheListing()
        {
            var q = Presets.Era5();
            float diag = 2f * MathF.Sqrt(q.frame.motorOffsetX * q.frame.motorOffsetX + q.frame.motorOffsetZ * q.frame.motorOffsetZ);
            Assert.AreEqual(0.225f, diag, 0.002f, "225 mm wheelbase");
            Assert.AreEqual(6, q.battery.cells);
            StringAssert.StartsWith("2306.5", q.motor.name);
            Assert.AreEqual(1950f, q.motor.kv);
            Assert.That(q.prop.diameter, Is.InRange(0.125f, 0.132f), "5 inch props (frame takes up to 5.2 inch)");
            Assert.IsFalse(q.frame.propGuards);
            Assert.AreEqual("era5", Presets.ClassOf("era5"));
        }

        [Test]
        public void PartsLibrary_ListsEachPresetsOwnPartsFirst()
        {
            foreach (var q in Presets.All())
            {
                string cls = Presets.ClassOf(q.id);
                if (cls == "five") continue;   // the Nazgul's own parts are the library's generic 5" defaults
                Assert.AreEqual(q.motor.name, PartsLibrary.Motors(cls)[0].name, q.id);
                Assert.AreEqual(q.prop.name, PartsLibrary.Props(cls)[0].name, q.id);
                Assert.AreEqual(q.battery.name, PartsLibrary.Batteries(cls)[0].name, q.id);
                Assert.GreaterOrEqual(PartsLibrary.Motors(cls).Count, 3, q.id);
                // every library part must build a flyable drone
                foreach (var m in PartsLibrary.Motors(cls))
                    foreach (var p in PartsLibrary.Props(cls))
                    {
                        var s = SetupData.From(q);
                        s.motor = SetupData.Copy(m); s.prop = SetupData.Copy(p);
                        Assert.DoesNotThrow(() => s.Build(), q.id + " " + m.name + " " + p.name);
                    }
            }
        }

        [Test]
        public void SetupData_RoundTripsThroughBuildForTheNewDrones()
        {
            foreach (var id in new[] { "era5", "air65ii" })
            {
                var preset = Presets.ById(id);
                var s = SetupData.From(preset);
                Assert.AreEqual(id, s.baseId);
                var built = s.Build();
                Assert.AreEqual(preset.TotalMass, built.TotalMass, 1e-6f, id);
                Assert.AreEqual(preset.motor.kv, built.motor.kv);
                Assert.AreEqual(preset.rates.thrHover, built.rates.thrHover);
                CollectionAssert.AreEqual(preset.pids.p, built.pids.p);
                Assert.AreEqual(preset.propsOut, built.propsOut);
                // a changed setup comes back changed and does not touch the preset
                s.battery = SetupData.Copy(PartsLibrary.Batteries(Presets.ClassOf(id))[1]);
                s.rates.thrHover = s.rates.thrMid = 40;
                var b2 = s.Build();
                Assert.AreEqual(PartsLibrary.Batteries(Presets.ClassOf(id))[1].name, b2.battery.name);
                Assert.AreEqual(preset.battery.name, Presets.ById(id).battery.name);
            }
        }

        [Test]
        public void New_DronesHoverWithoutDriftingAndLookStable()
        {
            foreach (var id in new[] { "era5", "air65ii" })
            {
                var q = Presets.ById(id);
                float stick = TestFlight.HoverStick(q);
                Assert.AreEqual(SetupStats.Of(q).hoverThrottlePct / 100f, stick, 0.04f, id + " hover stick");
                var b = new TestFlight(q);
                b.Fc.Mode = FlightMode.Angle;
                for (int k = 0; k < 1500; k++) b.Step(new Sticks { Throttle = stick });   // the hover stick is a balance point: after ~2 s every preset (also the old ones) slowly tips off it
                float drift = new System.Numerics.Vector2(b.Pos.X, b.Pos.Z).Length();
                Assert.Less(drift, 0.3f, id + " drifts sideways in Angle mode with centred sticks");
                Assert.Less(MathF.Abs(b.Pos.Y - 50f), 0.5f, id + " climbs or sinks at the hover stick");
            }
        }

        [Test]
        public void New_DronesCanFlip()
        {
            foreach (var id in new[] { "era5", "air65ii" })
            {
                var q = Presets.ById(id);
                var b = new TestFlight(q);
                float stick = TestFlight.HoverStick(q);
                for (int k = 0; k < 500; k++) b.Step(new Sticks { Throttle = stick });
                // full right roll stick in Acro for 0.6 s: more than one turn at 670 deg/s centre-to-max rates
                double turned = 0;
                for (int k = 0; k < 600; k++)
                {
                    b.Step(new Sticks { Throttle = stick, Roll = 1f });
                    turned += b.W.Length() * 0.001;
                }
                Assert.Greater(turned * 57.3, 330.0, id + " does not complete a flip in 0.6 s");
            }
        }
    }
}
