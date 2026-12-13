"""Baut Kabine, Gehaenge und Laufwerk der Rheinseilbahn in drei Detailstufen und exportiert sie fuer Unity.

    <bpy-python> tools/seilbahn/export_unity.py [--render] [--out tools/seilbahn/out]

Ergebnis:
  unity/FPVSim/Assets/FPVSim/Art/Seilbahn/seilbahn_gondel.fbx   Objekte Kabine_L0..2 (mit Gehaenge, Ursprung Gelenk),
        Laufwerk_L0..2 (Ursprung Fahrbahnmitte), Nummer_01..18, Achsmarke (Punkt 0.3 rechts, 0.5 vorn, 0.7 oben)
  .../seilbahn_materialien.json   Materialwerte fuer URP/Lit (SeilbahnBuilder liest sie)
  tools/seilbahn/out/gondel_master.blend, Kontrollbilder out/views/*.png (mit --render)
Achsen im FBX: die Daten werden vor dem Export um 180 Grad um Z gedreht, damit Unity (bakeAxisConversion) x nach
aussen, y nach oben und z in Fahrtrichtung erhaelt; die Achsmarke prueft das beim Import.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sblib as L  # noqa: E402
import gondel as G  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
UNITY_DIR = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Art', 'Seilbahn')

# Materialien: Name -> (Farbe sRGB, Glaette, Metall, Durchsicht alpha, Leuchten)
# Farben nach Fotos seilbahn_00/_03/_09 (silbern-grauer Laufwerk/Gehaenge, schwarzer Rahmen, cremeweisser Gurt,
# dunkles Glas), Innenraum geschaetzt.
MATS = {
    'Lack':       dict(color=(0.86, 0.85, 0.80), smooth=0.78, metal=0.0),
    'Rahmen':     dict(color=(0.045, 0.047, 0.05), smooth=0.62, metal=0.0),
    'Dach':       dict(color=(0.55, 0.56, 0.58), smooth=0.55, metal=0.55),
    'Unterboden': dict(color=(0.30, 0.31, 0.32), smooth=0.40, metal=0.45),
    'Glas':       dict(color=(0.13, 0.15, 0.16), smooth=0.95, metal=0.0, alpha=0.42),
    'Gummi':      dict(color=(0.02, 0.02, 0.022), smooth=0.25, metal=0.0),
    'Innen':      dict(color=(0.70, 0.71, 0.72), smooth=0.35, metal=0.0, emission=(0.42, 0.40, 0.36)),
    'Boden':      dict(color=(0.16, 0.16, 0.17), smooth=0.20, metal=0.0, emission=(0.07, 0.065, 0.06)),
    'Sitz':       dict(color=(0.23, 0.25, 0.27), smooth=0.45, metal=0.0, emission=(0.10, 0.10, 0.10)),
    'Edelstahl':  dict(color=(0.78, 0.78, 0.79), smooth=0.80, metal=1.0),
    'Licht':      dict(color=(0.93, 0.93, 0.90), smooth=0.5, metal=0.0, lamp=(4.0, 3.5, 2.8)),
    'Gehaenge':   dict(color=(0.60, 0.61, 0.63), smooth=0.50, metal=0.60),
    'Stahl':      dict(color=(0.58, 0.59, 0.60), smooth=0.42, metal=0.70),
    'Dunkel':     dict(color=(0.12, 0.125, 0.13), smooth=0.45, metal=0.5),
    'Rolle':      dict(color=(0.04, 0.04, 0.045), smooth=0.30, metal=0.0),
    'Schrift':    dict(color=(0.92, 0.92, 0.92), smooth=0.50, metal=0.0),
}
LOD_HEIGHTS = [0.22, 0.045, 0.0012]
CABINS = 18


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
            b.inputs['Transmission Weight'].default_value = 0.0
            mat.blend_method = 'BLEND' if hasattr(mat, 'blend_method') else None
        if 'lamp' in m:
            b.inputs['Emission Color'].default_value = (1.0, 0.95, 0.85, 1.0)
            b.inputs['Emission Strength'].default_value = 1.5
        out[name] = mat
    return out


def merged(name, *parts):
    p = L.Part(name)
    for q in parts:
        for mat, (vs, fs, info) in q.groups.items():
            g = p.groups.setdefault(mat, [[], [], []])
            base = sum(len(a) for a in g[0])
            g[0].extend(vs)
            g[1].extend([tuple(i + base for i in f) for f in fs])
    return p


def build(mats):
    objs = []
    report = {}
    for lod in range(3):
        p = merged('Kabine_L%d' % lod, G.cabin(lod), G.hanger(lod))
        objs.append(L.build_object(p, mats))
        c = G.carriage(lod)
        objs.append(L.build_object(c, mats))
        report['Kabine_L%d' % lod] = L.tris(objs[-2])
        report['Laufwerk_L%d' % lod] = L.tris(objs[-1])
    for k in range(1, CABINS + 1):
        objs.append(L.build_object(G.number_part(k), mats))
    # Kollisionskoerper der Kabine (ohne Gehaenge): die ferne Stufe, Unity macht daraus eine konvexe Huelle
    hull = G.cabin(2)
    hull.name = 'Kollision_Kabine'
    objs.append(L.build_object(hull, mats))
    objs.append(L.build_object(G.axis_marker(), mats))
    return objs, report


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

def render_views(objs, out_dir):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 40
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = 1000, 760
    sc.view_settings.view_transform = 'AgX' if 'AgX' in [x.identifier for x in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
    world = bpy.data.worlds.new('W')
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes['Background']
    bg.inputs['Color'].default_value = (0.42, 0.58, 0.85, 1.0)
    bg.inputs['Strength'].default_value = 0.9
    sun = bpy.data.lights.new('Sonne', 'SUN')
    sun.energy = 4.0
    so = bpy.data.objects.new('Sonne', sun)
    so.rotation_euler = (math.radians(50), 0, math.radians(35))
    sc.collection.objects.link(so)
    byname = {o.name: o for o in objs}
    show = {'Kabine_L0', 'Laufwerk_L0', 'Nummer_17'}
    for o in objs:
        o.hide_render = o.name not in show
    lw = byname['Laufwerk_L0']
    lw.location = (-G.HINGE_OUT, 0.0, G.HINGE_DOWN)
    # Seile zur Ansicht: zwei Tragseile und das Zugseil
    rp = L.Part('Seile')
    for x in (-G.TRACK_HALF, G.TRACK_HALF):
        L.tube(rp, 'Rahmen', np.array([[x - G.HINGE_OUT, -12.0, G.HINGE_DOWN], [x - G.HINGE_OUT, 12.0, G.HINGE_DOWN]]), G.ROPE_R, 16)
    L.tube(rp, 'Rahmen', np.array([[-G.HINGE_OUT, -12.0, G.HINGE_DOWN + G.HAUL_Z], [-G.HINGE_OUT, 12.0, G.HINGE_DOWN + G.HAUL_Z]]), G.HAUL_R, 16)
    ropes = L.build_object(rp, {m.name: m for m in bpy.data.materials})
    cam_data = bpy.data.cameras.new('K')
    cam = bpy.data.objects.new('K', cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    views = {
        # wie Foto seilbahn_00: von unten schraeg vorn rechts
        'unten_vorn': ((5.5, 7.0, -8.5), (0.0, 0.0, -3.2), 42),
        'seite_tuer': ((9.0, 1.0, -3.6), (0.0, 0.0, -3.0), 40),
        'stirn': ((0.8, 11.0, -3.0), (0.0, 0.0, -2.8), 35),
        'laufwerk': ((1.8, 2.6, 0.9), (-0.55, 0.0, 0.25), 55),
        'innen': ((1.65, 0.6, -3.35), (-0.6, -0.5, -4.1), 75),
        'oben': ((4.0, -5.0, 2.5), (0.0, 0.0, -2.0), 45),
    }
    os.makedirs(out_dir, exist_ok=True)
    for name, (pos, aim, lens_deg) in views.items():
        cam.location = pos
        d = Vector(aim) - Vector(pos)
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        cam_data.angle = math.radians(lens_deg)
        sc.render.filepath = os.path.join(out_dir, name + '.png')
        bpy.ops.render.render(write_still=True)
        print('Bild', name)
    bpy.data.objects.remove(ropes)
    lw.location = (0, 0, 0)


def main():
    a = sys.argv
    out = a[a.index('--out') + 1] if '--out' in a else os.path.join(HERE, 'out')
    os.makedirs(out, exist_ok=True)
    L.reset_scene()
    mats = blender_materials()
    objs, report = build(mats)
    for k, v in report.items():
        print('%-12s %7d Dreiecke' % (k, v))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'gondel_master.blend'))
    os.makedirs(UNITY_DIR, exist_ok=True)
    export(objs, os.path.join(UNITY_DIR, 'seilbahn_gondel.fbx'))
    table = dict(lodHeights=LOD_HEIGHTS, hingeOut=G.HINGE_OUT, hingeDown=G.HINGE_DOWN, trackHalf=G.TRACK_HALF,
                 haulZ=G.HAUL_Z, ropeRadius=G.ROPE_R, haulRadius=G.HAUL_R, cabinDrop=G.CABIN_DROP,
                 cabin=dict(halfWidth=G.A, halfLength=G.B, height=G.H_TOP, bottom=G.Z0),
                 hanger=[list(p) for p in G.HANGER_CTRL], triangles=report,
                 materials=[dict(name=k, color=list(v['color']), smooth=v['smooth'], metal=v['metal'],
                                 alpha=v.get('alpha', 1.0), emission=list(v.get('emission', (0, 0, 0))),
                                 lamp=list(v.get('lamp', (0, 0, 0)))) for k, v in MATS.items()])
    with open(os.path.join(UNITY_DIR, 'seilbahn_materialien.json'), 'w') as f:
        json.dump(table, f, indent=1)
    if '--render' in a:
        render_views(objs, os.path.join(out, 'views'))


if __name__ == '__main__':
    main()
