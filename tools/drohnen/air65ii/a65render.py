"""Studio-Licht, Kameras und Rendern (Cycles CPU) fuer die Kontrollansichten. Szene in Metern."""
import math

import bpy
from mathutils import Vector


def studio(bg=(1.0, 1.0, 1.0), strength=1.0, dark=False):
    sc = bpy.context.scene
    w = bpy.data.worlds.get('studio') or bpy.data.worlds.new('studio')
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputWorld')
    # Beleuchtung: weicher heller Himmel oben, dunkler unten (Reflexionen mit Verlauf); die Kamera sieht den Hintergrund bg
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['Generated'], sep.inputs['Vector'])
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position = 0.30
    ramp.color_ramp.elements[0].color = (0.62, 0.62, 0.64, 1) if not dark else (0.02, 0.02, 0.02, 1)
    ramp.color_ramp.elements[1].position = 0.80
    ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1)
    nt.links.new(sep.outputs['Z'], ramp.inputs['Fac'])
    bgl = nt.nodes.new('ShaderNodeBackground')
    bgl.inputs['Strength'].default_value = 0.55 * strength
    nt.links.new(ramp.outputs['Color'], bgl.inputs['Color'])
    bgc = nt.nodes.new('ShaderNodeBackground')
    bgc.inputs['Color'].default_value = (*bg, 1)
    bgc.inputs['Strength'].default_value = 1.0
    lp = nt.nodes.new('ShaderNodeLightPath')
    mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(lp.outputs['Is Camera Ray'], mix.inputs['Fac'])
    nt.links.new(bgl.outputs['Background'], mix.inputs[1])
    nt.links.new(bgc.outputs['Background'], mix.inputs[2])
    nt.links.new(mix.outputs['Shader'], out.inputs['Surface'])
    for name, loc, energy, size in (('key', (0.22, -0.28, 0.42), 7.0, 0.30), ('fill', (-0.35, -0.12, 0.25), 2.6, 0.45),
                                    ('rim', (-0.05, 0.40, 0.28), 4.0, 0.30), ('top', (0.0, 0.0, 0.5), 3.0, 0.6), ('under', (0.0, 0.0, -0.35), 2.0, 0.5)):
        lo = bpy.data.objects.get('L_' + name)
        if lo is None:
            ld = bpy.data.lights.new('L_' + name, 'AREA')
            lo = bpy.data.objects.new('L_' + name, ld)
            sc.collection.objects.link(lo)
        lo.data.energy = energy * strength
        lo.data.shape = 'DISK'          # runde Softboxen: keine eckigen Spiegelungen im Objektivglas
        lo.data.size = size
        lo.location = loc
        d = Vector((0, 0, 0.006)) - Vector(loc)
        lo.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    return sc


def camera(loc, target=(0, 0, 0.006), lens=None, fov_deg=None, roll=0.0, ortho=None, name='Cam', up=None):
    sc = bpy.context.scene
    co = bpy.data.objects.get(name)
    if co is None:
        cd = bpy.data.cameras.new(name)
        co = bpy.data.objects.new(name, cd)
        sc.collection.objects.link(co)
    cd = co.data
    cd.clip_start = 0.001
    cd.clip_end = 10.0
    cd.sensor_fit = 'HORIZONTAL'
    if ortho:
        cd.type = 'ORTHO'
        cd.ortho_scale = ortho
    else:
        cd.type = 'PERSP'
        if fov_deg:
            cd.angle = math.radians(fov_deg)
        elif lens:
            cd.lens = lens
    co.location = loc
    d = Vector(target) - Vector(loc)
    q = d.to_track_quat('-Z', 'Y' if up is None else up)
    co.rotation_euler = q.to_euler()
    if roll:
        co.rotation_euler.rotate_axis('Z', math.radians(roll))
    sc.camera = co
    return co


def render(path, w=1200, h=900, samples=64, transparent=False, denoise=True, fmt='PNG'):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = denoise
    sc.cycles.max_bounces = 12
    sc.cycles.transmission_bounces = 12
    sc.cycles.transparent_max_bounces = 24
    sc.cycles.use_adaptive_sampling = True
    sc.render.resolution_x = w
    sc.render.resolution_y = h
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = transparent
    sc.render.image_settings.file_format = fmt
    if fmt == 'JPEG':
        sc.render.image_settings.quality = 90
        sc.render.image_settings.color_mode = 'RGB'
    else:
        sc.render.image_settings.color_mode = 'RGBA' if transparent else 'RGB'
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path
