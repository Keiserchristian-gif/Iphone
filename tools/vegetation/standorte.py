#!/usr/bin/env python3
"""
Baumstandorte, Baumarten und Bewuchs für den FPV Sim (Agent vegetation).

Liest DGM1/DOM1 (LVermGeo RLP, dl-de/by-2-0), das Luftbild der Stadtdaten, ground_hint.png/water_mask.png
(tools/citypipeline) und OpenStreetMap (natural=tree mit genus/species, barrier=hedge, natural=scrub/shrubbery,
landuse=forest, ODbL) und schreibt:

  baumstandorte.bytes   einzelne Bäume: Stammfuß x/z (Unity-Meter), Höhe, Kronenradius, Art, Variante, Quelle
  bewuchs.bytes         Raster 2 m/Pixel (Klassen für Gräser, Wildblumen, Sträucher, Bodendecker, Laub) + Hecken

Bäume: Kronenspitzen als lokale Maxima des normalisierten Oberflächenmodells (DOM - DGM, geglättet), Suchradius
je nach Höhe (kleine Bäume dicht, große weit), nur wo das Luftbild grün ist und kein Gebäude steht. OSM-Bäume
geben die Art und die Stammposition (Bäume bis 4,5 m um sie herum werden auf sie geschoben); OSM-Bäume ohne
Krone im DOM (jung, neu gepflanzt) kommen klein dazu. Arten ohne OSM-Angabe nach Lage: Ufer (Pappel, Weide,
Platane), Hang/Wald (Eiche, Robinie, Ahorn, Linde), Straße/Platz (Platane, Linde, Spitzahorn, Rosskastanie),
Park (Mischung); Alleen/Gruppen bekommen dieselbe Art (Zellen von 30 m, Nachbarn mit OSM-Art färben ab).

Aufruf: standorte.py <geo-Ordner mit dgm1_*.tif, dom/dom1_*.tif, osm_full.json> <data/citydata> <Ausgabeordner>
"""
import glob, json, os, struct, sys, gzip
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

Image.MAX_IMAGE_PIXELS = None
OX, OY, OZ = 400880.0, 5580100.0, 60.0
RX0, RY0, SIZE = 399480.0, 5578696.0, 2304

SPECIES = ['Platane', 'Linde', 'Spitzahorn', 'Rosskastanie', 'Robinie', 'Pappel', 'Weide', 'Eiche']
VARIANTS = 3
GENUS = {'platanus': 0, 'tilia': 1, 'acer': 2, 'liquidambar': 2, 'aesculus': 3, 'robinia': 4, 'gleditsia': 4,
         'styphnolobium': 4, 'sophora': 4, 'populus': 5, 'salix': 6, 'quercus': 7, 'castanea': 3, 'fagus': 7,
         'carpinus': 1, 'betula': 4, 'fraxinus': 4, 'ginkgo': 1, 'prunus': 1, 'crataegus': 1, 'magnolia': 1,
         'malus': 1, 'sorbus': 4, 'alnus': 6, 'ulmus': 7, 'pyrus': 1, 'corylus': 1, 'juglans': 3}
# typische Mischungen ohne OSM-Angabe (Anteile je Art in der Reihenfolge von SPECIES)
MIX = {
    'ufer':   [0.30, 0.05, 0.05, 0.00, 0.00, 0.32, 0.28, 0.00],
    'hang':   [0.00, 0.12, 0.22, 0.04, 0.22, 0.00, 0.00, 0.40],
    'strasse': [0.36, 0.28, 0.20, 0.10, 0.06, 0.00, 0.00, 0.00],
    'park':   [0.18, 0.24, 0.18, 0.14, 0.08, 0.04, 0.02, 0.12],
}


