"""Ton fuer das Nacht-Quiz (Q-24 / Q-13): 133 BPM, selbst erzeugt (numpy/scipy), Stimme aus voice_quiz.py.
Musik: Pad (Am9 - Fmaj9 - Cmaj9 - G6, je 8 Schlaege = ein Ort), Bass, weicher Puls, Hi-Hat auf Offbeats, Glocken-Arpeggio mit Echo.
Die Musik laeuft ohne Ausblenden, ihr Nachklang wird auf den Anfang gelegt (nahtloser Loop). Ducking 9 dB unter der Stimme,
Effekte aus events_<v>.json (render_story.js --page quiz.html --v <v> --prep), Lautheit -14 LUFS, True Peak <= -1,5 dBTP.
Aufruf: python3 tools/story/audio_quiz.py <name>     (z. B. q24_HA)   ->  work/audio_quiz_<name>.wav (48 kHz Stereo) + .m4a (AAC 192k)"""
import json
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / "film" / "out_story" / "work"
os.environ.setdefault("FILM_ROOT", str(WORK / "_film"))
sys.path.insert(0, str(ROOT / "tools" / "film"))
sys.path.insert(0, str(Path(__file__).resolve().parent))

import numpy as np
from scipy import signal

import music
import sfx
from common import SR, read_wav, write_wav, lufs, ffmpeg_exe, sosf, hp, lp, fade, make_reverb_ir, convolve_stereo
from audio_story_fx import place, pop_sound, chime

NAME = sys.argv[1] if len(sys.argv) > 1 else "q24_HA"
TL = json.loads((WORK / f"quiz_{NAME}_timeline.json").read_text())
EVS = json.loads((WORK / f"events_{NAME}.json").read_text())
ATM = json.loads((WORK / f"atmo_{NAME}.json").read_text())
TOTAL = TL["total"]
B = 60.0 / 133.0
N = int(round(TOTAL * SR))
NB = int(round(TOTAL / B))
TAIL = 3 * SR

# Akkorde (MIDI) und Bass je Segment (8 Schlaege)
CHORDS = [[52, 57, 60, 64, 67], [53, 57, 60, 64, 67], [52, 55, 59, 62, 67], [50, 55, 59, 62, 64]]
BASS = [33, 29, 36, 31]
ARP = [[64, 67, 69, 72], [65, 69, 72, 76], [64, 67, 71, 76], [62, 67, 71, 74]]
rng = np.random.default_rng(133)


def pad_note(m, dur):
    n = int(dur * SR)
    y = np.zeros(n)
    f = music.mtof(m)
    for k, det in enumerate((-0.07, 0.0, 0.07)):
        y += music.polyblep_saw(f * 2 ** (det / 12), n, phase0=rng.random())
    y /= 3
    return y


def adsr(n, a, r):
    e = np.ones(n)
    na, nr = int(a * SR), int(r * SR)
    e[:na] = np.linspace(0, 1, na) ** 1.5
    e[n - nr:] *= np.linspace(1, 0, nr) ** 1.5
    return e


