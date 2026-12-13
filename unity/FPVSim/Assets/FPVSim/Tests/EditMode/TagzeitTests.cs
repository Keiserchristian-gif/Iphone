using System;
using System.Collections.Generic;
using FPVSim.Core;
using NUnit.Framework;

namespace FPVSim.Tests
{
    /// <summary>Sonnenstand Koblenz, Tageszeiten, Licht, Wetter und Regeln der Soundkulisse. Reine C#-Tests (laufen in Unity und in unity/CoreTests).
    /// Die Vergleichswerte kommen aus dem unabhaengigen Rechenprogramm "ephem" (PyEphem 4.2, Koblenz 50,36 N 7,60 O, 60 m): Hoehe ohne Strahlenbrechung,
    /// Auf- und Untergang der Sonnenmitte bei -0,8333 Grad.</summary>
    public class TagzeitTests
    {
        static double H(int h, int m, int s = 0) => h + m / 60.0 + s / 3600.0;
        static DateTime D(int y, int m, int d) => new DateTime(y, m, d);

        // ---- Zeitzone ----

        [Test]
        public void Sommerzeit_Grenzen_2026()
        {
            Assert.IsFalse(Mez.IstSommerzeit(new DateTime(2026, 3, 29, 0, 59, 0)));
            Assert.IsTrue(Mez.IstSommerzeit(new DateTime(2026, 3, 29, 1, 0, 0)));
            Assert.IsTrue(Mez.IstSommerzeit(new DateTime(2026, 10, 25, 0, 59, 0)));
            Assert.IsFalse(Mez.IstSommerzeit(new DateTime(2026, 10, 25, 1, 0, 0)));
            Assert.AreEqual(2.0, Mez.OffsetStunden(new DateTime(2026, 6, 21, 12, 0, 0)));
            Assert.AreEqual(1.0, Mez.OffsetStunden(new DateTime(2026, 12, 21, 12, 0, 0)));
        }

        [Test]
        public void Ortszeit_nach_UTC()
        {
            Assert.AreEqual(new DateTime(2026, 6, 21, 10, 0, 0), Mez.ZuUtc(new DateTime(2026, 6, 21, 12, 0, 0)));
            Assert.AreEqual(new DateTime(2026, 12, 21, 11, 0, 0), Mez.ZuUtc(new DateTime(2026, 12, 21, 12, 0, 0)));
            Assert.AreEqual(new DateTime(2026, 6, 21, 12, 0, 0), Mez.VonUtc(new DateTime(2026, 6, 21, 10, 0, 0)));
        }

        [Test]
        public void Julianischer_Tag_J2000()
        {
            Assert.AreEqual(2451545.0, Sonne.JulianischerTag(new DateTime(2000, 1, 1, 12, 0, 0)), 1e-9);
            Assert.AreEqual(2460310.5, Sonne.JulianischerTag(new DateTime(2024, 1, 1, 0, 0, 0)), 1e-9);
        }

        // ---- Sonnenposition gegen ephem ----

        [TestCase(2026, 6, 21, 12, 0, 138.118, 57.745)]
        [TestCase(2026, 6, 21, 8, 0, 79.684, 22.285)]
        [TestCase(2026, 6, 21, 19, 30, 285.197, 18.059)]
        [TestCase(2026, 12, 21, 12, 0, 173.407, 15.947)]
        [TestCase(2026, 12, 21, 15, 0, 214.937, 8.885)]
        [TestCase(2026, 3, 20, 10, 0, 133.337, 29.511)]
        [TestCase(2026, 9, 23, 17, 0, 241.091, 21.532)]
        [TestCase(2026, 12, 13, 9, 0, 134.326, 3.838)]
        [TestCase(2026, 1, 15, 14, 0, 199.671, 16.367)]
        public void Position_stimmt_mit_Vergleichsrechnung(int y, int m, int d, int h, int min, double az, double hoehe)
        {
            var p = Sonne.PositionLokal(D(y, m, d), h + min / 60.0);
            Assert.AreEqual(hoehe, p.hoeheGeometrisch, 0.06, "Hoehe");
            Assert.AreEqual(az, p.azimut, 0.12, "Azimut");
            Assert.Greater(p.hoehe, p.hoeheGeometrisch - 1e-9, "Strahlenbrechung hebt die Sonne");
        }

        [TestCase(2026, 3, 20, 6, 32, 38, 18, 42, 24, 12, 37, 2)]
        [TestCase(2026, 6, 21, 5, 18, 23, 21, 44, 25, 13, 31, 24)]
        [TestCase(2026, 9, 23, 7, 17, 16, 19, 25, 44, 13, 21, 58)]
        [TestCase(2026, 12, 21, 8, 27, 10, 16, 28, 7, 12, 27, 39)]
        [TestCase(2026, 12, 13, 8, 21, 24, 16, 25, 57, 12, 23, 45)]
        [TestCase(2026, 1, 15, 8, 23, 43, 16, 54, 39, 12, 38, 59)]
        [TestCase(2026, 7, 15, 5, 35, 25, 21, 35, 6, 13, 35, 36)]
        public void Auf_und_Untergang_Koblenz(int y, int m, int d, int ah, int am, int a_s, int uh, int um, int us, int mh, int mm, int ms)
        {
            Sonne.AufUnter(D(y, m, d), out double auf, out double mittag, out double unter);
            Assert.AreEqual(H(ah, am, a_s), auf, 2.0 / 60.0, "Aufgang");
            Assert.AreEqual(H(uh, um, us), unter, 2.0 / 60.0, "Untergang");
            Assert.AreEqual(H(mh, mm, ms), mittag, 1.5 / 60.0, "Kulmination");
        }

