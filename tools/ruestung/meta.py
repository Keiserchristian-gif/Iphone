"""python3 meta.py <pk-ordner> <klasse> <assets>: schreibt assets/pz_meta_<klasse>.js aus pz_<klasse>.json"""
import json, sys
src, cls, dst = sys.argv[1:4]
m = json.load(open(f'{src}/pz_{cls}.json'))
open(f'{dst}/pz_meta_{cls}.js', 'w').write('Object.assign(window.PZ = window.PZ || {}, ' + json.dumps(m, separators=(',', ':')) + ');\n')
print(cls, len(m), 'Teile')
