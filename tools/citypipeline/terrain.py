import numpy as np, tifffile, glob, sys
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
OX, OY, OZ = 400880.0, 5580100.0, 60.0
X0, X1, Y0, Y1 = 399750, 401750, 5578850, 5580650
out = sys.argv[1]
# DGM mosaic 399000..402000 x 5578000..5581000 (1m), row 0 = north
H = np.zeros((3000, 3000), np.float32)
for f in glob.glob('dgm1_32_*_*_1_rp_2024.tif'):
    p = f.split('_'); tx, ty = int(p[2]), int(p[3])
    a = tifffile.imread(f)
    r0 = (5581 - ty - 1) * 1000; c0 = (tx - 399) * 1000
    H[r0:r0+1000, c0:c0+1000] = a
# crop bbox
c0, c1 = X0 - 399000, X1 - 399000; r0, r1 = 5581000 - Y1, 5581000 - Y0
Hc = H[r0:r1+1, c0:c1+1]
S = 2  # 2 m grid
Hs = Hc[::S, ::S]
print('terrain grid', Hs.shape, Hs.min(), Hs.max())
(Hs - OZ).astype(np.float32).tofile(f'{out}/terrain_h.bin')
open(f'{out}/terrain.json','w').write('{"nx":%d,"ny":%d,"step":%d,"x0":%f,"y1":%f}' % (Hs.shape[1], Hs.shape[0], S, X0-OX, Y1-OY))
# Ortho mosaic at 0.25 m
RES = 0.25
W = int((X1-X0)/RES); Hh = int((Y1-Y0)/RES)
canvas = Image.new('RGB', (W, Hh))
for f in glob.glob('dop20rgb_32_*_2_rp_2025.jp2'):
    p = f.split('_'); tx, ty = int(p[2])*1000, int(p[3])*1000
    im = Image.open(f); im.load()
    im = im.resize((int(2000/RES), int(2000/RES)), Image.LANCZOS)
    # tile top-left at (tx, ty+2000)
    px = int((tx - X0)/RES); py = int((Y1 - (ty+2000))/RES)
    canvas.paste(im, (px, py))
    print('pasted', f)
canvas.save(f'{out}/ortho_full.jpg', quality=90)
canvas.resize((4096, int(4096*Hh/W)), Image.LANCZOS).save(f'{out}/ortho_4k.jpg', quality=90)
print(canvas.size)
