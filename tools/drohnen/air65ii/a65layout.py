"""Bauteil-Lage auf der Flugsteuerung Matrix 1S 5IN1 II (Platinenkoordinaten u, w in mm, Mitte = 0,0).

Die Platine ist um 45 Grad zum Rahmen gedreht: die Ecken zeigen nach vorn, rechts, hinten, links.
u laeuft entlang der Kante von der vorderen zur rechten Ecke, w entlang der Kante von der rechten zur hinteren Ecke;
vordere Ecke = (-S/2, -S/2), rechte = (+, -), hintere = (+, +), linke = (-, +).
Lage der sichtbaren Teile nachgemessen in der Draufsicht des Herstellers (Schrauben als Passpunkte); was unter der Kanzel und auf
der Unterseite liegt, ist nach den Bildern von unten bzw. als typische 5IN1-Bestueckung ergaenzt (siehe AIR65_MODELL.md).
"""
import math

SIZE = 30.0          # Ausdehnung des Textur-Atlas (Platine samt Ohren passt hinein)
BOARD = 25.2         # Platine Kantenlaenge ohne Ohren (Bild von unten / Draufsicht)
EAR_R = 2.25         # Ohren um die Befestigungsloecher an den Ecken
HOLE = 12.73          # Loecher bei (+-12.73, +-12.73) = 18,0 mm auf den Rahmenachsen
CORNER_R = 1.0

# (Art, u, w, Laenge u, Breite w, Hoehe)   Art: qfn, sot, xtal, led, solder
TOP = [
    ('qfn', 2.2, -8.4, 5.0, 4.6, 0.80),     # grosses IC vorn rechts (sichtbar zwischen Band und Kante)
    ('qfn', 9.0, 0.6, 2.6, 3.3, 0.75),
    ('qfn', 8.8, -6.4, 3.2, 3.2, 0.75),
    ('sot', 4.6, 2.7, 1.8, 3.2, 0.90),
    ('qfn', 9.3, 7.8, 3.0, 2.6, 0.70),
    ('qfn', 0.0, -4.4, 2.0, 1.4, 0.60),
    ('qfn', 3.4, 9.6, 3.4, 3.0, 0.70),
    ('sot', -1.6, 10.0, 1.6, 2.8, 0.90),
    ('xtal', 6.2, -2.6, 2.0, 1.6, 0.55),
    ('led', 9.6, 4.6, 1.0, 0.5, 0.35),
    ('solder', 11.3, 2.4, 1.5, 1.5, 1.2),
    ('solder', 11.3, 0.1, 1.5, 1.5, 1.2),
    # unter der Kanzel (nicht belegt, typische Lage)
    ('qfn', -5.5, 1.5, 4.0, 4.0, 0.80),     # MCU
    ('qfn', -9.0, -4.5, 3.0, 3.0, 0.70),    # IMU
    ('qfn', -4.0, -8.0, 3.0, 2.6, 0.70),    # ELRS
    ('xtal', -9.5, 5.5, 2.0, 1.6, 0.55),
]

# Goldpads ohne Bauteil (rund = r, eckig = Laenge/Breite), sichtbar in der Draufsicht
PADS = [
    ('rect', 11.6, -7.6, 1.3, 0.9), ('rect', 11.6, -8.9, 1.3, 0.9), ('rect', 11.6, -10.2, 1.3, 0.9),
    ('round', 4.9, -6.9, 0.65, 0), ('round', 6.4, -8.4, 0.65, 0), ('round', -7.9, -7.5, 0.6, 0), ('round', -7.9, -11.2, 0.6, 0),
    ('round', -4.0, 12.0, 0.55, 0), ('round', 0.8, 12.3, 0.55, 0),
]

# kleine Kondensatoren/Widerstaende (u, w, Drehung, Art)
SMALL = [
    (1.4, 2.5, 0, 'cap'), (2.4, 2.5, 0, 'cap'), (-0.4, 1.0, 90, 'res'), (6.4, 4.8, 90, 'cap'), (6.6, 0.8, 90, 'cap'),
    (11.6, 5.2, 0, 'cap'), (11.6, 4.2, 0, 'res'), (10.6, -3.4, 90, 'cap'), (7.8, 10.8, 90, 'cap'), (5.8, 11.8, 0, 'cap'),
    (1.4, 12.0, 0, 'res'), (-2.2, 7.0, 90, 'cap'), (-6.2, 11.0, 0, 'cap'), (-8.4, 9.6, 90, 'res'), (-10.2, 7.4, 0, 'cap'),
    (11.2, -11.6, 0, 'cap'), (8.8, -11.0, 0, 'res'), (6.8, -11.6, 0, 'cap'), (4.2, -11.8, 90, 'cap'), (-1.4, -11.6, 90, 'cap'),
    (1.4, -3.0, 0, 'cap'), (3.0, -3.0, 0, 'cap'), (-1.0, -2.2, 90, 'res'), (-11.0, -1.0, 90, 'cap'), (-11.0, 2.2, 90, 'cap'),
    (-9.6, -10.6, 0, 'cap'), (-6.4, -11.6, 0, 'res'), (-1.8, -6.0, 90, 'cap'), (6.0, 7.6, 0, 'res'), (-4.8, 5.0, 0, 'cap'),
    (-8.0, 4.2, 0, 'cap'), (-11.6, -6.4, 90, 'res'), (7.6, -9.0, 90, 'cap'), (-5.4, -3.2, 0, 'cap'), (-3.0, -1.6, 90, 'res'),
]

# Unterseite: vier ESC-Bruecken (je drei MOSFET) zur Kante des jeweiligen Motors, Mitte ein Treiber-IC, Stuetzkondensatoren
BOTTOM = []
for (cu, cw) in ((0.0, 8.0), (8.0, 0.0), (0.0, -8.0), (-8.0, 0.0)):
    for j in (-1, 0, 1):
        du, dw = (j * 2.7, 0.0) if cu == 0 else (0.0, j * 2.7)
        BOTTOM.append(('mos', cu + du, cw + dw, 2.1, 2.1, 0.75))
BOTTOM += [('qfn', 0.0, 0.0, 4.0, 4.0, 0.80)]
BOTTOM_SMALL = [(3.2, 3.2, 45, 'cap'), (-3.2, 3.2, -45, 'cap'), (3.2, -3.2, -45, 'cap'), (-3.2, -3.2, 45, 'cap'),
                (4.6, 0.0, 90, 'cap'), (-4.6, 0.0, 90, 'cap'), (0.0, 4.6, 0, 'cap'), (0.0, -4.6, 0, 'cap')]

# Rote Empfaengerantenne: Loetpunkt hinten rechts, frei ueber die Platine nach vorn
RX_ANT = ((11.4, 4.4), (-6.0, -12.0))


def board_to_frame(u, w):
    """Platinenkoordinaten -> Rahmen (x rechts, y vorn). Die Draufsicht des Herstellers zeigt die Platine von oben, deren rechte Ecke
    liegt im Bild oben links; deshalb sind u und w gegenueber der ersten Messung vertauscht (Spiegelung an der Laengsachse)."""
    s = math.sqrt(0.5)
    u, w = w, u
    return (u * s - w * s, -u * s - w * s)


def frame_to_board(x, y):
    s = math.sqrt(0.5)
    u, w = (x * s - y * s, -x * s - y * s)
    return (w, u)
