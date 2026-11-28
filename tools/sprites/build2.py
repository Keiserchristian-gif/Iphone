"""Baut die zusätzlichen Bildbögen (zweiter Hieb, Überkopfschlag, Sprung, Wirbel, Sturz)."""
import json, math, subprocess, os
from PIL import Image, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = '/home/user/Iphone/prototype/assets'
dirs = [i * math.pi / 4 for i in range(8)]
rot = [1.5708, 0, 0]
sets = [
    {"out": "h_atk2.png", "url": "/glb/knight_atk2.glb", "cell": 256, "times": [0.9, 1.0, 1.1, 1.18, 1.26, 1.33, 1.4, 1.5], "dirs": dirs, "weapon": True, "rot": rot, "autoFace": False},
    {"out": "h_slam.png", "url": "/glb/knight_slam.glb", "cell": 256, "times": [0.95, 1.08, 1.2, 1.3, 1.4, 1.5, 1.58, 1.7], "dirs": dirs, "weapon": True, "rot": rot, "autoFace": False},
    {"out": "h_leap.png", "url": "/glb/knight_leap.glb", "cell": 320, "times": [1.62, 1.82, 2.02, 2.22, 2.42, 2.66], "dirs": dirs, "weapon": True, "rot": rot, "autoFace": False},
    {"out": "h_spin.png", "url": "/glb/knight_spin.glb", "cell": 256, "times": [0.36 + i * 0.093 for i in range(10)], "dirs": [math.pi / 2], "weapon": True, "rot": rot, "autoFace": False},
    {"out": "s_die.png", "url": "/glb/skel_die.glb", "cell": 256, "times": [1.45, 1.7, 1.9, 2.06, 2.25, 2.5], "dirs": dirs, "weapon": "axe", "rot": rot, "autoFace": False},
]
job = os.path.join(HERE, 'job_b2.json')
json.dump({"sets": sets}, open(job, 'w'))
print(subprocess.run(['node', os.path.join(HERE, 'shoot.js'), job], capture_output=True, text=True).stdout[-700:])
for s in sets:
    im = Image.open(os.path.join(HERE, 'out', s['out'])).convert('RGBA')
    al = im.getchannel('A'); grown = al.filter(ImageFilter.MaxFilter(5))
    edge = Image.new('RGBA', im.size, (26, 18, 10, 0)); edge.putalpha(grown.point(lambda v: int(v * 0.72)))
    edge.alpha_composite(im); im = edge
    dst = os.path.join(OUT, s['out'].replace('.png', '.webp')); im.save(dst, quality=88, method=6)
    bg = Image.new('RGBA', im.size, (96, 140, 70, 255)); bg.alpha_composite(im); bg = bg.convert('RGB'); bg.thumbnail((1800, 1800))
    bg.save(os.path.join(HERE, 'out', s['out'].replace('.png', '_prev.jpg')), quality=85)
    print(s['out'], im.size, os.path.getsize(dst) // 1024, 'KB')
