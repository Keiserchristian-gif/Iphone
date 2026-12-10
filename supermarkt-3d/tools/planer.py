#!/usr/bin/env python3
"""Flugplaner fuer Photogrammetrie mit der DJI Neo 2 (Handy-Steuerung, Timed Shot).

Rechnet fuer ein Gelaende (Parkplatz + Gebaeude) aus:
  - Bodenaufloesung (GSD: wie viele Zentimeter ein Pixel zeigt)
  - Abstand zwischen zwei Fotos und passende Fluggeschwindigkeit
  - Anzahl Fotos, Flugzeit und Akkus pro Flugmission

Kamera-Werte (DJI-Datenblatt Neo 2): 12 MP, 4000 x 3000 px, 119,8 Grad diagonales
Sichtfeld, Timed Shot ab 2 s Intervall, bis 19 min Flugzeit (nutzbar rechnen wir weniger).

Beispiel:
  python3 planer.py --gelaende 120x100 --gebaeude 60x40x7
"""
import argparse
import math

BILD_B, BILD_H = 4000, 3000          # Pixel (4:3)
FOV_DIAG_GRAD = 119.8                # diagonales Sichtfeld laut DJI
MB_PRO_FOTO = 6.0                    # grobe Schaetzung JPEG-Groesse
AKKU_NUTZBAR_MIN = 12.0              # von 19 min: Reserve, Wind, Kaelte, Start/Landung

# halbe Sichtwinkel horizontal/vertikal aus dem diagonalen Sichtfeld
_t = math.tan(math.radians(FOV_DIAG_GRAD / 2))
TAN_H = _t * BILD_B / math.hypot(BILD_B, BILD_H)   # ~1.38 -> ~108 Grad horizontal
TAN_V = _t * BILD_H / math.hypot(BILD_B, BILD_H)   # ~1.03 -> ~92 Grad vertikal


def fussabdruck(abstand_m):
    """Breite x Hoehe der Bildflaeche in Metern bei senkrechtem Blick aus abstand_m."""
    return 2 * abstand_m * TAN_H, 2 * abstand_m * TAN_V


def gsd_cm(abstand_m):
    return fussabdruck(abstand_m)[0] / BILD_B * 100


def mission(name, weg_m, foto_abstand_m, intervall_s, abstand_m, hinweis):
    tempo = foto_abstand_m / intervall_s
    fotos = math.ceil(weg_m / foto_abstand_m) + 1
    flug_s = weg_m / tempo + 60  # +1 min fuer Hinfliegen/Ausrichten
    return dict(name=name, weg=weg_m, foto_abstand=foto_abstand_m, tempo=tempo,
                fotos=fotos, minuten=flug_s / 60, gsd=gsd_cm(abstand_m), hinweis=hinweis)


def raster(gelaende_l, gelaende_b, hoehe, ueberlapp_laengs, ueberlapp_quer, intervall, rand=10):
    """Senkrechte Fotos (Kamera -90 Grad) in parallelen Bahnen ueber dem Gelaende."""
    fb, fh = fussabdruck(hoehe)
    # Drohne fliegt mit der langen Bildseite quer zur Flugrichtung (Kamera normal nach vorn)
    foto_abstand = (1 - ueberlapp_laengs) * fh
    bahn_abstand = (1 - ueberlapp_quer) * fb
    L, B = gelaende_l + 2 * rand, gelaende_b + 2 * rand
    bahnen = math.ceil(B / bahn_abstand) + 1
    weg = bahnen * L + (bahnen - 1) * bahn_abstand
    m = mission(f"Raster {hoehe:.0f} m (Kamera senkrecht)", weg, foto_abstand, intervall, hoehe,
                f"{bahnen} Bahnen je {L:.0f} m, Bahnabstand {bahn_abstand:.1f} m")
    m["fotos"] = bahnen * (math.ceil(L / foto_abstand) + 1)
    return m


