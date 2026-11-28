"""Baut die Bildbögen einer Figur: python3 build.py <prefix> <glb-prefix> <idle-dauer> [weapon]
Erwartet glb/<glb-prefix>_run.glb, _idle.glb, _atk.glb. Schreibt assets/<prefix>_run.webp usw."""
import sys, json, math, subprocess, os
from PIL import Image, ImageFilter

prefix, glb, idle_dur = sys.argv[1], sys.argv[2], float(sys.argv[3])
weapon = sys.argv[4] if len(sys.argv) > 4 else False
if weapon == 'weapon': weapon = True
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = '/home/user/Iphone/prototype/assets'
dirs = [i * math.pi / 4 for i in range(8)]
rot = [1.5708, 0, 0]
RUN = 0.7333
sets = [
    {"out": prefix + "_run.png", "url": "/glb/%s_run.glb" % glb, "cell": 224, "times": [RUN * i / 8 for i in range(8)], "dirs": dirs, "weapon": weapon, "rot": rot},
    {"out": prefix + "_idle.png", "url": "/glb/%s_idle.glb" % glb, "cell": 224, "times": [0, 0.3, 0.6, 0.3], "dirs": dirs, "weapon": weapon, "rot": rot},
    {"out": prefix + "_atk.png", "url": "/glb/%s_atk.glb" % glb, "cell": 256, "times": [0.5, 0.57, 0.64, 0.7, 0.76, 0.82, 0.88, 0.96], "dirs": dirs, "weapon": weapon, "rot": rot},
]
job = os.path.join(HERE, 'job_%s.json' % prefix)
json.dump({"info": ["/glb/%s_idle.glb" % glb], "sets": sets}, open(job, 'w'))
print(subprocess.run(['node', os.path.join(HERE, 'shoot.js'), job], capture_output=True, text=True).stdout[-900:])
for s in sets:
    im = Image.open(os.path.join(HERE, 'out', s['out'])).convert('RGBA')
    # dunkle Kontur, damit sich die Figur vom Gras abhebt
    al = im.getchannel('A'); grown = al.filter(ImageFilter.MaxFilter(5))
    edge = Image.new('RGBA', im.size, (26, 18, 10, 0)); edge.putalpha(grown.point(lambda v: int(v * 0.72)))
    edge.alpha_composite(im); im = edge
    dst = os.path.join(OUT, s['out'].replace('.png', '.webp'))
    im.save(dst, quality=88, method=6)
    bg = Image.new('RGBA', im.size, (96, 140, 70, 255)); bg.alpha_composite(im); bg = bg.convert('RGB'); bg.thumbnail((1800, 1800))
    bg.save(os.path.join(HERE, 'out', s['out'].replace('.png', '_prev.jpg')), quality=85)
    print(s['out'], im.size, os.path.getsize(dst) // 1024, 'KB')
