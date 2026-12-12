"""Cinematic film v3: FPV_Koblenz_Cinematic_v4 (no voice-over). Same structure, music, night share and finale as v2;
the whoop part uses the new v3 fixed/ground-camera clips (adaptive sub-frames, whoop 170-220 px) instead of the v2 fixed cameras,
the basin shots of line 1 are dropped, the mast wipe is narrower and the end line sits on a dark gradient band over the water.

(v2 docstring follows)

Builds on cine_edit.py (transitions, ramp, grade, loudness, QA) with a new cut plan:
  * day and night aerials (about 40 % night), old town at night stronger,
  * whoop part (14.0-36.0 s) from the two v2 FPV takes (p2_schaukel_v2, p1_wasser_v2), cuts on the trick onsets,
    short fixed-camera inserts only where the whoop is large and free, slow motion only on the power loop,
  * brighter whoop part, lighter vignette, light finale,
  * end line "Alles simuliert. Alles in Koblenz." as a text overlay (no voice).
Beat grid 120 bpm (beat = 15 frames), total 64.0 s = 128 beats.

Usage:
  python cine_edit_v2.py --make-mix            real clips + placeholders for missing whoop clips in film/shots_cine_mix4
  python cine_edit_v2.py --src shots_cine_mix4 [--preview] [--regen-music]
  python cine_edit_v2.py --src shots_cine [--preview] [--regen-music]
  python cine_edit_v2.py --src shots_cine --qa [--preview]
"""
import argparse
import json
import os
import sys
from pathlib import Path

import numpy as np

import cine_edit as C
import cine_music
import edit as E
from common import AUDIO, FILM, OUT, SR, WORK, ffmpeg_exe, read_wav, run, write_wav

FPS = 30

# ----------------------------------------------------------------------------------------------------------------
# clips (film/shots_cine/<id>/<id>.mp4). Whoop v2 ids are filled in as the camera agent reports them.
# TOFS = flight time (s) at the nominal start (after the handle) of the clip; FPV takes start at ft 0.
# ----------------------------------------------------------------------------------------------------------------
CLIPMAP = dict(
    eck_tag="A1_eck_luft_tag", altstadt_tag="A2_altstadt_luft_tag", gondel="G1_gondel_tag", festung="F1_festung_tag",
    eck_nacht="A1_eck_luft_nacht", altstadt_nacht="A2_altstadt_luft_nacht", gondel_nacht="G1_gondel_nacht",
    n1="N1_altstadt_nacht", n2="N2_gasse_nacht", finale_tag="T1_eck_tag", finale_nacht="T1_eck_nacht",
    p2fpv="W_p2L3_hell", p1fpv="W_p1L3_hell",
    fx_p2rolleb="W_p2L3_rolle_boden", fx_p2gierf="W_p2L3_giersnap_fest", fx_p2gierb="W_p2L3_giersnap_boden",
    fx_p2ketf="W_p2L3_kettenluecke_fest", fx_p2power="W_p2L3_powerloop_fest", fx_p2frontb="W_p2L3_frontflip_boden",
    fx_p2divef="W_p2L3_dive_fest", fx_p1gierf="W_p1L3_giersnap_fest", fx_p1splitb="W_p1L3_splitS_boden",
)
# TOFS = flight time at the nominal start of the clip (after the lead-in handle), from the camera agent
TOFS = dict(p2fpv=0.5, p1fpv=0.5, fx_p2rolleb=7.85, fx_p2gierf=9.45, fx_p2gierb=9.45, fx_p2ketf=18.75, fx_p2power=4.40,
            fx_p2frontb=14.80, fx_p2divef=16.10, fx_p1gierf=4.40, fx_p1splitb=11.05)
cfg = Path(os.environ.get("CINE_V4_CONFIG", str(Path(__file__).with_name("cine_v4_clips.json"))))
if cfg.exists():                            # overrides written once the real clips are reported
    j = json.loads(cfg.read_text())
    CLIPMAP.update(j.get("clipmap", {}))
    TOFS.update(j.get("tofs", {}))

