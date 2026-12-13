using System;

namespace FPVSim.Core
{
    public enum WetterArt { Sonnig, LeichtBewoelkt, StarkBewoelkt, Nebel, LeichterRegen, StarkerRegen, Wind, Schnee }

    /// <summary>Messgroessen des Wetters als reine Daten. Die Darstellung (Wolken, Regen, Pfuetzen, Baumwind) liest sie spaeter.</summary>
    public struct WetterParameter
    {
        public float bewoelkung;        // 0 wolkenlos bis 1 geschlossene Decke
        public float sichtweiteM;       // Meteorologische Sicht in Metern
        public float naesse;            // Benetzung der Oberflaechen 0 trocken bis 1 klatschnass (Asphalt dunkler und spiegelnd)
        public float pfuetzenAnteil;    // Anteil der Flaeche, die als Pfuetze steht (0 bis 1, an tiefen Stellen zuerst)
        public float windMs;            // mittlerer Wind in m/s
        public float windRichtung;      // Grad, aus der der Wind kommt (0 = Nord, 90 = Ost)
        public float boeigkeit;         // 0 gleichmaessig bis 1 stark boeig
        public float niederschlag;      // Regen- oder Schneestaerke 0 bis 1
        public float schneeAuflage;     // 0 bis 1 Schneedecke
        public float schneeAnteil;      // 0 = Niederschlag faellt als Regen, 1 = als Schnee

        public float RegenIntensitaet => niederschlag * (1f - schneeAnteil);
        public float SchneeIntensitaet => niederschlag * schneeAnteil;
        /// <summary>Wind in Beaufort (0 bis 12) aus m/s.</summary>
        public float Beaufort => (float)Math.Pow(windMs / 0.836, 2.0 / 3.0);
        public bool Trocken => naesse < 0.05f && niederschlag < 0.01f;
    }

    public static class Wetter
    {
        public static string Name(WetterArt a)
        {
            switch (a)
            {
                case WetterArt.Sonnig: return "Sonnig";
                case WetterArt.LeichtBewoelkt: return "Leicht bewölkt";
                case WetterArt.StarkBewoelkt: return "Stark bewölkt";
                case WetterArt.Nebel: return "Nebel";
                case WetterArt.LeichterRegen: return "Leichter Regen";
                case WetterArt.StarkerRegen: return "Starker Regen";
                case WetterArt.Wind: return "Wind";
                default: return "Schnee";
            }
        }

        public static readonly WetterArt[] Alle =
        {
            WetterArt.Sonnig, WetterArt.LeichtBewoelkt, WetterArt.StarkBewoelkt, WetterArt.Nebel,
            WetterArt.LeichterRegen, WetterArt.StarkerRegen, WetterArt.Wind, WetterArt.Schnee,
        };

        /// <summary>Zielwerte eines Wetters im Gleichgewicht (nach langer Zeit). Naesse, Pfuetzen und Schnee laufen in <see cref="WetterZustand"/> mit Verzoegerung hinterher.</summary>
        public static WetterParameter Ziel(WetterArt a, float windRichtung = 250f)
        {
            var w = new WetterParameter { windRichtung = windRichtung, sichtweiteM = 25000f, windMs = 2f, boeigkeit = 0.15f };
            switch (a)
            {
                case WetterArt.Sonnig: w.bewoelkung = 0.05f; break;
                case WetterArt.LeichtBewoelkt: w.bewoelkung = 0.38f; w.sichtweiteM = 20000f; w.windMs = 3.5f; w.boeigkeit = 0.25f; break;
                case WetterArt.StarkBewoelkt: w.bewoelkung = 0.92f; w.sichtweiteM = 12000f; w.windMs = 4.5f; w.boeigkeit = 0.3f; break;
                case WetterArt.Nebel: w.bewoelkung = 1f; w.sichtweiteM = 120f; w.naesse = 0.2f; w.windMs = 0.6f; w.boeigkeit = 0f; break;
                case WetterArt.LeichterRegen: w.bewoelkung = 0.88f; w.sichtweiteM = 5000f; w.niederschlag = 0.3f; w.naesse = 0.8f; w.pfuetzenAnteil = 0.12f; w.windMs = 4f; w.boeigkeit = 0.3f; break;
                case WetterArt.StarkerRegen: w.bewoelkung = 1f; w.sichtweiteM = 1200f; w.niederschlag = 1f; w.naesse = 1f; w.pfuetzenAnteil = 0.6f; w.windMs = 8f; w.boeigkeit = 0.6f; break;
                case WetterArt.Wind: w.bewoelkung = 0.45f; w.sichtweiteM = 20000f; w.windMs = 14f; w.boeigkeit = 0.9f; break;
                default: w.bewoelkung = 0.95f; w.sichtweiteM = 700f; w.niederschlag = 0.5f; w.schneeAnteil = 1f; w.naesse = 0.25f; w.schneeAuflage = 0.85f; w.windMs = 3f; w.boeigkeit = 0.2f; break;
            }
            return w;
        }

