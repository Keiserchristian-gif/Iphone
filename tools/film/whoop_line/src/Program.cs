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
