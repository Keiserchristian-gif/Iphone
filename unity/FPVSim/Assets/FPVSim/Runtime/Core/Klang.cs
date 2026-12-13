using System;
using System.Collections.Generic;

namespace FPVSim.Core
{
    public enum KlangSchicht { Rhein, Mosel, Wind, Blaetter, Voegel, Verkehr, Stadt, Glocken, Seilbahn, RegenLeicht, RegenStark, Schiff }

    /// <summary>Akustische Umgebung des Zuhoerers: enge Gasse, offener Platz, am Wasser oder freies Gelaende (Strasse, Park, Ufer).</summary>
    public enum KlangZone { Freifeld, Gasse, Platz, Wasser }

    /// <summary>Eingaben der Mischung: Sonne, Uhrzeit, Wetter, Ort.</summary>
    public struct KlangEingabe
    {
        public float sonnenHoehe;
        public bool steigend;
        public double stunden;
        public int monat;
        public WetterParameter wetter;
        public float windJetzt;          // Wind mit Boen in m/s
        public KlangZone zone;
        public float baumdichte;         // 0 bis 1, Baeume in der Naehe (Parks, Rheinanlagen); 0 = keine Angabe, dann 0,5
    }

    /// <summary>Lautstaerken (linear 0 bis 1) je Schicht und die Wiederholrate der Voegel (Rufe je Minute).</summary>
    public struct KlangMix
    {
        public float rhein, mosel, wind, blaetter, verkehr, stadt, seilbahn, regenLeicht, regenStark;
        public float vogelRufeProMinute;
        public float vogelLautstaerke;
        public float schiffRatePerMinute;
        public float daempfung;          // allgemeine Daempfung durch Schnee/Nebel (1 = keine)
    }

    /// <summary>Regeln der Soundkulisse als reine Funktionen: was zu welcher Tageszeit, bei welchem Wetter und in welcher Umgebung zu hoeren ist.</summary>
    public static class Klang
    {
        public static string Name(KlangSchicht s)
        {
            switch (s)
            {
                case KlangSchicht.Rhein: return "Rhein"; case KlangSchicht.Mosel: return "Mosel"; case KlangSchicht.Wind: return "Wind";
                case KlangSchicht.Blaetter: return "Blätter"; case KlangSchicht.Voegel: return "Vögel"; case KlangSchicht.Verkehr: return "Verkehr";
                case KlangSchicht.Stadt: return "Stadt"; case KlangSchicht.Glocken: return "Glocken"; case KlangSchicht.Seilbahn: return "Seilbahn";
                case KlangSchicht.RegenLeicht: return "Regen leicht"; case KlangSchicht.RegenStark: return "Regen stark"; default: return "Schiff";
            }
        }

        static float Sat(float x) => Tageszeit.Sat(x);

        /// <summary>Verkehrsdichte nach Uhrzeit: Nachts fast ruhig, Spitzen morgens um 8 und abends um 17 Uhr.</summary>
        public static float VerkehrsPlan(double stunden)
        {
            double h = ((stunden % 24.0) + 24.0) % 24.0;
            double[] t = { 0, 3.0, 5.0, 6.5, 8.0, 9.5, 12.0, 14.0, 16.0, 17.5, 19.0, 21.0, 23.0, 24.0 };
            double[] v = { 0.18, 0.10, 0.12, 0.50, 0.95, 0.65, 0.72, 0.68, 0.85, 1.00, 0.70, 0.45, 0.28, 0.18 };
            for (int i = 1; i < t.Length; i++)
                if (h <= t[i]) { double u = (h - t[i - 1]) / (t[i] - t[i - 1]); u = u * u * (3 - 2 * u); return (float)(v[i - 1] + (v[i] - v[i - 1]) * u); }
            return 0.18f;
        }

