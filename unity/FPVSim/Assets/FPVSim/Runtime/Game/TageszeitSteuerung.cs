using System;
using System.Reflection;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Bindet den Tageszeit- und Wetter-Kern (Core/Sonnenstand, Tageszeit, Wetter) an Unity an. Ist aus, bleibt alles wie bisher (Tag/Nacht mit N, Menue Grafik).
    /// Ist sie an (Menue "Tageszeit"), laufen Uhr und Datum, die Sonne steht nach dem Sonnenstand von Koblenz, und das Tag-/Nacht-Umschalten folgt der Sonnenhoehe.
    /// Die Sonne geht ueber <c>Look.SetSun(Hoehe, Richtung des Lichts)</c> (Agent grafik); fehlt diese Methode im Stand, dreht ein Rueckfall nur das Sonnenlicht.
    /// Jeder Fehler wird einmal ins Log geschrieben und schaltet die Steuerung nach fuenf Fehlern ab; das Spiel laeuft dann wie vorher.
    /// Das Wetter ist hier nur Daten: Klang und Licht lesen es, die Darstellung (Wolken, Regen, Pfuetzen) kommt spaeter.
    /// </summary>
    public sealed class TageszeitSteuerung : MonoBehaviour
    {
        public static TageszeitSteuerung Instance { get; private set; }

        /// <summary>Steuerung eingeschaltet (nur fuer diese Sitzung).</summary>
        public bool Aktiv { get; private set; }
        public TageszeitZustand Zeit;
        public WetterZustand Wetter;
        public bool WetterAutomatik;
        public LichtWerte Licht { get; private set; }

        WetterAutomatik automatik;
        int fehler;
        float naechsteAnwendung;
        bool gesetzteNacht;
        bool nachtErkannt;
        MethodInfo setSun;
        bool setSunGesucht;
        // Rueckfall: Sonnenlicht selbst drehen
        Light sonne; Quaternion sonneRot0; float sonneIntensitaet0; Color sonneFarbe0; bool sonneMerken;

        /// <summary>Erzeugt die Steuerung auf dem Spielobjekt (fehlerfest: bei einem Fehler gibt es sie nicht, das Spiel laeuft weiter).</summary>
        public static TageszeitSteuerung Erzeugen(GameObject host)
        {
            try
            {
                if (Instance != null) return Instance;
                var s = host.AddComponent<TageszeitSteuerung>();
                return s;
            }
            catch (Exception e) { Debug.LogWarning("Tageszeit nicht gestartet: " + e.Message); return null; }
        }

        void Awake()
        {
            try
            {
                Instance = this;
                var jetzt = DateTime.Now;
                Zeit = new TageszeitZustand(jetzt.Date, jetzt.TimeOfDay.TotalHours) { zeitraffer = 1.0 };
                Wetter = new WetterZustand(WetterArt.Sonnig);
                automatik = new WetterAutomatik(jetzt.DayOfYear * 97 + jetzt.Hour);
                Licht = Zeit.Licht(Wetter.jetzt);
            }
            catch (Exception e) { Fehler(e); }
        }

        void OnDestroy()
        {
            if (Instance == this) { SonneZuruecksetzen(); Instance = null; }
        }

        void Fehler(Exception e)
        {
            fehler++;
            if (fehler == 1) Debug.LogWarning("Tageszeit: " + e);
            if (fehler >= 5 && Aktiv) { Debug.LogWarning("Tageszeit abgeschaltet nach wiederholten Fehlern."); Ausschalten(); }
        }

        // ---------- Bedienung (Menue) ----------

        public void Einschalten()
        {
            if (Aktiv) return;
            try
            {
                Aktiv = true;
                var jetzt = DateTime.Now;
                Zeit.Setze(jetzt.Date, jetzt.TimeOfDay.TotalHours);
                nachtErkannt = false;
                Anwenden(true);
            }
            catch (Exception e) { Aktiv = false; Fehler(e); }
        }

        public void Ausschalten()
        {
            if (!Aktiv) return;
            Aktiv = false;
            try { SonneZuruecksetzen(); } catch (Exception e) { Debug.LogWarning("Tageszeit aus: " + e.Message); }
        }

        public void SetzeUhrzeit(double stunden) { if (Zeit == null) return; Zeit.Setze(Zeit.datum, stunden); if (Aktiv) Anwenden(true); }
        public void SetzeTag(int tagImJahr)
        {
            if (Zeit == null) return;
            var d = new DateTime(Zeit.datum.Year, 1, 1).AddDays(Mathf.Clamp(tagImJahr, 1, 365) - 1);
            Zeit.Setze(d, Zeit.stunden); if (Aktiv) Anwenden(true);
        }
        public void SetzeZeitraffer(double faktor) { if (Zeit != null) Zeit.zeitraffer = faktor; }
        public void SetzeWetter(WetterArt a, bool sofort)
        {
            if (Wetter == null) return;
            if (sofort) Wetter.Sofort(a, Wetter.jetzt.windRichtung); else Wetter.Wechsle(a, 60f);
            if (Aktiv) Anwenden(true);
        }

        /// <summary>Uhrzeit fuer den Klang: laeuft die Steuerung, die Uhr; sonst ein fester Wert nach Tag/Nacht (mittags oder nachts), damit nichts "schlaegt".</summary>
        public double KlangStunden => Aktiv && Zeit != null ? Zeit.stunden : (Look.Night ? 1.0 : 12.5);
        public int KlangMonat => Zeit != null ? Zeit.datum.Month : 6;
        public double KlangZeitraffer => Aktiv && Zeit != null ? Zeit.zeitraffer : 0.0;
        public float KlangSonnenHoehe => Aktiv ? Licht.sonnenHoehe : (Look.Night ? -30f : 40f);
        public bool KlangSteigend => Aktiv && Zeit != null ? Zeit.Steigend : true;
        public WetterParameter KlangWetter => Wetter != null ? Wetter.jetzt : Wetter_Ruhig;
        static readonly WetterParameter Wetter_Ruhig = FPVSim.Core.Wetter.Ziel(WetterArt.Sonnig);

        // ---------- Lauf ----------

        void Update()
        {
            if (Zeit == null || Wetter == null) return;
            try
            {
                float dt = Time.deltaTime;
                if (dt > 0f)
                {
                    Wetter.Fortschritt(dt);
                    if (WetterAutomatik && Aktiv)
                    {
                        var neu = automatik.Pruefe(Wetter.zeit, Wetter.art, Zeit.datum.Month >= 12 || Zeit.datum.Month <= 2);
                        if (neu.HasValue) Wetter.Wechsle(neu.Value, 120f);
                    }
                }
                if (!Aktiv) return;
                // N im Spiel: wer von Hand zwischen Tag und Nacht umschaltet, setzt die Uhr auf Mittag oder spaete Nacht
                if (nachtErkannt && Look.Night != gesetzteNacht)
                {
                    Zeit.Setze(Zeit.datum, Look.Night ? 23.0 : 12.0);
                    Anwenden(true);
                    return;
                }
                if (dt <= 0f) return;
                Zeit.Fortschritt(dt);
                if (Time.unscaledTime >= naechsteAnwendung) Anwenden(false);
            }
            catch (Exception e) { Fehler(e); }
        }

        void Anwenden(bool sofort)
        {
            naechsteAnwendung = Time.unscaledTime + (Zeit.zeitraffer >= 600.0 ? 0.1f : 0.25f);
            Licht = Zeit.Licht(Wetter.jetzt);
            float h = Licht.sonnenHoehe;
            bool nacht = Look.Night ? h < -1.5f : h < -3.5f;       // kleine Hysterese, damit es in der Daemmerung nicht flackert
            if (nacht != Look.Night) Look.SetNight(nacht, false);
            gesetzteNacht = Look.Night; nachtErkannt = true;
            SonneSetzen(Licht);
        }

        void SonneSetzen(LichtWerte l)
        {
            float yaw = Mathf.Repeat(l.sonnenRichtung + 180f, 360f);      // Richtung, in die das Licht laeuft
            if (!setSunGesucht)
            {
                setSunGesucht = true;
                setSun = typeof(Look).GetMethod("SetSun", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(float), typeof(float) }, null);
            }
            if (setSun != null) { setSun.Invoke(null, new object[] { l.sonnenHoehe, yaw }); return; }
            // Rueckfall (Stand ohne Look.SetSun): nur die Richtung, Farbe und Staerke des Sonnenlichts, am Tag
            if (Look.Night) return;
            if (sonne == null) sonne = RenderSettings.sun;
            if (sonne == null) return;
            if (!sonneMerken) { sonneRot0 = sonne.transform.rotation; sonneIntensitaet0 = sonne.intensity; sonneFarbe0 = sonne.color; sonneMerken = true; }
            sonne.transform.rotation = Quaternion.Euler(Mathf.Max(l.sonnenHoehe, 1f), yaw, 0f);
            float bezug = Mathf.Max(0.1f, Tageszeit.DirekteStaerke(47.9f));
            sonne.intensity = sonneIntensitaet0 * Mathf.Clamp(l.sonnenIntensitaet / bezug, 0.05f, 1.3f);
            sonne.color = new Color(l.sonnenFarbe.r, l.sonnenFarbe.g, l.sonnenFarbe.b);
        }

        void SonneZuruecksetzen()
        {
            if (sonne != null && sonneMerken)
            {
                sonne.transform.rotation = sonneRot0; sonne.intensity = sonneIntensitaet0; sonne.color = sonneFarbe0;
            }
            sonneMerken = false;
            if (setSun != null) { try { setSun.Invoke(null, new object[] { 47.9f, -35f }); } catch (Exception) { } }     // Panoramasonne wie vorher (Look.PanoramaSunElevation/Yaw)
        }
    }
}