        [Test]
        public void Mittagshoehe_Stichtage()
        {
            Assert.AreEqual(63.08, Sonne.MittagsHoehe(D(2026, 6, 21)), 0.05);      // 90 - 50,36 + 23,44
            Assert.AreEqual(16.20, Sonne.MittagsHoehe(D(2026, 12, 21)), 0.05);
            Assert.AreEqual(39.6, Sonne.MittagsHoehe(D(2026, 3, 20)), 0.15);
            Assert.AreEqual(39.5, Sonne.MittagsHoehe(D(2026, 9, 23)), 0.15);
        }

        [Test]
        public void Tageslaenge_Sommer_und_Winter()
        {
            Sonne.AufUnter(D(2026, 6, 21), out double a, out _, out double u);
            Assert.AreEqual(16.43, u - a, 0.05);           // etwa 16 h 26 min
            Sonne.AufUnter(D(2026, 12, 21), out a, out _, out u);
            Assert.AreEqual(8.02, u - a, 0.05);            // etwa 8 h 01 min
        }

        [Test]
        public void Sonne_im_Sueden_um_die_Kulmination_und_Azimut_laeuft_im_Uhrzeigersinn()
        {
            Sonne.AufUnter(D(2026, 4, 10), out _, out double mittag, out _);
            var p = Sonne.PositionLokal(D(2026, 4, 10), mittag);
            Assert.AreEqual(180.0, p.azimut, 0.3);
            double last = -1;
            for (double h = 6.0; h <= 19.0; h += 0.5)
            {
                var q = Sonne.PositionLokal(D(2026, 4, 10), h);
                Assert.Greater(q.azimut, last); last = q.azimut;
            }
        }

        [Test]
        public void Strahlenbrechung_am_Horizont_etwa_halbes_Grad()
        {
            Assert.AreEqual(0.48, Sonne.Strahlenbrechung(0.0), 0.05);   // NOAA-Naeherung, Standardluft
            Assert.AreEqual(0.0, Sonne.Strahlenbrechung(89.0), 1e-9);
            Assert.Less(Sonne.Strahlenbrechung(30.0), 0.03);
        }

        // ---- Phasen ----

        [Test]
        public void Phasen_Sommertag()
        {
            var d = D(2026, 6, 21);
            Assert.AreEqual(Tagesphase.Nacht, new TageszeitZustand(d, 1.0).phase);
            Assert.AreEqual(Tagesphase.Sonnenaufgang, new TageszeitZustand(d, 5.0).phase);
            Assert.AreEqual(Tagesphase.FruehMorgen, new TageszeitZustand(d, 6.0).phase);
            Assert.AreEqual(Tagesphase.Vormittag, new TageszeitZustand(d, 9.0).phase);
            Assert.AreEqual(Tagesphase.Mittag, new TageszeitZustand(d, 13.5).phase);
            Assert.AreEqual(Tagesphase.Nachmittag, new TageszeitZustand(d, 17.0).phase);
            Assert.AreEqual(Tagesphase.GoldenHour, new TageszeitZustand(d, 21.0).phase);
            Assert.AreEqual(Tagesphase.Sonnenuntergang, new TageszeitZustand(d, 21.7).phase);
            Assert.AreEqual(Tagesphase.BlueHour, new TageszeitZustand(d, 22.3).phase);
            Assert.AreEqual(Tagesphase.Nacht, new TageszeitZustand(d, 23.9).phase);
        }

        [Test]
        public void Alle_neun_Phasen_kommen_im_Tag_vor_in_richtiger_Reihenfolge()
        {
            foreach (var tag in new[] { D(2026, 3, 20), D(2026, 6, 21), D(2026, 12, 13) })
            {
                var z = new TageszeitZustand(tag, 0.0) { zeitraffer = 60.0 };
                var gesehen = new List<Tagesphase>();
                var seen = new HashSet<Tagesphase>();
                for (int i = 0; i < 24 * 60; i++)
                {
                    z.Fortschritt(1.0);     // 1 s mal 60 = 1 Minute
                    if (gesehen.Count == 0 || gesehen[gesehen.Count - 1] != z.phase) gesehen.Add(z.phase);
                    seen.Add(z.phase);
                }
                Assert.AreEqual(9, seen.Count, tag.ToShortDateString());
                // Reihenfolge: Nacht, Aufgang, frueh, Vormittag, Mittag, Nachmittag, Golden, Untergang, Blue, Nacht
                var soll = new[] { Tagesphase.Nacht, Tagesphase.Sonnenaufgang, Tagesphase.FruehMorgen, Tagesphase.Vormittag, Tagesphase.Mittag, Tagesphase.Nachmittag,
                                   Tagesphase.GoldenHour, Tagesphase.Sonnenuntergang, Tagesphase.BlueHour, Tagesphase.Nacht };
                CollectionAssert.AreEqual(soll, gesehen, tag.ToShortDateString());
            }
        }

