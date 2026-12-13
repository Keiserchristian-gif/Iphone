"""Baut alle Schiffe in drei Detailstufen und exportiert sie fuer Unity.

    <bpy-python> tools/schiffe/export_unity.py [--render] [--only Typ,...] [--out tools/schiffe/out] [--noexport]

Ergebnis:
  unity/FPVSim/Assets/FPVSim/Art/Schiffe/schiffe.fbx   Objekte <Typ>_L0..L2 (Ursprung Mitte/Wasserlinie) und Achsmarke
        (Punkt 0.3 rechts, 0.7 oben, 0.5 vorn, wie bei der Seilbahn)
  .../schiffe_daten.json   Materialwerte fuer URP/Lit (geteilt von allen Schiffen), je Typ Masse, Dreiecke, Kollider
        (Unity-Achsen: x rechts, y oben, z vorn) und LOD-Entfernungen
  tools/schiffe/out/schiffe_master.blend (komprimiert), Kontrollbilder out/views/*.png (mit --render)
Typen: Frachter (Lukendeckel), Containerschiff (gleicher Rumpf, Container), Kreuzfahrt, Ausflug, Fahrgast, Motorboot.
"""
import json
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import schifflib as L  # noqa: E402
import schiffe as S  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
UNITY_DIR = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Art', 'Schiffe')

