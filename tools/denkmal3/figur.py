"""The bronze group of the Kaiser-Wilhelm-Denkmal as signed distance primitives (Agent denkmal3).

Read from the photos in docs/agenten/REFERENZ.md (dk_00 to dk_22, deutsches_eck_00 to _04; only looked at, never used as
texture or model) and the measured sheet in docs/agenten/DENKMAL.md:
  - horse walking, left fore raised (knee forward, cannon hanging, hoof about 2 m above the slab), right hind trailing,
    head flexed to the chest and turned a little to the left (towards the genius), ears up, mane on the right side
  - the emperor upright, pickelhaube-like helmet with laurel band, visor in front only, tall horsehair plume falling back,
    moustache and side whiskers, chin shaved; tunic with epaulettes, sash, orders; marshal's baton in the right fist,
    reins in the left hand; a heavy rough cloak over both shoulders hanging down both flanks almost to the hocks
  - the genius left of the left fore, about 9 m high, long gown in vertical folds, bare arms, crown with cross in her left
    hand and laurel wreath with ribbons before her, hair parted in the middle, two feathered wings, the outer one long and
    spread almost level beyond the slab, the inner one steep behind the horse's chest
Units are metres of the finished statue; the group is scaled at the end so that the plume reaches 13.86 m over the slab.
"""
import numpy as np

import sdf
from sdf import Scene, rot_axes, euler

TOP = 13.86          # height of the plume's tip over the slab (DOM 39.7 m - pedestal 25 m - slab 0.84 m)
PLINTH = 0.16        # the bronze base plate the figures stand on

HAIR = (0.022, 9.0, 0.22, 1)        # streaks along the strand
FUR = (0.030, 5.0, 1.0, 0)          # the rough cloak
SKIN = (0.004, 3.0, 1.0, 0)         # cast skin, very faint
LEAF = (0.035, 16.0, 1.0, 2)        # laurel


def V(*a):
    return np.array(a, float)


# ====================================================================== horse

