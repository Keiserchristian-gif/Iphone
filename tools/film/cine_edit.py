"""Edit of the cinematic film FPV_Koblenz_Cinematic (no voice-over): ffmpeg filter_complex + numpy transitions/ramps.

Beat grid: 120 bpm, beat = 15 frames, bar = 60 frames; every cut lies on a beat (see docs/film/STORYBOARD_CINE.md).
Clips: film/shots_cine/<id>/<id>.mp4 (30 fps, 0.5 s handles unless the json says otherwise).
Outputs: film/out/FPV_Koblenz_Cinematic.mp4 (1920x1080, H.264 High ~18 Mbit/s, AAC 48 kHz), *_preview.mp4 (960x540),
         *_edl.json, contact sheets (--qa).

Usage:
  python cine_edit.py --src shots_cine_test --make-test      placeholder clips for the roles in CLIPMAP
  python cine_edit.py --src shots_cine [--preview] [--regen-music]
  python cine_edit.py --src shots_cine --qa                  loudness / true peak / silence / contact sheets
"""
import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

import numpy as np

import cine_music
import edit as E
from common import AUDIO, FILM, OUT, SR, WORK, db, fade, ffmpeg_exe, lufs, read_wav, run, write_wav

FPS = 30
BEAT = 15                       # frames per beat at 120 bpm
HANDLE = 15

# ----------------------------------------------------------------------------------------------------------------
# role -> clip id on disk (film/shots_cine/<id>/<id>.mp4). Edit this table when the shot list is final.
# ----------------------------------------------------------------------------------------------------------------
CLIPMAP = dict(
    eck_tag="A1_eck_luft_tag", altstadt_tag="A2_altstadt_luft_tag", gondel="G1_gondel_tag", festung="F1_festung_tag",
    e1="E1_whoop_fpv", e2="E2_whoop_powerloop_fest", e3="E3_whoop_splits_fest", e4="E4_whoop_durchflug_fest",
    e5="E5_powerloop_fpv_kurz", e6="E6_whoop_fpv_zeitlupe",
    nacht_a="N1_altstadt_nacht", nacht_b="N2_gasse_nacht", finale_tag="T1_eck_tag", finale_nacht="T1_eck_nacht",
)
# Whoop line (one flight, 21.2 s, flight time ft): E1 FPV ft 0-21.2 (clip time = ft), E2 fixed camera ft 7.2-10.6, E3 fixed ft 11.9-14.7,
# E4 fixed ft 15.0-17.5, E5 FPV ft 7.45-10.45, E6 FPV of the whole line at 0.5x (clip time = 2 ft, 1 s handles).
# Events in E1 (ft): spring rider 0, slide tunnel 2.5, yaw snap 5.7, power loop 7.7-10.0, split-S 12.5-13.7, swing pass 15.6-16.5.
# Cuts keep the flight time monotonic (clip time = ft - tofs) so the angle changes read as one multi-camera take.

# speed ramp of the slow-motion item: native 0.5x clip (E6) played 1.0x -> 2.0x, i.e. flight speed 0.5x -> 1.0x
SLOWMO = [(0.0, 1.0), (0.45, 1.0), (1.0, 2.0)]
# Each item: id, src role, ss (s from nominal clip start, may be negative into the handle), beats, tr = transition at the
# END of the item (kind, frames; even), optional ramp (speed keypoints), zoom, src2 (+xf = (frame offset, frames)).
# kinds: hard | dissolve | whip | streak | wall | mast
EDL = [
    dict(id="A1", src="eck_tag", ss=0.0, beats=12, tr=("hard", 0), note="cold open: Deutsches Eck from the air"),
    dict(id="A2", src="altstadt_tag", ss=0.0, beats=8, tr=("wall", 8), note="old town aerial"),
    dict(id="G1", src="gondel", ss=0.0, beats=8, tr=("mast", 6), note="gondola"),
    dict(id="F1", src="festung", ss=0.0, beats=8, tr=("whip", 8), note="fortress, riser"),
    dict(id="W1", src="e1", ss=0.0, beats=6, tr=("hard", 0), prop=("fpv", [(0, 1.0), (1, 1.2)])),       # ft 0.0-3.0 spring rider, tunnel
    dict(id="W2", src="e1", ss=4.7, beats=4, tr=("hard", 0), prop=("fpv", [(0, 1.2), (1, 1.35)])),      # ft 4.7-6.7 yaw snap
    dict(id="W3", src="e2", ss=0.2, beats=2, tr=("hard", 0), prop=("chase",)),                          # ft 7.4-8.4 power loop, fixed camera
    dict(id="W4", src="e5", ss=0.95, beats=4, tr=("wall", 6), prop=("fpv", [(0, 1.35), (1, 1.5)])),     # ft 8.4-10.4 loop apex, FPV
    dict(id="W5", src="e3", ss=0.4, beats=4, tr=("hard", 0), prop=("chase",)),                          # ft 12.3-14.3 split-S, fixed camera
    dict(id="W6", src="e6", ss=30.6, beats=4, tr=("hard", 0), ramp=SLOWMO, prop=("slow",)),             # swing pass in slow motion, ramps to real speed
    dict(id="W7", src="e4", ss=0.5, beats=3, tr=("hard", 0), prop=("chase",)),                          # ft 15.5-17.0 swing pass at real speed
    dict(id="W8", src="e1", ss=17.0, beats=4, tr=("hard", 0), prop=("fpv", [(0, 1.3), (1, 1.5)])),      # ft 17.0-19.0
    dict(id="W9", src="e1", ss=19.0, beats=5, tr=("streak", 10), prop=("fpv", [(0, 1.4), (1, 1.1)])),   # ft 19.0-21.5 glide out
    dict(id="N1", src="nacht_a", ss=0.0, beats=10, tr=("dissolve", 14), note="old town by night, calm"),
    dict(id="N2", src="nacht_b", ss=0.0, beats=10, tr=("dissolve", 20)),
    dict(id="T1", src="finale_tag", ss=0.0, beats=20, tr=("hard", 0), src2="finale_nacht", xf=(48, 30), note="finale day -> night, title"),
]

