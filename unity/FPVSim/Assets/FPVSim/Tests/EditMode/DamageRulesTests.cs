using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    public class DamageRulesTests
    {
        [Test]
        public void DamageOff_NeverBreaksAnything()
        {
            Assert.AreEqual(DamageOutcome.None, DamageRules.Evaluate(false, true, 100f, 9f, 1f));
            Assert.AreEqual(DamageOutcome.None, DamageRules.Evaluate(false, true, 6f, 9f, 2f));
        }

        [Test]
        public void Unbreakable_NeverBreaks() =>
            Assert.AreEqual(DamageOutcome.None, DamageRules.Evaluate(true, false, 100f, 9f, 1f));

        [Test]
        public void DamageOn_ThresholdsAsBefore()
        {
            Assert.AreEqual(DamageOutcome.None, DamageRules.Evaluate(true, true, 5f, 9f, 1f));
            Assert.AreEqual(DamageOutcome.OneProp, DamageRules.Evaluate(true, true, 6f, 9f, 1f));
            Assert.AreEqual(DamageOutcome.OneProp, DamageRules.Evaluate(true, true, 9f, 9f, 1f));
            Assert.AreEqual(DamageOutcome.AllProps, DamageRules.Evaluate(true, true, 9.1f, 9f, 1f));
        }

        [Test]
        public void Sensitivity_ShiftsThreshold()
        {
            Assert.AreEqual(DamageOutcome.AllProps, DamageRules.Evaluate(true, true, 5f, 9f, 2f));   // limit 4.5
            Assert.AreEqual(DamageOutcome.None, DamageRules.Evaluate(true, true, 10f, 99f, 0.5f));   // limit 198 -> 10 < 118
            Assert.AreEqual(18f, DamageRules.CrashThreshold(9f, 0.5f), 1e-4f);
        }

        [Test]
        public void Sensitivity_IsClamped()
        {
            Assert.AreEqual(DamageRules.MinSensitivity, DamageRules.ClampSensitivity(-3f));
            Assert.AreEqual(DamageRules.MaxSensitivity, DamageRules.ClampSensitivity(50f));
            Assert.AreEqual(DamageRules.DefaultSensitivity, DamageRules.ClampSensitivity(float.NaN));
        }
    }
}