SLOWMO = [(0.0, 0.5), (0.45, 0.5), (1.0, 1.0)]   # 0.5x clip played 1.0x -> 2.0x = flight speed 0.5x -> 1.0x
ZOOM_FPV = 1.0                                   # crops the black fisheye corners of the FPV renders
FPVP = lambda a, b: ("fpv", [(0, a), (1, b)])


def ss_of(role, ft):
    if role == "slow":                      # 0.5x clip: clip time = 2 x (ft - tofs)
        return round(2.0 * (ft - TOFS[role]), 3)
    return round(ft - TOFS.get(role, 0.0), 3)


def W(id_, role, ft, beats, tr=("hard", 0), **kw):
    d = dict(id=id_, src=role, ss=ss_of(role, ft), beats=beats, tr=tr, ft=ft)
    d.update(kw)
    return d


EDL = [
    # ---- day intro (0-14 s)
    dict(id="A1", src="eck_tag", ss=0.5, beats=10, tr=("hard", 0), note="cold open: Deutsches Eck from the air, day"),
    dict(id="A2", src="altstadt_tag", ss=0.5, beats=6, tr=("wall", 8), note="old town aerial, day"),
    dict(id="G1", src="gondel", ss=0.5, beats=6, tr=("mast", 6), note="gondola of the Rheinseilbahn"),
    dict(id="F1", src="festung", ss=0.5, beats=6, tr=("whip", 8), note="Festung Ehrenbreitstein"),
    # ---- whoop line (14-36 s): cuts on trick onsets (onset minus 0.1 s on the beat)
    W("W01", "p1fpv", 0.5, 3, prop=FPVP(1.0, 1.15), zoom=ZOOM_FPV, trick="Anflug Linie 1 (FPV, Strasse/Himmel)"),
    W("W02", "p2fpv", 2.5, 4, prop=FPVP(1.15, 1.25), zoom=ZOOM_FPV, trick="Anflug Schaukel (FPV, Wiese/Sand)"),
    W("W03", "fx_p2rolleb", 8.35, 2, prop=("chase",), trick="Rolle (Bodenkamera, Himmel)"),
    W("W04", "fx_p2gierf", 9.75, 3, prop=("chase",), trick="Gier-Snap (feste Kamera, Fassade)"),
    W("W05", "fx_p2ketf", 18.85, 3, prop=("chase",), trick="Kettenluecke (feste Kamera von oben, Gras/Sand)"),
    W("W06", "p2fpv", 11.5, 4, prop=FPVP(1.1, 1.4), zoom=ZOOM_FPV, trick="Split-S (FPV)"),
    W("W07", "fx_p2divef", 15.7, 2, prop=("chase",), trick="Dive (feste Kamera, Fassade)"),
    W("W08", "fx_p2gierb", 9.90, 3, prop=("chase",), trick="Gier-Snap (Bodenkamera, Himmel)"),
    dict(id="W09", src="fx_p2power", ss=0.0, beats=4, tr=("hard", 0), ramp=SLOWMO, prop=("slow",), ft=4.40,
         trick="Powerloop in Zeitlupe (feste Kamera von oben)"),
    W("W10", "p2fpv", 13.5, 2, prop=FPVP(1.3, 1.5), zoom=ZOOM_FPV, trick="Anflug Frontflip (FPV)"),
    W("W11", "fx_p2frontb", 15.0, 3, prop=("chase",), trick="Frontflip (Bodenkamera, Fassade)"),
    W("W12", "fx_p1gierf", 5.2, 3, prop=("chase",), trick="Gier-Snap Linie 1 (feste Kamera, Fluss/Stamm)"),
    W("W13", "p1fpv", 16.5, 4, prop=FPVP(1.4, 1.1), zoom=ZOOM_FPV, trick="Anflug Rutsche (FPV)"),
    W("W14", "fx_p1splitb", 10.55, 2, prop=("chase",), trick="Split-S Linie 1 (Bodenkamera, Himmel)"),
    W("W15", "p2fpv", 18.8, 2, tr=("streak", 10), prop=FPVP(0.9, 0.75), zoom=ZOOM_FPV, trick="Schaukel-Ausflug (FPV)"),
    # ---- night (36-56 s): old town stronger, aerials at night
    dict(id="N1", src="n1", ss=0.0, beats=10, tr=("dissolve", 14), note="old town by night, calm"),
    dict(id="A2N", src="altstadt_nacht", ss=0.5, beats=6, tr=("wall", 8), note="old town aerial, night"),
    dict(id="N2", src="n2", ss=0.0, beats=10, tr=("dissolve", 14), note="alley at night"),
    dict(id="G1N", src="gondel_nacht", ss=0.5, beats=6, tr=("hard", 0), note="gondola by night"),
    dict(id="A1N", src="eck_nacht", ss=1.0, beats=8, tr=("dissolve", 20), note="Deutsches Eck from the air, night (callback)"),
    dict(id="T1", src="finale_tag", ss=0.0, beats=16, tr=("hard", 0), src2="finale_nacht", xf=(30, 30), note="finale day -> night, title, end line"),
]
T_TITLE = 58.0
T_ENDLINE = 60.5
ENDTEXT = "Alles simuliert. Alles in Koblenz."