        [Test]
        public void Phasen_Namen_deutsch()
        {
            Assert.AreEqual("Früher Morgen", Tageszeit.Name(Tagesphase.FruehMorgen));
            Assert.AreEqual("Golden Hour", Tageszeit.Name(Tagesphase.GoldenHour));
            foreach (Tagesphase p in Enum.GetValues(typeof(Tagesphase))) Assert.IsNotEmpty(Tageszeit.Name(p));
        }

        // ---- Zustand ----

        [Test]
        public void Zeitraffer_Tageswechsel_und_Anhalten()
        {
            var z = new TageszeitZustand(D(2026, 12, 31), 23.5) { zeitraffer = 120.0 };
            z.Fortschritt(30.0);        // 30 s mal 120 = 1 Stunde
            Assert.AreEqual(D(2027, 1, 1), z.datum);
            Assert.AreEqual(0.5, z.stunden, 1e-9);
            z.zeitraffer = 0.0; z.Fortschritt(100.0);
            Assert.AreEqual(0.5, z.stunden, 1e-9);
            Assert.AreEqual("00:30", z.UhrzeitText());
            z.Setze(D(2026, 7, 1), -1.0);
            Assert.AreEqual(D(2026, 6, 30), z.datum); Assert.AreEqual(23.0, z.stunden, 1e-9);
        }

        [Test]
        public void Zustand_Sommerzeit_Anzeige()
        {
            Assert.IsTrue(new TageszeitZustand(D(2026, 7, 1), 12.0).Sommerzeit);
            Assert.IsFalse(new TageszeitZustand(D(2026, 1, 1), 12.0).Sommerzeit);
        }

        // ---- Licht ----

        [Test]
        public void Licht_Sonne_waermer_und_schwaecher_am_Horizont()
        {
            var tief = Tageszeit.Licht(2f, 90f, 7.0); var hoch = Tageszeit.Licht(55f, 180f, 12.0);
            Assert.Greater(tief.sonnenFarbe.r / tief.sonnenFarbe.b, hoch.sonnenFarbe.r / hoch.sonnenFarbe.b + 0.5f);
            Assert.Less(tief.sonnenIntensitaet, hoch.sonnenIntensitaet);
            Assert.AreEqual(1f, Tageszeit.DirekteStaerke(63f), 1e-3);
            Assert.AreEqual(0f, Tageszeit.DirekteStaerke(-5f));
            Assert.Greater(tief.schattenLaenge, hoch.schattenLaenge * 10f);
            Assert.AreEqual(1f / (float)Math.Tan(55.0 * Math.PI / 180.0), hoch.schattenLaenge, 0.01f);
        }

        [Test]
        public void Licht_Sonnenintensitaet_waechst_mit_der_Hoehe()
        {
            float last = -1f;
            for (float h = -2f; h <= 63f; h += 1f)
            {
                float s = Tageszeit.DirekteStaerke(h);
                Assert.GreaterOrEqual(s, last - 1e-6f, "bei " + h); last = s;
            }
        }

        [Test]
        public void Licht_Himmel_dunkel_nachts_hell_am_Tag()
        {
            var nacht = Tageszeit.Licht(-25f, 0f, 1.0); var tag = Tageszeit.Licht(40f, 180f, 12.0);
            Assert.Less(nacht.himmelZenit.Luma, 0.03f);
            Assert.Greater(tag.himmelZenit.Luma, 0.2f);
            Assert.Less(nacht.umgebungsIntensitaet, 0.05f);
            Assert.AreEqual(1f, tag.umgebungsIntensitaet, 0.02f);
            Assert.AreEqual(0f, nacht.tageslichtAnteil); Assert.AreEqual(1f, tag.tageslichtAnteil);
            Assert.Greater(tag.himmelZenit.b, tag.himmelZenit.r);         // blauer Himmel
        }

        [Test]
        public void Licht_Lampen_und_Fenster_nach_Uhrzeit()
        {
            var tag = Tageszeit.Licht(40f, 180f, 12.0);
            Assert.AreEqual(0f, tag.lampenAnteil); Assert.AreEqual(0f, tag.fensterlichtAnteil);
            var abend = Tageszeit.Licht(-8f, 270f, 20.0);
            Assert.AreEqual(1f, abend.lampenAnteil, 1e-3);
            Assert.Greater(abend.fensterlichtAnteil, 0.6f); Assert.Greater(abend.schaufensterAnteil, 0.9f);
            var tiefNacht = Tageszeit.Licht(-30f, 0f, 3.0);
            Assert.Less(tiefNacht.fensterlichtAnteil, 0.12f); Assert.Less(tiefNacht.schaufensterAnteil, 0.2f);
            Assert.AreEqual(1f, tiefNacht.lampenAnteil, 1e-3);
            for (double h = 0; h < 24; h += 0.25) { var f = Tageszeit.HaushaltsPlan(h); Assert.That(f, Is.InRange(0.0f, 1.0f)); }
        }