# marker times (s) the music and cues are built around; they must match the beat grid of the EDL above
T_TITLE = 50.0

# ----------------------------------------------------------------------------------------------------------------
# helpers
# ----------------------------------------------------------------------------------------------------------------
CLIPS_ROOT = None


def clip_file(role):
    cid = CLIPMAP.get(role, role)
    return CLIPS_ROOT / cid / (cid + ".mp4")


def handle_of(role):
    j = CLIPS_ROOT / CLIPMAP.get(role, role) / (CLIPMAP.get(role, role) + ".json")
    try:
        return int(round(float(json.loads(j.read_text()).get("handle_s", 0.5)) * FPS))
    except Exception:
        return HANDLE


def build_timeline():
    items, t = [], 0
    for it in EDL:
        it = dict(it)
        it["frames"] = it["beats"] * BEAT
        it["start"] = t
        t += it["frames"]
        it["path"] = clip_file(it["src"])
        it["H"] = handle_of(it["src"])
        if it["tr"][1] % 2:
            raise SystemExit("transition frames must be even: " + it["id"])
        if it.get("ramp") and it["tr"][0] != "hard":
            raise SystemExit("ramp item with transition not supported: " + it["id"])
        items.append(it)
    # a ramp neighbour must not have a transition into it either
    for a, b in zip(items, items[1:]):
        if b.get("ramp") and a["tr"][0] != "hard":
            raise SystemExit("transition into ramp item not supported: " + a["id"])
    avail = {}
    for it in items:
        for key in ("path",) + (("path2",) if it.get("src2") else ()):
            if key == "path2":
                it["path2"] = clip_file(it["src2"])
            p = it[key]
            if not p.exists():
                raise SystemExit("missing clip: %s" % p)
            if p not in avail:
                avail[p] = E.probe_frames(p)
        need = it["H"] + int(round(it["ss"] * FPS)) + it["frames"] + it["tr"][1] // 2
        if need > avail[it["path"]] and not it.get("ramp"):
            print("WARNING: %s needs %d frames, file has %d (will hold the last frame)" % (it["id"], need, avail[it["path"]]))
    return items, t, avail


def src_start(it):
    return it["H"] + int(round(it["ss"] * FPS))


# ----------------------------------------------------------------------------------------------------------------
# speed ramp (numpy, frame blending)
# ----------------------------------------------------------------------------------------------------------------
def render_ramp(it, W, H):
    n = it["frames"]
    kp = np.array(it["ramp"], dtype=float)
    u = (np.arange(n) + 0.5) / n
    sp = np.interp(u, kp[:, 0], kp[:, 1])
    pos = np.concatenate([[0.0], np.cumsum(sp)[:-1]])
    s0 = src_start(it)
    need = int(np.ceil(pos[-1])) + 3
    fr = E.decode_frames(it["path"], s0, need, W, H)
    out = np.empty((n, H, W, 3), np.uint8)
    for k in range(n):
        i = int(np.floor(pos[k]))
        w = pos[k] - i
        a = fr[min(i, need - 1)].astype(np.float32)
        b = fr[min(i + 1, need - 1)].astype(np.float32)
        out[k] = np.clip(a * (1 - w) + b * w, 0, 255).astype(np.uint8)
    return out, float(pos[-1])


MAST_HW = 0.10


def tr_mast(A, B, direction=-1):
    """Narrow dark pylon-like vertical band sweeping across; hard edges, little blur."""
    return E.tr_band(A, B, hw=MAST_HW, se=0.03, color=(7, 7, 9), direction=direction, blur_frac=0.02)


def render_tr(kind, A, B):
    if kind == "mast":
        return tr_mast(A, B)
    return E.render_transition(kind, A, B)