cine_music.SEC.update(pad=4.0, kick=8.0, build=10.0, drop=14.0, brk=26.0, ret=28.0, night=36.0, swell=54.0, title=58.0)

C.CLIPMAP = CLIPMAP
C.EDL = EDL
C.T_TITLE = T_TITLE
C.GRADE_KEYS = [(0.0, 0.0), (35.95, 0.0), (36.4, 1.0), (55.6, 1.0), (56.2, 0.0), (57.0, 0.0), (58.2, 1.0), (999.0, 1.0)]
# (t_a, t_b, gamma, brightness, saturation): whoop part brighter and closer to the day/night look, light finale
C.LIFTS = [(14.0, 36.0, 1.12, 0.02, 1.10), (36.0, 56.0, 1.06, 0.01, 1.0), (58.0, 64.0, 1.10, 0.02, 1.0)]
C.VIG = "PI/6.5"      # ffmpeg vignette: a LARGER angle darkens MORE (PI/3.4 of v1 was strong)
C.TITLE_OUT = 59.9
C.ENDLINE = (ENDTEXT, T_ENDLINE)
C.DUCK.update(mv=-2.0)
C.MASTER_LIMIT = 0.80  # safety ceiling after loudnorm (true peak must stay below -1 dBTP after AAC)
C.MAST_HW = 0.045     # v3: narrow mast wipe (v2: 0.10 looked like a broad black bar)
C.ENDLINE_Y = 0.80    # v3: end line low over the water, on a soft dark gradient band
C.ENDLINE_BAND = 120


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
    # ---- day intro cuts (as in v1)
    peak_at("whoosh_short_up", b("A2") - 0.02, -17, 0.75)
    place(sfxb, sfx("tick_hit"), b("A2"), -13)
    peak_at("whoosh_short_down", b("G1") - 0.05, -11, 0.6)              # wall A2 -> G1
    place(sfxb, sfx("impact_soft"), b("G1") - 0.1, -17)
    peak_at("mast_pass", b("F1"), -9, 0.45)                              # mast G1 -> F1
    place(sfxb, sfx("riser_4"), b("F1") - 0.1, -13)
    place(sfxb, sfx("whip_lr"), b("W01") - 0.18, -8)                     # whip F1 -> whoop
    place(sfxb, sfx("impact_big"), b("W01"), -9)                         # the drop at 14.0
    # ---- whoop: props, passes, hits on every trick onset
    wl = [it for it in items if it.get("prop")]
    for k, it in enumerate(wl):
        kind = it["prop"][0]
        ts, te = b(it["id"]), e(it["id"])
        dur = te - ts
        if kind == "fpv":
            pc = [(u * (dur + 0.3), f) for u, f in it["prop"][1]]
            x = cine_sfx.prop_dynamic(dur + 0.3, pc, "whoop", seed=int(ts * 7) + 1)
            place(atmo, x, ts - 0.12, -21, 0.12, 0.2)
        elif kind == "chase":
            x = sfx("doppler_lr" if k % 2 == 0 else "doppler_rl")
            place(sfxb, x, ts + dur / 2 - 0.5 * len(x) / SR, -15, 0.05, 0.15)
        elif kind == "slow":
            x = cine_sfx.prop_dynamic(dur + 0.2, [(0, 0.55), (0.45 * dur, 0.6), (dur + 0.2, 1.25)], "whoop", seed=99)
            place(atmo, x, ts, -22, 0.1, 0.15)
        if it["id"] != "W01":
            place(sfxb, sfx("tick_hit"), ts, -16 if kind == "fpv" else -17)
    place(sfxb, sfx("slowmo_in"), b("W09") - 0.25, -12)
    place(sfxb, sfx("slowmo_out"), e("W09") - 0.85, -12)
    place(sfxb, sfx("impact_soft"), e("W09"), -11)                       # return to real speed at 28.0
    place(sfxb, sfx("whoosh_pass"), b("W07") - 0.2, -20)
    # ---- into the night
    peak_at("whoosh_pass", b("N1"), -11, 0.5)                            # streak
    place(sfxb, sfx("impact_soft"), b("N1") - 0.05, -10)
    peak_at("whoosh_long_down", e("N1") - 0.1, -22, 0.6)                 # dissolve N1 -> A2N
    peak_at("whoosh_short_down", b("N2") - 0.05, -14, 0.6)               # wall A2N -> N2
    place(sfxb, sfx("impact_soft"), b("N2") - 0.1, -19)
    peak_at("whoosh_long_up", e("N2") - 0.1, -23, 0.6)                   # dissolve N2 -> G1N
    place(sfxb, sfx("cabin_pass"), b("G1N") + 0.6, -17)
    peak_at("whoosh_long_down", e("A1N") - 0.2, -21, 0.6)                # dissolve A1N -> T1
    place(sfxb, sfx("riser_6"), T_TITLE - 6.0, -16)
    place(sfxb, sfx("riser_4"), T_TITLE - 4.0, -18)
    place(sfxb, sfx("impact_big"), T_TITLE, -4)                          # title
    place(sfxb, sfx("impact_soft"), T_ENDLINE, -22)                      # end line appears
    # ---- beds (J/L-cuts)
    bed("wind_loop", 0.0, e("F1") + 0.8, -26, 0.6, 1.2)
    bed("water_loop", 0.0, e("A2") + 0.5, -31, 0.8, 0.8)
    bed("cablecar_loop", b("G1") - 0.8, e("G1") + 0.9, -23, 0.5, 0.9)    # J-cut into the gondola, L-cut past the mast
    place(sfxb, sfx("cabin_pass"), b("G1") + 1.0, -14)
    bed("water_loop", b("W01") - 1.0, b("N1") + 0.6, -27, 0.8, 0.8)
    bed("city_night_loop", b("N1") - 1.0, total_s, -24, 1.2, 3.0)         # J-cut: the night city starts before the cut
    bed("water_loop", b("N1"), e("A1N") + 0.5, -30, 0.8, 0.8)
    bed("cablecar_loop", b("G1N") - 0.8, e("G1N") + 0.9, -27, 0.5, 0.9)
    bed("wind_loop", b("T1"), total_s, -29, 1.0, 2.5)
    # ---- music
    mp = WORK / ("cine_v4_music_%.1f.wav" % total_s)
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


