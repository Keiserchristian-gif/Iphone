using System;
using System.Collections.Generic;
using FPVSim.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPVSim.Game
{
    /// <summary>
    /// Raeumliche Soundkulisse (Auftrag Abschnitt 24): Rhein und Mosel, Wind, Blaetter, Voegel, Verkehr in der Ferne, Stadtgemurmel, Kirchenglocken
    /// (Stundenschlag nach der Uhr der Tageszeit), Seilbahn, Regen und Schiffe. Alle Klaenge sind selbst synthetisiert (tools/umgebungsklang/synth.py, CC0) und liegen
    /// als Vorbis unter Resources/Umgebung. Was wo liegt, steht in Core/KlangDaten.cs (aus den Stadtdaten); was wann zu hoeren ist, in Core/Klang.cs (getestet).
    /// Fluesse, Strassen, Seilbahn: je eine 3D-Quelle, die dem naechsten Punkt der Linie folgt. Plaetze und Gassen: AudioReverbZone mit eigenem Hall (Gasse = Alley,
    /// Platz = City, Wasser = Mountains), dazu aendern sich die Mischung (Gasse daempft Wind und Wasser) und die Zone aus Strahlen ringsum.
    /// Dauerbetten gibt es in zwei teilerfremden Laengen (A/B) mit zufaelligem Start und leicht verschiedener Tonhoehe: keine hoerbare Wiederholung.
    /// Die Drohne verdraengt sich nichts: alle Quellen haben niedrige Prioritaet (hoher Wert), stille Quellen werden gestoppt, <see cref="DrohnenPegel"/> senkt die Kulisse.
    /// Fehlerfest: jeder Fehler wird einmal geloggt, nach fuenf Fehlern ist die Kulisse still und das Spiel laeuft weiter. Aus mit -noAmbient oder im Batchmodus.
    /// </summary>
    public sealed class Umgebung : MonoBehaviour
    {
        public static Umgebung Instance { get; private set; }

        const string KVolume = "fpvsim.umgebung";
        /// <summary>Lautstaerke der Umgebung 0 bis 1 (Menue "Tageszeit", Regler "Umgebung").</summary>
        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KVolume, 0.7f));
            set => PlayerPrefs.SetFloat(KVolume, Mathf.Clamp01(value));
        }
        /// <summary>Wie laut die Drohne gerade ist (0 bis 1); der Drohnenton setzt das, die Kulisse tritt dann bis zu 30 Prozent zurueck.</summary>
        public static float DrohnenPegel;

        public bool Laeuft { get; private set; }
        public KlangZone Zone { get; private set; } = KlangZone.Freifeld;
        public KlangMix Mix { get; private set; }

        Transform hoerer;
        bool stadt;                                   // Karte Koblenz (Lagedaten gelten nur dort)
        int fehler;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly HashSet<string> fehlend = new HashSet<string>();

        // Linien
        Linie rheinLinie, moselLinie, seilLinie;
        float[] verkehrPunkte, stadtPunkte;

        // Betten (Dauerklang)
        sealed class Bett
        {
            public string name; public AudioSource a, b; public float basis = 1f, ziel, gain, maxD = 0f, seed;
            public Transform folgt;                 // bewegte Quelle (Elternobjekt beider Layer), sonst 2D
            public bool Gueltig => a != null || b != null;
        }
        Bett rhein, mosel, wind, blaetter, verkehr, stadtBett, regenLeicht, regenStark, seilMotorTal, seilMotorBerg, seilSeil;
        readonly List<Bett> alle = new List<Bett>();

        // Voegel
        AudioSource[] vogelQuellen;
        VogelPlaner planer;

        // Glocken
        AudioSource[] glocken;
        struct Schlag { public float zeit; public int kirche; }
        readonly List<Schlag> schlaege = new List<Schlag>();
        double letzteStunden = -1.0;

        // Schiff
        AudioSource schiffMotor, schiffHorn;
        Transform schiffT;
        float schiffS, schiffRichtung, schiffEnde, schiffNahS; bool schiffAktiv, schiffHupte;
        float naechstesSchiff = 40f;

        // Zonen
        float zoneZeit; KlangZone zoneKandidat; int zoneZaehler;
        readonly RaycastHit[] treffer = new RaycastHit[6];
        readonly List<float> strahlen = new List<float>(8);
        float mixZeit;
        float wasserAbstand = 999f;
        System.Random zufall = new System.Random(2026);

        /// <summary>Erzeugt die Kulisse (fehlerfest). Gibt null zurueck, wenn sie aus ist oder nicht starten konnte.</summary>
        public static Umgebung Erzeugen(GameObject host, Transform hoerer)
        {
            try
            {
                if (Instance != null) return Instance;
                if (Application.isBatchMode) return null;
                foreach (var a in Environment.GetCommandLineArgs()) if (a == "-noAmbient") return null;
                var go = new GameObject("Umgebung");
                go.transform.SetParent(host.transform, false);
                var u = go.AddComponent<Umgebung>();
                u.hoerer = hoerer;
                u.Aufbauen();
                return u;
            }
            catch (Exception e) { Debug.LogWarning("Umgebung nicht gestartet: " + e); return null; }
        }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ------------------------------------------------------------ Aufbau

        AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            c = Resources.Load<AudioClip>("Umgebung/" + name);
            if (c == null && fehlend.Add(name)) Debug.LogWarning("Umgebung: Klang fehlt: Resources/Umgebung/" + name);
            clips[name] = c;
            return c;
        }

        AudioSource Quelle(Transform parent, string clip, bool loop, bool dreiD, float min, float max, int prio, float pitch = 1f)
        {
            var c = Clip(clip);
            if (c == null) return null;
            var go = new GameObject(clip);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.loop = loop; s.playOnAwake = false; s.volume = 0f; s.pitch = pitch;
            s.priority = prio;                         // 0 am wichtigsten, 256 am unwichtigsten; die Drohne liegt darunter (Standard 128 und weniger)
            s.dopplerLevel = 0f;                       // folgende Quellen springen sonst in der Tonhoehe
            s.spatialBlend = dreiD ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = min; s.maxDistance = max;
            s.spread = dreiD ? 60f : 0f;
            s.reverbZoneMix = dreiD ? 1f : 0.5f;
            return s;
        }

        Bett MacheBett(string basisName, bool dreiD, float min, float max, float basis, int prio = 200, string nurName = null)
        {
            var b = new Bett { name = basisName, basis = basis, seed = (float)zufall.NextDouble() * 100f, maxD = dreiD ? max : 0f };
            var root = new GameObject("Bett_" + basisName).transform;
            root.SetParent(transform, false);
            if (dreiD) b.folgt = root;
            string na = nurName ?? basisName + "_a", nb = nurName != null ? null : basisName + "_b";
            b.a = Quelle(root, na, true, dreiD, min, max, prio, 0.985f + (float)zufall.NextDouble() * 0.03f);
            if (nb != null) b.b = Quelle(root, nb, true, dreiD, min, max, prio, 0.985f + (float)zufall.NextDouble() * 0.03f);
            alle.Add(b);
            return b;
        }

        void Aufbauen()
        {
            stadt = SceneManager.GetActiveScene().name == "Koblenz";
            planer = new VogelPlaner(Environment.TickCount);
            rheinLinie = new Linie(KlangDaten.RheinLinie); moselLinie = new Linie(KlangDaten.MoselLinie); seilLinie = new Linie(KlangDaten.SeilbahnLinie);
            verkehrPunkte = KlangDaten.VerkehrPunkte;
            var sp = new List<float>();
            foreach (var p in KlangOrte.Plaetze) { sp.Add(p.x); sp.Add(p.z); }
            var g = KlangDaten.GassenZentren; for (int i = 0; i < g.Length; i++) sp.Add(g[i]);
            stadtPunkte = sp.ToArray();

            wind = MacheBett("wind", false, 1, 50, 0.9f, 190);
            blaetter = MacheBett("blaetter", false, 1, 50, 0.6f, 200);
            regenLeicht = MacheBett("regen_leicht", false, 1, 50, 0.8f, 180);
            regenStark = MacheBett("regen_stark", false, 1, 50, 1.0f, 180);
            if (stadt)
            {
                rhein = MacheBett("wasser_rhein", true, 70f, 1000f, 1.0f, 170);
                mosel = MacheBett("wasser_mosel", true, 40f, 700f, 0.85f, 170);
                verkehr = MacheBett("verkehr", true, 40f, 900f, 0.8f, 200);
                stadtBett = MacheBett("stadt", true, 25f, 380f, 0.9f, 190);
                seilMotorTal = MacheBett("seilbahn_motor", true, 12f, 220f, 0.6f, 190, "seilbahn_motor");
                seilMotorBerg = MacheBett("seilbahn_motor", true, 12f, 220f, 0.6f, 190, "seilbahn_motor");
                seilSeil = MacheBett("seilbahn_seil", true, 15f, 260f, 0.5f, 190, "seilbahn_seil");
                // Stationen: feste Orte (Quellen der Station auf Seilhoehe)
                seilMotorTal.folgt.position = new Vector3(KlangDaten.SeilbahnLinie[0], 10f, KlangDaten.SeilbahnLinie[1]);
                int n = KlangDaten.SeilbahnLinie.Length;
                seilMotorBerg.folgt.position = new Vector3(KlangDaten.SeilbahnLinie[n - 2], 118f, KlangDaten.SeilbahnLinie[n - 1]);
                BauHallzonen();
                BauGlocken();
                BauSchiff();
            }
            BauVoegel();
            Laeuft = true;
        }

        void BauVoegel()
        {
            vogelQuellen = new AudioSource[6];
            var root = new GameObject("Voegel").transform; root.SetParent(transform, false);
            for (int i = 0; i < vogelQuellen.Length; i++)
            {
                var go = new GameObject("V" + i); go.transform.SetParent(root, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = false; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 6f; s.maxDistance = 160f; s.dopplerLevel = 0f; s.priority = 200; s.reverbZoneMix = 1f;
                vogelQuellen[i] = s;
            }
        }

        void BauGlocken()
        {
            glocken = new AudioSource[KlangOrte.Kirchen.Length];
            var root = new GameObject("Glocken").transform; root.SetParent(transform, false);
            for (int i = 0; i < glocken.Length; i++)
            {
                var k = KlangOrte.Kirchen[i];
                var s = Quelle(root, "glocke_" + k.klangIndex, false, true, 80f, 2500f, 150, k.tonHz / KlangOrte.GlockenGrundHz[k.klangIndex]);
                if (s == null) continue;
                s.transform.position = new Vector3(k.x, 45f, k.z);       // Glockenstuhl hoch im Turm
                s.name = "Glocke " + k.name;
                glocken[i] = s;
            }
        }

        void BauSchiff()
        {
            var root = new GameObject("Schiff").transform; root.SetParent(transform, false);
            schiffT = root;
            schiffMotor = Quelle(root, "schiff_diesel", true, true, 25f, 800f, 175, 1f);
            schiffHorn = Quelle(root, "schiff_horn", false, true, 60f, 1500f, 160, 1f);
        }

        void BauHallzonen()
        {
            var root = new GameObject("Hallzonen").transform; root.SetParent(transform, false);
            Action<string, float, float, float, KlangZone> zone = (name, x, z, y, art) =>
            {
                var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.position = new Vector3(x, y, z);
                var rz = go.AddComponent<AudioReverbZone>();
                var h = Klang.HallFuer(art);
                try { rz.reverbPreset = (AudioReverbPreset)Enum.Parse(typeof(AudioReverbPreset), h.preset); } catch (Exception) { rz.reverbPreset = AudioReverbPreset.Generic; }
                rz.minDistance = h.minDistanz; rz.maxDistance = h.maxDistanz;
            };
            foreach (var p in KlangOrte.Plaetze)
            {
                // Plaetze: Radius des Platzes bestimmt die Zone
                var go = new GameObject("Platz " + p.name); go.transform.SetParent(root, false); go.transform.position = new Vector3(p.x, 8f, p.z);
                var rz = go.AddComponent<AudioReverbZone>(); rz.reverbPreset = AudioReverbPreset.City; rz.minDistance = p.radius * 0.8f; rz.maxDistance = p.radius * 1.6f;
            }
            var g = KlangDaten.GassenZentren;
            for (int i = 0; i + 1 < g.Length; i += 2) zone("Gasse " + (i / 2), g[i], g[i + 1], 8f, KlangZone.Gasse);
            foreach (var l in new[] { rheinLinie, moselLinie })
            {
                for (float s = 0; s < l.Laenge; s += 220f) { l.Bei(s, out float x, out float z); zone("Wasser", x, z, 3f, KlangZone.Wasser); }
            }
        }

        // ------------------------------------------------------------ Lauf

        void Update()
        {
            if (!Laeuft || hoerer == null) return;
            try
            {
                float dt = Time.unscaledDeltaTime;
                Vector3 hp = hoerer.position;
                mixZeit -= dt;
                if (mixZeit <= 0f) { mixZeit = 0.25f; MischungAktualisieren(hp); }
                BettenFuehren(hp, dt);
                VoegelFuehren(hp, dt);
                if (stadt) { GlockenFuehren(hp); SchiffFuehren(hp, dt); }
            }
            catch (Exception e)
            {
                fehler++;
                if (fehler == 1) Debug.LogWarning("Umgebung: " + e);
                if (fehler >= 5) { Debug.LogWarning("Umgebung abgeschaltet nach wiederholten Fehlern."); Stumm(); }
            }
        }

        void Stumm()
        {
            Laeuft = false;
            foreach (var s in GetComponentsInChildren<AudioSource>(true)) if (s != null) s.Stop();
        }

        void MischungAktualisieren(Vector3 hp)
        {
            var ts = TageszeitSteuerung.Instance;
            var w = ts != null ? ts.KlangWetter : Wetter_Standard;
            double stunden = ts != null ? ts.KlangStunden : 12.5;
            float boe = ts != null && ts.Wetter != null ? ts.Wetter.Boe(Time.unscaledTime) : w.windMs;
            // Zone
            if (stadt) ZoneAktualisieren(hp);
            var e = new KlangEingabe
            {
                sonnenHoehe = ts != null ? ts.KlangSonnenHoehe : 40f,
                steigend = ts == null || ts.KlangSteigend,
                stunden = stunden, monat = ts != null ? ts.KlangMonat : 6,
                wetter = w, windJetzt = boe, zone = Zone, baumdichte = 0f,
            };
            var m = Klang.Berechne(e);
            // Hoehe: oben mehr Wind, weniger Stadt (Drohnen ueber den Daechern)
            float hoch = Mathf.Clamp01((hp.y - 20f) / 120f);
            m.wind = Mathf.Clamp01(m.wind * (1f + 0.6f * hoch));
            m.stadt *= 1f - 0.5f * hoch;
            Mix = m;
            float d = m.daempfung;
            wind.ziel = m.wind * d; blaetter.ziel = m.blaetter * d;
            regenLeicht.ziel = m.regenLeicht; regenStark.ziel = m.regenStark;
            if (stadt)
            {
                rhein.ziel = m.rhein * d; mosel.ziel = m.mosel * d; verkehr.ziel = m.verkehr * d; stadtBett.ziel = m.stadt * d;
                seilMotorTal.ziel = m.seilbahn * d; seilMotorBerg.ziel = m.seilbahn * d; seilSeil.ziel = m.seilbahn * d;
            }
        }

        static readonly WetterParameter Wetter_Standard = FPVSim.Core.Wetter.Ziel(WetterArt.Sonnig);

        void ZoneAktualisieren(Vector3 hp)
        {
            zoneZeit -= 0.25f;
            if (zoneZeit > 0f) return;
            zoneZeit = 0.5f;
            strahlen.Clear();
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                int n = Physics.RaycastNonAlloc(hp, dir, treffer, 80f, ~0, QueryTriggerInteraction.Ignore);
                float best = 0f;
                for (int k = 0; k < n; k++)
                {
                    var h = treffer[k];
                    if (h.collider == null || h.collider.attachedRigidbody != null || h.distance < 0.8f) continue;      // Drohne, Autos: nicht die Gasse
                    if (best <= 0f || h.distance < best) best = h.distance;
                }
                strahlen.Add(best);
            }
            float frei = Klang.MittlereFreiheit(strahlen, 80f);
            float sr, qx, qz;
            float dr = rheinLinie.Naechster(hp.x, hp.z, out sr, out qx, out qz) - KlangOrte.RheinHalbBreite;
            float dm = moselLinie.Naechster(hp.x, hp.z, out sr, out qx, out qz) - KlangOrte.MoselHalbBreite;
            wasserAbstand = Mathf.Min(dr, dm);
            // Hoehe ueber den Daechern: offen
            if (hp.y > 45f) frei = 80f;
            var z = Klang.ZoneAus(frei, wasserAbstand);
            if (z == zoneKandidat) zoneZaehler++; else { zoneKandidat = z; zoneZaehler = 1; }
            if (zoneZaehler >= 2) Zone = z;
        }

        void BettenFuehren(Vector3 hp, float dt)
        {
            float master = Mathf.Pow(Volume, 1.6f) * (1f - 0.3f * Mathf.Clamp01(DrohnenPegel));
            float glatt = 1f - Mathf.Exp(-dt / 1.6f);
            float t = Time.unscaledTime;
            // Folgequellen auf die naechsten Punkte ihrer Linien setzen
            if (stadt)
            {
                Folge(rhein, rheinLinie, hp, 1f); Folge(mosel, moselLinie, hp, 1f);
                FolgePunkte(verkehr, verkehrPunkte, hp, 4f); FolgePunkte(stadtBett, stadtPunkte, hp, 6f);
                Folge(seilSeil, seilLinie, hp, 22f);
            }
            foreach (var b in alle)
            {
                if (!b.Gueltig) continue;
                b.gain += (b.ziel - b.gain) * glatt;
                float g = b.gain;
                if (b.folgt != null && b.maxD > 0f)
                {
                    float d = Vector3.Distance(hp, b.folgt.position);
                    g *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(b.maxD * 0.7f, b.maxD, d));       // ausserhalb der Reichweite ganz still und gestoppt
                }
                float lv = g * b.basis * master;
                float wa = 0.78f + 0.22f * Mathf.PerlinNoise(b.seed + t * 0.04f, 0.3f), wb = 0.78f + 0.22f * Mathf.PerlinNoise(b.seed + 40f + t * 0.05f, 0.7f);
                Setze(b.a, lv * wa, b.b != null ? 0.75f : 1f); Setze(b.b, lv * wb, 0.75f);
            }
        }

        static void Setze(AudioSource s, float v, float skal)
        {
            if (s == null) return;
            v *= skal;
            if (v < 0.003f) { if (s.isPlaying) s.Stop(); s.volume = 0f; return; }
            s.volume = Mathf.Clamp01(v);
            if (!s.isPlaying)
            {
                s.Play();
                if (s.clip != null && s.clip.length > 1f) s.time = (float)Startzufall.NextDouble() * s.clip.length * 0.98f;     // jeder Start an anderer Stelle
            }
        }
        static readonly System.Random Startzufall = new System.Random(Environment.TickCount);

        void Folge(Bett b, Linie l, Vector3 hp, float y)
        {
            if (b == null || b.folgt == null) return;
            l.Naechster(hp.x, hp.z, out _, out float qx, out float qz);
            Bewege(b.folgt, new Vector3(qx, y, qz));
        }

        void FolgePunkte(Bett b, float[] punkte, Vector3 hp, float y)
        {
            if (b == null || b.folgt == null) return;
            Klang.NaechsterPunkt(punkte, hp.x, hp.z, out float qx, out float qz);
            Bewege(b.folgt, new Vector3(qx, y, qz));
        }

        static void Bewege(Transform t, Vector3 ziel)
        {
            // grosse Spruenge (Punktwechsel) gleiten ueber etwa eine Sekunde, damit es nicht knackt
            t.position = Vector3.MoveTowards(t.position, ziel, Mathf.Max(40f, Vector3.Distance(t.position, ziel) * 3f) * Time.unscaledDeltaTime);
        }

        // ------------------------------------------------------------ Voegel

        static readonly string[] VogelNamen = { "amsel", "meise", "rotkehlchen", "taube", "kraehe", "moewe", "spatz", "zilpzalp" };

        void VoegelFuehren(Vector3 hp, float dt)
        {
            if (vogelQuellen == null) return;
            var ts = TageszeitSteuerung.Instance;
            float master = Mathf.Pow(Volume, 1.6f) * (1f - 0.3f * Mathf.Clamp01(DrohnenPegel));
            if (master < 0.003f) return;
            float h = ts != null ? ts.KlangSonnenHoehe : 40f;
            if (!planer.Schritt(dt, Mix.vogelRufeProMinute, h, ts == null || ts.KlangSteigend, ts != null ? ts.KlangMonat : 6, Zone == KlangZone.Wasser, out VogelRuf r)) return;
            AudioSource frei = null;
            foreach (var s in vogelQuellen) if (!s.isPlaying) { frei = s; break; }
            if (frei == null) return;
            var c = Clip("vogel_" + VogelNamen[(int)r.art] + "_" + r.variante);
            if (c == null) return;
            float az = r.azimut * Mathf.Deg2Rad;
            float y = Mathf.Max(3f, Mathf.Min(hp.y + 2f, r.hoehe));
            frei.transform.position = new Vector3(hp.x + Mathf.Sin(az) * r.entfernung, y, hp.z + Mathf.Cos(az) * r.entfernung);
            frei.clip = c; frei.pitch = r.tonhoehe;
            frei.volume = Mathf.Clamp01(r.lautstaerke * Mix.vogelLautstaerke * 0.85f * master);
            frei.Play();
        }

        // ------------------------------------------------------------ Glocken

        void GlockenFuehren(Vector3 hp)
        {
            var ts = TageszeitSteuerung.Instance;
            if (ts != null && ts.Aktiv && ts.KlangZeitraffer <= 120.0)
            {
                double jetzt = ts.KlangStunden;
                if (letzteStunden >= 0.0)
                {
                    int n = Glocken.Schlaege(letzteStunden, jetzt);
                    if (n > 0)
                    {
                        for (int k = 0; k < KlangOrte.Kirchen.Length; k++)
                            for (int i = 0; i < n; i++)
                                schlaege.Add(new Schlag { zeit = Time.unscaledTime + KlangOrte.Kirchen[k].versatz + i * Glocken.Abstand + (float)(zufall.NextDouble() - 0.5) * 0.15f, kirche = k });
                    }
                }
                letzteStunden = jetzt;
            }
            else letzteStunden = -1.0;
            if (schlaege.Count == 0) return;
            float master = Mathf.Pow(Volume, 1.6f) * (1f - 0.3f * Mathf.Clamp01(DrohnenPegel));
            float regen = Mix.regenStark * 0.4f + Mix.regenLeicht * 0.15f;
            for (int i = schlaege.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < schlaege[i].zeit) continue;
                var s = glocken[schlaege[i].kirche];
                if (s != null && master > 0.003f) { s.PlayOneShot(s.clip, Mathf.Clamp01(0.9f * master * (1f - regen) * (0.92f + 0.08f * (float)zufall.NextDouble()))); }
                schlaege.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------ Schiff

        void SchiffFuehren(Vector3 hp, float dt)
        {
            if (schiffMotor == null) return;
            float master = Mathf.Pow(Volume, 1.6f) * (1f - 0.3f * Mathf.Clamp01(DrohnenPegel));
            if (!schiffAktiv)
            {
                naechstesSchiff -= dt;
                if (naechstesSchiff > 0f || master < 0.003f) return;
                float rate = Mathf.Max(0.02f, Mix.schiffRatePerMinute);
                naechstesSchiff = Mathf.Clamp((float)(-Math.Log(Math.Max(1e-6, zufall.NextDouble())) * 60.0 / rate), 30f, 600f);
                float d = rheinLinie.Naechster(hp.x, hp.z, out float sn, out _, out _);
                if (d > 700f) return;                                  // zu weit vom Rhein: nichts zu hoeren
                schiffRichtung = zufall.Next(2) == 0 ? 1f : -1f;
                schiffNahS = sn;
                schiffS = sn - schiffRichtung * 620f;
                if (schiffS < 0f || schiffS > rheinLinie.Laenge) { schiffRichtung = -schiffRichtung; schiffS = sn - schiffRichtung * 620f; }
                schiffS = Mathf.Clamp(schiffS, 0f, rheinLinie.Laenge);
                schiffEnde = sn + schiffRichtung * 620f;
                schiffAktiv = true; schiffHupte = false;
                rheinLinie.Bei(schiffS, out float x0, out float z0); schiffT.position = new Vector3(x0, 2.5f, z0);
                schiffMotor.time = (float)zufall.NextDouble() * schiffMotor.clip.length * 0.9f;
                schiffMotor.volume = 0f; schiffMotor.Play();
                return;
            }
            float speed = 5.2f;
            schiffS += schiffRichtung * speed * dt;
            rheinLinie.Bei(schiffS, out float x, out float z);
            schiffT.position = new Vector3(x, 2.5f, z);
            float distNah = Mathf.Abs(schiffS - schiffNahS);
            if (!schiffHupte && distNah < 110f && schiffHorn != null)
            {
                schiffHupte = true;
                if (zufall.NextDouble() < 0.3 && master > 0.003f) schiffHorn.PlayOneShot(schiffHorn.clip, Mathf.Clamp01(0.8f * master));
            }
            float ein = Mathf.Clamp01(Mathf.Min(Mathf.Abs(schiffS - (schiffNahS - schiffRichtung * 620f)), Mathf.Abs(schiffEnde - schiffS)) / 80f);   // weich ein und aus
            schiffMotor.volume = Mathf.Clamp01(0.9f * master * ein);
            if ((schiffRichtung > 0f && schiffS >= schiffEnde) || (schiffRichtung < 0f && schiffS <= schiffEnde) || schiffS <= 0f || schiffS >= rheinLinie.Laenge)
            { schiffAktiv = false; schiffMotor.Stop(); }
        }
    }
}