def horse(S):
    g = 'horse'
    B = dict(group=g, zone='horse')
    # ---- trunk: rib cage, belly, withers, back, loins, croup, haunches, chest
    S.ell(V(0, 6.15, 0.9), V(1.48, 2.0, 2.85), k=0, noise=SKIN, **B)                       # rib cage
    S.ell(V(0, 5.75, -0.9), V(1.42, 1.65, 2.4), k=0.6, **B)                                # belly
    S.ell(V(0, 7.95, 2.0), V(0.62, 0.75, 1.55), R=euler(-12, 0, 0), k=0.6, **B)            # withers
    S.ell(V(0, 7.55, 0.2), V(1.05, 0.75, 2.2), k=0.6, **B)                                 # back under the saddle
    S.ell(V(0, 7.65, -2.2), V(1.22, 0.85, 1.6), k=0.6, **B)                                # loins / croup
    S.ell(V(0, 7.45, -3.35), V(1.05, 0.95, 1.25), R=euler(18, 0, 0), k=0.5, **B)           # croup to tail
    for s in (1, -1):
        x = s
        S.ell(V(0.72 * x, 6.95, -3.05), V(0.82, 1.45, 1.55), R=euler(8, 0, 0), k=0.45, **B)     # haunch (gluteus)
        S.ell(V(0.82 * x, 5.9, -3.7), V(0.7, 1.55, 1.0), R=euler(-14, 0, 0), k=0.4, **B)        # biceps femoris
        S.ell(V(0.55 * x, 5.7, -4.35), V(0.45, 1.25, 0.55), R=euler(-8, 0, 0), k=0.35, **B)     # semitendinosus
        S.ell(V(1.18 * x, 7.55, -2.35), V(0.28, 0.3, 0.32), k=0.35, **B)                        # point of hip
        # shoulder blade and the triceps mass
        S.ell(V(0.88 * x, 7.05, 2.85), V(0.58, 1.75, 0.95), R=euler(-38, 0, 0), k=0.45, **B)
        S.ell(V(0.92 * x, 5.35, 3.15), V(0.62, 0.95, 0.95), k=0.4, **B)                          # triceps
        S.ell(V(0.62 * x, 5.75, 4.25), V(0.62, 0.95, 0.62), k=0.4, **B)                          # pectoral
        S.ell(V(0.95 * x, 6.55, 4.15), V(0.42, 0.45, 0.42), k=0.35, **B)                         # point of shoulder
    S.ell(V(0, 4.65, 2.2), V(0.95, 0.55, 1.2), k=0.6, **B)                                 # girth / brisket
    S.ell(V(0, 5.6, 4.45), V(0.8, 0.9, 0.55), k=0.45, **B)                                 # breast between the forelegs

    # ---- neck: arched and thick, head flexed to the chest, slightly turned to the left
    neck = [V(0, 7.2, 3.3), V(-0.02, 8.45, 4.05), V(-0.1, 9.5, 4.55), V(-0.18, 10.15, 4.75), V(-0.22, 10.5, 4.85)]
    S.tube(neck, [1.22, 1.05, 0.85, 0.7, 0.62], k=0.5, flat=0.74, fdir=(1, 0, 0), **B)
    crest = [V(0, 8.45, 1.9), V(0, 9.45, 2.65), V(-0.05, 10.3, 3.55), V(-0.14, 10.85, 4.3), V(-0.22, 11.0, 4.85)]
    S.tube(crest, [0.45, 0.48, 0.45, 0.4, 0.34], k=0.45, flat=0.72, fdir=(1, 0, 0), **B)
    for s in (1, -1):
        S.tube([V(0.72 * s, 6.55, 4.35), V(0.55 * s - 0.05, 8.2, 4.75), V(0.36 * s - 0.15, 9.75, 4.95)], [0.38, 0.33, 0.26], k=0.4, **B)

    # ---- head (built nose along +z, then flexed 60 degrees and turned 12 degrees to the left)
    S.push(euler(0, -12, 0) @ euler(60, 0, 0) @ euler(0, 0, 4), t=V(-0.24, 10.85, 5.0))
    S.ell(V(0, -0.25, 0.45), V(0.5, 0.45, 0.65), k=0.3, **B)                                  # skull
    for s in (1, -1):
        S.ell(V(0.3 * s, -0.72, 0.42), V(0.27, 0.5, 0.52), k=0.25, **B)                       # jowls
        S.ell(V(0.47 * s, -0.2, 0.8), V(0.13, 0.14, 0.17), k=0.08, **B)                       # eye
        S.ell(V(0.42 * s, -0.03, 0.74), V(0.17, 0.09, 0.24), k=0.12, **B)                     # brow
        S.ell(V(0.47 * s, 0.07, 0.42), V(0.12, 0.1, 0.14), k=0.12, op='sub', **B)             # hollow over the eye
        S.ell(V(0.36 * s, -0.4, 1.3), V(0.16, 0.18, 0.4), k=0.15, **B)                        # facial crest
        S.ell(V(0.29 * s, -0.36, 2.66), V(0.11, 0.17, 0.14), R=euler(0, 8 * s, 0), k=0.06, **B)   # nostril wing
        S.ell(V(0.27 * s, -0.4, 2.8), V(0.06, 0.11, 0.09), R=euler(-10, 15 * s, 0), k=0.05, op='sub', **B)  # nostril
        S.cone(V(0.32 * s, -0.78, 2.22), V(0.15 * s, -0.8, 2.86), 0.035, 0.03, k=0.03, op='sub', **B)      # mouth
        # ears: up and a little forward in the end, hollow in front
        S.cone(V(0.27 * s, 0.18, 0.08), V(0.43 * s, 0.82, -0.6), 0.18, 0.035, k=0.12, flat=0.5, fdir=(0, 0.6, 0.8), **B)
        S.ell(V(0.37 * s, 0.52, -0.25), V(0.07, 0.3, 0.06), R=rot_axes(y=V(0.16 * s, 0.64, -0.68)), k=0.05, op='sub', **B)
    S.cone(V(0, -0.3, 0.85), V(0, -0.42, 2.3), 0.44, 0.33, k=0.3, flat=0.78, fdir=(1, 0, 0), **B)   # face
    S.ell(V(0, -0.47, 2.5), V(0.36, 0.42, 0.45), k=0.25, **B)                                 # muzzle
    S.cone(V(0, -0.95, 0.55), V(0, -0.86, 2.15), 0.26, 0.17, k=0.25, flat=0.8, fdir=(1, 0, 0), **B)  # lower jaw
    S.ell(V(0, -0.84, 2.3), V(0.2, 0.16, 0.22), k=0.12, **B)                                  # chin
    S.cone(V(-0.15, -0.79, 2.88), V(0.15, -0.79, 2.88), 0.035, 0.035, k=0.03, op='sub', **B)
    # forelock between the ears, falling over the forehead
    for i, dx in enumerate((-0.12, -0.04, 0.05, 0.13)):
        S.tube([V(dx, 0.32, 0.05), V(dx * 1.4, 0.3, 0.35), V(dx * 1.8 + 0.03, 0.15, 0.75), V(dx * 2.0 + 0.05, 0.0, 1.0 + 0.06 * i)],
               [0.11, 0.1, 0.08, 0.04], k=0.08, flat=0.6, fdir=(0, 1, 0), noise=HAIR, group=g, zone='hair')
    S.pop()

    # ---- legs
    def foreleg(el, kn, fl, co, toe, s):
        S.ell(el + V(0.02 * s, -0.4, 0.1), V(0.38, 0.85, 0.42), R=rot_axes(y=el - kn), k=0.35, **B)   # forearm muscle
        S.tube([el, el + (kn - el) * 0.55, kn], [0.42, 0.3, 0.25], k=0.3, flat=0.85, fdir=(1, 0, 0), **B)
        S.ell(kn, V(0.25, 0.3, 0.29), R=rot_axes(y=el - kn), k=0.12, **B)                      # knee
        S.cone(kn, fl, 0.2, 0.17, k=0.12, flat=0.8, fdir=(1, 0, 0), **B)                       # cannon
        back = np.cross(fl - kn, V(1, 0, 0)); back /= np.linalg.norm(back)
        S.cone(kn + (fl - kn) * 0.15 - back * 0.13, fl - back * 0.12, 0.09, 0.1, k=0.08, **B)  # tendon
        S.ell(fl, V(0.22, 0.24, 0.26), R=rot_axes(y=kn - fl), k=0.1, **B)                      # fetlock
        S.cone(fl, co, 0.17, 0.17, k=0.08, **B)                                               # pastern
        S.cone(co, toe, 0.2, 0.27, k=0.05, zone='hoof', group=g)                               # hoof
        S.torus(co, 0.205, 0.035, R=rot_axes(y=co - toe), k=0.04, zone='hoof', group=g)        # coronet band

    def hindleg(st, hk, fl, co, toe, s):
        S.ell((st + hk) * 0.5 + V(0.04 * s, 0.25, -0.12), V(0.42, 1.0, 0.5), R=rot_axes(y=st - hk), k=0.35, **B)   # gaskin
        S.tube([st, hk], [0.46, 0.26], k=0.35, flat=0.8, fdir=(1, 0, 0), **B)
        S.ell(hk, V(0.24, 0.32, 0.33), R=rot_axes(y=st - hk), k=0.12, **B)                     # hock
        up = st - hk; up /= np.linalg.norm(up)
        behind = np.cross(V(1, 0, 0), up); behind /= np.linalg.norm(behind)
        S.ell(hk + up * 0.28 - behind * 0.3, V(0.12, 0.18, 0.13), k=0.12, **B)                 # point of hock
        S.cone(hk, fl, 0.21, 0.18, k=0.12, flat=0.8, fdir=(1, 0, 0), **B)                      # cannon
        S.cone(hk - up * 0.3 - behind * 0.16, fl - behind * 0.12, 0.09, 0.1, k=0.08, **B)
        S.ell(fl, V(0.23, 0.25, 0.27), R=rot_axes(y=hk - fl), k=0.1, **B)
        S.cone(fl, co, 0.18, 0.18, k=0.08, **B)
        S.cone(co, toe, 0.21, 0.28, k=0.05, zone='hoof', group=g)
        S.torus(co, 0.215, 0.035, R=rot_axes(y=co - toe), k=0.04, zone='hoof', group=g)

    # right fore planted, left fore raised with the knee forward
    foreleg(V(0.88, 4.45, 3.45), V(0.78, 2.4, 3.85), V(0.76, 0.82, 4.0), V(0.76, 0.42, 4.18), V(0.76, 0.12, 4.38), 1)
    foreleg(V(-0.9, 4.55, 3.55), V(-0.84, 3.95, 5.35), V(-0.78, 2.45, 5.05), V(-0.76, 2.1, 4.72), V(-0.76, 1.95, 4.42), -1)
    # left hind under the body, right hind trailing
    hindleg(V(-1.02, 4.95, -2.3), V(-0.88, 2.65, -3.6), V(-0.8, 0.85, -3.2), V(-0.8, 0.44, -3.02), V(-0.8, 0.12, -2.8), -1)
    hindleg(V(1.02, 4.9, -2.65), V(0.86, 2.75, -4.35), V(0.8, 0.92, -4.75), V(0.8, 0.48, -4.7), V(0.8, 0.12, -4.45), 1)

    # ---- tail: from the dock out and down behind the hind legs to hock height, swinging back at the end
    dock = [V(0, 7.95, -4.3), V(0.02, 7.7, -4.85), V(0.05, 7.05, -5.2)]
    S.tube(dock, [0.36, 0.3, 0.26], k=0.25, **B)
    rng = np.random.default_rng(3)
    for i in range(26):
        a = (i / 25.0 - 0.5)
        sx = a * 0.75 + rng.normal(0, 0.05)
        ph = rng.uniform(0, 6.28)
        L = 1.0 - abs(a) * 0.35 + rng.normal(0, 0.05)
        pts = [V(sx * 0.4, 7.5, -4.95), V(sx * 0.8, 6.5, -5.35 - 0.05 * np.sin(ph))]
        for j, y in enumerate((5.4, 4.3, 3.3)):
            yy = 7.5 - (7.5 - y) * L
            pts.append(V(sx * (1.0 + 0.2 * j) + 0.08 * np.sin(ph + j * 1.7), yy, -5.5 - 0.22 * j - 0.1 * np.sin(ph + j)))
        pts.append(pts[-1] + V(0.1 * a, -0.25 * L, -0.45 - 0.15 * L))       # the end swings back
        S.tube(pts, [0.17, 0.16, 0.14, 0.12, 0.09, 0.04], k=0.12, flat=0.7, fdir=(0, 0, 1), noise=HAIR, group=g, zone='hair')
    return S


