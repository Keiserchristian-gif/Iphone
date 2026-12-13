"""Renders the high mesh from build.py with the patina as vertex colours (Cycles, CPU).

    <bpy-python> tools/denkmal3/vorschau.py <dir with hoch.npz> <out dir> [view ...] [--samples n] [--res WxH]
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import blib  # noqa: E402


def main():
    a = sys.argv[1:]
    src, out = a[0], a[1]
    samples = int(a[a.index('--samples') + 1]) if '--samples' in a else 20
    res = tuple(int(x) for x in a[a.index('--res') + 1].split('x')) if '--res' in a else (800, 1000)
    views = [x for x in a[2:] if not x.startswith('--') and not x[0].isdigit()]
    d = np.load(os.path.join(src, 'hoch.npz'))
    blib.reset()
    col = d['col'] if 'col' in d else np.full((len(d['V']), 3), 0.05, np.float32)
    attrs = {}
    if 'metal' in d:
        attrs = dict(metal=d['metal'], smooth=d['smooth'])
    ob = blib.mesh_object('Gruppe', d['V'], d['F'], colors=col, attrs=attrs)
    ob.data.materials.append(blib.preview_material())
    cam = blib.setup_render(samples, res)
    blib.render_views(cam, out, views or None)


if __name__ == '__main__':
    main()
