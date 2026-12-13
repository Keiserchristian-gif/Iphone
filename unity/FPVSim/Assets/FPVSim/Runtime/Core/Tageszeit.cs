using System;

namespace FPVSim.Core
{
    /// <summary>Farbe als reine Daten (linear 0 bis 1), damit der Kern ohne UnityEngine auskommt.</summary>
    public struct Rgb
    {
        public float r, g, b;
        public Rgb(float r, float g, float b) { this.r = r; this.g = g; this.b = b; }
        public static Rgb Lerp(Rgb a, Rgb c, float t) { t = Tageszeit.Sat(t); return new Rgb(a.r + (c.r - a.r) * t, a.g + (c.g - a.g) * t, a.b + (c.b - a.b) * t); }
        public static Rgb operator *(Rgb a, float s) => new Rgb(a.r * s, a.g * s, a.b * s);
        public float Luma => 0.2126f * r + 0.7152f * g + 0.0722f * b;
        public override string ToString() => "(" + r.ToString("0.00") + ", " + g.ToString("0.00") + ", " + b.ToString("0.00") + ")";
    }

    public enum Tagesphase { Nacht, Sonnenaufgang, FruehMorgen, Vormittag, Mittag, Nachmittag, GoldenHour, Sonnenuntergang, BlueHour }

    /// <summary>Alles, was die Grafik fuer einen Zeitpunkt braucht, als Daten: die Sonne (Hoehe und Richtung fuer <c>Look.SetSun(hoehe, richtung)</c>), ihre Farbe und
    /// Staerke, Himmel, Umgebungslicht, Lampen und beleuchtete Fenster, Dunst. Die Staerken sind relativ: 1 = Sonne an einem klaren Sommermittag in Koblenz.</summary>
    public struct LichtWerte
    {
        public float sonnenHoehe;        // Grad ueber dem Horizont (mit Strahlenbrechung), negativ = unter dem Horizont
        public float sonnenRichtung;     // Grad von Nord ueber Ost (Azimut); Unity: Quaternion.Euler(hoehe, richtung, 0) zeigt von der Sonne weg, siehe Look.SunRotation
        public Rgb sonnenFarbe;          // Farbe des direkten Lichts
        public float sonnenIntensitaet;  // direktes Licht auf waagerechter Flaeche, 0 bis 1
        public Rgb himmelZenit, himmelHorizont;
        public Rgb umgebungsFarbe;
        public float umgebungsIntensitaet;   // 0 bis 1 (Nacht etwa 0,04)
        public float schattenLaenge;     // Schatten je Meter Hoehe (1 / tan Hoehe), bei flacher Sonne begrenzt
        public float schattenWeichheit;  // 0 hart (klarer Himmel, hohe Sonne) bis 1 weich (bedeckt, Daemmerung)
        public float lampenAnteil;       // 0 aus, 1 voll an (Strassenlampen, Beleuchtung der Wahrzeichen und Schiffe, Seilbahn innen)
        public float fensterlichtAnteil; // Anteil der Fenster mit Licht, 0 bis 1
        public float schaufensterAnteil; // Anteil der beleuchteten Schaufenster
        public float nebelDichte;        // Daempfung je Meter (Koschmieder 3,912 / Sichtweite)
        public Rgb nebelFarbe;
        public float tageslichtAnteil;   // 0 Nacht bis 1 voller Tag (fuer Mischungen wie Vogelgesang, Himmelstextur)
    }

    /// <summary>Phasen und Lichtwerte des Tages als Funktion der Sonnenhoehe; Zustand (Datum, Uhrzeit, Zeitraffer) im <see cref="TageszeitZustand"/>.</summary>
    public static class Tageszeit
    {
        public static float Sat(float t) => t < 0f ? 0f : (t > 1f ? 1f : t);
        public static float Glatt(float t) { t = Sat(t); return t * t * (3f - 2f * t); }
        /// <summary>0 bei a, 1 bei b (a und b in beliebiger Reihenfolge), glatt dazwischen.</summary>
        public static float GlattZwischen(float a, float b, float x) => Glatt((x - a) / (b - a));

