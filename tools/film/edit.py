"""Montage of the short film FPV KOBLENZ with ffmpeg (filter_complex) + numpy transitions.

Pipeline
 1. EDL (below): shot order, durations, cutaways, transitions (hard, dissolve, whip pan, dark streak, wall).
 2. Transitions are rendered frame-accurately with numpy (directional motion blur) from the clip handles
    and stored as short lossless clips; the rest is cut in a single ffmpeg filter_complex (concat, grade, vignette,
    title overlay, fade-out).
 3. Audio stems (voice with J-cuts, sound effects, atmospheres, music) are assembled with numpy; ffmpeg ducks
    the music under the voice (sidechaincompress), mixes, and normalises with two-pass loudnorm (-14 LUFS, TP <= -1.5).
 4. Output: film/out/FPV_Koblenz.mp4 (+ _preview.mp4 at half resolution).

Usage: python edit.py [--src shots|shots_test] [--preview] [--out NAME] [--no-music-regen]
"""
import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

import numpy as np

import music as music_mod
from common import (AUDIO, FILM, OUT, SHOTS, SHOTS_TEST, SR, WORK, db, fade, ffmpeg_exe, lufs, read_wav, run,
                    write_wav)

FPS = 30
HANDLE = 15  # frames of handle at head and tail of each clip file

# ----------------------------------------------------------------------------------------------------------------
# EDL. Each item: id (label), src (clip id), ss (seconds from nominal clip start; may be negative into the handle),
# d (seconds used), zoom (punch-in for cutaways), tr = transition at the END of the item (kind, frames).
# ----------------------------------------------------------------------------------------------------------------
EDL = [
    dict(id="S01", src="S01_wiese", ss=-0.3, d=6.2, tr=("hard", 0)),
    dict(id="S02", src="S02_gelaende", ss=-0.5, d=3.93, speed=0.89, tr=("dissolve", 8)),
    dict(id="S03", src="S03_rohbau", ss=-0.5, d=3.6, speed=0.95, tr=("dissolve", 8)),
    dict(id="S04", src="S04_fertig", ss=-0.5, d=3.1, tr=("streak", 10)),
    dict(id="S05", src="S05_denkmal_tag", ss=0.0, d=2.5, tr=("hard", 0)),
    dict(id="S06", src="S06_gasse_tag", ss=1.0, d=2.5, tr=("wall", 8)),
    dict(id="S07", src="S07_seilbahn", ss=-0.5, d=4.4, speed=0.91, tr=("hard", 0)),
    dict(id="S08", src="S08_whoop_spielplatz", ss=0.4, d=2.0, tr=("whip", 8)),
    dict(id="S09", src="S09_freestyler_rhein", ss=0.0, d=3.7, tr=("hard", 0)),
    dict(id="C1", src="S08_whoop_spielplatz", ss=2.4, d=1.6, zoom=1.12, tr=("hard", 0)),      # cutaway: whoop
    dict(id="C2", src="S09_freestyler_rhein", ss=3.7, d=0.8, zoom=1.15, tr=("hard", 0)),      # cutaway: Rhein
    dict(id="S10a", src="S10_werkstatt_rates", handle=0, ss=0.0, d=1.7, zoom=1.15, tr=("hard", 0)),
    dict(id="S10b", src="S10_werkstatt_pids", handle=0, ss=0.0, d=1.5, zoom=1.15, tr=("hard", 0)),
    dict(id="C3", src="S09_freestyler_rhein", ss=1.2, d=0.8, zoom=1.3, tr=("hard", 0)),        # cutaway: water
    dict(id="S10c", src="S10_werkstatt_import", handle=0, ss=0.0, d=1.5, zoom=1.15, tr=("hard", 0)),
    dict(id="C4", src="S07_seilbahn", ss=2.6, d=0.8, zoom=1.15, tr=("hard", 0)),              # cutaway: gondola
    dict(id="S11", src="S11_tag", src2="S11_nacht", ss=0.0, d=3.3, tr=("hard", 0)),            # day -> night dissolve
    dict(id="S12", src="S12_nacht_wasser", ss=1.0, d=1.95, tr=("streak", 10)),
    dict(id="S13", src="S13_nacht_gasse", ss=0.0, d=1.5, tr=("dissolve", 10)),
    dict(id="S14", src="S14_finale", ss=0.0, d=3.9, tr=("hard", 0)),
]

