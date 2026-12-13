"""Physikprofil ERA 5 O4 MEPS: passt das Motor-/Propellermodell des Simulators (QuadDynamics.SteadyThrust) an die Schubtabellen
des Herstellers an und schreibt out/physics_era5meps.json (Werte, Fehler je Messpunkt, Massenbilanz, Schwerpunkt, Traegheit).

Aufruf:  python physics_fit.py            (reines numpy/scipy, kein Blender)

Modell (wie im Spiel): Klemmenspannung v = 25,2 V * u, Strom I = (v - w/Kv)/R, Gleichgewicht Kt*(I - I0) = kQ*w^2, Schub T = kT*w^2,
kT = ct*rho*D^4/(4 pi^2), kQ = cp*rho*D^5/(8 pi^3). Kv bleibt beim Nennwert. R ist ein WIRKSAMER Widerstand (Wicklung + Regler +
Leitungen + Zeitvorgabe des Reglers): mit den 71 mOhm des Datenblatts allein laege die Drehzahl bei Vollgas rund 30 % zu hoch, denn
der Pruefstand misst 30 577 U/min statt Kv*25,2 V = 44 100 U/min. Gepasst werden ct, cp und R auf Schub, Drehzahl und Strom
aller zehn Gasstufen (relative Fehler gleich gewichtet).
"""
import json
import math
import os

import numpy as np
from scipy.optimize import least_squares

HERE = os.path.dirname(os.path.abspath(__file__))
RHO = 1.225
V = 25.2
D = 0.1295                     # SZ5145: 5,1 Zoll
THR = np.arange(10, 101, 10) / 100.0

# Herstellerseite SZ2207 (Tabellen "SZ2207 1750KV / 1950KV + SZ5145", 25,2 V, Gas 10..100 %), abgerufen 2026-12-13
DATA = {
    1750: dict(thrust_g=[25.6, 105.9, 238.5, 413.5, 597.5, 809.5, 1055.4, 1286.9, 1478.7, 1638.7],
               rpm=[4416, 8393, 12394, 15613, 18634, 21609, 24364, 26546, 28760, 30577],
               amp=[0.3, 0.9, 2.1, 4.2, 6.9, 10.8, 16.0, 21.7, 27.6, 34.8],
               ri=0.071, i0=1.3, i0_v=10.0, peak_a=34.7, peak_w=856.8),
    1950: dict(thrust_g=[34.9, 143.8, 324.5, 532.3, 755.6, 1024.7, 1279.5, 1495.0, 1655.3, 1778.5],
               rpm=[5043, 9608, 13963, 17659, 20741, 23956, 26571, 28617, 30449, 31734],
               amp=[0.4, 1.3, 3.3, 6.3, 10.4, 16.0, 22.9, 29.8, 37.4, 45.1],
               ri=0.064, i0=1.5, i0_v=10.0, peak_a=41.7, peak_w=1024.7),
}


def steady(kv, R, i0, ct, cp, u, imax=200.0):
    kvr = kv * 2 * math.pi / 60
    kt = 1 / kvr
    kT = ct * RHO * D ** 4 / (4 * math.pi ** 2)
    kQ = cp * RHO * D ** 5 / (8 * math.pi ** 3)
    v = V * u
    lo, hi = 0.0, kvr * v
    for _ in range(80):
        w = 0.5 * (lo + hi)
        I = min((v - w / kvr) / R, imax)
        if kt * (I - i0) - kQ * w * w > 0:
            lo = w
        else:
            hi = w
    w = lo
    I = min((v - w / kvr) / R, imax)
    return kT * w * w, w * 60 / (2 * math.pi), I


