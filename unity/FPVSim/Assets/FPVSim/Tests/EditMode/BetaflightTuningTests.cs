using FPVSim.Core;
using NUnit.Framework;
using NVec = System.Numerics.Vector3;

namespace FPVSim.Tests
{
    /// <summary>Rates types, PID sliders, dynamic D and their CLI import, against values worked out from the Betaflight 4.5 formulas.</summary>
    public class BetaflightTuningTests
    {
        static RateSpec Spec(RatesType type, float rc, float srate, float expo) => new RateSpec
        {
            type = type,
            rcRate = new[] { rc, rc, rc }, srate = new[] { srate, srate, srate }, expo = new[] { expo, expo, expo },
        };

        // ---------------- rates ----------------

        [Test]
        public void Rates_Betaflight()
        {
            var r = Spec(RatesType.Betaflight, 100, 70, 0);
            Assert.AreEqual(666.67f, Rates.Apply(r, 0, 1f), 0.05f);      // 200 / (1 - 0.7)
            Assert.AreEqual(153.85f, Rates.Apply(r, 0, 0.5f), 0.05f);    // 100 / (1 - 0.35)
            Assert.AreEqual(-153.85f, Rates.Apply(r, 1, -0.5f), 0.05f);
            // expo 0.5 at half stick: x = 0.5 * 0.125 * 0.5 + 0.5 * 0.5 = 0.28125 -> 56.25 / 0.65
            Assert.AreEqual(86.54f, Rates.Apply(Spec(RatesType.Betaflight, 100, 70, 50), 0, 0.5f), 0.05f);
        }

        [Test]
        public void Rates_Actual()
        {
            var r = Spec(RatesType.Actual, 7, 67, 0);
            Assert.AreEqual(670f, Rates.Apply(r, 0, 1f), 0.01f);
            Assert.AreEqual(185f, Rates.Apply(r, 0, 0.5f), 0.01f);       // 35 + 600 * 0.25
            Assert.AreEqual(76f, Rates.CenterSensitivity(r, 0), 0.01f);  // 70 deg/s per stick plus the first bit of curve
            Assert.AreEqual(0.7f + 0.06f, Rates.Apply(r, 0, 0.01f), 0.001f);
            // expo 0.5: 35 + 600 * 0.5 * (0.5^5 * 0.5 + 0.5 * 0.5)
            Assert.AreEqual(114.6875f, Rates.Apply(Spec(RatesType.Actual, 7, 67, 50), 0, 0.5f), 0.01f);
        }

        [Test]
        public void Rates_Raceflight()
        {
            // rate 370, acro+ 80, expo 50
            var r = Spec(RatesType.Raceflight, 37, 80, 50);
            Assert.AreEqual(666f, Rates.Apply(r, 0, 1f), 0.01f);         // 370 * 1.8
            Assert.AreEqual(161.875f, Rates.Apply(r, 0, 0.5f), 0.01f);   // 370 * 0.3125 * 1.4
            Assert.AreEqual(-161.875f, Rates.Apply(r, 2, -0.5f), 0.01f);
        }

        [Test]
        public void Rates_Kiss()
        {
            var r = Spec(RatesType.Kiss, 100, 70, 0);
            Assert.AreEqual(666.67f, Rates.Apply(r, 0, 1f), 0.05f);      // 2000 * 0.1 / 0.3
            Assert.AreEqual(153.85f, Rates.Apply(r, 0, 0.5f), 0.05f);    // 2000 * 0.05 / 0.65
            // rc curve 0.3: (0.125 * 0.3 + 0.5 * 0.7) * 0.1 = 0.03875 -> 2000 * 0.03875 / 0.65
            Assert.AreEqual(119.23f, Rates.Apply(Spec(RatesType.Kiss, 100, 70, 30), 0, 0.5f), 0.05f);
        }