# Voice phrases of the first-person text (Claude as narrator). Mode "anchor": speech starts `lead` seconds BEFORE the
# first frame of the item (J-cut; negative = after it). Mode "after": speech starts `gap` seconds after the previous
# phrase ends. Mode "abs": absolute time.
VOICE = [
    ("V1a", "abs", 0.40),
    ("V1b", "after", 0.25),
    ("V2a", "after", 0.35),
    ("V2b", "anchor", ("S03", 0.35)),
    ("V3a", "anchor", ("S05", 0.46)),
    ("V3b", "anchor", ("S06", 0.50)),
    ("V3c", "anchor", ("S07", 0.55)),
    ("V3d", "after", 0.45),
    ("V4a", "anchor", ("S08", 0.40)),
    ("V4b", "anchor", ("S09", 0.45)),
    ("V4c", "after", 0.40),
    ("V5", "anchor", ("S10a", 0.45)),
    ("V6a", "anchor", ("S11", 0.50)),
    ("V6b", "after", 0.40),
    ("V7a", "anchor", ("S13", 0.30)),
    ("V7b", "after", 0.30),
]


def fr(s):
    return int(round(s * FPS))


def clip_path(src_root, cid):
    if cid == "S11_tag":
        return src_root / "S11_nacht_umschalten" / "_tag" / "S11_nacht_umschalten_tag.mp4"
    if cid == "S11_nacht":
        return src_root / "S11_nacht_umschalten" / "_nacht" / "S11_nacht_umschalten_nacht.mp4"
    if cid.startswith("S10_"):
        return src_root / "S10_werkstatt" / (cid + ".mp4")
    return src_root / cid / (cid + ".mp4")


def hd(it):
    """Handle frames at the head of the clip file (screen recordings of the workshop have none)."""
    return it.get("handle", HANDLE)


def probe_frames(path):
    """Number of frames of a clip file (from ffmpeg -i duration at 30 fps)."""
    p = subprocess.run([ffmpeg_exe(), "-hide_banner", "-i", str(path)], capture_output=True, text=True)
    m = re.search(r"Duration: (\d+):(\d+):(\d+\.\d+)", p.stderr)
    if not m:
        raise RuntimeError("cannot probe " + str(path))
    secs = int(m.group(1)) * 3600 + int(m.group(2)) * 60 + float(m.group(3))
    return int(round(secs * FPS))