# ----------------------------------------------------------------------------------------------------------------
# title
# ----------------------------------------------------------------------------------------------------------------
def make_title(W, H, path):
    from PIL import Image, ImageDraw, ImageFilter, ImageFont
    fp = str(FILM / "assets" / "fonts" / "Montserrat-VF.ttf")
    if not Path(fp).exists():      # container tests only; the real run on the Mac uses Montserrat (OFL)
        for cand in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/dejavu/DejaVuSans-Bold.ttf"):
            if Path(cand).exists():
                fp = cand
                break

    def font(sz, wt):
        f = ImageFont.truetype(fp, sz)
        try:
            f.set_variation_by_axes([wt])
        except Exception:
            pass
        return f

    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sz = int(H * 0.145)
    fb = font(sz, 700)
    fs = font(int(H * 0.030), 500)
    fm = font(int(H * 0.026), 600)
    text = "FPV KOBLENZ"
    track = sz * 0.10
    widths = [fb.getlength(c) for c in text]
    total = sum(widths) + track * (len(text) - 1)
    x0, y0 = (W - total) / 2, H * 0.38
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(glow).rounded_rectangle([x0 - sz * 0.5, y0 - sz * 0.15, x0 + total + sz * 0.5, y0 + sz * 2.1],
                                           radius=int(sz * 0.4), fill=(0, 0, 0, 105))
    img = Image.alpha_composite(img, glow.filter(ImageFilter.GaussianBlur(sz * 0.35)))
    d = ImageDraw.Draw(img)
    x = x0
    for c, w in zip(text, widths):
        d.text((x, y0), c, font=fb, fill=(255, 255, 255, 255))
        x += w + track
    ly = y0 + sz * 1.28
    d.rectangle([W / 2 - total * 0.18, ly, W / 2 + total * 0.18, ly + max(2, H * 0.0018)], fill=(255, 255, 255, 200))
    # mark "SIMULATION": tracked capitals in a thin outlined pill
    mk = "S I M U L A T I O N"
    mw = fm.getlength(mk)
    ph, pw = H * 0.050, mw + H * 0.06
    px, py = (W - pw) / 2, ly + H * 0.030
    d.rounded_rectangle([px, py, px + pw, py + ph], radius=int(ph / 2), outline=(255, 255, 255, 215), width=max(2, int(H * 0.0021)))
    d.text(((W - mw) / 2, py + (ph - H * 0.026) / 2 - H * 0.002), mk, font=fm, fill=(255, 255, 255, 230))
    sub = "Karten: LVermGeo RLP, OpenStreetMap"
    sw = fs.getlength(sub)
    d.text(((W - sw) / 2, py + ph + H * 0.026), sub, font=fs, fill=(255, 255, 255, 205))
    img.save(path)


ENDLINE_Y = 0.46      # vertical position of the end line (fraction of height)
ENDLINE_BAND = 0      # >0: peak alpha (0..255) of a dark gradient band behind the end line


def make_endline(W, H, path, text):
    from PIL import Image, ImageDraw, ImageFilter, ImageFont
    fp = str(FILM / "assets" / "fonts" / "Montserrat-VF.ttf")
    if not Path(fp).exists():
        for cand in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/dejavu/DejaVuSans-Bold.ttf"):
            if Path(cand).exists():
                fp = cand
                break
    f = ImageFont.truetype(fp, int(H * 0.052))
    try:
        f.set_variation_by_axes([500])
    except Exception:
        pass
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    tw = f.getlength(text) + len(text) * H * 0.004
    x0, y0 = (W - tw) / 2, H * ENDLINE_Y
    if ENDLINE_BAND:                      # v3: soft dark gradient band at the lower edge instead of a glow box
        import numpy as _np
        yy = _np.arange(H)[:, None] / H
        a = _np.clip((yy - (ENDLINE_Y - 0.12)) / 0.16, 0, 1) ** 1.3 * ENDLINE_BAND
        band = _np.zeros((H, W, 4), _np.uint8)
        band[..., 3] = _np.broadcast_to(a, (H, W)).astype(_np.uint8)
        img = Image.alpha_composite(img, Image.fromarray(band, "RGBA"))
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(glow).rounded_rectangle([x0 - H * 0.06, y0 - H * 0.04, x0 + tw + H * 0.06, y0 + H * 0.12],
                                           radius=int(H * 0.05), fill=(0, 0, 0, 95))
    img = Image.alpha_composite(img, glow.filter(ImageFilter.GaussianBlur(H * 0.03)))
    d = ImageDraw.Draw(img)
    x = x0
    for c in text:
        d.text((x, y0), c, font=f, fill=(255, 255, 255, 240))
        x += f.getlength(c) + H * 0.004
    img.save(path)