        [Test]
        public void Licht_Wetter_daempft_Sonne_und_macht_Lampen_frueher_an()
        {
            var klar = Tageszeit.Licht(10f, 200f, 15.5);
            var bedeckt = Tageszeit.Mit(klar, Wetter.Ziel(WetterArt.StarkBewoelkt), 15.5);
            var regen = Tageszeit.Mit(klar, Wetter.Ziel(WetterArt.StarkerRegen), 15.5);
            Assert.Less(bedeckt.sonnenIntensitaet, klar.sonnenIntensitaet * 0.25f);
            Assert.Less(regen.sonnenIntensitaet, bedeckt.sonnenIntensitaet);
            Assert.Less(bedeckt.umgebungsIntensitaet, klar.umgebungsIntensitaet);
            Assert.Greater(bedeckt.schattenWeichheit, klar.schattenWeichheit);
            Assert.GreaterOrEqual(regen.lampenAnteil, klar.lampenAnteil);
            Assert.Greater(regen.fensterlichtAnteil, klar.fensterlichtAnteil);
        }

        [Test]
        public void Licht_Nebel_Sichtweite_wird_Dichte()
        {
            var l = Tageszeit.Mit(Tageszeit.Licht(30f, 180f, 11.0), Wetter.Ziel(WetterArt.Nebel), 11.0);
            Assert.AreEqual(3.912f / 120f, l.nebelDichte, 1e-4f);
            var klar = Tageszeit.Mit(Tageszeit.Licht(30f, 180f, 11.0), Wetter.Ziel(WetterArt.Sonnig), 11.0);
            Assert.Less(klar.nebelDichte, 0.001f);
        }

        [Test]
        public void Licht_ueber_den_Tag_ist_stetig()
        {
            // keine Spruenge groesser als wenige Prozent je Minute
            var z = new TageszeitZustand(D(2026, 6, 21), 0.0) { zeitraffer = 60.0 };
            var vorher = z.Licht();
            for (int i = 0; i < 1440; i++)
            {
                z.Fortschritt(1.0);
                var l = z.Licht();
                Assert.Less(Math.Abs(l.sonnenIntensitaet - vorher.sonnenIntensitaet), 0.03f, i + " min");
                Assert.Less(Math.Abs(l.himmelZenit.Luma - vorher.himmelZenit.Luma), 0.02f, i + " min");
                Assert.Less(Math.Abs(l.lampenAnteil - vorher.lampenAnteil), 0.15f, i + " min");
                vorher = l;
            }
        }

        // ---- Wetter ----

        [Test]
        public void Wetter_Zustaende_haben_plausible_Werte()
        {
            Assert.AreEqual(8, Wetter.Alle.Length);
            foreach (var a in Wetter.Alle)
            {
                var w = Wetter.Ziel(a);
                Assert.That(w.bewoelkung, Is.InRange(0f, 1f)); Assert.That(w.naesse, Is.InRange(0f, 1f)); Assert.That(w.pfuetzenAnteil, Is.InRange(0f, 1f));
                Assert.Greater(w.sichtweiteM, 20f); Assert.GreaterOrEqual(w.windMs, 0f); Assert.IsNotEmpty(Wetter.Name(a));
            }
            Assert.Less(Wetter.Ziel(WetterArt.Sonnig).bewoelkung, 0.1f);
            Assert.Less(Wetter.Ziel(WetterArt.Nebel).sichtweiteM, 200f);
            Assert.Greater(Wetter.Ziel(WetterArt.StarkerRegen).pfuetzenAnteil, Wetter.Ziel(WetterArt.LeichterRegen).pfuetzenAnteil);
            Assert.Greater(Wetter.Ziel(WetterArt.Wind).windMs, 12f);
            Assert.AreEqual(1f, Wetter.Ziel(WetterArt.Schnee).schneeAnteil);
            Assert.AreEqual(0f, Wetter.Ziel(WetterArt.StarkerRegen).SchneeIntensitaet);
            Assert.Greater(Wetter.Ziel(WetterArt.Wind).Beaufort, 6f);
            Assert.AreEqual("Leicht bewölkt", Wetter.Name(WetterArt.LeichtBewoelkt));
        }

        [Test]
        public void Wetter_weicher_Uebergang()
        {
            var z = new WetterZustand(WetterArt.Sonnig);
            z.Wechsle(WetterArt.StarkBewoelkt, 100f);
            float last = z.jetzt.bewoelkung; float lastSicht = z.jetzt.sichtweiteM;
            Assert.IsTrue(z.Uebergang);
            for (int i = 0; i < 100; i++)
            {
                z.Fortschritt(1f);
                Assert.GreaterOrEqual(z.jetzt.bewoelkung, last - 1e-6f); Assert.LessOrEqual(z.jetzt.sichtweiteM, lastSicht + 1e-3f);
                Assert.Less(z.jetzt.bewoelkung - last, 0.03f, "Sprung bei " + i);
                last = z.jetzt.bewoelkung; lastSicht = z.jetzt.sichtweiteM;
            }
            Assert.IsFalse(z.Uebergang);
            Assert.AreEqual(0.92f, z.jetzt.bewoelkung, 1e-4f);
            Assert.AreEqual(12000f, z.jetzt.sichtweiteM, 1f);
        }

        [Test]
        public void Wetter_Mitte_des_Uebergangs_liegt_dazwischen()
        {
            var a = Wetter.Ziel(WetterArt.Sonnig); var b = Wetter.Ziel(WetterArt.Nebel);
            var m = Wetter.Mischen(a, b, 0.5f);
            Assert.That(m.bewoelkung, Is.InRange(a.bewoelkung, b.bewoelkung));
            Assert.That(m.sichtweiteM, Is.InRange(b.sichtweiteM, a.sichtweiteM));
            Assert.AreEqual(Math.Sqrt(a.sichtweiteM * b.sichtweiteM), m.sichtweiteM, 1.0);    // im Logarithmus gemittelt
        }

