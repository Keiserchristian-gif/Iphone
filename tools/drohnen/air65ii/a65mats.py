"""PBR-Materialien des Air65-II-Modells (Principled BSDF). Werte fuer Unity stehen zusaetzlich im Material (m['unity'])
und werden von export.py in out/air65ii_materials.json geschrieben (Basisfarbe sRGB, Metallic, Glaette, Alpha, Textur)."""
import os

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = os.path.join(HERE, 'out', 'textures')
MATS = {}


def _img(name):
    p = os.path.join(TEX, name)
    if not os.path.exists(p):
        print('Textur fehlt:', p)
        return None
    return bpy.data.images.load(p, check_existing=True)


def lin2srgb(c):
    return [(12.92 * x if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055) for x in c]


def mat(name, color, rough=0.5, metal=0.0, alpha=1.0, transmission=0.0, ior=1.45, coat=0.0, coat_rough=0.05, sss=0.0,
        tex=None, tex_mr=None, tex_n=None, aniso=0.0, emission=None, spec=0.5, game=None, normal_strength=0.5):
    """game: Angaben fuer das Spielmodell (Unity URP/Lit): dict(alpha=, smooth=, metal=, color=) ueberschreibt die Ableitung."""
    if name in MATS:
        return MATS[name]
    g = dict(color=lin2srgb(color), smooth=round(1.0 - rough, 3), metal=metal, alpha=1.0,
             tex=tex, tex_mr=tex_mr, tex_n=tex_n, transparent=False)
    if game:
        g.update(game)
    if name in bpy.data.materials and 'unity' in bpy.data.materials[name]:   # schon da (z. B. geladener Master)
        MATS[name] = bpy.data.materials[name]
        MATS[name]['unity'] = repr(g)       # Spielwerte immer aus dieser Datei (export.py nach Aenderungen ohne neuen Master)
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*color, 1.0)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    b.inputs['IOR'].default_value = ior
    b.inputs['Alpha'].default_value = alpha
    b.inputs['Transmission Weight'].default_value = transmission
    b.inputs['Coat Weight'].default_value = coat
    b.inputs['Coat Roughness'].default_value = coat_rough
    b.inputs['Anisotropic'].default_value = aniso
    b.inputs['Specular IOR Level'].default_value = spec
    if sss > 0:
        b.inputs['Subsurface Weight'].default_value = sss
        b.inputs['Subsurface Radius'].default_value = (0.9, 1.1, 1.4)
        b.inputs['Subsurface Scale'].default_value = 0.8
    uv = None
    if tex or tex_mr or tex_n:
        uv = nt.nodes.new('ShaderNodeTexCoord')
    if tex:
        img = _img(tex)
        if img is not None:
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = img
            t.interpolation = 'Cubic'
            nt.links.new(uv.outputs['UV'], t.inputs['Vector'])
            nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    if tex_mr:
        img = _img(tex_mr)
        if img is not None:
            img.colorspace_settings.name = 'Non-Color'
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = img
            nt.links.new(uv.outputs['UV'], t.inputs['Vector'])
            sep = nt.nodes.new('ShaderNodeSeparateColor')
            nt.links.new(t.outputs['Color'], sep.inputs['Color'])
            nt.links.new(sep.outputs['Red'], b.inputs['Metallic'])
            nt.links.new(sep.outputs['Green'], b.inputs['Roughness'])
    if tex_n:
        img = _img(tex_n)
        if img is not None:
            img.colorspace_settings.name = 'Non-Color'
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = img
            nt.links.new(uv.outputs['UV'], t.inputs['Vector'])
            nm = nt.nodes.new('ShaderNodeNormalMap')
            nm.inputs['Strength'].default_value = normal_strength
            nt.links.new(t.outputs['Color'], nm.inputs['Color'])
            nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    if emission is not None:
        b.inputs['Emission Color'].default_value = (*emission, 1.0)
        b.inputs['Emission Strength'].default_value = 1.0
    if alpha < 1.0:
        m.surface_render_method = 'BLENDED'
    m['unity'] = repr(g)
    MATS[name] = m
    return m