        // Grenzen der Phasen in Grad Sonnenhoehe (Strahlenbrechung eingerechnet)
        public const float NachtGrenze = -10f, UntergangObergrenze = 2f, UntergangUntergrenze = -1.5f, FruehGrenze = 8f, MittagsAnteil = 0.85f;

        /// <summary>Phase aus der Sonnenhoehe; <paramref name="steigend"/> = vor der Kulmination, <paramref name="tagesMaximum"/> = hoechste Hoehe des Tages.</summary>
        public static Tagesphase Phase(float hoehe, bool steigend, float tagesMaximum)
        {
            if (hoehe < NachtGrenze) return Tagesphase.Nacht;
            if (steigend)
            {
                if (hoehe < UntergangObergrenze) return Tagesphase.Sonnenaufgang;      // Daemmerung und Aufgang
                if (hoehe < FruehGrenze) return Tagesphase.FruehMorgen;
            }
            else
            {
                if (hoehe < UntergangUntergrenze) return Tagesphase.BlueHour;
                if (hoehe < UntergangObergrenze) return Tagesphase.Sonnenuntergang;
                if (hoehe < FruehGrenze) return Tagesphase.GoldenHour;
            }
            float mittagsGrenze = Math.Max(FruehGrenze + 1f, tagesMaximum * MittagsAnteil);
            if (hoehe >= mittagsGrenze) return Tagesphase.Mittag;
            return steigend ? Tagesphase.Vormittag : Tagesphase.Nachmittag;
        }

        public static string Name(Tagesphase p)
        {
            switch (p)
            {
                case Tagesphase.Nacht: return "Nacht";
                case Tagesphase.Sonnenaufgang: return "Sonnenaufgang";
                case Tagesphase.FruehMorgen: return "Früher Morgen";
                case Tagesphase.Vormittag: return "Vormittag";
                case Tagesphase.Mittag: return "Mittag";
                case Tagesphase.Nachmittag: return "Nachmittag";
                case Tagesphase.GoldenHour: return "Golden Hour";
                case Tagesphase.Sonnenuntergang: return "Sonnenuntergang";
                default: return "Blue Hour";
            }
        }

        // ---- Farben ----

        /// <summary>Farbe eines schwarzen Strahlers (Naeherung nach Tanner Helland, 1000 bis 12000 K), gamma-codiert nach linear grob umgerechnet.</summary>
        public static Rgb Planck(float kelvin)
        {
            double t = Math.Max(1000.0, Math.Min(12000.0, kelvin)) / 100.0, r, g, b;
            if (t <= 66) r = 255; else r = 329.698727446 * Math.Pow(t - 60, -0.1332047592);
            if (t <= 66) g = 99.4708025861 * Math.Log(t) - 161.1195681661; else g = 288.1221695283 * Math.Pow(t - 60, -0.0755148492);
            if (t >= 66) b = 255; else if (t <= 19) b = 0; else b = 138.5177312231 * Math.Log(t - 10) - 305.0447927307;
            float R = (float)(Math.Max(0, Math.Min(255, r)) / 255.0), G = (float)(Math.Max(0, Math.Min(255, g)) / 255.0), B = (float)(Math.Max(0, Math.Min(255, b)) / 255.0);
            return new Rgb(R, G, B);
        }

        /// <summary>Relative Luftmasse nach Kasten und Young (1989).</summary>
        public static double Luftmasse(double hoeheGrad)
        {
            double h = Math.Max(hoeheGrad, 0.0);
            return 1.0 / (Math.Sin(h * Math.PI / 180.0) + 0.50572 * Math.Pow(h + 6.07995, -1.6364));
        }

        /// <summary>Direkte Strahlung auf waagerechter Flaeche, bezogen auf einen klaren Sommermittag (63 Grad): Meinel-Daempfung 0,7^(m^0,678) mal sin(Hoehe).</summary>
        public static float DirekteStaerke(float hoehe)
        {
            if (hoehe <= -1.0f) return 0f;
            double h = Math.Max(hoehe, 0.0f);
            double dni = Math.Pow(0.7, Math.Pow(Luftmasse(h), 0.678));
            double wert = dni * Math.Sin(h * Math.PI / 180.0);
            double ref63 = Math.Pow(0.7, Math.Pow(Luftmasse(63.0), 0.678)) * Math.Sin(63.0 * Math.PI / 180.0);
            float s = (float)(wert / ref63);
            // Unter dem Horizont blendet das Licht aus (Sonnenscheibe verschwindet bei etwa -0,83 Grad)
            float aus = GlattZwischen(-1.0f, 0.3f, hoehe);
            return Sat(s) * aus;
        }