        /// <summary>Stimmengewirr der Stadt (ohne Sprache) nach Uhrzeit: Mittag und Abend am dichtesten, nachts fast nichts.</summary>
        public static float StadtPlan(double stunden)
        {
            double h = ((stunden % 24.0) + 24.0) % 24.0;
            double[] t = { 0, 2.0, 5.0, 8.0, 10.0, 12.5, 15.0, 18.0, 20.5, 22.5, 24.0 };
            double[] v = { 0.10, 0.04, 0.03, 0.30, 0.65, 0.95, 0.80, 0.90, 0.85, 0.35, 0.10 };
            for (int i = 1; i < t.Length; i++)
                if (h <= t[i]) { double u = (h - t[i - 1]) / (t[i] - t[i - 1]); u = u * u * (3 - 2 * u); return (float)(v[i - 1] + (v[i] - v[i - 1]) * u); }
            return 0.1f;
        }

        /// <summary>Vogelrufe je Minute (Poisson-Rate): Morgenchor um den Sonnenaufgang, ruhiger Tag, Abendgesang, Stille in der Nacht, weniger im Winter und bei Regen/Sturm.</summary>
        public static float VogelRate(float sonnenHoehe, bool steigend, WetterParameter w, int monat)
        {
            float tag = Tageszeit.GlattZwischen(-7f, -1f, sonnenHoehe);          // Aktivitaet beginnt in der buergerlichen Daemmerung
            if (tag <= 0f) return 0f;
            float chor = steigend ? Tageszeit.GlattZwischen(-6f, 0f, sonnenHoehe) * (1f - Tageszeit.GlattZwischen(8f, 30f, sonnenHoehe)) : 0f;
            float abend = !steigend ? Tageszeit.GlattZwischen(25f, 3f, sonnenHoehe) * 0.5f : 0f;
            float rate = 3.5f + 14f * chor + 5f * abend;
            bool winter = monat == 11 || monat == 12 || monat == 1 || monat == 2;
            bool fruehling = monat >= 3 && monat <= 6;
            rate *= winter ? 0.3f : (fruehling ? 1.15f : 0.8f);
            rate *= Sat(1f - 1.3f * w.RegenIntensitaet - 0.7f * w.SchneeIntensitaet);
            rate *= 1f - Tageszeit.GlattZwischen(8f, 16f, w.windMs) * 0.85f;
            rate *= 1f - 0.4f * Tageszeit.GlattZwischen(0f, 1f, w.bewoelkung * w.bewoelkung);
            return rate * tag;
        }

        public static KlangMix Berechne(KlangEingabe e)
        {
            var w = e.wetter;
            var m = new KlangMix();
            float regen = w.RegenIntensitaet, schnee = w.SchneeIntensitaet;
            float baum = e.baumdichte > 0f ? e.baumdichte : 0.5f;
            float windFak = Tageszeit.GlattZwischen(0.5f, 14f, e.windJetzt);
            m.daempfung = 1f - 0.35f * w.schneeAuflage - 0.15f * Sat((1000f - w.sichtweiteM) / 1000f);

            m.rhein = 0.85f + 0.15f * windFak + 0.1f * regen; m.mosel = 0.7f + 0.15f * windFak + 0.1f * regen;
            m.wind = windFak;
            m.blaetter = windFak * (0.25f + 0.75f * baum) * (1f - schnee * 0.7f) * (e.monat >= 11 || e.monat <= 2 ? 0.55f : 1f);
            m.verkehr = VerkehrsPlan(e.stunden) * (1f + 0.45f * w.naesse) * (1f - 0.3f * w.schneeAuflage);
            m.stadt = StadtPlan(e.stunden) * (1f - 0.6f * regen) * (1f - 0.7f * schnee) * (1f - 0.3f * windFak);
            m.seilbahn = windFak > 0.92f ? 0.3f : 1f;
            m.regenLeicht = Sat(regen * 3f) * (1f - Tageszeit.GlattZwischen(0.45f, 0.8f, regen));
            m.regenStark = Tageszeit.GlattZwischen(0.3f, 0.9f, regen);
            m.vogelRufeProMinute = VogelRate(e.sonnenHoehe, e.steigend, w, e.monat);
            m.vogelLautstaerke = Sat(0.6f + 0.4f * baum);
            m.schiffRatePerMinute = e.sonnenHoehe > -12f ? 0.25f : 0.08f;      // Schifffahrt laeuft rund um die Uhr, nachts seltener

            // Wirkung der Umgebung
            switch (e.zone)
            {
                case KlangZone.Gasse:
                    m.wind *= 0.35f; m.blaetter *= 0.4f; m.rhein *= 0.45f; m.mosel *= 0.45f; m.verkehr *= 0.65f; m.stadt *= 1.15f; m.vogelLautstaerke *= 0.7f; break;
                case KlangZone.Platz:
                    m.rhein *= 0.7f; m.mosel *= 0.7f; m.stadt *= 1.0f; m.verkehr *= 0.8f; break;
                case KlangZone.Wasser:
                    m.stadt *= 0.35f; m.verkehr *= 0.75f; m.wind *= 1.1f; m.rhein *= 1.05f; break;
                default: break;
            }
            m.rhein = Sat(m.rhein); m.mosel = Sat(m.mosel); m.wind = Sat(m.wind); m.stadt = Sat(m.stadt);
            m.verkehr = Sat(m.verkehr); m.blaetter = Sat(m.blaetter);
            return m;
        }

