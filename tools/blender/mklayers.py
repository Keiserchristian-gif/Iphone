"""Schreibt prototype/assets/layers.js aus den Daten des Packens (layers.json) und den Waffen-Maßen.
Gegnerarten, die noch nicht neu gepackt sind, bleiben aus der bisherigen Datei erhalten."""
import json, os, sys, re
WORK = os.environ.get('WORK', os.path.dirname(os.path.abspath(__file__)))
OUT = '/home/user/Iphone/prototype/assets/layers.js'
new = json.load(open(os.path.join(WORK, 'layers.json')))
old = json.loads(re.sub(r'^window\.LAY = |;\s*$', '', open(OUT, encoding='utf8').read())) if os.path.exists(OUT) else {}
new['w'] = json.load(open(sys.argv[1])) if len(sys.argv) > 1 else old.get('w', {})
foe = dict(old.get('foe', {})); foe.update(new.get('foe', {})); new['foe'] = foe
open(OUT, 'w', encoding='utf8').write('window.LAY = ' + json.dumps(new, separators=(',', ':')) + ';\n')
print('layers.js', os.path.getsize(OUT) // 1024, 'KB', 'Held:', list(new['an']), 'Gegner:', {k: v['ppm'] for k, v in foe.items()})
