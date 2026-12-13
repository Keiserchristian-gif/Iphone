"""
Zugriff auf den Geodaten-Auszug (data/festung/geo.npz, geo.json; tools/festung/geodaten.py) für den Generator.

Höhen werden so abgetastet, wie das Spielgelände sie hat (CityImporter.BuildTerrain): Rasterwert (Zeile r von
Norden, Spalte c) liegt bei x = X0 + c, z = Z1 - r (der Auszug liegt im Raster von terrain.raw), dazwischen bilinear.
"""
import json, os
import numpy as np
from shapely.geometry import Polygon, LineString, Point
from shapely.ops import unary_union

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
DATA = os.path.join(ROOT, 'data', 'festung')


class Geo:
    def __init__(self, folder=DATA):
        z = np.load(os.path.join(folder, 'geo.npz'))
        self.dgm = z['dgm'].astype(np.float64)
        self.dom = z['dom'].astype(np.float64)
        self.X0, self.X1, self.Z0, self.Z1 = [float(v) for v in z['box']]
        g = json.load(open(os.path.join(folder, 'geo.json')))
        self.lod2 = g['lod2']
        self.ways = g['osm_ways']
        self.nodes = g['osm_nodes']
        self.attribution = g['attribution']
        self.way = {w['id']: w for w in self.ways}

    # ---------------------------------------------------------------- Höhen
    def _bil(self, A, x, z):
        x = np.asarray(x, np.float64); z = np.asarray(z, np.float64)
        c = np.clip(x - self.X0, 0, A.shape[1] - 1.001)
        r = np.clip(self.Z1 - z, 0, A.shape[0] - 1.001)
        c0 = np.floor(c).astype(int); r0 = np.floor(r).astype(int)
        tc = c - c0; tr = r - r0
        return (A[r0, c0] * (1 - tc) * (1 - tr) + A[r0, c0 + 1] * tc * (1 - tr) +
                A[r0 + 1, c0] * (1 - tc) * tr + A[r0 + 1, c0 + 1] * tc * tr)

    def ground(self, x, z):
        """Gelände (DGM1) wie im Spiel."""
        return self._bil(self.dgm, x, z)

    def surface(self, x, z):
        """Oberfläche (DOM1) mit Gebäuden, Mauern und Bäumen."""
        return self._bil(self.dom, x, z)

    def dom_in(self, poly, q=60, erode=1.0):
        """Perzentil der DOM-Werte (Rastermitten) im Polygon (vorher um erode Meter verkleinert)."""
        p = poly.buffer(-erode) if poly.buffer(-erode).area > 4 else poly
        x0, z0, x1, z1 = p.bounds
        xs = np.arange(np.floor(x0), np.ceil(x1) + 1)
        zs = np.arange(np.floor(z0), np.ceil(z1) + 1)
        X, Z = np.meshgrid(xs, zs)
        from shapely import contains_xy
        inside = contains_xy(p, X.ravel(), Z.ravel())
        if inside.sum() < 3:
            return float(np.median(self.surface(X.ravel(), Z.ravel())))
        v = self.surface(X.ravel()[inside], Z.ravel()[inside])
        return float(np.percentile(v, q))

    # ---------------------------------------------------------------- OSM
    def polygons(self, pred):
        out = []
        for w in self.ways:
            if w['closed'] and len(w['pts']) >= 4 and pred(w['tags']):
                p = Polygon(w['pts'])
                if not p.is_valid:
                    p = p.buffer(0)
                if p.geom_type == 'Polygon' and p.area > 1:
                    out.append((w, p))
        return out

    def lines(self, pred):
        return [(w, LineString(w['pts'])) for w in self.ways if len(w['pts']) >= 2 and pred(w['tags'])]


def tag_h(tags, key, default=None):
    v = tags.get(key)
    if v is None:
        return default
    try:
        return float(str(v).split()[0].replace(',', '.'))
    except ValueError:
        return default