def horse_mane(S, F):
    """Locks of the mane falling to the right side of the neck, laid on the surface of the neck (field F)."""
    crest = np.array([V(-0.22, 11.05, 4.85), V(-0.14, 10.92, 4.3), V(-0.05, 10.4, 3.55), V(0, 9.55, 2.65), V(0, 8.6, 1.95)])
    curve, _ = sdf.catmull(crest, 0.05)
    seg = np.linalg.norm(np.diff(curve, axis=0), axis=1); s = np.concatenate([[0], np.cumsum(seg)])
    rng = np.random.default_rng(11)
    n = 30
    for i in range(n):
        u = (i + 0.5) / n * s[-1]
        j = np.searchsorted(s, u); root = curve[min(j, len(curve) - 1)]
        L = 1.0 + 0.35 * np.sin(i * 1.3) + rng.normal(0, 0.08)
        tw = rng.uniform(-0.15, 0.15)
        raw = [root + V(0.02, 0.12, 0), root + V(0.3, 0.05, tw * 0.3), root + V(0.55, -0.35 * L, tw), root + V(0.65, -0.75 * L, tw * 1.3),
               root + V(0.6, -1.05 * L, tw * 1.6 + 0.1)]
        pts = np.array(raw)
        pts[1:] = F.project(pts[1:], offset=0.07)
        pts[-1] += V(0.06, 0.02, 0.06)        # the ends curl a little away from the neck
        S.tube(pts, [0.14, 0.13, 0.11, 0.08, 0.035], k=0.1, flat=0.55, fdirs=lambda t: (1, 0.2, 0), noise=HAIR, group='horse', zone='hair')


def horse_tack(S, F):
    """Bridle, reins, breast strap, saddle cloth and saddle, laid on the surface of the horse (field F)."""
    T = dict(group='horse', zone='tack')
    # head frame as in horse()
    Q = euler(0, -12, 0) @ euler(60, 0, 0) @ euler(0, 0, 4); t0 = V(-0.24, 10.85, 5.0)
    H = lambda p: np.asarray(p, float) @ Q.T + t0

    def strap(local_pts, r=0.055, off=0.04, flat=0.5, n=None):
        p = np.array([H(q) for q in local_pts])
        if n is not None:
            p, _ = sdf.catmull(p, n)
        p = F.project(p, offset=off)
        S.begin_chain()
        for a, b in zip(p[:-1], p[1:]):
            nrm = F.grad(((a + b) * 0.5)[None])[0]
            S.cone(a, b, r, r, k=0.03, flat=flat, fdir=nrm, world=True, **T)
        S.end_chain()
        return p

    for s in (1, -1):
        strap([V(0.05 * s, 0.32, 0.0), V(0.45 * s, 0.15, 0.05), V(0.52 * s, -0.4, 0.3), V(0.4 * s, -0.85, 0.55), V(0.33 * s, -0.78, 2.1)], n=0.08)   # crown + cheek
        strap([V(0.5 * s, -0.25, 0.3), V(0.3 * s, -1.0, 0.25), V(0, -1.12, 0.3)], n=0.08)       # throat latch
        S.push(Q, t=t0)
        S.torus(V(0.38 * s, -0.78, 2.18), 0.15, 0.035, R=rot_axes(y=V(1, 0, 0)), k=0.02, **T)          # bit ring
        S.torus(V(0.37 * s, -0.95, 2.2), 0.1, 0.03, R=rot_axes(y=V(1, 0, 0)), k=0.02, **T)
        S.cone(V(0.38 * s, -0.78, 2.18), V(0.36 * s, -1.2, 2.0), 0.035, 0.03, k=0.02, **T)            # curb shank
        S.pop()
    strap([V(-0.5, -0.02, 0.62), V(0, 0.12, 0.62), V(0.5, -0.02, 0.62)], n=0.08)                 # brow band
    # nose band right round the face
    ang = np.linspace(0, 2 * np.pi, 25)
    strap([V(0.42 * np.sin(a), -0.5 + 0.42 * np.cos(a), 1.95) for a in ang], r=0.06, off=0.045)
    # chin chain
    S.push(Q, t=t0)
    for i in range(7):
        x = -0.3 + i * 0.1
        S.torus(V(x, -1.02, 2.15), 0.05, 0.022, R=rot_axes(y=V(1, 0, 0.3)), k=0.0, **T)
    S.pop()
    # reins from the bit rings to the emperor's left hand, sagging a little
    hand = V(-0.42, 9.55, 1.45)
    for s in (1, -1):
        ring = H(V(0.38 * s, -0.78, 2.18))
        mid1 = ring + (hand - ring) * 0.33 + V(0.12 * s, -0.25, 0)
        mid2 = ring + (hand - ring) * 0.66 + V(0.12 * s, -0.25, 0)
        pts = np.array([ring, mid1, mid2, hand + V(0.08 * s, 0, 0)])
        # keep them outside the neck
        d, _ = F(pts)
        n = F.grad(pts)
        pts = pts + np.maximum(0.12 - d, 0)[:, None] * n
        S.tube(pts, 0.05, k=0.02, world=True, **T)
    # breast strap with the ring in the middle of the chest (photo dk_02)
    ringc = F.project(V(0, 6.2, 5.0)[None], offset=0.06)[0]
    S.torus(ringc, 0.2, 0.05, R=rot_axes(y=V(0, 0, 1)), k=0.02, **T)
    for s in (1, -1):
        p = np.array([ringc + V(0.18 * s, 0.05, 0), V(0.95 * s, 6.55, 4.2), V(1.45 * s, 6.65, 2.6), V(1.5 * s, 6.9, 1.6)])
        p, _ = sdf.catmull(p, 0.1)
        p = F.project(p, offset=0.04)
        S.begin_chain()
        for a, b in zip(p[:-1], p[1:]):
            S.cone(a, b, 0.07, 0.07, k=0.03, flat=0.45, fdir=F.grad(((a + b) * 0.5)[None])[0], world=True, **T)
        S.end_chain()
        p = np.array([ringc + V(0.05 * s, -0.15, 0), V(0.3 * s, 5.3, 4.65), V(0.35 * s, 4.65, 3.7), V(0.25 * s, 4.15, 2.3)])
        p, _ = sdf.catmull(p, 0.1)
        p = F.project(p, offset=0.04)
        S.begin_chain()
        for a, b in zip(p[:-1], p[1:]):
            S.cone(a, b, 0.06, 0.06, k=0.03, flat=0.45, fdir=F.grad(((a + b) * 0.5)[None])[0], world=True, **T)
        S.end_chain()
    # girth
    ang = np.linspace(-1.35, 1.35, 21)
    p = np.array([V(1.6 * np.sin(a), 6.15 - 1.95 * np.cos(a) + 0.0, 1.3) for a in ang])
    p = F.project(p, offset=0.05)
    S.begin_chain()
    for a, b in zip(p[:-1], p[1:]):
        S.cone(a, b, 0.12, 0.12, k=0.03, flat=0.4, fdir=F.grad(((a + b) * 0.5)[None])[0], world=True, **T)
    S.end_chain()
    # saddle cloth (Schabracke) with the pointed corner at the back, and the saddle's cantle and pommel
    S.shell(V(0, 6.15, 0.55), V(1.5, 2.0, 2.85), thick=0.04, offset=0.03, clip_c=(0, 1.35, -0.2), clip_h=(1.7, 0.8, 1.25),
            k=0.02, group='horse', zone='tack')
    for s in (1, -1):
        S.shell(V(0, 6.15, 0.55), V(1.5, 2.0, 2.85), thick=0.04, offset=0.03, R=euler(0, 0, 0),
                clip_c=(1.2 * s, 0.25, -1.25), clip_h=(0.35, 0.35, 0.25), k=0.02, group='horse', zone='tack')
    S.ell(V(0, 8.2, -0.65), V(0.75, 0.28, 0.25), R=euler(-25, 0, 0), k=0.06, **T)              # cantle
    S.ell(V(0, 8.2, 1.35), V(0.55, 0.25, 0.22), R=euler(20, 0, 0), k=0.06, **T)                # pommel
    for s in (1, -1):
        p = np.array([V(1.15 * s, 8.15, 0.55), V(1.48 * s, 6.5, 0.85), V(1.62 * s, 5.05, 1.05)])
        S.tube(p, 0.055, k=0.02, flat=0.4, fdir=(1, 0, 0), **T)                                  # stirrup leather