        struct Stufe { public float h; public Rgb zenit, horizont, ambient; public float amb; }
        static readonly Stufe[] Himmel =
        {
            new Stufe { h = -18f, zenit = new Rgb(0.006f, 0.010f, 0.030f), horizont = new Rgb(0.030f, 0.036f, 0.070f), ambient = new Rgb(0.20f, 0.24f, 0.42f), amb = 0.035f },
            new Stufe { h = -10f, zenit = new Rgb(0.020f, 0.036f, 0.110f), horizont = new Rgb(0.10f, 0.11f, 0.22f),    ambient = new Rgb(0.26f, 0.30f, 0.50f), amb = 0.060f },
            new Stufe { h = -5f,  zenit = new Rgb(0.060f, 0.100f, 0.250f), horizont = new Rgb(0.42f, 0.34f, 0.46f),   ambient = new Rgb(0.42f, 0.42f, 0.58f), amb = 0.14f },
            new Stufe { h = -0.8f,zenit = new Rgb(0.150f, 0.250f, 0.520f), horizont = new Rgb(0.95f, 0.50f, 0.28f),   ambient = new Rgb(0.62f, 0.52f, 0.52f), amb = 0.30f },
            new Stufe { h = 4f,   zenit = new Rgb(0.200f, 0.380f, 0.760f), horizont = new Rgb(0.90f, 0.68f, 0.50f),   ambient = new Rgb(0.74f, 0.68f, 0.62f), amb = 0.52f },
            new Stufe { h = 12f,  zenit = new Rgb(0.200f, 0.420f, 0.820f), horizont = new Rgb(0.74f, 0.76f, 0.84f),   ambient = new Rgb(0.74f, 0.78f, 0.88f), amb = 0.76f },
            new Stufe { h = 35f,  zenit = new Rgb(0.170f, 0.400f, 0.850f), horizont = new Rgb(0.60f, 0.75f, 0.93f),   ambient = new Rgb(0.72f, 0.80f, 0.95f), amb = 1.00f },
        };

        static void HimmelBei(float h, out Rgb zenit, out Rgb horizont, out Rgb ambient, out float amb)
        {
            if (h <= Himmel[0].h) { var s = Himmel[0]; zenit = s.zenit; horizont = s.horizont; ambient = s.ambient; amb = s.amb; return; }
            for (int i = 1; i < Himmel.Length; i++)
            {
                if (h <= Himmel[i].h)
                {
                    var a = Himmel[i - 1]; var b = Himmel[i];
                    float t = Glatt((h - a.h) / (b.h - a.h));
                    zenit = Rgb.Lerp(a.zenit, b.zenit, t); horizont = Rgb.Lerp(a.horizont, b.horizont, t); ambient = Rgb.Lerp(a.ambient, b.ambient, t);
                    amb = a.amb + (b.amb - a.amb) * t; return;
                }
            }
            var l = Himmel[Himmel.Length - 1]; zenit = l.zenit; horizont = l.horizont; ambient = l.ambient; amb = l.amb;
        }

        /// <summary>Fensterlicht-Plan nach Uhrzeit: wie viele Haushalte Licht an haben, wenn es dunkel genug ist (0 bis 1).</summary>
        public static float HaushaltsPlan(double stunden)
        {
            double h = ((stunden % 24.0) + 24.0) % 24.0;
            // Stuetzpunkte (Uhrzeit, Anteil): frueh Aufstehende, Tagsueber leer, Abendspitze, Nacht fast aus
            double[] t = { 0, 1.5, 4.0, 5.5, 7.0, 9.0, 16.0, 18.0, 20.0, 21.5, 23.0, 24.0 };
            double[] v = { 0.18, 0.08, 0.07, 0.22, 0.42, 0.25, 0.40, 0.65, 0.80, 0.70, 0.38, 0.18 };
            for (int i = 1; i < t.Length; i++)
                if (h <= t[i]) { double u = (h - t[i - 1]) / (t[i] - t[i - 1]); u = u * u * (3 - 2 * u); return (float)(v[i - 1] + (v[i] - v[i - 1]) * u); }
            return (float)v[v.Length - 1];
        }

