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
                var def = Lines.P2Schaukel(world); if (Environment.GetEnvironmentVariable("GAIN") != null) Runner.Gain = float.Parse(Environment.GetEnvironmentVariable("GAIN"));
                var (sim, r0, man) = Runner.FlyIlc(world, def, args.Length > 1 ? int.Parse(args[1]) : 6, true);
                Console.WriteLine($"Ref {r0.Dur:F2} s, max Schub {r0.MaxThrustG:F2} g, max quer {r0.MaxLat:F1} m/s2; Fenster {string.Join(", ", man.Select(m => $"{m.Name} {m.T0:F2}-{m.T1:F2}"))}");
                for (int sec = 0; sec * 1000 < sim.Log.Count; sec++)
                {
                    float mg = 0, mv = 0, mn = 99; double me = 0;
                    for (int j = sec * 1000; j < Math.Min(sim.Log.Count, (sec + 1) * 1000) && j < Runner.Last.KLog.Count; j++) { var L = sim.Log[j]; mv = MathF.Max(mv, L.Vel.Length()); mn = MathF.Min(mn, L.Vel.Length()); me = Math.Max(me, (r0.P[Runner.Last.KLog[j]] - L.Pos).Length()); }
                    Console.WriteLine($"  s {sec - 0.8:F1}: v {mn:F1}..{mv:F1}, Bahnfehler max {me * 100:F0} cm");
                }
                var (pp, cc, text) = Check.Run(world, sim.Log, def.TSkip, "Kollisionspruefung");
                Console.WriteLine(text);
                string outDir = Path.Combine(World.FindRepo(), "tools", "film", "whoop_line", "out");
                Directory.CreateDirectory(outDir);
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
