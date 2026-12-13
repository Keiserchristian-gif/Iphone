using System;

namespace FPVSim.Core
{
    /// <summary>Mitteleuropaeische Zeit: MEZ (UTC+1) und MESZ (UTC+2), Sommerzeit von letztem Sonntag im Maerz 01:00 UTC bis letztem Sonntag im Oktober 01:00 UTC
    /// (EU-Regel). Ohne TimeZoneInfo, damit es in Unity und im Test auf jedem System gleich rechnet.</summary>
    public static class Mez
    {
        static DateTime LetzterSonntag(int jahr, int monat)
        {
            var d = new DateTime(jahr, monat, DateTime.DaysInMonth(jahr, monat));
            while (d.DayOfWeek != DayOfWeek.Sunday) d = d.AddDays(-1);
            return d;
        }

        public static bool IstSommerzeit(DateTime utc)
        {
            var an = LetzterSonntag(utc.Year, 3).AddHours(1);
            var aus = LetzterSonntag(utc.Year, 10).AddHours(1);
            return utc >= an && utc < aus;
        }

        public static double OffsetStunden(DateTime utc) => IstSommerzeit(utc) ? 2.0 : 1.0;

        /// <summary>Ortszeit (Wanduhr) in UTC. In der doppelten Stunde der Zeitumstellung gilt die Sommerzeit.</summary>
        public static DateTime ZuUtc(DateTime lokal)
        {
            var alsMez = lokal.AddHours(-1.0);
            return IstSommerzeit(alsMez.AddHours(-1.0)) ? lokal.AddHours(-2.0) : alsMez;
        }

        public static DateTime VonUtc(DateTime utc) => utc.AddHours(OffsetStunden(utc));
    }

    /// <summary>Position der Sonne am Himmel. Azimut in Grad von Nord ueber Ost (0 = Nord, 90 = Ost, 180 = Sued), Hoehe in Grad ueber dem Horizont.</summary>
    public readonly struct SonnenPosition
    {
        public readonly double azimut;
        public readonly double hoeheGeometrisch;     // ohne Strahlenbrechung
        public readonly double hoehe;                // mit Strahlenbrechung der Atmosphaere (Standardluft)
        public readonly double deklination;
        public readonly double zeitgleichungMin;
        public SonnenPosition(double az, double hg, double h, double dekl, double zg) { azimut = az; hoeheGeometrisch = hg; hoehe = h; deklination = dekl; zeitgleichungMin = zg; }
    }

    /// <summary>Sonnenstand nach dem Verfahren der NOAA (Meeus, Astronomical Algorithms, Kap. 25 in der verkuerzten Form), Genauigkeit besser als etwa 0,01 Grad
    /// in der Position und etwa eine Minute bei Auf- und Untergang. Voreingestellt Koblenz (50,36 Grad N, 7,60 Grad O).</summary>
    public static class Sonne
    {
        public const double KoblenzBreite = 50.36, KoblenzLaenge = 7.60;
        const double Rad = Math.PI / 180.0;

        public static double JulianischerTag(DateTime utc)
        {
            int y = utc.Year, m = utc.Month;
            double d = utc.Day + (utc.Hour + (utc.Minute + (utc.Second + utc.Millisecond / 1000.0) / 60.0) / 60.0) / 24.0;
            if (m <= 2) { y -= 1; m += 12; }
            int a = y / 100, b = 2 - a + a / 4;
            return Math.Floor(365.25 * (y + 4716)) + Math.Floor(30.6001 * (m + 1)) + d + b - 1524.5;
        }

        static double Mod(double x, double n) { x %= n; return x < 0 ? x + n : x; }

        static void Grunddaten(double jd, out double dekl, out double zeitgl)
        {
            double t = (jd - 2451545.0) / 36525.0;
            double l0 = Mod(280.46646 + t * (36000.76983 + t * 0.0003032), 360.0);
            double m = 357.52911 + t * (35999.05029 - 0.0001537 * t);
            double e = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);
            double mr = m * Rad;
            double c = Math.Sin(mr) * (1.914602 - t * (0.004817 + 0.000014 * t)) + Math.Sin(2 * mr) * (0.019993 - 0.000101 * t) + Math.Sin(3 * mr) * 0.000289;
            double wahr = l0 + c;
            double om = 125.04 - 1934.136 * t;
            double lam = wahr - 0.00569 - 0.00478 * Math.Sin(om * Rad);
            double eps0 = 23.0 + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0;
            double eps = eps0 + 0.00256 * Math.Cos(om * Rad);
            dekl = Math.Asin(Math.Sin(eps * Rad) * Math.Sin(lam * Rad)) / Rad;
            double y = Math.Tan(eps * Rad / 2.0); y *= y;
            double l0r = l0 * Rad;
            zeitgl = 4.0 * (y * Math.Sin(2 * l0r) - 2 * e * Math.Sin(mr) + 4 * e * y * Math.Sin(mr) * Math.Cos(2 * l0r)
                            - 0.5 * y * y * Math.Sin(4 * l0r) - 1.25 * e * e * Math.Sin(2 * mr)) / Rad;
        }

        /// <summary>Strahlenbrechung in Grad nach NOAA fuer die geometrische Hoehe (Standardluft 1010 hPa, 10 Grad C).</summary>
        public static double Strahlenbrechung(double hoeheGrad)
        {
            if (hoeheGrad > 85.0) return 0.0;
            double te = Math.Tan(hoeheGrad * Rad), s;
            if (hoeheGrad > 5.0) s = 58.1 / te - 0.07 / (te * te * te) + 0.000086 / (te * te * te * te * te);
            else if (hoeheGrad > -0.575) s = 1735.0 + hoeheGrad * (-518.2 + hoeheGrad * (103.4 + hoeheGrad * (-12.79 + hoeheGrad * 0.711)));
            else s = -20.774 / te;
            return s / 3600.0;
        }

