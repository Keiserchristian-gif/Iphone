#!/usr/bin/env python3
"""Erzeugt Runtime/Core/KlangDaten.cs aus den Stadtdaten (Wassermaske, Strassen, Seilbahn, Gebaeude).
Aufruf: python3 tools/umgebungsklang/klangkarte.py   (aus dem Repo-Wurzelordner)
Koordinaten: Spielwelt in Metern, x Ost, z Nord (wie data/citydata)."""
import json, math, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
CD = os.path.join(ROOT, 'data', 'citydata')
OUT = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Runtime', 'Core', 'KlangDaten.cs')

city = json.load(open(os.path.join(CD, 'city.json')))
x0 = city['region_sw'][0] - city['origin_epsg25832'][0]
z0 = city['region_sw'][1] - city['origin_epsg25832'][1]
size = float(city['size'])
mask = np.array(Image.open(os.path.join(CD, 'water_mask.png'))) > 127
H, W = mask.shape
lab, n = ndi.label(mask)
sizes = ndi.sum(mask, lab, range(1, n + 1))
mask = lab == (1 + int(np.argmax(sizes)))          # nur der grosse zusammenhaengende Fluss

def wx(c): return x0 + c * size / W
def wz(r): return z0 + size - r * size / H

dt = ndi.distance_transform_edt(mask)

def rhein():
    pts = []
    for z in range(-1380, 900, 120):
        r0 = max(0, int((z0 + size - (z + 40)) * H / size)); r1 = min(H, int((z0 + size - (z - 40)) * H / size))
        c_lo = int((-260 - x0) * W / size)                  # westlich davon liegt die Mosel
        sub = dt[r0:r1, c_lo:]
        if sub.size == 0 or sub.max() < 8: continue
        r, c = np.unravel_index(int(np.argmax(sub)), sub.shape)
        pts.append((round(wx(c + c_lo)), round(wz(r + r0))))
    return pts

def mosel():
    pts = []
    r_lo = int((z0 + size - 420) * H / size); r_hi = int((z0 + size + 400 - 800 - z0 - size + 400) * H / size)
    r_hi = int((z0 + size - (-420)) * H / size)
    for x in range(-1380, -200, 120):
        c0 = max(0, int((x - 40 - x0) * W / size)); c1 = int((x + 40 - x0) * W / size)
        sub = dt[r_lo:r_hi, c0:c1]
        if sub.size == 0 or sub.max() < 8: continue
        r, c = np.unravel_index(int(np.argmax(sub)), sub.shape)
        pts.append((round(wx(c + c0)), round(wz(r + r_lo))))
    pts += [(-120, 8), (-60, 25), (-10, 40)]
    return pts

def verkehr():
    f = json.load(open(os.path.join(CD, 'features.json')))
    seen = set(); out = []
    for r in f['roads']:
        if r['kind'] not in ('primary', 'trunk', 'secondary'): continue
        last = None
        for q in r['pts']:
            if last is None or math.hypot(q[0] - last[0], q[2] - last[1]) >= 100:
                key = (round(q[0] / 100), round(q[2] / 100))
                if key not in seen:
                    seen.add(key); out.append((round(q[0]), round(q[2])))
                last = (q[0], q[2])
    return out

def gassen():
    f = json.load(open(os.path.join(CD, 'features.json')))
    cells = {}
    for r in f['roads']:
        if r['kind'] not in ('pedestrian', 'living_street', 'residential'): continue
        for q in r['pts']:
            k = (math.floor(q[0] / 90), math.floor(q[2] / 90))
            cells.setdefault(k, []).append((q[0], q[2]))
    out = []
    for k, v in cells.items():
        if len(v) >= 14:
            a = np.array(v); out.append((round(float(a[:, 0].mean())), round(float(a[:, 1].mean())), len(v)))
    # nur die Altstadt (westlich des Rheins, nahe den Kirchen) und nicht mehr als 28 Zonen
    out = [o for o in out if -1000 < o[0] < -150 and -800 < o[1] < 0]
    out.sort(key=lambda o: -o[2])
    return [(a, b) for a, b, _ in out[:28]]

def fmt(name, pts, doc):
    flat = ', '.join('%df, %df' % (x, z) for x, z in pts)
    return '        /// <summary>%s</summary>\n        public static readonly float[] %s = { %s };\n' % (doc, name, flat)

seil = json.load(open(os.path.join(CD, 'seilbahn.json')))['points']
seil_pts = [(round(p['x']), round(p['z'])) for p in seil]

s = ['// ERZEUGT von tools/umgebungsklang/klangkarte.py aus data/citydata (Wassermaske, Strassen, Seilbahn). Nicht von Hand aendern.\n',
     'namespace FPVSim.Core\n{\n    /// <summary>Lagedaten fuer die Soundkulisse, Spielwelt in Metern (x Ost, z Nord), je Punkt zwei Werte x, z.</summary>\n    public static class KlangDaten\n    {\n']
s.append(fmt('RheinLinie', rhein(), 'Mittellinie des Rheins von Sued nach Nord (aus der Wassermaske, Mittelwert je 80 m Streifen).'))
s.append(fmt('MoselLinie', mosel(), 'Mittellinie der Mosel von West zum Deutschen Eck.'))
s.append(fmt('SeilbahnLinie', seil_pts, 'Station Tal, Stuetzen, Station Berg.'))
s.append(fmt('VerkehrPunkte', verkehr(), 'Punkte entlang der Haupt-, Fern- und Bundesstrassen (alle 100 m, je 100-m-Zelle einer).'))
s.append(fmt('GassenZentren', gassen(), 'Mittelpunkte der Altstadtgassen-Zellen (viele Fussgaenger-/Anliegerstrassen auf engem Raum).'))
s.append('    }\n}\n')
open(OUT, 'w').write(''.join(s))
print('geschrieben', OUT, os.path.getsize(OUT), 'Bytes')
