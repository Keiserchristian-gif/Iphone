using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace WhoopLine
{
    public static class Run2
    {
        public sealed class Result { public Sim Sim; public Pilot Pilot; public Reference Ref; public Built Bt; public bool Crashed, CollisionOk; public float Prop, Cam; public List<SauberRow> Rows; public SauberRow All; public List<Output.Ev> Evs; public double Dur; }
        public static Result Last;
        public static bool Quiet;
        static void Say(string t) { if (!Quiet) Console.WriteLine(t); }
        public static int Do(World world, Built bt, bool write = true)
        {
            var r = bt.Ref;
            Say($"Ref {r.Dur:F2} s, max Schub {r.MaxThrustG:F2} g; Tricks: {string.Join(", ", bt.Man.Select(m => $"{m.Name} {m.T0:F2}-{m.T1:F2}"))}");
            var sim = Runner.Fly(world, r, bt.Man, out var pilot);
            Say($"Flug {sim.Log.Count / 1000.0:F2} s, abgestuerzt: {sim.Crashed}");
            double Refine(double tRef)
            {   // Realzeit = Zeitpunkt, zu dem der Whoop der Sollposition am naechsten ist (naehe der Zeit aus dem Fortschrittsindex)
                double tg = Output.RealTimeT(pilot, tRef, bt.TSkip) + bt.TSkip; int j0 = (int)(tg * 1000); int kr = Math.Clamp((int)Math.Round(tRef * 1000), 0, r.P.Length - 1);
                float best = 1e9f; int bj = j0;
                for (int j = Math.Max(0, j0 - 1200); j < Math.Min(sim.Log.Count, j0 + 1200); j++) { float d = Vector3.Distance(sim.Log[j].Pos, r.P[kr]); if (d < best) { best = d; bj = j; } }
                return bj / 1000.0 - bt.TSkip;
            }
            var evs = bt.Ev.Select(e => new Output.Ev { Name = e.name, T0 = Math.Max(0, Refine(e.t0)), T1 = Math.Max(0, Refine(e.t1)) }).ToList();
            foreach (var m in bt.Man)
            {
                int k0 = (int)(m.TStart * 1000), k1 = (int)((m.TStart + (m.T1 - m.T0)) * 1000); if (k0 < 0 || k1 >= sim.Log.Count) { Say($"  Trick {m.Name}: nicht erreicht"); continue; }
                var A = sim.Log[k0]; var B = sim.Log[k1]; int ka = (int)(m.T0 * 1000), kb = (int)(m.T1 * 1000);
                var up0 = Vector3.Transform(Vector3.UnitY, A.Rot); var up1 = Vector3.Transform(Vector3.UnitY, B.Rot);
                Say($"  Trick {m.Name}: Einstieg v {A.Vel.Length():F1} (soll {r.V[ka].Length():F1}), Lagefehler {(A.Pos - r.P[ka]).Length() * 100:F0} cm, Kipp {Math.Acos(Math.Clamp(up0.Y, -1f, 1f)) * 57.3:F0} | Ausstieg Fehler {(B.Pos - r.P[kb]).Length() * 100:F0} cm v {B.Vel.Length():F1} (soll {r.V[kb].Length():F1}) Kipp {Math.Acos(Math.Clamp(up1.Y, -1f, 1f)) * 57.3:F0}");
            }
            for (int sec = 0; sec * 1000 < sim.Log.Count; sec++)
            {
                float mv = 0, mn = 99; double me = 0;
                for (int j = sec * 1000; j < Math.Min(sim.Log.Count, (sec + 1) * 1000) && j < pilot.KLog.Count; j++) { var L = sim.Log[j]; mv = MathF.Max(mv, L.Vel.Length()); mn = MathF.Min(mn, L.Vel.Length()); me = Math.Max(me, (r.P[pilot.KLog[j]] - L.Pos).Length()); }
                Say($"  s {sec - bt.TSkip:F1}: v {mn:F1}..{mv:F1}, Bahnfehler max {me * 100:F0} cm");
            }
            var (pp, cc, text) = Check.Run(world, sim.Log, bt.TSkip, "Kollisionspruefung " + bt.Name);
            Say(text.Split('\n').Last(l => l.StartsWith("Gesamt")));
            foreach (var l in text.Split('\n').Where(l => l.Contains("ZU NAH"))) Say(l);
            var (rows, all, stext) = Sauber.Analyse(world, sim, bt.Man, bt.TSkip, evs); Say(stext);
            Last = new Result { Sim = sim, Pilot = pilot, Ref = r, Bt = bt, Crashed = sim.Crashed, CollisionOk = pp >= Check.MinProp && cc >= Check.MinCam, Prop = pp, Cam = cc, Rows = rows, All = all, Evs = evs, Dur = sim.Log.Count / 1000.0 - bt.TSkip };
            if (!write) return 0;
            string outDir = Path.Combine(World.FindRepo(), "tools", "film", "whoop_line", "out");
            Directory.CreateDirectory(outDir);
            Output.WriteCsv2(Path.Combine(outDir, bt.Name + ".csv"), world, sim, evs.OrderBy(e => e.T0).ToList(), bt.TSkip);
            Output.WriteEvents(Path.Combine(outDir, bt.Name + "_ereignisse.csv"), evs.OrderBy(e => e.T0).ToList());
            File.WriteAllText(Path.Combine(outDir, "sauber_" + bt.Name + ".txt"), stext);
var evText = new System.Text.StringBuilder("\nMindestabstand je Element (Props / Linse, bei Name des naechsten Hindernisses):\n");
            foreach (var e in evs.OrderBy(e => e.T0))
            {
                float mp = 99, mc = 99; string np = "", nc = "";
                for (int k = Math.Max(0, (int)((e.T0 + bt.TSkip) * 1000)); k <= Math.Min(sim.Log.Count - 1, (int)((e.T1 + bt.TSkip) * 1000)); k += 2)
                {
                    var L = sim.Log[k]; var rr = Check.At(world, L.Pos, L.Rot, Check.Near(world, L.Pos, 1.2f));
                    if (rr.Prop < mp) { mp = rr.Prop; np = rr.PropName; }
                    if (rr.Cam < mc) { mc = rr.Cam; nc = rr.CamName; }
                }
                evText.AppendLine($"  {e.Name,-38} Props {mp * 100,6:F1} cm ({np}) | Linse {mc * 100,6:F1} cm ({nc})");
            }
            text += evText.ToString(); Say(evText.ToString());
            File.WriteAllText(Path.Combine(outDir, "kollision_" + bt.Name + ".txt"), text + "\nEreignisse:\n" + string.Join("\n", evs.OrderBy(e => e.T0).Select(e => $"  {e.T0,6:F2} - {e.T1,6:F2} s  {e.Name}")) + "\n");
            foreach (var e in evs.OrderBy(e => e.T0)) Say($"  {e.T0,6:F2} - {e.T1,6:F2} s  {e.Name}");
            File.WriteAllText(Path.Combine(outDir, "kamera_" + bt.Name + ".txt"), Kamera.RunAuto(world, sim.Log, bt.TSkip, evs.OrderBy(e => e.T0).ToList()));
            return 0;
        }
    }
}
