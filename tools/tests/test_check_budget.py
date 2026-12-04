import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def budget(glb, *args):
    return subprocess.run(["node", str(ROOT / "tools/check_budget.mjs"), str(glb), *args],
                          capture_output=True, text=True, cwd=ROOT)


def test_cube_budget(tmp_path):
    glb = tmp_path / "cube.glb"
    subprocess.run([sys.executable, str(ROOT / "tools/tests/make_cube_glb.py"), str(glb)],
                   check=True, capture_output=True)
    ok = budget(glb, "--max-tris", "12", "--max-prims", "1")
    assert ok.returncode == 0, ok.stderr
    assert "tris=12 prims=1" in ok.stdout
    assert budget(glb, "--max-tris", "11", "--max-prims", "1").returncode == 1
    assert budget(glb, "--max-tris", "12", "--max-prims", "1", "--anims", "walk").returncode == 1