        [Test]
        public void Rates_Quick()
        {
            // rc rate 1.00 = 200 deg/s centre, max 670
            var r = Spec(RatesType.Quick, 100, 67, 0);
            Assert.AreEqual(670f, Rates.Apply(r, 0, 1f), 0.05f);
            Assert.AreEqual(154.02f, Rates.Apply(r, 0, 0.5f), 0.05f);    // 100 / (1 - 0.5 * 0.701493)
            Assert.AreEqual(200f, Rates.CenterSensitivity(r, 0), 8f);
            // expo 0.5 (quick_rates_rc_expo off): curve 0.3125 -> 100 / (1 - 0.3125 * 0.701493)
            Assert.AreEqual(128.08f, Rates.Apply(Spec(RatesType.Quick, 100, 67, 50), 0, 0.5f), 0.05f);
            // a max rate below the centre rate is raised to it
            Assert.AreEqual(200f, Rates.Apply(Spec(RatesType.Quick, 100, 10, 0), 0, 1f), 0.01f);
        }

        [Test]
        public void Rates_AreLimitedTo1998()
        {
            Assert.AreEqual(1998f, Rates.Apply(Spec(RatesType.Betaflight, 255, 100, 0), 0, 1f));
            Assert.AreEqual(-1998f, Rates.Apply(Spec(RatesType.Kiss, 255, 99, 0), 0, -1f));
            Assert.AreEqual(1998f, Rates.Apply(Spec(RatesType.Raceflight, 200, 255, 0), 0, 1f));
            Assert.AreEqual(1990f, Rates.Apply(Spec(RatesType.Actual, 20, 199, 0), 0, 1f), 0.01f);
        }

        [Test]
        public void Rates_EnumKeepsOldValues()
        {
            // saved setups store the number
            Assert.AreEqual(0, (int)RatesType.Betaflight);
            Assert.AreEqual(1, (int)RatesType.Actual);
        }

        [Test]
        public void Rates_ConvertKeepsCentreAndMax()
        {
            var types = new[] { RatesType.Betaflight, RatesType.Raceflight, RatesType.Kiss, RatesType.Actual, RatesType.Quick };
            var sources = new[]
            {
                new RateSpec { type = RatesType.Actual, rcRate = new float[] { 7, 7, 7 }, srate = new float[] { 82, 82, 67 }, expo = new float[] { 0, 0, 0 } },
                new RateSpec { type = RatesType.Betaflight, rcRate = new float[] { 100, 100, 100 }, srate = new float[] { 70, 70, 65 }, expo = new float[] { 0, 20, 0 } },
                new RateSpec { type = RatesType.Actual, rcRate = new float[] { 20, 15, 12 }, srate = new float[] { 90, 60, 50 }, expo = new float[] { 30, 50, 0 } },
            };
            foreach (var src in sources)
            foreach (var to in types)
            {
                var r = SetupData.Copy(src);
                Rates.Convert(r, to);
                Assert.AreEqual(to, r.type);
                for (int a = 0; a < 3; a++)
                {
                    string what = $"{src.type} {src.rcRate[a]}/{src.srate[a]}/{src.expo[a]} -> {to} {r.rcRate[a]}/{r.srate[a]}/{r.expo[a]}";
                    float max = Rates.Apply(src, a, 1f), center = Rates.CenterSensitivity(src, a);
                    Assert.AreEqual(max, Rates.Apply(r, a, 1f), max * 0.03f, what + " (max)");
                    Assert.AreEqual(center, Rates.CenterSensitivity(r, a), center * 0.12f, what + " (centre)");
                    Rates.Limits(to, out float rcMin, out float rcMax, out float sMin, out float sMax, out float eMax);
                    Assert.That(r.rcRate[a], Is.InRange(rcMin, rcMax), what);
                    Assert.That(r.srate[a], Is.InRange(sMin, sMax), what);
                    Assert.That(r.expo[a], Is.InRange(0f, eMax), what);
                }
            }
        }

        [Test]
        public void Rates_ConvertBackAndForthIsStable()
        {
            var r = new RateSpec { type = RatesType.Actual, rcRate = new float[] { 7, 7, 7 }, srate = new float[] { 82, 82, 67 }, expo = new float[] { 0, 0, 0 } };
            Rates.Convert(r, RatesType.Quick);
            Rates.Convert(r, RatesType.Actual);
            Assert.AreEqual(82f, r.srate[0]);
            Assert.AreEqual(67f, r.srate[2]);
            Assert.AreEqual(7f, r.rcRate[0], 1f);
        }

        // ---------------- simplified tuning ----------------

