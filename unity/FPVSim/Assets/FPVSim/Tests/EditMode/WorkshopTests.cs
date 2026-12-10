using FPVSim.Core;
using NUnit.Framework;
using NVec = System.Numerics.Vector3;

namespace FPVSim.Tests
{
    public class WorkshopTests
    {
        [Test]
        public void Setup_RoundTripKeepsThePreset()
        {
            foreach (var preset in Presets.All())
            {
                var built = SetupData.From(preset).Build();
                Assert.AreEqual(preset.TotalMass, built.TotalMass, 1e-6f, preset.id);
                Assert.AreEqual(preset.frame.inertia.X, built.frame.inertia.X, 1e-9f, preset.id);
                Assert.AreEqual(preset.rates.srate[0], built.rates.srate[0], preset.id);
                Assert.AreEqual(preset.motor.kv, built.motor.kv, preset.id);
            }
        }

        [Test]
        public void Setup_BuildDoesNotShareArraysWithTheSetup()
        {
            var s = SetupData.From(Presets.Nazgul5());
            var q = s.Build();
            s.rates.srate[0] = 100;
            s.pids.p[0] = 10;
            Assert.AreEqual(82f, q.rates.srate[0]);
            Assert.AreEqual(59f, q.pids.p[0]);
        }

        [Test]
        public void Setup_HeavierBatteryScalesInertia()
        {
            var s = SetupData.From(Presets.Nazgul5());
            var light = s.Build();
            s.battery = PartsLibrary.Batteries("five").Find(b => b.name == "6S 1300mAh");
            var heavy = s.Build();
            Assert.Greater(heavy.frame.inertia.Z, light.frame.inertia.Z);
            Assert.AreEqual(heavy.TotalMass / light.TotalMass, heavy.frame.inertia.Z / light.frame.inertia.Z, 1e-4f);
        }

        /// <summary>Every motor/prop/battery combination the workshop offers must be flyable.</summary>
        [Test]
        public void Library_AllCombinationsAreFlyable()
        {
            foreach (var preset in Presets.All())
            {
                string cls = Presets.ClassOf(preset.id);
                foreach (var m in PartsLibrary.Motors(cls))
                foreach (var p in PartsLibrary.Props(cls))
                foreach (var b in PartsLibrary.Batteries(cls))
                {
                    var s = SetupData.From(preset);
                    s.motor = m; s.prop = p; s.battery = b;
                    var q = s.Build();
                    var st = SetupStats.Of(q);
                    string what = $"{preset.id}: {m.name} / {p.name} / {b.name} -> TWR {st.thrustToWeight:F1}";
                    Assert.Greater(st.thrustToWeight, 1.8f, what);
                    Assert.Less(st.thrustToWeight, 16f, what);

                    // short full-throttle burst: no NaN, motors stay below a sane tip speed
                    var d = new QuadDynamics(q);
                    var full = new float[] { 1, 1, 1, 1 };
                    for (int k = 0; k < 800; k++) d.Step(full, NVec.Zero, NVec.Zero, 100f, 0.001f);
                    float tip = d.Omega[0] * q.prop.diameter * 0.5f;
                    Assert.IsFalse(float.IsNaN(d.Force.Y), what);
                    Assert.Less(tip, 330f, what + " (prop tip supersonic)");
                }
            }
        }

        const string Diff = @"# diff all

# version
# Betaflight / STM32F7X2 (S7X2) 4.5.2 Jun  1 2025 / 12:00:00 (abc) MSP API: 1.46

# master
set motor_kv = 1750
set dshot_idle_value = 450
set yaw_motors_reversed = ON

profile 0
set p_roll = 59
set d_roll = 54
set f_pitch = 122

profile 1
set p_roll = 30

rateprofile 0
set roll_srate = 82
set pitch_srate = 82
set thr_expo = 30

# restore original profile selection
profile 0

# restore original rateprofile selection
rateprofile 0
";

        [Test]
        public void Cli_DiffUsesSelectedProfilesAndDefaults()
        {
            var s = SetupData.From(Presets.Pavo20());
            var r = BetaflightCli.Apply(s, Diff);
            Assert.IsTrue(r.wasDiff);
            Assert.AreEqual(0, r.pidProfile);
            Assert.AreEqual(59f, s.pids.p[0]);       // profile 0, not 1
            Assert.AreEqual(47f, s.pids.p[1]);       // not in diff -> Betaflight default
            Assert.AreEqual(54f, s.pids.d[0]);
            Assert.AreEqual(122f, s.pids.f[1]);
            Assert.AreEqual(82f, s.rates.srate[0]);
            Assert.AreEqual(67f, s.rates.srate[2]);  // default
            Assert.AreEqual(RatesType.Actual, s.rates.type);
            Assert.AreEqual(30f, s.rates.thrExpo);
            Assert.AreEqual(4.5f, s.pids.idle, 1e-4f);
            Assert.IsTrue(s.propsOut);
            Assert.AreEqual(1750f, s.motor.kv);
        }

        [Test]
        public void Cli_SingleSetLinesChangeOnlyThoseValues()
        {
            var s = SetupData.From(Presets.Nazgul5());
            var r = BetaflightCli.Apply(s, "set roll_srate = 90\r\nset p_yaw = 70");
            Assert.AreEqual(2, r.applied);
            Assert.AreEqual(90f, s.rates.srate[0]);
            Assert.AreEqual(82f, s.rates.srate[1]);
            Assert.AreEqual(70f, s.pids.p[2]);
            Assert.AreEqual(59f, s.pids.p[0]);
        }
    
        [Test]
        public void Workshop_ThrottleEditReachesTheFlightController()
        {
            // what "Übernehmen & fliegen" does: the edited setup is built and the new drone flies with it
            var preset = Presets.Nazgul5();
            var edit = SetupData.From(preset).Clone();
            edit.rates.thrMid = 50; edit.rates.thrHover = 21; edit.rates.thrExpo = 0;
            var fc = new FlightController(edit.Build(), new float[] { 1, -1, 1, -1 }, new NVec[4]);
            fc.SetArmed(true);
            fc.Step(new Sticks { Throttle = 0.5f }, NVec.Zero, NVec.UnitY, 0.001f);
            Assert.AreEqual(0.5f, fc.ThrottleStick, 1e-6f, "OSD THR shows the stick, like Betaflight");
            Assert.AreEqual(Rates.Throttle(edit.rates, 0.5f), fc.ThrottleOut, 1e-6f, "the edited curve is flown");
            Assert.AreEqual(0.236f, fc.ThrottleOut, 1e-3f);
            Assert.AreNotEqual(Rates.Throttle(preset.rates, 0.5f), fc.ThrottleOut);
        }

        [Test]
        public void Setup_CloneIsIndependent_IncludingDMin()
        {
            var a = SetupData.From(Presets.Nazgul5());
            var b = a.Clone();
            b.pids.dMin[0] = 1; b.rates.thrMid = 50; b.rates.thrHover = 21;
            Assert.AreNotEqual(1f, a.pids.dMin[0], "Abbrechen must be able to restore D Min");
            Assert.AreEqual(21f, a.rates.thrMid);
        }

        [Test]
        public void Setup_OldSaveWithoutHover_KeepsMid()
        {
            var s = SetupData.From(Presets.Nazgul5());
            s.rates.thrMid = 50; s.rates.thrHover = 33;
            s.FillMissingThrHover();
            Assert.AreEqual(50f, s.rates.thrMid);
            Assert.AreEqual(50f, s.rates.thrHover);
        }
}
}