# ----------------------------------------------------------------------------------------------------------------
# audio
# ----------------------------------------------------------------------------------------------------------------
def build_audio(items, total_s, args):
    import cine_sfx
    n = int((total_s + 1.0) * SR)
    t0 = {it["id"]: it["start"] / FPS for it in items}
    t1 = {it["id"]: (it["start"] + it["frames"]) / FPS for it in items}
    cache = {}

    def sfx(name):
        if name not in cache:
            p = AUDIO / "cine" / "sfx" / (name + ".wav")
            if not p.exists():
                p = AUDIO / "sfx" / (name + ".wav")
            cache[name] = read_wav(p)[0]
        return cache[name]

    sfxb = np.zeros((n, 2))
    atmo = np.zeros((n, 2))
    place = E.place
    rng = np.random.default_rng(11)

    def peak_at(name, t_peak, gain, frac):
        x = sfx(name)
        place(sfxb, x, t_peak - frac * len(x) / SR, gain)

    def bed(name, ta, tb, gain, fin=0.4, fout=0.5):
        x = E.tile_loop(sfx(name), int((tb - ta) * SR), int(rng.integers(0, 40000)))
        place(atmo, x, ta, gain, fin, fout)

    b = lambda i: t0[i]
    e = lambda i: t1[i]
    # ---- cuts (all on the beat; sound leads or trails by a few frames: J/L-cuts)
    peak_at("whoosh_short_up", b("A2") - 0.02, -17, 0.75)
    place(sfxb, sfx("tick_hit"), b("A2"), -13)
    peak_at("whoosh_short_down", b("G1") - 0.05, -11, 0.6)              # wall A2 -> G1
    place(sfxb, sfx("impact_soft"), b("G1") - 0.1, -17)
    peak_at("mast_pass", b("F1"), -9, 0.45)                              # mast cut G1 -> F1
    place(sfxb, sfx("riser_4"), b("F1") - 0.1, -13)                      # riser across the fortress
    place(sfxb, sfx("whip_lr"), b("W1") - 0.18, -8)                      # whip F1 -> W1
    place(sfxb, sfx("impact_big"), b("W1"), -9)                          # the drop
    # whoop line: props, passes, slow motion
    for it in items:
        if not it.get("prop"):
            continue
        kind = it["prop"][0]
        ts, te = b(it["id"]), e(it["id"])
        dur = te - ts
        if kind == "fpv":
            pc = [(u * (dur + 0.3), f) for u, f in it["prop"][1]]
            x = cine_sfx.prop_dynamic(dur + 0.3, pc, "whoop", seed=int(ts * 7) + 1)
            place(atmo, x, ts - 0.12, -21, 0.12, 0.2)
        elif kind == "chase":
            name = "doppler_lr" if int(ts) % 2 == 0 else "doppler_rl"
            x = sfx(name)
            place(sfxb, x, ts + dur / 2 - 0.5 * len(x) / SR, -15, 0.05, 0.15)
        elif kind == "slow":
            x = cine_sfx.prop_dynamic(dur + 0.2, [(0, 0.55), (0.45 * dur, 0.6), (dur + 0.2, 1.25)], "whoop", seed=99)
            place(atmo, x, ts, -22, 0.1, 0.15)
    place(sfxb, sfx("slowmo_in"), b("W6") - 0.25, -12)
    place(sfxb, sfx("slowmo_out"), e("W6") - 0.85, -12)
    place(sfxb, sfx("impact_soft"), e("W6"), -11)                        # return at 30.0
    peak_at("whoosh_pass", e("W4"), -15, 0.5)                            # wall cut W4 -> W5
    for k in ("W3", "W5", "W7"):
        place(sfxb, sfx("tick_hit"), b(k), -17)
    for k in ("W2", "W4", "W8", "W9"):
        place(sfxb, sfx("tick_hit"), b(k), -16)
    peak_at("whoosh_pass", b("N1"), -11, 0.5)                            # streak into the night
    place(sfxb, sfx("impact_soft"), b("N1") - 0.05, -10)
    peak_at("whoosh_long_down", e("N1") - 0.1, -22, 0.6)                 # dissolve N1 -> N2
    place(sfxb, sfx("riser_6"), T_TITLE - 6.0, -16)
    place(sfxb, sfx("riser_4"), T_TITLE - 4.0, -18)
    place(sfxb, sfx("impact_big"), T_TITLE, -4)                          # title
    peak_at("whoosh_long_up", b("T1") + 0.5, -20, 0.8)
    # ---- beds (L-/J-cuts: beds overlap the picture cuts)
    bed("wind_loop", 0.0, e("F1") + 0.8, -26, 0.6, 1.2)
    bed("water_loop", 0.0, e("A2") + 0.5, -31, 0.8, 0.8)
    bed("cablecar_loop", b("G1") - 0.8, e("G1") + 0.9, -23, 0.5, 0.9)    # J-cut into the gondola, L-cut past the mast
    place(sfxb, sfx("cabin_pass"), b("G1") + 1.0, -14)
    bed("water_loop", b("W1") - 1.0, b("N1") + 0.6, -27, 0.8, 0.8)
    bed("city_night_loop", b("N1") - 1.0, total_s, -24, 1.2, 3.0)         # J-cut: the night city starts before the cut
    bed("water_loop", b("N1"), e("N2") + 0.5, -30, 0.8, 0.8)
    bed("wind_loop", b("T1"), total_s, -29, 1.0, 2.5)
    # ---- music
    mp = WORK / ("cine_music_%.1f.wav" % total_s)
    if args.regen_music or not mp.exists():
        write_wav(mp, cine_music.build(total_s))
    mus = read_wav(mp)[0]
    musb = np.zeros((n, 2))
    place(musb, mus, 0.0)
    key = sfxb.copy()
    m = int(total_s * SR)
    for name, buf in (("music", musb), ("sfx", sfxb), ("atmo", atmo), ("key", key)):
        write_wav(WORK / ("cine_" + name + "_stem.wav"), buf[:m])
    return dict(t_title=T_TITLE)


