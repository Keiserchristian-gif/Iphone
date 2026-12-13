"""
Kleiner Mesh-Baukasten für den Festungsgenerator und das Binärformat, das Unity liest (Editor/FestungImport.cs,
Runtime/Core/FestungData.cs).

Koordinaten sind Unity-Koordinaten (x Ost, y oben, z Nord, Meter). Ein Dreieck (a, b, c) zeigt nach außen, wenn
cross(b - a, c - a) nach außen zeigt (Unitys Vorderseite, wie tools/citypipeline/buildings.py).

Datei festung.bytes (gzip), Little Endian:
  'FPVF', int32 Version (1), int32 Anzahl Objekte
  je Objekt: int32 Namenslänge, UTF-8-Name, int32 Anzahl Vertices nv, int32 Anzahl Teilmeshes ns,
             float32 x3 Minimum, float32 x3 Größe (Bounding Box),
             ns x (int32 Materialnummer, int32 Indexzahl),
             nv x uint16 x3 Position (0..65535 über die Box), nv x int16 x3 Normale (x 32767),
             nv x float32 x2 uv, Indizes je Teilmesh (uint16 wenn nv <= 65535, sonst uint32)
"""
import gzip, math, struct
import numpy as np
import mapbox_earcut as ec


class Mesh:
    """Dreiecke je Material; Vertices werden nicht geteilt, außer der Aufrufer gibt sie gemeinsam an."""

    def __init__(self):
        self.P, self.N, self.UV = [], [], []
        self.I = {}            # Material -> Liste von Index-Arrays
        self.n = 0

    def add(self, mat, P, N, UV, I):
        P = np.asarray(P, np.float64).reshape(-1, 3)
        if len(P) == 0:
            return
        N = np.asarray(N, np.float64).reshape(-1, 3)
        UV = np.asarray(UV, np.float64).reshape(-1, 2)
        I = np.asarray(I, np.int64).reshape(-1, 3)
        self.P.append(P); self.N.append(N); self.UV.append(UV)
        self.I.setdefault(mat, []).append(I + self.n)
        self.n += len(P)

    def merge(self, other):
        base = self.n
        self.P += other.P; self.N += other.N; self.UV += other.UV
        for m, L in other.I.items():
            self.I.setdefault(m, []).extend(I + base for I in L)
        self.n += other.n

    def tris(self):
        return sum(len(I) for L in self.I.values() for I in L)

    def arrays(self):
        if self.n == 0:
            return None
        P = np.vstack(self.P); N = np.vstack(self.N); UV = np.vstack(self.UV)
        l = np.linalg.norm(N, axis=1, keepdims=True)
        N = np.where(l > 1e-9, N / np.maximum(l, 1e-9), [0, 1, 0])
        subs = {m: np.vstack(L) for m, L in self.I.items() if L}
        return P, N, UV, subs

    # ------------------------------------------------------------------ Grundformen
    def quad(self, mat, a, b, c, d, uv=None, n=None):
        """Viereck a-b-c-d; ohne n zeigt die Vorderseite dorthin, wohin cross(b - a, c - a) zeigt."""
        P = np.array([a, b, c, d], np.float64)
        if n is None:
            n = np.cross(P[1] - P[0], P[2] - P[0])
            if np.linalg.norm(n) < 1e-12:
                n = np.cross(P[2] - P[0], P[3] - P[0])
        n = np.asarray(n, np.float64); n = n / max(np.linalg.norm(n), 1e-12)
        if uv is None:
            uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
        I = np.array([[0, 1, 2], [0, 2, 3]])
        orient(P, I, n)
        self.add(mat, P, [n] * 4, uv, I)

    def poly(self, mat, ring, holes=(), n=None, uvf=None):
        """Ebenes Polygon (3D-Ringe), Normale n (zeigt zum Betrachter). uvf(P) -> uv."""
        ring = np.asarray(ring, np.float64)
        allp = [ring] + [np.asarray(h, np.float64) for h in holes]
        P = np.vstack(allp)
        if n is None:
            n = newell(ring)
        n = np.asarray(n, np.float64); n = n / np.linalg.norm(n)
        u, v = basis(n)
        c = P.mean(0)
        P2 = np.stack([(P - c) @ u, (P - c) @ v], 1)
        rings = np.cumsum([len(r) for r in allp]).astype(np.uint32)
        idx = ec.triangulate_float64(P2, rings)
        if len(idx) == 0:
            return
        I = idx.reshape(-1, 3).astype(np.int64)
        orient(P, I, n)
        self.add(mat, P, np.tile(n, (len(P), 1)), uvf(P) if uvf else P2, I)


