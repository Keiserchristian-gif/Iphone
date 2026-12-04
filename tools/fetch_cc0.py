#!/usr/bin/env python3
"""Fetch CC0 building blocks into assets-src/ (git-ignored) and write ASSET_CREDITS.md.

Sources: Poly Haven (rock models + HDRI), ambientCG (1K-JPG materials), MPFB (MakeHuman).
Only CC0 entries may be credited; anything else raises ValueError.
Usage: .venv/bin/python tools/fetch_cc0.py
"""
from __future__ import annotations

import hashlib
import io
import json
import sys
import urllib.parse
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "assets-src"
UA = "echo-der-tiefe-asset-fetcher/1.0"
PH_API = "https://api.polyhaven.com"
ACG_API = "https://ambientcg.com/api/v2/full_json"


def credits_markdown(entries: list[dict]) -> str:
    """Render a credits table, one row per entry; non-CC0 entries raise ValueError."""
    rows = ["| Name | Source | URL | License |", "|---|---|---|---|"]
    for e in entries:
        if e.get("license") != "CC0":
            raise ValueError(f"non-CC0 asset not allowed: {e.get('name')} ({e.get('license')})")
        rows.append(f"| {e['name']} | {e['source']} | {e['url']} | CC0 |")
    return "\n".join(rows) + "\n"


def http_get(url: str) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=120) as r:
        return r.read()


def get_json(url: str):
    return json.loads(http_get(url))


def save(url: str, dest: Path, md5: str | None = None, sha256: str | None = None) -> None:
    """Download url to dest (skipped if it exists), verifying a checksum when given."""
    if dest.exists():
        return
    data = http_get(url)
    if md5 and hashlib.md5(data).hexdigest() != md5:
        raise IOError(f"md5 mismatch for {url}")
    if sha256 and hashlib.sha256(data).hexdigest() != sha256:
        raise IOError(f"sha256 mismatch for {url}")
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_bytes(data)


def fetch_polyhaven_model(asset_id: str, lic: str) -> dict:
    """glTF 1k with its textures and .bin into assets-src/polyhaven/<id>/."""
    files = get_json(f"{PH_API}/files/{asset_id}")["gltf"]["1k"]["gltf"]
    out = ASSETS / "polyhaven" / asset_id
    save(files["url"], out / Path(urllib.parse.urlparse(files["url"]).path).name, files.get("md5"))
    for rel, inc in files.get("include", {}).items():
        save(inc["url"], out / rel, inc.get("md5"))
    return {"name": asset_id, "source": "Poly Haven",
            "url": f"https://polyhaven.com/a/{asset_id}", "license": lic}


def fetch_polyhaven_hdri(asset_id: str, lic: str) -> dict:
    f = get_json(f"{PH_API}/files/{asset_id}")["hdri"]["1k"]["hdr"]
    save(f["url"], ASSETS / "polyhaven" / asset_id / f"{asset_id}_1k.hdr", f.get("md5"))
    return {"name": asset_id, "source": "Poly Haven",
            "url": f"https://polyhaven.com/a/{asset_id}", "license": lic}


def safe_extract(data: bytes, out: Path) -> None:
    out.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        for n in z.namelist():
            if not (out / n).resolve().is_relative_to(out.resolve()):
                raise IOError(f"unsafe path in zip: {n}")
        z.extractall(out)


def fetch_ambientcg(asset_id: str, lic: str) -> dict:
    """1K-JPG zip into assets-src/ambientcg/<id>/ (skipped if already present)."""
    out = ASSETS / "ambientcg" / asset_id
    if not out.exists():
        q = urllib.parse.urlencode({"id": asset_id, "include": "downloadData"})
        asset = get_json(f"{ACG_API}?{q}")["foundAssets"][0]
        dls = asset["downloadFolders"]["default"]["downloadFiletypeCategories"]["zip"]["downloads"]
        url = next(d["fullDownloadPath"] for d in dls if d["attribute"] == "1K-JPG")
        safe_extract(http_get(url), out)
    return {"name": asset_id, "source": "ambientCG",
            "url": f"https://ambientcg.com/view?id={asset_id}", "license": lic}


def fetch_mpfb(cfg: dict, lic: str) -> tuple[dict, dict]:
    """MPFB add-on from extensions.blender.org (license read from its index entry).

    Returns (output_entry, tool_entry): the CC0 MakeHuman system assets/base mesh output,
    and the GPL add-on itself, which is a tool only and is never redistributed.
    """
    ext = next(e for e in get_json(cfg["index_url"])["data"] if e["id"] == cfg["extension_id"])
    out = ASSETS / "mpfb"
    if not out.exists():
        data = http_get(ext["archive_url"])
        if "sha256:" + hashlib.sha256(data).hexdigest() != ext["archive_hash"]:
            raise IOError("sha256 mismatch for MPFB archive")
        safe_extract(data, out)
    tool_license = ", ".join(l.removeprefix("SPDX:") for l in ext["license"])
    output = {"name": "MakeHuman system assets / MPFB-generated base mesh output",
              "source": "MakeHuman Community", "url": cfg["page"], "license": lic}
    tool = {"name": f"MPFB {ext['version']} add-on", "source": "MakeHuman Community",
            "url": cfg["page"], "license": tool_license}
    return output, tool


def tools_markdown(tools: list[dict]) -> str:
    """List of tools used but not redistributed (any license), kept out of the CC0 table."""
    return "".join(f"- {t['name']} ({t['url']}): {t['license']}, tool only, not redistributed\n"
                   for t in tools)


def main() -> int:
    manifest = json.loads((Path(__file__).parent / "cc0_manifest.json").read_text())
    lic = manifest["source_licenses"]
    entries: list[dict] = []
    tools: list[dict] = []
    jobs = ([(fetch_polyhaven_model, i, lic["Poly Haven"]) for i in manifest["polyhaven_models"]]
            + [(fetch_polyhaven_hdri, i, lic["Poly Haven"]) for i in manifest["polyhaven_hdris"]]
            + [(fetch_ambientcg, a["id"], lic["ambientCG"]) for a in manifest["ambientcg"]])
    for fn, arg, lic_ in jobs:
        print(f"{fn.__name__}: {arg}")
        entries.append(fn(arg, lic_))
    try:
        print("fetch_mpfb")
        output, tool = fetch_mpfb(manifest["mpfb"], lic["MakeHuman Community"])
        entries.append(output)
        tools.append(tool)
    except Exception as exc:  # brief: no abort when MPFB is unavailable
        print(f"mpfb: unavailable ({exc})")
    text = ("# Asset credits\n\nThird-party files below are CC0 and downloaded to `assets-src/` "
            "(not committed); only own derived output is committed.\n\n"
            + credits_markdown(entries))
    if tools:
        text += "\n## Tools (not redistributed, not part of the CC0 table)\n\n" + tools_markdown(tools)
    (ROOT / "ASSET_CREDITS.md").write_text(text)
    print(f"wrote ASSET_CREDITS.md ({len(entries)} CC0 entries, {len(tools)} tools)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