# ====================================================================== the emperor

def rider(S):
    g = 'rider'
    U = dict(group=g, zone='uniform')
    K = dict(group=g, zone='skin')
    # seat, thighs round the horse, high boots in the stirrups
    S.ell(V(0, 8.55, 0.4), V(0.92, 0.5, 0.72), k=0, **U)
    for s in (1, -1):
        hip, mid, knee = V(0.55 * s, 8.6, 0.55), V(1.22 * s, 8.15, 1.05), V(1.52 * s, 7.25, 1.5)
        S.tube([hip, mid, knee], [0.5, 0.42, 0.31], k=0.3, **U)
        ankle = V(1.6 * s, 5.05, 1.12)
        S.ell(knee + V(0.02 * s, 0.12, 0.05), V(0.36, 0.32, 0.36), k=0.08, zone='boot', group=g)            # boot top over the knee
        S.tube([knee, V(1.58 * s, 6.3, 1.15), ankle], [0.3, 0.29, 0.2], k=0.15, zone='boot', group=g)
        S.ell(V(1.58 * s, 6.25, 1.02), V(0.24, 0.55, 0.24), k=0.2, zone='boot', group=g)                       # calf
        S.cone(V(1.6 * s, 4.82, 0.92), V(1.6 * s, 4.78, 1.82), 0.19, 0.13, k=0.15, zone='boot', group=g)     # foot
        S.ell(V(1.6 * s, 4.95, 0.95), V(0.17, 0.2, 0.18), k=0.12, zone='boot', group=g)                      # heel
        S.cone(V(1.6 * s, 4.75, 0.72), V(1.6 * s, 4.8, 0.88), 0.03, 0.04, k=0.02, zone='tack', group=g)      # spur
        S.torus(V(1.6 * s, 4.66, 1.45), 0.22, 0.045, R=rot_axes(y=V(0, 0, 1)), k=0.02, zone='tack', group=g)  # stirrup iron
        S.box(V(1.6 * s, 4.58, 1.45), V(0.2, 0.03, 0.12), rnd=0.02, k=0.02, zone='tack', group=g)
    # torso: upright, broad chest, tunic
    S.ell(V(0, 9.25, 0.42), V(0.82, 0.8, 0.62), k=0.4, **U)
    S.ell(V(0, 10.3, 0.5), V(0.98, 0.88, 0.68), k=0.45, **U)
    for s in (1, -1):
        S.ell(V(0.88 * s, 10.95, 0.42), V(0.42, 0.36, 0.42), k=0.3, **U)
    S.cone(V(0, 11.05, 0.45), V(0, 11.62, 0.52), 0.34, 0.31, k=0.15, **K)                     # neck
    S.cone(V(0, 11.3, 0.47), V(0, 11.68, 0.5), 0.37, 0.36, k=0.04, zone='braid', group=g)     # stand collar
    S.shell(V(0, 9.25, 0.42), V(0.82, 0.8, 0.62), thick=0.06, offset=0.03, clip_c=(0, -0.05, 0), clip_h=(1, 0.11, 1), k=0.02,
            zone='braid', group=g)                                                             # belt
    S.ell(V(0, 9.25, 1.06), V(0.14, 0.12, 0.05), k=0.02, zone='braid', group=g)                # buckle
    for i in range(7):                                                                         # buttons down the front
        y = 9.55 + i * 0.22
        S.ell(V(0, y, 0.5 + 0.66 * np.sqrt(max(0.0, 1 - ((y - 10.3) / 0.88) ** 2)) + 0.02), V(0.055, 0.055, 0.035), k=0.015, zone='braid', group=g)
    # sash from the left shoulder to the right hip
    a, b = V(-0.75, 11.05, 0.8), V(0.75, 9.15, 0.95)
    sash = [a + (b - a) * t for t in np.linspace(0, 1, 9)]
    sash = [p + V(0, 0, 0.12 + 0.18 * np.sin(np.pi * t)) for p, t in zip(sash, np.linspace(0, 1, 9))]
    S.tube(sash, 0.13, k=0.04, flat=0.35, fdir=(0, 0.3, 1), zone='braid', group=g)
    # orders on the left breast
    S.ell(V(-0.42, 10.45, 1.12), V(0.16, 0.16, 0.04), R=euler(-8, -20, 0), k=0.02, noise=(0.012, 30, 1, 2), zone='braid', group=g)
    for i, (x, y) in enumerate(((-0.25, 10.85), (-0.42, 10.88), (-0.58, 10.82))):
        S.ell(V(x, y, 1.03), V(0.06, 0.08, 0.025), R=euler(-15, -15, 0), k=0.01, zone='braid', group=g)
    # epaulettes with bullion fringes
    for s in (1, -1):
        c = V(1.0 * s, 11.27, 0.45)
        S.ell(c, V(0.36, 0.1, 0.33), R=euler(0, 0, -14 * s), k=0.04, zone='braid', group=g)
        for j in range(13):
            an = np.pi * (j / 12.0) - np.pi / 2
            p0 = c + V(s * (0.26 + 0.08 * np.cos(an)), -0.04, 0.3 * np.sin(an))
            S.cone(p0, p0 + V(0.12 * s, -0.24, 0), 0.04, 0.035, k=0.02, zone='braid', group=g)
    # right arm forward, fist round the baton; left arm with the reins before the body
    S.tube([V(1.08, 11.0, 0.42), V(1.3, 10.2, 0.42), V(1.32, 9.75, 0.5)], [0.33, 0.29, 0.25], k=0.25, **U)
    S.tube([V(1.32, 9.75, 0.5), V(1.34, 9.95, 1.15), V(1.3, 10.05, 1.55)], [0.25, 0.22, 0.17], k=0.15, **U)
    S.cone(V(1.31, 10.03, 1.45), V(1.3, 10.06, 1.58), 0.2, 0.2, k=0.03, zone='braid', group=g)  # cuff
    S.ell(V(1.3, 10.07, 1.76), V(0.18, 0.21, 0.19), k=0.08, **K)                               # fist
    S.ell(V(1.18, 10.12, 1.86), V(0.06, 0.08, 0.1), k=0.05, **K)                               # thumb
    S.tube([V(-1.08, 11.0, 0.42), V(-1.28, 10.15, 0.35), V(-1.25, 9.7, 0.4)], [0.33, 0.29, 0.25], k=0.25, **U)
    S.tube([V(-1.25, 9.7, 0.4), V(-0.85, 9.6, 1.0), V(-0.55, 9.57, 1.3)], [0.25, 0.22, 0.17], k=0.15, **U)
    S.cone(V(-0.62, 9.57, 1.24), V(-0.52, 9.57, 1.33), 0.2, 0.2, k=0.03, zone='braid', group=g)
    S.ell(V(-0.42, 9.56, 1.45), V(0.2, 0.18, 0.19), R=euler(0, 40, 0), k=0.08, **K)
    # marshal's baton, upright in the right fist, the lower end at the thigh
    a, b = V(1.27, 8.85, 1.55), V(1.55, 12.0, 1.98)
    S.cone(a, b, 0.11, 0.11, k=0.0, group='staff', zone='braid')
    ax = (b - a) / np.linalg.norm(b - a)
    for t in (0.0, 1.0):
        p = a + (b - a) * t
        S.cone(p - ax * 0.12, p + ax * 0.12, 0.145, 0.145, k=0.03, group='staff', zone='braid')
    for t in np.linspace(0.12, 0.88, 7):
        S.torus(a + (b - a) * t, 0.11, 0.03, R=rot_axes(y=ax), k=0.0, group='staff', zone='braid')
    head(S)