        // ---- Umgebungsakustik ----

        public struct Hall
        {
            public string preset;       // Name aus Unitys AudioReverbPreset
            public float mix;           // Anteil Hall an der Quelle (Unity reverbZoneMix 0 bis 1,1)
            public float level;         // nicht verwendet fuer Presets, fuer eigene Werte
            public float minDistanz, maxDistanz;   // Radien der Hallzone in Metern (innen voll, aussen aus)
        }

        public static Hall HallFuer(KlangZone z)
        {
            switch (z)
            {
                case KlangZone.Gasse: return new Hall { preset = "Alley", mix = 1.0f, minDistanz = 35f, maxDistanz = 70f };
                case KlangZone.Platz: return new Hall { preset = "City", mix = 0.8f, minDistanz = 30f, maxDistanz = 55f };
                case KlangZone.Wasser: return new Hall { preset = "Mountains", mix = 0.55f, minDistanz = 60f, maxDistanz = 110f };   // Echo von den Felsen unter der Festung
                default: return new Hall { preset = "Plain", mix = 0.25f, minDistanz = 40f, maxDistanz = 80f };
            }
        }

        /// <summary>Zone aus dem freien Raum um den Zuhoerer (mittlere freie Weite waagerecht in Metern, aus Strahlen) und dem Abstand zum Wasser.</summary>
        public static KlangZone ZoneAus(float freieWeite, float wasserAbstand)
        {
            if (wasserAbstand < 28f) return KlangZone.Wasser;
            if (freieWeite < 13f) return KlangZone.Gasse;
            if (freieWeite > 34f) return KlangZone.Platz;
            return KlangZone.Freifeld;
        }

        /// <summary>Wie weit die Seiten der Strecke noch Platz bieten: schmal bleibt schmal. Eine Zahl aus mehreren Strahlenlaengen (Meter, 0 = nichts getroffen = frei, dann maxWeite).</summary>
        public static float MittlereFreiheit(IList<float> strahlen, float maxWeite)
        {
            if (strahlen == null || strahlen.Count == 0) return maxWeite;
            double s = 0;
            for (int i = 0; i < strahlen.Count; i++) s += strahlen[i] <= 0f ? maxWeite : Math.Min(maxWeite, strahlen[i]);
            return (float)(s / strahlen.Count);
        }

        // ---- Geometrie fuer bewegte Quellen ----