        [Test]
        public void Wetter_Windrichtung_geht_den_kuerzeren_Weg()
        {
            Assert.AreEqual(0f, Wetter.WinkelMischen(350f, 10f, 0.5f), 1e-3f);
            Assert.AreEqual(355f, Wetter.WinkelMischen(350f, 10f, 0.25f), 1e-3f);
            Assert.AreEqual(180f, Wetter.WinkelMischen(90f, 270f - 1e-3f, 0.5f), 0.5f);
            Assert.That(Wetter.WinkelMischen(10f, 350f, 0.5f), Is.EqualTo(0f).Within(1e-3f).Or.EqualTo(360f).Within(1e-3f));
        }

        [Test]
        public void Wetter_Naesse_und_Pfuetzen_haben_Gedaechtnis()
        {
            var z = new WetterZustand(WetterArt.Sonnig);
            z.Wechsle(WetterArt.StarkerRegen, 60f);
            for (int i = 0; i < 900; i++) z.Fortschritt(1f);
            Assert.Greater(z.jetzt.naesse, 0.9f); Assert.Greater(z.jetzt.pfuetzenAnteil, 0.3f);
            float pfuetzeMax = z.jetzt.pfuetzenAnteil;
            z.Wechsle(WetterArt.Sonnig, 60f);
            for (int i = 0; i < 90; i++) z.Fortschritt(1f);
            Assert.Greater(z.jetzt.naesse, 0.7f, "Strasse bleibt nach dem Regen noch nass");
            Assert.AreEqual(0f, z.jetzt.niederschlag, 0.01f);
            for (int i = 0; i < 3600; i++) z.Fortschritt(1f);
            Assert.Less(z.jetzt.naesse, 0.05f, "nach einer Stunde trocken");
            Assert.Less(z.jetzt.pfuetzenAnteil, pfuetzeMax);
        }

        [Test]
        public void Wetter_Pfuetzen_wachsen_nur_im_staerkeren_Regen()
        {
            var z = new WetterZustand(WetterArt.Sonnig);
            z.Wechsle(WetterArt.LeichterRegen, 30f);
            for (int i = 0; i < 3000; i++) z.Fortschritt(1f);
            Assert.Greater(z.jetzt.pfuetzenAnteil, 0.05f); Assert.Less(z.jetzt.pfuetzenAnteil, 0.2f);
        }

        [Test]
        public void Wetter_Schnee_Decke_waechst_und_schmilzt()
        {
            var z = new WetterZustand(WetterArt.Sonnig);
            z.Wechsle(WetterArt.Schnee, 30f);
            for (int i = 0; i < 2400; i++) z.Fortschritt(1f);
            Assert.Greater(z.jetzt.schneeAuflage, 0.6f);
            z.Wechsle(WetterArt.Sonnig, 30f);
            for (int i = 0; i < 20000; i++) z.Fortschritt(1f);
            Assert.Less(z.jetzt.schneeAuflage, 0.05f);
        }

        [Test]
        public void Wetter_Sofort_setzt_Gleichgewicht()
        {
            var z = new WetterZustand(WetterArt.StarkerRegen);
            Assert.AreEqual(1f, z.jetzt.naesse); Assert.IsFalse(z.Uebergang);
            z.Sofort(WetterArt.Nebel);
            Assert.AreEqual(120f, z.jetzt.sichtweiteM);
        }

        [Test]
        public void Wetter_Boeen_im_Mittel_gleich_dem_Wind_und_nie_negativ()
        {
            var w = Wetter.Ziel(WetterArt.Wind);
            double s = 0, max = 0, min = 1e9; int n = 20000;
            for (int i = 0; i < n; i++) { float v = WetterZustand.Boe(w, i * 0.5); s += v; max = Math.Max(max, v); min = Math.Min(min, v); }
            Assert.AreEqual(w.windMs, s / n, w.windMs * 0.15);
            Assert.Greater(max, w.windMs * 1.15); Assert.GreaterOrEqual(min, 0.0);
            var ruhig = Wetter.Ziel(WetterArt.Nebel);
            Assert.AreEqual(ruhig.windMs, WetterZustand.Boe(ruhig, 123.4), 1e-5);   // ohne Boeigkeit gleichmaessig
        }

        [Test]
        public void Wetter_Oberflaeche_nass_dunkler_und_glaenzender()
        {
            WetterZustand.Oberflaeche(Wetter.Ziel(WetterArt.Sonnig), out float a0, out float g0, out float p0);
            var nass = Wetter.Ziel(WetterArt.StarkerRegen);
            WetterZustand.Oberflaeche(nass, out float a1, out float g1, out float p1);
            Assert.AreEqual(1f, a0, 1e-6f); Assert.Less(a1, 0.6f); Assert.Greater(g1, g0 + 0.5f); Assert.Greater(p1, p0);
        }