# Materialien aller Schiffe (geteilt): Farbe sRGB, Glaette, Metall; emission = Fensterlicht nachts (Unity setzt es
# nur bei Nacht), lamp = Leuchte (Shader FPVSim/Leuchte: tags die Farbe, nachts die HDR-Farbe)
MATS = {
    'Unterwasser':   dict(color=(0.26, 0.10, 0.08), smooth=0.35, metal=0.0),
    'RumpfSchwarz':  dict(color=(0.055, 0.058, 0.062), smooth=0.55, metal=0.0),
    'RumpfRot':      dict(color=(0.48, 0.09, 0.07), smooth=0.5, metal=0.0),
    'RumpfWeiss':    dict(color=(0.86, 0.87, 0.86), smooth=0.62, metal=0.0),
    'Weiss':         dict(color=(0.90, 0.905, 0.90), smooth=0.55, metal=0.0),
    'Creme':         dict(color=(0.86, 0.83, 0.74), smooth=0.5, metal=0.0),
    'StreifenBlau':  dict(color=(0.07, 0.16, 0.33), smooth=0.6, metal=0.0),
    'StreifenRot':   dict(color=(0.62, 0.11, 0.10), smooth=0.6, metal=0.0),
    'StreifenGruen': dict(color=(0.10, 0.36, 0.25), smooth=0.6, metal=0.0),
    'DeckGruen':     dict(color=(0.22, 0.30, 0.24), smooth=0.25, metal=0.0),
    'DeckGrau':      dict(color=(0.46, 0.48, 0.48), smooth=0.25, metal=0.0),
    'DeckWeiss':     dict(color=(0.88, 0.88, 0.86), smooth=0.45, metal=0.0),
    'Holzdeck':      dict(color=(0.55, 0.40, 0.26), smooth=0.3, metal=0.0),
    'Suell':         dict(color=(0.75, 0.62, 0.12), smooth=0.5, metal=0.0),
    'Luke':          dict(color=(0.30, 0.34, 0.35), smooth=0.4, metal=0.3),
    'LukeRippe':     dict(color=(0.26, 0.29, 0.30), smooth=0.4, metal=0.3),
    'Gelb':          dict(color=(0.85, 0.66, 0.10), smooth=0.5, metal=0.0),
    'DachBlau':      dict(color=(0.16, 0.30, 0.50), smooth=0.35, metal=0.0),
    'Edelstahl':     dict(color=(0.80, 0.80, 0.81), smooth=0.85, metal=1.0),
    'Stahl':         dict(color=(0.32, 0.33, 0.34), smooth=0.4, metal=0.6),
    'Dunkel':        dict(color=(0.08, 0.085, 0.09), smooth=0.45, metal=0.2),
    'Rahmen':        dict(color=(0.04, 0.042, 0.045), smooth=0.6, metal=0.0),
    'Anker':         dict(color=(0.10, 0.10, 0.10), smooth=0.3, metal=0.6),
    'Radar':         dict(color=(0.85, 0.85, 0.84), smooth=0.5, metal=0.0),
    'Antenne':       dict(color=(0.85, 0.85, 0.85), smooth=0.4, metal=0.0),
    'Tau':           dict(color=(0.72, 0.66, 0.50), smooth=0.15, metal=0.0),
    'Gummi':         dict(color=(0.03, 0.03, 0.03), smooth=0.2, metal=0.0),
    'Rettungsring':  dict(color=(0.95, 0.36, 0.06), smooth=0.45, metal=0.0),
    'Plane':         dict(color=(0.86, 0.82, 0.72), smooth=0.15, metal=0.0),
    'Liege':         dict(color=(0.20, 0.22, 0.25), smooth=0.3, metal=0.0),
    'Polster':       dict(color=(0.16, 0.24, 0.40), smooth=0.25, metal=0.0),
    'Rasen':         dict(color=(0.20, 0.42, 0.18), smooth=0.1, metal=0.0),
    'Schrift':       dict(color=(0.92, 0.92, 0.90), smooth=0.5, metal=0.0),
    'SchriftBlau':   dict(color=(0.07, 0.16, 0.33), smooth=0.5, metal=0.0),
    'SchriftGruen':  dict(color=(0.10, 0.36, 0.25), smooth=0.5, metal=0.0),
    'ContainerRot':    dict(color=(0.56, 0.13, 0.10), smooth=0.35, metal=0.3),
    'ContainerBlau':   dict(color=(0.12, 0.25, 0.45), smooth=0.35, metal=0.3),
    'ContainerGruen':  dict(color=(0.18, 0.38, 0.26), smooth=0.35, metal=0.3),
    'ContainerGrau':   dict(color=(0.55, 0.56, 0.56), smooth=0.35, metal=0.3),
    'ContainerWeiss':  dict(color=(0.82, 0.82, 0.80), smooth=0.35, metal=0.3),
    'ContainerOrange': dict(color=(0.80, 0.42, 0.10), smooth=0.35, metal=0.3),
    # Glas (undurchsichtig, spiegelnd; nachts innen beleuchtet in drei Helligkeiten)
    'FensterWarm':   dict(color=(0.10, 0.12, 0.14), smooth=0.93, metal=0.0, emission=(1.0, 0.70, 0.40)),
    'FensterHell':   dict(color=(0.11, 0.13, 0.15), smooth=0.93, metal=0.0, emission=(0.85, 0.80, 0.70)),
    'FensterDunkel': dict(color=(0.08, 0.095, 0.11), smooth=0.93, metal=0.0, emission=(0.05, 0.04, 0.03)),
    'Steuerglas':    dict(color=(0.09, 0.12, 0.13), smooth=0.95, metal=0.0, emission=(0.06, 0.08, 0.10)),
    'GlasBruestung': dict(color=(0.30, 0.38, 0.40), smooth=0.95, metal=0.0, alpha=0.35),
    # Lichter (Shader FPVSim/Leuchte)
    'NavRot':        dict(color=(0.55, 0.06, 0.05), smooth=0.8, metal=0.0, lamp=(9.0, 0.35, 0.2)),
    'NavGruen':      dict(color=(0.05, 0.40, 0.18), smooth=0.8, metal=0.0, lamp=(0.25, 7.0, 2.5)),
    'NavWeiss':      dict(color=(0.85, 0.85, 0.80), smooth=0.8, metal=0.0, lamp=(7.0, 6.5, 5.5)),
    'Deckslicht':    dict(color=(0.88, 0.86, 0.80), smooth=0.6, metal=0.0, lamp=(3.2, 2.3, 1.3)),
}

# Entfernungen (m), bis zu denen LOD0 und LOD1 gezeigt werden, und ab der das Schiff verschwindet
LOD_DIST = {
    'Frachter': (170, 650, 4500), 'Containerschiff': (170, 650, 4500), 'Kreuzfahrt': (190, 700, 5000),
    'Ausflug': (120, 450, 3500), 'Fahrgast': (80, 320, 2500), 'Faehre': (55, 220, 1600), 'Motorboot': (40, 160, 1000),
}


def srgb2lin(c):
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def blender_materials():
    out = {}
    for name, m in MATS.items():
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        b = mat.node_tree.nodes['Principled BSDF']
        b.inputs['Base Color'].default_value = (*srgb2lin(m['color']), 1.0)
        b.inputs['Roughness'].default_value = 1.0 - m['smooth']
        b.inputs['Metallic'].default_value = m['metal']
        if 'alpha' in m:
            b.inputs['Alpha'].default_value = m['alpha']
        if 'lamp' in m:
            c = np.array(m['lamp'])
            c = c / max(c)
            b.inputs['Emission Color'].default_value = (*c, 1.0)
            b.inputs['Emission Strength'].default_value = 0.0
        out[name] = mat
    return out


