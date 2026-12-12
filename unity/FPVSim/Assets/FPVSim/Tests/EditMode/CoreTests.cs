using FPVSim.Core;
using NUnit.Framework;
using NVec = System.Numerics.Vector3;

namespace FPVSim.Tests
{
    public class CoreTests
    {
        [Test]
        public void ActualRates_MatchBetaflight()
        {
            var r = new RateSpec { type = RatesType.Actual, rcRate = new float[] { 7, 7, 7 }, srate = new float[] { 82, 82, 67 }, expo = new float[] { 0, 0, 0 } };
            Assert.AreEqual(820f, Rates.Apply(r, 0, 1f), 0.01f);
            Assert.AreEqual(-820f, Rates.Apply(r, 1, -1f), 0.01f);
            Assert.AreEqual(670f, Rates.Apply(r, 2, 1f), 0.01f);
            Assert.AreEqual(0f, Rates.Apply(r, 0, 0f), 0.001f);
            // center sensitivity: small stick -> ~70 deg/s per unit
            Assert.AreEqual(14.5f, Rates.Apply(r, 0, 0.1f), 0.01f); // 0.1*70 + 750*0.1*0.1
        }

        [Test]
        public void BetaflightRates_Classic()
        {
            // rc_rate 1.0, super 0.7, no expo: full stick = 200 / (1 - 0.7) = 666.7 deg/s
            var r = new RateSpec { type = RatesType.Betaflight, rcRate = new float[] { 100, 100, 100 }, srate = new float[] { 70, 70, 70 }, expo = new float[] { 0, 0, 0 } };
            Assert.AreEqual(666.67f, Rates.Apply(r, 0, 1f), 0.1f);
        }

        [Test]
        public void ThrottleCurve_IsMonotonic()
        {
            var r = new RateSpec { thrMid = 50, thrExpo = 30 };
            float last = -1f;
            for (int i = 0; i <= 100; i++)
            {
                float v = Rates.Throttle(r, i / 100f);
                Assert.GreaterOrEqual(v, last);
                last = v;
            }
            Assert.AreEqual(0f, Rates.Throttle(r, 0f), 1e-4f);
            Assert.AreEqual(1f, Rates.Throttle(r, 1f), 1e-4f);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Presets_CanHoverAndHaveRealisticPower(int index)
        {
            var spec = Presets.All()[index];
            var d = new QuadDynamics(spec);
            var full = new float[] { 1, 1, 1, 1 };
            for (int k = 0; k < 1500; k++) d.Step(full, NVec.Zero, NVec.Zero, 100f, 0.001f);
            float thrust = d.Thrust[0] + d.Thrust[1] + d.Thrust[2] + d.Thrust[3];
            float twr = thrust / (spec.TotalMass * QuadDynamics.Gravity);
            Assert.Greater(twr, 2.5f, "thrust-to-weight too low");
            Assert.Less(twr, 14f, "thrust-to-weight unrealistically high");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void SidewaysMotion_IsBrakedByTheProps(int index)
        {
            // a quad carves along its thrust axis because the props brake in-plane motion (ram drag);
            // at 10 m/s sideways with props spinning, that braking must be clearly stronger than body drag alone
            var spec = Presets.All()[index];
            var d = new QuadDynamics(spec);
            var cmd = new float[] { 0.35f, 0.35f, 0.35f, 0.35f };
            var v = new NVec(10f, 0f, 0f);
            for (int k = 0; k < 1500; k++) d.Step(cmd, v, NVec.Zero, 100f, 0.001f);
            float decel = -d.Force.X / spec.TotalMass;
            float bodyOnly = 0.5f * QuadDynamics.AirDensity * spec.frame.dragArea.X * 100f / spec.TotalMass;
            Assert.Greater(decel, bodyOnly + 2.5f, "props hardly brake sideways motion");
            Assert.Less(decel, 25f, "sideways braking unrealistically strong");
        }

        [Test]
        public void CrashFlip_RunsChosenMotorsBackwards()
        {
            var spec = Presets.Nazgul5();
            var d = new QuadDynamics(spec);
            var fc = new FlightController(spec, d.Spin, d.MotorPos) { CrashFlipSwitch = true };
            fc.SetArmed(true);
            Assert.IsTrue(fc.CrashFlipActive);
            // no stick: motors stay off
            fc.Step(new Sticks(), NVec.Zero, -NVec.UnitY, 0.001f);
            for (int i = 0; i < 4; i++) Assert.AreEqual(0f, fc.MotorOut[i]);
            // full roll right: the right motors (x > 0) run backwards, the left ones stay off
            for (int k = 0; k < 400; k++)
            {
                fc.Step(new Sticks { Roll = 1f }, NVec.Zero, -NVec.UnitY, 0.001f);
                d.Step(fc.MotorOut, NVec.Zero, NVec.Zero, 100f, 0.001f);
            }
            for (int i = 0; i < 4; i++)
            {
                if (d.MotorPos[i].X > 0) { Assert.Less(fc.MotorOut[i], -0.5f); Assert.Less(d.Thrust[i], -0.05f); Assert.IsTrue(d.Reversed[i]); }
                else { Assert.AreEqual(0f, fc.MotorOut[i]); Assert.AreEqual(0f, d.Thrust[i], 1e-4f); }
            }
            // the reversed thrust on the right side rolls the frame (torque about the forward axis)
            Assert.Greater(System.MathF.Abs(d.Torque.Z), 0.05f);
            // disarm and arm with the switch off: normal flight again, motors forward
            fc.SetArmed(false);
            fc.CrashFlipSwitch = false;
            fc.SetArmed(true);
            Assert.IsFalse(fc.CrashFlipActive);
        }

        [Test]
        public void YawTorque_HasCorrectSign()
        {
            // speeding up the counter-clockwise props must yaw the quad right (positive Unity y)
            var spec = Presets.Nazgul5();
            var d = new QuadDynamics(spec);
            var cmd = new float[4];
            for (int i = 0; i < 4; i++) cmd[i] = d.Spin[i] < 0 ? 0.6f : 0.3f;
            for (int k = 0; k < 500; k++) d.Step(cmd, NVec.Zero, NVec.Zero, 100f, 0.001f);
            Assert.Greater(d.Torque.Y, 0f);
        }

        [Test]
        public void RollRight_RaisesLeftMotors()
        {
            var spec = Presets.Nazgul5();
            var d = new QuadDynamics(spec);
            var fc = new FlightController(spec, d.Spin, d.MotorPos);
            fc.SetArmed(true);
            for (int k = 0; k < 50; k++)
                fc.Step(new Sticks { Throttle = 0.4f, Roll = 1f }, NVec.Zero, NVec.UnitY, 0.001f);
            // motors 2,3 are on the left (x < 0)
            Assert.Greater(fc.MotorOut[2] + fc.MotorOut[3], fc.MotorOut[0] + fc.MotorOut[1]);
        }
    }
}