def runde(geb_l, geb_b, seitlich_m, hoehe_m, geb_hoehe, winkel_schritt_grad, intervall, name):
    """Umrundung des Gebaeudes mit Kamera auf die Fassade/das Dach gerichtet."""
    weg = 2 * (geb_l + geb_b) + 2 * math.pi * seitlich_m
    ziel_hoehe = geb_hoehe / 2 if hoehe_m <= geb_hoehe else geb_hoehe
    schraeg = math.hypot(seitlich_m, hoehe_m - ziel_hoehe)
    # Fotoabstand: hoechstens ~10 Grad Blickwinkelaenderung pro Foto, damit Details matchen
    foto_abstand = max(0.8, schraeg * math.tan(math.radians(winkel_schritt_grad)))
    neigung = math.degrees(math.atan2(max(hoehe_m - ziel_hoehe, 0), seitlich_m))
    return mission(name, weg, foto_abstand, intervall, schraeg,
                   f"{seitlich_m:.0f} m vor der Wand, {hoehe_m:.0f} m hoch, Kamera ca. -{neigung:.0f} Grad")


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--gelaende", default="120x100", help="Gelaende Laenge x Breite in m (inkl. Gebaeude)")
    p.add_argument("--gebaeude", default="60x40x7", help="Gebaeude Laenge x Breite x Hoehe in m")
    p.add_argument("--intervall", type=float, default=2.0, help="Timed-Shot-Intervall in s (Neo 2: ab 2)")
    p.add_argument("--raster-hoehe", type=float, nargs="+", default=[30, 15],
                   help="Flughoehen fuer das senkrechte Raster (m)")
    a = p.parse_args()

    gl, gb = (float(x) for x in a.gelaende.lower().split("x"))
    bl, bb, bh = (float(x) for x in a.gebaeude.lower().split("x"))

    missionen = []
    for h in a.raster_hoehe:
        missionen.append(raster(gl, gb, h, 0.80, 0.70, a.intervall))
    missionen.append(runde(bl, bb, 20, bh + 18, bh, 8, a.intervall, "Runde 1: schraeg von oben (Dach + Fassaden)"))
    missionen.append(runde(bl, bb, 12, bh + 8, bh, 8, a.intervall, "Runde 2: schraeg, naeher dran"))
    missionen.append(runde(bl, bb, 8, max(3, bh / 2), bh, 10, a.intervall, "Runde 3: Fassade auf Augenhoehe"))

    print(f"Sichtfeld Neo 2: ~{2*math.degrees(math.atan(TAN_H)):.0f} Grad horizontal, "
          f"~{2*math.degrees(math.atan(TAN_V)):.0f} Grad vertikal\n")
    print("Bodenaufloesung (wie viel 1 Pixel zeigt):")
    for d in (5, 8, 10, 15, 20, 30, 50):
        print(f"  aus {d:>2} m Abstand: {gsd_cm(d):.2f} cm pro Pixel")
    print()
    kopf = f"{'Mission':<46}{'Detail':>8}{'Fotoabst.':>11}{'Tempo':>9}{'Fotos':>7}{'Minuten':>9}"
    print(kopf)
    print("-" * len(kopf))
    summe_f, summe_min = 0, 0.0
    for m in missionen:
        print(f"{m['name']:<46}{m['gsd']:>6.2f}cm{m['foto_abstand']:>9.1f} m{m['tempo']:>6.1f}m/s"
              f"{m['fotos']:>7}{m['minuten']:>9.1f}")
        print(f"{'':<4}-> {m['hinweis']}")
        summe_f += m["fotos"]
        summe_min += m["minuten"]
    print("-" * len(kopf))
    print(f"{'Summe':<46}{'':>8}{'':>11}{'':>9}{summe_f:>7}{summe_min:>9.1f}")
    print(f"\nAkkus (je ~{AKKU_NUTZBAR_MIN:.0f} min nutzbar): {math.ceil(summe_min / AKKU_NUTZBAR_MIN)}"
          f"  |  Speicher: ~{summe_f * MB_PRO_FOTO / 1000:.1f} GB von 49 GB")
    print(f"Timed Shot: {a.intervall:g} s. Tempo = Fotoabstand / Intervall, im Cine-Modus konstant halten.")


if __name__ == "__main__":
    main()
