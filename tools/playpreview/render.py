"""Draws the playground models written by Program.cs, to look at them without Unity.

Use: python3 render.py <folder with the .json models> <output.png>
A small software rasteriser: Unity's axes (x right, y up, z forward) and winding (front faces are clockwise).
Faces seen from behind are drawn magenta, so a wrongly wound face shows at once.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

COLOURS = [(0.45, 0.33, 0.22), (0.26, 0.18, 0.12), (0.58, 0.60, 0.62), (0.75, 0.77, 0.80), (0.75, 0.10, 0.08), (0.10, 0.30, 0.75), (0.95, 0.75, 0.10), (0.15, 0.60, 0.20), (0.08, 0.08, 0.08), (0.85, 0.72, 0.45), (0.45, 0.45, 0.46), (0.50, 0.50, 0.52), (0.80, 0.60, 0.52), (0.30, 0.30, 0.32), (0.16, 0.16, 0.17), (0.62, 0.55, 0.42), (0.62, 0.61, 0.58), (0.92, 0.92, 0.90), (0.95, 0.45, 0.08), (0.70, 0.16, 0.12)]
GLOSS = [0.1, 0.1, 0.5, 0.7, 0.4, 0.4, 0.4, 0.4, 0.1, 0.0, 0.2, 0.1, 0.0, 0.5, 0.2, 0.05, 0.1, 0.3, 0.4, 0.05]
SUN = np.array([0.35, 0.8, -0.45]); SUN /= np.linalg.norm(SUN)
SKY = np.array([0.62, 0.72, 0.85]); GROUND = np.array([0.42, 0.42, 0.40])


def view_matrix(yaw, pitch):
    """Camera looking at the origin from the direction given by yaw (around y) and pitch (down)."""
    y, p = np.radians(yaw), np.radians(pitch)
    fwd = -np.array([np.sin(y) * np.cos(p), np.sin(p), np.cos(y) * np.cos(p)])
    right = np.cross([0, 1, 0], fwd); right /= np.linalg.norm(right)
    up = np.cross(fwd, right)
    return right, up, fwd


def draw(model, yaw, pitch, size, scale):
    w, h = size
    v = np.array(model["v"]); n = np.array(model["n"])
    right, up, fwd = view_matrix(yaw, pitch)
    centre = (v.min(0) + v.max(0)) / 2
    p = v - centre
    sx = p @ right * scale + w / 2
    sy = h / 2 - p @ up * scale
    sz = p @ fwd
    img = np.zeros((h, w, 3)); img[:] = (0.80, 0.82, 0.84)
    zbuf = np.full((h, w), 1e9)
    for sub, tris in enumerate(model["tris"]):
        col = np.array(COLOURS[sub])
        for t in range(0, len(tris), 3):
            ia, ib, ic = tris[t:t + 3]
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
            # Unity: the face normal is cross(b - a, c - a) and points at the viewer for a front face
            face = np.cross(v[ib] - v[ia], v[ic] - v[ia])
            back = face @ fwd > 0
            nn = w0[..., None] * n[ia] + w1[..., None] * n[ib] + w2[..., None] * n[ic]
            nn /= np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-9)
            diff = np.clip(nn @ SUN, 0, 1)[..., None]
            amb = (GROUND + (SKY - GROUND) * (nn[..., 1:2] * 0.5 + 0.5)) * 0.55
            refl = fwd - 2 * (nn @ fwd)[..., None] * nn
            sky = (GROUND * 0.6 + (SKY * 1.25 - GROUND * 0.6) * np.clip(refl[..., 1:2] * 2 + 0.5, 0, 1))
            fres = GLOSS[sub] * (0.08 + 0.92 * (1 - np.clip(-(nn @ fwd), 0, 1))[..., None] ** 4)
            spec = GLOSS[sub] * np.clip(refl @ SUN, 0, 1)[..., None] ** 60
            shade = col * (amb + diff * 0.95) * (1 - fres) + sky * fres + spec
            if back:
                shade = np.broadcast_to(np.array([1.0, 0.0, 1.0]), shade.shape)
            block = img[y0:y1 + 1, x0:x1 + 1]
            block[hit] = shade[hit]
            zb[hit] = depth[hit]
    return np.clip(img, 0, 1) ** (1 / 2.2)


def main():
    src, out = Path(sys.argv[1]), sys.argv[2]
    names = sys.argv[3:]
    views = [(35, 22), (150, 22), (90, 4), (0, 75)]
    rows = []
    for name in names:
        model = json.loads((src / f"{name}.json").read_text())
        v = np.array(model["v"])
        ext = max((v.max(0) - v.min(0)).max(), 0.5)
        scale = 330 / ext
        rows.append(np.concatenate([draw(model, yaw, pitch, (420, 360), scale) for yaw, pitch in views], axis=1))
    Image.fromarray((np.concatenate(rows, axis=0) * 255).astype(np.uint8)).save(out)


if __name__ == "__main__":
    main()