DUCK = dict(mv=-2.0, th=0.06, ra=3.0, at=15, rl=350)


MASTER_LIMIT = None    # e.g. 0.80 = -1.9 dBFS ceiling after loudnorm


def mix_and_master(total_s):
    ff = ffmpeg_exe()
    pre = WORK / "cine_premaster.wav"
    fmt = "aformat=sample_rates=48000:channel_layouts=stereo"
    g = ("[0:a]%(f)s,volume=%(mv)sdB[m];[3:a]%(f)s[k];"
         "[m][k]sidechaincompress=threshold=%(th)s:ratio=%(ra)s:attack=%(at)s:release=%(rl)s:makeup=1:knee=3:detection=peak[md];"
         "[1:a]%(f)s[s];[2:a]%(f)s[a];"
         "[md][s][a]amix=inputs=3:normalize=0:duration=first,alimiter=limit=0.45:attack=4:release=80:level=0[mix]") % dict(DUCK, f=fmt)
    run([ff, "-y", "-v", "error", "-i", WORK / "cine_music_stem.wav", "-i", WORK / "cine_sfx_stem.wav",
         "-i", WORK / "cine_atmo_stem.wav", "-i", WORK / "cine_key_stem.wav", "-filter_complex", g, "-map", "[mix]",
         "-c:a", "pcm_f32le", pre])
    I, TP, LRA = -14.0, -1.5, 11.0
    p = subprocess.run([ff, "-hide_banner", "-i", str(pre), "-af", "loudnorm=I=%s:TP=%s:LRA=%s:print_format=json" % (I, TP, LRA),
                        "-f", "null", "-"], capture_output=True, text=True)
    js = json.loads(p.stderr[p.stderr.rindex("{"):p.stderr.rindex("}") + 1])
    print("loudnorm pass 1:", js)
    af = ("loudnorm=I=%s:TP=%s:LRA=%s:measured_I=%s:measured_TP=%s:measured_LRA=%s:measured_thresh=%s:offset=%s:linear=true"
          % (I, TP, LRA, js["input_i"], js["input_tp"], js["input_lra"], js["input_thresh"], js["target_offset"]))
    master = WORK / "cine_master.wav"
    if MASTER_LIMIT:                     # v4: safety limiter after loudnorm (AAC adds inter-sample overshoot)
        af += ",alimiter=limit=%s:attack=1:release=40:level=0" % MASTER_LIMIT
    run([ff, "-y", "-v", "error", "-i", pre, "-af", af + ",aresample=48000", "-c:a", "pcm_s24le", master])
    return master, js


def fc_flag():
    """ffmpeg 9 (Mac) wants -/filter_complex <file>; older builds (container) -filter_complex_script."""
    out = subprocess.run([ffmpeg_exe(), "-version"], capture_output=True, text=True).stdout
    m = re.search(r"ffmpeg version n?(\d+)", out)
    return "-/filter_complex" if m and int(m.group(1)) >= 7 else "-filter_complex_script"


# ----------------------------------------------------------------------------------------------------------------
# video
# ----------------------------------------------------------------------------------------------------------------
# exposure lift for the whoop section (the FPV renders are matte and dark under the foliage): (t_a, t_b, gamma, brightness)
LIFTS = [(18.0, 36.0, 1.22, 0.02)]         # (t_a, t_b, gamma, brightness[, saturation])
VIG = "PI/3.4"                             # vignette angle (larger = lighter)
TITLE_OUT = None                           # None: title stays to the end; else (fade-out start s) for the title (0.5 s fade)
ENDLINE = None                             # None or (text, t_start s): second text overlay (fade in 0.6 s) until the final fade
GRADE_KEYS = [(0.0, 0.0), (35.95, 0.0), (36.4, 1.0), (45.8, 1.0), (46.4, 0.0), (47.5, 0.0), (48.7, 1.0), (999.0, 1.0)]


def grade_windows(total_s):
    """(a, b, g) windows with constant grade g (0 = day warm, 1 = night cool), stepped through the ramps."""
    pts = GRADE_KEYS
    ts = np.arange(0.0, total_s + 0.2, 0.1)
    gs = np.interp(ts, [p[0] for p in pts], [p[1] for p in pts])
    gs = np.round(gs * 8) / 8
    wins, a = [], 0
    for i in range(1, len(ts) + 1):
        if i == len(ts) or gs[i] != gs[a]:
            wins.append((ts[a], ts[i - 1] + 0.1 if i < len(ts) else total_s + 1, float(gs[a])))
            a = i
    return wins