        /// <summary>Lichtwerte fuer eine Sonnenhoehe und Uhrzeit bei klarem Wetter. Mit <see cref="Mit"/> kommt das Wetter dazu.</summary>
        public static LichtWerte Licht(float hoehe, float azimut, double stunden)
        {
            var w = new LichtWerte { sonnenHoehe = hoehe, sonnenRichtung = azimut };
            float hSicher = Math.Max(hoehe, 0.5f);
            w.schattenLaenge = hoehe <= 0.5f ? 0f : Math.Min(40f, (float)(1.0 / Math.Tan(hSicher * Math.PI / 180.0)));
            w.sonnenIntensitaet = DirekteStaerke(hoehe);
            // Sonnenfarbe: 1900 K am Horizont bis 5800 K hoch am Himmel; dazu ein wenig Daempfung der blauen Anteile durch die Luftmasse
            float kelvin = 1900f + 3900f * Glatt((hoehe + 0.5f) / 35f);
            w.sonnenFarbe = Planck(kelvin);
            HimmelBei(hoehe, out w.himmelZenit, out w.himmelHorizont, out w.umgebungsFarbe, out w.umgebungsIntensitaet);
            w.tageslichtAnteil = GlattZwischen(-6f, 10f, hoehe);
            w.schattenWeichheit = Sat(0.15f + 0.85f * (1f - Glatt((hoehe - 2f) / 28f)) * 0.6f);
            // Lampen: ab buergerlicher Daemmerung an
            w.lampenAnteil = GlattZwischen(0f, -5f, hoehe);
            float dunkel = GlattZwischen(9f, -2f, hoehe);       // Fenster gehen frueher an als Strassenlampen
            float plan = HaushaltsPlan(stunden);
            w.fensterlichtAnteil = Sat(plan * dunkel);
            double hh = ((stunden % 24.0) + 24.0) % 24.0;
            float offen = hh >= 8.0 && hh <= 20.0 ? 1f : (hh > 20.0 && hh <= 23.0 ? 0.45f : 0.12f);
            w.schaufensterAnteil = Sat(dunkel * offen);
            w.nebelDichte = 3.912f / 30000f;
            w.nebelFarbe = w.himmelHorizont;
            return w;
        }

        /// <summary>Wetter auf die Lichtwerte anwenden: direktes Licht schwaecher, Himmel grauer, Umgebungslicht diffuser, Lampen frueher, Nebel dichter.</summary>
        public static LichtWerte Mit(LichtWerte l, WetterParameter w, double stunden)
        {
            float b = Sat(w.bewoelkung);
            float direkt = 1f - 0.93f * (float)Math.Pow(b, 1.3);
            l.sonnenIntensitaet *= direkt * (1f - 0.35f * Sat(w.niederschlag));
            l.schattenWeichheit = Sat(l.schattenWeichheit + (1f - l.schattenWeichheit) * b);
            float luma = Math.Max(0.02f, l.himmelHorizont.Luma);
            float graue = 0.75f * (float)Math.Pow(b, 0.8);
            var grauH = new Rgb(luma * 0.85f, luma * 0.88f, luma * 0.95f);
            float lumaZ = Math.Max(0.02f, l.himmelZenit.Luma);
            var grauZ = new Rgb(lumaZ * 1.25f, lumaZ * 1.3f, lumaZ * 1.4f);
            l.himmelHorizont = Rgb.Lerp(l.himmelHorizont, grauH, graue);
            l.himmelZenit = Rgb.Lerp(l.himmelZenit, grauZ, graue * (1f - 0.15f * b));
            l.umgebungsIntensitaet *= 1f - 0.40f * b;
            var um = l.umgebungsFarbe; float ul = um.Luma;
            l.umgebungsFarbe = Rgb.Lerp(um, new Rgb(ul, ul, ul * 1.04f), graue * 0.7f);
            l.sonnenFarbe = Rgb.Lerp(l.sonnenFarbe, new Rgb(1f, 1f, 1f), 0.5f * b);
            // Dunkle Tage: Lampen und Fenster fruehzeitig an (gedachte Sonnenhoehe sinkt mit der Bewoelkung)
            float dunkel = 1f - direkt;
            float eff = l.sonnenHoehe - 7f * dunkel * (1f + Sat(w.niederschlag));
            l.lampenAnteil = Math.Max(l.lampenAnteil, GlattZwischen(0f, -5f, eff) * (l.sonnenHoehe > 20f ? 0f : 1f));
            float dk = GlattZwischen(9f, -2f, eff);
            l.fensterlichtAnteil = Sat(HaushaltsPlan(stunden) * dk);
            l.schaufensterAnteil = Math.Max(l.schaufensterAnteil, Sat(dk * (stunden >= 8.0 && stunden <= 20.0 ? 1f : 0.3f)));
            float sicht = Math.Max(20f, w.sichtweiteM);
            l.nebelDichte = 3.912f / sicht;
            float nl = Math.Max(0.05f, l.umgebungsFarbe.Luma);
            l.nebelFarbe = Rgb.Lerp(l.himmelHorizont, new Rgb(nl, nl, nl), Sat((30000f - sicht) / 30000f) * 0.4f);
            return l;
        }
    }

