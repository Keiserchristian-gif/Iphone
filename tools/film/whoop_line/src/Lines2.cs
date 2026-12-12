using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace WhoopLine
{
    /// <summary>Version 2: Linien aus Wegpunktstrecken und aufgezeichneten Stickskript-Tricks.</summary>
    public static class Tricks
    {
        // Parameter aus der Suche (`dotnet run -- lab <trick> ...`), Einstieg: gerader Flug mit v (m/s) in h (m) ueber Grund
        public static readonly double[] RollP = { 0.979, 0.593, 0.804, 0.210, 0.505, 0.142, -0.293 };
        public static readonly double[] FrontP = { 0.959, 0.592, 0.789, 0.000, 0.541, 0.127, -0.002 };
        public static readonly double[] BackP = { 0.992, 0.588, 0.572, 0.183, 0.510, 0.314, 0.009 };
        public static readonly double[] YawP = { 0.824, 0.593, 0.304, 0.287 };
        public static readonly double[] LoopP = { 0.355, 0.649, 1.963, 0.483, 0.557, 0.204, 0.365, 0.476 };
        public static readonly double[] SplitP = { 0.901, 0.361, 0.016, 0.695, 0.300, 0.491, 0.594, 0.524 };

        // Version 3: Einstieg 7 m/s (Loop 5,6, Split-S 6,5 m/s aus 3,6 m); Suchlaeufe `dotnet run -- lab ...`
        public static readonly double[] RollP3 = { 0.925, 0.646, 0.800, 0.000, 0.544, 0.216, 0.042 };
        public static readonly double[] FrontP3 = { 0.955, 0.619, 0.876, 0.000, 0.636, 0.343, 0.013 };
        public static readonly double[] BackP3 = { 0.935, 0.643, 0.695, 0.020, 0.835, 0.194, -0.014 };
        public static readonly double[] YawP3 = { 0.910, 0.674, 0.340, 0.301 };
        public static readonly double[] LoopP3 = { 0.380, 0.650, 1.872, 0.500, 0.594, 0.238, 0.493, 0.486 };
        public static readonly double[] SplitP3 = { 0.985, 0.316, 0.010, 0.708, 0.306, 0.446, 0.564, 0.423 };

        public static Trick Roll(World w, float v, float h) => Trick.Record(w, "Rolle", RollP, TrickLab.RollM, TrickLab.RollWin(RollP), v, h);
        public static Trick Front(World w, float v, float h) => Trick.Record(w, "Frontflip", FrontP, p => TrickLab.FlipM(p, 1), TrickLab.RollWin(FrontP), v, h);
        public static Trick Back(World w, float v, float h) => Trick.Record(w, "Backflip", BackP, p => TrickLab.FlipM(p, -1), TrickLab.RollWin(BackP), v, h);
        public static Trick Yaw(World w, float v, float h) => Trick.Record(w, "Gier-Snap", YawP, TrickLab.YawM, TrickLab.YawWin(YawP), v, h);
        public static Trick Loop(World w, float v, float h) => Trick.Record(w, "Powerloop", LoopP, TrickLab.LoopM, TrickLab.LoopWin(LoopP), v, h);
        public static Trick Split(World w, float v, float h) => Trick.Record(w, "Split-S", SplitP, TrickLab.SplitM, TrickLab.SplitWin(SplitP), v, h);
    }

    public sealed class Built
    {
        public string Name; public Reference Ref; public List<Manual> Man; public double TSkip = 1.0;
        public List<(string name, double t0, double t1)> Ev; public Builder B;
    }

    public static class Lines2
    {
        public static Built P1V2(World w, World lab)
        {
            var b = new Builder(w);
            var tRoll = Tricks.Roll(lab, 6f, 1.3f); var tYaw = Tricks.Yaw(lab, 6f, 1.3f); var tSplit = Tricks.Split(lab, 5.5f, 4.0f); var tBack = Tricks.Back(lab, 6f, 1.3f);
            float g(float x, float z) => w.Ground.Height(x, z) + World.GroundOffset;
            var bc = w.BasinC; float bx = bc.X, bz = bc.Z;
            var p0 = b.Path();
            // Stumpf-Slalom (Ost) -> Anstieg zur Rolle ueber dem Becken
            p0.P("start", -164.6f, -150.6f, 0.65f, 5.5f).P("a1", -167.4f, -150.2f, 0.6f, 5.5f).P("a2", -170.3f, -149.7f, 0.6f, 5.5f).P("s1", -172.0f, -149.4f, 0.55f, 5.5f).P("s2", -173.4f, -148.6f, 0.55f, 5.4f)
              .P("s3", -175.5f, -148.2f, 0.55f, 5.4f).P("s4", -177.6f, -146.6f, 0.6f, 5.4f).P("s5", -179.7f, -146.0f, 0.6f, 5.5f)
              .P("s6", -181.4f, -146.2f, 0.7f, 5.6f).P("s7", -183.2f, -146.4f, 0.9f, 5.8f).P("r1", -184.4f, -145.9f, 1.2f, 6.0f).P("rollIn", -185.4f, -145.9f, 1.3f, 6.0f);
            b.Do(tRoll, 180f, "Rolle 360 Grad");
            Vector3 re = new Vector3(-185.4f, g(-185.4f, -145.9f) + 1.3f, -145.9f) + Rot(tRoll.ExitRel, 180f);
            float hd = 180f;
            var p1 = b.Path();
            float yx = re.X - 3.6f, yz = re.Z;
            p1.P("y0", re.X - 1.8f, re.Z, 1.3f, 6.0f).P("yawIn", yx, yz, 1.3f, 6.0f);
            b.Do(tYaw, hd, "Gier-Snap (Bang)");
            Vector3 ye = new Vector3(yx, g(yx, yz) + 1.3f, yz) + Rot(tYaw.ExitRel, hd);
            var p2 = b.Path();
            p2.P("k1", ye.X - 1.4f, ye.Z - 1.2f, 1.1f, 5.4f).P("k2", -200.4f, -150.4f, 1.0f, 5.0f).P("k3", -199.6f, -153.2f, 0.9f, 4.8f)
              .P("k4", -198.4f, -156.0f, 1.0f, 4.6f).P("k5", -196.2f, -156.6f, 1.4f, 4.8f).P("k6", -193.4f, -155.6f, 2.2f, 5.0f).P("k7", -191.0f, -153.8f, 3.2f, 5.2f)
              .P("k8", -189.6f, -151.8f, 3.8f, 5.4f).P("k9", bx, bz - 3.5f, 4.0f, 5.5f).P("splitIn", bx, bz - 2.2f, 4.0f, 5.5f);
            Vector3 sIn = new Vector3(bx, g(bx, bz - 2.2f) + 4.0f, bz - 2.2f);
            b.Do(tSplit, 90f, "Split-S ueber dem Becken");
            Vector3 se = sIn + Rot(tSplit.ExitRel, 90f);
            var p3 = b.Path();
            p3.P("e1", se.X + 0.2f, se.Z - 1.6f, 1.4f, 5.0f).P("e2", -187.4f, -152.6f, 1.3f, 5.8f).P("flipIn", -187.4f, -155.2f, 1.3f, 6.0f);
            b.Do(tBack, 270f, "Backflip");
            Vector3 fe = new Vector3(-187.4f, g(-187.4f, -155.2f) + 1.3f, -155.2f) + Rot(tBack.ExitRel, 270f);
            var p4 = b.Path();
            p4.P("f1", fe.X + 1.2f, fe.Z - 2.2f, 1.4f, 5.4f).P("f2", -183.6f, fe.Z - 3.4f, 1.8f, 5.6f).P("f3", -181.0f, fe.Z - 3.6f, 2.5f, 5.6f)
              .P("diveTop", -178.2f, -163.2f, 3.1f, 5.6f).P("d1", -175.9f, -161.5f, 2.9f, 5.8f).P("d2", -174.0f, -159.6f, 2.7f, 6.0f).P("d3", -172.4f, -158.0f, 2.5f, 6.0f)
              .P("d4", -171.0f, -156.6f, 1.5f, 6.0f).P("d5", -169.6f, -155.2f, 1.15f, 5.8f).P("x1", -166.4f, -152.2f, 0.9f, 4.8f).P("x2", -164.2f, -150.2f, 1.2f, 3.4f).P("x3", -163.0f, -148.8f, 1.4f, 2.6f);
            b.VMin = 0.3f; var r = b.Compile();
            return new Built { Name = "p1_wasser_v2", Ref = r, Man = b.Windows, B = b, Ev = b.Events.Concat(new[] { ("Stumpf-Slalom", NT(b, "s1"), NT(b, "s6", "s5")), ("Ringsitz-Kehre und Huegel-Ueberflug", NT(b, "k2"), NT(b, "k6", "k5")), ("Dive an der Rutsche", NT(b, "diveTop"), NT(b, "d5")) }).OrderBy(e => e.Item2).ToList() };
        }
        public static float LoopDx, LoopDy, LoopDz;
        static double NT(Builder b, params string[] names) { foreach (var n in names) if (b.NameT.TryGetValue(n, out var t)) return t; throw new Exception("keine Wegmarke " + string.Join("/", names) + "; vorhanden: " + string.Join(",", b.NameT.Keys)); }
        static Vector3 Rot(Vector3 q, float headDeg) { float ph = headDeg * MathF.PI / 180f, c = MathF.Cos(ph), s = MathF.Sin(ph); return new Vector3(q.X * c - q.Z * s, q.Y, q.X * s + q.Z * c); }

        public static Built P2V2(World w)
        {
            var b = new Builder(w); var sc = w.SwingCentre; float bar = w.SwingBarY; float zb = sc.Z, xb = sc.X;
            var tLoop = Tricks.Loop(w, 5f, 1.2f); var tRoll = Tricks.Roll(w, 6f, 1.3f); var tYaw = Tricks.Yaw(w, 6f, 1.3f);
            var tSplit = Tricks.Split(w, 5.5f, 4.0f); var tFront = Tricks.Front(w, 6f, 1.3f);
            float g(float x, float z) => w.Ground.Height(x, z) + World.GroundOffset;
            var p0 = b.Path();
            p0.P("start", -387.6f, -215.0f, 0.6f, 5.5f)
              .P("sp1", -386.9f, -214.2f, 0.6f, 5.4f).P("sp2", -386.2f, -213.7f, 0.6f, 5.4f)
              .P("sp4", -385.0f, -213.5f, 0.6f, 5.2f).P("sp5", -383.4f, -213.7f, 0.7f, 5.6f).P("sp6", -381.8f, -213.8f, 0.7f, 5.6f)
              .P("sl1", -380.2f, -214.2f, 0.6f, 4.8f).P("sl2", -379.2f, -214.9f, 0.55f, 4.6f).P("sl3", -378.85f, -216.0f, 0.55f, 4.5f)
              .P("tunnelN", -378.85f, -217.0f, 0.55f, 4.5f).P("tunnelS", -378.85f, -218.1f, 0.55f, 4.5f).P("sl4", -378.85f, -219.0f, 0.55f, 4.7f)
              .P("pa0", -378.4f, -220.5f, 0.7f, 5.0f).P("pa1", -377.2f, -221.5f, 0.75f, 5.4f).P("pa2", -375.4f, -221.4f, 0.85f, 5.7f).P("pa3", -374.4f, -219.6f, 1.0f, 5.9f)
              .P("pa4", -372.6f, -218.3f, 1.1f, 5.7f).P("pa5", -370.5f, zb, 1.15f, 5.5f).P("l0", -366.5f, zb, 1.2f, 5.2f);
            float exl = (float)(xb - tLoop.Cx), eyl = (float)(bar + 0.6 - tLoop.Cy);
            p0.Abs("loopIn", exl + LoopDx, eyl + LoopDy, zb + LoopDz, 5.0f);
            b.Do(tLoop, 0f, "Powerloop um den Schaukelbalken");
            Vector3 le = new Vector3(exl + LoopDx, eyl + LoopDy, zb + LoopDz) + Rot(tLoop.ExitRel, 0f);
            // Ost-Strecke: Rolle, Gier-Snap, Anstieg und Split-S
            float xr = le.X + 4.6f; var p2 = b.Path();
            p2.P("r1", le.X + 2.4f, zb, 1.3f, 6.0f).P("rollIn", xr, zb, 1.3f, 6.0f);
            b.Do(tRoll, 0f, "Rolle 360 Grad");
            float xy = xr + tRoll.ExitRel.X + 4.0f; var p3 = b.Path();
            p3.P("y1", xr + tRoll.ExitRel.X + 2.0f, zb, 1.3f, 6.0f).P("yawIn", xy, zb, 1.3f, 6.0f);
            b.Do(tYaw, 0f, "Gier-Snap (Bang)");
            float xh = xy + tYaw.ExitRel.X; var p4 = b.Path();
            p4.P("h1", xh + 2.0f, zb, 1.8f, 6.0f).P("h2", xh + 4.0f, zb, 3.0f, 5.8f).P("h3", xh + 5.6f, zb, 3.8f, 5.6f).P("h4", xh + 6.8f, zb, 4.0f, 5.5f).P("splitIn", xh + 7.8f, zb, 4.0f, 5.5f);
            Vector3 sIn = new Vector3(xh + 7.8f, g(xh + 7.8f, zb) + 4.0f, zb);
            b.Do(tSplit, 0f, "Split-S");
            Vector3 se = sIn + tSplit.ExitRel;
            // West-Strecke: Frontflip, Anstieg, Dive, Kettenluecke, Stall und Ausstieg
            float xf = se.X - 7.0f; float zs = se.Z; var p5 = b.Path();
            p5.P("w1", se.X - 3.0f, zs, 1.2f, 5.0f).P("w2", se.X - 5.0f, zs, 1.3f, 5.8f).P("flipIn", xf, zs, 1.3f, 6.0f);
            b.Do(tFront, 180f, "Frontflip");
            float xe = xf - tFront.ExitRel.X; var p6 = b.Path();
            p6.P("c1", xe - 2.0f, zs + (zb - zs) * 0.2f, 2.0f, 5.8f).P("diveTop", xe - 4.2f, zs + (zb - zs) * 0.4f, 3.2f, 5.6f).P("dv1", xe - 6.4f, zs + (zb - zs) * 0.6f, 2.3f, 6.0f).P("dv2", xe - 8.4f, zs + (zb - zs) * 0.8f, 1.2f, 6.2f)
              .P("dv3", xe - 10.2f, zb, 0.85f, 6.2f).P("gapIn", xb + 2.2f, zb, 0.8f, 6.2f).P("gap", xb, zb, 0.8f, 6.2f).P("gapOut", xb - 2.3f, zb, 0.85f, 6.0f)
              .P("x2", xb - 5.0f, zb + 1.4f, 1.2f, 3.6f).P("stallA", xb - 6.2f, zb + 2.1f, 1.4f, 0.6f).P("stallB", xb - 6.3f, zb + 2.15f, 1.45f, 0.3f)
              .P("stallC", xb - 6.3f, zb + 2.15f, 1.45f, 0.3f).P("o1", xb - 6.7f, zb + 2.5f, 1.9f, 2.0f);
            b.VMin = 0.3f; var r = b.Compile();
            return new Built { Name = "p2_schaukel_v2", Ref = r, Man = b.Windows, B = b, Ev = b.Events.Concat(new[] { ("Plattformtunnel", b.NameT["tunnelN"], b.NameT["tunnelS"]), ("Bogen um die Baeume", b.NameT["pa0"], b.NameT["pa3"]), ("Stall (Hover-Pause)", b.NameT["stallA"], b.NameT["stallC"] + 0.2), ("Dive mit Abfangbogen", b.NameT["diveTop"], b.NameT["dv3"]), ("Durchflug Kettenluecke", b.NameT["gapIn"], b.NameT["gapOut"]) }).OrderBy(e => e.Item2).ToList() };
        }
    }
}