        [Test]
        public void Wetter_Automatik_deterministisch_und_ohne_Schnee_im_Sommer()
        {
            var a = new WetterAutomatik(42); var b = new WetterAutomatik(42);
            var art = WetterArt.Sonnig; double t = 0; var folge = new List<WetterArt>(); var folgeB = new List<WetterArt>();
            for (int i = 0; i < 400; i++)
            {
                t += 60;
                var n = a.Pruefe(t, art, false); var n2 = b.Pruefe(t, art, false);
                Assert.AreEqual(n, n2);
                if (n.HasValue) { art = n.Value; folge.Add(art); }
            }
            Assert.Greater(folge.Count, 8); Assert.IsFalse(folge.Contains(WetterArt.Schnee));
            Assert.Greater(new HashSet<WetterArt>(folge).Count, 3);
            // im Winter darf Schnee vorkommen
            var w = new WetterAutomatik(7); art = WetterArt.StarkBewoelkt; bool schnee = false; t = 0;
            for (int i = 0; i < 20000 && !schnee; i++) { t += 60; var n = w.Pruefe(t, art, true); if (n.HasValue) { art = n.Value; schnee |= art == WetterArt.Schnee; } }
            Assert.IsTrue(schnee);
        }

        // ---- Umgebungsklang ----

        [Test]
        public void Klang_Voegel_Morgenchor_Tag_und_Nacht()
        {
            var klar = Wetter.Ziel(WetterArt.Sonnig);
            float nacht = Klang.VogelRate(-20f, false, klar, 5);
            float chor = Klang.VogelRate(-2f, true, klar, 5);
            float mittag = Klang.VogelRate(50f, true, klar, 5);
            float abend = Klang.VogelRate(3f, false, klar, 5);
            Assert.AreEqual(0f, nacht);
            Assert.Greater(chor, mittag * 2f); Assert.Greater(mittag, 1f); Assert.Greater(abend, mittag * 0.9f);
            Assert.Less(Klang.VogelRate(50f, true, klar, 1), mittag * 0.5f, "Winter ruhiger");
            Assert.Less(Klang.VogelRate(50f, true, Wetter.Ziel(WetterArt.StarkerRegen), 5), mittag * 0.1f);
            Assert.Less(Klang.VogelRate(50f, true, Wetter.Ziel(WetterArt.Wind), 5), mittag * 0.5f);
        }

        [Test]
        public void Klang_Verkehr_und_Stadt_nach_Uhrzeit()
        {
            Assert.Less(Klang.VerkehrsPlan(3.0), Klang.VerkehrsPlan(8.0) * 0.2f);
            Assert.Greater(Klang.VerkehrsPlan(17.5), 0.95f);
            Assert.Less(Klang.StadtPlan(3.0), 0.1f); Assert.Greater(Klang.StadtPlan(12.5), 0.9f);
            for (double h = 0; h <= 24; h += 0.1) { Assert.That(Klang.VerkehrsPlan(h), Is.InRange(0f, 1.01f)); Assert.That(Klang.StadtPlan(h), Is.InRange(0f, 1.01f)); }
            Assert.AreEqual(Klang.VerkehrsPlan(0.0), Klang.VerkehrsPlan(24.0), 1e-5f);
        }

        static KlangEingabe Ein(WetterArt wa, double stunden, KlangZone z, float hoehe = 30f, int monat = 5)
        {
            var w = Wetter.Ziel(wa);
            return new KlangEingabe { sonnenHoehe = hoehe, steigend = true, stunden = stunden, monat = monat, wetter = w, windJetzt = w.windMs, zone = z };
        }

        [Test]
        public void Klang_Mischung_Wetter_und_Zone()
        {
            var still = Klang.Berechne(Ein(WetterArt.Sonnig, 12.0, KlangZone.Freifeld));
            var sturm = Klang.Berechne(Ein(WetterArt.Wind, 12.0, KlangZone.Freifeld));
            var regen = Klang.Berechne(Ein(WetterArt.StarkerRegen, 12.0, KlangZone.Freifeld));
            var leicht = Klang.Berechne(Ein(WetterArt.LeichterRegen, 12.0, KlangZone.Freifeld));
            Assert.Greater(sturm.wind, still.wind + 0.4f); Assert.Greater(sturm.blaetter, still.blaetter);
            Assert.AreEqual(0f, still.regenLeicht + still.regenStark);
            Assert.Greater(regen.regenStark, 0.9f); Assert.Greater(leicht.regenLeicht, 0.5f); Assert.Less(leicht.regenStark, 0.1f);
            Assert.Less(regen.stadt, still.stadt); Assert.Greater(regen.verkehr, 0f);
            var gasse = Klang.Berechne(Ein(WetterArt.Wind, 12.0, KlangZone.Gasse));
            Assert.Less(gasse.wind, sturm.wind * 0.5f); Assert.Greater(gasse.stadt, 0f);
            var wasser = Klang.Berechne(Ein(WetterArt.Sonnig, 12.0, KlangZone.Wasser));
            Assert.Less(wasser.stadt, still.stadt * 0.5f); Assert.GreaterOrEqual(wasser.rhein, still.rhein);
            var nacht = Klang.Berechne(Ein(WetterArt.Sonnig, 3.0, KlangZone.Freifeld, -30f));
            Assert.Less(nacht.stadt, 0.1f); Assert.AreEqual(0f, nacht.vogelRufeProMinute);
        }