        /// <summary>Aufeinander abgestimmte Zwischenwerte, wenn die Zeit der Aenderung bekannt ist (t von 0 bis 1).</summary>
        public static WetterParameter Mischen(WetterParameter a, WetterParameter b, float t)
        {
            t = Tageszeit.Glatt(t);
            float L(float x, float y) => x + (y - x) * t;
            // Sichtweite spannt viele Groessenordnungen: im Logarithmus mischen, dann wirken Nebel und Dunst gleichmaessig.
            float sicht = (float)Math.Exp(Math.Log(Math.Max(20f, a.sichtweiteM)) * (1 - t) + Math.Log(Math.Max(20f, b.sichtweiteM)) * t);
            return new WetterParameter
            {
                bewoelkung = L(a.bewoelkung, b.bewoelkung), sichtweiteM = sicht, naesse = L(a.naesse, b.naesse), pfuetzenAnteil = L(a.pfuetzenAnteil, b.pfuetzenAnteil),
                windMs = L(a.windMs, b.windMs), windRichtung = WinkelMischen(a.windRichtung, b.windRichtung, t), boeigkeit = L(a.boeigkeit, b.boeigkeit),
                niederschlag = L(a.niederschlag, b.niederschlag), schneeAuflage = L(a.schneeAuflage, b.schneeAuflage), schneeAnteil = L(a.schneeAnteil, b.schneeAnteil),
            };
        }

        /// <summary>Winkel auf dem kuerzesten Weg mischen (350 nach 10 geht ueber 0).</summary>
        public static float WinkelMischen(float a, float b, float t)
        {
            float d = ((b - a) % 360f + 540f) % 360f - 180f;
            return ((a + d * t) % 360f + 360f) % 360f;
        }
    }

    /// <summary>Das aktuelle Wetter mit weichen Uebergaengen. Bewoelkung, Sicht, Wind und Niederschlag gleiten ueber die Uebergangszeit zum Ziel;
    /// Naesse, Pfuetzen und Schneedecke sind Speicher: sie fuellen sich im Regen schnell und trocknen langsam (Wind und Sonne beschleunigen), wie in Wirklichkeit.</summary>
    public sealed class WetterZustand
    {
        public WetterArt art { get; private set; }
        public WetterParameter jetzt;
        WetterParameter start, ziel;
        float fortschritt = 1f;
        /// <summary>Dauer des Uebergangs in Sekunden (Spielzeit der Wetteruhr, siehe <see cref="Fortschritt"/>).</summary>
        public float uebergangSekunden = 90f;
        public double zeit;     // Sekunden seit Start, fuer die Boeen

        // Zeitkonstanten (Sekunden)
        public const float NaesseSteigt = 120f, NaesseTrocknet = 1500f, PfuetzeSteigt = 400f, PfuetzeTrocknet = 2400f, SchneeSchmilzt = 3000f, SchneeFaellt = 600f;

        public WetterZustand(WetterArt a = WetterArt.Sonnig, float windRichtung = 250f) { Sofort(a, windRichtung); }

        public bool Uebergang => fortschritt < 1f;
        public WetterArt Ziel => art;
        public float UebergangFortschritt => fortschritt;

