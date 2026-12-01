import json
import subprocess
import sys
from pathlib import Path

import pytest
import trimesh

from scan2cad import __version__


def run_cli(job, tmp_path):
    p = tmp_path / "job.json"
    p.write_text(json.dumps(job))
    r = subprocess.run(
        [sys.executable, "-m", "scan2cad.cli", "convert", str(p)],
        capture_output=True,
        text=True,
    )
    return json.loads(r.stdout), r.returncode


def test_full_job_with_umlaut_paths(box_m, tmp_path):
    out = tmp_path / "Gescannte Teile" / "Halterung ä"
    job = {"input": str(box_m), "outputs": [
        {"format": "step-mesh", "path": str(out / "teil.step")},
        {"format": "stl", "path": str(out / "teil.stl")},
        {"format": "obj", "path": str(out / "teil.obj")}]}
    res, code = run_cli(job, tmp_path)
    assert code == 0 and res["ok"]
    assert res["engine_version"] == __version__
    assert res["stats"]["bbox_mm"] == pytest.approx([100, 100, 100], abs=1e-3)
    assert res["stats"]["watertight"] is True
    assert res["warnings"] == []
    for o in job["outputs"]:
        assert Path(o["path"]).stat().st_size > 0
    assert res["outputs"] == job["outputs"]


def test_open_mesh_warns(tmp_path):
    p = tmp_path / "halb.obj"
    trimesh.creation.icosphere(3, 0.05).slice_plane([0, 0, 0], [0, 0, 1]).export(p)
    res, code = run_cli({"input": str(p), "outputs": [
        {"format": "step-mesh", "path": str(tmp_path / "h.step")}]}, tmp_path)
    assert code == 0 and res["stats"]["watertight"] is False
    assert any("nicht geschlossen" in w for w in res["warnings"])


def test_missing_input_is_json_error(tmp_path):
    res, code = run_cli({"input": str(tmp_path / "fehlt.obj"), "outputs": []}, tmp_path)
    assert code == 1 and res["ok"] is False
    assert res["error"]["code"] == "file_not_found"


def test_broken_job_file(tmp_path):
    p = tmp_path / "job.json"
    p.write_text("{kaputt")
    r = subprocess.run([sys.executable, "-m", "scan2cad.cli", "convert", str(p)],
                       capture_output=True, text=True)
    assert r.returncode == 1 and json.loads(r.stdout)["error"]["code"] == "invalid_job"


def test_unknown_format(box_m, tmp_path):
    res, code = run_cli({"input": str(box_m), "outputs": [
        {"format": "iges", "path": str(tmp_path / "x.igs")}]}, tmp_path)
    assert code == 1 and res["error"]["code"] == "invalid_option"


def test_unreadable_job_file(tmp_path):
    r = subprocess.run([sys.executable, "-m", "scan2cad.cli", "convert",
                        str(tmp_path / "nichtda.json")], capture_output=True, text=True)
    assert r.returncode == 1 and json.loads(r.stdout)["error"]["code"] == "invalid_job"


@pytest.mark.parametrize("job", [
    [],
    {"outputs": []},
    {"input": "x.obj", "outputs": "stl"},
    {"input": "x.obj", "outputs": [{"format": "stl"}]},
])
def test_invalid_job_structure(job, tmp_path):
    res, code = run_cli(job, tmp_path)
    assert code == 1 and res["error"]["code"] == "invalid_job"


def test_invalid_max_triangles(box_m, tmp_path):
    res, code = run_cli({"input": str(box_m), "max_triangles": 2, "outputs": []}, tmp_path)
    assert code == 1 and res["error"]["code"] == "invalid_option"


def test_input_unit_is_applied(box_m, tmp_path):
    res, code = run_cli({"input": str(box_m), "input_unit": "mm", "outputs": []}, tmp_path)
    assert code == 0
    assert res["stats"]["bbox_mm"] == pytest.approx([0.1, 0.1, 0.1], abs=1e-6)


def test_version():
    r = subprocess.run([sys.executable, "-m", "scan2cad.cli", "--version"],
                       capture_output=True, text=True)
    assert r.returncode == 0 and __version__ in r.stdout


def test_unexpected_exception_is_internal_error(box_m, monkeypatch, capsys):
    from scan2cad import cli, pipeline

    def boom(*a, **k):
        raise RuntimeError("kaputt")

    monkeypatch.setattr(pipeline, "clean_mesh", boom)
    job = box_m.parent / "job.json"
    job.write_text(json.dumps({"input": str(box_m), "outputs": []}))
    code = cli.main(["convert", str(job)])
    cap = capsys.readouterr()
    assert code == 1
    assert json.loads(cap.out)["error"]["code"] == "internal_error"
    assert "Traceback" in cap.err and "Traceback" not in cap.out


def test_degenerate_only_mesh_is_empty_mesh_error(tmp_path):
    src = tmp_path / "strich.obj"
    src.write_text("v 0 0 0\nv 1 0 0\nv 2 0 0\nf 1 2 3\n")  # kollineares Dreieck
    out = tmp_path / "aus" / "teil.stl"
    res, code = run_cli({"input": str(src), "outputs": [
        {"format": "stl", "path": str(out)}]}, tmp_path)
    assert code == 1 and res["error"]["code"] == "empty_mesh"
    assert not out.exists()


def test_stdout_is_ascii_json(box_m, tmp_path):
    job = tmp_path / "job.json"
    job.write_text(json.dumps({"input": str(box_m), "outputs": [
        {"format": "stl", "path": str(tmp_path / "Grüße" / "teil.stl")}]}))
    r = subprocess.run([sys.executable, "-m", "scan2cad.cli", "convert", str(job)],
                       capture_output=True, text=True)
    assert r.returncode == 0
    assert r.stdout.isascii() and "\\u00fc" in r.stdout
    assert json.loads(r.stdout)["outputs"][0]["path"].endswith("Grüße/teil.stl")