        /// <summary>Naechster Punkt auf einem Linienzug (x, z, x, z, ...) zum Ort (px, pz); gibt den Abstand zurueck.</summary>
        public static float NaechsterAufLinie(float[] linie, float px, float pz, out float qx, out float qz)
        {
            qx = px; qz = pz;
            if (linie == null || linie.Length < 2) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            if (linie.Length == 2) { qx = linie[0]; qz = linie[1]; return Dist(px, pz, qx, qz); }
            for (int i = 0; i + 3 < linie.Length; i += 2)
            {
                float ax = linie[i], az = linie[i + 1], bx = linie[i + 2], bz = linie[i + 3];
                float dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz;
                float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((px - ax) * dx + (pz - az) * dz) / l2));
                float cx = ax + dx * t, cz = az + dz * t, d = Dist(px, pz, cx, cz);
                if (d < best) { best = d; qx = cx; qz = cz; }
            }
            return best;
        }

        /// <summary>Naechster Punkt einer Punktwolke (x, z, x, z, ...).</summary>
        public static float NaechsterPunkt(float[] punkte, float px, float pz, out float qx, out float qz)
        {
            qx = px; qz = pz; float best = float.PositiveInfinity;
            if (punkte == null) return best;
            for (int i = 0; i + 1 < punkte.Length; i += 2)
            {
                float d = Dist(px, pz, punkte[i], punkte[i + 1]);
                if (d < best) { best = d; qx = punkte[i]; qz = punkte[i + 1]; }
            }
            return best;
        }

        static float Dist(float ax, float az, float bx, float bz) { float dx = ax - bx, dz = az - bz; return (float)Math.Sqrt(dx * dx + dz * dz); }
    }

    public struct GlockenOrt
    {
        public string name; public float x, z; public float tonHz; public float versatz;     // Sekunden Verzoegerung gegenueber dem vollen Schlag
        public int klangIndex;                                                              // Nummer der synthetisierten Glocke (Datei glocke_<n>)
    }

    public struct Platz { public string name; public float x, z, radius; }

    /// <summary>Feste Orte der Soundkulisse (Lagen aus data/citydata und den Fotoansichten der Aufnahmetour).</summary>
    public static class KlangOrte
    {
        // Positionen der Kirchen aus data/citydata/buildings.json (Gebaeudeschwerpunkte), Tonhoehen frei gewaehlt (nicht gemessen).
        public static readonly GlockenOrt[] Kirchen =
        {
            new GlockenOrt { name = "Liebfrauenkirche", x = -742f, z = -416f, tonHz = 196f, versatz = 0.0f, klangIndex = 0 },
            new GlockenOrt { name = "Florinskirche", x = -638f, z = -280f, tonHz = 233f, versatz = 2.1f, klangIndex = 1 },
            new GlockenOrt { name = "Basilika St. Kastor", x = -152f, z = -263f, tonHz = 175f, versatz = 4.3f, klangIndex = 2 },
            new GlockenOrt { name = "Jesuitenkirche", x = -548f, z = -476f, tonHz = 262f, versatz = 6.2f, klangIndex = 3 },
            new GlockenOrt { name = "Herz-Jesu-Kirche", x = -1109f, z = -851f, tonHz = 220f, versatz = 8.0f, klangIndex = 1 },
            new GlockenOrt { name = "Festungskirche Ehrenbreitstein", x = 547f, z = -80f, tonHz = 247f, versatz = 9.7f, klangIndex = 3 },
        };

        /// <summary>Schlagton der vier synthetisierten Glocken (glocke_0 bis glocke_3, tools/umgebungsklang/synth.py, BELL_HZ). Tonhoehe je Kirche = tonHz / Grund.</summary>
        public static readonly float[] GlockenGrundHz = { 196f, 233f, 175f, 262f };
        /// <summary>Halbe Breite der Fluesse (aus der Wassermaske, grob), damit der Abstand zum Ufer statt zur Flussmitte zaehlt.</summary>
        public const float RheinHalbBreite = 130f, MoselHalbBreite = 55f;

        public static readonly Platz[] Plaetze =
        {
            new Platz { name = "Deutsches Eck", x = 0f, z = 20f, radius = 70f },
            new Platz { name = "Florinsmarkt", x = -592f, z = -312f, radius = 36f },
            new Platz { name = "Jesuitenplatz", x = -565f, z = -468f, radius = 36f },
            new Platz { name = "Görresplatz", x = -446f, z = -525f, radius = 40f },
            new Platz { name = "Zentralplatz", x = -697f, z = -680f, radius = 55f },
            new Platz { name = "Münzplatz", x = -832f, z = -337f, radius = 35f },
            new Platz { name = "Am Plan", x = -790f, z = -460f, radius = 40f },
            new Platz { name = "Kastorhof", x = -152f, z = -263f, radius = 45f },
        };
    }

    /// <summary>Stundenschlag der Kirchen: volle Stunde N Schlaege (12-Stunden-Zaehlung, 0 Uhr = 12), halbe Stunde ein Schlag.</summary>
    public static class Glocken
    {
        public const float Abstand = 3.0f;      // Sekunden zwischen zwei Schlaegen einer Glocke

        /// <summary>Schlaege, die beim Weiterlaufen der Uhr von <paramref name="alt"/> nach <paramref name="neu"/> (Stunden 0 bis 24, bei Mitternacht mit Umbruch) auszuloesen sind.
        /// 0 = nichts. Wer die Uhr um mehr als <paramref name="maxSprung"/> Stunden verstellt hat, bekommt keinen Schlag (Sprung im Menue).</summary>
        public static int Schlaege(double alt, double neu, double maxSprung = 0.05)
        {
            double d = neu - alt;
            if (d < -12.0) d += 24.0;            // Mitternacht
            if (d <= 0.0 || d > maxSprung) return 0;
            double a = alt, b = alt + d;
            for (int k = (int)Math.Floor(a * 2.0) + 1; k <= (int)Math.Floor(b * 2.0); k++)
            {
                if (k * 0.5 <= a) continue;
                if (k % 2 == 0)
                {
                    int stunde = (k / 2) % 24;
                    int n = stunde % 12; if (n == 0) n = 12;
                    return n;
                }
                return 1;
            }
            return 0;
        }

        /// <summary>Gesamtdauer des Laeutens in Sekunden.</summary>
        public static float Dauer(int schlaege, float versatz) => versatz + schlaege * Abstand + 4f;
    }

    /// <summary>Zufaellige Vogelrufe ohne Wiederholungsmuster: Wartezeit exponentiell (Poisson), Art nach Tageszeit, Entfernung und Richtung zufaellig.</summary>
    public enum VogelArt { Amsel, Meise, Rotkehlchen, Taube, Kraehe, Moewe, Spatz, Zilpzalp }

    public struct VogelRuf { public VogelArt art; public int variante; public float azimut; public float entfernung; public float hoehe; public float tonhoehe; public float lautstaerke; }

    public sealed class VogelPlaner
    {
        readonly Random rng;
        public static readonly int[] Varianten = { 6, 6, 6, 3, 4, 5, 5, 4 };       // je Art synthetisierte Rufe (Dateien vogel_<art>_<n>)
        double naechster;

        public VogelPlaner(int seed) { rng = new Random(seed); }

        /// <summary>Wartezeit bis zum naechsten Ruf in Sekunden, rate = Rufe je Minute. Ohne Rate (0) kommt lange nichts.</summary>
        public double Wartezeit(float rufeProMinute)
        {
            if (rufeProMinute <= 0.01f) return 20.0 + rng.NextDouble() * 10.0;
            double u = Math.Max(1e-6, rng.NextDouble());
            return Math.Min(120.0, -Math.Log(u) * 60.0 / rufeProMinute);
        }

        /// <summary>Alle Zeit bis zum naechsten Ruf. Aufrufer ruft jedes Bild mit dt auf; ein Ruf wird zurueckgegeben, wenn die Zeit um ist.</summary>
        public bool Schritt(double dt, float rufeProMinute, float sonnenHoehe, bool steigend, int monat, bool amWasser, out VogelRuf ruf)
        {
            ruf = default;
            naechster -= dt;
            if (naechster > 0.0) return false;
            naechster = Wartezeit(rufeProMinute);
            if (rufeProMinute <= 0.01f) return false;
            ruf = Wuerfeln(sonnenHoehe, steigend, monat, amWasser);
            return true;
        }

        public VogelRuf Wuerfeln(float sonnenHoehe, bool steigend, int monat, bool amWasser)
        {
            float[] g = Gewichte(sonnenHoehe, steigend, monat, amWasser);
            double s = 0; for (int i = 0; i < g.Length; i++) s += g[i];
            double x = rng.NextDouble() * s; int art = 0;
            for (int i = 0; i < g.Length; i++) { x -= g[i]; if (x <= 0) { art = i; break; } art = i; }
            var r = new VogelRuf
            {
                art = (VogelArt)art,
                variante = rng.Next(Varianten[art]),
                azimut = (float)(rng.NextDouble() * 360.0),
                entfernung = 12f + (float)Math.Pow(rng.NextDouble(), 1.6) * 90f,
                hoehe = art == (int)VogelArt.Moewe ? 20f + (float)rng.NextDouble() * 40f : 2f + (float)rng.NextDouble() * 14f,
                tonhoehe = 0.94f + (float)rng.NextDouble() * 0.12f,
                lautstaerke = 0.55f + (float)rng.NextDouble() * 0.45f,
            };
            return r;
        }

        public static float[] Gewichte(float hoehe, bool steigend, int monat, bool amWasser)
        {
            bool daemmerung = hoehe < 8f;
            float amsel = daemmerung ? 3.0f : 1.0f;
            float meise = monat >= 2 && monat <= 6 ? 1.6f : 0.8f;
            float rot = daemmerung ? 2.0f : 0.7f;
            float taube = daemmerung ? 0.4f : 1.2f;
            float kraehe = hoehe > 8f ? 1.0f : 0.3f;
            float moewe = amWasser ? 2.5f : 0.4f;
            float spatz = hoehe > 4f ? 1.5f : 0.4f;
            float zilp = (monat >= 3 && monat <= 9) ? 1.2f : 0f;
            return new[] { amsel, meise, rot, taube, kraehe, moewe, spatz, zilp };
        }
    }
}

