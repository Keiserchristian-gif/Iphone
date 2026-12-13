"""Masse des Air65 II Freestyle (mm). B = belegt (Hersteller), M = aus Bild gemessen, S = geschaetzt.
Die Tabelle in docs/drohnen/AIR65_MODELL.md wird aus diesen Werten geschrieben (gleiche Namen, write_table()).

Koordinaten beim Bauen: X rechts, Y vorn (Flugrichtung), Z oben, 1 Einheit = 1 mm; Ursprung = Rahmenmitte,
Z = 0 = Unterseite der Motorhalter (Motorhalter-Ebene)."""

D = dict(
    # Rahmen (Air65 II Frame, 2,65 g)
    wheelbase=(65.0, 'B', 'Radstand diagonal zwischen den Motorachsen'),
    motor_xy=(22.98, 'B', 'Motorachse je Achse (65 / 2 / Wurzel 2)'),
    ring_od=(36.4, 'M', 'Ring aussen (Draufsicht Hersteller, 530 px bei 14,57 px/mm)'),
    ring_wall=(1.15, 'M', 'Ringwand unten (Draufsicht 13 bis 15 px; nach Nutzervergleich etwas kraeftiger)'),
    ring_lip=(1.8, 'M', 'Ringband oben in der Draufsicht (22 bis 24 px; nach Nutzervergleich etwas kraeftiger)'),
    ring_h=(4.6, 'M', 'Ringband Hoehe (Kamerarekonstruktion Nutzerbild 1, Rahmenbild schraeg; +-0,6 mm)'),
    ring_z0=(2.6, 'M', 'Ringunterkante ueber Unterseite Motorhalter (Halter liegt tiefer als der Ring)'),
    mount_holes=(6.5, 'M', 'Lochkreis Motorhalter (3 Loecher, Draufsicht)'),
    mount_center_hole=(2.8, 'M', 'Mittelloch Motorhalter'),
    mount_t=(1.2, 'S', 'Dicke Motorhalter'),
    boss_r=(18.2, 'M', 'Abstand Platinenbefestigung (4 Dome) von der Mitte, auf den Achsen'),
    boss_d=(4.8, 'M', 'Dom Durchmesser'),
    post_d=(1.6, 'M', 'Zapfen auf dem Dom (Schraubenaufnahme)'),
    bay_w=(13.0, 'M', 'Akkuschacht aussen (Schienen, Draufsicht 190 px)'),
    bay_in=(11.0, 'M', 'Akkuschacht innen'),
    strap_y=(9.1, 'M', 'Akkuband Mitte vor/hinter der Mitte'),
    strap_w=(4.4, 'M', 'Akkuband Breite (Draufsicht 64 px)'),
    nose_tip=(29.3, 'M', 'Spitze der Nase vorn/hinten (Draufsicht)'),
    side_arc_x=(29.9, 'M', 'Aussenkante der Seitenboegen'),
    foot_h=(4.2, 'M', 'Fuss unter dem Ring (Rahmenbild schraeg)'),
    frame_mass=(2.65, 'B', 'Rahmen Gewicht in g (Herstellerseite Rahmen)'),
    # Antrieb
    motor_od=(8.4, 'M', 'Glocke aussen (Detailbild, Verhaeltnis zum Ring)'),
    motor_h=(5.6, 'M', 'Motor ueber dem Halter ohne Welle (Detailbild)'),
    stator_d=(7.0, 'B', 'Stator 0702: 7 mm'),
    stator_h=(2.0, 'B', 'Stator 0702: 2 mm hoch'),
    shaft_d=(1.0, 'B', 'Welle'),
    prop_d=(31.0, 'B', 'GF 1219S Durchmesser'),
    prop_blades=(3, 'B', 'Blaetter'),
    prop_chord=(9.6, 'M', 'groesste Blatttiefe (Detailbild)'),
    prop_pitch=(34.0, 'S', 'Steigung fuer die Blattverwindung (Bezeichnung 1219 nicht eindeutig)'),
    hub_d=(4.8, 'M', 'Nabe Durchmesser'),
    hub_h=(5.2, 'M', 'Nabe Hoehe'),
    # Elektronik
    fc_size=(25.4, 'M', 'Platine Kantenlaenge (Ecken an den Domen, 36 mm Diagonale)'),
    fc_t=(1.0, 'B', 'Platinendicke Flugsteuerung 1S 5in1'),
    fc_z=(8.2, 'M', 'Unterkante Platine ueber Unterseite Motorhalter (Schraubenkoepfe in Nutzerbild 1 und 2 bei z = 10 mm, Kamerarekonstruktion)'),
    cam_body=(11.5, 'M', 'Kamera Gehaeuse Kantenlaenge (schwarze Front in Nutzerbild 1, ca. 100 px bei 8,5 px/mm)'),
    lens_d=(7.6, 'M', 'Objektivring aussen (Nutzerbild 1; nach Nutzervergleich kleiner)'),
    cam_tilt=(25.0, 'S', 'Kamerawinkel im Modell (einstellbar 15 bis 45, B)'),
    cam_z=(29.0, 'M', 'Linsenmitte ueber Unterseite Motorhalter (Nutzerbild 1 und 2, Kamerarekonstruktion)'),
    cam_y=(14.2, 'M', 'Linsenmitte vor der Rahmenmitte (Nutzerbild 1 und 2)'),
    antenna_l=(31.0, 'M', 'Videoantenne Laenge ab Kanzel (Nutzerbild 1)'),
    antenna_d=(3.0, 'M', 'Antennenhuelse unten'),
    # Akku
    batt_l=(55.0, 'M', 'Akku Koerper (Folie) Laenge'),
    batt_cap=(7.0, 'M', 'schwarze Endkappe'),
    batt_w=(10.8, 'M', 'Akku Breite (passt in den 11 mm Schacht)'),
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


def write_table():
    lab = {'B': 'belegt (Hersteller)', 'M': 'gemessen aus Bild', 'S': 'geschaetzt'}
    rows = ['| Groesse | Wert | Herkunft | Anmerkung |', '|---|---|---|---|']
    for k, (val, src, note) in D.items():
        rows.append(f'| {k} | {val} | {lab[src]} | {note} |')
    return '\n'.join(rows)