def head(S):
    """The emperor's head after the original head in the museum (photo dk_03): helmet with laurel band, star, visor and
    chin scales, the plume of horsehair, deep eyes, big nose, moustache sweeping out into the side whiskers."""
    g = 'rider'
    K = dict(group=g, zone='skin')
    Hz = dict(group=g, zone='hair')
    M = dict(group=g, zone='helmet')
    S.push(euler(-4, 0, 0), t=V(0, 12.12, 0.55))
    S.ell(V(0, 0.1, -0.05), V(0.39, 0.45, 0.46), k=0.0, **K)                    # cranium
    S.ell(V(0, -0.15, 0.17), V(0.33, 0.42, 0.33), k=0.2, **K)                   # face
    S.ell(V(0, -0.42, 0.2), V(0.25, 0.17, 0.24), k=0.15, **K)                   # jaw and chin (shaved)
    S.ell(V(0, -0.5, 0.34), V(0.12, 0.08, 0.08), k=0.1, **K)                    # chin
    S.ell(V(0, 0.06, 0.4), V(0.3, 0.07, 0.1), k=0.1, **K)                       # brow
    for s in (1, -1):
        S.ell(V(0.14 * s, -0.01, 0.42), V(0.1, 0.065, 0.09), k=0.05, op='sub', **K)   # eye socket
        S.ell(V(0.14 * s, -0.015, 0.37), V(0.065, 0.06, 0.06), k=0.02, **K)          # eyeball
        S.ell(V(0.14 * s, 0.02, 0.395), V(0.085, 0.03, 0.06), R=euler(-15, 0, 0), k=0.015, **K)   # heavy upper lid
        S.ell(V(0.14 * s, -0.075, 0.41), V(0.075, 0.025, 0.045), k=0.02, **K)        # bag under the eye
        S.ell(V(0.21 * s, -0.13, 0.32), V(0.12, 0.11, 0.12), k=0.08, **K)            # cheek
        S.ell(V(0.065 * s, -0.215, 0.5), V(0.045, 0.04, 0.045), k=0.03, **K)         # wing of the nose
        S.ell(V(0.04 * s, -0.24, 0.52), V(0.018, 0.012, 0.025), k=0.01, op='sub', **K)
        S.ell(V(0.4 * s, -0.02, -0.06), V(0.06, 0.15, 0.1), k=0.03, **K)             # ear
        # side whiskers: from in front of the ear down the cheek, rolling out at the jaw
        S.ell(V(0.35 * s, -0.2, 0.1), V(0.11, 0.27, 0.17), R=euler(10, 0, -8 * s), k=0.05, noise=(0.014, 22, 0.3, 1), **Hz)
        S.ell(V(0.37 * s, -0.4, 0.2), V(0.12, 0.12, 0.14), k=0.05, noise=(0.014, 22, 0.5, 1), **Hz)
        # moustache: under the nose, outwards and a little up at the ends, joining the whiskers
        S.tube([V(0.02 * s, -0.275, 0.5), V(0.12 * s, -0.31, 0.47), V(0.25 * s, -0.33, 0.39), V(0.36 * s, -0.3, 0.29), V(0.41 * s, -0.25, 0.2)],
               [0.045, 0.065, 0.06, 0.05, 0.03], k=0.03, flat=0.7, fdir=(0, 1, 0), noise=(0.01, 26, 0.3, 1), **Hz)
    S.cone(V(0, 0.0, 0.47), V(0, -0.17, 0.56), 0.05, 0.07, k=0.05, **K)        # nose
    S.ell(V(0, -0.2, 0.55), V(0.07, 0.06, 0.06), k=0.03, **K)
    S.ell(V(0, -0.37, 0.42), V(0.1, 0.03, 0.045), k=0.02, **K)                  # lower lip
    # helmet: crown, laurel band, visor, star, chin scales
    S.shell(V(0, 0.32, -0.04), V(0.43, 0.42, 0.5), thick=0.0, clip_c=(0, 0.5, 0), clip_h=(1, 0.42, 1), k=0.0, **M)
    S.shell(V(0, 0.24, -0.03), V(0.44, 0.3, 0.51), thick=0.05, offset=0.03, clip_c=(0, 0.04, 0), clip_h=(1, 0.08, 1), k=0.02,
            noise=LEAF, **M)                                                    # laurel band
    S.shell(V(0, 0.15, 0.22), V(0.44, 0.03, 0.42), R=euler(14, 0, 0), thick=0.0, clip_c=(0, 0, 0.3), clip_h=(1, 1, 0.3), k=0.02, **M)  # visor
    S.ell(V(0, 0.56, 0.3), V(0.2, 0.2, 0.05), R=euler(-35, 0, 0), k=0.02, noise=(0.012, 30, 1, 2), **M)       # star
    S.ell(V(0, 0.57, 0.33), V(0.07, 0.07, 0.03), R=euler(-35, 0, 0), k=0.01, **M)
    S.box(V(0, 0.52, -0.42), V(0.25, 0.03, 0.12), R=euler(-40, 0, 0), rnd=0.02, k=0.02, **M)                  # rear rib
    for s in (1, -1):
        p = [V(0.42 * s, 0.17, 0.02), V(0.42 * s, 0.0, 0.08), V(0.4 * s, -0.18, 0.14), V(0.35 * s, -0.38, 0.17)]
        c, _ = sdf.catmull(p, 0.05)
        for q in c:
            S.ell(q, V(0.04, 0.03, 0.045), k=0.01, **M)
        S.ell(V(0.43 * s, 0.18, 0.02), V(0.03, 0.06, 0.06), k=0.01, **M)                                      # rosette
    # the plume of horsehair: up from the holder on top, over and down behind to the nape
    S.cone(V(0, 0.7, -0.02), V(0, 0.86, -0.04), 0.1, 0.08, k=0.03, **M)
    rng = np.random.default_rng(5)
    for i in range(34):
        a = (i / 33.0 - 0.5)
        x0 = a * 0.32
        top = 1.62 - abs(a) * 0.35 + rng.normal(0, 0.03)
        back = -0.18 - abs(a) * 0.1
        pts = [V(x0 * 0.4, 0.82, 0.0), V(x0 * 0.8, 1.25, 0.06), V(x0 * 1.1, top, -0.08), V(x0 * 1.3, top - 0.12, back - 0.32),
               V(x0 * 1.5, 0.95, back - 0.55), V(x0 * 1.6 + rng.normal(0, 0.02), 0.35 + rng.normal(0, 0.05), back - 0.62)]
        S.tube(pts, [0.07, 0.1, 0.1, 0.09, 0.07, 0.04], k=0.06, noise=(0.016, 14, 0.25, 1), **Hz)
    S.pop()