        [Test]
        public void Sliders_AllAtOneGiveBetaflightDefaults()
        {
            var p = new PidSpec
            {
                simplifiedMode = SimplifiedPidsMode.RPY,
                p = new float[3], i = new float[3], d = new float[3], dMin = new float[3], f = new float[3],
            };
            SimplifiedTuning.Apply(p);
            CollectionAssert.AreEqual(new float[] { 45, 47, 45 }, p.p);
            CollectionAssert.AreEqual(new float[] { 80, 84, 80 }, p.i);
            CollectionAssert.AreEqual(new float[] { 30, 34, 0 }, p.dMin);
            CollectionAssert.AreEqual(new float[] { 40, 46, 0 }, p.d);
            CollectionAssert.AreEqual(new float[] { 120, 125, 120 }, p.f);
            // and those are the defaults of a new PidSpec
            var def = new PidSpec();
            CollectionAssert.AreEqual(def.p, p.p); CollectionAssert.AreEqual(def.i, p.i); CollectionAssert.AreEqual(def.d, p.d);
            CollectionAssert.AreEqual(def.dMin, p.dMin); CollectionAssert.AreEqual(def.f, p.f);
            Assert.AreEqual(37f, def.dMaxGain);
            Assert.AreEqual(20f, def.dMaxAdvance);
        }

        [Test]
        public void Sliders_NazgulBackupGivesItsTable()
        {
            // the owner's sliders: Betaflight computed exactly the table stored in the same backup
            var preset = Presets.Nazgul5().pids;
            Assert.AreEqual(SimplifiedPidsMode.Off, preset.simplifiedMode);
            var p = SetupData.Copy(preset);
            p.p = new float[3]; p.i = new float[3]; p.d = new float[3]; p.dMin = new float[3]; p.f = new float[3];
            p.simplifiedMode = SimplifiedPidsMode.RPY;
            SimplifiedTuning.Apply(p);
            CollectionAssert.AreEqual(new float[] { 59, 62, 59 }, p.p);
            CollectionAssert.AreEqual(new float[] { 85, 89, 85 }, p.i);
            CollectionAssert.AreEqual(new float[] { 48, 54, 0 }, p.dMin);
            CollectionAssert.AreEqual(new float[] { 54, 62, 0 }, p.d);
            CollectionAssert.AreEqual(new float[] { 117, 122, 117 }, p.f);
            CollectionAssert.AreEqual(preset.p, p.p); CollectionAssert.AreEqual(preset.d, p.d); CollectionAssert.AreEqual(preset.dMin, p.dMin);
        }

        [Test]
        public void Sliders_ModesAndPitchSliders()
        {
            var p = new PidSpec { simplifiedMode = SimplifiedPidsMode.RP, simplifiedMaster = 200, simplifiedPitchDGain = 50, simplifiedPitchPiGain = 150 };
            p.p[2] = 33; p.f[2] = 44;
            SimplifiedTuning.Apply(p);
            Assert.AreEqual(90f, p.p[0]);
            Assert.AreEqual(141f, p.p[1]);            // 47 * 2 * 1.5
            Assert.AreEqual(250f, p.i[1]);            // 84 * 2 * 1.5 = 252, limited to 250
            Assert.AreEqual(34f, p.dMin[1]);          // 34 * 2 * 0.5
            Assert.AreEqual(46f, p.d[1]);
            Assert.AreEqual(375f, p.f[1]);            // 125 * 2 * 1.5, feedforward follows the pitch P&I slider
            Assert.AreEqual(33f, p.p[2]);             // RP leaves yaw alone
            Assert.AreEqual(44f, p.f[2]);
            Assert.IsTrue(SimplifiedTuning.Covers(SimplifiedPidsMode.RP, 1));
            Assert.IsFalse(SimplifiedTuning.Covers(SimplifiedPidsMode.RP, 2));
            Assert.IsFalse(SimplifiedTuning.Covers(SimplifiedPidsMode.Off, 0));

            // D Max slider at 0: D Max falls to the base D; mode Off: nothing changes
            var q = new PidSpec { simplifiedMode = SimplifiedPidsMode.RPY, simplifiedDMaxGain = 0 };
            SimplifiedTuning.Apply(q);
            CollectionAssert.AreEqual(new float[] { 30, 34, 0 }, q.d);
            var off = new PidSpec { simplifiedMaster = 150 };
            SimplifiedTuning.Apply(off);
            Assert.AreEqual(45f, off.p[0]);
        }