        /// <summary>Wetter ohne Uebergang setzen, auch Naesse und Pfuetzen springen auf das Gleichgewicht (Auswahl im Menue, Tests).</summary>
        public void Sofort(WetterArt a, float windRichtung = 250f)
        {
            art = a; ziel = Wetter.Ziel(a, windRichtung); jetzt = ziel; start = ziel; fortschritt = 1f;
        }

        /// <summary>Weich zu einem anderen Wetter wechseln.</summary>
        public void Wechsle(WetterArt a, float sekunden = -1f, float windRichtung = -1f)
        {
            if (sekunden >= 0f) uebergangSekunden = sekunden;
            var neu = Wetter.Ziel(a, windRichtung >= 0f ? windRichtung : jetzt.windRichtung);
            art = a; start = jetzt; ziel = neu; fortschritt = uebergangSekunden <= 0.01f ? 1f : 0f;
            if (fortschritt >= 1f) { float n = jetzt.naesse, p = jetzt.pfuetzenAnteil, s = jetzt.schneeAuflage; jetzt = ziel; jetzt.naesse = n; jetzt.pfuetzenAnteil = p; jetzt.schneeAuflage = s; }
        }

        public void Fortschritt(float dt)
        {
            if (dt <= 0f) return;
            zeit += dt;
            float n = jetzt.naesse, p = jetzt.pfuetzenAnteil, sa = jetzt.schneeAuflage;
            if (fortschritt < 1f)
            {
                fortschritt = fortschritt + dt / Math.Max(1f, uebergangSekunden);
                if (fortschritt > 0.99995f) fortschritt = 1f;
                jetzt = Wetter.Mischen(start, ziel, fortschritt);
            }
            else jetzt = Wetter.Mischen(ziel, ziel, 1f);
            // Speicher: nass, Pfuetzen, Schnee
            float regen = jetzt.RegenIntensitaet, schnee = jetzt.SchneeIntensitaet;
            float trocknen = 1f + 0.8f * Math.Min(1f, jetzt.windMs / 10f) + 0.8f * (1f - jetzt.bewoelkung);
            float nassZiel = Math.Max(ziel.naesse * (fortschritt >= 1f ? 1f : 0f), Math.Min(1f, regen * 2.2f + schnee * 0.5f + (jetzt.sichtweiteM < 300f ? 0.2f : 0f)));
            if (regen + schnee * 0.3f > 0.02f) n += (Math.Max(nassZiel, n) - n) * (1f - (float)Math.Exp(-dt * (0.4f + regen) / NaesseSteigt));
            else n -= n * (1f - (float)Math.Exp(-dt * trocknen / NaesseTrocknet));
            if (jetzt.sichtweiteM < 300f && n < 0.2f) n += (0.2f - n) * (1f - (float)Math.Exp(-dt / 300f));   // Nebel macht feucht
            float pfuetzeZiel = ziel.pfuetzenAnteil;
            if (regen > 0.05f && n > 0.6f) p += (Math.Max(pfuetzeZiel, p) - p) * (1f - (float)Math.Exp(-dt * regen / PfuetzeSteigt));
            else p -= p * (1f - (float)Math.Exp(-dt * trocknen / PfuetzeTrocknet));
            if (schnee > 0.05f) sa += (Math.Max(ziel.schneeAuflage, sa) - sa) * (1f - (float)Math.Exp(-dt * schnee / SchneeFaellt));
            else sa -= sa * (1f - (float)Math.Exp(-dt * trocknen / SchneeSchmilzt));
            jetzt.naesse = Tageszeit.Sat(n); jetzt.pfuetzenAnteil = Tageszeit.Sat(p); jetzt.schneeAuflage = Tageszeit.Sat(sa);
        }

        /// <summary>Augenblickswind in m/s mit Boeen (Summe unabhaengiger Sinuswellen, ohne Zufallszahlen: gleiche Zeit gleicher Wind).</summary>
        public float Boe(double t) => Boe(jetzt, t);