C.build_audio = build_audio


# ----------------------------------------------------------------------------------------------------------------
# placeholders / mix folder
# ----------------------------------------------------------------------------------------------------------------
def make_mix(root, w=1920, h=1080):
    """film/shots_cine_mix4: symlinks to real clips, placeholders (ffmpeg testsrc2) for missing ones."""
    real = FILM / "shots_cine"
    root.mkdir(parents=True, exist_ok=True)
    dur = dict(p2fpv=24.1, p1fpv=23.0, slow=10.0)
    for role, cid in CLIPMAP.items():
        d = root / cid
        src = real / cid
        if (src / (cid + ".mp4")).exists() and (src / "READY").exists():
            if not d.exists():
                d.symlink_to(src)
            continue
        if d.is_symlink():
            d.unlink()
        d.mkdir(parents=True, exist_ok=True)
        vf = ("testsrc2=s=%dx%d:r=30:d=%.1f,colorchannelmixer=rr=.6:gg=.6:bb=.6,"
              "drawtext=text='%s':fontcolor=white:fontsize=%d:x=(w-text_w)/2:y=h*0.12:box=1:boxcolor=black@0.5,format=yuv420p"
              % (w, h, dur.get(role, 6.0), cid, h // 12))
        try:
            run([ffmpeg_exe(), "-y", "-loglevel", "error", "-f", "lavfi", "-i", vf, "-c:v", "libx264", "-preset", "veryfast", "-crf", "16",
                 "-pix_fmt", "yuv420p", "-r", "30", d / (cid + ".mp4")])
        except Exception:
            run([ffmpeg_exe(), "-y", "-loglevel", "error", "-f", "lavfi", "-i", vf.split(",drawtext")[0] + ",format=yuv420p", "-c:v", "libx264",
                 "-preset", "veryfast", "-crf", "16", "-pix_fmt", "yuv420p", "-r", "30", d / (cid + ".mp4")])
        (d / (cid + ".json")).write_text(json.dumps({"id": cid, "handle_s": 0.5, "notes": "placeholder"}))
        (d / "READY").write_text("placeholder")
        print("placeholder:", cid)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default="shots_cine")
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--regen-music", action="store_true")
    ap.add_argument("--make-mix", action="store_true")
    ap.add_argument("--qa", action="store_true")
    args = ap.parse_args()
    if args.make_mix:
        make_mix(FILM / "shots_cine_mix4", *((960, 540) if args.preview else (1920, 1080)))
        return
    C.CLIPS_ROOT = FILM / args.src
    Wd, Hd = (960, 540) if args.preview else (1920, 1080)
    items, total, avail = C.build_timeline()
    total_s = total / FPS
    print("timeline: %d frames = %.2f s" % (total, total_s))
    stem = "FPV_Koblenz_Cinematic_v4" + ("_preview" if args.preview else "")
    if args.src != "shots_cine":
        stem = "TEST_" + stem
    final = OUT / (stem + ".mp4")
    if args.qa:
        C.qa(final, items)
        return
    info = build_audio(items, total_s, args)
    master, js = C.mix_and_master(total_s)
    vid = C.build_video(items, total, avail, args, Wd, Hd, info)
    run([ffmpeg_exe(), "-y", "-v", "error", "-i", vid, "-i", master, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac",
         "-af", "apad=whole_dur=%.3f" % total_s, "-b:a", "256k", "-ar", "48000", "-ac", "2", "-t", "%.3f" % total_s,
         "-movflags", "+faststart", final])
    edl = dict(total_s=total_s, audio=dict(t_title=T_TITLE, t_endline=T_ENDLINE, loudnorm_pass1=js),
               items=[dict(id=it["id"], src=it["src"], clip=CLIPMAP.get(it["src"]), start_s=it["start"] / FPS, dur_s=it["frames"] / FPS,
                           tr_after=list(it["tr"]), ss=it["ss"], ft=it.get("ft"), trick=it.get("trick")) for it in items])
    (OUT / (stem + "_edl.json")).write_text(json.dumps(edl, indent=1))
    print("wrote", final)


if __name__ == "__main__":
    main()