        public static SonnenPosition Position(DateTime utc, double breite = KoblenzBreite, double laenge = KoblenzLaenge)
        {
            double jd = JulianischerTag(utc);
            Grunddaten(jd, out double dekl, out double zg);
            double utcMin = utc.Hour * 60.0 + utc.Minute + (utc.Second + utc.Millisecond / 1000.0) / 60.0;
            double tst = Mod(utcMin + zg + 4.0 * laenge, 1440.0);
            double ha = tst / 4.0 - 180.0;
            double lat = breite * Rad, dr = dekl * Rad;
            double cosZ = Math.Sin(lat) * Math.Sin(dr) + Math.Cos(lat) * Math.Cos(dr) * Math.Cos(ha * Rad);
            cosZ = Math.Max(-1.0, Math.Min(1.0, cosZ));
            double zen = Math.Acos(cosZ) / Rad;
            double hg = 90.0 - zen;
            double sinZ = Math.Sin(zen * Rad);
            double az;
            if (sinZ < 1e-9) az = 180.0;
            else
            {
                double ca = (Math.Sin(lat) * cosZ - Math.Sin(dr)) / (Math.Cos(lat) * sinZ);
                ca = Math.Max(-1.0, Math.Min(1.0, ca));
                double a = Math.Acos(ca) / Rad;
                az = ha > 0 ? Mod(a + 180.0, 360.0) : Mod(540.0 - a, 360.0);
            }
            return new SonnenPosition(az, hg, hg + Strahlenbrechung(hg), dekl, zg);
        }

        /// <summary>Position zu einer Ortszeit (MEZ/MESZ): Datum plus Stunden der Wanduhr (0 bis 24).</summary>
        public static SonnenPosition PositionLokal(DateTime datum, double stunden, double breite = KoblenzBreite, double laenge = KoblenzLaenge)
        {
            var lokal = datum.Date.AddHours(stunden);
            return Position(Mez.ZuUtc(lokal), breite, laenge);
        }

        /// <summary>Aufgang, Kulmination und Untergang der Sonnenmitte (Hoehe -0,833 Grad) als Wanduhrzeit in Stunden (MEZ/MESZ). NaN bei Polartag/-nacht.</summary>
        public static void AufUnter(DateTime datum, out double aufgang, out double mittag, out double untergang,
                                    double breite = KoblenzBreite, double laenge = KoblenzLaenge, double horizontHoehe = -0.833)
        {
            var tag = datum.Date;
            double aufUtcMin = double.NaN, unterUtcMin = double.NaN, mitUtcMin = 720.0 - 4.0 * laenge;
            double guess = 720.0;
            for (int it = 0; it < 3; it++)
            {
                var utcRef = new DateTime(tag.Year, tag.Month, tag.Day, 0, 0, 0).AddMinutes(guess);
                Grunddaten(JulianischerTag(utcRef), out double dekl, out double zg);
                mitUtcMin = 720.0 - 4.0 * laenge - zg;
                double lat = breite * Rad, dr = dekl * Rad;
                double c = (Math.Sin(horizontHoehe * Rad) - Math.Sin(lat) * Math.Sin(dr)) / (Math.Cos(lat) * Math.Cos(dr));
                if (c < -1.0 || c > 1.0) { aufgang = mittag = untergang = double.NaN; return; }
                double ha = Math.Acos(c) / Rad;
                aufUtcMin = mitUtcMin - 4.0 * ha;
                unterUtcMin = mitUtcMin + 4.0 * ha;
                guess = it == 0 ? aufUtcMin : (it == 1 ? unterUtcMin : mitUtcMin);
            }
            // Die letzte Naeherung (Auf- und Untergang je am eigenen Zeitpunkt) ist genauer als die Rechnung am Mittag.
            aufUtcMin = Verfeinern(tag, aufUtcMin, breite, laenge, horizontHoehe, true);
            unterUtcMin = Verfeinern(tag, unterUtcMin, breite, laenge, horizontHoehe, false);
            var mitUtc = tag.AddMinutes(mitUtcMin);
            double off = Mez.OffsetStunden(mitUtc);
            aufgang = aufUtcMin / 60.0 + off; mittag = mitUtcMin / 60.0 + off; untergang = unterUtcMin / 60.0 + off;
        }

        static double Verfeinern(DateTime tag, double utcMin, double breite, double laenge, double h0, bool aufgang)
        {
            for (int it = 0; it < 2; it++)
            {
                var u = tag.AddMinutes(utcMin);
                Grunddaten(JulianischerTag(u), out double dekl, out double zg);
                double lat = breite * Rad, dr = dekl * Rad;
                double c = (Math.Sin(h0 * Rad) - Math.Sin(lat) * Math.Sin(dr)) / (Math.Cos(lat) * Math.Cos(dr));
                c = Math.Max(-1.0, Math.Min(1.0, c));
                double ha = Math.Acos(c) / Rad;
                double mit = 720.0 - 4.0 * laenge - zg;
                utcMin = aufgang ? mit - 4.0 * ha : mit + 4.0 * ha;
            }
            return utcMin;
        }

        /// <summary>Hoechste Hoehe der Sonne (Kulmination, ohne Strahlenbrechung) an diesem Tag in Grad.</summary>
        public static double MittagsHoehe(DateTime datum, double breite = KoblenzBreite, double laenge = KoblenzLaenge)
        {
            var utc = new DateTime(datum.Year, datum.Month, datum.Day, 12, 0, 0).AddMinutes(-4.0 * laenge);
            Grunddaten(JulianischerTag(utc), out double dekl, out _);
            return 90.0 - Math.Abs(breite - dekl);
        }
    }
}
