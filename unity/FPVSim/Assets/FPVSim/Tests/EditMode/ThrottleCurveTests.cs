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
        public void Throttle_MatchesBetaflightBezier()
        {
            // mid 0.30, hover 0.40, expo 0.50: cp1y = 0.4 * 0.5 * 1.5 = 0.3, cp2y = 1 - 0.6 * 0.5 * 1.5 = 0.55
            var r = new RateSpec { thrMid = 30, thrHover = 40, thrExpo = 50 };
            Assert.AreEqual(0.25f, Rates.Throttle(r, 0.15f), 1e-4f);   // t = 0.5: 0.5 * 0.3 + 0.25 * 0.4
            Assert.AreEqual(0.625f, Rates.Throttle(r, 0.65f), 1e-4f);  // t = 0.5: 0.25 * 0.4 + 0.5 * 0.55 + 0.25
            Assert.AreEqual(0f, Rates.Throttle(r, 0f), 1e-4f);
            Assert.AreEqual(1f, Rates.Throttle(r, 1f), 1e-4f);
        }

        [Test]
        public void Throttle_AlwaysRunsThroughTheHoverPoint()
        {
            foreach (float expo in new[] { 0f, 30f, 60f, 100f })
            {
                var r = new RateSpec { thrMid = 35, thrHover = 25, thrExpo = expo };
                Assert.AreEqual(0.25f, Rates.Throttle(r, 0.35f), 1e-4f, "expo " + expo);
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
            Assert.AreEqual(45f, old.rates.thrHover);
        }
    }
}
