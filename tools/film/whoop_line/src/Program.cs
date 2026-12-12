using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using FPVSim.Core;

namespace WhoopLine
{
    static class Program
    {
        static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string cmd = args.Length > 0 ? args[0] : "line";
            var world = new World();
            if (cmd == "lab")
            {
                if (Environment.GetEnvironmentVariable("RATEMAX") != null) Sim.RateMax = float.Parse(Environment.GetEnvironmentVariable("RATEMAX"));
                float v = args.Length > 2 ? float.Parse(args[2]) : 5f, h = args.Length > 3 ? float.Parse(args[3]) : 1.5f; int n = args.Length > 4 ? int.Parse(args[4]) : 150;
                if (args[1] == "roll")
                {
                    var lo = new double[] { 0.6, 0.30, 0.1, 0.0, 0.5, 0.1, -0.4 }; var hi = new double[] { 1.0, 0.75, 0.9, 0.9, 1.0, 0.6, 0.4 };
                    Func<double[], TrickResult> ev = p => TrickLab.Run(world, v, h, () => TrickLab.RollM(p), TrickLab.RollWin(p));
                    var best = TrickLab.Search(ev, r => TrickLab.RollCost(r), lo, hi, n, 1);
                    Console.WriteLine("p = [" + string.Join(", ", best.Select(x => x.ToString("F3"))) + "]  " + ev(best));
                }
                if (args[1] == "split")
                {
                    float ht = args.Length > 5 ? float.Parse(args[5]) : 1.2f;
                    var lo = new double[] { 0.7, 0.25, 0.0, 0.3, 0.3, 0.0, 0.3, 0.0 }; var hi = new double[] { 1.0, 0.45, 0.25, 1.0, 1.2, 0.5, 0.9, 0.9 };
                    Func<double[], TrickResult> ev = p => TrickLab.Run(world, v, h, () => TrickLab.SplitM(p), TrickLab.SplitWin(p), 0.3f, false, 0);
                    var best = TrickLab.Search(ev, r => TrickLab.SplitCost(r, ht), lo, hi, n, 3);
                    Console.WriteLine("p = [" + string.Join(", ", best.Select(x => x.ToString("F3"))) + "]  " + ev(best) + $" | MaxTilt {ev(best).MaxTilt:F0} Vx {ev(best).Vx:F1} hExit {ev(best).HExit:F2} minH {ev(best).MinH:F2}");
                }
                if (args[1] == "rec")
                {
                    foreach (var t in new[] { Tricks.Loop(world, 5f, 1.2f), Tricks.Roll(world, 6f, 1.3f), Tricks.Yaw(world, 6f, 1.3f), Tricks.Split(world, 5.5f, 4.0f), Tricks.Front(world, 6f, 1.3f) })
                        Console.WriteLine($"{t.Name}: N {t.N} Fenster {t.Window:F2} Eintritt v {t.Vr[0].Length():F1} Austritt v {t.ExitVelRel.Length():F1} ({t.ExitVelRel.X:F1},{t.ExitVelRel.Y:F1}) Weg ({t.ExitRel.X:F1},{t.ExitRel.Y:F1},{t.ExitRel.Z:F1}) Loop R {t.LoopR:F2} C ({t.Cx:F2},{t.Cy:F2})");
                }
                if (args[1] == "yaw")
                {
                    var lo = new double[] { 0.7, 0.3, 0.1, 0.1 }; var hi = new double[] { 1.0, 1.0, 0.8, 0.8 };
                    Func<double[], TrickResult> ev = p => TrickLab.Run(world, v, h, () => TrickLab.YawM(p), TrickLab.YawWin(p));
                    var best = TrickLab.Search(ev, r => TrickLab.YawCost(r), lo, hi, n, 1);
                    Console.WriteLine("p = [" + string.Join(", ", best.Select(x => x.ToString("F3"))) + "]  " + ev(best));
                }
                if (args[1] == "loop")
                {
                    double Rt = args.Length > 5 ? double.Parse(args[5]) : 1.7;
                    var lo = new double[] { 0.30, 0.25, 1.8, 0.3, 0.3, 0.0, 0.1, 0.3 }; var hi = new double[] { 0.65, 0.65, 2.8, 0.9, 1.0, 0.7, 0.9, 0.9 };
                    Func<double[], (TrickResult, TrickLab.LoopFit)> ev2 = p => { var tr = TrickLab.Run(world, v, h, () => TrickLab.LoopM(p), TrickLab.LoopWin(p), 1.2f, true, 800); int ks = (int)(TrickLab.LastSim.Log.Count * 0); var m = Runner.Last; return (tr, TrickLab.FitLoop(TrickLab.LastSim, TrickLab.LastKs, TrickLab.LastSim.Log.Count - 1)); };
                    Func<double[], TrickResult> ev = p => { var q = ev2(p); TrickLab.LastFit = q.Item2; return q.Item1; };
                    var best = TrickLab.Search(ev, r => TrickLab.LoopCost(r, TrickLab.LastFit, Rt), lo, hi, n, 5);
                    var res = ev(best); var f = TrickLab.LastFit;
                    Console.WriteLine("p = [" + string.Join(", ", best.Select(x => x.ToString("F3"))) + "]  " + res + $" | R {f.R:F2} Streuung {f.Spread * 100:F1} % Winkel {f.Ang:F0} Drift {f.Drift:F2}");
                }
                if (args[1] == "splitdbg")
                {
                    var p = args[5].Split(',').Select(double.Parse).ToArray();
                    var r = TrickLab.Run(world, v, h, () => TrickLab.SplitM(p), TrickLab.SplitWin(p), 0.3f, true, 0);
                    Console.WriteLine(r + $" MaxTilt {r.MaxTilt:F0}");
                    var L = TrickLab.LastSim.Log; for (int k = 800; k < L.Count; k += 50) { var u = Vector3.Transform(Vector3.UnitY, L[k].Rot); Console.WriteLine($"{k / 1000.0:F2} tilt {Math.Acos(Math.Clamp(u.Y, -1f, 1f)) * 57.3:F0} h {L[k].Pos.Y - 6.38f:F2} vx {L[k].Vel.X:F1} vy {L[k].Vel.Y:F1} thr {L[k].ThrStick:F2} sr {L[k].Roll:F2} sp {L[k].Pitch:F2}"); }
                }
                if (args[1] == "front" || args[1] == "back")
                {
                    int dir = args[1] == "front" ? 1 : -1;
                    var lo = new double[] { 0.6, 0.30, 0.1, 0.0, 0.5, 0.1, -0.3 }; var hi = new double[] { 1.0, 0.8, 0.9, 0.9, 1.0, 0.6, 0.3 };
                    Func<double[], TrickResult> ev = p => TrickLab.Run(world, v, h, () => TrickLab.FlipM(p, dir), TrickLab.RollWin(p));
                    var best = TrickLab.Search(ev, r => TrickLab.FlipCost(r), lo, hi, n, 1);
                    Console.WriteLine("p = [" + string.Join(", ", best.Select(x => x.ToString("F3"))) + "]  " + ev(best));
                }
                return 0;
            }
            if (cmd == "kombo")
            {
                foreach (var key in new[] { "frontroll", "backroll" })
                {
                    var d = Kit.Bank[key];
                    foreach (var dt in new[] { 0.55, 0.65, 0.75, 0.85, 0.95, 1.05, 1.2 })
                    {
                        var p = (double[])d.P.Clone(); p[0] = dt;
                        var r = TrickLab.Run(world, 7f, 1.5f, () => d.Make(p), d.Win(p), 1.0f, false, 0);
                        Console.WriteLine($"{key} dt {dt:F2} | Roll {r.NetRoll:F0} Nick {r.NetPitch:F0} Gier {r.NetYaw:F0} | dH {r.Dh:F2} Einbruch {r.Sag:F2} v aus {r.VExit:F1} Kipp {r.TiltExit:F0} Fenster {d.Win(p):F2} | {(r.Crash ? "BODEN" : "ok")}");
                    }
                }
                return 0;
            }
            if (cmd == "bank") { Bank.Run(world); return 0; }
            if (cmd == "test") return Test.All(world);
            if (cmd == "build") return Kit.Build(args[1], world, args.Length > 2 && args[2] == "adapt");
            if (cmd == "nt")
            {
                var b = Lines2.P2V2(world);
                foreach (var kv in b.B.NameT.OrderBy(k => k.Value)) { int k = Math.Clamp((int)(kv.Value * 1000), 0, b.Ref.N - 1); Console.WriteLine($"{kv.Key,-8} t {kv.Value:F2} P {b.Ref.P[k]}"); }
                return 0;
            }
            if (cmd == "p1info")
            {
                var w1 = new World(null, "P1");
                Console.WriteLine($"Becken Mitte {w1.BasinC} R {w1.BasinR} Boden {w1.BasinFloorY:F2} Rand {w1.BasinRimY:F2}; Rutsche {w1.SlideOrigin} ; Hindernisse {w1.Obstacles.Count}");
                foreach (var t in w1.TreeList) if (t.x > -215 && t.x < -158 && t.z > -178 && t.z < -125) Console.WriteLine($"  Baum x {t.x:F1} z {t.z:F1} h {t.h:F1} Boden {w1.Ground.Height(t.x, t.z):F2}");
                for (float z = -172; z <= -128; z += 4) { Console.Write($"z {z,5}: "); for (float x = -212; x <= -160; x += 4) Console.Write($"{w1.Ground.Height(x, z),6:F2}"); Console.WriteLine(); }
                return 0;
            }
            if (cmd == "v2")
            {
                string which = args.Length > 1 ? args[1] : "p2";
                if (which == "p2")
                {
                    Test.AlignP2(world);
                    Console.WriteLine($"  Offsets {Lines2.LoopDx:F3} {Lines2.LoopDy:F3} {Lines2.LoopDz:F3}");
                }
                if (which == "p1") { var w1 = new World(null, "P1"); return Run2.Do(w1, Lines2.P1V2(w1, world)); }
                var bt = Lines2.P2V2(world);
                return Run2.Do(world, bt);
            }
            if (cmd == "line")
            {
                var def = Lines.P2Schaukel(world); if (Environment.GetEnvironmentVariable("RS") != null) Lines.RollStick = float.Parse(Environment.GetEnvironmentVariable("RS")); if (Environment.GetEnvironmentVariable("RT") != null) Lines.RollThr = float.Parse(Environment.GetEnvironmentVariable("RT")); if (Environment.GetEnvironmentVariable("SRE") != null) Lines.SplitRollEnd = float.Parse(Environment.GetEnvironmentVariable("SRE")); if (Environment.GetEnvironmentVariable("RE") != null) Lines.RollEnd = float.Parse(Environment.GetEnvironmentVariable("RE")); if (Environment.GetEnvironmentVariable("GAIN") != null) Runner.Gain = float.Parse(Environment.GetEnvironmentVariable("GAIN"));
                var (sim, r0, man) = Runner.FlyIlc(world, def, args.Length > 1 ? int.Parse(args[1]) : 0, true);
                Console.WriteLine($"Ref {r0.Dur:F2} s, max Schub {r0.MaxThrustG:F2} g, max quer {r0.MaxLat:F1} m/s2; Fenster {string.Join(", ", man.Select(m => $"{m.Name} {m.T0:F2}-{m.T1:F2}"))}");
                for (int sec = 0; sec * 1000 < sim.Log.Count; sec++)
                {
                    float mg = 0, mv = 0, mn = 99; double me = 0;
                    for (int j = sec * 1000; j < Math.Min(sim.Log.Count, (sec + 1) * 1000) && j < Runner.Last.KLog.Count; j++) { var L = sim.Log[j]; mv = MathF.Max(mv, L.Vel.Length()); mn = MathF.Min(mn, L.Vel.Length()); me = Math.Max(me, (r0.P[Runner.Last.KLog[j]] - L.Pos).Length()); }
                    Console.WriteLine($"  s {sec - 0.8:F1}: v {mn:F1}..{mv:F1}, Bahnfehler max {me * 100:F0} cm");
                }
                if (Environment.GetEnvironmentVariable("DBG") != null)
                {
                    var q = Environment.GetEnvironmentVariable("DBG").Split(','); double d0 = double.Parse(q[0]), d1 = double.Parse(q[1]);
                    for (int k = (int)(d0 * 1000); k < (int)(d1 * 1000) && k < r0.N; k += 50)
                        Console.WriteLine($"REF t={k / 1000.0 - 0.8:F2} p=({r0.P[k].X + 358.72:F1},{r0.P[k].Y - 8.743:F2},{r0.P[k].Z + 217.92:F2}) v={r0.V[k].Length():F1} a={r0.A[k].Length():F1} F={(r0.A[k] + new Vector3(0, 9.81f, 0)).Length() / 9.81f:F2}g");
                }
                var (pp, cc, text) = Check.Run(world, sim.Log, def.TSkip, "Kollisionspruefung");
                Console.WriteLine(text);
                World.IncludeCleared = true; var w2 = new World(); World.IncludeCleared = false;
                var (pp2, cc2, text2) = Check.Run(w2, sim.Log, def.TSkip, "Sicherheitsvariante");
                text += "\nSicherheitsvariante (zusaetzlich die beim Import entfernten Baeume als Staemme angenommen):\n" + string.Join("\n", text2.Split('\n').Where(l => l.Contains("ZU NAH") || l.StartsWith("Gesamt"))) + "\n";
                Console.WriteLine(string.Join("\n", text2.Split('\n').Where(l => l.Contains("ZU NAH") || l.StartsWith("Gesamt"))));
                string outDir = Path.Combine(World.FindRepo(), "tools", "film", "whoop_line", "out");
                Directory.CreateDirectory(outDir);
                string kam = Kamera.Run(world, sim.Log, def.TSkip); Console.WriteLine(kam); File.WriteAllText(Path.Combine(outDir, "kamera_" + def.Name + ".txt"), kam);
                var evs = Output.Events(def, r0, Runner.Last, man);
                File.WriteAllText(Path.Combine(outDir, "kollision_" + def.Name + ".txt"), text + "\nEreignisse:\n" + string.Join("\n", evs.Select(e => $"  {e.T0,6:F2} - {e.T1,6:F2} s  {e.Name}")) + "\n");
                Output.WriteCsv(Path.Combine(outDir, def.Name + ".csv"), world, sim, Runner.Last, def, r0, man);
                Output.WriteEvents(Path.Combine(outDir, def.Name + "_ereignisse.csv"), evs);
                foreach (var e in evs) Console.WriteLine($"  {e.T0,6:F2} - {e.T1,6:F2} s  {e.Name}");
                for (int k = 0; k < sim.Log.Count; k += 250)
                {
                    var L = sim.Log[k];
                    Console.WriteLine($"t={L.T - def.TSkip,5:F2} pos=({L.Pos.X:F2},{L.Pos.Y - world.Ground.Height(L.Pos.X, L.Pos.Z):F2},{L.Pos.Z:F2}) v={L.Vel.Length():F1} thr={L.ThrStick:F2} R{L.Roll:F2} P{L.Pitch:F2} Y{L.Yaw:F2}");
                }
            }
            return 0;
        }
    }
}
