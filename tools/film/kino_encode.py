#!/usr/bin/env python3
"""Encode and check the picture sequences of the film mode (Runtime/Game/Kino.cs).

  kino_encode.py sheet  <frames_dir> <out.jpg> [n=6] [cols=3]    contact sheet of n pictures spread over the clip
  kino_encode.py encode <frames_dir> <shots_dir>                 <id>.mp4 (libx264 crf 14, yuv420p, 30 fps, BT.709), <id>.json, READY
  kino_encode.py sheetmp4 <file.mp4> <out.jpg> [n] [cols]        the same for an encoded clip
  kino_encode.py s10 <shots_dir>                                 S10_werkstatt: stills in shots_dir/S10_werkstatt (from Kino's
                                                                 werkstatt_*.png / osd_*.png) -> one 4 s zoom clip per page and
                                                                 S10_werkstatt.mp4 (4 s, four pages one after the other), json, READY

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
    # tile height from the pictures' own shape (16:9 landscape or 9:16 portrait): read from the PNG header
    with open(pick[0], "rb") as fh:
        hd = fh.read(24)
    pw, ph = int.from_bytes(hd[16:20], "big"), int.from_bytes(hd[20:24], "big")
    th = width * ph // pw if pw else width * 9 // 16
    filt = "".join(f"[{i}:v]scale={width}:-1[s{i}];" for i in range(n))
    filt += "".join(f"[s{i}]" for i in range(n)) + f"xstack=inputs={n}:layout=" + "|".join(
        f"{(i % cols) * width}_{(i // cols) * th}" for i in range(n))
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
    chk_path = os.path.join(d, cid + ".check.json")
    if os.path.exists(chk_path):
        info["pfadcheck"] = json.load(open(chk_path))      # the path check (Kino.cs / KinoCheck.cs): envelope, smallest distance, hits
    json.dump(info, open(os.path.join(out_dir, name + ".json"), "w"), indent=1, ensure_ascii=False)
    open(os.path.join(out_dir, "READY"), "w").write("ok\n")
    print("encoded", mp4)


S10_MAIN = ["werkstatt_rates", "werkstatt_import", "osd_echte_drohne", "werkstatt_pids"]   # one second each in the main clip


def zoom_clip(png, mp4, secs, fps=30, z1=1.10, rev=False):
    n = int(round(secs * fps))
    step = (z1 - 1.0) / max(1, n - 1)
    z = f"{z1}-{step:.6f}*on" if rev else f"1+{step:.6f}*on"
    # upscale first so that the zoom does not jitter by whole pixels
    run(["-loop", "1", "-framerate", str(fps), "-i", png, "-t", str(secs + 1),
         "-vf", f"scale=3840:2160:flags=lanczos,zoompan=z='{z}':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d=1:s=1920x1080:fps={fps},"
                f"trim=end_frame={n},format=yuv420p",
         "-c:v", "libx264", "-preset", "slow", "-crf", "14", "-pix_fmt", "yuv420p", "-colorspace", "bt709",
         "-color_primaries", "bt709", "-color_trc", "bt709", "-r", str(fps), "-movflags", "+faststart", mp4])


def s10(shots_dir):
    d = os.path.join(shots_dir, "S10_werkstatt")
    pngs = sorted(glob.glob(os.path.join(d, "werkstatt_*.png")) + glob.glob(os.path.join(d, "osd_*.png")))
    if len(pngs) < 4:
        raise SystemExit("fewer than 4 stills in " + d)
    clips = []
    for p in pngs:
        name = os.path.splitext(os.path.basename(p))[0]
        zoom_clip(p, os.path.join(d, "S10_" + name + ".mp4"), 4.0)
        clips.append(name)
    parts = []
    for i, name in enumerate(S10_MAIN):
        part = os.path.join(d, f".part{i}.mp4")
        zoom_clip(os.path.join(d, name + ".png"), part, 1.0, z1=1.04, rev=bool(i % 2))
        parts.append(part)
    lst = os.path.join(d, ".parts.txt")
    open(lst, "w").write("".join(f"file '{os.path.basename(p)}'\n" for p in parts))
    run(["-f", "concat", "-safe", "0", "-i", lst, "-c:v", "libx264", "-preset", "slow", "-crf", "14", "-pix_fmt", "yuv420p",
         "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-r", "30", "-movflags", "+faststart",
         os.path.join(d, "S10_werkstatt.mp4")])
    for p in parts + [lst]:
        os.remove(p)
    info = {"id": "S10_werkstatt", "duration_s": 4.0, "handle_s": 0.0, "fps": 30, "size": "1920x1080",
            "camera": {"note": "Bildschirmaufnahmen der Werkstatt (Kino, -kino S10 bei Fenster 1920x1080), langsamer Zoom; "
                               "Hauptclip = " + ", ".join(S10_MAIN) + " je 1 s; je Seite zusaetzlich S10_<seite>.mp4 mit 4 s"},
            "stills": [os.path.basename(p) for p in pngs], "zoom_clips": ["S10_" + c + ".mp4" for c in clips],
            "state": "fertig", "night": False, "audio": "none"}
    json.dump(info, open(os.path.join(d, "S10_werkstatt.json"), "w"), indent=1, ensure_ascii=False)
    open(os.path.join(d, "READY"), "w").write("ok\n")
    print("S10 done", d)


if __name__ == "__main__":
    a = sys.argv[1:]
    if not a:
        raise SystemExit(__doc__)
    if a[0] == "sheet":
        sheet(a[1], a[2], int(a[3]) if len(a) > 3 else 6, int(a[4]) if len(a) > 4 else 3)
    elif a[0] == "sheetmp4":
        sheet_mp4(a[1], a[2], int(a[3]) if len(a) > 3 else 6, int(a[4]) if len(a) > 4 else 3)
    elif a[0] == "s10":
        s10(a[1])
    elif a[0] == "encode":
        encode(a[1], a[2])
    else:
        raise SystemExit(__doc__)
