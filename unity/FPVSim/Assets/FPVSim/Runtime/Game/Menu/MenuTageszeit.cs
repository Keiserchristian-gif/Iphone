using System;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>Menueseite "Tageszeit": Sonnenstand Koblenz mit Uhrzeit, Datum und Zeitraffer, Wetterwahl und der Regler "Umgebung" fuer die Soundkulisse.</summary>
    public sealed partial class SettingsMenu
    {
        static readonly string[] ZeitrafferNamen = { "Aus", "1×", "60×", "600×", "3600×" };
        static readonly double[] ZeitrafferWerte = { 0.0, 1.0, 60.0, 600.0, 3600.0 };

        void SecTageszeit()
        {
            var ts = TageszeitSteuerung.Instance;
            Group("Tageszeit");
            Card(() =>
            {
                if (ts == null || ts.Zeit == null)
                {
                    GUILayout.Label("Die Tageszeit ist in dieser Szene nicht verfügbar.", S.HintInline);
                    return;
                }
                Row("Tageszeit steuern", () =>
                {
                    GUILayout.Label("Sonne nach Koblenz; N springt auf Mittag oder Nacht", S.HintInline);
                    GUILayout.FlexibleSpace();
                    bool an = ts.Aktiv;
                    bool neu = Switch(an);
                    if (neu != an) { if (neu) ts.Einschalten(); else ts.Ausschalten(); }
                });
                if (!ts.Aktiv) return;
                Divider();
                var z = ts.Zeit;
                float h = (float)z.stunden;
                string zone = z.Sommerzeit ? "MESZ" : "MEZ";
                float nh = Slider("Uhrzeit", h, 0f, 24f, 1f / 12f, z.UhrzeitText() + " " + zone);
                if (!Mathf.Approximately(nh, h)) ts.SetzeUhrzeit(Mathf.Min(nh, 23.99f));
                int tag = z.datum.DayOfYear;
                int nt = Mathf.RoundToInt(Slider("Datum", tag, 1f, 365f, 1f, z.datum.ToString("dd.MM.")));
                if (nt != tag) ts.SetzeTag(nt);
                int zi = 1;
                for (int i = 0; i < ZeitrafferWerte.Length; i++) if (Math.Abs(ZeitrafferWerte[i] - z.zeitraffer) < 1e-6) zi = i;
                Row("Zeitraffer", () =>
                {
                    int nz = Segmented(zi, ZeitrafferNamen);
                    if (nz != zi) ts.SetzeZeitraffer(ZeitrafferWerte[nz]);
                });
                Divider();
                Sonne.AufUnter(z.datum, out double auf, out _, out double unter);
                GUILayout.BeginHorizontal();
                Chip("Phase", Tageszeit.Name(z.phase));
                Chip("Sonnenhöhe", z.Position.hoehe.ToString("0.0") + "°");
                Chip("Aufgang", Stunde(auf));
                Chip("Untergang", Stunde(unter));
                GUILayout.EndHorizontal();
            });

            Group("Wetter");
            Card(() =>
            {
                if (ts == null || ts.Wetter == null) { GUILayout.Label("Nicht verfügbar.", S.HintInline); return; }
                var art = ts.Wetter.art;
                GUILayout.Label("Das Wetter wirkt heute auf Umgebungsklang und Sonnenstärke; Wolken, Regen und Pfützen im Bild folgen später.", S.HintInline);
                GUILayout.Space(6);
                for (int reihe = 0; reihe < 2; reihe++)
                {
                    GUILayout.BeginHorizontal();
                    for (int i = reihe * 4; i < reihe * 4 + 4; i++)
                    {
                        var a = Wetter.Alle[i];
                        if (GUILayout.Button(Wetter.Name(a), a == art ? S.SegOn : S.SegOff, GUILayout.Height(30), GUILayout.ExpandWidth(true), GUILayout.MinWidth(60)))
                            ts.SetzeWetter(a, false);
                    }
                    GUILayout.EndHorizontal();
                }
                Divider();
                Row("Wetter wechselt selbst", () =>
                {
                    GUILayout.FlexibleSpace();
                    bool au = ts.WetterAutomatik;
                    bool neu = Switch(au);
                    if (neu != au) ts.WetterAutomatik = neu;
                });
                var w = ts.Wetter.jetzt;
                GUILayout.BeginHorizontal();
                Chip("Bewölkung", Mathf.RoundToInt(w.bewoelkung * 100f) + " %");
                Chip("Sicht", w.sichtweiteM >= 1000f ? (w.sichtweiteM / 1000f).ToString("0") + " km" : Mathf.RoundToInt(w.sichtweiteM) + " m");
                Chip("Nässe", Mathf.RoundToInt(w.naesse * 100f) + " %");
                Chip("Wind", w.windMs.ToString("0") + " m/s");
                GUILayout.EndHorizontal();
            });

            Group("Umgebung");
            Card(() =>
            {
                float v = Umgebung.Volume;
                float nv = Slider("Umgebung", v, 0f, 1f, 0.05f, Mathf.RoundToInt(v * 100f) + " %");
                if (!Mathf.Approximately(nv, v)) Umgebung.Volume = nv;
                var u = Umgebung.Instance;
                string zone = u == null ? "Umgebungsklang nicht aktiv" : "Hörumgebung hier: " + ZoneName(u.Zone);
                GUILayout.Label("Wasser, Wind, Blätter, Vögel, Verkehr, Stadt, Glocken, Seilbahn, Regen und Schiffe, räumlich und mit Hall je nach Gasse, Platz oder Ufer. " + zone + ".", S.HintInline);
            });
        }

        static string Stunde(double h)
        {
            if (double.IsNaN(h)) return "–";
            int m = (int)Math.Round(h * 60.0);
            return (m / 60).ToString("00") + ":" + (m % 60).ToString("00");
        }

        static string ZoneName(KlangZone z)
        {
            switch (z)
            {
                case KlangZone.Gasse: return "Gasse";
                case KlangZone.Platz: return "Platz";
                case KlangZone.Wasser: return "am Wasser";
                default: return "Freifeld";
            }
        }
    }
}