        // ---------------- presets, copies, old saves ----------------

        [Test]
        public void Presets_HaveABaseDBelowDMax()
        {
            foreach (var q in Presets.All())
            {
                for (int a = 0; a < 2; a++)
                {
                    Assert.Less(q.pids.dMin[a], q.pids.d[a], q.id);
                    Assert.Greater(q.pids.dMin[a], 0.7f * q.pids.d[a], q.id);
                }
                Assert.AreEqual(0f, q.pids.dMin[2], q.id);
            }
            var n = Presets.Nazgul5().pids;
            CollectionAssert.AreEqual(new float[] { 48, 54, 0 }, n.dMin);
            Assert.AreEqual(140f, n.simplifiedMaster);
            Assert.AreEqual(95f, n.simplifiedPiGain);
            Assert.AreEqual(80f, n.simplifiedIGain);
            Assert.AreEqual(115f, n.simplifiedDGain);
            Assert.AreEqual(40f, n.simplifiedDMaxGain);
            Assert.AreEqual(70f, n.simplifiedFeedforwardGain);
        }

        [Test]
        public void PidCopy_SharesNoArrays()
        {
            var s = SetupData.From(Presets.Nazgul5());
            var c = s.Clone();
            var q = s.Build();
            s.pids.dMin[0] = 1; s.pids.d[0] = 2;
            Assert.AreEqual(48f, c.pids.dMin[0]);
            Assert.AreEqual(48f, q.pids.dMin[0]);
            Assert.AreEqual(54f, q.pids.d[0]);
        }

        [Test]
        public void OldSave_GetsBaseDFromTheFactoryRatio()
        {
            var factory = Presets.Meteor75Pro().pids;
            var old = new PidSpec { d = new float[] { 60, 55, 0 }, dMin = null, simplifiedMaster = 0, dMaxGain = 0 };
            old.MigrateFromOldSave(factory);
            Assert.AreEqual(60f, old.d[0]);                       // the saved D stays D Max
            Assert.AreEqual(46f, old.dMin[0]);                    // 60 * 38/50
            Assert.AreEqual(41f, old.dMin[1]);                    // unchanged axis gets the factory value
            Assert.AreEqual(0f, old.dMin[2]);
            Assert.AreEqual(100f, old.simplifiedMaster);
            Assert.AreEqual(37f, old.dMaxGain);
            Assert.AreEqual(SimplifiedPidsMode.Off, old.simplifiedMode);
        }

        // ---------------- dynamic D ----------------

        static FlightController Controller(QuadSpec spec)
        {
            var d = new QuadDynamics(spec);
            var fc = new FlightController(spec, d.Spin, d.MotorPos);
            fc.SetArmed(true);
            return fc;
        }

        [Test]
        public void DynamicD_RestsAtBaseDAndRisesOnAFastStick()
        {
            var spec = Presets.Nazgul5();
            spec.pids.dMin = new float[] { 27, 31, 0 };   // half of D Max 54 / 62
            var fc = Controller(spec);
            for (int k = 0; k < 400; k++) fc.Step(new Sticks { Throttle = 0.4f }, NVec.Zero, NVec.UnitY, 0.001f);
            Assert.AreEqual(0.5f, fc.DFactor[0], 0.02f);
            Assert.AreEqual(0.5f, fc.DFactor[1], 0.02f);
            Assert.AreEqual(1f, fc.DFactor[2]);           // yaw has no d_min

            float peakRoll = 0f, peakPitch = 0f;
            for (int k = 0; k < 60; k++)
            {
                fc.Step(new Sticks { Throttle = 0.4f, Roll = 1f }, NVec.Zero, NVec.UnitY, 0.001f);
                peakRoll = System.MathF.Max(peakRoll, fc.DFactor[0]);
                peakPitch = System.MathF.Max(peakPitch, fc.DFactor[1]);
            }
            Assert.Greater(peakRoll, 0.9f);
            Assert.LessOrEqual(peakRoll, 1f);
            Assert.Less(peakPitch, 0.55f);                // the other axis stays calm

            // stick held: the setpoint no longer moves and D falls back
            for (int k = 0; k < 600; k++) fc.Step(new Sticks { Throttle = 0.4f, Roll = 1f }, new NVec(0, 0, -820f * System.MathF.PI / 180f), NVec.UnitY, 0.001f);
            Assert.Less(fc.DFactor[0], 0.6f);
        }

