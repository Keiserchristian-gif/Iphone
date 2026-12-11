"""Kontaktblatt aus Einzelbildern: python3 sheet.py out.jpg cols scale img1 img2 ..."""
import sys
from PIL import Image
out, cols, sc = sys.argv[1], int(sys.argv[2]), float(sys.argv[3])
ims = [Image.open(p).convert("RGB") for p in sys.argv[4:]]
ims = [i.resize((int(i.width * sc), int(i.height * sc))) for i in ims]
w, h = ims[0].size
rows = (len(ims) + cols - 1) // cols
S = Image.new("RGB", (cols * w, rows * h))
for k, im in enumerate(ims):
    S.paste(im, ((k % cols) * w, (k // cols) * h))
S.save(out, quality=85)
