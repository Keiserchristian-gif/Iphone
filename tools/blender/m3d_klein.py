# Verkleinert eine Figur für die 3D-Ansicht im Spiel: Netz auf rund 10 000 Punkte, Bild 512 px als JPEG, keine Bewegungen, keine Normalenkarte.
# Aufruf: blender -b -P m3d_klein.py -- <eingabe.glb> <ausgabe.glb>
import bpy, sys
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
for o in list(bpy.data.objects):
    if o.type == 'MESH' and not any(m.type == 'ARMATURE' for m in o.modifiers): bpy.data.objects.remove(o)
for o in bpy.data.objects:
    if o.type == 'MESH' and len(o.data.vertices) > 12000:
        d = o.modifiers.new('dez', 'DECIMATE'); d.ratio = 10000 / len(o.data.vertices)
        bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_move_to_index(modifier='dez', index=0); bpy.ops.object.modifier_apply(modifier='dez')
for m in bpy.data.materials:
    if not m.use_nodes: continue
    for n in list(m.node_tree.nodes):
        if n.type == 'NORMAL_MAP' or (n.type == 'TEX_IMAGE' and n.image and 'normal' in n.image.name.lower()): m.node_tree.nodes.remove(n)
for im in bpy.data.images:
    if im.size[0] > 512: im.scale(512, 512)
for act in list(bpy.data.actions): bpy.data.actions.remove(act)
bpy.ops.export_scene.gltf(filepath=a[1], export_format='GLB', export_skins=True, export_animations=False, export_image_format='JPEG', export_jpeg_quality=80, export_normals=True, export_tangents=False)
print('KLEIN', a[1])