def build_music():
    L = N + TAIL
    pad = np.zeros(L)
    bass = np.zeros(L)
    kick = np.zeros(L)
    hat = np.zeros((L, 2))
    arp = np.zeros((L, 2))
    nseg = NB // 8 + 1
    for s in range(nseg):
        t0 = s * 8 * B
        i0 = int(t0 * SR)
        if i0 >= L:
            break
        ch = CHORDS[s % 4]
        dur = 8 * B + 0.7
        n = min(int(dur * SR), L - i0)
        pc = np.zeros(n)
        for m in ch:
            pc += pad_note(m, dur)[:n]
        pc *= adsr(n, 0.35, 0.7)[:n] * 0.22
        pad[i0:i0 + n] += pc
        # Bass: Schlag 1 (lang) und Schlag 3,5 (kurz) je Takt
        for bar in range(2):
            for off, ln, g in ((0, 1.4, 1.0), (2.5, 0.8, 0.7)):
                tb = t0 + (bar * 4 + off) * B
                ib = int(tb * SR)
                nb = int(ln * B * SR)
                if ib + nb > L:
                    continue
                tt = np.arange(nb) / SR
                f = music.mtof(BASS[s % 4])
                y = np.sin(2 * np.pi * f * tt) + 0.25 * np.sin(2 * np.pi * 2 * f * tt)
                y *= adsr(nb, 0.01, 0.12)
                bass[ib:ib + nb] += y * 0.5 * g
        # Arpeggio in Achteln, jede zweite Note, abwechselnd links/rechts
        pat = ARP[s % 4]
        for k in range(16):
            if k % 4 == 1 or k % 4 == 3 and (s + k) % 3 == 0:
                continue
            ta = t0 + k * B / 2
            ia = int(ta * SR)
            note = pat[(k // 2 + (k % 2) * 2) % 4] + (12 if k % 8 == 7 else 0)
            x = music.fm_bell(float(music.mtof(note)), 1.1, 0.5, 0.6, kind="pluck")
            if ia + len(x) > L:
                continue
            p = 0.35 if k % 2 else -0.35
            arp[ia:ia + len(x), 0] += x * (0.5 - 0.3 * p)
            arp[ia:ia + len(x), 1] += x * (0.5 + 0.3 * p)
    # Puls: weicher Kick auf jedem Schlag (Schlag 1 etwas staerker), Hi-Hat auf Offbeats
    for k in range(NB + 1):
        t = k * B
        i = int(t * SR)
        nk = int(0.22 * SR)
        if i + nk > L:
            break
        tt = np.arange(nk) / SR
        fr = 48 + 70 * np.exp(-tt / 0.03)
        y = np.sin(2 * np.pi * np.cumsum(fr) / SR) * np.exp(-tt / 0.09)
        y[:int(0.002 * SR)] *= np.linspace(0, 1, int(0.002 * SR))
        kick[i:i + nk] += y * (0.55 if k % 4 == 0 else 0.4)
        th = t + B / 2
        ih = int(th * SR)
        nh = int(0.05 * SR)
        if ih + nh <= L:
            nz = rng.standard_normal(nh) * np.exp(-np.arange(nh) / SR / 0.012)
            nz = sosf(hp(7000, 2), nz)
            pn = 0.3 if k % 2 else -0.3
            hat[ih:ih + nh, 0] += nz * 0.10 * (1 - pn)
            hat[ih:ih + nh, 1] += nz * 0.10 * (1 + pn)
    pad = sosf(lp(1300, 2), pad)
    arp_echo = music.pingpong(arp, delay=B * 0.75, fb=0.36)
    ir = make_reverb_ir(rt60=2.4, predelay=0.02, damp_hz=5200, lowcut=160, seed=5, early=False)
    send = np.stack([pad, pad], axis=1) * 0.5 + arp * 0.8 + arp_echo * 0.5
    wet = convolve_stereo(send, ir)[:L]
    dry = np.stack([pad + bass + kick, pad + bass + kick], axis=1) + arp * 0.7 + arp_echo * 0.35 + hat
    x = dry + wet * 0.5
    x = sosf(hp(30, 2), x)
    x = np.tanh(x * 1.1) / 1.1
    # Schleife: Nachklang auf den Anfang legen, Anfang ohne Einblenden
    out = x[:N].copy()
    tail = x[N:N + TAIL]
    out[:len(tail)] += tail
    return out


def main():
    mus = build_music()
    mus *= 10 ** ((-16.0 - lufs(mus)) / 20)
    vo, _ = read_wav(WORK / f"quiz_{NAME}_voice.wav")
    vo = vo if vo.ndim == 1 else vo[:, 0]
    vo = np.pad(vo, (0, max(0, N - len(vo))))[:N]
    # Ducking
    e = np.sqrt(np.maximum(0, signal.fftconvolve(vo ** 2, np.ones(int(0.05 * SR)) / int(0.05 * SR), mode="same")))
    act = (e > 10 ** (-48 / 20)).astype(float)
    act = np.convolve(act, np.ones(int(0.25 * SR)) / int(0.25 * SR), mode="same")
    act = (act > 0.2).astype(float)
    a_att, a_rel = np.exp(-1 / (0.06 * SR)), np.exp(-1 / (0.45 * SR))
    env = np.empty(N)
    v = 0.0
    for i in range(N):
        x = act[i]
        v = a_att * v + (1 - a_att) * x if x > v else a_rel * v + (1 - a_rel) * x
        env[i] = v
    duck = 10 ** (-(9.0 * env) / 20)
    mix = np.zeros((N + 3 * SR, 2))
    mix[:N] += mus * (duck * 10 ** (-6.0 / 20))[:, None]
    # Effekte
    sf = np.zeros((N + 3 * SR, 2))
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
            place(sf, sfx.ui_tick(seed=int(t * 100) % 97), t, 0.16 * g)
        elif k == "chime":
            place(sf, chime(1318.5 if g > 0.7 else 1046.5), t, 0.34 * g)
        elif k == "sweep":
            place(sf, sfx.whoosh(1.4, "down", seed=5, bright=0.5), t, 0.18)
        elif k == "whip":
            place(sf, sfx.whoosh(0.5, "pass", seed=40 + int(t * 10) % 7, bright=0.9, pan=0.3 * (1 if int(t * 10) % 2 else -1)), t - 0.05, 0.2)
        elif k == "riser":
            place(sf, sfx.riser(1.8, seed=7), t, 0.2)
    import atmo_loops
    for a in ATM:
        t0, t1 = a["t0"], min(a["t1"], TOTAL)
        x = atmo_loops.bed(a["type"], t1 - t0 + 0.1)
        if x is None:
            continue
        x = fade(x, 0.5, 0.6)
        place(sf, x, t0, atmo_loops.LEVEL[a["type"]] * a["gain"] / 0.6)
    sf *= 0.6
    mix += sf
    print('LUFS Stimme %.1f  Musik(geduckt) %.1f  Effekte %.1f' % (lufs(vo), lufs(mix[:N] - sf[:N]), lufs(sf[:N])))
    mix[:N] += np.stack([vo, vo], axis=1)
    # Effekt-Nachklang (ueber das Ende hinaus) auf den Anfang legen: nahtlose Schleife
    tl = mix[N:]
    mix = mix[:N]
    mix[:len(tl)] += tl
    mix = sosf(hp(30, 2), mix)
    peak = np.max(np.abs(mix))
    mix *= 0.8 / peak if peak > 0.8 else 1.0
    raw = WORK / f"mix_raw_{NAME}.wav"
    write_wav(raw, mix)
    ff = ffmpeg_exe()
    TP = "-2.0"
    m = subprocess.run([ff, "-hide_banner", "-nostats", "-i", str(raw), "-af", f"loudnorm=I=-14:TP={TP}:LRA=11:print_format=json", "-f", "null", "-"],
                       capture_output=True, text=True).stderr
    js = json.loads(m[m.rindex("{"): m.rindex("}") + 1])
    flt = ("loudnorm=I=-14:TP=%s:LRA=11:measured_I=%s:measured_TP=%s:measured_LRA=%s:measured_thresh=%s:offset=%s:linear=true"
           % (TP, js["input_i"], js["input_tp"], js["input_lra"], js["input_thresh"], js["target_offset"]))
    out = WORK / f"audio_quiz_{NAME}.wav"
    m4a = WORK / f"audio_quiz_{NAME}.m4a"
    trim = 0.0
    for _ in range(4):                       # True Peak nach dem AAC-Kodieren messen, ggf. leiser (Ziel <= -1,6 dBTP)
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