        [Test]
        public void DynamicD_RisesOnFastGyroMovementToo()
        {
            var spec = Presets.Nazgul5();
            spec.pids.dMin = new float[] { 27, 31, 0 };
            var fc = Controller(spec);
            for (int k = 0; k < 300; k++) fc.Step(new Sticks { Throttle = 0.4f }, NVec.Zero, NVec.UnitY, 0.001f);
            // a shake of 60 deg/s at 40 Hz with the sticks centred (propwash-like)
            float peak = 0f;
            for (int k = 0; k < 300; k++)
            {
                float w = 60f * System.MathF.Sin(2f * System.MathF.PI * 40f * k * 0.001f) * System.MathF.PI / 180f;
                fc.Step(new Sticks { Throttle = 0.4f }, new NVec(0, 0, -w), NVec.UnitY, 0.001f);
                peak = System.MathF.Max(peak, fc.DFactor[0]);
            }
            Assert.Greater(peak, 0.7f);
        }

        [Test]
        public void DynamicD_IsOffWithoutABaseDBelowDMax()
        {
            foreach (float dMin in new[] { 0f, 54f, 80f })
            {
                var spec = Presets.Nazgul5();
                spec.pids.dMin = new float[] { dMin, dMin, 0 };
                var fc = Controller(spec);
                for (int k = 0; k < 200; k++) fc.Step(new Sticks { Throttle = 0.4f }, NVec.Zero, NVec.UnitY, 0.001f);
                Assert.AreEqual(1f, fc.DFactor[0], $"d_min {dMin}");
            }
        }

        [Test]
        public void DynamicD_PresetsRestAtTheirRatio()
        {
            foreach (var spec in Presets.All())
            {
                var fc = Controller(spec);
                for (int k = 0; k < 400; k++) fc.Step(new Sticks { Throttle = 0.4f }, NVec.Zero, NVec.UnitY, 0.001f);
                Assert.AreEqual(spec.pids.dMin[0] / spec.pids.d[0], fc.DFactor[0], 0.02f, spec.id);
            }
        }

        // ---------------- CLI ----------------

        const string Backup = @"# diff all
# Betaflight / STM32F7X2 (S7X2) 4.5.2

profile 0
set p_roll = 59
set i_roll = 85
set d_roll = 54
set f_roll = 117
set p_pitch = 62
set i_pitch = 89
set d_pitch = 62
set f_pitch = 122
set p_yaw = 59
set i_yaw = 85
set f_yaw = 117
set d_min_roll = 48
set d_min_pitch = 54
set d_max_gain = 30
set d_max_advance = 0
set simplified_pids_mode = OFF
set simplified_master_multiplier = 140
set simplified_i_gain = 80
set simplified_d_gain = 115
set simplified_pi_gain = 95
set simplified_dmax_gain = 40
set simplified_feedforward_gain = 70
set simplified_pitch_d_gain = 105
set simplified_pitch_pi_gain = 110
set simplified_dterm_filter_multiplier = 120

rateprofile 0
set rates_type = QUICK
set roll_rc_rate = 90
set roll_srate = 80

profile 0
rateprofile 0
";

        [Test]
        public void Cli_ReadsDMinSlidersAndDMaxSettings()
        {
            var s = SetupData.From(Presets.Pavo20());
            var r = BetaflightCli.Apply(s, Backup);
            var p = s.pids;
            CollectionAssert.AreEqual(new float[] { 54, 62, 0 }, p.d);
            CollectionAssert.AreEqual(new float[] { 48, 54, 0 }, p.dMin);
            CollectionAssert.AreEqual(new float[] { 59, 62, 59 }, p.p);
            Assert.AreEqual(30f, p.dMaxGain);
            Assert.AreEqual(0f, p.dMaxAdvance);
            Assert.AreEqual(SimplifiedPidsMode.Off, p.simplifiedMode);
            Assert.AreEqual(140f, p.simplifiedMaster);
            Assert.AreEqual(80f, p.simplifiedIGain);
            Assert.AreEqual(115f, p.simplifiedDGain);
            Assert.AreEqual(95f, p.simplifiedPiGain);
            Assert.AreEqual(40f, p.simplifiedDMaxGain);
            Assert.AreEqual(70f, p.simplifiedFeedforwardGain);
            Assert.AreEqual(105f, p.simplifiedPitchDGain);
            Assert.AreEqual(110f, p.simplifiedPitchPiGain);
            Assert.AreEqual(RatesType.Quick, s.rates.type);
            Assert.AreEqual(90f, s.rates.rcRate[0]);
            Assert.AreEqual(80f, s.rates.srate[0]);
            StringAssert.Contains("Slider sind aus", r.ToString());
        }

