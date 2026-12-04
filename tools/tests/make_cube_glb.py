"""Writes a 1-cube GLB via common.export_glb. Usage: .venv/bin/python make_cube_glb.py <out.glb>"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "blender"))
import bpy  # noqa: E402
import common  # noqa: E402

common.reset_scene()
bpy.ops.mesh.primitive_cube_add()
common.export_glb(sys.argv[1], [bpy.context.active_object])