def newell(ring):
    """Flächennormale eines Rings: die Richtung, in die cross(b - a, c - a) für die Ringfolge zeigt."""
    n = np.zeros(3)
    for i in range(len(ring)):
        a, b = ring[i], ring[(i + 1) % len(ring)]
        n += [(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])]
    return n / max(np.linalg.norm(n), 1e-12)


def basis(n):
    a = np.array([0, 1.0, 0]) if abs(n[1]) < 0.9 else np.array([1.0, 0, 0])
    u = np.cross(a, n); u /= np.linalg.norm(u)
    return u, np.cross(n, u)


def orient(P, I, n):
    """Dreiecke so drehen, dass cross(b - a, c - a) in Richtung n zeigt."""
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    f = np.einsum('ij,j->i', np.cross(b - a, c - a), n) < 0
    I[f] = I[f][:, [0, 2, 1]]


def grid_tris(nu, nv, flip=False):
    """Dreiecke eines nu x nv Gitters (Zeilen v, Spalten u, Index v * nu + u)."""
    u = np.arange(nu - 1); v = np.arange(nv - 1)
    U, V = np.meshgrid(u, v)
    a = (V * nu + U).ravel(); b = a + 1; c = a + nu + 1; d = a + nu
    I = np.concatenate([np.stack([a, c, b], 1), np.stack([a, d, c], 1)])
    return I[:, [0, 2, 1]] if flip else I


# ---------------------------------------------------------------------- Datei
def write(path, objects):
    """objects: Liste (Name, Mesh). Materialnummern sind die Schlüssel der Meshes (int)."""
    out = bytearray(b'FPVF') + struct.pack('<ii', 1, 0)
    count = 0
    for name, m in objects:
        a = m.arrays() if m is not None else None
        if a is None:
            continue
        P, N, UV, subs = a
        lo = P.min(0); size = np.maximum(P.max(0) - lo, 1e-4)
        q = np.clip(np.round((P - lo) / size * 65535), 0, 65535).astype('<u2')
        nq = np.clip(np.round(N * 32767), -32767, 32767).astype('<i2')
        nb = name.encode('utf-8')
        out += struct.pack('<i', len(nb)) + nb
        out += struct.pack('<ii', len(P), len(subs))
        out += struct.pack('<3f', *lo) + struct.pack('<3f', *size)
        keys = sorted(subs)
        for k in keys:
            out += struct.pack('<ii', int(k), subs[k].size)
        out += q.tobytes() + nq.tobytes() + UV.astype('<f4').tobytes()
        it = '<u2' if len(P) <= 65535 else '<u4'
        for k in keys:
            out += subs[k].astype(it).tobytes()
        count += 1
    struct.pack_into('<i', out, 8, count)
    with gzip.open(path, 'wb', compresslevel=9) as f:
        f.write(bytes(out))
    return count


def read(path):
    """Gegenstück zu write: Liste (Name, P, N, UV, {Material: Indizes (k x 3)})."""
    b = gzip.open(path, 'rb').read()
    assert b[:4] == b'FPVF'
    ver, cnt = struct.unpack_from('<ii', b, 4)
    o = 12; res = []
    for _ in range(cnt):
        ln, = struct.unpack_from('<i', b, o); o += 4
        name = b[o:o + ln].decode('utf-8'); o += ln
        nv, ns = struct.unpack_from('<ii', b, o); o += 8
        lo = np.array(struct.unpack_from('<3f', b, o)); o += 12
        size = np.array(struct.unpack_from('<3f', b, o)); o += 12
        subs = []
        for _ in range(ns):
            subs.append(struct.unpack_from('<ii', b, o)); o += 8
        q = np.frombuffer(b, '<u2', nv * 3, o).reshape(-1, 3); o += nv * 6
        nq = np.frombuffer(b, '<i2', nv * 3, o).reshape(-1, 3); o += nv * 6
        uv = np.frombuffer(b, '<f4', nv * 2, o).reshape(-1, 2); o += nv * 8
        P = lo + q / 65535.0 * size
        N = nq / 32767.0
        it, isz = ('<u2', 2) if nv <= 65535 else ('<u4', 4)
        S = {}
        for mat, ic in subs:
            S[mat] = np.frombuffer(b, it, ic, o).reshape(-1, 3).astype(np.int64); o += ic * isz
        res.append((name, P, N, uv, S))
    return res
