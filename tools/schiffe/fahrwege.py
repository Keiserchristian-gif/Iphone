"""Fahrwege der Schiffe auf Rhein und Mosel aus OpenStreetMap -> data/citydata/schiffe.json

    python3 tools/schiffe/fahrwege.py <geo-Ordner mit osm_full.json> data/citydata [--bild out.jpg]

Grundlage (OSM-Abzug api.openstreetmap.org, ODbL): Flussachsen (waterway=river, in Fliessrichtung gezeichnet),
Fahrrinnen (seamark:type=fairway, Flaechen), Anleger (man_made=pier, floating=yes; amenity=ferry_terminal),
Liegestellen (seamark:type=berth/anchorage), Brueckenpfeiler (bridge:support=*), die Moselfaehre (route=ferry
"Personenfaehre Liesel"). Wo keine Fahrrinne kartiert ist, gibt die Wassermaske (water_mask.png) die Ufer.

Regeln: Schiffe fahren rechts (in Fahrtrichtung rechte Haelfte der Fahrrinne), Talfahrt mit, Bergfahrt gegen die
Stroemung; Ausflugsschiffe legen am KD-Anleger Konrad-Adenauer-Ufer (Bug stromauf) und am Anleger Deutsches Eck
(Mosel) an; Abstand zu Brueckenpfeilern und festgemachten Schiffen wird geprueft und notfalls hergestellt.
Ausgabe: Koordinaten in Metern im lokalen System der Stadt (x Ost, z Nord, Ursprung city.json origin_epsg25832).
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image
from pyproj import Transformer

geo, out = sys.argv[1], sys.argv[2]
BILD = sys.argv[sys.argv.index('--bild') + 1] if '--bild' in sys.argv else None

city = json.load(open(os.path.join(out, 'city.json')))
ter = json.load(open(os.path.join(out, 'terrain.json')))
um = json.load(open(os.path.join(out, 'umland.json')))
OX, OY = city['origin_epsg25832'][:2]
X0, Z0, N = ter['x0'], ter['z0'], ter['resolution']
UX0, UZ0 = um['x0'], um['z0']
UX1, UZ1 = UX0 + um['cell'] * (um['nx'] - 1), UZ0 + um['cell'] * (um['nz'] - 1)

d = json.load(open(os.path.join(geo, 'osm_full.json')))
tr = Transformer.from_crs(4326, 25832, always_xy=True)
nodes = {e['id']: e for e in d['elements'] if e['type'] == 'node'}
ways = {e['id']: e for e in d['elements'] if e['type'] == 'way'}


def loc(n):
    x, y = tr.transform(nodes[n]['lon'], nodes[n]['lat'])
    return np.array([x - OX, y - OY])


def way_pts(wid):
    return np.array([loc(n) for n in ways[wid]['nodes'] if n in nodes])


mask = np.array(Image.open(os.path.join(out, 'water_mask.png')).convert('L')) > 127
try:
    from scipy.ndimage import distance_transform_edt
    shore_dist = distance_transform_edt(mask)        # Meter bis zum naechsten Land (1 px = 1 m)
except Exception:
    shore_dist = None


def in_city(p):
    return X0 + 2 <= p[0] <= X0 + N - 3 and Z0 + 2 <= p[1] <= Z0 + N - 3


def water(p):
    c = int(round(p[0] - X0))
    r = int(round((N - 1) - (p[1] - Z0)))
    if 0 <= r < N and 0 <= c < N:
        return bool(mask[r, c])
    return None


def shore(p):
    if shore_dist is None or not in_city(p):
        return None
    c = int(round(p[0] - X0))
    r = int(round((N - 1) - (p[1] - Z0)))
    return float(shore_dist[r, c])


# ------------------------------------------------------------------ Polylinien

def resample(P, step):
    P = np.asarray(P, dtype=np.float64)
    seg = np.linalg.norm(np.diff(P, axis=0), axis=1)
    cum = np.concatenate([[0], np.cumsum(seg)])
    n = max(2, int(cum[-1] / step) + 1)
    s = np.linspace(0, cum[-1], n)
    return np.stack([np.interp(s, cum, P[:, 0]), np.interp(s, cum, P[:, 1])], axis=1)


def chaikin(P, it=2):
    P = np.asarray(P, dtype=np.float64)
    for _ in range(it):
        Q = [P[0]]
        for a, b in zip(P[:-1], P[1:]):
            Q.append(0.75 * a + 0.25 * b)
            Q.append(0.25 * a + 0.75 * b)
        Q.append(P[-1])
        P = np.array(Q)
    return P


def tangents(P):
    T = np.gradient(P, axis=0)
    return T / (np.linalg.norm(T, axis=1)[:, None] + 1e-12)


def smooth1(v, w):
    v = np.asarray(v, dtype=np.float64)
    if w <= 0:
        return v
    k = np.ones(2 * w + 1) / (2 * w + 1)
    pad = np.concatenate([np.full(w, v[0]), v, np.full(w, v[-1])])
    return np.convolve(pad, k, mode='valid')


def length(P):
    return float(np.sum(np.linalg.norm(np.diff(P, axis=0), axis=1)))


def cum_len(P):
    return np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])


def nearest_index(P, q):
    return int(np.argmin(np.linalg.norm(P - np.asarray(q), axis=1)))


def bezier(p0, t0, p1, t1, n=40):
    """Kubischer Uebergang von p0 (Richtung t0) nach p1 (Richtung t1)."""
    p0, p1 = np.asarray(p0), np.asarray(p1)
    ch = np.linalg.norm(p1 - p0)
    c0 = p0 + np.asarray(t0) * ch * 0.4
    c1 = p1 - np.asarray(t1) * ch * 0.4
    u = np.linspace(0, 1, n)[:, None]
    return (1 - u) ** 3 * p0 + 3 * (1 - u) ** 2 * u * c0 + 3 * (1 - u) * u ** 2 * c1 + u ** 3 * p1


def seg_dist(p, a, b):
    ab = b - a
    t = np.clip(np.dot(p - a, ab) / max(1e-12, np.dot(ab, ab)), 0, 1)
    q = a + ab * t
    return np.linalg.norm(p - q), q


def poly_dist(p, poly):
    """Abstand zum Umriss eines Polygons (negativ innen) und der naechste Umrisspunkt."""
    lo, hi = poly.min(axis=0), poly.max(axis=0)
    gap = np.maximum(np.maximum(lo - p, p - hi), 0.0)
    if gap[0] > 60 or gap[1] > 60:          # weit weg: Abstand zum Rechteck reicht
        return float(np.linalg.norm(gap)), np.clip(p, lo, hi)
    best, bq = 1e18, None
    n = len(poly)
    for k in range(n):
        dd, q = seg_dist(p, poly[k], poly[(k + 1) % n])
        if dd < best:
            best, bq = dd, q
    inside = False
    for k in range(n):
        a, b = poly[k], poly[(k + 1) % n]
        if (a[1] > p[1]) != (b[1] > p[1]):
            x = a[0] + (p[1] - a[1]) / (b[1] - a[1]) * (b[0] - a[0])
            if x > p[0]:
                inside = not inside
    return (-best if inside else best), bq


def ray_hits(p, n, segs, tmax=450.0):
    """Schnittparameter t (p + t*n) mit Strecken (positiv und negativ)."""
    hits = []
    for a, b in segs:
        e = b - a
        den = n[0] * (-e[1]) - n[1] * (-e[0])
        if abs(den) < 1e-12:
            continue
        r = a - p
        t = (r[0] * (-e[1]) - r[1] * (-e[0])) / den
        u = (n[0] * r[1] - n[1] * r[0]) / den
        if 0 <= u <= 1 and abs(t) <= tmax:
            hits.append(t)
    return hits


# ------------------------------------------------------------------ Fluesse und Fahrrinnen

def chain(ids):
    P = []
    for wid in ids:
        q = way_pts(wid)
        if P and np.linalg.norm(P[-1] - q[0]) < 1.0:
            q = q[1:]
        P.extend(q)
    return np.array(P)


RHEIN = chain([83075017, 83015485])
MOSEL = chain([1462414042, 161572976])
fair_segs = []
for e in d['elements']:
    if e['type'] == 'way' and e.get('tags', {}).get('seamark:type') == 'fairway':
        q = way_pts(e['id'])
        fair_segs += list(zip(q[:-1], q[1:]))
supports = []
for e in d['elements']:
    t = e.get('tags', {})
    if e['type'] == 'way' and t.get('bridge:support'):
        q = way_pts(e['id'])
        if len(q) >= 3:
            c = q.mean(axis=0)
            if UX0 < c[0] < UX1 and UZ0 < c[1] < UZ1:
                supports.append(dict(id=e['id'], kind=t['bridge:support'], poly=q[:-1] if np.allclose(q[0], q[-1]) else q))


def corridor(center, default_hw, clip):
    """Fahrrinnenmitte (Versatz entlang der Normalen) und halbe Breite je Punkt der Flussachse."""
    C = resample(center, 10.0)
    keep = [clip(p) for p in C]
    C = C[np.array(keep)]
    T = tangents(C)
    Nn = np.stack([-T[:, 1], T[:, 0]], axis=1)       # links der Fliessrichtung
    mid = np.zeros(len(C))
    hw = np.full(len(C), default_hw)
    src = []
    for i, (p, n) in enumerate(zip(C, Nn)):
        hits = ray_hits(p, n, fair_segs)
        pos = [t for t in hits if t > 0]
        neg = [t for t in hits if t < 0]
        if pos and neg and 30 < min(pos) - max(neg) < 500:
            a, b = max(neg), min(pos)
            mid[i], hw[i] = (a + b) / 2, (b - a) / 2
            src.append('fahrrinne')
            continue
        if in_city(p) and water(p):
            a = b = 0.0
            while a > -450 and water(p + n * (a - 1)):
                a -= 1
            while b < 450 and water(p + n * (b + 1)):
                b += 1
            if -450 < a and b < 450 and b - a > 40:
                mid[i], hw[i] = (a + b) / 2, 0.33 * (b - a)
                src.append('ufer')
                continue
        src.append('achse')
    # Ausreisser glaetten (Pfeilerinseln, Haefen), dann weich
    from statistics import median
    mid_m = np.array([median(mid[max(0, i - 4):i + 5]) for i in range(len(mid))])
    hw_m = np.array([median(hw[max(0, i - 4):i + 5]) for i in range(len(hw))])
    return C, Nn, smooth1(mid_m, 8), smooth1(hw_m, 8), src


def lane(C, Nn, mid, hw, with_flow, k):
    """Spur rechts in Fahrtrichtung: Tal (mit der Stroemung) rechts = -links, Berg rechts = +links."""
    side = -1.0 if with_flow else 1.0
    off = mid + side * k * hw
    P = C + Nn * off[:, None]
    if not with_flow:
        P = P[::-1]
    return resample(chaikin(resample(P, 15.0), 2), 8.0)


def in_umland(p, m=350.0):
    return UX0 + m < p[0] < UX1 - m and UZ0 + m < p[1] < UZ1 - m


RC, RN, RMID, RHW, RSRC = corridor(RHEIN, 60.0, in_umland)
MC, MN, MMID, MHW, MSRC = corridor(MOSEL, 30.0, lambda p: p[0] > -1560 and in_umland(p))
print('Rhein: %d Punkte (%s)' % (len(RC), {s: RSRC.count(s) for s in set(RSRC)}))
print('Mosel: %d Punkte (%s)' % (len(MC), {s: MSRC.count(s) for s in set(MSRC)}))

lanes = {
    'Rhein_Tal': lane(RC, RN, RMID, RHW, True, 0.45),
    'Rhein_Berg': lane(RC, RN, RMID, RHW, False, 0.45),
    'Mosel_Tal': lane(MC, MN, MMID, MHW, True, 0.42),
    'Mosel_Berg': lane(MC, MN, MMID, MHW, False, 0.42),
    'Rhein_Tal_Sport': lane(RC, RN, RMID, RHW, True, 0.85),
    'Rhein_Berg_Sport': lane(RC, RN, RMID, RHW, False, 0.85),
}

# ------------------------------------------------------------------ Anleger und Liegeplaetze

def river_dir(p):
    """Fliessrichtung (Einheitsvektor) am naechsten Achsenpunkt von Rhein oder Mosel."""
    best = None
    for C in (RC, MC):
        i = nearest_index(C, p)
        dd = np.linalg.norm(C[i] - p)
        if best is None or dd < best[0]:
            T = tangents(C)
            best = (dd, T[i], C[i])
    return best[1], best[2]


def berth_on_pontoon(wid, beam, upstream=True, extra=2.6):
    """Liegeplatz laengsseits an einem schwimmenden Anleger (Weg mit 3 Punkten): Schiffsmitte auf der Wasserseite,
    Bug stromauf. Gibt Mitte und Richtung (Einheitsvektor, Bug) zurueck."""
    q = way_pts(wid)
    c = q.mean(axis=0)
    t, axis_p = river_dir(c)
    nrm = np.array([-t[1], t[0]])
    if np.dot(axis_p - c, nrm) < 0:
        nrm = -nrm                                   # zur Flussmitte
    head = -t if upstream else t
    return c + nrm * (extra + beam / 2), head


def berth_at(p, beam, upstream=True, extra=4.0):
    c = np.asarray(p, dtype=np.float64)
    t, axis_p = river_dir(c)
    nrm = np.array([-t[1], t[0]])
    if np.dot(axis_p - c, nrm) < 0:
        nrm = -nrm
    return c + nrm * (extra + beam / 2), (-t if upstream else t)


BEAM = dict(Frachter=11.45, Containerschiff=11.45, Kreuzfahrt=11.4, Ausflug=10.4, Fahrgast=7.2, Faehre=4.6, Motorboot=2.75)
LEN = dict(Frachter=110, Containerschiff=110, Kreuzfahrt=135, Ausflug=62, Fahrgast=32, Faehre=15, Motorboot=8.4)

def berth_bank(p, beam, upstream=True, extra=3.0, radius=45.0):
    """Liegeplatz laengs der wirklichen Uferlinie (Wassermaske): Richtung aus der Hauptachse der Uferpixel im
    Umkreis, Abstand Schiffsmitte = extra + beam/2 vom Ufer."""
    p = np.asarray(p, dtype=np.float64)
    if shore_dist is None:
        return berth_at(p, beam, upstream, extra + 1.0)
    c0 = int(round(p[0] - X0)); r0 = int(round((N - 1) - (p[1] - Z0)))
    R = int(radius)
    win = shore_dist[r0 - R:r0 + R + 1, c0 - R:c0 + R + 1]
    rr, cc = np.nonzero((win > 0.5) & (win < 1.6))
    pts = np.stack([cc + c0 - R + X0, (N - 1) - (rr + r0 - R) + Z0], axis=1).astype(np.float64)
    pts = pts[np.linalg.norm(pts - p, axis=1) < radius]
    m = pts.mean(axis=0)
    w, v = np.linalg.eigh(np.cov((pts - m).T))
    d = v[:, 1]
    t, axis_p = river_dir(p)
    if np.dot(d, t) < 0:
        d = -d                                        # stromab
    nrm = np.array([-d[1], d[0]])
    if np.dot(axis_p - m, nrm) < 0:
        nrm = -nrm                                    # zum Wasser
    foot = pts[np.argmin(np.linalg.norm(pts - p, axis=1))]
    return foot + nrm * (extra + beam / 2), (-d if upstream else d)


kd_c, kd_h = berth_on_pontoon(1196111516, BEAM['Ausflug'])            # KD-Anleger Konrad-Adenauer-Ufer
eck_c, eck_h = berth_bank(way_pts(1197071656)[-1], BEAM['Ausflug'], upstream=False, extra=2.5)   # Anleger Deutsches Eck (Mosel)

moored = []


def moor(typ, c, h, name, src):
    yaw = math.degrees(math.atan2(h[0], h[1]))
    moored.append(dict(type=typ, x=round(float(c[0]), 2), z=round(float(c[1]), 2), yaw=round(yaw, 2), name=name, source=src))


c, h = berth_on_pontoon(1196111514, BEAM['Kreuzfahrt'])
moor('Kreuzfahrt', c, h, 'Kreuzfahrtanleger Konrad-Adenauer-Ufer (Nord)', 'osm:way/1196111514')
c, h = berth_on_pontoon(1196111507, BEAM['Fahrgast'])
moor('Fahrgast', c, h, 'Anleger Konrad-Adenauer-Ufer (Sued)', 'osm:way/1196111507')
c, h = berth_on_pontoon(1196111510, BEAM['Fahrgast'])
moor('Fahrgast', c, h, 'Anleger Konrad-Adenauer-Ufer (Faehre)', 'osm:way/1196111510')
# Liegestelle Koblenz-Ehrenbreitstein (Ankerplatz am rechten Ufer): zwei Gueterschiffe hintereinander
anc = way_pts(255671283)
ac = anc.mean(axis=0)
t, _ = river_dir(ac)
for k, typ in ((-1, 'Frachter'), (1, 'Containerschiff')):
    moor(typ, ac + t * k * 70.0, -t, 'Liegestelle Koblenz-Ehrenbreitstein', 'osm:way/255671283')
# Liegeplatz Peter-Altmeier-Ufer (Mosel): ein Ausflugsschiff
lp = way_pts(259923257).mean(axis=0)
t, _ = river_dir(lp)
lp_c, _ = berth_at(lp, BEAM['Kreuzfahrt'], extra=-6.0)
moor('Kreuzfahrt', lp_c, -t, 'Liegeplatz Peter-Altmeier-Ufer', 'osm:way/259923257')

# ------------------------------------------------------------------ zusammengesetzte Routen


def cut_until(P, pred):
    for i, p in enumerate(P):
        if pred(p):
            return P[:i + 1]
    return P


def cut_from(P, pred):
    for i, p in enumerate(P):
        if pred(p):
            return P[i:]
    return P[-1:]


def join(A, B, gap_a=0.0, gap_b=0.0):
    """A bis kurz vor ihr Ende, weicher Uebergang, B ab kurz nach ihrem Anfang."""
    ca, cb = cum_len(A), cum_len(B)
    ia = int(np.searchsorted(ca, ca[-1] - gap_a))
    ib = int(np.searchsorted(cb, gap_b))
    A2, B2 = A[:max(2, ia)], B[min(len(B) - 2, ib):]
    ta = A2[-1] - A2[-2]
    ta /= np.linalg.norm(ta)
    tb = B2[1] - B2[0]
    tb /= np.linalg.norm(tb)
    mid = bezier(A2[-1], ta, B2[0], tb, 60)
    return resample(np.vstack([A2, mid[1:-1], B2]), 8.0)


MOUTH = np.array([0.0, 118.0])     # Mitte der Moselmuendung zwischen der Spitze des Deutschen Ecks und Luetzel

routes = []


def add_route(name, P, types, stops=(), weight=1.0, loop=False, ferry=False):
    P = np.asarray(P)
    routes.append(dict(name=name, P=P, types=list(types), stops=list(stops), weight=weight, loop=loop, ferry=ferry))


def via(A, B, cut_a, cut_b, waypoints, smooth=4):
    """Spur A bis zur ersten Stelle mit cut_a, ueber Wegpunkte, auf Spur B ab der ersten Stelle mit cut_b;
    die Knicke werden mit Chaikin gerundet (Kurvenradien von einigen zehn Metern)."""
    A2 = cut_until(A, cut_a)
    B2 = cut_from(B, cut_b)
    ctrl = np.vstack([A2[-3:], np.asarray(waypoints, dtype=np.float64), B2[:3]])
    mid = chaikin(resample(ctrl, 25.0), smooth)
    return resample(np.vstack([A2[:-3], mid, B2[3:]]), 8.0)


R_T, R_B = lanes['Rhein_Tal'], lanes['Rhein_Berg']
M_T, M_B = lanes['Mosel_Tal'], lanes['Mosel_Berg']
big = ['Frachter', 'Containerschiff', 'Kreuzfahrt']
add_route('Rhein Talfahrt', R_T, big + ['Ausflug'], weight=3.0)
add_route('Rhein Bergfahrt', R_B, big + ['Ausflug'], weight=3.0)
add_route('Rhein Talfahrt Sportboote', lanes['Rhein_Tal_Sport'], ['Motorboot'], weight=0.8)
add_route('Rhein Bergfahrt Sportboote', lanes['Rhein_Berg_Sport'], ['Motorboot'], weight=0.8)

# Mosel <-> Rhein ueber die Muendung (aus der Mosel links nach Norden, rechts nach Sueden; in die Mosel ebenso)
M_OUT = lambda p: p[0] > -230
add_route('Mosel -> Rhein Tal', via(M_T, R_T, M_OUT, lambda p: p[1] > 420, [(-120, 15), (-60, 60), MOUTH + (25, 10), (150, 230), (200, 330)]),
          ['Frachter', 'Ausflug', 'Fahrgast'], weight=1.0)
add_route('Mosel -> Rhein Berg', via(M_T, R_B, M_OUT, lambda p: p[1] < -120, [(-120, 15), (-60, 55), MOUTH + (30, 0), (105, 105), (115, 20)]),
          ['Frachter', 'Ausflug'], weight=0.6)
M_IN = lambda p: p[0] < -230
add_route('Rhein Tal -> Mosel', via(R_T, M_B, lambda p: p[1] > -160, M_IN, [(150, -40), (125, 110), MOUTH + (5, 25), (-70, 85), (-140, 45)]),
          ['Frachter', 'Ausflug', 'Motorboot'], weight=0.8)
add_route('Rhein Berg -> Mosel', via(R_B, M_B, lambda p: p[1] < 420, M_IN, [(110, 300), (60, 200), MOUTH + (0, 25), (-70, 85), (-140, 45)]),
          ['Frachter', 'Fahrgast'], weight=0.6)


def via_berth(A, B, c, h, Lship, Bship, approach=120.0, leave=110.0):
    """Route von Spur A ueber den Liegeplatz (Mitte c, Bug h) auf Spur B: Anfahrt eine Schiffsbreite neben der
    Liegeplatzlinie (an festgemachten Schiffen vorbei), dann seitlich heran; Halt an der Liegeplatzmitte."""
    c, h = np.asarray(c), np.asarray(h)
    t, axis_p = river_dir(c)
    nrm = np.array([-h[1], h[0]])
    if np.dot(axis_p - c, nrm) < 0:
        nrm = -nrm                                    # vom Ufer weg
    q_out = c - h * (Lship * 0.5 + 15.0) + nrm * (Bship + 5.0)
    q_in = c - h * (Lship * 0.15)
    p_out = c + h * (Lship * 0.5 + 30.0) + nrm * (Bship * 0.5)
    ia = nearest_index(A, q_out)
    ca = cum_len(A)
    ja = max(3, int(np.searchsorted(ca, ca[ia] - approach)))
    ib = nearest_index(B, p_out)
    cb = cum_len(B)
    jb = min(len(B) - 4, int(np.searchsorted(cb, cb[ib] + leave)))
    ctrl = np.vstack([A[ja - 3:ja + 1], q_out - h * 40.0, q_out, q_in, c, c + h * (Lship * 0.3), p_out, B[jb:jb + 3]])
    mid = chaikin(resample(ctrl, 12.0), 3)
    P = resample(np.vstack([A[:ja - 3], mid, B[jb + 3:]]), 6.0)
    # die Liegeplatzlinie selbst gerade halten: Punkte nahe c auf die Linie ziehen
    for i, p in enumerate(P):
        u = np.dot(p - c, h)
        if -Lship * 0.15 <= u <= Lship * 0.3:
            P[i] = c + h * u
    s_stop = float(cum_len(P)[nearest_index(P, c)])
    return P, s_stop


P, s = via_berth(R_B, R_B, kd_c, kd_h, LEN['Ausflug'], BEAM['Ausflug'])
add_route('Ausflug Rhein Berg mit Halt KD-Anleger', P, ['Ausflug'], [dict(at=round(s, 1), dwell=150.0, name='KD-Anleger Konrad-Adenauer-Ufer')], weight=1.4)
after_eck = via(M_T, R_T, M_OUT, lambda p: p[1] > 420, [(-120, 15), (-60, 60), MOUTH + (25, 10), (150, 230), (200, 330)])
P, s = via_berth(M_T, after_eck, eck_c, eck_h, LEN['Ausflug'], BEAM['Ausflug'], 90, 40)
add_route('Ausflug Mosel mit Halt Deutsches Eck -> Rhein Tal', P, ['Ausflug', 'Fahrgast'], [dict(at=round(s, 1), dwell=120.0, name='Anleger Deutsches Eck')], weight=1.0)

# Moselfaehre Deutsches Eck <-> Luetzel (Rundkurs, Halt an beiden Ufern)
fa = loc(477439205)
fb = loc(3758809908)
ca_, ha_ = berth_bank(fa, BEAM['Faehre'], upstream=True, extra=1.5, radius=30.0)
cb_, hb_ = berth_bank(fb + np.array([22.0, -18.0]), BEAM['Faehre'], upstream=True, extra=1.5, radius=18.0)   # Suedseite der Mole
across = (cb_ - ca_) / np.linalg.norm(cb_ - ca_)
# hin etwas stromauf, zurueck stromab; an jedem Ufer laengsseits mit Bug stromauf
Pf = np.vstack([
    bezier(ca_, ha_, cb_, ha_ * 0.2 + across * 0.98, 40),
    bezier(cb_, ha_ * 0.2 + across * 0.98, cb_ + ha_ * 12, ha_, 12)[1:],
    bezier(cb_ + ha_ * 12, ha_, cb_ - across * 25 - ha_ * 18, -across, 20)[1:],
    bezier(cb_ - across * 25 - ha_ * 18, -across, ca_ - ha_ * 20, ha_, 40)[1:],
    bezier(ca_ - ha_ * 20, ha_, ca_, ha_, 10)[1:-1],
])
Pf = resample(Pf, 3.0)
cf = cum_len(Pf)
add_route('Moselfaehre Deutsches Eck - Luetzel', Pf, ['Faehre'],
          [dict(at=0.0, dwell=60.0, name='Faehranleger Deutsches Eck'),
           dict(at=round(float(cf[nearest_index(Pf, cb_)]), 1), dwell=60.0, name='Faehranleger Luetzel')], loop=True, ferry=True)

# ------------------------------------------------------------------ Abstaende pruefen und herstellen


def fix_supports(P, need):
    """Schiebt Punkte von Brueckenpfeilern weg (quer zur Fahrtrichtung, weich verteilt)."""
    P = P.copy()
    worst = 1e9
    for it in range(6):
        T = tangents(P)
        Nn = np.stack([-T[:, 1], T[:, 0]], axis=1)
        push = np.zeros(len(P))
        for i, p in enumerate(P):
            for s in supports:
                dd, q = poly_dist(p, s['poly'])
                if dd < need:
                    sgn = 1.0 if np.dot(p - q, Nn[i]) >= 0 else -1.0
                    push[i] += sgn * (need - dd + 1.0)
        if not np.any(push):
            break
        push = smooth1(push, 10) * 1.6
        P = P + Nn * push[:, None]
    for p in P:
        for s in supports:
            worst = min(worst, poly_dist(p, s['poly'])[0])
    return P, worst


def fix_shore(P, need, keep=()):
    """Schiebt Punkte im Stadtgebiet vom Ufer weg (Gradient der Uferentfernung), ausser in den Bereichen keep
    (Bogenlaengen um die Anleger)."""
    if shore_dist is None:
        return P
    gy, gx = np.gradient(shore_dist)
    P = P.copy()
    for it in range(10):
        cl = cum_len(P)
        mv = np.zeros_like(P)
        for i, p in enumerate(P):
            if any(a <= cl[i] <= b for a, b in keep) or not in_city(p):
                continue
            c = int(round(p[0] - X0))
            r = int(round((N - 1) - (p[1] - Z0)))
            dd = shore_dist[r, c]
            if dd < need:
                g = np.array([gx[r, c], -gy[r, c]])
                if np.linalg.norm(g) < 1e-6:
                    continue
                mv[i] = g / np.linalg.norm(g) * min(6.0, need - dd + 0.5)
        if not np.any(mv):
            break
        mv = np.stack([smooth1(mv[:, 0], 6), smooth1(mv[:, 1], 6)], axis=1) * 1.8
        P = P + mv
    return P


def route_beam(r):
    return max(BEAM[t] for t in r['types'])


checks = []
for r in routes:
    need = route_beam(r) / 2 + 8.0
    if not r['ferry']:
        keep = [(st['at'] - 120.0, st['at'] + 90.0) for st in r['stops']]
        r['P'] = fix_shore(r['P'], route_beam(r) / 2 + 6.0, keep)
        r['P'], _ = fix_supports(r['P'], need)   # die Liegeplaetze liegen fern der Bruecken und bleiben, wo sie sind
    pts = r['P']
    sh = [shore(p) for p in pts]
    sh = [v for v in sh if v is not None]
    min_shore = min(sh) if sh else None
    sup = min(poly_dist(p, s['poly'])[0] for p in pts for s in supports) if supports else None
    moor_d = 1e9
    for m in moored:
        mc = np.array([m['x'], m['z']])
        h = np.array([math.sin(math.radians(m['yaw'])), math.cos(math.radians(m['yaw']))])
        side = np.array([h[1], -h[0]])
        Lm, Bm = LEN[m['type']], BEAM[m['type']]
        rect = np.array([mc + h * Lm / 2 + side * Bm / 2, mc + h * Lm / 2 - side * Bm / 2, mc - h * Lm / 2 - side * Bm / 2, mc - h * Lm / 2 + side * Bm / 2])
        for p in pts:
            moor_d = min(moor_d, poly_dist(p, rect)[0])
    checks.append(dict(route=r['name'], length=round(length(pts), 1), beam=route_beam(r), minShore=None if min_shore is None else round(min_shore, 1),
                       minSupport=None if sup is None else round(sup, 1), minMoored=round(moor_d, 1)))
    print('%-50s %7.0f m  Ufer %s  Pfeiler %s  Liegende %.1f' % (r['name'], length(pts), checks[-1]['minShore'], checks[-1]['minSupport'], moor_d))

# Haltestellen nach dem Verschieben neu vermessen (der Halt liegt am naechsten Punkt zur Liegeplatzmitte)
for r in routes:
    if r['name'].startswith('Ausflug Rhein'):
        r['stops'][0]['at'] = round(float(cum_len(r['P'])[nearest_index(r['P'], kd_c)]), 1)
    if r['name'].startswith('Ausflug Mosel'):
        r['stops'][0]['at'] = round(float(cum_len(r['P'])[nearest_index(r['P'], eck_c)]), 1)


def current_along(P, ferry=False):
    """Stroemung in Fahrtrichtung je Punkt (m/s): Rhein 1,5 m/s, Mosel (gestaut) 0,35 m/s."""
    T = tangents(P)
    out = []
    for p, t in zip(P, T):
        dr = np.min(np.linalg.norm(RC - p, axis=1))
        dm = np.min(np.linalg.norm(MC - p, axis=1)) if p[0] < 0 else 1e9
        C, v = (RC, 1.5) if dr <= dm or p[0] > MOUTH[0] - 40 else (MC, 0.35)
        i = nearest_index(C, p)
        f = tangents(C)[i]
        out.append(0.0 if ferry else round(float(np.dot(t, f)) * v, 2))
    return out


doc = dict(
    version=1,
    source='OpenStreetMap-Mitwirkende (ODbL), Abzug api.openstreetmap.org; abgeleitet mit tools/schiffe/fahrwege.py',
    rules='rechts fahren, Talfahrt mit der Stroemung (Rhein 1,5 m/s, Mosel 0,35 m/s), Abstand zu Pfeilern >= halbe Breite + 8 m',
    routes=[dict(name=r['name'], loop=r['loop'], ferry=r['ferry'], weight=r['weight'], types=r['types'],
                 points=[round(float(v), 2) for p in r['P'] for v in p], current=current_along(r['P'], r['ferry']),
                 stops=r['stops']) for r in routes],
    moored=moored,
    piers=[dict(name='KD-Anleger Konrad-Adenauer-Ufer', x=round(float(kd_c[0]), 2), z=round(float(kd_c[1]), 2)),
           dict(name='Anleger Deutsches Eck (Mosel)', x=round(float(eck_c[0]), 2), z=round(float(eck_c[1]), 2))],
    supports=[dict(id=s['id'], kind=s['kind'], points=[round(float(v), 2) for p in s['poly'] for v in p]) for s in supports],
    checks=checks,
)
with open(os.path.join(out, 'schiffe.json'), 'w') as f:
    json.dump(doc, f, separators=(',', ':'))
print('geschrieben: %s (%d Routen, %d liegende Schiffe, %d Pfeiler)' % (os.path.join(out, 'schiffe.json'), len(routes), len(moored), len(supports)))

if BILD:
    from PIL import ImageDraw
    img = Image.open(os.path.join(out, 'ortho.jpg')).convert('RGB').resize((N, N))
    dr = ImageDraw.Draw(img)

    def px(p):
        return (p[0] - X0, (N - 1) - (p[1] - Z0))
    cols = [(255, 60, 60), (60, 160, 255), (255, 200, 0), (0, 230, 120), (255, 0, 255), (0, 255, 255), (255, 128, 0),
            (180, 255, 60), (200, 120, 255), (255, 255, 255), (120, 255, 200), (255, 160, 160)]
    for k, r in enumerate(routes):
        dr.line([px(p) for p in r['P']], fill=cols[k % len(cols)], width=3)
        for st in r['stops']:
            cl = cum_len(r['P'])
            p = r['P'][int(np.searchsorted(cl, st['at']))] if st['at'] < cl[-1] else r['P'][-1]
            x, y = px(p)
            dr.ellipse((x - 7, y - 7, x + 7, y + 7), outline=(255, 255, 255), width=3)
    for s in supports:
        dr.polygon([px(p) for p in s['poly']], outline=(255, 0, 0), width=2)
    for m in moored:
        mc = np.array([m['x'], m['z']])
        h = np.array([math.sin(math.radians(m['yaw'])), math.cos(math.radians(m['yaw']))])
        side = np.array([h[1], -h[0]])
        Lm, Bm = LEN[m['type']], BEAM[m['type']]
        rect = [mc + h * Lm / 2 + side * Bm / 2, mc + h * (Lm / 2 + 4), mc + h * Lm / 2 - side * Bm / 2, mc - h * Lm / 2 - side * Bm / 2, mc - h * Lm / 2 + side * Bm / 2]
        dr.polygon([px(p) for p in rect], outline=(255, 255, 255), width=2)
    img.save(BILD, quality=85)
    img.crop((900, 1000, 1900, 2305)).save(BILD.replace('.jpg', '_rhein.jpg'), quality=85)
    img.crop((0, 1050, 1500, 1700)).save(BILD.replace('.jpg', '_mosel.jpg'), quality=85)