# ====================================================================== the cloak

def cloak(S, rider_horse):
    """A heavy, rough mantle over both shoulders: a cape round the shoulders and long panels down the back and both
    flanks of the horse, as rows of vertical folds (round cones) blended into one surface (photos dk_01, dk_04, dk_06)."""
    g = 'cloak'
    C = dict(group=g, zone='cloak')
    F = rider_horse
    rng = np.random.default_rng(17)
    # cape over the shoulders
    S.shell(V(0, 10.75, 0.25), V(1.32, 0.75, 0.9), thick=0.07, offset=0.04, clip_c=(0, 0.35, -0.25), clip_h=(1.6, 0.6, 1.0),
            k=0.05, noise=FUR, **C)
    S.shell(V(0, 10.75, 0.25), V(1.32, 0.75, 0.9), thick=0.07, offset=0.04, clip_c=(0, 0.35, 0.65), clip_h=(1.6, 0.6, 0.25),
            k=0.05, noise=FUR, **C)
    n = 46
    for i in range(n):
        u = i / (n - 1.0)                  # 0 = right front edge, 0.5 = middle of the back, 1 = left front edge
        th = np.radians(-25 + 230 * u)
        s = 1.0 if u < 0.5 else -1.0
        side = abs(np.cos(th))             # 1 at the flanks, 0 at the back
        top = V(1.3 * np.cos(th), 10.75, 0.25 - 0.82 * np.sin(th))
        jit = rng.normal(0, 0.04)
        r = 0.19 + 0.05 * np.sin(i * 2.1) + rng.normal(0, 0.015)
        if side > 0.45:
            # flank panels: from the shoulder outside the hip, down the horse's side to the hem
            zfront = 0.15 - (1 - side) * 1.3
            pts = [top,
                   V(s * 1.55, 9.6, top[2] - 0.1),
                   V(s * 1.78, 8.3, zfront - 0.35 + jit),
                   V(s * 1.92, 6.6, zfront - 0.55 + jit),
                   V(s * 1.98, 5.0, zfront - 0.75 + jit)]
            hem = 2.3 + 1.6 * (1 - side) ** 1.5 + 0.9 * max(0.0, side - 0.97) * 30 + rng.normal(0, 0.12)
            hem = min(hem, 4.4)
            pts.append(V(s * 1.95, hem, zfront - 0.85 + jit))
        else:
            # back panel: down the back, over the cantle and onto the croup, falling to its sides
            ox = np.cos(th) * 1.6
            pts = [top, V(ox * 0.8, 9.7, -0.85), V(ox, 8.85, -1.35), V(ox * 1.25, 8.7, -2.1),
                   V(ox * 1.35 + 0.0, 8.35, -2.55 - 0.2 * np.sin(i))]
        pts = np.array(pts)
        # keep the folds outside the horse and the rider
        for _ in range(3):
            d, _ = F(pts[1:])
            nrm = F.grad(pts[1:])
            push = np.maximum(r + 0.1 - d, 0.0)
            pts[1:] += push[:, None] * nrm
        rr = np.full(len(pts), r); rr[0] = r * 0.7; rr[-1] = r * 0.85
        S.tube(pts, rr, k=0.24, noise=FUR, **C)


# ====================================================================== the genius

