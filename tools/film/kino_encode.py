#!/usr/bin/env python3
"""Encode and check the picture sequences of the film mode (Runtime/Game/Kino.cs).

  kino_encode.py sheet  <frames_dir> <out.jpg> [n=6] [cols=3]    contact sheet of n pictures spread over the clip
  kino_encode.py encode <frames_dir> <shots_dir>                 <id>.mp4 (libx264 crf 14, yuv420p, 30 fps, BT.709), <id>.json, READY
  kino_encode.py sheetmp4 <file.mp4> <out.jpg> [n] [cols]        the same for an encoded clip

The ffmpeg binary is the one of the film venv (imageio-ffmpeg); this script runs with that venv's python.
frames_dir holds 00000.png ... and <id>.render.json (written by Kino.cs). S11_nacht_umschalten_tag / _nacht go to
shots_dir/S11_nacht_umschalten/_tag and /_nacht.
"""
import json, os, subprocess, sys, glob, shutil

import imageio_ffmpeg

FF = imageio_ffmpeg.get_ffmpeg_exe()


def run(args):
    r = subprocess.run([FF, "-hide_banner", "-loglevel", "error", "-y"] + args, capture_output=True, text=True)
    if r.returncode != 0:
        raise SystemExit("ffmpeg failed: " + r.stderr[-800:])


def frames(d):
    return sorted(glob.glob(os.path.join(d, "[0-9][0-9][0-9][0-9][0-9].png")))


def sheet(d, out, n=6, cols=3, width=640):
    fs = frames(d)
    if not fs:
        raise SystemExit("no pictures in " + d)
    n = min(n, len(fs))
    pick = [fs[round(i * (len(fs) - 1) / max(1, n - 1))] for i in range(n)]
    lst = os.path.join(os.path.dirname(out) or ".", ".sheet_list.txt")
    # one picture per input, tiled
    args = []
    for p in pick:
        args += ["-i", p]
    rows = (n + cols - 1) // cols
    filt = "".join(f"[{i}:v]scale={width}:-1[s{i}];" for i in range(n))
    filt += "".join(f"[s{i}]" for i in range(n)) + f"xstack=inputs={n}:layout=" + "|".join(
        f"{(i % cols) * width}_{(i // cols) * (width * 9 // 16)}" for i in range(n))
    run(args + ["-filter_complex", filt, "-frames:v", "1", "-q:v", "3", out])


def sheet_mp4(path, out, n=6, cols=3, width=640):
    tmp = out + ".frames"
    os.makedirs(tmp, exist_ok=True)
    run(["-i", path, "-vf", "fps=3", os.path.join(tmp, "%05d.png")])
    sheet(tmp, out, n, cols, width)
    shutil.rmtree(tmp)


def target(shots_dir, cid):
    if cid.startswith("S11_nacht_umschalten_"):
        return os.path.join(shots_dir, "S11_nacht_umschalten", "_" + cid.split("_")[-1]), cid
    return os.path.join(shots_dir, cid), cid


def encode(d, shots_dir):
    cid = os.path.basename(os.path.normpath(d))
    meta_path = os.path.join(d, cid + ".render.json")
    meta = json.load(open(meta_path)) if os.path.exists(meta_path) else {}
    out_dir, name = target(shots_dir, cid)
    os.makedirs(out_dir, exist_ok=True)
    mp4 = os.path.join(out_dir, name + ".mp4")
    fps = meta.get("fps", 30)
    run(["-framerate", str(fps), "-i", os.path.join(d, "%05d.png"),
         "-vf", "scale=in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p",
         "-c:v", "libx264", "-preset", "slow", "-crf", "14", "-pix_fmt", "yuv420p",
         "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-r", str(fps),
         "-movflags", "+faststart", mp4])
    info = {
        "id": cid, "duration_s": meta.get("duration"), "handle_s": meta.get("handle", 0.5), "fps": fps,
        "size": meta.get("size", "1920x1080"), "state": meta.get("state"), "night": meta.get("night"),
        "camera": {"fpv": meta.get("fpv"), "subframes": meta.get("sub"), "supersample": meta.get("supersample"),
                   "note": meta.get("note", "")},
        "frames": meta.get("frames"), "render_seconds": meta.get("render_seconds"),
        "min_height_above_ground_m": meta.get("min_height_above_ground"), "collisions": meta.get("collisions", []),
        "audio": "none",
    }
    json.dump(info, open(os.path.join(out_dir, name + ".json"), "w"), indent=1, ensure_ascii=False)
    open(os.path.join(out_dir, "READY"), "w").write("ok\n")
    print("encoded", mp4)


if __name__ == "__main__":
    a = sys.argv[1:]
    if not a:
        raise SystemExit(__doc__)
    if a[0] == "sheet":
        sheet(a[1], a[2], int(a[3]) if len(a) > 3 else 6, int(a[4]) if len(a) > 4 else 3)
    elif a[0] == "sheetmp4":
        sheet_mp4(a[1], a[2], int(a[3]) if len(a) > 3 else 6, int(a[4]) if len(a) > 4 else 3)
    elif a[0] == "encode":
        encode(a[1], a[2])
    else:
        raise SystemExit(__doc__)
