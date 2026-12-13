using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    /// <summary>Betaflight 2025.12 throttle curve (thr_mid, thr_hover, thr_expo), throttle limit, Quick rates expo and the rates type defaults.</summary>
    public class ThrottleCurveTests
    {
        [Test]
        public void Throttle_LinearWhenMidEqualsHoverWithoutExpo()
        {
            var r = new RateSpec { thrMid = 50, thrHover = 50, thrExpo = 0 };
            for (int i = 0; i <= 20; i++) Assert.AreEqual(i / 20f, Rates.Throttle(r, i / 20f), 1e-4f);
            r.thrMid = r.thrHover = 21;
            for (int i = 0; i <= 20; i++) Assert.AreEqual(i / 20f, Rates.Throttle(r, i / 20f), 1e-4f);
        }

        [Test]
        public void ThrottleBezier_MatchesBetaflightControlPoints()
        {
            // mid 0.30, hover 0.40, expo 0.50: cp1y = 0.4 * 0.5 * 1.5 = 0.3, cp2y = 1 - 0.6 * 0.5 * 1.5 = 0.55
            var r = new RateSpec { thrMid = 30, thrHover = 40, thrExpo = 50 };
            Assert.AreEqual(0.25f, Rates.ThrottleBezier(r, 0.15f), 1e-4f);   // t = 0.5: 0.5 * 0.3 + 0.25 * 0.4
            Assert.AreEqual(0.625f, Rates.ThrottleBezier(r, 0.65f), 1e-4f);  // t = 0.5: 0.25 * 0.4 + 0.5 * 0.55 + 0.25
            Assert.AreEqual(0f, Rates.ThrottleBezier(r, 0f), 1e-4f);
            Assert.AreEqual(1f, Rates.ThrottleBezier(r, 1f), 1e-4f);
        }

        [Test]
        public void ThrottleBezier_AlwaysRunsThroughTheHoverPoint()
        {
            foreach (float expo in new[] { 0f, 30f, 60f, 100f })
            {
                var r = new RateSpec { thrMid = 35, thrHover = 25, thrExpo = expo };
                Assert.AreEqual(0.25f, Rates.ThrottleBezier(r, 0.35f), 1e-4f, "expo " + expo);
            }
        }

        // Betaflight 2025.12 lookupThrottleRC for thr_mid 50, thr_hover 21 (independent re-implementation of rc.c)
        static readonly float[] Bf50_21_e0 = { 0f, 0.03818f, 0.07636f, 0.11455f, 0.15273f, 0.19091f, 0.28182f, 0.42545f, 0.56909f, 0.71273f, 0.85636f, 1f };
        static readonly float[] Bf50_21_e30 = { 0f, 0.04755f, 0.09094f, 0.13017f, 0.16522f, 0.19612f, 0.26223f, 0.37845f, 0.51033f, 0.65788f, 0.82111f, 1f };
        static readonly float[] Bf50_21_e60 = { 0f, 0.05693f, 0.10552f, 0.14579f, 0.17772f, 0.20132f, 0.24264f, 0.33144f, 0.45157f, 0.60304f, 0.78585f, 1f };

        [Test]
        public void Throttle_IsBetaflightsTwelvePointTable()
        {
            var tables = new[] { Bf50_21_e0, Bf50_21_e30, Bf50_21_e60 };
            var expos = new[] { 0f, 30f, 60f };
            for (int k = 0; k < 3; k++)
            {
                var r = new RateSpec { thrMid = 50, thrHover = 21, thrExpo = expos[k] };
                for (int i = 0; i < 12; i++)
                    Assert.AreEqual(tables[k][i], Rates.ThrottleLookupPoint(r, i), 2e-5f, $"expo {expos[k]} entry {i}");
                // rcLookupThrottle: linear between the entries
                for (int i = 0; i <= 110; i++)
                {
                    float x = i / 110f, sc = x * 11f;
                    int j = System.Math.Min((int)sc, 10);
                    float want = tables[k][j] + (sc - j) * (tables[k][j + 1] - tables[k][j]);
                    Assert.AreEqual(want, Rates.Throttle(r, x), 3e-5f, $"expo {expos[k]} stick {x}");
                }
            }
            // at stick 0.50 Betaflight gives 0.236 / 0.229 / 0.222, not exactly 0.21 (the table has no point at 0.5)
            Assert.AreEqual(0.23636f, Rates.Throttle(new RateSpec { thrMid = 50, thrHover = 21, thrExpo = 0 }, 0.5f), 1e-4f);
        }

        [Test]
        public void Throttle_HitsTheHoverPointOnTheTableGrid()
        {
            // thr_mid on a table point (6/11 = 0.545...): the flown curve runs exactly through (MID, HOVER)
            foreach (float expo in new[] { 0f, 30f, 60f, 100f })
            {
                var r = new RateSpec { thrMid = 600f / 11f, thrHover = 21, thrExpo = expo };
                Assert.AreEqual(0.21f, Rates.Throttle(r, 6f / 11f), 1e-4f, "expo " + expo);
            }
        }

        [Test]
        public void Throttle_ExpoKeepsThePresetsHoverStick()
        {
            // the user's complaint: more throttle expo must not move the hover point
            foreach (var q in Presets.All())
            {
                q.rates.thrExpo = 0;
                float baseStick = SetupStats.Of(q).hoverThrottlePct;
                foreach (float expo in new[] { 30f, 60f })
                {
                    q.rates.thrExpo = expo;
                    Assert.AreEqual(baseStick, SetupStats.Of(q).hoverThrottlePct, 1.5f, q.id + " expo " + expo);
                }
            }
        }

        [Test]
        public void Throttle_PresetsSitAtTheirHoverPoint()
        {
            foreach (var q in Presets.All())
            {
                float hover = 100f * SetupStats.HoverThrottle(q);
                Assert.AreEqual(hover, q.rates.thrMid, 1f, q.id);
                Assert.AreEqual(q.rates.thrMid, q.rates.thrHover, 1e-4f, q.id);
            }
        }

        [Test]
        public void Throttle_IsMonotonicForAnySetting()
        {
            foreach (float mid in new[] { 10f, 50f, 90f })
            foreach (float hover in new[] { 10f, 50f, 90f })
            foreach (float expo in new[] { 0f, 50f, 100f })
            {
                var r = new RateSpec { thrMid = mid, thrHover = hover, thrExpo = expo };
                float prev = -1f;
                for (int i = 0; i <= 200; i++)
                {
                    float v = Rates.Throttle(r, i / 200f);
                    Assert.GreaterOrEqual(v, prev - 1e-5f, $"mid {mid} hover {hover} expo {expo} at {i / 200f}");
                    prev = v;
                }
            }
        }

        [Test]
        public void ThrottleLimit_ScaleAndClip()
        {
            var r = new RateSpec { thrMid = 50, thrHover = 50, throttleLimitPercent = 80 };
            Assert.AreEqual(0.9f, Rates.ThrottleOut(r, 0.9f), 1e-4f);   // OFF ignores the percent
            r.throttleLimitType = ThrottleLimitType.Scale;
            Assert.AreEqual(0.8f, Rates.ThrottleOut(r, 1f), 1e-4f);
            Assert.AreEqual(0.4f, Rates.ThrottleOut(r, 0.5f), 1e-4f);
            r.throttleLimitType = ThrottleLimitType.Clip;
            Assert.AreEqual(0.5f, Rates.ThrottleOut(r, 0.5f), 1e-4f);
            Assert.AreEqual(0.8f, Rates.ThrottleOut(r, 0.9f), 1e-4f);
        }

        [Test]
        public void QuickRates_RcExpoSwitch()
        {
            var r = new RateSpec { type = RatesType.Quick, rcRate = new float[] { 100, 100, 100 }, srate = new float[] { 67, 67, 67 }, expo = new float[] { 50, 50, 50 } };
            Assert.AreEqual(128.08f, Rates.Apply(r, 0, 0.5f), 0.05f);   // expo on the super factor only
            r.quickRcExpo = true;
            Assert.AreEqual(96.27f, Rates.Apply(r, 0, 0.5f), 0.05f);    // expo on the stick as well
            Assert.AreEqual(670f, Rates.Apply(r, 0, 1f), 0.5f);
        }

        [Test]
        public void RatesType_ChangeLoadsConfiguratorDefaults()
        {
            var r = new RateSpec { type = RatesType.Actual, rcRate = new float[] { 7, 7, 7 }, srate = new float[] { 82, 82, 67 }, expo = new float[] { 0, 0, 0 } };
            Rates.SetTypeWithDefaults(r, RatesType.Betaflight);
            Assert.AreEqual(666.67f, Rates.Apply(r, 0, 1f), 0.05f);
            Assert.AreEqual(666.67f, Rates.Apply(r, 2, 1f), 0.05f);
            Rates.SetTypeWithDefaults(r, RatesType.Raceflight);
            CollectionAssert.AreEqual(new float[] { 37, 37, 37 }, r.rcRate);
            CollectionAssert.AreEqual(new float[] { 80, 80, 80 }, r.srate);
            CollectionAssert.AreEqual(new float[] { 50, 50, 50 }, r.expo);
            Rates.SetTypeWithDefaults(r, RatesType.Actual);
            Assert.AreEqual(670f, Rates.Apply(r, 1, 1f), 0.05f);
            Rates.SetTypeWithDefaults(r, RatesType.Quick);
            Assert.AreEqual(670f, Rates.Apply(r, 1, 1f), 0.5f);
        }

        [Test]
        public void Cli_ThrottleHoverAndLimit()
        {
            var s = SetupData.From(Presets.Nazgul5());
            BetaflightCli.Apply(s, "set thr_mid = 30\nset thr_hover = 22\nset thr_expo = 40\nset throttle_limit_type = CLIP\nset throttle_limit_percent = 90\nset quickrates_rc_expo = ON");
            Assert.AreEqual(30f, s.rates.thrMid);
            Assert.AreEqual(22f, s.rates.thrHover);
            Assert.AreEqual(40f, s.rates.thrExpo);
            Assert.AreEqual(ThrottleLimitType.Clip, s.rates.throttleLimitType);
            Assert.AreEqual(90f, s.rates.throttleLimitPercent);
            Assert.IsTrue(s.rates.quickRcExpo);

            // Betaflight 4.5 has no thr_hover: its curve pivots at (thr_mid, thr_mid)
            var old = SetupData.From(Presets.Nazgul5());
            BetaflightCli.Apply(old, "set thr_mid = 45\nset thr_expo = 30");
            Assert.AreEqual(45f, old.rates.thrMid);
            Assert.AreEqual(45f, old.rates.thrHover);
        }

        [Test]
        public void Cli_DiffFromBetaflight45_HoverFollowsMidAndMidStays()
        {
            var s = SetupData.From(Presets.Nazgul5());
            var res = BetaflightCli.Apply(s, "# diff all\n# version\n# Betaflight / STM32F7X2 (S7X2) 4.5.2 Mar 20 2025 / 09:29:41 (024f8e13d) MSP API: 1.46\n" +
                                             "rateprofile 0\nset thr_mid = 21\nset thr_expo = 30\n");
            Assert.AreEqual("4.5.2", res.firmware);
            Assert.IsFalse(res.firmwareHasThrHover);
            Assert.AreEqual(21f, s.rates.thrMid);
            Assert.AreEqual(21f, s.rates.thrHover);
            Assert.AreEqual(30f, s.rates.thrExpo);

            // thr_mid left out of a 4.5 diff means the default 50: then HOVER = 50 too
            var d = SetupData.From(Presets.Nazgul5());
            BetaflightCli.Apply(d, "# diff all\n# Betaflight / STM32F7X2 (S7X2) 4.5.2\nrateprofile 0\nset thr_expo = 30\n");
            Assert.AreEqual(50f, d.rates.thrMid);
            Assert.AreEqual(50f, d.rates.thrHover);
        }

        [Test]
        public void Cli_DiffFrom2025_12_KeepsDefaultHoverAndListedMid()
        {
            var s = SetupData.From(Presets.Nazgul5());
            var res = BetaflightCli.Apply(s, "# diff all\n# Betaflight / STM32H743 (SH74) 2025.12.1 Jan 10 2026 / 10:00:00 (abc) MSP API: 1.47\n" +
                                             "rateprofile 0\nset thr_mid = 40\n");
            Assert.IsTrue(res.firmwareHasThrHover);
            Assert.AreEqual(40f, s.rates.thrMid);
            Assert.AreEqual(50f, s.rates.thrHover);   // 2025.12 default, not copied from MID

            var t = SetupData.From(Presets.Nazgul5());
            BetaflightCli.Apply(t, "# diff all\n# Betaflight / STM32H743 (SH74) 2025.12.1\nrateprofile 0\nset thr_mid = 50\nset thr_hover = 21\nset thr_expo = 60\n");
            Assert.AreEqual(50f, t.rates.thrMid);
            Assert.AreEqual(21f, t.rates.thrHover);
            Assert.AreEqual(60f, t.rates.thrExpo);
        }

        // ---- the reported bug: Nazgul, MID 0.50, HOVER 0.21 must hover at about 50 % stick ----

        static QuadSpec NazgulMid50Hover21(float expo)
        {
            var s = SetupData.From(Presets.Nazgul5());
            s.rates.thrMid = 50; s.rates.thrHover = 21; s.rates.thrExpo = expo;
            return s.Build();
        }

        [Test]
        public void Nazgul_Mid50Hover21_WorkshopShowsHoverNearHalfStick([Values(0f, 30f, 60f)] float expo)
        {
            var q = NazgulMid50Hover21(expo);
            Assert.AreEqual(50f, q.rates.thrMid);
            Assert.AreEqual(21f, q.rates.thrHover);
            var st = SetupStats.Of(q);
            Assert.AreEqual(21f, st.hoverOutputPct, 1.5f, "the Nazgul needs about 21 % throttle to hover");
            Assert.AreEqual(50f, st.hoverThrottlePct, 3f, "hover stick");
        }

        [Test]
        public void Nazgul_Mid50Hover21_HoversAtHalfStickInTheSimulation([Values(0f, 30f, 60f)] float expo)
        {
            float stick = TestFlight.HoverStick(NazgulMid50Hover21(expo));
            Assert.AreEqual(50f, stick * 100f, 3f);
        }

        [Test]
        public void Nazgul_MidMovesTheHoverStick()
        {
            // MID is where the stick hovers: 0.35 and 0.65 must move the hover stick along
            foreach (float mid in new[] { 35f, 65f })
            {
                var s = SetupData.From(Presets.Nazgul5());
                s.rates.thrMid = mid; s.rates.thrHover = 21; s.rates.thrExpo = 30;
                Assert.AreEqual(mid, TestFlight.HoverStick(s.Build()) * 100f, 4f, "MID " + mid);
            }
        }

        [Test]
        public void SetHoverStick_DroneHoversAtTheChosenStick()
        {
            // the menu buttons 20/30/40/50 %: for every drone, any expo and with a throttle limit, the hover stick lands there
            foreach (var q in Presets.All())
                foreach (float expo in new[] { 0f, 30f, 60f })
                    foreach (var limit in new[] { ThrottleLimitType.Off, ThrottleLimitType.Scale })
                        foreach (int p in new[] { 20, 30, 40, 50 })
                        {
                            q.rates.thrExpo = expo;
                            q.rates.throttleLimitType = limit;
                            q.rates.throttleLimitPercent = limit == ThrottleLimitType.Off ? 100f : 85f;
                            Assert.IsTrue(Rates.SetHoverStick(q.rates, p / 100f, SetupStats.HoverThrottle(q)), $"{q.id} {p} % expo {expo} {limit}");
                            Assert.AreEqual(p, SetupStats.Of(q).hoverThrottlePct, 1.0f, $"{q.id} {p} % expo {expo} {limit}");
                            Assert.AreEqual(p, q.rates.thrMid, 0.01f);
                        }
        }
    }
}
