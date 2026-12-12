using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace WhoopLine
{
    /// <summary>Automatische Pruefung der v2-Linien: Absturz, Kollision, Sauberkeitskennzahlen, Tempo, Dauer, Elementtakt.</summary>
    public static class Test
    {
        public static void AlignP2(World world)
        {
            for (int it = 0; it < 6; it++)
            {
                var b0 = Lines2.P2V2(world); var sim0 = Runner.Fly(world, b0.Ref, b0.Man, out var pi0);
                var m0 = b0.Man.First(m => m.Name.StartsWith("Powerloop")); int ks = (int)(m0.TStart * 1000), ke = ks + (int)((m0.T1 - m0.T0) * 1000);
                var f = TrickLab.FitLoop(sim0, ks, Math.Min(ke, sim0.Log.Count - 1));
                double cxw = sim0.Log[ks].Pos.X + f.Cx, cyw = sim0.Log[ks].Pos.Y + f.Cy;
                double ex = world.SwingCentre.X - cxw, ey = world.SwingBarY + 0.6 - cyw;
                Console.WriteLine($"  Loop-Ausrichtung {it}: R {f.R:F2} Streuung {f.Spread * 100:F1} %, Mitte-Fehler dx {ex * 100:F0} dy {ey * 100:F0} cm");
                if (Math.Abs(ex) < 0.03 && Math.Abs(ey) < 0.03) break;
                Lines2.LoopDx += (float)ex * 0.9f; Lines2.LoopDy += (float)ey * 0.9f;
            }
        }

        static readonly StringBuilder sb = new StringBuilder();
        static int fails;
        static void Chk(string line, bool ok, string what) { if (!ok) fails++; sb.AppendLine($"  [{(ok ? "ok" : "FEHLER")}] {line}: {what}"); }

        public static int All(World p2)
        {
            sb.AppendLine("Pruefung der Whoop-Linien v2 und v3 (dotnet run -- test)");
            AlignP2(p2);
            var w1 = new World(null, "P1");
            var lines = new List<(string name, World w, Func<Built> mk, int minTricks, double dMin, double dMax)> {
                ("p2_schaukel_v2", p2, () => Lines2.P2V2(p2), 8, 17, 24), ("p1_wasser_v2", w1, () => Lines2.P1V2(w1, p2), 6, 15, 24) };
            foreach (var l in lines)
            {
                sb.AppendLine(l.name);
                Run2.Do(l.w, l.mk()); var r = Run2.Last;
                Chk(l.name, !r.Crashed, "kein Absturz");
                Chk(l.name, r.CollisionOk, $"Kollisionspruefung Props min {r.Prop * 100:F1} cm (>= 8), Kamera min {r.Cam * 100:F1} cm (>= 15)");
                Chk(l.name, r.Evs.Count >= l.minTricks, $"{r.Evs.Count} Elemente (>= {l.minTricks})");
                Chk(l.name, r.Dur >= l.dMin && r.Dur <= l.dMax, $"Dauer {r.Dur:F1} s (Soll {l.dMin:F0}-{l.dMax:F0})");
                Chk(l.name, r.All.MeanV >= 4.5 && r.All.MeanV <= 7.0, $"Tempo Mittel {r.All.MeanV:F1} m/s (Soll 4,5-7)");
                var gaps = r.Evs.OrderBy(e => e.T0).Zip(r.Evs.OrderBy(e => e.T0).Skip(1), (a, b) => b.T0 - a.T0).ToList();
                Chk(l.name, gaps.Count == 0 || gaps.Max() <= 4.5, $"groesster Abstand zwischen Elementen {(gaps.Count == 0 ? 0 : gaps.Max()):F1} s (<= 4,5)");
                foreach (var row in r.Rows) Chk(l.name, row.Pass, $"{row.Name}: Stickrate {row.MaxSlew:F0}/s, Korrekturen {row.Reversals:F0}, Horizont {row.RestoreS:F2} s" + (row.Radius > 0 ? $", Kreis R {row.Radius:F2} m Streuung {row.RadSpread * 100:F1} %" : ""));
            }
            // Version 3: Linien aus dem Baukasten (JSON-Spezifikation + gespeicherte Anpassung)
            sb.AppendLine("Version 3 (Baukasten, lines/*.json)");
            Run2.Quiet = true;
            foreach (var spec in new[] { "p2_schaukel_v3", "p1_wasser_v3" })
            {
                string path = Path.Combine(World.FindRepo(), "tools", "film", "whoop_line", "lines", spec + ".json");
                sb.AppendLine(spec);
                try { Kit.Build(path, p2, false); } catch (Exception e) { Chk(spec, false, "Aufbau fehlgeschlagen: " + e.Message); continue; }
                var r = Run2.Last; double mv = r.All.MeanV;
                Chk(spec, !r.Crashed, "kein Absturz");
                Chk(spec, r.CollisionOk, $"Kollisionspruefung Props min {r.Prop * 100:F1} cm (>= 8), Linse min {r.Cam * 100:F1} cm (>= 15)");
                Chk(spec, r.Cam >= 0.20, $"Linse min {r.Cam * 100:F1} cm (Ziel >= 20)");
                Chk(spec, r.Evs.Count >= 7, $"{r.Evs.Count} Elemente (>= 7)");
                Chk(spec, r.Dur >= 15 && r.Dur <= 21, $"Dauer {r.Dur:F1} s (Soll 15-20, Toleranz bis 21)");
                Chk(spec, mv >= 5.0 && mv <= 7.0, $"Tempo Mittel {mv:F1} m/s (Soll 5-7)");
                var g3 = r.Evs.OrderBy(e => e.T0).Zip(r.Evs.OrderBy(e => e.T0).Skip(1), (a, b) => b.T0 - a.T0).ToList();
                Chk(spec, g3.Count == 0 || g3.Max() <= 4.0, $"groesster Abstand zwischen Elementen {(g3.Count == 0 ? 0 : g3.Max()):F1} s (<= 4,0)");
                foreach (var row in r.Rows) Chk(spec, row.Pass, $"{row.Name}: Stickrate {row.MaxSlew:F0}/s, Korrekturen {row.Reversals:F0}, Horizont {row.RestoreS:F2} s" + (row.Radius > 0 ? $", Kreis R {row.Radius:F2} m Streuung {row.RadSpread * 100:F1} %" : ""));
            }
            Run2.Quiet = false;
            sb.AppendLine(fails == 0 ? "ALLE PRUEFUNGEN BESTANDEN" : $"{fails} PRUEFUNG(EN) FEHLGESCHLAGEN");
            Console.WriteLine(sb.ToString());
            File.WriteAllText(Path.Combine(World.FindRepo(), "tools", "film", "whoop_line", "out", "test_ergebnis.txt"), sb.ToString());
            return fails == 0 ? 0 : 1;
        }
    }
}