def axis_marker():
    p = L.Part('Achsmarke')
    c = np.array([0.3, 0.5, 0.7])     # Blender: x rechts, y vorn, z oben -> Unity (0.3, 0.7, 0.5)
    v = c + 0.02 * np.array([[1, 0, -0.5], [-1, 0, -0.5], [0, 1, 0.5], [0, -1, 0.5]])
    p.add('Dunkel', v, L.orient_each(v, [(0, 1, 2), (0, 3, 1), (1, 3, 2), (0, 2, 3)], c))
    return p


def build(mats, only=None):
    objs, report, infos = [], {}, {}
    for typ, fn in S.TYPES.items():
        if only and typ not in only:
            continue
        for lod in range(3):
            t0 = time.time()
            rng = np.random.default_rng(1234 + sum(map(ord, typ)))
            L.DETAIL = lod
            part, info = fn(lod, rng)
            part.name = '%s_L%d' % (typ, lod)
            o = L.build_object(part, mats, weighted=(lod < 2))
            objs.append(o)
            report[part.name] = L.tris(o)
            if lod == 0:
                infos[typ] = info
            print('%-18s %8d Dreiecke  %5.1f s' % (part.name, report[part.name], time.time() - t0), flush=True)
    objs.append(L.build_object(axis_marker(), mats, weighted=False))
    return objs, report, infos


def export(objs, fbx):
    rot = Matrix.Rotation(math.pi, 4, 'Z')
    for o in objs:
        o.data.transform(rot)
        o.data.update()
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             mesh_smooth_type='OFF', use_tspace=False, use_triangles=True, add_leaf_bones=False,
                             path_mode='STRIP', embed_textures=False, use_mesh_modifiers=True, bake_anim=False)
    for o in objs:
        o.data.transform(rot.inverted())
        o.data.update()


# ------------------------------------------------------------------ Kontrollbilder

