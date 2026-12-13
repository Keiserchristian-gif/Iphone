"""PBR-Materialien ERA 5 O4 MEPS (Principled BSDF, Cycles/EEVEE). Jedes Material traegt in m['unity'] die Werte fuer das
Spielmodell (URP/Lit: Farbe sRGB, Glaette, Metall, Alpha, Texturen); export_game.py schreibt daraus era5meps_model.json.
Verfahren wie tools/drohnen/air65ii/a65mats.py; Werte und Texturen eigen.

Texturen (make_textures.py, alles prozedural/vektoriell): Carbon 16 mm-Kachel (UV: 1 Einheit = 16 mm), Kanten, Akkupad, Gurt,
Klett, TPU-Schichten, Spritzguss-Narbung, Glockenbeschriftung (Zylinderabwicklung), O4-Aufdrucke, Platinen, Akkuetikett.
"""
import os

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = os.path.join(HERE, 'out', 'textures')
MATS = {}

# Fluoreszierendes Gruen der MEPS-Glocke: Produktangabe #B5F000, an die Produktfotos angeglichen (etwas gelblicher, heller)
GREEN_SRGB = (0.69, 0.85, 0.10)


def s2l(c):
    return tuple(((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4) for x in c)


def l2s(c):
    return [round((12.92 * x if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055), 4) for x in c]


def _img(name, noncolor=False):
    p = os.path.join(TEX, name)
    if not os.path.exists(p):
        print('Textur fehlt:', p)
        return None
    im = bpy.data.images.load(p, check_existing=True)
    if noncolor:
        im.colorspace_settings.name = 'Non-Color'
    return im


def _tex(nt, name, uvsock, noncolor=False, interp='Cubic', ext='REPEAT'):
    img = _img(name, noncolor)
    if img is None:
        return None
    t = nt.nodes.new('ShaderNodeTexImage')
    t.image = img
    t.interpolation = interp
    t.extension = ext
    nt.links.new(uvsock, t.inputs['Vector'])
    return t


def mat(name, color, rough=0.5, metal=0.0, alpha=1.0, transmission=0.0, ior=1.45, coat=0.0, coat_rough=0.05, sss=0.0,
        tex=None, tex_n=None, tex_r=None, aniso=0.0, aniso_rot=0.0, spec=0.5, normal_strength=0.6, game=None, uv_scale=1.0):
    """color linear. game: Werte fuer Unity (ueberschreibt die Ableitung)."""
    if name in MATS:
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
    b.inputs['Anisotropic Rotation'].default_value = aniso_rot
    b.inputs['Specular IOR Level'].default_value = spec
    if sss > 0:
        b.inputs['Subsurface Weight'].default_value = sss
        b.inputs['Subsurface Radius'].default_value = (0.9, 1.0, 1.2)
        b.inputs['Subsurface Scale'].default_value = 0.5
    uvs = None
    if tex or tex_n or tex_r:
        tc = nt.nodes.new('ShaderNodeTexCoord')
        mp = nt.nodes.new('ShaderNodeMapping')
        mp.inputs['Scale'].default_value = (uv_scale, uv_scale, 1)
        nt.links.new(tc.outputs['UV'], mp.inputs['Vector'])
        uvs = mp.outputs['Vector']
    if tex:
        t = _tex(nt, tex, uvs)
        if t:
            nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    if tex_r:
        t = _tex(nt, tex_r, uvs, True)
        if t:
            nt.links.new(t.outputs['Color'], b.inputs['Roughness'])
    if tex_n:
        t = _tex(nt, tex_n, uvs, True)
        if t:
            nm = nt.nodes.new('ShaderNodeNormalMap')
            nm.inputs['Strength'].default_value = normal_strength
            nt.links.new(t.outputs['Color'], nm.inputs['Color'])
            nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    if alpha < 1.0:
        m.surface_render_method = 'BLENDED'
    g = dict(color=l2s(color), smooth=round(1.0 - rough, 3), metal=metal, alpha=1.0, tex=tex, tex_n=tex_n, mask=None,
             transparent=False)
    if game:
        g.update(game)
    m['unity'] = repr(g)
    m.diffuse_color = (*color, 1.0)
    MATS[name] = m
    return m


def bell_material():
    """Gruen eloxierte Glocke; die gelaserte Schrift legt blankes Alu frei (grau, metallisch, feiner gebuerstet).
    UV: Zylinderabwicklung der Wand (u = Winkel, v = Hoehe/16 mm ab Glockenkante), ausserhalb der Wand ohne Schrift."""
    name = 'E5_MotorGreen'
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    green = s2l(GREEN_SRGB)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    t = _tex(nt, 'motor_bell_decal.png', tc.outputs['UV'], True, 'Cubic', 'CLIP')
    mix_c = nt.nodes.new('ShaderNodeMix')
    mix_c.data_type = 'RGBA'
    mix_c.inputs['A'].default_value = (*green, 1)
    mix_c.inputs['B'].default_value = (0.24, 0.24, 0.235, 1)
    mr = nt.nodes.new('ShaderNodeMapRange')
    mr.inputs['To Min'].default_value = 0.0
    mr.inputs['To Max'].default_value = 1.0
    mm = nt.nodes.new('ShaderNodeMapRange')
    mm.inputs['To Min'].default_value = 0.30
    mm.inputs['To Max'].default_value = 0.6
    rr = nt.nodes.new('ShaderNodeMapRange')
    rr.inputs['To Min'].default_value = 0.34
    rr.inputs['To Max'].default_value = 0.30
    if t:
        nt.links.new(t.outputs['Color'], mix_c.inputs['Factor'])
        nt.links.new(t.outputs['Color'], mm.inputs['Value'])
        nt.links.new(t.outputs['Color'], rr.inputs['Value'])
        nt.links.new(mix_c.outputs['Result'], b.inputs['Base Color'])
        nt.links.new(mm.outputs['Result'], b.inputs['Metallic'])
        nt.links.new(rr.outputs['Result'], b.inputs['Roughness'])
    else:
        b.inputs['Base Color'].default_value = (*green, 1)
    b.inputs['Metallic'].default_value = 0.30
    b.inputs['Roughness'].default_value = 0.34
    b.inputs['Coat Weight'].default_value = 0.25
    b.inputs['Coat Roughness'].default_value = 0.18
    # feine Spritzguss-/Strahlnarbung als Normale (Weltkoordinaten-Rauschen: keine UV-Naht)
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = 3.0
    nz.inputs['Detail'].default_value = 4.0
    bm = nt.nodes.new('ShaderNodeBump')
    bm.inputs['Strength'].default_value = 0.04
    bm.inputs['Distance'].default_value = 0.02
    nt.links.new(tc.outputs['Object'], nz.inputs['Vector'])
    nt.links.new(nz.outputs['Fac'], bm.inputs['Height'])
    nt.links.new(bm.outputs['Normal'], b.inputs['Normal'])
    m['unity'] = repr(dict(color=[1, 1, 1], smooth=0.66, metal=0.30, alpha=1.0, tex='motor_bell_albedo.png', tex_n=None,
                           mask='motor_bell_mask.png', transparent=False))
    m.diffuse_color = (*green, 1)
    MATS[name] = m
    return m


def label_material():
    """Weisser Aufdruck als Abziehbild: Atlas vtx_labels (Maske) steuert die Deckkraft; Unity: vtx_labels_rgba.png (transparent)."""
    name = 'E5_PrintWhite'
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (0.80, 0.80, 0.81, 1)
    b.inputs['Roughness'].default_value = 0.45
    tc = nt.nodes.new('ShaderNodeTexCoord')
    t = _tex(nt, 'vtx_labels.png', tc.outputs['UV'], True, 'Cubic', 'CLIP')
    if t:
        nt.links.new(t.outputs['Color'], b.inputs['Alpha'])
    m.surface_render_method = 'BLENDED'
    m['unity'] = repr(dict(color=[0.85, 0.85, 0.86], smooth=0.45, metal=0.0, alpha=1.0, tex='vtx_labels_rgba.png', tex_n=None,
                           mask=None, transparent=True))
    m.diffuse_color = (0.8, 0.8, 0.8, 1)
    MATS[name] = m
    return m


def make_materials():
    C16 = 1.0 / 16.0
    # ---- Carbon: Klarlackoberflaeche (Plattenseiten), Schnittkanten (Lagen sichtbar, matt)
    mat('E5_Carbon', (1, 1, 1), rough=0.32, coat=0.55, coat_rough=0.10, tex='carbon_albedo.png', tex_n='carbon_normal.png',
        tex_r='carbon_rough.png', aniso=0.35, normal_strength=0.35,
        game=dict(color=[1, 1, 1], smooth=0.64, tex='carbon_albedo.png', tex_n='carbon_normal.png', mask='carbon_mask.png'))
    mat('E5_CarbonEdge', (1, 1, 1), rough=0.62, tex='carbon_edge_albedo.png', tex_n='carbon_edge_normal.png', normal_strength=0.5,
        game=dict(color=[1, 1, 1], smooth=0.35, tex='carbon_edge_albedo.png', tex_n='carbon_edge_normal.png'))
    # Interlock V2: Carbon mit roten Zwischenlagen (sichtbar an der Kante)
    mat('E5_CarbonRedEdge', s2l((0.45, 0.06, 0.05)), rough=0.55, game=dict(color=[0.45, 0.07, 0.06], smooth=0.4))
    # ---- Motor: gruenes Alu (Glocke mit Schrift, Sockel), Titanwelle, Stahl, Kupfer, Magnete, Statorlack
    bell_material()
    label_material()
    mat('E5_MotorGreenPlain', s2l(GREEN_SRGB), rough=0.34, metal=0.30, coat=0.25, coat_rough=0.18)
    mat('E5_Titanium', s2l((0.64, 0.63, 0.61)), rough=0.24, metal=1.0, aniso=0.6, game=dict(color=[0.66, 0.65, 0.63], smooth=0.74, metal=1.0))
    mat('E5_SteelHard', s2l((0.70, 0.71, 0.73)), rough=0.14, metal=1.0, game=dict(color=[0.72, 0.73, 0.75], smooth=0.82, metal=1.0))
    mat('E5_SteelBrushed', s2l((0.66, 0.67, 0.69)), rough=0.30, metal=1.0, aniso=0.7, game=dict(color=[0.68, 0.69, 0.71], smooth=0.66, metal=1.0))
    mat('E5_BlackOxide', (0.018, 0.018, 0.02), rough=0.34, metal=0.85)
    mat('E5_Copper', (0.80, 0.36, 0.14), rough=0.22, metal=1.0, coat=0.6, coat_rough=0.08,
        game=dict(color=[0.86, 0.52, 0.30], smooth=0.75, metal=1.0, tex_n='copper_normal.png'))
    mat('E5_Magnet', s2l((0.78, 0.79, 0.80)), rough=0.28, metal=1.0, game=dict(color=[0.78, 0.79, 0.80], smooth=0.70, metal=1.0))
    mat('E5_StatorEpoxy', s2l((0.22, 0.52, 0.30)), rough=0.30, coat=0.5, coat_rough=0.1, game=dict(color=[0.24, 0.50, 0.30], smooth=0.65))
    mat('E5_Lamination', s2l((0.60, 0.61, 0.63)), rough=0.35, metal=1.0)
    mat('E5_BearingShield', s2l((0.55, 0.56, 0.58)), rough=0.26, metal=1.0)
    # ---- Kunststoffe
    mat('E5_NylonBlack', (0.020, 0.020, 0.022), rough=0.55, tex_n='grain_normal.png', normal_strength=0.25,
        game=dict(color=[0.07, 0.07, 0.075], smooth=0.38))
    mat('E5_TPUBlack', (0.018, 0.018, 0.02), rough=0.72, sss=0.05, tex_n='tpu_normal.png', normal_strength=0.4,
        game=dict(color=[0.06, 0.06, 0.065], smooth=0.22))
    mat('E5_RubberBlack', (0.018, 0.018, 0.02), rough=0.80, game=dict(color=[0.05, 0.05, 0.055], smooth=0.15))
    mat('E5_PadBlack', (1, 1, 1), rough=0.70, tex='pad_albedo.png', tex_n='pad_normal.png', normal_strength=0.8,
        game=dict(color=[1, 1, 1], smooth=0.25, tex='pad_albedo.png', tex_n='pad_normal.png'))
    # ---- Propeller: rauchschwarz transparent (SZ5145-Optik); Unity: Transparent
    mat('E5_PropSmoke', (0.018, 0.018, 0.02), rough=0.16, alpha=0.84, ior=1.49, spec=0.42,
        game=dict(color=[0.10, 0.10, 0.11], smooth=0.82, alpha=0.62, transparent=True))
    mat('E5_PropBlur', (1, 1, 1), rough=0.3, alpha=0.5, tex='prop_blur_1.png',
        game=dict(color=[1, 1, 1], smooth=0.3, alpha=1.0, transparent=True, tex='prop_blur_1.png'))
    # ---- Elektronik / Kabel
    mat('E5_PCB_FC', (1, 1, 1), rough=0.30, coat=0.3, tex='pcb_fc_albedo.png', game=dict(color=[1, 1, 1], smooth=0.62, tex='pcb_fc_albedo.png'))
    mat('E5_PCB_ESC', (1, 1, 1), rough=0.30, coat=0.3, tex='pcb_esc_albedo.png', game=dict(color=[1, 1, 1], smooth=0.62, tex='pcb_esc_albedo.png'))
    mat('E5_PCBEdge', s2l((0.20, 0.20, 0.12)), rough=0.5)
    mat('E5_Chip', (0.016, 0.016, 0.018), rough=0.38)
    mat('E5_Mosfet', (0.02, 0.02, 0.022), rough=0.45)
    mat('E5_Gold', s2l((0.90, 0.72, 0.38)), rough=0.20, metal=1.0)
    mat('E5_Solder', s2l((0.78, 0.79, 0.80)), rough=0.16, metal=1.0)
    mat('E5_CapCeramic', s2l((0.55, 0.45, 0.32)), rough=0.5)
    mat('E5_CapElko', (0.01, 0.01, 0.012), rough=0.4, coat=0.5)
    mat('E5_SiliconeBlack', (0.016, 0.016, 0.018), rough=0.42, coat=0.2, game=dict(color=[0.055, 0.055, 0.06], smooth=0.50))
    mat('E5_SiliconeRed', s2l((0.62, 0.04, 0.04)), rough=0.40, coat=0.2)
    mat('E5_Heatshrink', (0.02, 0.02, 0.022), rough=0.50)
    mat('E5_HeatshrinkClear', (0.6, 0.6, 0.62), rough=0.15, transmission=0.8, game=dict(color=[0.4, 0.4, 0.42], smooth=0.8, alpha=0.5, transparent=True))
    mat('E5_XT60', s2l((0.88, 0.68, 0.10)), rough=0.42, sss=0.1, game=dict(color=[0.90, 0.72, 0.15], smooth=0.5))
    mat('E5_ConnectorWhite', s2l((0.88, 0.87, 0.84)), rough=0.45)
    mat('E5_Brass', s2l((0.86, 0.70, 0.36)), rough=0.22, metal=1.0)
    # ---- DJI O4: Gehaeuse (Air Unit Metall schwarz, Kamera Kunststoff), Glas, Aufdrucke
    mat('E5_VTXMetal', s2l((0.035, 0.035, 0.038)), rough=0.38, metal=0.7, game=dict(color=[0.09, 0.09, 0.095], smooth=0.55, metal=0.6))
    mat('E5_CamPlastic', s2l((0.06, 0.06, 0.065)), rough=0.45, game=dict(color=[0.12, 0.12, 0.13], smooth=0.45))
    mat('E5_PrintGrey', s2l((0.85, 0.85, 0.86)), rough=0.5, game=dict(color=[0.85, 0.85, 0.86], smooth=0.4))
    mat('E5_Glass', (0.9, 0.92, 1.0), rough=0.01, transmission=1.0, ior=1.52, coat=1.0, game=dict(color=[0.03, 0.035, 0.06], smooth=0.97))
    mat('E5_LensCoat', (0.02, 0.022, 0.05), rough=0.04, metal=0.2, coat=1.0, game=dict(color=[0.04, 0.05, 0.11], smooth=0.95))
    mat('E5_LensBarrel', (0.015, 0.015, 0.017), rough=0.40)
    # ---- Akku und Gurte
    mat('E5_BatteryWrap', (1, 1, 1), rough=0.30, coat=0.5, coat_rough=0.12, tex='battery_wrap.png',
        game=dict(color=[1, 1, 1], smooth=0.60, tex='battery_wrap.png'))
    mat('E5_Strap', (1, 1, 1), rough=0.75, tex='strap_albedo.png', tex_n='strap_normal.png', normal_strength=0.7,
        game=dict(color=[1, 1, 1], smooth=0.2, tex='strap_albedo.png', tex_n='strap_normal.png'))
    mat('E5_StrapRubber', (0.02, 0.02, 0.022), rough=0.65)
    mat('E5_Velcro', (0.03, 0.03, 0.033), rough=0.9, tex_n='velcro_normal.png', normal_strength=0.9)
    mat('E5_Buckle', s2l((0.68, 0.69, 0.71)), rough=0.22, metal=1.0)
    mat('E5_Alu7075Black', (0.025, 0.025, 0.028), rough=0.45, metal=0.8, game=dict(color=[0.07, 0.07, 0.075], smooth=0.45, metal=0.7))
    mat('E5_ScrewBlack', (0.02, 0.02, 0.022), rough=0.28, metal=0.9, game=dict(color=[0.06, 0.06, 0.065], smooth=0.65, metal=0.9))
    mat('E5_ScrewSteel', s2l((0.70, 0.71, 0.72)), rough=0.20, metal=1.0)
    mat('E5_Collider', (1.0, 0.0, 1.0), rough=1.0, alpha=0.25)
    mat('E5_Crack', (0.03, 0.03, 0.035), rough=0.3)
    return MATS
