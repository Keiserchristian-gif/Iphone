"""Masse des Air65 II Freestyle (mm). B = belegt (Hersteller), M = aus Bild gemessen, S = geschaetzt.
Die Tabelle in docs/drohnen/AIR65_MODELL.md wird aus diesen Werten geschrieben (gleiche Namen)."""

D = dict(
    # Rahmen
    wheelbase=(65.0, 'B', 'Radstand diagonal zwischen den Motorachsen'),
    motor_xy=(23.0, 'B', 'Motorachse je Achse (65 / 2 / sqrt 2)'),
    ring_od=(36.4, 'M', 'Ring aussen (Draufsicht Hersteller, 528 px bei 14,52 px/mm)'),
    ring_wall=(1.0, 'S', 'Ringwand Mitte'),
    ring_lip=(1.55, 'M', 'Ringband oben in der Draufsicht (22 bis 24 px)'),
    ring_h=(4.8, 'M', 'Ringband Hoehe (Kamerarekonstruktion Nutzerbild 1 und Rahmenbild, +-0,7 mm)'),
    ring_z0=(2.8, 'M', 'Ringunterkante ueber Unterkante Motorhalter (Motorhalter liegen tiefer als die Ringe)'),
    mount_holes=(6.5, 'M', 'Lochkreis Motorhalter (3 Loecher, Draufsicht)'),
    mount_center_hole=(2.8, 'M', 'Mittelloch Motorhalter'),
    mount_t=(1.2, 'S', 'Dicke Motorhalter'),
    boss_r=(18.0, 'M', 'Abstand Platinenbefestigung (4 Dome) von der Mitte, auf den Achsen'),
    boss_d=(4.8, 'M', 'Dom Durchmesser'),
    bay_w=(12.3, 'M', 'Akkuschacht aussen (Schienen)'),
    strap_y=(9.25, 'M', 'Akkuband Mitte vor/hinter der Mitte'),
    strap_w=(2.2, 'M', 'Akkuband Breite'),
    nose_tip=(29.3, 'M', 'Spitze der Nase vorn/hinten'),
    side_arc_x=(30.0, 'M', 'Aussenkante der Seitenboegen'),
    frame_mass=(2.65, 'B', 'Rahmen Gewicht in g (Herstellerseite Rahmen)'),
    # Antrieb
    motor_od=(8.4, 'M', 'Glocke aussen (Detailbild, Verhaeltnis zum Ring)'),
    motor_h=(5.4, 'M', 'Motor ueber dem Halter ohne Welle (Detailbild, Kamerarekonstruktion)'),
    shaft_d=(1.0, 'B', 'Welle'),
    prop_d=(31.0, 'B', 'GF 1219S Durchmesser'),
    prop_blades=(3, 'B', 'Blaetter'),
    prop_chord=(9.0, 'M', 'groesste Blatttiefe'),
    prop_pitch=(34.0, 'S', 'Steigung fuer die Blattverwindung (Bezeichnung 1219 nicht eindeutig)'),
    hub_d=(4.6, 'M', 'Nabe Durchmesser'),
    # Elektronik
    fc_size=(25.2, 'M', 'Platine Kantenlaenge ohne Ohren (Bild von unten), Ohren r 2,25 um die Loecher'),
    fc_t=(1.0, 'B', 'Platinendicke Matrix 1S 5IN1 II'),
    fc_z=(4.9, 'S', 'Unterkante Platine ueber Unterkante Motorhalter'),
    cam_body=(10.0, 'S', 'Kamera C03 Gehaeuse Kantenlaenge'),
    lens_d=(7.2, 'M', 'Objektivring aussen'),
    cam_tilt=(25.0, 'S', 'Kamerawinkel im Modell (einstellbar 15 bis 45, B)'),
    antenna_l=(30.0, 'S', 'Videoantenne Laenge ueber der Kanzel'),
    antenna_d=(3.2, 'M', 'Antennenhuelse unten'),
    # Akku
    batt_l=(55.0, 'M', 'Akku Koerper (gruen) Laenge'),
    batt_cap=(7.0, 'M', 'schwarze Endkappe'),
    batt_w=(11.3, 'M', 'Akku Breite'),
    batt_t=(6.2, 'S', 'Akku Dicke'),
    batt_mass=(8.2, 'S', 'Akku Gewicht in g (Simulator-Preset)'),
)


def v(k):
    return D[k][0]


def batt_section(n_corner=10):
    """Querschnitt des Akkus (x, z) als abgerundetes Rechteck, Start an der Unterseite bei +x, dann entlang der Unterseite nach -x,
    die Seite -x hinauf, die Oberseite nach +x und die Seite +x hinunter. Rueckgabe: Punkte, Bogenlaenge je Punkt, Umfang,
    Grenzen der Flaechen (Bogenlaenge Anfang/Ende von Unterseite, Seite -x, Oberseite, Seite +x)."""
    W, T, r = v('batt_w'), v('batt_t'), 1.3
    return _finish_section(W, T, r, W / 2 - r, T / 2 - r, 24, n_corner)


def _finish_section(W, T, r, hw, ht, nf, n_corner):
    import math
    pts = []
    def arc(cx, cz, a0, a1):
        for k in range(1, n_corner):
            a = math.radians(a0 + (a1 - a0) * k / n_corner)
            pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    for k in range(nf + 1):                       # Unterseite, +x -> -x
        pts.append((hw - 2 * hw * k / nf, -T / 2))
    arc(-hw, -ht, 270.0, 180.0)
    for k in range(nf // 2 + 1):                  # Seite -x, unten -> oben
        pts.append((-W / 2, -ht + 2 * ht * k / (nf // 2)))
    arc(-hw, ht, 180.0, 90.0)
    for k in range(nf + 1):                       # Oberseite, -x -> +x
        pts.append((-hw + 2 * hw * k / nf, T / 2))
    arc(hw, ht, 90.0, 0.0)
    for k in range(nf // 2 + 1):                  # Seite +x, oben -> unten
        pts.append((W / 2, ht - 2 * ht * k / (nf // 2)))
    arc(hw, -ht, 0.0, -90.0)
    s = [0.0]
    for i in range(1, len(pts)):
        s.append(s[-1] + math.dist(pts[i], pts[i - 1]))
    P = s[-1] + math.dist(pts[-1], pts[0])
    fb = 2 * hw
    ca = math.pi * r / 2
    fs = 2 * ht
    b = [(0.0, fb), (fb + ca, fb + ca + fs), (fb + 2 * ca + fs, 2 * fb + 2 * ca + fs), (2 * fb + 3 * ca + fs, 2 * fb + 3 * ca + 2 * fs)]
    return pts, s, P, b