    /// <summary>Datum, Uhrzeit, Zeitraffer und Phase des Tages. <see cref="Fortschritt"/> schiebt die Zeit voran, <see cref="Licht"/> liefert die Werte fuer die Grafik.</summary>
    public sealed class TageszeitZustand
    {
        public DateTime datum;          // Ortsdatum (MEZ/MESZ)
        public double stunden;          // Wanduhr 0 bis 24
        /// <summary>Zeitraffer: Spielsekunden je echter Sekunde. 1 = Echtzeit, 60 = eine Minute je Sekunde (ein Tag in 24 Minuten), 0 = angehalten.</summary>
        public double zeitraffer = 1.0;
        public double breite = Sonne.KoblenzBreite, laenge = Sonne.KoblenzLaenge;

        SonnenPosition pos;
        double maximum;
        DateTime maxFuerTag = DateTime.MinValue;
        bool steigend;
        public Tagesphase phase { get; private set; }

        public TageszeitZustand(DateTime datum, double stunden) { Setze(datum, stunden); }

        public SonnenPosition Position => pos;
        public bool Steigend => steigend;
        public double TagesMaximum => maximum;

        public void Setze(DateTime d, double h)
        {
            datum = d.Date; stunden = h;
            Normalisieren();
            Neu();
        }

        void Normalisieren()
        {
            while (stunden >= 24.0) { stunden -= 24.0; datum = datum.AddDays(1); }
            while (stunden < 0.0) { stunden += 24.0; datum = datum.AddDays(-1); }
        }

        /// <summary>Zeit voranbringen um <paramref name="sekunden"/> echte Sekunden mal Zeitraffer.</summary>
        public void Fortschritt(double sekunden)
        {
            if (sekunden <= 0.0 || zeitraffer == 0.0) return;
            stunden += sekunden * zeitraffer / 3600.0;
            Normalisieren();
            Neu();
        }

        void Neu()
        {
            if (maxFuerTag != datum)
            {
                maximum = Sonne.MittagsHoehe(datum, breite, laenge);
                maxFuerTag = datum;
            }
            pos = Sonne.PositionLokal(datum, stunden, breite, laenge);
            // vor oder nach der Kulmination: Azimut kleiner oder groesser als 180 Grad (auf der Nordhalbkugel)
            steigend = pos.azimut < 180.0;
            phase = Tageszeit.Phase((float)pos.hoehe, steigend, (float)maximum);
        }

        public LichtWerte Licht() => Tageszeit.Licht((float)pos.hoehe, (float)pos.azimut, stunden);
        public LichtWerte Licht(WetterParameter w) => Tageszeit.Mit(Licht(), w, stunden);

        public string UhrzeitText()
        {
            int m = (int)Math.Round(stunden * 60.0);
            if (m >= 1440) m -= 1440;
            return (m / 60).ToString("00") + ":" + (m % 60).ToString("00");
        }

        public bool Sommerzeit => Mez.IstSommerzeit(Mez.ZuUtc(datum.AddHours(stunden)));
    }
}