        [TestCase("BETAFLIGHT", RatesType.Betaflight)]
        [TestCase("RACEFLIGHT", RatesType.Raceflight)]
        [TestCase("KISS", RatesType.Kiss)]
        [TestCase("ACTUAL", RatesType.Actual)]
        [TestCase("QUICK", RatesType.Quick)]
        [TestCase("quick", RatesType.Quick)]
        public void Cli_ReadsAllRatesTypes(string name, RatesType expected)
        {
            var s = SetupData.From(Presets.Nazgul5());
            s.rates.type = expected == RatesType.Actual ? RatesType.Kiss : RatesType.Actual;
            var r = BetaflightCli.Apply(s, "set rates_type = " + name);
            Assert.AreEqual(1, r.applied);
            Assert.AreEqual(expected, s.rates.type);
        }

        [Test]
        public void Cli_UnknownRatesTypeIsReported()
        {
            var s = SetupData.From(Presets.Nazgul5());
            var r = BetaflightCli.Apply(s, "set rates_type = FOO");
            Assert.AreEqual(RatesType.Actual, s.rates.type);
            Assert.AreEqual(1, r.notes.Count);
        }

        [Test]
        public void Cli_ActiveSlidersFillTheTableAndListedValuesWin()
        {
            // a diff with the sliders on (Betaflight default RPY, so the mode is not listed) and one hand-set value
            var s = SetupData.From(Presets.Meteor75Pro());
            var r = BetaflightCli.Apply(s, "# diff all\nprofile 0\nset simplified_master_multiplier = 140\nset simplified_pi_gain = 95\nset f_yaw = 90\nprofile 0\n");
            Assert.AreEqual(SimplifiedPidsMode.RPY, s.pids.simplifiedMode);
            Assert.AreEqual(59f, s.pids.p[0]);        // 45 * 1.4 * 0.95
            Assert.AreEqual(42f, s.pids.dMin[0]);     // 30 * 1.4
            Assert.AreEqual(56f, s.pids.d[0]);        // 40 * 1.4
            Assert.AreEqual(168f, s.pids.f[0]);
            Assert.AreEqual(90f, s.pids.f[2]);
            StringAssert.Contains("Slider aktiv", r.ToString());

            // single lines on a setup whose sliders are off only store the slider value
            var t = SetupData.From(Presets.Nazgul5());
            BetaflightCli.Apply(t, "set simplified_master_multiplier = 100");
            Assert.AreEqual(100f, t.pids.simplifiedMaster);
            Assert.AreEqual(59f, t.pids.p[0]);
            // ... and with the mode switched on in the same paste the table follows
            BetaflightCli.Apply(t, "set simplified_pids_mode = RP\nset simplified_master_multiplier = 100");
            Assert.AreEqual(45f * 0.95f, t.pids.p[0], 1f);
            Assert.AreEqual(59f, t.pids.p[2]);        // RP: yaw untouched
        }

        [Test]
        public void Cli_PlainDiffKeepsBetaflightDefaultsForDMin()
        {
            var s = SetupData.From(Presets.Meteor75Pro());
            BetaflightCli.Apply(s, "# diff all\nprofile 0\nset p_roll = 50\nprofile 0\n");
            CollectionAssert.AreEqual(new float[] { 30, 34, 0 }, s.pids.dMin);
            CollectionAssert.AreEqual(new float[] { 40, 46, 0 }, s.pids.d);
            Assert.AreEqual(50f, s.pids.p[0]);
        }
    }
}