def make_materials():
    # Rahmen: halbtransparenter hellblauer Kunststoff (weich, matt), Licht dringt ein
    mat('A65_FrameBlue', (0.25, 0.46, 0.68), rough=0.46, transmission=0.30, sss=0.30, ior=1.48,
        game=dict(color=[0.62, 0.79, 0.93], smooth=0.42))   # Produktbilder: blasses Himmelblau (164, 194, 214 auf Weiss)
    # Kanzel: milchig weisser, leicht durchscheinender Kunststoff
    mat('A65_CanopyWhite', (0.78, 0.80, 0.82), rough=0.45, transmission=0.72, sss=0.20, ior=1.5,
        game=dict(color=[0.80, 0.81, 0.83], smooth=0.45))
    # Propeller: klarer Kunststoff, leicht matt (Spritzguss), durchsichtig
    # Propeller: klarer, leicht milchiger Kunststoff; auf den Produktbildern deutlich grau-weiss sichtbar, nicht glasklar
    mat('A65_PropClear', (0.82, 0.84, 0.87), rough=0.10, transmission=0.95, ior=1.50,
        game=dict(color=[0.78, 0.80, 0.84], smooth=0.70, alpha=0.50, transparent=True))
    mat('A65_PropHub', (0.95, 0.96, 0.98), rough=0.05, transmission=1.0, ior=1.50,
        game=dict(color=[0.90, 0.92, 0.95], smooth=0.85, alpha=0.55, transparent=True))
    mat('A65_BellAlu', (0.80, 0.81, 0.83), rough=0.20, metal=1.0, aniso=0.5, tex='motor_bell_albedo.png', tex_mr='motor_bell_mr.png',
        game=dict(color=[1, 1, 1], smooth=0.72, metal=1.0))
    mat('A65_AluPlain', (0.78, 0.79, 0.81), rough=0.25, metal=1.0, aniso=0.4)
    mat('A65_BlueAnodized', (0.07, 0.42, 0.80), rough=0.26, metal=1.0, game=dict(color=[0.20, 0.62, 0.92], smooth=0.70, metal=0.9))
    mat('A65_Steel', (0.72, 0.73, 0.75), rough=0.16, metal=1.0)
    mat('A65_BlackOxide', (0.03, 0.03, 0.035), rough=0.32, metal=0.85)
    mat('A65_Copper', (0.93, 0.50, 0.25), rough=0.30, metal=1.0)
    mat('A65_Gold', (1.00, 0.75, 0.36), rough=0.22, metal=1.0)
    mat('A65_Solder', (0.80, 0.81, 0.82), rough=0.18, metal=1.0)
    mat('A65_Magnet', (0.20, 0.20, 0.21), rough=0.40, metal=0.8)
    mat('A65_RubberBlack', (0.022, 0.022, 0.025), rough=0.75)
    mat('A65_PlasticBlack', (0.025, 0.025, 0.028), rough=0.42)
    mat('A65_WireBlack', (0.022, 0.022, 0.024), rough=0.33, coat=0.3)
    mat('A65_WireRed', (0.55, 0.02, 0.02), rough=0.28, coat=0.4, metal=0.2)
    mat('A65_Heatshrink', (0.03, 0.03, 0.032), rough=0.58)
    mat('A65_PlasticWhite', (0.86, 0.86, 0.84), rough=0.45, sss=0.2)
    mat('A65_PCB', (1, 1, 1), rough=0.55, spec=0.35, tex='pcb_albedo.png', tex_mr='pcb_mr.png', game=dict(color=[1, 1, 1], smooth=0.42))
    mat('A65_PCBEdge', (0.25, 0.26, 0.08), rough=0.5)
    mat('A65_CamPCB', (1, 1, 1), rough=0.35, tex='campcb_albedo.png', tex_mr='campcb_mr.png', game=dict(color=[1, 1, 1], smooth=0.6))
    mat('A65_Chip', (0.022, 0.022, 0.025), rough=0.55, spec=0.35)   # matte Vergussmasse (Produktbilder: tiefschwarz)
    mat('A65_CapTan', (0.52, 0.40, 0.25), rough=0.5)
    mat('A65_ResBlack', (0.04, 0.04, 0.045), rough=0.4)
    mat('A65_Glass', (0.85, 0.88, 1.0), rough=0.02, transmission=1.0, ior=1.52, coat=1.0, game=dict(color=[0.06, 0.07, 0.12], smooth=0.96))
    mat('A65_LensInner', (0.02, 0.025, 0.06), rough=0.05, coat=1.0, game=dict(color=[0.05, 0.06, 0.12], smooth=0.95))
    mat('A65_LensBarrel', (0.018, 0.018, 0.02), rough=0.38)
    mat('A65_Battery', (1, 1, 1), rough=0.30, coat=0.5, coat_rough=0.12, tex='battery_albedo.png', tex_n='battery_normal.png',
        game=dict(color=[1, 1, 1], smooth=0.62))
    mat('A65_BlueSilicone', (0.05, 0.22, 0.85), rough=0.48, game=dict(color=[0.18, 0.40, 0.92], smooth=0.45))
    mat('A65_PropBlur', (0.92, 0.94, 0.96), rough=0.3, alpha=0.35, tex='propblur.png',
        game=dict(color=[1, 1, 1], smooth=0.3, alpha=1.0, transparent=True, tex='propblur.png'))
    mat('A65_Collider', (1.0, 0.0, 1.0), rough=1.0, alpha=0.25)
    return MATS