def build_video(items, total, avail, args, W, H, info):
    ff = ffmpeg_exe()
    trans = {}
    ramps = {}
    for k, it in enumerate(items):
        if it.get("ramp"):
            frames, used = render_ramp(it, W, H)
            p = WORK / ("cine_ramp_%s_%d.mkv" % (it["id"], W))
            E.write_lossless(frames, p, W, H)
            ramps[k] = p
            print("ramp %s: %d out frames from %.1f source frames" % (it["id"], it["frames"], used))
    for k, it in enumerate(items[:-1]):
        kind, nfr = it["tr"]
        if kind == "hard" or not nfr:
            continue
        nxt = items[k + 1]
        e_a = src_start(it) + it["frames"]
        A = E.decode_frames(it["path"], e_a - nfr // 2, nfr, W, H)
        B = E.decode_frames(nxt["path"], src_start(nxt) - nfr // 2, nfr, W, H)
        out = render_tr(kind, A, B)
        p = WORK / ("cine_tr_%s_%d.mkv" % (it["id"], W))
        E.write_lossless(out, p, W, H)
        trans[k] = (p, nfr)
        print("transition %s at %.2f s (%d frames) %s" % (kind, (it["start"] + it["frames"]) / FPS, nfr, it["id"]))
    cmd = [ff, "-y", "-v", "error"]
    chains, labels = [], []
    nin = 0
    common = ("fps=%d,tpad=stop_mode=clone:stop=90,trim=end_frame=%%d,setpts=PTS-STARTPTS,%%sscale=%d:%d:flags=bicubic,"
              "setsar=1,setparams=colorspace=bt709:color_primaries=bt709:color_trc=bt709:range=tv,format=yuv420p") % (FPS, W, H)
    si = 0
    for k, it in enumerate(items):
        head = trans[k - 1][1] // 2 if (k - 1) in trans else 0
        tail = trans[k][1] // 2 if k in trans else 0
        n = it["frames"] - head - tail
        z = it.get("zoom", 1.0)
        crop = ("crop=iw/%.4f:ih/%.4f," % (z, z)) if z != 1.0 else ""
        if k in ramps:
            cmd += ["-i", str(ramps[k])]
            chains.append(("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS," + common + "[v%d]")
                          % (nin, head, head + n, n, crop, si))
            nin += 1
        elif it.get("src2"):
            s0 = src_start(it) + head
            D = it["xf"][1]
            O = it["xf"][0]
            s02 = it["H"] + int(round(it["ss"] * FPS)) + head
            cmd += ["-i", str(it["path"]), "-i", str(it["path2"])]
            chains.append(("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS," + common + "[da%d]")
                          % (nin, s0, s0 + O + D, O + D, crop, si))
            chains.append(("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS," + common + "[db%d]")
                          % (nin + 1, s02 + O, s02 + n, n - O, crop, si))
            chains.append("[da%d][db%d]xfade=transition=fade:duration=%.4f:offset=%.4f,setpts=PTS-STARTPTS,fps=%d,"
                          "tpad=stop_mode=clone:stop=90,trim=end_frame=%d,setpts=PTS-STARTPTS[v%d]"
                          % (si, si, D / FPS, O / FPS, FPS, n, si))
            nin += 2
        else:
            s0 = src_start(it) + head
            cmd += ["-i", str(it["path"])]
            chains.append(("[%d:v]trim=start_frame=%d:end_frame=%d,setpts=PTS-STARTPTS," + common + "[v%d]")
                          % (nin, s0, s0 + n, n, crop, si))
            nin += 1
        labels.append("[v%d]" % si)
        si += 1
        if k in trans:
            p, nfr = trans[k]
            cmd += ["-i", str(p)]
            chains.append(("[%d:v]trim=start_frame=0:end_frame=%d,setpts=PTS-STARTPTS," + common + "[v%d]")
                          % (nin, nfr, nfr, "", si))
            nin += 1
            labels.append("[v%d]" % si)
            si += 1
    ncount = si
    title_png = WORK / ("cine_title_%d.png" % W)
    make_title(W, H, title_png)
    cmd += ["-loop", "1", "-framerate", str(FPS), "-i", str(title_png)]
    ti = nin
    T_end = total / FPS
    gchain = ",".join(E.grade_filter(g, "between(t,%.3f,%.3f)" % (a, b)) for a, b, g in grade_windows(T_end))
    t_title = info["t_title"]
    lift = "".join(",eq=gamma=%.3f:brightness=%.3f:saturation=%.3f:enable='between(t,%.2f,%.2f)'" % (l[2], l[3], (l[4] if len(l) > 4 else 1.0), l[0], l[1])
                   for l in LIFTS)
    gchain += lift
    t_out = TITLE_OUT if TITLE_OUT is not None else T_end - 1.0
    t_out_d = 0.5 if TITLE_OUT is not None else 0.8
    t_show_end = (t_out + t_out_d) if TITLE_OUT is not None else T_end
    fchain = ("%sconcat=n=%d:v=1:a=0[vc];[vc]%s,curves=all='0/0.012 0.25/0.23 0.5/0.5 0.75/0.785 1/0.99',"
              "noise=alls=5:allf=t,vignette=angle=%s:mode=forward[vg];"
              "[%d:v]format=rgba,fade=t=in:st=%.3f:d=0.9:alpha=1,fade=t=out:st=%.3f:d=%.2f:alpha=1[tt];"
              "[vg][tt]overlay=x=0:y=0:enable='between(t,%.3f,%.3f)':shortest=1[vo]"
              % ("".join(labels), ncount, gchain, VIG, ti, t_title, t_out, t_out_d, t_title, t_show_end))
    if ENDLINE:
        end_png = WORK / ("cine_endline_%d.png" % W)
        make_endline(W, H, end_png, ENDLINE[0])
        cmd += ["-loop", "1", "-framerate", str(FPS), "-i", str(end_png)]
        fchain += (";[%d:v]format=rgba,fade=t=in:st=%.3f:d=0.6:alpha=1[ee];[vo][ee]overlay=x=0:y=0:enable='between(t,%.3f,%.3f)':shortest=1[vo2]"
                   % (ti + 1, ENDLINE[1], ENDLINE[1], T_end))
        fchain += ";[vo2]fade=t=out:st=%.3f:d=0.9:color=black,format=yuv420p[vout]" % (T_end - 0.9)
    else:
        fchain += ";[vo]fade=t=out:st=%.3f:d=0.9:color=black,format=yuv420p[vout]" % (T_end - 0.9)
    gs = WORK / "cine_graph.txt"
    gs.write_text(";".join(chains) + ";" + fchain)
    vid = WORK / ("cine_silent_%d.mp4" % W)
    if args.preview:
        enc = ["-preset", "ultrafast", "-crf", "27"]
    else:
        enc = ["-preset", "slow", "-b:v", "18M", "-maxrate", "26M", "-bufsize", "40M", "-profile:v", "high"]
    cmd += [fc_flag(), str(gs), "-map", "[vout]", "-frames:v", str(total), "-r", str(FPS), "-c:v", "libx264", *enc,
            "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
            "-color_range", "tv", str(vid)]
    run(cmd)
    return vid


# ----------------------------------------------------------------------------------------------------------------
# test clips
# ----------------------------------------------------------------------------------------------------------------
def make_test_clips(root, w=1920, h=1080):
    cols = dict(eck_tag="0x6a9fd9", altstadt_tag="0xc9b48a", gondel="0x5ab0b0", festung="0xb07a5a", whoop_fpv="0xd9c24f",
                whoop_chase="0x3f6fd0", nacht_altstadt="0x2a2a6a", nacht_gasse="0x5a2a3a", eck_nacht="0x10183a")
    for cid, col in cols.items():
        d = root / cid
        d.mkdir(parents=True, exist_ok=True)
        dur = 14.0
        fs = max(h // 6, 20)
        vf = (f"testsrc2=s={w}x{h}:r=30:d={dur},colorchannelmixer=rr=.6:gg=.6:bb=.6,drawbox=x=0:y=0:w=iw:h=ih:color={col}@0.35:t=fill,"
              f"drawtext=text='{cid}':fontcolor=white:fontsize={fs // 2}:x=(w-text_w)/2:y=h*0.12:box=1:boxcolor=black@0.5,"
              f"drawtext=text='%{{pts\\:hms}} frame %{{n}}':fontcolor=white:fontsize={fs // 3}:x=(w-text_w)/2:y=h*0.86:box=1:boxcolor=black@0.5,format=yuv420p")
        try:
            run([ffmpeg_exe(), "-y", "-loglevel", "error", "-f", "lavfi", "-i", vf, "-c:v", "libx264", "-preset", "veryfast",
                 "-crf", "16", "-pix_fmt", "yuv420p", "-r", "30", d / (cid + ".mp4")])
        except Exception:
            vf2 = vf.split(",drawtext")[0] + ",format=yuv420p"
            run([ffmpeg_exe(), "-y", "-loglevel", "error", "-f", "lavfi", "-i", vf2, "-c:v", "libx264", "-preset", "veryfast",
                 "-crf", "16", "-pix_fmt", "yuv420p", "-r", "30", d / (cid + ".mp4")])
        (d / (cid + ".json")).write_text(json.dumps({"id": cid, "handle_s": 0.5, "notes": "placeholder"}))
        (d / "READY").write_text("test")
    print("test clips in", root)


# ----------------------------------------------------------------------------------------------------------------
# QA
# ----------------------------------------------------------------------------------------------------------------
def qa(video, items):
    import qa as Q
    ff = ffmpeg_exe()
    res = {}
    p = subprocess.run([ff, "-hide_banner", "-i", str(video)], capture_output=True, text=True)
    m = re.search(r"Duration: (\d+):(\d+):(\d+\.\d+)", p.stderr)
    dur = int(m.group(1)) * 3600 + int(m.group(2)) * 60 + float(m.group(3))
    res["duration_s"] = dur
    res["streams"] = [l.strip() for l in p.stderr.splitlines() if "Stream #" in l]
    p = subprocess.run([ff, "-hide_banner", "-i", str(video), "-af", "ebur128=peak=true", "-f", "null", "-"], capture_output=True, text=True)
    tail = p.stderr[p.stderr.rindex("Summary:"):]
    res["integrated_lufs"] = float(re.search(r"I:\s+(-?\d+\.\d+) LUFS", tail).group(1))
    res["lra"] = float(re.search(r"LRA:\s+(-?\d+\.\d+) LU", tail).group(1))
    res["true_peak_dbtp"] = float(re.search(r"Peak:\s+(-?\d+\.\d+) dBFS", tail).group(1))
    p = subprocess.run([ff, "-hide_banner", "-i", str(video), "-af", "silencedetect=n=-50dB:d=0.25", "-f", "null", "-"], capture_output=True, text=True)
    res["silence_gaps"] = re.findall(r"silence_(?:start|end): [\d.]+", p.stderr)
    size = Path(video).stat().st_size
    res["bitrate_mbit"] = round(size * 8 / dur / 1e6, 1)
    # short-term loudness by 2 s block (from decoded file)
    p = subprocess.run([ff, "-v", "error", "-i", str(video), "-f", "f32le", "-ac", "2", "-ar", "48000", "-"], capture_output=True)
    a = np.frombuffer(p.stdout, dtype="<f4").reshape(-1, 2).astype(np.float64)
    res["sample_peak_db"] = round(float(db(np.max(np.abs(a)))), 2)
    res["clipped_samples"] = int(np.sum(np.abs(a) >= 0.999))
    res["rms_db_per_2s"] = [round(float(db(np.sqrt(np.mean(a[i * 2 * SR:(i + 1) * 2 * SR] ** 2)))), 1) for i in range(int(dur // 2))]
    # contact sheets: every item (mid) + transitions (before / middle / after)
    A_t = [(it["start"] + min(it["frames"] * 0.5, 20)) / FPS for it in items]
    A_l = ["%.1fs %s" % (t, it["id"]) for t, it in zip(A_t, items)]
    A_t += [dur - 1.2, dur - 0.3]
    A_l += ["title end", "end"]
    Q.sheet(video, A_t, A_l, OUT / (video.stem + "_sheet_shots.jpg"))
    cuts = []
    for it in items:
        kind, nfr = it["tr"]
        tb = (it["start"] + it["frames"]) / FPS
        if kind != "hard" and nfr:
            half = nfr / 60.0
            cuts += [(tb - half - 0.07, "%s %s -" % (kind, it["id"])), (tb, "%s %s 0" % (kind, it["id"])), (tb + half + 0.07, "%s %s +" % (kind, it["id"]))]
        else:
            cuts += [(tb - 0.07, "hard %s -" % it["id"]), (tb + 0.07, "hard %s +" % it["id"])]
    cuts = [c for c in cuts if 0 <= c[0] < dur - 0.1]
    res["sheets"] = [str(OUT / (video.stem + "_sheet_shots.jpg"))]
    for i in range(0, len(cuts), 24):
        ch = cuts[i:i + 24]
        nm = OUT / (video.stem + "_sheet_cuts%s.jpg" % ("" if i == 0 else str(i // 24 + 1)))
        Q.sheet(video, [c[0] for c in ch], ["%.2fs %s" % c for c in ch], nm)
        res["sheets"].append(str(nm))
    (OUT / (video.stem + "_qa.json")).write_text(json.dumps(res, indent=1))
    print(json.dumps(res, indent=1))


def main():
    global CLIPS_ROOT
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default="shots_cine")
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--regen-music", action="store_true")
    ap.add_argument("--make-test", action="store_true")
    ap.add_argument("--qa", action="store_true")
    args = ap.parse_args()
    CLIPS_ROOT = FILM / args.src
    if args.make_test:
        make_test_clips(CLIPS_ROOT, *((960, 540) if args.preview else (1920, 1080)))
        return
    W, H = (960, 540) if args.preview else (1920, 1080)
    items, total, avail = build_timeline()
    total_s = total / FPS
    print("timeline: %d frames = %.2f s" % (total, total_s))
    stem = "FPV_Koblenz_Cinematic" + ("_preview" if args.preview else "")
    if args.src != "shots_cine":
        stem = "TEST_" + stem
    final = OUT / (stem + ".mp4")
    if args.qa:
        qa(final, items)
        return
    info = build_audio(items, total_s, args)
    master, js = mix_and_master(total_s)
    vid = build_video(items, total, avail, args, W, H, info)
    run([ffmpeg_exe(), "-y", "-v", "error", "-i", vid, "-i", master, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac",
         "-b:a", "256k", "-ar", "48000", "-ac", "2", "-shortest", "-movflags", "+faststart", final])
    edl = dict(total_s=total_s, audio=dict(t_title=info["t_title"], loudnorm_pass1=js),
               items=[dict(id=it["id"], src=it["src"], start_s=it["start"] / FPS, dur_s=it["frames"] / FPS, tr_after=list(it["tr"]),
                           ss=it["ss"]) for it in items])
    (OUT / (stem + "_edl.json")).write_text(json.dumps(edl, indent=1))
    print("wrote", final)


if __name__ == "__main__":
    main()