def genius(S):
    g = 'genius'
    K = dict(group=g, zone='gskin')
    D = dict(group=g, zone='gown')
    Hh = dict(group=g, zone='ghair')
    S.push(euler(0, -8, 0), t=V(-3.05, 0.0, 2.75))
    # ---- body under the gown
    S.ell(V(0, 6.75, 0.0), V(0.74, 0.85, 0.48), k=0, **D)                       # rib cage
    S.ell(V(0, 5.8, 0.0), V(0.56, 0.55, 0.42), k=0.35, **D)                     # waist
    S.ell(V(0, 4.85, -0.02), V(0.86, 0.75, 0.56), k=0.4, **D)                   # hips
    for s in (1, -1):
        S.ell(V(0.3 * s, 6.55, 0.36), V(0.27, 0.27, 0.22), k=0.15, **D)          # breast
        S.ell(V(0.82 * s, 7.28, -0.02), V(0.3, 0.24, 0.3), k=0.25, **D)          # shoulder
    S.cone(V(0, 7.3, -0.02), V(0, 7.95, 0.05), 0.27, 0.23, k=0.15, **K)        # neck
    S.ell(V(0.45, 7.25, 0.12), V(0.4, 0.2, 0.3), k=0.2, **K)                    # bare right shoulder (gown slipped off)
    # ---- the skirt: vertical folds from the waist to the ground, the right knee forward
    n = 30
    rng = np.random.default_rng(23)
    for i in range(n):
        a = 2 * np.pi * i / n
        r0 = 0.62; r1 = 1.12 + 0.12 * np.sin(3 * a)
        top = V(r0 * np.sin(a), 5.6, r0 * np.cos(a) * 0.75)
        mid = V(0.95 * np.sin(a), 3.2, 0.8 * np.cos(a) * 0.85)
        bot = V(r1 * np.sin(a), 0.22, r1 * np.cos(a) * 0.9 + 0.1)
        if np.cos(a) > 0.3 and np.sin(a) > -0.1:
            mid = mid + V(0, 0, 0.22)                        # knee
        rr = 0.17 + 0.04 * np.sin(i * 1.7) + rng.normal(0, 0.01)
        S.tube([top, V(0.9 * np.sin(a), 4.6, 0.72 * np.cos(a)), mid, bot + V(0, 0.15, 0)], [rr * 0.7, rr, rr * 1.1, rr * 1.25], k=0.2, **D)
    S.ell(V(0.3, 2.7, 0.5), V(0.36, 0.4, 0.34), k=0.3, **D)                     # knee under the cloth
    # hem lying on the ground, behind her a fall of cloth onto the plinth
    S.ell(V(0, 0.18, 0.05), V(1.2, 0.2, 1.05), k=0.25, noise=(0.02, 4, 1, 0), **D)
    S.tube([V(-0.6, 4.5, -0.6), V(-0.9, 2.5, -1.1), V(-1.1, 0.35, -1.5)], [0.3, 0.35, 0.4], k=0.3, **D)
    S.tube([V(0.3, 4.5, -0.7), V(0.6, 2.5, -1.2), V(0.9, 0.35, -1.7)], [0.3, 0.38, 0.42], k=0.3, **D)
    # bodice: cloth slanting over the breast from the left shoulder
    for j in range(5):
        y = 7.05 - j * 0.28
        p = [V(-0.85, y + 0.25, 0.1), V(-0.2, y, 0.47 - 0.03 * j), V(0.45, y - 0.45, 0.38), V(0.75, y - 0.8, 0.05)]
        S.tube(p, 0.1, k=0.12, **D)
    # feet in sandals, the toes out under the hem
    for s, dz in ((1, 0.25), (-1, 0.0)):
        S.cone(V(0.32 * s, 0.32, 0.55 + dz), V(0.36 * s, 0.2, 1.25 + dz), 0.15, 0.11, k=0.08, **K)
        for t in (0.35, 0.6):
            S.torus(V(0.33 * s, 0.32, 0.6 + dz + t * 0.6), 0.15, 0.022, R=rot_axes(y=V(0.05 * s, -0.15, 0.98)), k=0.01, zone='gown', group=g)
    # ---- arms bare, hands forward at the hips
    S.tube([V(0.84, 7.2, -0.02), V(0.98, 6.45, 0.05), V(0.95, 5.95, 0.18)], [0.21, 0.17, 0.14], k=0.15, **K)
    S.tube([V(0.95, 5.95, 0.18), V(0.65, 5.55, 0.65), V(0.32, 5.3, 0.9)], [0.14, 0.12, 0.09], k=0.1, **K)
    S.ell(V(0.22, 5.25, 0.98), V(0.12, 0.08, 0.16), R=euler(0, -40, 0), k=0.05, **K)
    S.tube([V(-0.84, 7.2, -0.02), V(-0.98, 6.45, 0.05), V(-0.95, 5.95, 0.2)], [0.21, 0.17, 0.14], k=0.15, **K)
    S.tube([V(-0.95, 5.95, 0.2), V(-0.8, 5.6, 0.7), V(-0.62, 5.5, 1.0)], [0.14, 0.12, 0.09], k=0.1, **K)
    S.ell(V(-0.56, 5.5, 1.1), V(0.12, 0.08, 0.15), R=euler(0, 30, 0), k=0.05, **K)
    # crown with cross (left hand), laurel wreath with two ribbons (before her)
    Cz = dict(group='crown', zone='crown')
    c = V(-0.56, 5.72, 1.15)
    S.torus(c, 0.26, 0.06, k=0.02, **Cz)
    S.cone(c + V(0, -0.02, 0), c + V(0, 0.12, 0), 0.27, 0.27, k=0.03, **Cz)
    for an in (0, 90):
        R = euler(0, an, 0)
        S.push(R, t=c + V(0, 0.12, 0))
        S.torus(V(0, 0, 0), 0.25, 0.04, R=rot_axes(y=V(0, 0, 1)), k=0.02, **Cz)
        S.pop()
    S.ell(c + V(0, 0.38, 0), V(0.09, 0.09, 0.09), k=0.02, **Cz)                 # orb
    S.box(c + V(0, 0.55, 0), V(0.025, 0.12, 0.025), k=0.01, **Cz)              # cross
    S.box(c + V(0, 0.58, 0), V(0.08, 0.025, 0.025), k=0.01, **Cz)
    S.box(c + V(0, -0.03, 0), V(0.3, 0.08, 0.3), op='sub', k=0.0, **Cz)       # the lower half of the arches inside the band
    wc = V(-0.15, 5.05, 1.12)
    S.torus(wc, 0.42, 0.08, R=rot_axes(y=V(0, 0.45, 1)), k=0.0, noise=LEAF, group='crown', zone='wreath')
    for s in (1, -1):
        p = [wc + V(0.12 * s, -0.38, 0.12), wc + V(0.2 * s, -0.8, 0.15), wc + V(0.18 * s, -1.25, 0.12), wc + V(0.26 * s, -1.55, 0.18)]
        S.tube(p, 0.04, k=0.01, flat=0.35, fdir=(0, 0, 1), group='crown', zone='wreath')
        S.ell(p[-1] + V(0, -0.12, 0), V(0.07, 0.15, 0.07), k=0.02, noise=(0.012, 30, 0.3, 1), group='crown', zone='wreath')
    # ---- head: oval face, hair parted in the middle and falling to the shoulders
    S.push(euler(6, 0, 0), t=V(0, 8.45, 0.08))
    S.ell(V(0, 0.08, -0.05), V(0.37, 0.43, 0.42), k=0, **K)
    S.ell(V(0, -0.15, 0.13), V(0.29, 0.37, 0.3), k=0.2, **K)
    S.ell(V(0, -0.38, 0.2), V(0.16, 0.13, 0.17), k=0.12, **K)
    S.ell(V(0, 0.03, 0.34), V(0.24, 0.05, 0.08), k=0.08, **K)
    for s in (1, -1):
        S.ell(V(0.12 * s, -0.04, 0.36), V(0.08, 0.05, 0.07), k=0.04, op='sub', **K)
        S.ell(V(0.12 * s, -0.045, 0.32), V(0.055, 0.045, 0.05), k=0.015, **K)
        S.ell(V(0.12 * s, -0.015, 0.345), V(0.07, 0.022, 0.045), k=0.012, **K)
        S.ell(V(0.17 * s, -0.17, 0.3), V(0.1, 0.09, 0.1), k=0.06, **K)
    S.cone(V(0, -0.02, 0.4), V(0, -0.19, 0.47), 0.04, 0.05, k=0.04, **K)       # nose
    S.ell(V(0, -0.29, 0.38), V(0.08, 0.025, 0.035), k=0.015, **K)               # upper lip
    S.ell(V(0, -0.33, 0.37), V(0.07, 0.025, 0.035), k=0.015, **K)               # lower lip
    S.cone(V(-0.07, -0.31, 0.405), V(0.07, -0.31, 0.405), 0.01, 0.01, k=0.008, op='sub', **K)
    S.shell(V(0, 0.1, -0.06), V(0.39, 0.45, 0.44), thick=0.05, offset=0.02, clip_c=(0, 0.25, -0.1), clip_h=(1, 0.45, 0.6),
            k=0.03, noise=(0.014, 16, 0.3, 1), **Hh)
    for i in range(18):
        a = np.radians(-150 + 300 * i / 17.0)
        top = V(0.05 * np.sign(np.sin(a)) + 0.33 * np.sin(a), 0.25, 0.32 * np.cos(a) - 0.08)
        lo = V(0.42 * np.sin(a) * 1.25, -0.95 - 0.1 * np.cos(a), 0.3 * np.cos(a) - 0.25)
        if np.cos(a) > 0.6:
            continue
        S.tube([top, V(0.42 * np.sin(a), -0.1, 0.36 * np.cos(a) - 0.12), lo], [0.07, 0.09, 0.05], k=0.06, noise=HAIR, **Hh)
    S.pop()
    # ---- wings: the outer (left) one long and spread nearly level, the inner (right) one steep and back
    wing(S, [V(-0.35, 7.05, -0.42), V(-1.55, 7.85, -0.75), V(-2.9, 8.35, -0.7), V(-4.75, 8.55, -1.0)], outer=True)
    wing(S, [V(0.35, 7.05, -0.42), V(0.95, 8.4, -1.05), V(1.25, 9.6, -1.65), V(1.35, 10.6, -2.45)], outer=False)
    S.pop()


