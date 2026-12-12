using System;
using System.IO;
using System.Linq;
using System.Text;

namespace WhoopLine
{
    /// <summary>Messtabelle der Trickbausteine: gleiche Stickskripte bei verschiedenen Einstiegsbedingungen (Tempo, Hoehe) im Labor.</summary>
    public static class Bank
    {
        public static void Run(World lab)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Trickbausteine (Stickskripte aus der Suche, Version 3), gemessen im Kernlabor (gerader Einflug, kein Hindernis)");
            sb.AppendLine("Spalten: Einstieg v (m/s) / Hoehe (m) | Dauer Fenster | Drehung netto | Hoehenverlust am Ende (dH) | tiefster Einbruch | noetige Einstiegshoehe (Einbruch + 0,3 m) | Ausgangs-v | Kipp am Ende | Urteil");
            sb.AppendLine("Gesuchte Auslegung (Sollwerte): Rolle/Flips/Gier v 7 m/s, h 1,3 m; Powerloop v 5,6 m/s, h 1,2 m, R 1,8 m; Split-S v 6,5 m/s, h 3,6 m.\n");
            foreach (var kv in Kit.Bank)
            {
                var d = kv.Value; sb.AppendLine($"== {d.Name} ({kv.Key}) ==");
                var hs = new[] { d.H };
                var vs = kv.Key == "loop" ? new[] { 4.5f, 5.0f, 5.6f, 6.0f } : new[] { 5.0f, 6.0f, 7.0f, 8.0f };
                if (kv.Key is "frontroll" or "backroll") vs = new[] { 6.0f, 7.0f, 8.0f };
                foreach (var v in vs) foreach (var h in hs)
                {
                    var r = TrickLab.Run(lab, v, h, () => d.Make(d.P), d.Win(d.P), kv.Key == "loop" ? 1.2f : 1.0f, kv.Key == "loop", 0);
                    string ang = kv.Key switch { "roll" => $"Roll {r.NetRoll:F0}", "front" or "back" => $"Nick {r.NetPitch:F0}", "yaw" => $"Gier {r.NetYaw:F0}", "split" => $"Rueckenlage {r.MaxTilt:F0}", "frontroll" or "backroll" => $"R{r.NetRoll:F0}/N{r.NetPitch:F0}", _ => $"Nick {r.NetPitch:F0}" };
                    string extra = ""; if (kv.Key == "loop") { var f = TrickLab.FitLoop(TrickLab.LastSim, TrickLab.LastKs, TrickLab.LastSim.Log.Count - 1); extra = $" | R {f.R:F2} m Streuung {f.Spread * 100:F0} %"; }
                    bool ok = !r.Crash && r.TiltExit < 60 && (kv.Key == "split" ? r.MaxTilt > 165 : kv.Key is "frontroll" or "backroll" ? Math.Abs(r.NetRoll) is > 335 and < 385 && Math.Abs(r.NetPitch) is > 335 and < 385 : kv.Key == "loop" ? Math.Abs(r.NetPitch) > 340 : Math.Abs(kv.Key == "roll" ? r.NetRoll : kv.Key == "yaw" ? r.NetYaw : r.NetPitch) is > 340 and < 380);
                    sb.AppendLine($"  v {v:F1} / h {h:F1} | Fenster {d.Win(d.P):F2} s | {ang,-16} | dH {r.Dh,5:F2} m | Einbruch {r.Sag,4:F2} m | h noetig {r.Sag + 0.3,4:F2} m | v aus {r.VExit,4:F1} | Kipp {r.TiltExit,3:F0}{extra} | {(r.Crash ? "Boden" : ok ? "ok" : "unbrauchbar")}");
                }
            }
            sb.AppendLine("\nWegbausteine (ohne Stickskript, vom Pilotenmodell geflogen, siehe README): dive, postturn, gate, stall.\nHinweis: Die Hoehe wirkt im Labor (ebener Boden) nicht auf Einbruch oder Verlust; die noetige Einstiegshoehe ist Einbruch plus 0,3 m Sicherheitsabstand fuer die Linse plus Gelaendeprofil.\nKombos (Frontflip/Backflip gefolgt von Rolle) sind in einem Stickskript hintereinander gesetzt, Abstand 1,2 s bzw. 0,95 s zwischen den Startzeitpunkten (aus der Suche, siehe Befehl kombo).");
            File.WriteAllText(Path.Combine(World.FindRepo(), "tools", "film", "whoop_line", "out", "trickbank.txt"), sb.ToString());
            Console.WriteLine(sb.ToString());
        }
    }
}