def mosaic(pattern, x0=399000, y1=5581000, n=3000):
    import tifffile
    H = np.full((n, n), np.nan, np.float32)
    for f in glob.glob(pattern):
        p = os.path.basename(f).split('_')
        tx, ty = int(p[2]), int(p[3])
        H[(y1 // 1000 - ty - 1) * 1000:(y1 // 1000 - ty) * 1000, (tx - x0 // 1000) * 1000:(tx - x0 // 1000 + 1) * 1000] = tifffile.imread(f)
    return H


def main():
    geo, cd, out = sys.argv[1], sys.argv[2], sys.argv[3]
    os.makedirs(out, exist_ok=True)
    rng = np.random.default_rng(13)
    dgm = mosaic(os.path.join(geo, 'dgm1_32_*_*_1_rp_2024.tif'))
    dom = mosaic(os.path.join(geo, 'dom', 'dom1_32_*_*_1_rp_2024.tif'))
    # Ausschnitt der Stadt: Zeile 0 = Norden, 1 m/Pixel, (row, col) -> E = RX0 + col, N = RY0 + SIZE - row
    r0, c0 = int(5581000 - (RY0 + SIZE)), int(RX0 - 399000)
    dgm = dgm[r0:r0 + SIZE, c0:c0 + SIZE]
    chm = np.nan_to_num(dom[r0:r0 + SIZE, c0:c0 + SIZE] - dgm, nan=0.0)
    chm = np.clip(chm, 0, 45)
    hint = np.asarray(Image.open(os.path.join(cd, 'ground_hint.png')).convert('RGB'))[:SIZE, :SIZE]
    water = np.asarray(Image.open(os.path.join(cd, 'water_mask.png')))[:SIZE, :SIZE] > 127
    ortho = np.asarray(Image.open(os.path.join(cd, 'ortho.jpg')).resize((SIZE, SIZE), Image.BILINEAR), np.float32)
    R, G, B = ortho[..., 0], ortho[..., 1], ortho[..., 2]
    exg = 2 * G - R - B
    # grün im Luftbild; Kronen im Schatten (Wald am Hang) sind dunkel, dort genügt ein schwächeres Grün
    green = ndi.maximum_filter((exg > 10) & (G > 40) | (exg > 3) & (G > 18) & (G > R), size=3)
    built = ndi.binary_erosion(hint[..., 2] == 170, iterations=1)   # Grundriss eines Gebäudes

    # ---------------------------------------------------------------- Kronenspitzen
    sm = ndi.gaussian_filter(chm, 1.0)
    # eine Krone ist flächig: im 5x5-Fenster mindestens 60 % über 2 m (Fahnenmasten, Laternen, Kräne fallen weg)
    solid = ndi.uniform_filter((chm > 2.0).astype(np.float32), 5) > 0.6
    veg = (sm > 3.0) & green & solid & ~built & ~water
    trees = []
    taken = np.zeros_like(veg)
    for lo, hi, rad in ((20, 46, 5), (12, 20, 4), (6, 12, 3), (3, 6, 2)):
        fp = np.hypot(*np.mgrid[-rad:rad + 1, -rad:rad + 1]) <= rad
        mx = ndi.maximum_filter(sm, footprint=fp)
        peaks = veg & (sm == mx) & (sm >= lo) & (sm < hi)
        for r, c in zip(*np.nonzero(peaks)):
            # schon eine größere Krone in der Nähe: ihre Spitze, nicht ein neuer Baum
            if taken[r, c]:
                continue
            h = float(chm[max(0, r - 1):r + 2, max(0, c - 1):c + 2].max())
            trees.append([c + 0.5, r + 0.5, h, 0.0, -1, 'dom'])
            rr = int(max(2, h * 0.22))
            taken[max(0, r - rr):r + rr + 1, max(0, c - rr):c + rr + 1] = True
    print('Kronenspitzen', len(trees))

    # ---------------------------------------------------------------- OSM
    from pyproj import Transformer
    tf = Transformer.from_crs(4326, 25832, always_xy=True)
    osm = json.load(open(os.path.join(geo, 'osm_full.json')))
    nodes = {e['id']: (e['lon'], e['lat']) for e in osm['elements'] if e['type'] == 'node' and 'lon' in e}

    def px(lon, lat):
        x, y = tf.transform(lon, lat)
        return x - RX0, RY0 + SIZE - y

    osm_trees = []
    for e in osm['elements']:
        t = e.get('tags', {})
        if e['type'] == 'node' and t.get('natural') == 'tree' and 'lon' in e:
            c, r = px(e['lon'], e['lat'])
            if not (0 <= c < SIZE and 0 <= r < SIZE):
                continue
            g = (t.get('genus') or t.get('species') or t.get('taxon') or '').split(' ')[0].strip().lower()
            sp = GENUS.get(g, -1)
            osm_trees.append((c, r, sp, t))
    print('OSM-Bäume im Gebiet', len(osm_trees), 'mit Art', sum(1 for o in osm_trees if o[2] >= 0))
    arr = np.array([[t[0], t[1]] for t in trees])
    from scipy.spatial import cKDTree
    kd = cKDTree(arr)
    used = set()
    for c, r, sp, t in osm_trees:
        d, i = kd.query([c, r])
        if d < 4.5 and i not in used:
            used.add(i)
            trees[i][0], trees[i][1] = c, r      # Stamm, wo OSM ihn kennt
            trees[i][4] = sp
            trees[i][5] = 'osm'
        else:
            ri, ci = int(r), int(c)
            if built[ri, ci] or water[ri, ci]:
                continue
            h = float(chm[max(0, ri - 2):ri + 3, max(0, ci - 2):ci + 3].max())
            try:
                h = float(str(t.get('height', '')).replace('m', '').strip())
            except ValueError:
                pass
            if not (2.5 < h < 40):
                h = 4.5 + rng.uniform(0, 2.5)    # jung gepflanzt, im DOM 2024 noch nicht zu sehen
            trees.append([c, r, h, 0.0, sp, 'osm_neu'])
    print('Bäume', len(trees))

    # ---------------------------------------------------------------- Kronenradius: halber Abstand zum Nachbarn, je Höhe begrenzt
    arr = np.array([[t[0], t[1]] for t in trees])
    kd = cKDTree(arr)
    dist, _ = kd.query(arr, k=2)
    for t, d in zip(trees, dist[:, 1]):
        h = t[2]
        t[3] = float(np.clip(d * 0.62, 0.22 * h, 0.42 * h))

    # ---------------------------------------------------------------- Lage
    dwater = ndi.distance_transform_edt(~water)
    hard = (hint[..., 0] > 20)
    lawn = hint[..., 1] > 127
    gy, gx = np.gradient(ndi.gaussian_filter(np.nan_to_num(dgm, nan=60.0), 2.0))
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    dens = ndi.uniform_filter(veg.astype(np.float32), 31)   # Anteil Krone in 31 m: Wald
    forests = []
    for e in osm['elements']:
        t = e.get('tags', {})
        if e['type'] == 'way' and (t.get('landuse') == 'forest' or t.get('natural') == 'wood'):
            pts = [px(*nodes[n]) for n in e.get('nodes', []) if n in nodes]
            if len(pts) > 2:
                forests.append(pts)
    from PIL import ImageDraw
    fm = Image.new('L', (SIZE, SIZE), 0)
    dr = ImageDraw.Draw(fm)
    for p in forests:
        dr.polygon(p, fill=255)
    forest = np.asarray(fm) > 0

    def context(c, r):
        ri, ci = min(SIZE - 1, int(r)), min(SIZE - 1, int(c))
        if dwater[ri, ci] < 28 and dgm[ri, ci] - OZ < 9:
            return 'ufer'
        if forest[ri, ci] or slope[ri, ci] > 14 or dens[ri, ci] > 0.55:
            return 'hang'
        if hard[ri, ci] and not lawn[ri, ci]:
            return 'strasse'
        return 'park'

    # Arten: OSM-Art färbt auf Nachbarn derselben Lage ab (Alleen), sonst je 30-m-Zelle eine Hauptart
    tagged = [(t[0], t[1], t[4]) for t in trees if t[4] >= 0]
    kdt = cKDTree(np.array([[a, b] for a, b, _ in tagged])) if tagged else None
    cell_choice = {}
    for t in trees:
        if t[4] >= 0:
            continue
        ctx = context(t[0], t[1])
        if kdt is not None and ctx in ('strasse', 'park', 'ufer'):
            d, i = kdt.query([t[0], t[1]])
            if d < 22 and rng.random() < 0.8:
                t[4] = tagged[i][2]
                continue
        key = (int(t[0] // 30), int(t[1] // 30), ctx)
        if key not in cell_choice:
            cell_choice[key] = int(rng.choice(len(SPECIES), p=np.array(MIX[ctx]) / sum(MIX[ctx])))
        if ctx == 'strasse' and rng.random() < 0.85 or ctx != 'strasse' and rng.random() < 0.5:
            t[4] = cell_choice[key]
        else:
            t[4] = int(rng.choice(len(SPECIES), p=np.array(MIX[ctx]) / sum(MIX[ctx])))

    # ---------------------------------------------------------------- schreiben
    src = {'dom': 0, 'osm': 1, 'osm_neu': 2}
    counts = np.zeros(len(SPECIES), int)
    buf = bytearray(b'FPVB')
    buf += struct.pack('<ii', 1, len(trees))
    for c, r, h, cr, sp, s in trees:
        x = RX0 + c - OX
        z = (RY0 + SIZE - r) - OY
        counts[sp] += 1
        var = int(rng.integers(VARIANTS))
        buf += struct.pack('<ffHHBBBB', x, z, int(h * 100), int(cr * 100), sp, var, src[s], int(rng.integers(256)))
    open(os.path.join(out, 'baumstandorte.bytes'), 'wb').write(gzip.compress(bytes(buf), 9))
    stats = {'baeume': len(trees), 'arten': {SPECIES[i]: int(counts[i]) for i in range(len(SPECIES))},
             'quellen': {k: sum(1 for t in trees if t[5] == k) for k in src},
             'hoehe_p10_50_90': [float(np.percentile([t[2] for t in trees], p)) for p in (10, 50, 90)]}
    print(json.dumps(stats, ensure_ascii=False))
    json.dump(stats, open(os.path.join(out, 'baumstandorte_stat.json'), 'w'), ensure_ascii=False, indent=1)

    # ---------------------------------------------------------------- Bewuchs, 2 m/Pixel
    # Klassen: 0 nichts, 1 Rasen (gemäht: nur an Rändern Halme), 2 Wiese/Wildwuchs (hohe Gräser, Wildblumen),
    # 3 Unterwuchs unter Kronen (Bodendecker, Moos, Laub), 4 Strauchfläche (Gebüsch, scrub), 5 Hecke
    low = (sm > 0.4) & (sm < 3.0) & green & ~built & ~water
    fm = Image.new('L', (SIZE, SIZE), 0)
    dr = ImageDraw.Draw(fm)
    hedges = []
    for e in osm['elements']:
        t = e.get('tags', {})
        if e['type'] != 'way':
            continue
        pts = [px(*nodes[n]) for n in e.get('nodes', []) if n in nodes]
        if len(pts) < 2:
            continue
        if t.get('natural') in ('scrub', 'shrubbery') or t.get('landuse') == 'flowerbed':
            if len(pts) > 2:
                dr.polygon(pts, fill=4 if t.get('landuse') != 'flowerbed' else 2)
        if t.get('barrier') == 'hedge':
            hedges.append(pts)
    osmcls = np.asarray(fm)
    cls = np.zeros((SIZE, SIZE), np.uint8)
    greenground = green & ~hard & ~built & ~water & (sm < 0.4)
    cls[greenground & lawn] = 1
    cls[greenground & ~lawn] = 2
    under = veg | ndi.binary_dilation(veg, iterations=1)
    cls[under & ~hard & ~built & ~water] = 3
    cls[low & ~hard] = 4
    cls[osmcls == 4] = 4
    cls[osmcls == 2] = 2
    # Ränder von Rasen an Wegen, Mauern und Häusern: Wildwuchs (Klasse 2 auf 1,5 m)
    edge = (cls == 1) & ndi.binary_dilation(hard | built, iterations=2)
    cls[edge] = 2
    cls2 = cls.reshape(SIZE // 2, 2, SIZE // 2, 2)
    # 2-m-Pixel: die häufigste Klasse
    flat = cls2.transpose(0, 2, 1, 3).reshape(SIZE // 2, SIZE // 2, 4)
    oh = np.stack([(flat == k).sum(-1) for k in range(6)], -1)
    small = oh.argmax(-1).astype(np.uint8)
    small = small[::-1]       # Zeile 0 = Süden, wie das Gelände in Unity
    hb = bytearray(b'FPVG')
    hb += struct.pack('<iiff', 2, SIZE // 2, RX0 - OX, RY0 - OY)
    hb += struct.pack('<f', 2.0)
    hb += small.tobytes()
    hb += struct.pack('<i', len(hedges))
    for pts in hedges:
        hb += struct.pack('<i', len(pts))
        for c, r in pts:
            hb += struct.pack('<ff', RX0 + c - OX, (RY0 + SIZE - r) - OY)
    open(os.path.join(out, 'bewuchs.bytes'), 'wb').write(gzip.compress(bytes(hb), 9))
    print('Bewuchs: Klassen', {k: int((small == k).sum()) for k in range(6)}, 'Hecken', len(hedges))
    Image.fromarray((np.array([[0, 0, 0], [120, 200, 90], [230, 220, 60], [40, 90, 30], [150, 60, 160], [255, 0, 0]], np.uint8)[small[::-1]])).save(os.path.join(out, 'bewuchs_vorschau.png'))


if __name__ == '__main__':
    main()