def wing(S, bone, outer):
    """Feathers in four rows along the wing's bone: coverts, secondaries hanging down, primaries fanning at the tip."""
    W = dict(group='wings', zone='wing')
    bone = np.array(bone)
    curve, t = sdf.catmull(bone, 0.05)
    S.tube(bone, [0.22, 0.2, 0.15, 0.06], k=0.1, **W)
    # the wing's plane: along the bone and "down" (where the feathers hang)
    span = bone[-1] - bone[0]; span /= np.linalg.norm(span)
    down = V(0, -1, -0.35) if outer else V(0, -0.35, -1.0)
    down -= span * np.dot(down, span); down /= np.linalg.norm(down)
    nrm = np.cross(span, down)
    seg = np.linalg.norm(np.diff(curve, axis=0), axis=1); s = np.concatenate([[0], np.cumsum(seg)]); s /= s[-1]

    def at(u):
        j = min(np.searchsorted(s, u), len(curve) - 1)
        return curve[j]
    rows = [(0.0, 0.95, 26, 0.38, 0.17), (0.25, 0.98, 22, 0.75, 0.2), (0.38, 0.97, 18, 1.4, 0.24)]
    for row, (u0, u1, n, L, w) in enumerate(rows):
        for i in range(n):
            u = u0 + (u1 - u0) * i / (n - 1.0)
            p = at(u)
            # feathers turn outwards towards the tip
            tip = (u - 0.55) / 0.45 if u > 0.55 else 0.0
            dirv = down * (1 - 0.6 * tip) + span * (0.25 + 1.1 * tip)
            dirv /= np.linalg.norm(dirv)
            Lr = L * (1.0 + 0.6 * tip) * (0.75 if not outer and row == 2 else 1.0)
            c = p + dirv * (Lr * 0.5 + 0.1 * row) + nrm * (0.03 * row)
            Rm = rot_axes(z=dirv, y=nrm)
            S.ell(c, V(w, 0.055, Lr * 0.55), R=Rm, k=0.04, noise=(0.006, 22, 0.3, 1), **W)
    # the primaries at the tip, long and separate
    for i in range(7):
        a = i / 6.0
        p = at(0.82 + 0.17 * a)
        dirv = down * (0.55 - 0.5 * a) + span * (0.9 + 0.3 * a)
        dirv /= np.linalg.norm(dirv)
        L = (1.9 - 0.35 * abs(a - 0.4)) * (1.0 if outer else 0.7)
        S.ell(p + dirv * L * 0.5, V(0.2, 0.05, L * 0.52), R=rot_axes(z=dirv, y=nrm), k=0.03, noise=(0.006, 22, 0.3, 1), **W)


# ====================================================================== plinth

def plinth(S):
    P = dict(group='plinth', zone='plinth')
    rng = np.random.default_rng(31)
    S.box(V(-1.15, PLINTH * 0.5 - 0.06, -0.2), V(2.35, PLINTH * 0.5 + 0.06, 5.55), rnd=0.06, k=0, noise=(0.025, 1.5, 1, 0), **P)
    S.ell(V(-3.0, PLINTH - 0.15, 2.7), V(1.55, 0.2, 1.75), k=0.25, **P)
    for i in range(10):
        c = V(rng.uniform(-3.2, 0.9), PLINTH - 0.04, rng.uniform(-5.2, 5.2))
        S.ell(c, V(rng.uniform(0.3, 0.7), 0.06, rng.uniform(0.3, 0.8)), k=0.3, **P)


# ====================================================================== assembly

GROUPS = ['horse', 'rider', 'staff', 'cloak', 'genius', 'crown', 'wings', 'plinth']


def build(log=print):
    S = Scene()
    for gname in GROUPS:
        S.gid(gname)
    horse(S)
    Fh = sdf.Field(S.array(), len(S.groups), margin=1.0, cs=0.6)
    horse_mane(S, Fh)
    horse_tack(S, Fh)
    rider(S)
    Frh = sdf.Field(S.array(), len(S.groups), margin=1.2, cs=0.6)
    cloak(S, Frh)
    genius(S)
    plinth(S)
    P = S.array()
    # lift everything onto the plinth and scale the group to the measured height
    lo, hi = sdf.prim_bounds(P)
    top = hi[:, 1].max()
    log(f'{len(P)} primitives, {len(S.groups)} groups, top {top:.2f}')
    return P, S


def finish(P, scale, lift):
    """Scale the group about the slab centre and lift it by `lift` (the plinth stays on the slab)."""
    Q = P.copy()
    t = Q[:, sdf.F_TYPE].astype(int)
    Q[:, sdf.F_A:sdf.F_A + 3] *= scale
    cone = t == sdf.T_CONE
    Q[cone, sdf.F_B:sdf.F_B + 3] *= scale
    Q[~cone, sdf.F_B:sdf.F_B + 3] *= scale
    Q[:, sdf.F_R1] *= scale; Q[:, sdf.F_R2] *= scale
    Q[:, sdf.F_K] *= scale; Q[:, sdf.F_NAMP] *= scale; Q[:, sdf.F_NFREQ] /= scale
    Q[:, sdf.F_CC:sdf.F_CC + 6] *= scale
    Q[:, sdf.F_A + 1] += lift
    Q[cone, sdf.F_B + 1] += lift
    return Q
