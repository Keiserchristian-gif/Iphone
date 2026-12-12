"""Ton fuer ein Reel (generisch, aus tools/story/audio_story.py): Musik (film_basis/music.py, selbst erzeugt), Effekte (selbst erzeugt, ergaenzt um
Pop/Klingen), Stimme aus work/voice_story.wav, Ducking der Musik unter der Stimme, Lautheit auf -14 LUFS (ffmpeg loudnorm).
Eingabe: <ordner>/build/{timeline,events,scenes,atmo}.json, voice.wav. Ausgabe: build/audio.wav, audio.m4a (AAC 192k)."""
import json
import os
import subprocess
import sys
from pathlib import Path
import json
import os
import subprocess
import sys
from pathlib import Path

import reel_paths  # noqa: F401
import numpy as np
from scipy import signal

import music
import sfx
from common import SR, read_wav, write_wav, lufs, db, ffmpeg_exe, sosf, hp, lp, fade
from audio_story_fx import place, pop_sound, chime

ORDNER = Path(sys.argv[1]).resolve()
BUILD = ORDNER / "build"
TH = json.loads((ORDNER / "thema.json").read_text())
AU = TH.get("audio", {})
TL = json.loads((BUILD / "timeline.json").read_text())
EVS = json.loads((BUILD / "events.json").read_text())
TOTAL = TL["total"]
N = int(TOTAL * SR)


def sparkle(seed=3, dur=1.4):
    r = np.random.default_rng(seed)
    out = np.zeros((int(dur * SR), 2))
    for k in range(7):
        f = [1568, 2093, 2637, 3136, 2349, 3520, 2794][k]
        place(out, music.fm_bell(f, 0.9, 0.5, 0.6), 0.14 * k + r.uniform(0, 0.03), 0.18)
    return out