        public static float Boe(WetterParameter w, double t)
        {
            double g = 0.5 * Math.Sin(t * 0.37) + 0.3 * Math.Sin(t * 0.91 + 1.3) + 0.2 * Math.Sin(t * 2.3 + 4.1);
            double faktor = 1.0 + w.boeigkeit * 0.55 * g + w.boeigkeit * 0.35 * Math.Max(0.0, Math.Sin(t * 0.083 + 2.0));
            return (float)Math.Max(0.0, w.windMs * faktor);
        }

        /// <summary>Wirkung der Naesse auf Materialien: dunklerer Boden (Albedo-Faktor), mehr Glanz (Glaette, 0 bis 1) und Pfuetzenspiegelung.</summary>
        public static void Oberflaeche(WetterParameter w, out float albedoFaktor, out float glaette, out float pfuetzenSpiegelung)
        {
            albedoFaktor = 1f - 0.45f * w.naesse;       // nasser Asphalt etwa halb so hell
            glaette = Tageszeit.Sat(0.12f + 0.78f * w.naesse);
            pfuetzenSpiegelung = Tageszeit.Sat(w.pfuetzenAnteil * 2f) * 0.95f;
        }
    }

    /// <summary>Waehlt von Zeit zu Zeit ein neues Wetter nach plausiblen Uebergaengen (Zufall mit festem Startwert). Optional, die Wetterwahl im Menue hat Vorrang.</summary>
    public sealed class WetterAutomatik
    {
        readonly Random rng;
        public double naechsterWechsel;      // Sekunden der Wetteruhr
        public float mittlereDauerMin = 25f;

        // Zeilen: von, Spalten: nach (Reihenfolge wie WetterArt). Nebel nur aus ruhiger Lage, Schnee nur im Winter (Aufrufer sperrt ihn sonst).
        static readonly float[][] Uebergaenge =
        {
            //        sonnig leicht stark  nebel lRegen sRegen wind  schnee
            new[] { 0.00f, 0.50f, 0.10f, 0.15f, 0.00f, 0.00f, 0.25f, 0.00f },
            new[] { 0.35f, 0.00f, 0.30f, 0.05f, 0.10f, 0.00f, 0.20f, 0.00f },
            new[] { 0.05f, 0.25f, 0.00f, 0.10f, 0.35f, 0.10f, 0.15f, 0.12f },
            new[] { 0.40f, 0.30f, 0.25f, 0.00f, 0.05f, 0.00f, 0.00f, 0.00f },
            new[] { 0.05f, 0.25f, 0.40f, 0.00f, 0.00f, 0.25f, 0.05f, 0.10f },
            new[] { 0.00f, 0.10f, 0.45f, 0.00f, 0.45f, 0.00f, 0.00f, 0.00f },
            new[] { 0.30f, 0.35f, 0.25f, 0.00f, 0.05f, 0.05f, 0.00f, 0.00f },
            new[] { 0.00f, 0.10f, 0.60f, 0.10f, 0.30f, 0.00f, 0.00f, 0.00f },
        };

        public WetterAutomatik(int seed) { rng = new Random(seed); naechsterWechsel = 0; Planen(0); }

        void Planen(double jetzt) { naechsterWechsel = jetzt + mittlereDauerMin * 60.0 * (0.5 + rng.NextDouble()); }

        /// <summary>Gibt ein neues Wetter zurueck, wenn es Zeit ist, sonst null.</summary>
        public WetterArt? Pruefe(double wetterZeit, WetterArt aktuell, bool winter)
        {
            if (wetterZeit < naechsterWechsel) return null;
            Planen(wetterZeit);
            var zeile = Uebergaenge[(int)aktuell];
            double summe = 0;
            for (int i = 0; i < zeile.Length; i++) summe += (i == (int)WetterArt.Schnee && !winter) ? 0 : zeile[i];
            if (summe <= 0) return WetterArt.Sonnig;
            double x = rng.NextDouble() * summe, acc = 0;
            for (int i = 0; i < zeile.Length; i++)
            {
                float w = (i == (int)WetterArt.Schnee && !winter) ? 0 : zeile[i];
                acc += w;
                if (x < acc && w > 0) return (WetterArt)i;
            }
            return WetterArt.Sonnig;
        }
    }
}