def fit(kv, prop=None):
    """prop=(ct, cp): Propeller fest (gleicher SZ5145), nur Motorwerte R, I0, Imax passen."""
    d = DATA[kv]
    T = np.array(d['thrust_g']) * 9.81e-3
    rpm = np.array(d['rpm'], float)
    amp = np.array(d['amp'], float)
    # Leerlaufstrom im Spielmodell als Reibmoment; der Datenblattwert (bei 10 V) ist bei 25 V etwas hoeher, die Tabelle aber bei
    # 10 % Gas nur 0,3 A: I0 wird mitgefittet (Schranke 0,2..2 A)

    def res(p):
        ct, cp, R, i0, imax = (tuple(prop) + tuple(p)) if prop else p
        out = []
        for k, u in enumerate(THR):
            t, r, a = steady(kv, R, i0, ct, cp, u, imax)
            w = 1.0 if k >= 2 else 0.4               # die beiden untersten Stufen sind am ungenauesten gemessen
            ab = a * u                                # Akkustrom = Phasenstrom * Tastgrad (so rechnet auch QuadDynamics)
            out += [w * (t / T[k] - 1), w * (r / rpm[k] - 1), 0.5 * w * (ab - amp[k]) / max(amp[k], 2.0)]
        return np.array(out)
    x0, lo, hi = [0.18, 0.1, 0.15, 0.6, 40.0], [0.05, 0.03, 0.02, 0.0, 20.0], [0.3, 0.3, 1.0, 2.0, 80.0]
    if prop:
        x0, lo, hi = x0[2:], lo[2:], hi[2:]
    r = least_squares(res, x0, bounds=(lo, hi), diff_step=1e-3)
    ct, cp, R, i0, imax = (tuple(prop) + tuple(r.x)) if prop else r.x
    rows = []
    for k, u in enumerate(THR):
        t, rp, a = steady(kv, R, i0, ct, cp, u, imax)
        rows.append(dict(gas=int(u * 100), schub_g_tabelle=d['thrust_g'][k], schub_g_modell=round(t / 9.81e-3, 1),
                         upm_tabelle=d['rpm'][k], upm_modell=round(rp), strom_a_tabelle=d['amp'][k], strom_a_modell=round(a * u, 2)))
    err_t = max(abs(x['schub_g_modell'] / x['schub_g_tabelle'] - 1) for x in rows[2:])
    err_r = max(abs(x['upm_modell'] / x['upm_tabelle'] - 1) for x in rows[2:])
    return dict(kv=kv, ct=round(float(ct), 4), cp=round(float(cp), 4), r_wirksam=round(float(R), 4), i0_wirksam=round(float(i0), 3), imax_wirksam=round(float(imax), 1),
                r_datenblatt=d['ri'], i0_datenblatt=d['i0'], max_fehler_schub_ab_30=round(err_t, 3),
                max_fehler_upm_ab_30=round(err_r, 3), punkte=rows)


# ---------------------------------------------------------------- Massenbilanz (g, Lage in mm im Modell: x rechts, y vorn, z oben)
# Quelle je Posten: belegt (Datenblatt/Shop) / geschaetzt. Lage aus dem Blender-Modell (Schwerpunkt der Baugruppe).
MX, MY = 77.0, 81.5
Z_ARM = 2.5
MASS = [
    # name, g, x, y, z, Quelle
    ('Rahmen (Platten, Arme, Abstandshalter, Schrauben)', 128.0, 0, -4, 9, 'geschaetzt: Hersteller nennt kein Gewicht fuer die O4-Ausfuehrung'),
    ('Kamerakaefig + TPU-Einlagen + Kufen', 14.0, 0, 55, 18, 'geschaetzt'),
    ('Motoren 4 x SZ2207 V2 (mit 160 mm Kabel)', 4 * 35.0, 0, 0, Z_ARM + 10, 'belegt: 35 g je Motor (Herstellerseite V2)'),
    ('Propeller 4 x SZ5145 + Muttern', 4 * 4.6, 0, 0, Z_ARM + 22, 'geschaetzt (5,1-Zoll-Dreiblatt 4..5 g)'),
    ('O4 Air Unit Pro (Modul + Kamera + Antennen)', 32.0, 0, -12, 18, 'belegt: 32 g (Herstellerangabe O4 Air Unit Pro)'),
    ('Stack FC + 60-A-ESC', 20.0, 0, 2, 17, 'geschaetzt'),
    ('Empfaenger ELRS', 1.5, 0, -45, 24, 'geschaetzt'),
    ('Akkukabel, XT60, Kondensator, Kleinteile', 18.0, 0, -55, 30, 'geschaetzt'),
    ('Akkugurte (2) + Pad', 9.0, 0, -12, 52, 'geschaetzt'),
    ('Akku 6S 1300 mAh', 210.0, 0, -12, 52, 'geschaetzt (typisch 200..225 g)'),
]


