"""Zeigt eine Bewegung als Bildstreifen von der Seite: python3 strip.py <glb-name> [weapon] [n]"""
import sys, json, subprocess, os, re
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
name = sys.argv[1]; weapon = sys.argv[2] if len(sys.argv) > 2 else True; n = int(sys.argv[3]) if len(sys.argv) > 3 else 16
if weapon in ('1', 'weapon', 'sword'): weapon = True
job = os.path.join(HERE, 'job_strip.json')
json.dump({"info": ["/glb/%s.glb" % name], "sets": []}, open(job, 'w'))
out = subprocess.run(['node', os.path.join(HERE, 'shoot.js'), job], capture_output=True, text=True).stdout
dur = float(re.search(r'"duration":([0-9.]+)', out).group(1))
times = [round(dur * i / n, 3) for i in range(n)]
json.dump({"sets": [{"out": "strip_%s.png" % name, "url": "/glb/%s.glb" % name, "cell": 300, "ppm": 100, "elev": 0.35, "times": times, "dirs": [0.6], "weapon": weapon, "rot": [1.5708, 0, 0], "autoFace": False}]}, open(job, 'w'))
print(subprocess.run(['node', os.path.join(HERE, 'shoot.js'), job], capture_output=True, text=True).stdout[-200:])
im = Image.open(os.path.join(HERE, 'out', 'strip_%s.png' % name)).convert('RGBA')
bg = Image.new('RGBA', im.size, (96, 140, 70, 255)); bg.alpha_composite(im); bg = bg.convert('RGB')
half = n // 2
W = Image.new('RGB', (300 * half, 600))
W.paste(bg.crop((0, 0, 300 * half, 300)), (0, 0)); W.paste(bg.crop((300 * half, 0, 300 * n, 300)), (0, 300))
d = ImageDraw.Draw(W)
for i, t in enumerate(times): d.text(((i % half) * 300 + 6, (i // half) * 300 + 6), '%.2f' % t, fill=(255, 255, 255))
W.thumbnail((1900, 1900)); W.save(os.path.join(HERE, 'out', 'strip_%s.jpg' % name), quality=85)
print(name, 'dauer', dur)