        [Test]
        public void Klang_Zonen_aus_Freiraum_und_Wasserabstand()
        {
            Assert.AreEqual(KlangZone.Gasse, Klang.ZoneAus(7f, 300f));
            Assert.AreEqual(KlangZone.Platz, Klang.ZoneAus(60f, 300f));
            Assert.AreEqual(KlangZone.Freifeld, Klang.ZoneAus(22f, 300f));
            Assert.AreEqual(KlangZone.Wasser, Klang.ZoneAus(7f, 10f));
            Assert.AreEqual(10f, Klang.MittlereFreiheit(new float[] { 5, 15, 10, 10 }, 80f), 1e-4f);
            Assert.AreEqual(80f, Klang.MittlereFreiheit(new float[] { 0, 0 }, 80f), 1e-4f);
            Assert.AreEqual("Alley", Klang.HallFuer(KlangZone.Gasse).preset);
            Assert.AreEqual("City", Klang.HallFuer(KlangZone.Platz).preset);
            foreach (KlangZone z in Enum.GetValues(typeof(KlangZone))) { var h = Klang.HallFuer(z); Assert.Greater(h.maxDistanz, h.minDistanz); }
            Assert.Greater(Klang.HallFuer(KlangZone.Gasse).mix, Klang.HallFuer(KlangZone.Freifeld).mix);
        }

        [Test]
        public void Klang_Geometrie_naechster_Punkt_auf_Linie()
        {
            var linie = new float[] { 0, 0, 100, 0, 100, 100 };
            float d = Klang.NaechsterAufLinie(linie, 50f, 30f, out float qx, out float qz);
            Assert.AreEqual(30f, d, 1e-4f); Assert.AreEqual(50f, qx, 1e-4f); Assert.AreEqual(0f, qz, 1e-4f);
            d = Klang.NaechsterAufLinie(linie, 130f, 50f, out qx, out qz);
            Assert.AreEqual(30f, d, 1e-4f); Assert.AreEqual(100f, qx, 1e-4f); Assert.AreEqual(50f, qz, 1e-4f);
            d = Klang.NaechsterAufLinie(linie, -20f, -20f, out qx, out qz);      // vor dem Anfang: Endpunkt
            Assert.AreEqual(Math.Sqrt(800), d, 1e-3f); Assert.AreEqual(0f, qx);
            Assert.AreEqual(5f, Klang.NaechsterPunkt(new float[] { 10, 0, 30, 40 }, 5f, 0f, out qx, out qz), 1e-4f);
        }

        [Test]
        public void Klang_Daten_Lage_plausibel()
        {
            foreach (var arr in new[] { KlangDaten.RheinLinie, KlangDaten.MoselLinie, KlangDaten.SeilbahnLinie, KlangDaten.VerkehrPunkte, KlangDaten.GassenZentren })
            {
                Assert.AreEqual(0, arr.Length % 2); Assert.Greater(arr.Length, 4);
                for (int i = 0; i < arr.Length; i += 2) { Assert.That(arr[i], Is.InRange(-1405f, 1000f)); Assert.That(arr[i + 1], Is.InRange(-1405f, 900f)); }
            }
            // Deutsches Eck (0, 20) liegt an Rhein und Mosel
            Assert.Less(Klang.NaechsterAufLinie(KlangDaten.MoselLinie, 0f, 20f, out _, out _), 60f);
            Assert.Less(Klang.NaechsterAufLinie(KlangDaten.RheinLinie, 0f, 20f, out _, out _), 200f);
            // Der Rhein fliesst von Sued (kleines z) nach Nord (grosses z)
            var r = KlangDaten.RheinLinie;
            for (int i = 3; i < r.Length; i += 2) Assert.Greater(r[i], r[i - 2]);
            foreach (var k in KlangOrte.Kirchen) { Assert.That(k.x, Is.InRange(-1405f, 1000f)); Assert.Greater(k.tonHz, 100f); Assert.That(k.versatz, Is.InRange(0f, 12f)); }
            Assert.AreEqual(6, KlangOrte.Kirchen.Length);
            // die Seilbahnstationen liegen an den bekannten Orten
            Assert.AreEqual(-102f, KlangDaten.SeilbahnLinie[0], 1f); Assert.AreEqual(638f, KlangDaten.SeilbahnLinie[KlangDaten.SeilbahnLinie.Length - 2], 1f);
            // Seilbahn-Talstation ist nah am Rhein
            Assert.Less(Klang.NaechsterAufLinie(KlangDaten.RheinLinie, -102f, -300f, out _, out _), 250f);
        }

        [Test]
        public void Klang_Glockenschlag_nach_Uhrzeit()
        {
            Assert.AreEqual(12, Glocken.Schlaege(11.999, 12.001));
            Assert.AreEqual(1, Glocken.Schlaege(12.999, 13.001));
            Assert.AreEqual(3, Glocken.Schlaege(14.999, 15.001));
            Assert.AreEqual(12, Glocken.Schlaege(23.999, 0.001));          // Mitternacht mit Umbruch
            Assert.AreEqual(12, Glocken.Schlaege(0.0 - 0.001 + 24.0, 0.001));
            Assert.AreEqual(1, Glocken.Schlaege(13.499, 13.501), "halbe Stunde: ein Schlag");
            Assert.AreEqual(0, Glocken.Schlaege(13.1, 13.2));
            Assert.AreEqual(0, Glocken.Schlaege(8.0, 11.0), "Sprung im Menue schlaegt nicht");
            Assert.AreEqual(0, Glocken.Schlaege(12.001, 12.0005), "rueckwaerts nicht");
            Assert.AreEqual(10, Glocken.Schlaege(9.9999, 10.0001));
            // Ueber einen ganzen Tag in 1-s-Schritten bei Echtzeit: 24 volle Stunden und 24 halbe
            int voll = 0, halb = 0; double t = 0;
            for (int s = 0; s < 86400; s++) { double n = t + 1.0 / 3600.0; int k = Glocken.Schlaege(t, n % 24.0 < t ? n : n, 0.05); if (k > 0) { if (Math.Abs((n * 2) % 2) < 0.01 && k != 1) voll++; else if (k == 1) halb++; } t = n % 24.0; }
            Assert.GreaterOrEqual(halb, 24); Assert.GreaterOrEqual(voll, 21);
        }