def mass_props():
    tot = sum(m[1] for m in MASS)
    c = np.array([sum(m[1] * m[k] for m in MASS) / tot for k in (2, 3, 4)])
    # Traegheit: Motoren+Propeller als Punktmassen an den Ecken, Rest als Quader um ihren Schwerpunkt
    I = np.zeros(3)                                    # um x (Nicken), z (Gieren), y (Rollen) im Blender-System
    for name, g, x, y, z, _ in MASS:
        kg = g / 1000
        if name.startswith(('Motoren', 'Propeller')):
            for sx in (-1, 1):
                for sy in (-1, 1):
                    p = np.array([sx * MX, sy * MY, z]) / 1000 - c / 1000
                    I += kg / 4 * np.array([p[1] ** 2 + p[2] ** 2, p[0] ** 2 + p[1] ** 2, p[0] ** 2 + p[2] ** 2])
            continue
        size = {'Rahmen': (110, 190, 12), 'Akku': (35, 75, 38), 'Kamera': (35, 30, 30)}
        a, b, h = next((v for k, v in size.items() if name.startswith(k)), (30, 30, 15))
        p = np.array([x, y, z]) / 1000 - c / 1000
        Ib = kg / 12 * np.array([(b / 1000) ** 2 + (h / 1000) ** 2, (a / 1000) ** 2 + (b / 1000) ** 2, (a / 1000) ** 2 + (h / 1000) ** 2])
        I += Ib + kg * np.array([p[1] ** 2 + p[2] ** 2, p[0] ** 2 + p[1] ** 2, p[0] ** 2 + p[2] ** 2])
    return tot, c, I


def rotor_inertia(kv):
    """Drehende Teile, geschaetzt: Glocke mit Magnetring und Rueckschluss ~13,5 g, Masse im Mittel auf r ~ 12,5 mm (I ~ 0,9 m r^2);
    Propeller SZ5145 ~4,6 g, davon ~3,4 g Blaetter (sich verjuengend, I ~ 0,8 m L^2 / 3 mit L = 64,7 mm) und ~1,2 g Nabe."""
    bell = 0.9 * 0.0135 * 0.0125 ** 2
    prop = 0.8 * 0.0034 * 0.0647 ** 2 / 3 + 0.5 * 0.0012 * 0.006 ** 2
    return bell + prop


if __name__ == '__main__':
    res = {1750: fit(1750)}
    res[1950] = fit(1950, prop=(res[1750]['ct'], res[1750]['cp']))      # gleicher Propeller: nur der Motor wird gepasst
    tot, com, I = mass_props()
    out = dict(
        quelle='Herstellerseite MEPS SZ2207 (Schubtabellen 25,2 V, Propeller SZ5145) ueber fpvware.com/sz2207-fpv-brushless-motor-for-5inch-racing-drone.html, abgerufen 2026-12-13',
        modell='QuadDynamics.SteadyThrust (Unity/FPVSim), D = 0,1295 m, rho = 1,225',
        motoren=res,
        rotor_traegheit_kgm2=float('%.3g' % rotor_inertia(1750)),
        masse_g=round(tot, 1), masse_ohne_akku_g=round(tot - 210.0, 1),
        schwerpunkt_mm=[round(float(x), 1) for x in com],
        traegheit_kgm2_nick_gier_roll=[float('%.3g' % x) for x in I],
        massenbilanz=[dict(teil=m[0], g=m[1], lage_mm=m[2:5], quelle=m[5]) for m in MASS],
    )
    os.makedirs(os.path.join(HERE, 'out'), exist_ok=True)
    p = os.path.join(HERE, 'out', 'physics_era5meps.json')
    with open(p, 'w') as f:
        json.dump(out, f, indent=1, ensure_ascii=False)
    for k, r in res.items():
        print(k, 'ct', r['ct'], 'cp', r['cp'], 'R', r['r_wirksam'], 'I0', r['i0_wirksam'], 'Imax', r['imax_wirksam'], 'Fehler Schub/UPM ab 30 %', r['max_fehler_schub_ab_30'], r['max_fehler_upm_ab_30'])
        for x in r['punkte']:
            print('  ', x)
    print('Masse', round(tot, 1), 'g, Schwerpunkt', com.round(1), 'Traegheit', ['%.3g' % x for x in I], 'Rotor', '%.3g' % out['rotor_traegheit_kgm2'])
