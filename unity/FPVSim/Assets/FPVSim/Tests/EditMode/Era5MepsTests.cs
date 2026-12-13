using System;
using System.Linq;
using FPVSim.Core;
using NUnit.Framework;
using NVec = System.Numerics.Vector3;

namespace FPVSim.Tests
{
    /// <summary>
    /// "ERA 5 O4 MEPS": its own slot after the older drones, its own flight profile fitted to the maker's thrust tables
    /// (SZ2207 V2 1750KV and 1950KV with SZ5145 props at 25.2 V, tools/drohnen/era5/physics_fit.py), and the old era5 untouched.
    /// </summary>
    public class Era5MepsTests
    {
        // maker's table, 25.2 V, SZ5145: throttle 10..100 %, thrust per motor in g
        static readonly float[] Thrust1750 = { 25.6f, 105.9f, 238.5f, 413.5f, 597.5f, 809.5f, 1055.4f, 1286.9f, 1478.7f, 1638.7f };
        static readonly float[] Thrust1950 = { 34.9f, 143.8f, 324.5f, 532.3f, 755.6f, 1024.7f, 1279.5f, 1495.0f, 1655.3f, 1778.5f };

        static float GramsPerMotor(QuadSpec q, float u) => new QuadDynamics(q).SteadyThrust(u) / 4f / QuadDynamics.Gravity * 1000f;

        [Test]
        public void Era5Meps_IsAppendedWithItsOwnSlotAndClass()
        {
            var ids = Presets.All().Select(p => p.id).ToArray();
            Assert.AreEqual("era5meps", ids[5], "sixth slot (key 6), the older drones keep theirs");
            CollectionAssert.AreEqual(new[] { "meteor75pro", "pavo20", "nazgul5", "era5", "air65ii" }, ids.Take(5).ToArray());
            Assert.AreEqual("era5meps", Presets.ClassOf("era5meps"));
            StringAssert.StartsWith("ERA 5 O4 MEPS", Presets.ById("era5meps").displayName);
        }

        [Test]
        public void Era5Meps_ThrustFollowsTheMakerTable1750KV()
        {
            var q = Presets.Era5Meps();
            for (int k = 2; k < 10; k++)                     // 30..100 %: the two lowest points are the least exact on a test stand
            {
                float u = (k + 1) / 10f;
                Assert.That(GramsPerMotor(q, u), Is.EqualTo(Thrust1750[k]).Within(8).Percent, "Gas " + (k + 1) * 10 + " %");
            }
        }

        [Test]
        public void Era5Meps_1950KVVariantHasItsOwnProfile()
        {
            var q = Presets.Era5Meps();
            q.motor = Presets.Era5MepsMotor1950();
            Assert.AreEqual(1950f, q.motor.kv);
            Assert.AreNotEqual(Presets.Era5MepsMotor1750().resistance, q.motor.resistance);
            for (int k = 2; k < 10; k++)
            {
                float u = (k + 1) / 10f;
                Assert.That(GramsPerMotor(q, u), Is.EqualTo(Thrust1950[k]).Within(12).Percent, "Gas " + (k + 1) * 10 + " %");
            }
            CollectionAssert.Contains(PartsLibrary.Motors("era5meps").Select(m => m.name).ToArray(), "SZ2207 V2 1950KV");
        }

        [Test]
        public void Era5Meps_HoverThrottleAndThrustToWeight()
        {
            var q = Presets.Era5Meps();
            float hover = SetupStats.HoverThrottle(q);
            Assert.That(hover, Is.InRange(0.15f, 0.30f), "hover throttle (table: 148 g per motor between 20 and 30 % throttle)");
            Assert.AreEqual(100f * hover, q.rates.thrHover, 1f, "thr_hover = computed hover point");
            float twr = new QuadDynamics(q).SteadyThrust(1f) / (q.TotalMass * QuadDynamics.Gravity);
            Assert.That(twr, Is.InRange(10f, 12f), "4 x 1639 g against ~591 g");
        }

        [Test]
        public void Era5Meps_WeightAndSizeOfTheBuild()
        {
            var q = Presets.Era5Meps();
            Assert.That(q.TotalMass, Is.EqualTo(0.591f).Within(0.01f), "all-up weight from the parts list");
            Assert.AreEqual(0.035f, q.motor.mass, 1e-6f, "35 g per motor (V2)");
            float diag = 2f * MathF.Sqrt(q.frame.motorOffsetX * q.frame.motorOffsetX + q.frame.motorOffsetZ * q.frame.motorOffsetZ);
            Assert.AreEqual(0.225f, diag, 0.002f, "225 mm wheelbase");
            Assert.AreEqual(6, q.battery.cells);
            Assert.AreEqual(1750f, q.motor.kv);
            Assert.AreEqual(0.1295f, q.prop.diameter, 1e-4f, "5.1 inch");
            Assert.IsFalse(q.frame.propGuards);
            Assert.IsTrue(q.prop.breakable);
        }

        [Test]
        public void Era5Meps_FliesAndHoldsAHover()
        {
            var q = Presets.Era5Meps();
            var d = new QuadDynamics(q);
            float u = 0.055f + SetupStats.HoverThrottle(q) * (1f - 0.055f);
            var cmd = new[] { u, u, u, u };
            for (int k = 0; k < 2000; k++) d.Step(cmd, NVec.Zero, NVec.Zero, 100f, 0.001f);
            float lift = (d.Thrust[0] + d.Thrust[1] + d.Thrust[2] + d.Thrust[3]) / (q.TotalMass * QuadDynamics.Gravity);
            Assert.That(lift, Is.InRange(0.93f, 1.07f), "hover command holds the weight (battery sag included)");
            Assert.That(d.RpmOf(0), Is.InRange(9000f, 14000f), "hover rpm");
        }

        [Test]
        public void Era5_StaysAsItWas()
        {
            var q = Presets.Era5();
            Assert.AreEqual("era5", q.id);
            Assert.AreEqual(1950f, q.motor.kv);
            StringAssert.StartsWith("2306.5", q.motor.name);
            Assert.AreEqual(0.42f, q.frame.massWithoutBattery, 1e-6f);
            Assert.AreEqual("era5", Presets.ClassOf("era5"));
        }
    }
}