        [Test]
        public void Klang_Glocken_summe_ueber_den_Tag()
        {
            int summe = 0; double t = 0.0;
            for (int s = 0; s < 86400; s++) { double n = t + 1.0 / 3600.0; summe += Glocken.Schlaege(t, n); t = n >= 24.0 ? n - 24.0 : n; }
            // 2 x (1+...+12) = 156 volle Schlaege plus 24 halbe = 180
            Assert.AreEqual(180, summe);
        }

        [Test]
        public void Klang_Vogelplaner_Poisson_und_Abwechslung()
        {
            var p = new VogelPlaner(5);
            double s = 0; int n = 4000;
            for (int i = 0; i < n; i++) s += p.Wartezeit(6f);
            Assert.AreEqual(10.0, s / n, 1.0);                      // 6 Rufe je Minute = alle 10 s
            Assert.Greater(p.Wartezeit(0f), 19.0);
            var a = new VogelPlaner(9); var b = new VogelPlaner(9); var c = new VogelPlaner(10);
            var arten = new HashSet<VogelArt>(); var varianten = new HashSet<int>(); bool gleich = true, anders = false;
            for (int i = 0; i < 300; i++)
            {
                var ra = a.Wuerfeln(-2f, true, 5, false); var rb = b.Wuerfeln(-2f, true, 5, false); var rc = c.Wuerfeln(-2f, true, 5, false);
                gleich &= ra.art == rb.art && ra.variante == rb.variante && ra.azimut == rb.azimut;
                anders |= ra.art != rc.art || ra.variante != rc.variante;
                arten.Add(ra.art); if (ra.art == VogelArt.Amsel) varianten.Add(ra.variante);
                Assert.That(ra.entfernung, Is.InRange(12f, 103f)); Assert.That(ra.tonhoehe, Is.InRange(0.93f, 1.07f)); Assert.Less(ra.variante, VogelPlaner.Varianten[(int)ra.art]);
            }
            Assert.IsTrue(gleich); Assert.IsTrue(anders);
            Assert.GreaterOrEqual(arten.Count, 5); Assert.GreaterOrEqual(varianten.Count, 5);
            // Moewen vor allem am Wasser
            int mAmWasser = 0, mLand = 0; var q = new VogelPlaner(3);
            for (int i = 0; i < 2000; i++) { if (q.Wuerfeln(30f, true, 6, true).art == VogelArt.Moewe) mAmWasser++; if (q.Wuerfeln(30f, true, 6, false).art == VogelArt.Moewe) mLand++; }
            Assert.Greater(mAmWasser, mLand * 3);
        }

        [Test]
        public void Klang_Vogelplaner_Schritt_liefert_Rufe_im_Takt()
        {
            var p = new VogelPlaner(11); int rufe = 0;
            for (int i = 0; i < 6000; i++) if (p.Schritt(0.1, 12f, 20f, true, 5, false, out var r)) { rufe++; Assert.IsTrue(r.lautstaerke > 0f); }
            Assert.That(rufe, Is.InRange(100, 140));                // 600 s bei 12 je Minute = 120
            var q = new VogelPlaner(11); int still = 0;
            for (int i = 0; i < 6000; i++) if (q.Schritt(0.1, 0f, -20f, false, 5, false, out _)) still++;
            Assert.AreEqual(0, still);
        }

        [Test]
        public void Klang_Linie_Bogenlaenge()
        {
            var l = new Linie(new float[] { 0, 0, 100, 0, 100, 100 });
            Assert.AreEqual(200f, l.Laenge, 1e-4f);
            l.Bei(50f, out float x, out float z); Assert.AreEqual(50f, x, 1e-4f); Assert.AreEqual(0f, z, 1e-4f);
            l.Bei(150f, out x, out z); Assert.AreEqual(100f, x, 1e-4f); Assert.AreEqual(50f, z, 1e-4f);
            l.Bei(-5f, out x, out z); Assert.AreEqual(0f, x); l.Bei(999f, out x, out z); Assert.AreEqual(100f, z);
            float d = l.Naechster(130f, 50f, out float s, out float qx, out float qz);
            Assert.AreEqual(30f, d, 1e-4f); Assert.AreEqual(150f, s, 1e-3f); Assert.AreEqual(100f, qx, 1e-4f);
            // der Rhein ist als Linie lang und durchgehend
            var rhein = new Linie(KlangDaten.RheinLinie);
            Assert.Greater(rhein.Laenge, 2000f);
            d = rhein.Naechster(0f, 20f, out s, out _, out _);
            Assert.Less(d, 200f);
            rhein.Bei(s, out x, out z); Assert.AreEqual(KlangDaten.RheinLinie.Length > 0, true);
        }
    }
}
