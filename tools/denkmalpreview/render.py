"""Draws the statue group written by Program.cs (figur.json) to look at it without Unity.

Use: python3 render.py <figur.json> <out.png> [view ...]
A view is name or name:key=value,...: front, side, back, three (3/4 front left), head, rider, genius, top. A small software
rasteriser: Unity's axes (x right, y up, z forward), front faces are those whose (b-a)x(c-a) points at the viewer,
faces seen from behind are drawn magenta. Colour from the patina ramp (the same as DenkmalFigur.RampColour).
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

KEYS = np.array([[0.110, 0.068, 0.050], [0.095, 0.080, 0.060], [0.075, 0.115, 0.100], [0.100, 0.200, 0.170], [0.200, 0.360, 0.300]])
SUN = np.array([-0.45, 0.75, 0.50]); SUN /= np.linalg.norm(SUN)
SKY = np.array([0.55, 0.65, 0.80]); GROUND = np.array([0.35, 0.34, 0.32])

# name: (azimuth deg around y, 0 = looking along +z from behind... see look(), elevation deg, target, half-height in metres)
VIEWS = {
    "front": dict(az=0, el=4, tgt=(-0.8, 7.2, 1.0), h=7.8),
    "back": dict(az=180, el=4, tgt=(-1.2, 7.0, 1.0), h=7.6),
    "side": dict(az=90, el=2, tgt=(0.0, 6.8, 0.0), h=7.6),    # camera on the horse's right side
    "sidel": dict(az=270, el=2, tgt=(0.0, 6.8, 0.0), h=7.6),
    "three": dict(az=35, el=8, tgt=(-1.2, 7.0, 1.0), h=7.6),
    "three2": dict(az=325, el=8, tgt=(-1.2, 7.0, 1.0), h=7.6),
    "head": dict(az=20, el=6, tgt=(0.0, 8.5, 5.4), h=2.6),
    "rider": dict(az=20, el=5, tgt=(0.4, 11.0, 0.2), h=3.4),
    "genius": dict(az=15, el=5, tgt=(-3.4, 5.0, 2.2), h=5.4),
    "wing": dict(az=60, el=8, tgt=(-3.4, 7.0, 1.2), h=4.0),
    # same framing as the crop of photo deutsches_eck_00: 52 px per metre, plate at row 744 of 760, horse axis at column 494 of 760
    "cmp0": dict(az=0, el=2, tgt=(2.2, 7.0, 0.0), h=7.308, w=760, hh=760),
    "top": dict(az=180, el=80, tgt=(-1.2, 7.0, 0.0), h=7.0),
}


def parse(spec):
    name, _, rest = spec.partition(":")
    v = dict(VIEWS[name])
    for kv in filter(None, rest.split(",")):
        k, val = kv.split("=")
        v[k] = tuple(float(x) for x in val.split("/")) if "/" in val else float(val)
    return name, v


def draw(model, v, size):
    w, h = size
    P = model["v"]; N = model["n"]; T = model["t"]
    az, el = np.radians(v["az"]), np.radians(v["el"])
    # the camera stands in direction (sin az, ., cos az) from the target
    dirc = np.array([np.sin(az) * np.cos(el), np.sin(el), np.cos(az) * np.cos(el)])
    tgt = np.array(v["tgt"])
    fwd = -dirc
    right = np.cross([0, 1, 0], fwd); right /= np.linalg.norm(right)
    up = np.cross(fwd, right)
    q = P - tgt
    sx = (q @ right) / v["h"] * (h / 2) + w / 2
    sy = h / 2 - (q @ up) / v["h"] * (h / 2)
    sz = q @ fwd
    img = np.zeros((h, w, 3)); img[:] = (0.62, 0.70, 0.80) ** 2.2 if False else np.array((0.62, 0.70, 0.80)) ** 2.2
    zbuf = np.full((h, w), 1e9)
    uvs = model["uv"]
    col = np.zeros((len(P), 3))
    for i, (u, wear) in enumerate(uvs):
        f = min(max(u, 0), 1) * (len(KEYS) - 1); k = min(int(f), len(KEYS) - 2)
        c = KEYS[k] * (1 - (f - k)) + KEYS[k + 1] * (f - k)
        col[i] = (c * (1 - 0.55 * wear) + np.array([0.42, 0.30, 0.16]) * 0.55 * wear) ** 2.2
    for t in range(0, len(T), 3):
        ia, ib, ic = T[t:t + 3]
        x = np.array([sx[ia], sx[ib], sx[ic]]); y = np.array([sy[ia], sy[ib], sy[ic]]); z = np.array([sz[ia], sz[ib], sz[ic]])
        x0, x1 = int(max(np.floor(x.min()), 0)), int(min(np.ceil(x.max()), w - 1))
        y0, y1 = int(max(np.floor(y.min()), 0)), int(min(np.ceil(y.max()), h - 1))
        if x0 > x1 or y0 > y1:
            continue
        area = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
        if abs(area) < 1e-9:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        w0 = ((x[1] - gx) * (y[2] - gy) - (x[2] - gx) * (y[1] - gy)) / area
        w1 = ((x[2] - gx) * (y[0] - gy) - (x[0] - gx) * (y[2] - gy)) / area
        w2 = 1 - w0 - w1
        inside = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
        depth = w0 * z[0] + w1 * z[1] + w2 * z[2]
        zb = zbuf[y0:y1 + 1, x0:x1 + 1]
        hit = inside & (depth < zb)
        if not hit.any():
            continue
        face = np.cross(np.array(P[ib]) - P[ia], np.array(P[ic]) - P[ia])
        back = face @ fwd > 0
        nn = w0[..., None] * np.array(N[ia]) + w1[..., None] * np.array(N[ib]) + w2[..., None] * np.array(N[ic])
        nn /= np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-9)
        cc = w0[..., None] * col[ia] + w1[..., None] * col[ib] + w2[..., None] * col[ic]
        diff = np.clip(nn @ SUN, 0, 1)[..., None]
        amb = (GROUND + (SKY - GROUND) * (nn[..., 1:2] * 0.5 + 0.5)) * 0.62
        refl = fwd - 2 * (nn @ fwd)[..., None] * nn
        spec = 0.25 * np.clip(refl @ SUN, 0, 1)[..., None] ** 24
        shade = cc * (amb * 1.0 + diff * 2.2) + spec * 0.4
        if back:
            shade = np.broadcast_to(np.array([1.0, 0.0, 1.0]), shade.shape)
        block = img[y0:y1 + 1, x0:x1 + 1]
        block[hit] = shade[hit]
        zb[hit] = depth[hit]
    return np.clip(img, 0, 1) ** (1 / 2.2)


def main():
    src, out = Path(sys.argv[1]), sys.argv[2]
    names = sys.argv[3:] or ["front", "side", "back", "three"]
    model = json.loads(src.read_text())
    panels = []
    for spec in names:
        name, v = parse(spec)
        panels.append(draw(model, v, (int(v.get("w", 560)), int(v.get("hh", 760)))))
    Image.fromarray((np.concatenate(panels, axis=1) * 255).astype(np.uint8)).save(out)


if __name__ == "__main__":
    main()
