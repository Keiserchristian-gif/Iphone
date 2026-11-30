"""Bereitet Figuren, Animationen und Requisiten für die Echtzeit-3D-Darstellung im Browser auf:
weniger Dreiecke, kleinere Texturen, alle Animationen in einer Datei (alle Figuren teilen dasselbe Skelett).
Aufruf: blender -b -P figuren3d.py -- <glb-ordner> <arbeitsordner mit mod/> <ziel-ordner>"""
import bpy, sys, os
A = sys.argv[sys.argv.index('--') + 1:]; GLB, WORK, OUT = A[0], A[1], A[2]; os.makedirs(OUT, exist_ok=True)
def leer(): bpy.ops.wm.read_factory_settings(use_empty=True)
def tris(o): o.data.calc_loop_triangles(); return len(o.data.loop_triangles)
def klein(size):
    for im in bpy.data.images:
        if im.size[0] > size: im.scale(size, size)
def dezimieren(objs, ziel):
    n = sum(tris(o) for o in objs)
    for o in objs:
        if n > ziel: m = o.modifiers.new('d', 'DECIMATE'); m.ratio = ziel / n; bpy.context.view_layer.objects.active = o; 
    return n
def export(pfad, anim=False, **kw):
    bpy.ops.export_scene.gltf(filepath=pfad, export_format='GLB', export_image_format='JPEG', export_jpeg_quality=82, export_animations=anim, export_apply=not anim and kw.get('apply', False), export_skins=True, export_yup=True, **{k: v for k, v in kw.items() if k != 'apply'})
    print('EXPORT', os.path.basename(pfad), os.path.getsize(pfad) // 1024, 'KB')
# ---- Figuren: Netz + Skelett, ohne Animation ----
for name, datei, ziel in [('knight', 'knight_idle.glb', 9000), ('skel', 'skel_idle.glb', 6500), ('ghoul', 'ghoul.glb', 6500), ('mage', 'mage.glb', 8000), ('rogue', 'rogue.glb', 8000), ('archer', 'archer.glb', 8000)]:
    leer(); bpy.ops.import_scene.gltf(filepath=os.path.join(GLB, datei))
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and not any(m.type == 'ARMATURE' for m in o.modifiers): bpy.data.objects.remove(o, do_unlink=True)
    ms = [o for o in bpy.data.objects if o.type == 'MESH']
    # Dezimieren vor dem Skelett-Modifikator anwenden: Gewichte bleiben erhalten
    n = sum(tris(o) for o in ms)
    for o in ms:
        if n > ziel:
            bpy.context.view_layer.objects.active = o; m = o.modifiers.new('d', 'DECIMATE'); m.ratio = ziel / n
            while o.modifiers[0].name != 'd': bpy.ops.object.modifier_move_up(modifier='d')
            bpy.ops.object.modifier_apply(modifier='d')
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for o in bpy.data.objects:
        if o.animation_data: o.animation_data_clear()
    klein(1024); print('FIGUR', name, n, '->', sum(tris(o) for o in ms))
    export(os.path.join(OUT, name + '.glb'))
# ---- Animationen: ein Skelett, alle Bewegungen als benannte Clips ----
leer(); bpy.ops.import_scene.gltf(filepath=os.path.join(GLB, 'knight_idle.glb'))
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); basis = set(bpy.data.objects)
for o in list(bpy.data.objects):
    if o.type == 'MESH': bpy.data.objects.remove(o, do_unlink=True)
basis = set(bpy.data.objects); clips = {'idle': arm.animation_data.action}
for kurz, datei in [('run', 'knight_run'), ('atk', 'knight_atk'), ('atk2', 'knight_atk2'), ('block', 'knight_block'), ('bow', 'knight_bow'), ('cast', 'knight_cast'), ('hit', 'knight_hit'), ('leap', 'knight_leap'), ('roar', 'knight_roar'), ('roll', 'knight_roll'), ('slam', 'knight_slam'), ('spin', 'knight_spin'), ('stance', 'knight_stance'), ('s_atk', 'skel_atk'), ('s_die', 'skel_die'), ('s_idle', 'skel_idle'), ('s_run', 'skel_run')]:
    vor = set(bpy.data.actions); bpy.ops.import_scene.gltf(filepath=os.path.join(GLB, datei + '.glb')); neu = [a for a in bpy.data.actions if a not in vor]
    if neu: neu[0].use_fake_user = True; clips[kurz] = neu[0]
    for o in list(bpy.data.objects):
        if o not in basis: bpy.data.objects.remove(o, do_unlink=True)
arm.animation_data.action = None
for kurz, act in clips.items():
    act.name = kurz; tr = arm.animation_data.nla_tracks.new(); tr.name = kurz; tr.strips.new(kurz, int(act.frame_range[0]), act)
    print('CLIP', kurz, act.frame_range[:])
export(os.path.join(OUT, 'anims.glb'), anim=True, export_animation_mode='NLA_TRACKS', export_force_sampling=True, export_optimize_animation_size=True)
# ---- Requisiten ----
for name, quelle, ziel in [('crate', 'wooden_crate_01', 1500), ('statue', 'gothic_statue', 6000), ('boulder', 'boulder_01', 2500), ('chest', 'treasure_chest', 3000)]:
    leer(); bpy.ops.import_scene.gltf(filepath=os.path.join(WORK, 'mod', quelle, quelle + '.gltf')); ms = [o for o in bpy.data.objects if o.type == 'MESH']; n = sum(tris(o) for o in ms)
    for o in ms:
        if n > ziel: bpy.context.view_layer.objects.active = o; m = o.modifiers.new('d', 'DECIMATE'); m.ratio = ziel / n; bpy.ops.object.modifier_apply(modifier='d')
    klein(512); print('REQ', name, n, '->', sum(tris(o) for o in ms)); export(os.path.join(OUT, 'p_' + name + '.glb'))
