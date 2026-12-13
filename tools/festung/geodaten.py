#!/usr/bin/env python3
"""
Festung Ehrenbreitstein: Geodaten-Auszug für den Generator (tools/festung/generator.py).

Liest die Rohdaten (wie tools/citypipeline/export_unity.py: LVermGeo RLP DGM1, DOM1, LoD2; OpenStreetMap) und schreibt
nach data/festung/:
  geo.npz   dgm, dom: Höhen in Unity-Metern (Höhe - 60 m), 1 m Raster, Zeile 0 = Norden (z = Z1 - Zeile - 0.5),
            Spalte 0 = Westen (x = X0 + Spalte + 0.5); Ausschnitt X0..X1, Z0..Z1 in Unity-Koordinaten.
  geo.json  LoD2-Gebäude im Ausschnitt (Flächen mit Art, Unity-Koordinaten), OSM-Objekte (Wege, Punkte) im Ausschnitt.

Unity-Koordinaten: X = Ost - 400880, Y = Höhe - 60, Z = Nord - 5580100.
Aufruf: python3 tools/festung/geodaten.py <geo-Ordner> [<ausgabe>=data/festung]
Quellen: ©GeoBasis-DE / LVermGeoRP (dl-de/by-2-0), © OpenStreetMap-Mitwirkende (ODbL).
"""
import glob, json, os, sys
import numpy as np
import tifffile

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'citypipeline'))
import buildings as BLD  # noqa: E402  (read_buildings: CityGML-Parser der Stadtpipeline)

OX, OY, OZ = 400880.0, 5580100.0, 60.0
X0, X1, Z0, Z1 = 330, 900, -440, 330          # Ausschnitt (Unity), enthält Festung, Felsen bis zum Rheinufer, Helfenstein


def mosaic(pattern, x0=399000, y1=5581000, n=3000):
    H = np.full((n, n), np.nan, np.float32)
    for f in glob.glob(pattern):
        p = os.path.basename(f).split('_')
        tx, ty = int(p[2]), int(p[3])
        r0 = (y1 // 1000 - ty - 1) * 1000
        c0 = (tx - x0 // 1000) * 1000
        H[r0:r0 + 1000, c0:c0 + 1000] = tifffile.imread(f)
    return H


def main():
    geo = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), '..', '..', 'data', 'festung')
    os.makedirs(out, exist_ok=True)
    dgm = mosaic(os.path.join(geo, 'dgm1_32_*_*_1_rp_2024.tif'))
    dom = mosaic(os.path.join(geo, 'dom', 'dom1_32_*_*_1_rp_2024.tif'))
    c0 = int(OX + X0 - 399000); c1 = int(OX + X1 - 399000)
    r0 = int(5581000 - (OY + Z1)); r1 = int(5581000 - (OY + Z0))
    D = dgm[r0:r1, c0:c1] - OZ
    S = dom[r0:r1, c0:c1] - OZ
    assert not np.isnan(D).any() and not np.isnan(S).any(), 'Lücken im DGM/DOM'
    np.savez_compressed(os.path.join(out, 'geo.npz'), dgm=D.astype(np.float32), dom=S.astype(np.float32),
                        box=np.array([X0, X1, Z0, Z1], np.float32))

    # ---- LoD2 im Ausschnitt
    files = sorted(glob.glob(os.path.join(geo, 'LoD2_32_*_2_RP.gml')))
    region = (OX + X0, OY + Z0, OX + X1, OY + Z1)
    blds = []
    for b in BLD.read_buildings(files, region):
        parts = []
        for ps in b['parts']:
            faces = []
            for tag, ext, holes in ps:
                def u(r):
                    return [[round(p[0] - OX, 3), round(p[2] - OZ, 3), round(p[1] - OY, 3)] for p in r]
                faces.append({'t': tag, 'e': u(ext), 'h': [u(h) for h in holes]})
            parts.append(faces)
        blds.append({'gml': b['gml'], 'function': b['function'], 'roofType': b['roofType'], 'height': b['height'],
                     'cx': round(b['cx'] - OX, 2), 'cz': round(b['cy'] - OY, 2), 'parts': parts})
    print('LoD2', len(blds))

    # ---- OSM (Rohdaten der Stadtpipeline, osm_full.json)
    from pyproj import Transformer
    t = Transformer.from_crs(4326, 25832, always_xy=True)
    d = json.load(open(os.path.join(geo, 'osm_full.json')))
    nodes = {}
    for e in d['elements']:
        if e['type'] == 'node' and 'lon' in e:
            x, y = t.transform(e['lon'], e['lat'])
            nodes[e['id']] = (round(x - OX, 2), round(y - OY, 2))
    inside = lambda p: X0 - 50 < p[0] < X1 + 50 and Z0 - 50 < p[1] < Z1 + 50
    ways, pts = [], []
    for e in d['elements']:
        tg = e.get('tags')
        if not tg or tg.get('natural') == 'tree':
            continue
        if e['type'] == 'node' and e['id'] in nodes and inside(nodes[e['id']]):
            pts.append({'id': e['id'], 'p': nodes[e['id']], 'tags': tg})
        elif e['type'] == 'way':
            p = [nodes[n] for n in e['nodes'] if n in nodes]
            if p and any(inside(q) for q in p):
                ways.append({'id': e['id'], 'pts': p, 'closed': e['nodes'][0] == e['nodes'][-1], 'tags': tg})
    print('OSM Wege', len(ways), 'Punkte', len(pts))
    json.dump({'box': [X0, X1, Z0, Z1], 'origin_epsg25832': [OX, OY, OZ], 'lod2': blds, 'osm_ways': ways, 'osm_nodes': pts,
               'attribution': '©GeoBasis-DE / LVermGeoRP (2026), dl-de/by-2-0; © OpenStreetMap-Mitwirkende (ODbL)'},
              open(os.path.join(out, 'geo.json'), 'w'), separators=(',', ':'))


if __name__ == '__main__':
    main()