namespace FPVSim.Core
{
    /// <summary>Linienzug aus (x, z)-Paaren mit Bogenlaenge: naechster Punkt samt Bogenlaengen-Parameter, Punkt bei Parameter s. Fuer Fluesse (Schiffe fahren darauf) und Seile.</summary>
    public sealed class Linie
    {
        readonly float[] pts; readonly float[] cum;
        public float Laenge { get; }

        public Linie(float[] punkte)
        {
            pts = punkte; int n = punkte.Length / 2;
            cum = new float[n];
            for (int i = 1; i < n; i++)
            {
                float dx = pts[2 * i] - pts[2 * i - 2], dz = pts[2 * i + 1] - pts[2 * i - 1];
                cum[i] = cum[i - 1] + (float)Math.Sqrt(dx * dx + dz * dz);
            }
            Laenge = n > 0 ? cum[n - 1] : 0f;
        }

        public int Punkte => pts.Length / 2;

        /// <summary>Punkt bei Bogenlaenge s (auf 0 bis Laenge begrenzt).</summary>
        public void Bei(float s, out float x, out float z)
        {
            int n = Punkte;
            if (n == 0) { x = z = 0f; return; }
            if (n == 1 || s <= 0f) { x = pts[0]; z = pts[1]; return; }
            if (s >= Laenge) { x = pts[2 * n - 2]; z = pts[2 * n - 1]; return; }
            int i = 1; while (i < n - 1 && cum[i] < s) i++;
            float seg = cum[i] - cum[i - 1], t = seg < 1e-6f ? 0f : (s - cum[i - 1]) / seg;
            x = pts[2 * i - 2] + (pts[2 * i] - pts[2 * i - 2]) * t; z = pts[2 * i - 1] + (pts[2 * i + 1] - pts[2 * i - 1]) * t;
        }

        /// <summary>Naechster Punkt auf der Linie zu (px, pz): Abstand, Bogenlaenge s und Punkt (qx, qz).</summary>
        public float Naechster(float px, float pz, out float s, out float qx, out float qz)
        {
            s = 0f; qx = px; qz = pz;
            int n = Punkte; if (n == 0) return float.PositiveInfinity;
            if (n == 1) { qx = pts[0]; qz = pts[1]; float ddx = px - qx, ddz = pz - qz; return (float)Math.Sqrt(ddx * ddx + ddz * ddz); }
            float best = float.PositiveInfinity;
            for (int i = 0; i + 1 < n; i++)
            {
                float ax = pts[2 * i], az = pts[2 * i + 1], bx = pts[2 * i + 2], bz = pts[2 * i + 3];
                float dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz;
                float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((px - ax) * dx + (pz - az) * dz) / l2));
                float cx = ax + dx * t, cz = az + dz * t, ex = px - cx, ez = pz - cz;
                float d = (float)Math.Sqrt(ex * ex + ez * ez);
                if (d < best) { best = d; qx = cx; qz = cz; s = cum[i] + (float)Math.Sqrt(l2) * t; }
            }
            return best;
        }
    }
}