def main():
    buf = np.zeros((N + SR, 2))
    # Musik
    nacht = [e["t"] for e in EVS if e["type"] == "sparkle"]
    night_t = (nacht[0] + 0.3) if nacht else TOTAL * 0.75
    # Akkordfolge fuer die laengere Laufzeit verlaengern (music.py ist auf <= 8 Akkorde ausgelegt)
    if TOTAL > 40:
        music.PROG = music.PROG[:7] + [music.AM11, music.GM9, music.DM9]
        music.ROOT = music.ROOT[:7] + [33, 31, 38]
    mus = music.build(TOTAL - 0.1, night_t)
    mus = mus[:N] if len(mus) >= N else np.pad(mus, ((0, N - len(mus)), (0, 0)))
    # Stimme
    vo, _ = read_wav(BUILD / "voice.wav")
    vo = vo if vo.ndim == 1 else vo[:, 0]
    vo = np.pad(vo, (0, max(0, N - len(vo))))[:N]
    # Ducking: Huellkurve der Stimme -> Musik um 8 dB absenken
    e = np.sqrt(np.maximum(0, signal.fftconvolve(vo ** 2, np.ones(int(0.05 * SR)) / int(0.05 * SR), mode="same")))
    act = (e > 10 ** (-48 / 20)).astype(float)
    act = np.convolve(act, np.ones(int(0.25 * SR)) / int(0.25 * SR), mode="same")          # kurze Luecken ueberbruecken
    act = (act > 0.2).astype(float)
    a_att, a_rel = np.exp(-1 / (0.06 * SR)), np.exp(-1 / (0.45 * SR))
    env = np.empty(N); v = 0.0
    for i in range(N):
        x = act[i]
        v = a_att * v + (1 - a_att) * x if x > v else a_rel * v + (1 - a_rel) * x
        env[i] = v
    duck = 10 ** (-(9.0 * env) / 20)
    musg = 10 ** (-6.0 / 20)                                           # Grundpegel der Musik (vor loudnorm)
    mix = np.zeros((N + SR, 2))
    mix[:N] += mus * (duck * musg)[:, None]
    # Effekte
    sf = np.zeros((N + 2 * SR, 2))
    last = {}
    d = 0
    for ev in sorted(EVS, key=lambda e: e["t"]):
        k, t, g = ev["type"], ev["t"], ev.get("gain", 1.0)
        if t - last.get(k, -9) < (0.10 if k in ("pop", "tick") else 0.3):
            continue
        last[k] = t
        if k == "pop":
            place(sf, pop_sound(560 + 70 * (d % 4)), t, 0.20 * g); d += 1
        elif k == "tick":
            place(sf, sfx.ui_tick(seed=int(t * 100) % 97), t, 0.22 * g)
        elif k == "chime":
            place(sf, chime(1318.5 if g > 0.7 else 1046.5), t, 0.34 * g)
        elif k == "sweep":
            place(sf, sfx.whoosh(1.4, "down", seed=5, bright=0.5), t, 0.18)
        elif k == "sparkle":
            place(sf, sparkle(), t, 0.3)
        elif k == "whip":      # Peitschenschwenk zwischen Vollbild-Aufnahmen
            place(sf, sfx.whoosh(0.5, "pass", seed=40 + int(t * 10) % 7, bright=0.9, pan=0.3 * (1 if int(t * 10) % 2 else -1)), t - 0.05, 0.2)
        elif k == "riser":     # Anlauf zum Tag-zu-Nacht-Moment
            place(sf, sfx.riser(2.0, seed=7), t, 0.2)
    # Whoosh bei jedem Titelwechsel (kurz, leise, abwechselnde Richtung)
    scenes = json.loads((BUILD / "scenes.json").read_text())
    for i, s in enumerate(scenes[1:], 1):
        place(sf, sfx.whoosh(0.55, "up" if i % 2 else "pass", seed=20 + i, bright=0.8, pan=0.25 * (1 if i % 2 else -1)), s["t0"] - 0.12, 0.17)
    # Atmo-Betten (Wind, Wasser, Nachtstadt, Propeller) leise unter allem
    import atmo_loops
    for a in json.loads((BUILD / "atmo.json").read_text()):
        t0, t1 = a["t0"], min(a["t1"], TOTAL)
        x = atmo_loops.bed(a["type"], t1 - t0 + 0.1)
        if x is None:
            continue
        x = fade(x, 0.5, 0.6)
        place(sf, x, t0, atmo_loops.LEVEL[a["type"]] * a["gain"] / 0.6)
    # sanfter Riser vor dem Schluss
    rid = AU.get("riser_vor_szene")
    rl = [s for s in scenes if s["id"] == rid]
    if rl:
        place(sf, sfx.riser(1.9, seed=3), rl[0]["t0"] - 1.6, 0.17)
    sf *= 0.6
    mix += sf[: N + SR]
    print('LUFS Stimme %.1f  Musik(geduckt) %.1f  Effekte %.1f' % (lufs(vo), lufs(mix[:N] - sf[:N]), lufs(sf[:N])))
    # Stimme
    mix[:N] += np.stack([vo, vo], axis=1) * 1.0
    mix = mix[:N]
    # sanftes Ausblenden am Ende
    fo = int(1.2 * SR)
    mix[-fo:] *= np.linspace(1, 0, fo)[:, None]
    mix = sosf(hp(30, 2), mix)
    peak = np.max(np.abs(mix))
    mix *= 0.8 / peak if peak > 0.8 else 1.0
    raw = BUILD / "mix_raw.wav"
    write_wav(raw, mix)
    ff = ffmpeg_exe()
    TP = "-2.0"
    m = subprocess.run([ff, "-hide_banner", "-nostats", "-i", str(raw), "-af", f"loudnorm=I=-14:TP={TP}:LRA=11:print_format=json", "-f", "null", "-"],
                       capture_output=True, text=True).stderr
    js = json.loads(m[m.rindex("{"): m.rindex("}") + 1])
    flt = ("loudnorm=I=-14:TP=%s:LRA=11:measured_I=%s:measured_TP=%s:measured_LRA=%s:measured_thresh=%s:offset=%s:linear=true"
           % (TP, js["input_i"], js["input_tp"], js["input_lra"], js["input_thresh"], js["target_offset"]))
    out = BUILD / "audio.wav"
    m4a = BUILD / "audio.m4a"
    trim = 0.0
    for _ in range(4):                       # True Peak nach dem AAC-Kodieren messen (Ziel <= -1,6 dBTP)
        subprocess.run([ff, "-hide_banner", "-y", "-i", str(raw), "-af", flt + f",alimiter=limit=0.78:level=false,volume={trim}dB", "-ar", "48000", "-c:a", "pcm_s24le", str(out)], check=True, capture_output=True)
        subprocess.run([ff, "-hide_banner", "-y", "-i", str(out), "-c:a", "aac", "-b:a", "192k", "-ar", "48000", "-ac", "2", str(m4a)], check=True, capture_output=True)
        r = subprocess.run([ff, "-hide_banner", "-nostats", "-i", str(m4a), "-af", "ebur128=peak=true", "-f", "null", "-"], capture_output=True, text=True).stderr
        tp = float(r[r.rindex("Peak:"):].split()[1])
        print("nach AAC: True Peak %.1f dBTP (Korrektur %.1f dB)" % (tp, trim))
        if tp <= -1.6:
            break
        trim -= (tp + 1.8) if tp > -1.8 else 0.3
    print("gemessen vorher:", js["input_i"], "LUFS, TP", js["input_tp"])


if __name__ == "__main__":
    main()
