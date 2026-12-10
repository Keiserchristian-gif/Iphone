#!/usr/bin/env python3
"""
Umland: the country around the city region, so the map does not end in empty sky.

  umland.py <geo dir with dgm1_*.tif and dop20rgb_*.jp2 of the wider area> <citydata dir>

About 8 x 8 km around the city from the same open data as the city itself (LVermGeo RLP DGM1 and DOP20), coarse:
  umland.raw    uint16 heights on a 16 m grid, row 0 = south; the grid lines coincide with the city region's edges
  umland_flat.raw  uint8 per grid point: height range (dm, capped at 255) of the 16 x 16 m of DGM1 around it;
                   Unity takes flat low ground for river (Rhine and Moselle outside the city)
  umland.jpg    aerial image of the whole area, about 1 m per pixel, row 0 = north
  umland.json   grid origin (Unity x/z), cell size, counts, height range, the city rectangle in grid cells
Editor/UmlandBuilder.cs turns this into mesh chunks around the city terrain.
"""
import glob, json, os, sys
import numpy as np
import tifffile
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
geo, out = sys.argv[1], sys.argv[2]
city = json.load(open(os.path.join(out, 'city.json')))
OX, OY, OZ = city['origin_epsg25832']
CX0, CY0 = city['region_sw']; CS = city['size']
CELL = 16
# as far as the downloaded tiles reach, on grid lines that pass through the city region's corners
TX0, TX1, TY0, TY1 = 396000, 404000, 5576000, 5584000
x0 = CX0 - ((CX0 - TX0) // CELL) * CELL
y0 = CY0 - ((CY0 - TY0) // CELL) * CELL
nx = int((TX1 - x0) // CELL); ny = int((TY1 - y0) // CELL)       # cells
x1, y1 = x0 + nx * CELL, y0 + ny * CELL
print('umland', x0, y0, x1, y1, 'cells', nx, ny)

# ---- heights: DGM1 mosaic of the tiles, sampled on the grid; flatness from the 16 m around each point
W, H = TX1 - TX0, TY1 - TY0
dgm = np.full((H, W), np.nan, np.float32)                        # row 0 = north (y = TY1)
for f in glob.glob(os.path.join(geo, 'dgm1_32_*_*_1_rp_*.tif')):
    p = os.path.basename(f).split('_'); tx, ty = int(p[2]) * 1000, int(p[3]) * 1000
    if not (TX0 <= tx < TX1 and TY0 <= ty < TY1):
        continue
    dgm[TY1 - ty - 1000:TY1 - ty, tx - TX0:tx - TX0 + 1000] = tifffile.imread(f)
if np.isnan(dgm).any():
    print('missing DGM cells:', int(np.isnan(dgm).sum()))
    dgm = np.where(np.isnan(dgm), np.nanmin(dgm), dgm)
hs = np.zeros((ny + 1, nx + 1), np.float32); fl = np.zeros((ny + 1, nx + 1), np.uint8)
for j in range(ny + 1):
    y = y0 + j * CELL; r = int(np.clip(TY1 - y, 0, H - 1))
    for i in range(nx + 1):
        x = x0 + i * CELL; c = int(np.clip(x - TX0, 0, W - 1))
        hs[j, i] = dgm[r, c]
        q = dgm[max(r - 8, 0):r + 8, max(c - 8, 0):c + 8]
        fl[j, i] = min(255, int((q.max() - q.min()) * 10))
hmin, hmax = float(hs.min()), float(hs.max())
np.round((hs - hmin) / (hmax - hmin) * 65535).astype('<u2').tofile(os.path.join(out, 'umland.raw'))
fl.tofile(os.path.join(out, 'umland_flat.raw'))

# ---- aerial image, 8192 px on the long side
scale = 8192 / max(x1 - x0, y1 - y0)
pw, ph = int(round((x1 - x0) * scale)), int(round((y1 - y0) * scale))
canvas = Image.new('RGB', (pw, ph))
for f in sorted(glob.glob(os.path.join(geo, 'dop20rgb_32_*_2_rp_*.jp2'))):
    p = os.path.basename(f).split('_'); tx, ty = int(p[2]) * 1000, int(p[3]) * 1000
    if tx + 2000 <= x0 or tx >= x1 or ty + 2000 <= y0 or ty >= y1:
        continue
    im = Image.open(f); im.reduce = 2; im.load()          # JPEG 2000 at a quarter of its resolution (0.8 m/px)
    n = int(round(2000 * scale))
    im = im.convert('RGB').resize((n, n), Image.LANCZOS)
    canvas.paste(im, (int(round((tx - x0) * scale)), int(round((y1 - (ty + 2000)) * scale))))
    print('ortho', os.path.basename(f))
canvas.save(os.path.join(out, 'umland.jpg'), quality=84)

json.dump({'x0': x0 - OX, 'z0': y0 - OY, 'cell': CELL, 'nx': nx, 'nz': ny, 'hmin': hmin - OZ, 'hmax': hmax - OZ,
           'city_i0': int((CX0 - x0) // CELL), 'city_j0': int((CY0 - y0) // CELL), 'city_cells': int(CS // CELL)},
          open(os.path.join(out, 'umland.json'), 'w'), indent=1)
print('heights', hs.shape, round(hmin - OZ, 1), round(hmax - OZ, 1), 'image', pw, ph)
