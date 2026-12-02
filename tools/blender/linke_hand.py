"""Spur der linken Hand des Ritters für alle Bewegungen berechnen (ohne Rendern), für die zweite Waffe des Kriegers.
python3 linke_hand.py  -> schreibt prototype/assets/trkl.js (window.TRKL = { bewegung: [[x0,y0,x1,y1,vorn,spiegel], ...] })
Umgebung wie build5.py: BLENDER, WORK"""
import os, sys, json, subprocess
sys.argv = [sys.argv[0], 'none']
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
src = open(os.path.join(HERE, 'build5.py'), encoding='utf8').read().split("if sys.argv[1] == 'render':")[0]
exec(src)
sets = []
for an, (glb, cell, times, ds) in HERO.items():
    sets.append({'name': 'K_L_' + an, 'model': 'knight_run.glb', 'anim': glb + '.glb', 'cell': cell, 'ppm': HPPM, 'times': times, 'dirs': ds, 'rot': ROT, 'mode': 0, 'track': True, 'hand': 'left', 'dry': True})
blender('K_L', sets)
ONE = {'die': 2}
out = {}
for an in HERO:
    tk = json.load(open(os.path.join(WORK, 'out', 'K_L_' + an, 'track.json')))
    cols = len(HERO[an][2]); out[an] = tk[ONE[an] * cols:(ONE[an] + 1) * cols] if an in ONE else tk
open('/home/user/Iphone/prototype/assets/trkl.js', 'w').write('window.TRKL = ' + json.dumps(out, separators=(',', ':')) + ';\n')
print('trkl.js', {k: len(v) for k, v in out.items()})
