#!/usr/bin/env python3
"""Builds the leaf atlas for the city's trees from ambientCG leaf sets (CC0).

Usage: python3 -I build_atlas.py <folder with the unzipped LeafSetNNN_1K-JPG sets> <output folder>

Each of the four cells of the 2048 px atlas is one spray of leaves on twigs, of one species, seen from the front:
colour with alpha in laub_atlas.png, tangent-space normals (green up) in laub_atlas_n.png. The trees' leaf cards
each show one cell. Leaves drawn first are darkened a little, as if shaded by the ones on top.
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

CELL = 1024
CORE = 0.13   # radius of the closed middle of each spray, as a share of the cell's width
# set, direction the leaves' tips point to in the source image (degrees, counter-clockwise from +x), leaf length px
SETS = [
    ("023", 0.0, 118),     # lime: heart-shaped, tip to the right
    ("024", 90.0, 104),    # beech-like
    ("022", 90.0, 112),    # oval
    ("018", 90.0, 124),    # broad
]
# mean leaf colour every cell is brought to (sRGB 0..255); the tree material's tint does the rest
TARGET = np.array([96.0, 128.0, 58.0])


def load_leaves(folder, name):
    base = os.path.join(folder, f"x{name}", f"LeafSet{name}_1K-JPG_")
    col = np.asarray(Image.open(base + "Color.jpg").convert("RGB")).astype(np.float32)
    opa = np.asarray(Image.open(base + "Opacity.jpg").convert("L")).astype(np.float32)
    nrm = np.asarray(Image.open(base + "NormalGL.jpg").convert("RGB")).astype(np.float32)
    mask = opa > 110
    labels, count = ndimage.label(mask)
    leaves = []
    for i, sl in enumerate(ndimage.find_objects(labels)):
        h, w = sl[0].stop - sl[0].start, sl[1].stop - sl[1].start
        if h * w < 3000:
            continue
        a = np.where(labels[sl] == i + 1, opa[sl], 0.0)
        rgba = np.dstack([col[sl], a]).astype(np.uint8)
        leaves.append((Image.fromarray(rgba, "RGBA"), Image.fromarray(nrm[sl].astype(np.uint8), "RGB")))
    # bring the set's mean colour to the target, keep the variation between and inside the leaves
    mean = col[mask].mean(0)
    gain = TARGET / mean
    out = []
    for c, n in leaves:
        arr = np.asarray(c).astype(np.float32)
        lum = arr[..., :3].mean(-1, keepdims=True)
        rgb = lum + (arr[..., :3] - lum) * 0.9          # a touch less saturated than the scans
        arr[..., :3] = np.clip(rgb * gain, 0, 255)
        out.append((Image.fromarray(arr.astype(np.uint8), "RGBA"), n))
    return out


def place(canvas_c, canvas_n, leaf, x, y, angle, tip_dir, length, shade, tint, rnd):
    """Pastes one leaf with its stem end at (x, y), its tip pointing to `angle` (degrees, counter-clockwise)."""
    c, n = leaf
    # the leaf's own length is its extent along the tip direction
    src_len = c.size[0] if abs(math.cos(math.radians(tip_dir))) > 0.7 else c.size[1]
    s = length / src_len
    size = (max(2, int(c.size[0] * s)), max(2, int(c.size[1] * s)))
    c = c.resize(size, Image.LANCZOS)
    n = n.resize(size, Image.LANCZOS)
    if rnd.random() < 0.5:   # mirror across the leaf's axis
        if abs(math.cos(math.radians(tip_dir))) > 0.7:
            c = c.transpose(Image.FLIP_TOP_BOTTOM); n = flip_normals(n.transpose(Image.FLIP_TOP_BOTTOM), 1)
        else:
            c = c.transpose(Image.FLIP_LEFT_RIGHT); n = flip_normals(n.transpose(Image.FLIP_LEFT_RIGHT), 0)
    rot = angle - tip_dir
    c = c.rotate(rot, Image.BICUBIC, expand=True)
    n = n.rotate(rot, Image.BICUBIC, expand=True, fillcolor=(128, 128, 255))
    arr = np.asarray(c).astype(np.float32)
    arr[..., :3] = np.clip(arr[..., :3] * shade * tint, 0, 255)
    c = Image.fromarray(arr.astype(np.uint8), "RGBA")
    # rotate the normals with the leaf and tilt the whole leaf a little
    nv = np.asarray(n).astype(np.float32) / 127.5 - 1.0
    r = math.radians(rot)
    nx = nv[..., 0] * math.cos(r) - nv[..., 1] * math.sin(r)
    ny = nv[..., 0] * math.sin(r) + nv[..., 1] * math.cos(r)
    tilt = rnd.uniform(0.0, 0.55)
    ta = rnd.uniform(0, 2 * math.pi)
    nx = nx * 1.4 + math.cos(ta) * tilt
    ny = ny * 1.4 + math.sin(ta) * tilt
    nz = np.maximum(nv[..., 2], 0.2)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nv = np.dstack([nx / ln, ny / ln, nz / ln])
    n = Image.fromarray(((nv + 1.0) * 127.5).clip(0, 255).astype(np.uint8), "RGB")
    # the stem end sits half a leaf behind the centre, against the tip direction
    a = math.radians(angle)
    cx = x + math.cos(a) * length * 0.5
    cy = y - math.sin(a) * length * 0.5
    px, py = int(cx - c.size[0] / 2), int(cy - c.size[1] / 2)
    canvas_c.alpha_composite(c, (px, py)) if in_bounds(canvas_c, c, px, py) else None
    if in_bounds(canvas_c, c, px, py):
        canvas_n.paste(n, (px, py), c.getchannel("A"))


def in_bounds(canvas, img, px, py):
    return px >= 0 and py >= 0 and px + img.size[0] <= canvas.size[0] and py + img.size[1] <= canvas.size[1]


def flip_normals(n, axis):
    a = np.asarray(n).copy()
    a[..., axis] = 255 - a[..., axis]
    return Image.fromarray(a, "RGB")


def spray(leaves, tip_dir, leaf_len, seed):
    rnd = random.Random(seed)
    col = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    nrm = Image.new("RGB", (CELL, CELL), (128, 128, 255))
    draw = ImageDraw.Draw(col)
    c0 = CELL / 2
    limit = CELL * 0.5 - leaf_len * 0.62 - 8    # stem ends stay inside this radius, so tips stay inside the cell
    # twigs: a handful from near the middle outwards, each with side twigs; leaves sit alternately along them
    spots = []   # (x, y, angle, order)
    twigs = []
    n_main = 7
    for k in range(n_main):
        ang = k * 360.0 / n_main + rnd.uniform(-18, 18)
        x, y = c0 + rnd.uniform(-30, 30), c0 + rnd.uniform(-30, 30)
        length = limit * rnd.uniform(0.78, 1.0)
        twigs.append((x, y, ang, length, 5))
    i = 0
    while i < len(twigs):
        x, y, ang, length, width = twigs[i]
        i += 1
        steps = max(2, int(length / 34))
        px, py = x, y
        side = 1
        for s in range(1, steps + 1):
            ang += rnd.uniform(-9, 9)
            nx = px + math.cos(math.radians(ang)) * length / steps
            ny = py - math.sin(math.radians(ang)) * length / steps
            if math.hypot(nx - c0, ny - c0) > limit:
                break
            draw.line([(px, py), (nx, ny)], fill=(74, 58, 40, 255), width=max(2, int(width * (1 - 0.5 * s / steps))))
            px, py = nx, ny
            f = s / steps
            spots.append((px, py, ang + side * rnd.uniform(38, 72), f))
            side = -side
            if width > 3 and rnd.random() < 0.34 and s < steps:
                twigs.append((px, py, ang + side * rnd.uniform(35, 65), length * (1 - f) * rnd.uniform(0.7, 1.1) + 40, 3))
        spots.append((px, py, ang + rnd.uniform(-15, 15), 1.0))   # a leaf at the twig's end
    # a few loose leaves fill holes near the middle
    for _ in range(14):
        r = limit * math.sqrt(rnd.random()) * 0.8
        a = rnd.uniform(0, 2 * math.pi)
        spots.append((c0 + math.cos(a) * r, c0 + math.sin(a) * r, rnd.uniform(0, 360), rnd.random()))
    rnd.shuffle(spots)
    total = len(spots)
    for order, (x, y, ang, f) in enumerate(spots):
        depth = order / max(1, total - 1)              # 0 = drawn first = underneath
        shade = 0.62 + 0.38 * depth ** 0.8
        tint = np.array([rnd.uniform(0.93, 1.08), rnd.uniform(0.94, 1.06), rnd.uniform(0.85, 1.1)], dtype=np.float32)
        place(col, nrm, rnd.choice(leaves), x, y, ang, tip_dir, leaf_len * rnd.uniform(0.78, 1.12), shade, tint, rnd)
    return col, nrm


def fill_transparent(rgba):
    """Gives transparent pixels the colour of the nearest leaf, so mip maps and filtering show no dark rim.
    The spray's middle (CORE of the cell's width around the centre) is closed: gaps there become leaves in shade.
    Far trees' cores and trunks take their colour from that middle (TreeMeshes.CoreUv)."""
    a = np.asarray(rgba).copy()
    solid = a[..., 3] > 40
    idx = ndimage.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    a[..., :3] = a[..., :3][idx[0], idx[1]]
    yy, xx = np.mgrid[0:CELL, 0:CELL]
    core = np.hypot(xx - CELL / 2, yy - CELL / 2) < CELL * CORE
    gaps = core & (a[..., 3] < 250)
    a[..., :3][gaps] = (a[..., :3][gaps] * 0.5).astype(np.uint8)
    a[..., 3][core] = 255
    return Image.fromarray(a, "RGBA")


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    atlas_c = Image.new("RGBA", (CELL * 2, CELL * 2), (0, 0, 0, 0))
    atlas_n = Image.new("RGB", (CELL * 2, CELL * 2), (128, 128, 255))
    for k, (name, tip, length) in enumerate(SETS):
        leaves = load_leaves(src, name)
        c, n = spray(leaves, tip, length, 100 + k)
        c = fill_transparent(c)
        pos = ((k % 2) * CELL, (k // 2) * CELL)
        atlas_c.paste(c, pos)
        atlas_n.paste(n, pos)
        a = np.asarray(c).astype(np.float32)
        m = a[..., 3] > 128
        lin = ((a[..., :3][m] / 255.0) ** 2.2).mean(0)
        print(f"LeafSet{name}: {len(leaves)} leaves, cover {m.mean():.2f}, mean sRGB {a[..., :3][m].mean(0).round(0)}, linear {lin.round(3)}")
    atlas_c.save(os.path.join(out, "laub_atlas.png"), optimize=True)
    atlas_n.save(os.path.join(out, "laub_atlas_n.png"), optimize=True)


if __name__ == "__main__":
    main()