# ----------------------------------------------------------------------------------------------------------------
# timeline
# ----------------------------------------------------------------------------------------------------------------
def build_timeline(src_root, W, H):
    items = []
    t = 0
    for it in EDL:
        it = dict(it)
        it["frames"] = fr(it["d"])
        it["start"] = t
        t += it["frames"]
        it["path"] = clip_path(src_root, it["src"])
        items.append(it)
    total = t
    # check source availability
    avail = {}
    for it in items:
        if it["src"] not in avail:
            if not it["path"].exists():
                raise SystemExit("missing clip: %s" % it["path"])
            avail[it["src"]] = probe_frames(it["path"])
        nf = avail[it["src"]]
        need_end = hd(it) + fr(it["ss"]) + int(round(it["frames"] * it.get("speed", 1.0))) + (it["tr"][1] // 2)
        if need_end > nf:
            print("WARNING: %s needs %d frames, file has %d (clip shorter than planned; clamping)" % (it["id"], need_end, nf))
    return items, total, avail


# ----------------------------------------------------------------------------------------------------------------
# frame io and transitions (numpy)
# ----------------------------------------------------------------------------------------------------------------
def decode_frames(path, first, n, W, H):
    """n frames from file frame index `first` (clamped at the end by repeating the last frame)."""
    ff = ffmpeg_exe()
    first = max(first, 0)
    vf = "select='gte(n,%d)',scale=%d:%d:in_color_matrix=bt709:out_color_matrix=bt709:flags=bicubic,format=rgb24" % (first, W, H)
    cmd = [ff, "-v", "error", "-i", str(path), "-vf", vf, "-fps_mode", "passthrough", "-frames:v", str(n), "-f", "rawvideo", "-"]
    raw = subprocess.run(cmd, capture_output=True, check=True).stdout
    arr = np.frombuffer(raw, dtype=np.uint8)
    got = len(arr) // (W * H * 3)
    arr = arr[: got * W * H * 3].reshape(got, H, W, 3)
    if got < n:
        pad = np.repeat(arr[-1:], n - got, axis=0) if got else np.zeros((n, H, W, 3), np.uint8)
        arr = np.concatenate([arr, pad]) if got else pad
    return arr


def ease(u):
    u = np.clip(u, 0, 1)
    return u * u * u * (u * (6 * u - 15) + 10)


def ease_speed(u):
    u = np.clip(u, 0, 1)
    return 30 * u * u * (1 - u) ** 2        # derivative of smootherstep, peak 1.875 at u=.5


def hblur(img, r):
    r = int(r)
    if r < 1:
        return img
    x = img.astype(np.float64)
    p = np.pad(x, ((0, 0), (r + 1, r), (0, 0)), mode="edge")
    c = np.cumsum(p, axis=1)
    out = (c[:, 2 * r + 1:] - c[:, : -(2 * r + 1)]) / (2 * r + 1)
    return out[:, : img.shape[1]]


def tr_whip(A, B, direction=1):
    n, H, W, _ = A.shape
    out = np.empty_like(A)
    for k in range(n):
        u = (k + 0.5) / n
        x = int(round(ease(u) * W))
        strip = np.concatenate([A[k], B[k]], axis=1) if direction > 0 else np.concatenate([B[k], A[k]], axis=1)
        if direction < 0:
            x = W - x
        r = int(0.085 * W * ease_speed(u) / 1.875)
        lo, hi = max(0, x - r - 2), min(strip.shape[1], x + W + r + 2)
        crop = strip[:, lo:hi]
        bl = hblur(crop, r) if r >= 1 else crop.astype(np.float64)
        win = bl[:, x - lo: x - lo + W]
        # slight exposure lift at the fastest moment, like a real whip
        win = win * (1 + 0.10 * np.sin(np.pi * u))
        out[k] = np.clip(win, 0, 255).astype(np.uint8)
    return out


def tr_band(A, B, hw, se, color, direction=-1, blur_frac=0.03):
    """Dark band sweeping across the picture; A on the not-yet-passed side, B behind it. direction -1: right to left."""
    n, H, W, _ = A.shape
    xs = (np.arange(W) + 0.5) / W
    out = np.empty_like(A)
    margin = hw + se
    col = np.array(color, dtype=np.float64).reshape(1, 1, 3)
    for k in range(n):
        u = (k + 0.5) / n
        e = ease(u)
        c = (1 + margin) - e * (1 + 2 * margin) if direction < 0 else -margin + e * (1 + 2 * margin)
        passed = (xs < c) if direction > 0 else (xs > c)
        b_mask = passed.astype(np.float64)
        alpha = np.clip(1 - (np.abs(xs - c) - hw) / se, 0, 1)
        alpha = alpha * alpha * (3 - 2 * alpha)
        base = A[k].astype(np.float64) * (1 - b_mask)[None, :, None] + B[k].astype(np.float64) * b_mask[None, :, None]
        res = base * (1 - alpha)[None, :, None] + col * alpha[None, :, None]
        r = int(blur_frac * W * ease_speed(u) / 1.875)
        res = hblur(res, r) if r >= 1 else res
        out[k] = np.clip(res, 0, 255).astype(np.uint8)
    return out


def tr_dissolve(A, B):
    n = A.shape[0]
    out = np.empty_like(A)
    for k in range(n):
        w = ease((k + 0.5) / n)
        out[k] = np.clip(A[k] * (1 - w) + B[k] * w, 0, 255).astype(np.uint8)
    return out


def render_transition(kind, A, B, night=False):
    if kind == "whip":
        return tr_whip(A, B, 1)
    if kind == "streak":
        return tr_band(A, B, hw=0.07, se=0.10, color=(6, 6, 9), direction=-1, blur_frac=0.035)
    if kind == "wall":
        mean = (A[-1].reshape(-1, 3).mean(0) + B[0].reshape(-1, 3).mean(0)) / 2 * 0.30
        return tr_band(A, B, hw=0.90, se=0.12, color=tuple(mean), direction=-1, blur_frac=0.05)
    if kind == "dissolve":
        return tr_dissolve(A, B)
    raise ValueError(kind)


def write_lossless(frames, path, W, H):
    ff = ffmpeg_exe()
    cmd = [ff, "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", "%dx%d" % (W, H), "-r", str(FPS),
           "-i", "-", "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv444p", "-c:v", "ffv1",
           "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", str(path)]
    subprocess.run(cmd, input=frames.tobytes(), check=True)


# ----------------------------------------------------------------------------------------------------------------
# title graphic
# ----------------------------------------------------------------------------------------------------------------
def make_workshop_title(path):
    """Replacement for the panel title of the workshop clips (no brand/product name in the picture)."""
    from PIL import Image, ImageDraw, ImageFont
    font_path = FILM / "assets" / "fonts" / "Montserrat-VF.ttf"
    f = ImageFont.truetype(str(font_path), 24)
    try:
        f.set_variation_by_axes([600])
    except Exception:
        pass
    img = Image.new("RGBA", (540, 34), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.text((16, 2), "Werkstatt \u2013 5-Zoll (eigener Quad)", font=f, fill=(238, 238, 238, 255))
    img.save(path)


def make_title(W, H, path):
    from PIL import Image, ImageDraw, ImageFilter, ImageFont
    font_path = FILM / "assets" / "fonts" / "Montserrat-VF.ttf"
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sz = int(H * 0.145)
    f_big = ImageFont.truetype(str(font_path), sz)
    try:
        f_big.set_variation_by_axes([700])
    except Exception:
        pass
    f_small = ImageFont.truetype(str(font_path), int(H * 0.030))
    try:
        f_small.set_variation_by_axes([500])
    except Exception:
        pass
    text = "FPV KOBLENZ"
    track = sz * 0.10
    widths = [f_big.getlength(ch) for ch in text]
    total = sum(widths) + track * (len(text) - 1)
    x0 = (W - total) / 2
    y0 = H * 0.40
    # soft dark glow behind for legibility
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.rounded_rectangle([x0 - sz * 0.5, y0 - sz * 0.15, x0 + total + sz * 0.5, y0 + sz * 1.55], radius=int(sz * 0.4),
                         fill=(0, 0, 0, 110))
    glow = glow.filter(ImageFilter.GaussianBlur(sz * 0.35))
    img = Image.alpha_composite(img, glow)
    d = ImageDraw.Draw(img)
    x = x0
    for ch, w in zip(text, widths):
        d.text((x, y0), ch, font=f_big, fill=(255, 255, 255, 255))
        x += w + track
    # thin line and subtitle
    sub = "Karten: LVermGeo RLP, OpenStreetMap"
    sw = f_small.getlength(sub)
    ly = y0 + sz * 1.28
    d.rectangle([W / 2 - total * 0.18, ly, W / 2 + total * 0.18, ly + max(2, H * 0.0018)], fill=(255, 255, 255, 200))
    d.text(((W - sw) / 2, ly + H * 0.018), sub, font=f_small, fill=(255, 255, 255, 215))
    img.save(path)


# ----------------------------------------------------------------------------------------------------------------
# audio assembly
# ----------------------------------------------------------------------------------------------------------------
def place(buf, x, t, gain_db=0.0, fin=0.0, fout=0.0):
    if x.ndim == 1:
        x = np.stack([x, x], axis=1)
    x = fade(x * 10 ** (gain_db / 20), fin, fout)
    i0 = int(round(t * SR))
    a = max(0, -i0)
    i0 = max(0, i0)
    m = min(len(x) - a, len(buf) - i0)
    if m > 0:
        buf[i0:i0 + m] += x[a:a + m]


def tile_loop(x, n, offset=0):
    reps = int(np.ceil((n + offset) / len(x))) + 1
    return np.tile(x, (reps, 1))[offset:offset + n]


def build_audio(items, total_s, args, W):
    n = int(round((total_s + 1.0) * SR))
    sfxd = AUDIO / "sfx"
    S = {}

    def sfx(name):
        if name not in S:
            S[name], _ = read_wav(sfxd / (name + ".wav"))
        return S[name]

    t0 = {it["id"]: it["start"] / FPS for it in items}
    tend = {it["id"]: (it["start"] + it["frames"]) / FPS for it in items}
    # ---- voice (J-cuts: voice leads the picture)
    timing = json.loads((AUDIO / "voice_timing.json").read_text())["lines"]
    voice = np.zeros((n, 2))
    vplace = {}
    prev_end = 0.0
    for key, mode, arg in VOICE:
        dur_sp = timing[key]["speech_end"] - timing[key]["speech_start"]
        if mode == "abs":
            t_speech, lead, anchor = arg, None, None
        elif mode == "after":
            t_speech, lead, anchor = prev_end + arg, None, None
        else:
            anchor, lead = arg
            t_speech = t0[anchor] - lead
        w, _ = read_wav(AUDIO / timing[key]["file"])
        place(voice, w, t_speech - timing[key]["speech_start"])
        prev_end = t_speech + dur_sp
        vplace[key] = dict(start=round(t_speech, 3), end=round(prev_end, 3), anchor=anchor, lead_s=lead)
    # check overlaps
    ks = sorted(vplace, key=lambda k: vplace[k]["start"])
    for a, b in zip(ks, ks[1:]):
        if vplace[b]["start"] < vplace[a]["end"] + 0.15:
            print("WARNING: voice %s and %s overlap or are closer than 0.15 s" % (a, b))
    # ---- discrete sound effects at the cuts
    sfxbuf = np.zeros((n, 2))

    def at_cut(prev_id, nxt_id):
        return t0[nxt_id]

    def whoosh_at(name, t_peak, gain, frac=0.6):
        x = sfx(name)
        place(sfxbuf, x, t_peak - frac * len(x) / SR, gain)

    b = lambda i: t0[i]
    whoosh_at("whoosh_short_up", b("S02") + 0.05, -15)
    whoosh_at("whoosh_pass", b("S05"), -9)                      # dark streak S04 -> S05
    whoosh_at("whoosh_short_down", b("S06"), -17)
    whoosh_at("whoosh_short_down", b("S07"), -9)                 # wall S06 -> S07
    place(sfxbuf, sfx("sub_drop"), b("S07") - 0.05, -14)
    whoosh_at("whoosh_short_up", b("S08"), -16)
    place(sfxbuf, sfx("whip_lr"), b("S09") - 0.14, -8)           # whip pan S08 -> S09
    place(sfxbuf, sfx("ui_tick"), b("S10a"), -12)
    for k in ("S10b", "C3", "S10c", "C4"):
        place(sfxbuf, sfx("ui_tick"), b(k), -15)
    whoosh_at("whoosh_long_up", b("S11") + 0.1, -17, 0.8)
    t_switch = b("S11") + 0.5 * (tend["S11"] - b("S11"))
    place(sfxbuf, sfx("riser"), t_switch - 3.0, -15)
    place(sfxbuf, sfx("sub_drop"), t_switch - 0.1, -13)
    whoosh_at("whoosh_short_down", b("S12"), -17)
    place(sfxbuf, sfx("whip_rl"), b("S13") - 0.14, -9)           # dark streak S12 -> S13
    whoosh_at("whoosh_short_up", b("S14") - 0.1, -17)
    t_title = b("S14") + 0.15
    place(sfxbuf, sfx("impact_title"), t_title, -4)
    # ---- atmospheres with fades; L-cuts: beds run past the cut into the next shot
    atmo = np.zeros((n, 2))
    rng = np.random.default_rng(5)

    def bed(name, ta, tb, gain, fin=0.4, fout=0.5):
        x = tile_loop(sfx(name), int((tb - ta) * SR), int(rng.integers(0, 40000)))
        place(atmo, x, ta, gain, fin, fout)

    bed("wind_loop", 0.0, tend["S01"] + 0.7, -25, 1.0, 0.9)            # L-cut: meadow wind into S02
    bed("water_loop", b("S02"), tend["S05"] + 0.5, -27, 0.8, 0.7)
    bed("wind_loop", b("S05"), tend["S07"], -30, 0.8, 0.5)
    bed("cablecar_loop", b("S07") - 0.3, tend["S07"] + 0.8, -22, 0.5, 0.8)  # L-cut into S08
    bed("prop_5inch_loop", b("S05"), tend["S07"], -33, 1.0, 0.6)
    bed("prop_whoop_loop", b("S08"), tend["S08"] + 0.2, -27, 0.3, 0.2)
    bed("prop_5inch_loop", b("S09") - 0.1, tend["C2"], -27, 0.2, 0.3)
    bed("water_loop", b("S09"), tend["C2"] + 0.3, -26, 0.4, 0.4)
    bed("prop_whoop_loop", b("C1"), tend["C1"], -30, 0.1, 0.1)
    bed("prop_5inch_loop", b("S11"), tend["S14"] - 0.5, -31, 1.5, 3.0)
    bed("city_night_loop", t_switch, total_s, -25, 2.0, 3.0)
    bed("water_loop", b("S12") - 0.3, tend["S12"] + 0.5, -23, 0.6, 0.7)
    bed("wind_loop", b("S14"), total_s, -29, 1.0, 2.0)
    # ---- music
    night = b("S11") + 0.3
    mp = WORK / ("music_%.1f_%.1f.wav" % (total_s, night))
    if args.regen_music or not mp.exists():
        x = music_mod.build(total_s, night)
        write_wav(mp, x)
    mus, _ = read_wav(mp)
    musbuf = np.zeros((n, 2))
    place(musbuf, mus, 0.0)
    for name, buf in (("voice", voice), ("sfx", sfxbuf), ("atmo", atmo), ("music", musbuf)):
        write_wav(WORK / (name + "_stem.wav"), buf[: int(total_s * SR)])
    info = dict(voice=vplace, t_switch=round(t_switch, 3), t_title=round(t_title, 3), night_start=round(night, 3))
    return info


def mix_and_master(total_s, preview):
    ff = ffmpeg_exe()
    pre = WORK / "premaster.wav"
    fmt = "aformat=sample_rates=48000:channel_layouts=stereo"
    graph = ("[0:a]%(f)s,volume=%(mv)sdB[m];"
             "[1:a]%(f)s,asplit=3[vsc][vm][vsc2];"
             "[m][vsc]sidechaincompress=threshold=%(th)s:ratio=%(ra)s:attack=%(at)s:release=%(rl)s:makeup=1:knee=2:detection=rms[md];"
             "[2:a]%(f)s[s];"
             "[3:a]%(f)s[a0];[a0][vsc2]sidechaincompress=threshold=0.02:ratio=2.5:attack=80:release=600[a];"
             "[md][vm][s][a]amix=inputs=4:normalize=0:duration=first,alimiter=limit=0.30:attack=5:release=60:level=0[mix]") % dict(DUCK, f=fmt)
    run([ff, "-y", "-v", "error", "-i", WORK / "music_stem.wav", "-i", WORK / "voice_stem.wav", "-i", WORK / "sfx_stem.wav",
         "-i", WORK / "atmo_stem.wav", "-filter_complex", graph, "-map", "[mix]", "-c:a", "pcm_f32le", pre])
    # loudnorm pass 1
    I, TP, LRA = -14.0, -1.5, 11.0
    p = subprocess.run([ff, "-hide_banner", "-i", str(pre), "-af", "loudnorm=I=%s:TP=%s:LRA=%s:print_format=json" % (I, TP, LRA),
                        "-f", "null", "-"], capture_output=True, text=True)
    js = json.loads(p.stderr[p.stderr.rindex("{"):p.stderr.rindex("}") + 1])
    print("loudnorm pass 1:", js)
    af = ("loudnorm=I=%s:TP=%s:LRA=%s:measured_I=%s:measured_TP=%s:measured_LRA=%s:measured_thresh=%s:offset=%s:linear=true"
          % (I, TP, LRA, js["input_i"], js["input_tp"], js["input_lra"], js["input_thresh"], js["target_offset"]))
    master = WORK / "master.wav"
    run([ff, "-y", "-v", "error", "-i", pre, "-af", af + ",aresample=48000", "-c:a", "pcm_s24le", master])
    return master, js


DUCK = dict(mv=-8.5, th=0.04, ra=4.0, at=35, rl=450)


# ----------------------------------------------------------------------------------------------------------------
# video
# ----------------------------------------------------------------------------------------------------------------
def lerp(a, b, g):
    return a + (b - a) * g


DAY = dict(rs=.02, gs=.0, bs=-.03, rm=.03, gm=.005, bm=-.04, rh=.03, gh=.01, bh=-.03, sat=1.06, con=1.04)
NIGHT = dict(rs=-.03, gs=.0, bs=.05, rm=-.03, gm=.0, bm=.06, rh=.025, gh=.0, bh=-.01, sat=1.08, con=1.05)


def grade_filter(g, enable):
    p = {k: lerp(DAY[k], NIGHT[k], g) for k in DAY}
    return ("colorbalance=rs=%.4f:gs=%.4f:bs=%.4f:rm=%.4f:gm=%.4f:bm=%.4f:rh=%.4f:gh=%.4f:bh=%.4f:enable='%s',"
            "eq=saturation=%.4f:contrast=%.4f:enable='%s'" % (p["rs"], p["gs"], p["bs"], p["rm"], p["gm"], p["bm"], p["rh"],
                                                               p["gh"], p["bh"], enable, p["sat"], p["con"], enable))


WORKSHOP_IDS = ('S10a', 'S10b', 'S10c')


def build_video(items, total, avail, args, W, H, info, out_path):
    ff = ffmpeg_exe()
    src_root = Path(args.src_root)
    inputs = []   # (path, is_lossless)
    chains = []
    labels = []
    # reserve transitions
    trans_clips = {}
    for k, it in enumerate(items[:-1]):
        kind, nfr = it["tr"]
        if kind == "hard" or nfr == 0:
            continue
        nxt = items[k + 1]
        half = nfr // 2
        a_first = hd(it) + fr(it["ss"]) + int(round(it["frames"] * it.get("speed", 1.0))) - half
        b_first = hd(nxt) + fr(nxt["ss"]) - half
        A = decode_frames(it["path"], a_first, nfr, W, H)
        B = decode_frames(nxt["path"], b_first, nfr, W, H)
        T = render_transition(kind, A, B)
        tp = WORK / ("trans_%02d_%s.mkv" % (k, kind))
        write_lossless(T, tp, W, H)
        trans_clips[k] = (tp, nfr)
        print("transition %s at %.2f s (%d frames)" % (kind, nxt["start"] / FPS, nfr))
    # segments
    seg_list = []   # (label, path, start_frame, nframes, zoom, id)
    for k, it in enumerate(items):
        head = trans_clips[k - 1][1] // 2 if (k - 1) in trans_clips else 0
        tail = trans_clips[k][1] // 2 if k in trans_clips else 0
        s0 = hd(it) + fr(it["ss"]) + head
        n = it["frames"] - head - tail
        if n > 0:
            p2 = clip_path(Path(args.src_root), it["src2"]) if it.get("src2") else None
            seg_list.append((it["path"], s0, n, it.get("zoom", 1.0), it["id"], False, it.get("speed", 1.0), p2))
        if k in trans_clips:
            tp, nfr = trans_clips[k]
            seg_list.append((tp, 0, nfr, 1.0, "T%d" % k, True, 1.0, None))
    cmd = [ff, "-y", "-v", "error"]
    nin = 0
    common = ("fps=%d,tpad=stop_mode=clone:stop=60,trim=end_frame=%%d,setpts=PTS-STARTPTS,%%sscale=%d:%d:flags=bicubic,"
              "setsar=1,setparams=colorspace=bt709:color_primaries=bt709:color_trc=bt709:range=tv,format=yuv420p") % (FPS, W, H)
    for si, (path, s0, n, z, sid, lossless, spd, p2) in enumerate(seg_list):
        crop = ("crop=iw/%.4f:ih/%.4f," % (z, z)) if z != 1.0 else ""
        nsrc = int(round(n * spd))
        slow = ("setpts=PTS/%.4f,minterpolate=fps=%d:mi_mode=blend," % (spd, FPS)) if spd != 1.0 else ""
        if p2 is None and sid in WORKSHOP_IDS:
            # cover the panel title (contains a product name) with a clean patch + replacement text; the title
            # drifts up/left by the slow zoom of the source clip (measured: -10 px/s in y, -7 px/s in x)
            wt = WORK / "workshop_title.png"
            make_workshop_title(wt)
            cmd += ["-i", str(path), "-loop", "1", "-framerate", str(FPS), "-i", str(wt)]
            chains.append("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS,fps=%d,split=2[rtA%d][rtB%d]"
                          % (nin, s0, s0 + nsrc, FPS, si, si))
            chains.append("[rtB%d]crop=360:34:1030:130,scale=540:34[rtP%d]" % (si, si))
            chains.append("[%d:v]format=rgba[rtT%d]" % (nin + 1, si))
            chains.append("[rtA%d][rtP%d]overlay=x='476-7.06*t':y='139-10*t':eval=frame[rtO%d]" % (si, si, si))
            chains.append("[rtO%d][rtT%d]overlay=x='476-7.06*t':y='139-10*t':eval=frame:shortest=1[rtQ%d]" % (si, si, si))
            chains.append(("[rtQ%d]%s" + common + "[v%d]") % (si, slow, n, crop, si))
            nin += 2
        elif p2 is None:
            cmd += ["-i", str(path)]
            chains.append(("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS,%s" + common + "[v%d]")
                          % (nin, s0, s0 + nsrc, slow, n, crop, si))
            nin += 1
        else:
            # day -> night dissolve of two renderings of the same path, centred in the middle of the item
            D = 30
            O = n // 2 - D // 2
            cmd += ["-i", str(path), "-i", str(p2)]
            chains.append(("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS," + common + "[da%d]")
                          % (nin, s0, s0 + O + D, O + D, "", si))
            chains.append(("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS," + common + "[db%d]")
                          % (nin + 1, s0 + O, s0 + n, n - O, "", si))
            chains.append("[da%d][db%d]xfade=transition=fade:duration=%.4f:offset=%.4f,setpts=PTS-STARTPTS,fps=%d,"
                          "tpad=stop_mode=clone:stop=60,trim=end_frame=%d,setpts=PTS-STARTPTS[v%d]"
                          % (si, si, D / FPS, O / FPS, FPS, n, si))
            nin += 2
        labels.append("[v%d]" % si)
    ncount = len(seg_list)
    # title input
    title_png = WORK / ("title_%d.png" % W)
    make_title(W, H, title_png)
    cmd += ["-loop", "1", "-framerate", str(FPS), "-i", str(title_png)]
    ti = nin
    # grade windows (frames -> seconds)
    tsw = info["t_switch"]
    g_steps = [(0.0, 0.0), (0.5, 0.15), (1.0, 0.35), (1.5, 0.65), (2.0, 0.85), (2.5, 1.0)]
    # windows: day until tsw-0.9, then ramp (0.3 s each) to night
    wins = [(0.0, tsw - 0.9, 0.0)]
    ramp = [0.1, 0.3, 0.5, 0.7, 0.9]
    for j, g in enumerate(ramp):
        wins.append((tsw - 0.9 + j * 0.3, tsw - 0.9 + (j + 1) * 0.3, g))
    wins.append((tsw + 0.6, total / FPS + 1, 1.0))
    gchain = ",".join(grade_filter(g, "between(t,%.3f,%.3f)" % (a, b)) for a, b, g in wins)
    t_title = info["t_title"]
    T_end = total / FPS
    fchain = ("%sconcat=n=%d:v=1:a=0[vc];[vc]%s,curves=all='0/0.012 0.25/0.23 0.5/0.5 0.75/0.785 1/0.99',vignette=angle=PI/4.4:mode=forward[vg];"
              "[%d:v]format=rgba,fade=t=in:st=%.3f:d=0.9:alpha=1,fade=t=out:st=%.3f:d=0.7:alpha=1[tt];"
              "[vg][tt]overlay=x=0:y=0:enable='between(t,%.3f,%.3f)':shortest=1[vo];"
              "[vo]fade=t=out:st=%.3f:d=0.8:color=black,format=yuv420p[vout]"
              % ("".join(labels), ncount, gchain, ti, t_title, T_end - 0.9, t_title, T_end, T_end - 0.8))
    graph = ";".join(chains) + ";" + fchain
    gs = WORK / "video_graph.txt"
    gs.write_text(graph)
    vid = WORK / ("video_silent_%d.mp4" % W)
    preset = ["-preset", "ultrafast", "-crf", "26"] if args.preview else ["-preset", "slow", "-crf", "15"]
    cmd += ["-/filter_complex", str(gs), "-map", "[vout]", "-frames:v", str(total), "-r", str(FPS),
            "-c:v", "libx264", *preset, "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709",
            "-color_trc", "bt709", "-color_range", "tv", str(vid)]
    run(cmd)
    return vid


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default="shots", choices=["shots", "shots_test"])
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--out", default="")
    ap.add_argument("--regen-music", action="store_true")
    args = ap.parse_args()
    args.src_root = str(SHOTS if args.src == "shots" else SHOTS_TEST)
    W, H = (960, 540) if args.preview else (1920, 1080)
    items, total, avail = build_timeline(Path(args.src_root), W, H)
    total_s = total / FPS
    print("timeline: %d frames = %.2f s" % (total, total_s))
    info = build_audio(items, total_s, args, W)
    master, js = mix_and_master(total_s, args.preview)
    vid = build_video(items, total, avail, args, W, H, info, None)
    name = args.out or ("FPV_Koblenz_preview.mp4" if args.preview else "FPV_Koblenz.mp4")
    if args.src == "shots_test" and not args.out:
        name = "TEST_" + name
    final = OUT / name
    run([ffmpeg_exe(), "-y", "-v", "error", "-i", vid, "-i", master, "-map", "0:v", "-map", "1:a", "-c:v", "copy",
         "-c:a", "aac", "-b:a", "256k", "-ar", "48000", "-ac", "2", "-shortest", "-movflags", "+faststart", final])
    edl = dict(total_s=total_s, items=[dict(id=i["id"], src=i["src"], start_s=round(i["start"] / FPS, 3),
                                           dur_s=round(i["frames"] / FPS, 3), tr_after=i["tr"]) for i in items],
               audio=info, loudnorm_pass1=js, output=str(final))
    (OUT / (Path(name).stem + "_edl.json")).write_text(json.dumps(edl, indent=1))
    print("wrote", final)


if __name__ == "__main__":
    main()
