using System;
using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    /// <summary>The film camera's paths (Runtime/Core/KinoPath.cs): spline through the way points, handles, easing, fpv bank, text format.</summary>
    public class KinoPathTests
    {
        static KinoShot Line(float ease = 0f)
        {
            var s = new KinoShot { id = "T", duration = 4f, ease = ease };
            s.keys.Add(new KinoKey { t = 0f, pos = new KVec(0, 1, 0), look = new KVec(0, 1, 10), fov = 80f });
            s.keys.Add(new KinoKey { t = 2f, pos = new KVec(10, 1, 0), look = new KVec(10, 1, 10), fov = 80f });
            s.keys.Add(new KinoKey { t = 4f, pos = new KVec(20, 1, 0), look = new KVec(20, 1, 10), fov = 100f });
            s.Prepare();
            return s;
        }

        [Test]
        public void Path_RunsThroughItsKeys()
        {
            var s = new KinoShot { id = "T", duration = 3f };
            var pts = new[] { new KVec(0, 0, 0), new KVec(5, 2, 1), new KVec(9, 1, 7), new KVec(2, 4, 8) };
            for (int i = 0; i < pts.Length; i++)
                s.keys.Add(new KinoKey { t = i, pos = pts[i], look = pts[i] + new KVec(0, 0, 3), fov = 70f + i });
            s.Prepare();
            for (int i = 0; i < pts.Length; i++)
            {
                s.PathAt(i, out var p, out var l, out float fov, out _);
                Assert.AreEqual(pts[i].x, p.x, 1e-4f); Assert.AreEqual(pts[i].y, p.y, 1e-4f); Assert.AreEqual(pts[i].z, p.z, 1e-4f);
                Assert.AreEqual(pts[i].z + 3f, l.z, 1e-4f);
                Assert.AreEqual(70f + i, fov, 1e-3f);
            }
        }

        [Test]
        public void Path_CollinearEvenKeysGiveConstantSpeed()
        {
            var s = Line();
            for (float t = 0.2f; t < 4f; t += 0.4f)
            {
                s.PathAt(t, out var p, out _, out _, out _);
                Assert.AreEqual(5f * t, p.x, 1e-3f, "t " + t);
            }
        }

        [Test]
        public void Path_ContinuesStraightIntoTheHandles()
        {
            var s = Line();
            s.PathAt(-0.5f, out var a, out _, out _, out _);
            s.PathAt(4.5f, out var b, out _, out _, out _);
            Assert.AreEqual(-2.5f, a.x, 1e-3f);
            Assert.AreEqual(22.5f, b.x, 1e-3f);
        }

        [Test]
        public void Path_IsSmoothAtTheKeys()
        {
            var s = new KinoShot { id = "T", duration = 2f };
            s.keys.Add(new KinoKey { t = 0, pos = new KVec(0, 0, 0), look = new KVec(0, 0, 1) });
            s.keys.Add(new KinoKey { t = 1, pos = new KVec(4, 0, 3), look = new KVec(0, 0, 1) });
            s.keys.Add(new KinoKey { t = 2, pos = new KVec(8, 0, 0), look = new KVec(0, 0, 1) });
            s.Prepare();
            const float e = 1e-3f;
            s.PathAt(1f - e, out var a, out _, out _, out _);
            s.PathAt(1f + e, out var b, out _, out _, out _);
            s.PathAt(1f, out var m, out _, out _, out _);
            var v1 = (m - a) * (1f / e); var v2 = (b - m) * (1f / e);
            Assert.AreEqual(v1.x, v2.x, 0.05f); Assert.AreEqual(v1.z, v2.z, 0.05f);
        }

        [Test]
        public void Ease_KeepsTheEndsAndNeverGoesBack()
        {
            var s = Line(1f);
            Assert.AreEqual(-0.5f, s.Warp(-0.5f), 1e-4f);
            Assert.AreEqual(4.5f, s.Warp(4.5f), 1e-4f);
            Assert.AreEqual(2f, s.Warp(2f), 1e-4f);
            float last = -1f;
            for (float t = -0.5f; t <= 4.5f; t += 0.05f)
            {
                float w = s.Warp(t);
                Assert.GreaterOrEqual(w, last - 1e-5f);
                last = w;
            }
            // slow at the start: the first tenth of a second covers much less than at constant speed
            Assert.Less(s.Warp(-0.4f) - -0.5f, 0.05f);
        }

        [Test]
        public void Ease_ZeroIsLinear()
        {
            var s = Line(0f);
            Assert.AreEqual(1.234f, s.Warp(1.234f), 1e-6f);
        }

        [Test]
        public void Sample_LooksAtTheTargetAndKeepsFocusDistance()
        {
            var s = Line();
            var p = s.Sample(2f);
            Assert.AreEqual(0f, p.fwd.x, 1e-4f);
            Assert.AreEqual(1f, p.fwd.z, 1e-4f);
            Assert.AreEqual(10f, p.focus, 1e-3f);
        }

        [Test]
        public void Sample_AglAddsTheGroundAtThePathAndTheTarget()
        {
            var s = Line();
            s.toWorld = v => new KVec(v.x, v.y + 100f + v.x * 0.5f, v.z);
            var p = s.Sample(0f);
            Assert.AreEqual(101f, p.pos.y, 1e-3f);
            Assert.AreEqual(101f, s.Sample(0f).pos.y, 1e-3f);
            var q = s.Sample(2f);
            Assert.AreEqual(106f, q.pos.y, 1e-3f);
        }

        [Test]
        public void Fpv_LooksAlongTheFlightAndBanksIntoATurn()
        {
            var s = new KinoShot { id = "F", duration = 4f, fpv = true, tilt = 20f };
            // a right-hand curve at 20 m/s: heading north, turning east
            for (int i = 0; i <= 8; i++)
            {
                float a = i / 8f * 90f * MathF.PI / 180f;
                float r = 60f;
                s.keys.Add(new KinoKey { t = i * 0.5f, pos = new KVec(r - r * MathF.Cos(a), 2f, r * MathF.Sin(a)), look = new KVec(0, 0, 0) });
            }
            s.Prepare();
            var mid = s.Sample(2f);
            Assert.Greater(mid.roll, 5f);                       // right turn: right wing down
            Assert.Greater(mid.fwd.y, 0.2f);                    // tilted up by 20 degrees
            Assert.Greater(mid.fwd.x, 0.1f); Assert.Greater(mid.fwd.z, 0.1f);
            // the mirror image banks the other way
            var m = new KinoShot { id = "F", duration = 4f, fpv = true };
            for (int i = 0; i <= 8; i++)
            {
                float a = i / 8f * 90f * MathF.PI / 180f;
                m.keys.Add(new KinoKey { t = i * 0.5f, pos = new KVec(-(60f - 60f * MathF.Cos(a)), 2f, 60f * MathF.Sin(a)), look = new KVec(0, 0, 0) });
            }
            m.Prepare();
            Assert.Less(m.Sample(2f).roll, -5f);
        }

        [Test]
        public void Shake_IsDeterministicAndBounded()
        {
            var s = Line();
            s.shake = 0.5f; s.shakePos = 0.02f;
            var a = s.Sample(1.3f); var b = s.Sample(1.3f);
            Assert.AreEqual(a.fwd.x, b.fwd.x); Assert.AreEqual(a.pos.y, b.pos.y);
            float maxDev = 0f;
            for (float t = 0f; t < 4f; t += 0.01f)
            {
                var p = s.Sample(t);
                maxDev = Math.Max(maxDev, Math.Abs(p.fwd.x));
            }
            Assert.Greater(maxDev, 0.0005f);   // it does move
            Assert.Less(maxDev, 0.03f);        // but by well under 2 degrees
        }

        [Test]
        public void Text_ParsesBlocksCommentsAndSemicolons()
        {
            const string txt = @"
# a comment
shot A
dur 3.5 ; scene wiese ; state rohbau ; night 1 ; agl 1 ; ease 0.2   # trailing
shake 0.1 0.01 ; sub 4 ; dof 2.8
opt drone meteor75pro 6 9 200
key 0   1 2 3   look 4 5 6   fov 90
key 1.5 2 2 3   fov 70
key 3.5 3 2 3   roll 5
end
shot B
fpv 1 ; tilt 25
key auto 0 1 0
key auto 10 1 0
key auto 30 1 0
end";
            var list = KinoText.Parse(txt);
            Assert.AreEqual(2, list.Count);
            var a = list[0];
            Assert.AreEqual("A", a.id); Assert.AreEqual(3.5f, a.duration); Assert.AreEqual("wiese", a.scene);
            Assert.AreEqual("rohbau", a.state); Assert.AreEqual(1, a.night); Assert.IsTrue(a.agl);
            Assert.AreEqual(0.01f, a.shakePos, 1e-6f); Assert.AreEqual(4, a.sub); Assert.AreEqual(2.8f, a.dof, 1e-6f);
            Assert.AreEqual("meteor75pro", a.opts["drone"][0]); Assert.AreEqual("200", a.opts["drone"][3]);
            Assert.AreEqual(3, a.keys.Count);
            Assert.AreEqual(6f, a.keys[1].look.z);     // kept from the key before
            Assert.AreEqual(70f, a.keys[1].fov);
            Assert.AreEqual(70f, a.keys[2].fov);       // and again
            Assert.AreEqual(5f, a.keys[2].roll);
            var b = list[1];
            Assert.IsTrue(b.fpv); Assert.AreEqual(25f, b.tilt);
            // auto time: by distance, first at 0, last at the duration (4 s by default); 10 of 30 m -> 4/3 s
            Assert.AreEqual(0f, b.keys[0].t, 1e-3f);
            Assert.AreEqual(4f / 3f, b.keys[1].t, 1e-2f);
            Assert.AreEqual(4f, b.keys[2].t, 1e-3f);
        }

        [Test]
        public void Text_ReportsTheLineOfAnError()
        {
            var e = Assert.Throws<FormatException>(() => KinoText.Parse("shot A\nbogus 1\nend"));
            StringAssert.Contains("Zeile 2", e.Message);
            Assert.Throws<FormatException>(() => KinoText.Parse("shot A\ndur 3\n"));          // no end
            Assert.Throws<FormatException>(() => KinoText.Parse("shot A\nkey 0 1 x 3\nend"));  // not a number
        }

        [Test]
        public void Prepare_RejectsKeysThatDoNotAdvance()
        {
            var s = new KinoShot { id = "T" };
            s.keys.Add(new KinoKey { t = 1f });
            s.keys.Add(new KinoKey { t = 1f });
            Assert.Throws<InvalidOperationException>(() => s.Prepare());
            var one = new KinoShot { id = "T" };
            one.keys.Add(new KinoKey());
            Assert.Throws<InvalidOperationException>(() => one.Prepare());
        }

        [Test]
        public void Shake_SameSeedGivesTheSamePoseForDifferentIds()
        {
            const string body = "dur 3 ; shake 0.3 0.02\nopt seed X\nkey 0 0 2 0 look 0 2 10 fov 70\nkey 3 0 2 5 look 0 2 10 fov 70\nend\n";
            var l = KinoText.Parse("shot P\n" + body + "shot Q\n" + body + "shot R\n" + body.Replace("opt seed X\n", ""));
            var a = l[0].Sample(1.3f); var b = l[1].Sample(1.3f); var c = l[2].Sample(1.3f);
            Assert.AreEqual(a.fwd.x, b.fwd.x, 1e-6f); Assert.AreEqual(a.pos.y, b.pos.y, 1e-6f); Assert.AreEqual(a.roll, b.roll, 1e-6f);
            Assert.AreNotEqual(a.fwd.x, c.fwd.x);
        }

        const string Flyer = "shot LEAD\ndur 6 ; fpv 1\nkey 0 0 3 0 fov 90\nkey 3 0 3 30 fov 90\nkey 6 30 3 60 fov 90\nend\n";

        [Test]
        public void Ride_SitsOnTheDroneWithItsBank()
        {
            var l = KinoText.Parse(Flyer + "shot CAM\ndur 3 ; tilt 25\nopt leader LEAD\nopt ride\nkey 0 0 0 0 fov 110\nkey 3 0 0 0 fov 110\nend\n");
            KinoText.Link(l);
            var lead = l[0]; var cam = l[1];
            Assert.AreSame(lead, cam.leader);
            lead.Flight(2f, out var lp, out var lf, out _);
            var c = cam.Sample(2f);
            Assert.AreEqual(lp.x, c.pos.x, 1e-4f); Assert.AreEqual(lp.z, c.pos.z, 1e-4f);
            // the camera is tilted 25 degrees from the drone's flight direction (about its side axis, so it banks with the body)
            float ang = (float)(Math.Acos(Math.Clamp(KVec.Dot(c.fwd, lf), -1f, 1f)) * 180f / Math.PI);
            Assert.AreEqual(25f, ang, 0.5f);
        }

        [Test]
        public void Chase_KeysAreOffsetsInTheHeadingFrame_AndTofsShiftsTheLeader()
        {
            var l = KinoText.Parse(Flyer + "shot CH\ndur 3\nopt leader LEAD\nopt chase 0.5\nopt tofs 1.5\n"
                + "key 0 0 2 -5 look 0 0 3 fov 60\nkey 3 0 2 -5 look 0 0 3 fov 60\nend\n");
            KinoText.Link(l);
            Assert.AreEqual(1.5f, l[1].tofs, 1e-6f);
            l[0].Flight(1.5f + 1f, out var lp, out _, out _);       // clip time 1 -> the leader at 2.5 s
            var c = l[1].Sample(1f);
            // the leader flies along +z here, so 5 m behind it = z - 5 and 2 m above
            Assert.AreEqual(lp.y + 2f, c.pos.y, 0.05f);
            Assert.AreEqual(lp.z - 5f, c.pos.z, 0.5f);
            Assert.AreEqual(1f, c.fwd.Length, 1e-4f);
        }

        [Test]
        public void Link_UnknownLeaderThrows()
        {
            var l = KinoText.Parse("shot A\nopt leader NOPE\nkey 0 0 0 0\nkey 1 0 0 1\nend\n");
            Assert.Throws<InvalidOperationException>(() => KinoText.Link(l));
        }

        [Test]
        public void Track_LooksAtTheDrone()
        {
            var l = KinoText.Parse(Flyer + "shot TR\ndur 3\nopt leader LEAD\nopt track\nkey 0 8 5 0 look 0 0 0 fov 60\nkey 3 8 5 20 look 0 0 0 fov 60\nend\n");
            KinoText.Link(l);
            var c = l[1].Sample(1f);
            l[0].Flight(1f, out var lp, out _, out _);
            var want = (lp - c.pos).Normalized;
            Assert.AreEqual(want.x, c.fwd.x, 1e-4f); Assert.AreEqual(want.y, c.fwd.y, 1e-4f); Assert.AreEqual(want.z, c.fwd.z, 1e-4f);
        }

        [Test]
        public void Track_LagMakesTheAimFollowBehindTheDrone()
        {
            // the drone flies along +z at 10 m/s; with tracklag 0.5 the aim is about 5 m behind the drone (z smaller), still a unit direction
            var l = KinoText.Parse("shot LEAD\ndur 6 ; fpv 1\nkey 0 0 3 0 fov 90\nkey 6 0 3 60 fov 90\nend\n"
                + "shot TR\ndur 3\nopt leader LEAD\nopt track\nopt tracklag 0.5\nkey 0 8 3 0 look 0 0 0 fov 60\nkey 3 8 3 0 look 0 0 0 fov 60\nend\n"
                + "shot T0\ndur 3\nopt leader LEAD\nopt track\nkey 0 8 3 0 look 0 0 0 fov 60\nkey 3 8 3 0 look 0 0 0 fov 60\nend\n");
            KinoText.Link(l);
            var lag = l[1].LaggedDrone(3f, 0.5f);
            l[0].Flight(3f, out var now, out _, out _);
            Assert.Less(lag.z, now.z - 3f);                 // delayed by roughly tau * v = 5 m (the window is cut at 3 tau)
            Assert.Greater(lag.z, now.z - 8f);
            var a = l[1].Sample(3f); var b = l[2].Sample(3f);
            Assert.AreEqual(1f, a.fwd.Length, 1e-4f);
            Assert.Less(a.fwd.z, b.fwd.z);                  // aims further back than the camera that is nailed to the drone
        }

        [Test]
        public void Track_FrameOffsetPutsTheDroneAtTheThird()
        {
            var l = KinoText.Parse("shot LEAD\ndur 6 ; fpv 1\nkey 0 0 3 0 fov 90\nkey 6 0 3 0.001 fov 90\nend\n"
                + "shot TR\ndur 3\nopt leader LEAD\nopt track\nopt trackframe -0.1667 0\nkey 0 0 3 -10 look 0 0 0 fov 60\nkey 3 0 3 -10 look 0 0 0 fov 60\nend\n");
            KinoText.Link(l);
            var c = l[1].Sample(1f);
            // the camera looks along +z; the aim is turned to the right so the drone (straight ahead) shows left of the centre
            Assert.Greater(c.fwd.x, 0f);
            float hf = 60f * MathF.PI / 360f;
            Assert.AreEqual(-0.1667f, -MathF.Tan(MathF.Atan2(c.fwd.x, c.fwd.z)) / (2f * MathF.Tan(hf)), 2e-3f);
        }

        [Test]
        public void Csv_ZeroBasedMotorColumns()
        {
            const string csv = "frame,t,x,y,z,qx,qy,qz,qw,rpm0,rpm1,rpm2,rpm3\n0,0,0,1,0,0,0,0,1,100,200,300,400\n1,1,0,1,1,0,0,0,1,100,200,300,400\n2,2,0,1,2,0,0,0,1,100,200,300,400\n";
            var c = KinoCsv.Parse(csv);
            var rpm = new float[4];
            c.At(0.5f, out _, out _, out _, rpm);
            Assert.AreEqual(100f, rpm[0], 1e-3f); Assert.AreEqual(400f, rpm[3], 1e-3f);
        }

        [Test]
        public void Csv_ParsesAndInterpolates()
        {
            // a drone flying along +z at 10 m/s, level; the quaternion turns it 90 degrees to the right (about y) in the last row
            const string csv = "t,x,y,z,qx,qy,qz,qw,vx,vy,vz,rpm1,rpm2,rpm3,rpm4\n0,0,1,0,0,0,0,1,0,0,10,1000,1000,1000,1000\n1,0,1,10,0,0,0,1,0,0,10,2000,2000,2000,2000\n2,0,1,20,0,0.7071068,0,0.7071068,0,0,10,3000,3000,3000,3000\n";
            var c = KinoCsv.Parse(csv);
            Assert.AreEqual(3, c.Count);
            var rpm = new float[4];
            c.At(0.5f, out var p, out var q, out var v, rpm);
            Assert.AreEqual(5f, p.z, 1e-3f); Assert.AreEqual(1500f, rpm[0], 1e-2f);
            var f = KinoCsv.Rotate(q, new KVec(0, 0, 1));
            Assert.AreEqual(1f, f.z, 1e-4f);
            c.At(2f, out _, out var q2, out _, rpm);
            var f2 = KinoCsv.Rotate(q2, new KVec(0, 0, 1));
            Assert.AreEqual(1f, f2.x, 1e-4f);                 // a quarter turn about y: forward is +x (Unity)
            c.At(2.5f, out var p3, out _, out _, null);       // after the end: straight on
            Assert.AreEqual(25f, p3.z, 1e-3f);
        }

        [Test]
        public void Csv_RideFollowsTheBodyAttitude()
        {
            const string csv = "frame,x,y,z,qx,qy,qz,qw\n0,0,1,0,0,0,0,1\n1,0,1,1,0,0,0,1\n2,0,1,2,0,0,0,1\n";
            var lead = new KinoShot { id = "L", duration = 2f };
            lead.keys.Add(new KinoKey { t = 0, pos = new KVec(0, 0, 0) }); lead.keys.Add(new KinoKey { t = 2, pos = new KVec(0, 0, 1) });
            lead.Prepare();
            lead.recorded = KinoCsv.Parse(csv, 1f);
            lead.csvOrigin = new KVec(10, 0, 0); lead.csvYaw = 90f;      // turned a quarter: +z becomes +x
            var cam = new KinoShot { id = "C", duration = 2f, tilt = 30f, leader = lead };
            cam.opts["ride"] = new string[0];
            cam.keys.Add(new KinoKey { t = 0 }); cam.keys.Add(new KinoKey { t = 2 });
            cam.Prepare();
            var c = cam.Sample(1f);
            Assert.AreEqual(11f, c.pos.x, 1e-3f);           // 10 + 1 m along the turned axis
            Assert.IsTrue(c.hasUp);
            Assert.AreEqual(Math.Cos(30 * Math.PI / 180), c.fwd.x, 1e-4);      // looks along +x, 30 degrees up
            Assert.AreEqual(Math.Sin(30 * Math.PI / 180), c.fwd.y, 1e-4);
            Assert.AreEqual(0f, KVec.Dot(c.fwd, c.up), 1e-4f);
        }
    }
}
