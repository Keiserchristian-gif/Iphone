# Nachbearbeitung der Blender-Symbole: verkleinern, etwas schärfen, Ecken abdunkeln, als webp (192x192) speichern.
# Aufruf: python3 symbole_fertig.py <ordner mit png> <zielordner>
import sys, glob, os
from PIL import Image, ImageFilter, ImageEnhance, ImageDraw
src, dst = sys.argv[1], sys.argv[2]
for f in sorted(glob.glob(os.path.join(src, 'i_*.png'))):
    im = Image.open(f).convert('RGB').resize((192, 192), Image.LANCZOS)
    im = ImageEnhance.Color(im).enhance(1.25); im = ImageEnhance.Contrast(im).enhance(1.08); im = im.filter(ImageFilter.UnsharpMask(1.2, 60, 2))
    v = Image.new('L', (192, 192), 0); d = ImageDraw.Draw(v); d.ellipse((-40, -40, 232, 232), fill=255); v = v.filter(ImageFilter.GaussianBlur(28))
    im = Image.composite(im, Image.blend(im, Image.new('RGB', (192, 192), (0, 0, 0)), .6), v)
    out = os.path.join(dst, os.path.basename(f)[:-4] + '.webp'); im.save(out, quality=88); print(out)