def setup_render(night=False):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 24
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = 'AgX' if 'AgX' in [x.identifier for x in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
    world = bpy.data.worlds.get('W') or bpy.data.worlds.new('W')
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes['Background']
    bg.inputs['Color'].default_value = (0.02, 0.03, 0.06, 1.0) if night else (0.45, 0.6, 0.85, 1.0)
    bg.inputs['Strength'].default_value = 0.15 if night else 0.9
    sun = bpy.data.objects.get('Sonne')
    if sun is None:
        sd = bpy.data.lights.new('Sonne', 'SUN')
        sun = bpy.data.objects.new('Sonne', sd)
        sc.collection.objects.link(sun)
        sun.rotation_euler = (math.radians(48), 0, math.radians(140))
    sun.data.energy = 0.02 if night else 4.0
    # Wasser: dunkles, glattes Gruengrau mit leichten Wellen
    wo = bpy.data.objects.get('Wasser')
    if wo is None:
        me = bpy.data.meshes.new('Wasser')
        s = 2000.0
        me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
        wo = bpy.data.objects.new('Wasser', me)
        sc.collection.objects.link(wo)
        m = bpy.data.materials.new('WasserR')
        m.use_nodes = True
        b = m.node_tree.nodes['Principled BSDF']
        b.inputs['Base Color'].default_value = (0.03, 0.05, 0.045, 1)
        b.inputs['Roughness'].default_value = 0.08
        nt = m.node_tree
        noise = nt.nodes.new('ShaderNodeTexNoise')
        noise.inputs['Scale'].default_value = 0.6
        bump = nt.nodes.new('ShaderNodeBump')
        bump.inputs['Strength'].default_value = 0.08
        nt.links.new(noise.outputs['Fac'], bump.inputs['Height'])
        nt.links.new(bump.outputs['Normal'], b.inputs['Normal'])
        me.materials.append(m)
    for name, m in MATS.items():
        mat = bpy.data.materials.get(name)
        if mat is None:
            continue
        b = mat.node_tree.nodes['Principled BSDF']
        if 'lamp' in m:
            b.inputs['Emission Strength'].default_value = 12.0 if night else 0.0
        elif 'emission' in m:
            c = m['emission']
            b.inputs['Emission Color'].default_value = (*c, 1.0)
            b.inputs['Emission Strength'].default_value = 2.5 if night else 0.0


def cam_to(cam, pos, aim, lens_deg):
    cam.location = pos
    d = Vector(aim) - Vector(pos)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cam.data.angle = math.radians(lens_deg)


def render_views(objs, infos, out_dir, only=None, night_too=True):
    sc = bpy.context.scene
    cd = bpy.data.cameras.new('K')
    cam = bpy.data.objects.new('K', cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cd.clip_end = 5000
    os.makedirs(out_dir, exist_ok=True)
    byname = {o.name: o for o in objs}
    for typ, info in infos.items():
        Ls, B, top = info['length'], info['beam'], info.get('top', 5)
        for o in objs:
            o.hide_render = o.name != typ + '_L0'
        d = max(Ls, 8)
        views = {
            'bug': ((0.55 * d + 6, 0.45 * d + 8, 0.22 * d + 3), (0, 0.1 * d, top * 0.35), 38),
            'heck': ((-0.5 * d - 6, -0.5 * d - 8, 0.2 * d + 3), (0, -0.15 * d, top * 0.35), 38),
            'seite': ((-1.05 * d - 10, 0.05 * d, 0.06 * d + 2.0), (0, 0, top * 0.35), 42),
            'drohne': ((0.18 * B + 3, 0.3 * Ls, top + 2.5), (0, -0.05 * Ls, top * 0.5), 75),
            'nah': ((0.5 * B + 2.0, 0.42 * Ls, info.get('deck', 1) + 1.6), (0, 0.5 * Ls - 0.08 * Ls, info.get('deck', 1)), 55),
        }
        setup_render(False)
        for vname, (pos, aim, lens) in views.items():
            cam_to(cam, pos, aim, lens)
            sc.render.filepath = os.path.join(out_dir, '%s_%s.png' % (typ, vname))
            bpy.ops.render.render(write_still=True)
            print('Bild', typ, vname, flush=True)
        if night_too:
            setup_render(True)
            # Nachtansicht von schraeg hinten (Steuerhaus, Hecklicht, Seitenlicht) bei Schiffen mit Steuerhaus achtern
            pos, aim, lens = views['heck' if typ in ('Frachter', 'Containerschiff') else 'bug']
            cam_to(cam, pos, aim, lens)
            sc.render.filepath = os.path.join(out_dir, '%s_nacht.png' % typ)
            bpy.ops.render.render(write_still=True)
            setup_render(False)
        # Detailstufen nebeneinander (Seitenansicht, von oben schraeg)
        for lod in range(3):
            o = byname.get('%s_L%d' % (typ, lod))
            if o:
                o.hide_render = False
                o.location = (0, 0, 0)
                o.location.x = (lod - 1) * (B + 4.0 + 0.1 * Ls)
        cam_to(cam, (0.0, -0.9 * d - 25, 0.35 * d + 8), (0, 0, top * 0.3), 50)
        sc.render.filepath = os.path.join(out_dir, '%s_lod.png' % typ)
        bpy.ops.render.render(write_still=True)
        for lod in range(3):
            o = byname.get('%s_L%d' % (typ, lod))
            if o:
                o.location = (0, 0, 0)


def main():
    a = sys.argv
    out = a[a.index('--out') + 1] if '--out' in a else os.path.join(HERE, 'out')
    only = set(a[a.index('--only') + 1].split(',')) if '--only' in a else None
    os.makedirs(out, exist_ok=True)
    L.reset_scene()
    mats = blender_materials()
    objs, report, infos = build(mats, only)
    if '--noexport' not in a and not only:
        os.makedirs(UNITY_DIR, exist_ok=True)
        export(objs, os.path.join(UNITY_DIR, 'schiffe.fbx'))
        types = {}
        for typ, info in infos.items():
            dist = LOD_DIST[typ]
            types[typ] = dict(length=info['length'], beam=info['beam'], draft=info['draft'], deck=info['deck'],
                              top=info['top'], colliders=info['colliders'], lodDistances=list(dist),
                              triangles=[report['%s_L%d' % (typ, l)] for l in range(3)])
        table = dict(types=[dict(name=k, **v) for k, v in types.items()],
                     materials=[dict(name=k, color=list(v['color']), smooth=v['smooth'], metal=v['metal'],
                                     alpha=v.get('alpha', 1.0), emission=list(v.get('emission', (0, 0, 0))),
                                     lamp=list(v.get('lamp', (0, 0, 0)))) for k, v in MATS.items()])
        with open(os.path.join(UNITY_DIR, 'schiffe_daten.json'), 'w') as f:
            json.dump(table, f, indent=1)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'schiffe_master.blend'), compress=True)
    if '--render' in a:
        render_views(objs, infos, os.path.join(out, 'views'), only)


if __name__ == '__main__':
    main()
