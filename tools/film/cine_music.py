"""Synthesised music for the cinematic film FPV_Koblenz_Cinematic (no samples, no foreign recordings).

120 bpm (beat = 0.5 s = 15 frames at 30 fps, bar = 2 s = 60 frames), D minor. All section borders are on bars, so the
edit can cut on the beat. Structure (seconds; see docs/film/STORYBOARD_CINE.md):
   0 -  6  cold open: sub drone, single bell hits, reversed swell
   6 - 10  pad enters, slow bell arpeggio
  10 - 14  soft kick, rim ticks, pulse
  14 - 18  build: snare roll (8th -> 16th -> 32nd), filter opens, last beat empty
  18 - 28  DROP (whoop line): kick every beat, clap on 2/4, hats, offbeat bass, plucked 8th arpeggio
  28 - 30  half-time break (slow motion)
  30 - 36  return, strongest part, 16th hats and fills, crash at 36
  36 - 46  night, calm: pads + sparse bells + sub heartbeat, no drums
  46 - 50  swell towards the title
  50 - end title impact, resolved Dm9, bells, long fade
Usage: python cine_music.py [--duration 56] [--out film/audio/cine/music.wav]
"""
import argparse

import numpy as np
from scipy import signal

from common import AUDIO, SR, bp, convolve_stereo, db, fade, hp, lp, lufs, make_reverb_ir, sosf, write_wav
from music import fm_bell, mtof, pingpong, polyblep_saw, smooth, tv_lowpass

BPM = 120.0
BEAT = 60.0 / BPM          # 0.5 s
BAR = 4 * BEAT             # 2.0 s

# section borders in seconds (all multiples of the bar)
SEC = dict(pad=6.0, kick=10.0, build=14.0, drop=18.0, brk=28.0, ret=30.0, night=36.0, swell=46.0, title=50.0)

# chords per bar (MIDI), four-bar cycle: Dm9 | Bbmaj7 | Gm9 | Am11
DM9 = [50, 57, 62, 64, 65]
BBM7 = [46, 53, 57, 62, 65]
GM9 = [43, 55, 58, 62, 69]
AM11 = [45, 52, 55, 60, 62, 64]
CYCLE = [DM9, BBM7, GM9, AM11]
ROOTS = [38, 34, 31, 33]           # D2 Bb1 G1 A1
rng = np.random.default_rng(20261212)


def nz(n):
    return rng.standard_normal(n)


# ---------------------------------------------------------------------------------------------------- drums
def kick(vel=1.0, dur=0.42):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = 46 + 110 * np.exp(-t / 0.035)
    y = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.20)
    y += 0.35 * sosf(bp(1200, 5000, 1), nz(n)) * np.exp(-t / 0.006)
    return np.tanh(y * 1.4) * vel


def snare(vel=1.0, dur=0.35):
    n = int(dur * SR)
    t = np.arange(n) / SR
    y = sosf(bp(1700, 8000, 1), nz(n)) * np.exp(-t / 0.10) * 0.8
    y += np.sin(2 * np.pi * 185 * t) * np.exp(-t / 0.05) * 0.6
    return y * vel


def clap(vel=1.0, dur=0.4):
    n = int(dur * SR)
    t = np.arange(n) / SR
    env = np.zeros(n)
    for d in (0.0, 0.011, 0.023):
        m = (t >= d)
        env[m] += np.exp(-(t[m] - d) / 0.012) * 0.7
    env += np.exp(-t / 0.11) * 0.45
    y = sosf(bp(900, 4200, 1), nz(n)) * env
    return y * vel


def hat(vel=1.0, open_=False):
    dur = 0.22 if open_ else 0.06
    n = int(dur * SR)
    t = np.arange(n) / SR
    y = sosf(hp(7000, 2), nz(n)) * np.exp(-t / (0.07 if open_ else 0.018))
    return y * vel * 0.5


def rim(vel=1.0):
    n = int(0.05 * SR)
    t = np.arange(n) / SR
    y = (np.sin(2 * np.pi * 1650 * t) + 0.5 * np.sin(2 * np.pi * 2450 * t)) * np.exp(-t / 0.008)
    return y * vel * 0.4


def put(buf, x, t, g=1.0, pan=0.0):
    i0 = int(round(t * SR))
    if i0 < 0 or i0 >= len(buf):
        return
    m = min(len(x), len(buf) - i0)
    l = np.sqrt(0.5 * (1 - pan))
    r = np.sqrt(0.5 * (1 + pan))
    buf[i0:i0 + m, 0] += x[:m] * g * l * 1.414
    buf[i0:i0 + m, 1] += x[:m] * g * r * 1.414


# ---------------------------------------------------------------------------------------------------- tonal
def pad_note(m, dur, detune=0.0):
    f = mtof(m)
    n = int(dur * SR)
    y = np.zeros((n, 2))
    for k, (dt, pn) in enumerate(((-0.11, -0.5), (0.0, 0.0), (0.10, 0.5))):
        ph0 = rng.random()
        s = polyblep_saw(f * 2 ** ((dt + detune) / 12.0), n, ph0)
        y[:, 0] += s * np.sqrt(0.5 * (1 - pn))
        y[:, 1] += s * np.sqrt(0.5 * (1 + pn))
    return y * 0.06


def pad_layer(n, dur):
    out = np.zeros((n, 2))
    nb = int(np.ceil(dur / BAR))
    for b in range(nb):
        t0 = b * BAR
        ch = CYCLE[b % 4]
        d = BAR + 0.7
        for m in ch:
            y = pad_note(m, d)
            y = fade(y, 0.55, 0.9)
            i0 = int(t0 * SR)
            mm = min(len(y), n - i0)
            if mm > 0:
                out[i0:i0 + mm] += y[:mm]
    return out


def sub_note(m, dur, vel=1.0, glide=0.0):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = mtof(m) * np.ones(n)
    y = np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.25 * np.sin(4 * np.pi * np.cumsum(f) / SR)
    env = np.minimum(1.0, t / 0.004) * np.exp(-t / (dur * 0.7))
    return y * env * vel


def bass_stab(m, dur=0.22, vel=1.0):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = mtof(m)
    y = polyblep_saw(f, n) * 0.6 + np.sin(2 * np.pi * f * t) * 0.8
    y = sosf(lp(300, 2), y) * 0.7 + sosf(lp(900, 2), y) * 0.5 * np.exp(-t / 0.05)
    env = np.minimum(1.0, t / 0.003) * np.exp(-t / 0.13)
    return y * env * vel


def arp_notes(chord, up=True):
    notes = [m + 12 for m in chord] + [chord[1] + 24, chord[2] + 24]
    notes = sorted(set(notes))
    return notes if up else notes[::-1]


def swell_reverse(dur, seed=1):
    """Reversed cymbal-like noise swell."""
    n = int(dur * SR)
    u = np.linspace(0, 1, n)
    x = sosf(hp(1800, 2), nz(n)) * (u ** 3)
    x = x + sosf(bp(200, 900, 1), nz(n)) * (u ** 2) * 0.5
    return fade(x / (np.std(x) + 1e-9) * 0.08, 0.01, 0.0)


def build(dur=56.0):
    n = int(dur * SR)
    S = SEC
    T = lambda t: int(t * SR)
    # ---------------- layers (stereo, dry)
    pad = pad_layer(n, dur)
    bright = smooth([(0, 0.05), (S["pad"], 0.2), (S["kick"], 0.35), (S["build"], 0.45), (S["drop"] - 0.5, 0.95),
                     (S["drop"], 1.0), (S["night"] - 0.5, 1.0), (S["night"] + 1.5, 0.30), (S["swell"], 0.45),
                     (S["title"], 0.9), (dur - 3, 0.35), (dur, 0.1)], n)
    pad = tv_lowpass(pad, bright)
    padlev = smooth([(0, 0.0), (S["pad"] - 1, 0.0), (S["pad"] + 1, 0.55), (S["build"], 0.8), (S["drop"], 0.7),
                     (S["brk"], 0.9), (S["ret"], 0.7), (S["night"] - 0.2, 0.7), (S["night"] + 1.0, 1.0),
                     (S["swell"], 1.0), (S["title"], 1.1), (dur - 5, 0.9), (dur, 0.0)], n)
    pad = pad * padlev[:, None]
    # sidechain pump from kicks in the drive parts
    tt = (np.arange(n) / SR) % BEAT
    pump_amt = smooth([(0, 0), (S["kick"] - 0.2, 0), (S["kick"], 0.12), (S["drop"], 0.4), (S["brk"] - 0.2, 0.4),
                       (S["brk"], 0.0), (S["ret"] - 0.2, 0.0), (S["ret"], 0.45), (S["night"] - 0.2, 0.45), (S["night"], 0)], n)
    pad = pad * (1 - pump_amt * np.exp(-tt / 0.13))[:, None]

    bells = np.zeros((n, 2))
    plucks = np.zeros((n, 2))
    drums = np.zeros((n, 2))
    low = np.zeros((n, 2))

    nbars = int(dur // BAR)
    for b in range(nbars):
        t0 = b * BAR
        ch = CYCLE[b % 4]
        root = ROOTS[b % 4]
        an = arp_notes(ch)
        # ---- cold open: single bells on bar 1 of each pair
        if t0 < S["pad"]:
            if b in (0, 2):
                put(bells, fm_bell(mtof(ch[3] + 12), 4.0, 0.55, 0.8), t0 + 0.0, 0.4, -0.2)
            if b == 1:
                put(bells, fm_bell(mtof(ch[2] + 24), 3.5, 0.45, 0.8), t0 + BEAT, 0.35, 0.3)
        # ---- slow bell arpeggio from the pad entry
        elif t0 < S["build"]:
            for k in range(4):
                m = an[(k * 2 + b) % len(an)]
                put(bells, fm_bell(mtof(m), 2.4, 0.5, 0.9), t0 + k * BEAT, 0.34, (-0.35 if k % 2 else 0.35))
        # ---- building + drop + return: plucked 8th arpeggio
        elif t0 < S["brk"] or (S["ret"] <= t0 < S["night"]):
            gain = 0.30 if t0 < S["drop"] else 0.36
            for k in range(8):
                m = an[(k * 3 + b) % len(an)] + (12 if k % 4 == 3 else 0)
                put(plucks, fm_bell(mtof(m), 0.7, 0.55, 1.1, kind="pluck"), t0 + k * BEAT / 2, gain, (k % 2) * 0.7 - 0.35)
        elif S["brk"] <= t0 < S["ret"]:
            m = an[b % len(an)]
            put(bells, fm_bell(mtof(m + 12), 3.0, 0.6, 0.9), t0 + 0.0, 0.4, 0.0)
            put(bells, fm_bell(mtof(an[(b + 2) % len(an)] + 12), 3.0, 0.5, 0.9), t0 + BEAT * 2, 0.35, 0.3)
        # ---- night: sparse long bells
        elif S["night"] <= t0 < S["swell"]:
            k = (b - int(S["night"] / BAR)) % 4
            for j, kk in enumerate((0, 2)):
                if (k + j) % 2 == 0 or kk == 0:
                    m = an[(b + kk) % len(an)] + 12
                    put(bells, fm_bell(mtof(m), 4.5, 0.5, 0.7), t0 + kk * BEAT + (0.0 if kk == 0 else 0.0), 0.33,
                        -0.4 if (b + kk) % 2 else 0.4)
        # ---- swell + title + ending
        elif S["swell"] <= t0 < S["title"]:
            for k in range(4):
                m = an[(k + b) % len(an)]
                put(bells, fm_bell(mtof(m), 3.0, 0.4 + 0.07 * (t0 - S["swell"]), 0.9), t0 + k * BEAT, 0.34, -0.3 if k % 2 else 0.3)
        else:
            if b == int(S["title"] / BAR):
                put(bells, fm_bell(mtof(74), 7.0, 0.7, 0.9), t0 + 0.0, 0.5, 0.0)
                put(bells, fm_bell(mtof(69), 7.0, 0.5, 0.8), t0 + BEAT, 0.4, -0.3)
            elif b % 2 == 1:
                put(bells, fm_bell(mtof(an[b % len(an)] + 12), 5.0, 0.4, 0.8), t0 + 0.0, 0.30, 0.25 * (-1) ** b)

        # ---- low end
        if t0 < S["pad"]:
            if b == 0:
                put(low, sub_note(38, 6.5, 0.7), 0.0, 0.28)
        if S["kick"] <= t0 < S["build"]:
            put(low, sub_note(root + 12, BEAT * 1.6, 0.55), t0, 0.5)
            put(low, sub_note(root + 12, BEAT * 1.6, 0.45), t0 + 2 * BEAT, 0.4)
        if S["night"] <= t0 < S["swell"]:
            for kk in (0, 2):
                put(low, sub_note(root + 12, BEAT * 1.8, 0.35), t0 + kk * BEAT, 0.5)
        if S["swell"] <= t0 < S["title"]:
            put(low, sub_note(root + 12, BAR, 0.5 + 0.1 * (t0 - S["swell"])), t0, 0.55)
        if t0 >= S["title"]:
            if b == int(S["title"] / BAR):
                put(low, sub_note(38, BAR * 2, 0.8), t0, 0.7)
        # ---- drums
        in_drop = (S["drop"] <= t0 < S["brk"]) or (S["ret"] <= t0 < S["night"])
        if S["kick"] <= t0 < S["build"]:
            put(drums, kick(0.8), t0, 0.7)
            put(drums, kick(0.6), t0 + 2 * BEAT, 0.6)
            for k in range(4):
                put(drums, rim(0.5), t0 + k * BEAT + BEAT / 2, 0.5, 0.4 * (-1) ** k)
        if S["build"] <= t0 < S["drop"]:
            for k in range(4):
                put(drums, kick(0.75), t0 + k * BEAT, 0.6)
            sb = (b - int(S["build"] / BAR))
            if sb == 0:      # 8th snares
                for k in range(8):
                    put(drums, snare(0.3 + 0.08 * k), t0 + k * BEAT / 2, 0.45)

        if in_drop:
            for k in range(4):
                put(drums, kick(1.0), t0 + k * BEAT, 0.9)
            put(drums, clap(0.9), t0 + BEAT, 0.5)
            put(drums, clap(1.0), t0 + 3 * BEAT, 0.5)
            put(drums, snare(0.35), t0 + BEAT, 0.35)
            put(drums, snare(0.40), t0 + 3 * BEAT, 0.35)
            fast = t0 >= S["ret"]
            for k in range(16 if fast else 8):
                step = BEAT / (4 if fast else 2)
                v = 0.55 + 0.35 * ((k % (4 if fast else 2)) == (2 if fast else 1))
                put(drums, hat(v), t0 + k * step, 0.5, 0.35 if k % 2 else -0.35)
            put(drums, hat(1.0, True), t0 + 3.5 * BEAT, 0.45)
            # offbeat bass
            for k in range(4):
                put(low, bass_stab(root + 12 if k % 2 else root, 0.24, 0.9), t0 + k * BEAT + BEAT / 2, 0.8)
            put(low, sub_note(root, BEAT * 0.45, 0.8), t0, 0.6)
            put(low, sub_note(root, BEAT * 0.45, 0.7), t0 + 2 * BEAT, 0.5)
            # fills at phrase ends
            if (b + 1) % 4 == 0 and t0 + BAR < S["night"] - 0.1 and t0 + BAR != S["brk"]:
                for k in range(4):
                    put(drums, snare(0.5 + 0.12 * k), t0 + 1.5 + k * BEAT / 4, 0.4)
        if S["brk"] <= t0 < S["ret"]:
            put(drums, kick(0.7), t0, 0.5)
            put(low, sub_note(root, BAR * 0.9, 0.7), t0, 0.7)
            for k in range(4):
                put(drums, rim(0.6), t0 + k * BEAT, 0.5, 0.3 * (-1) ** k)

    # 32nd-note snare roll in the last half bar before the drop, finishing 0.25 s before the drop
    tb = SEC["drop"] - BAR
    for k in range(12):
        put(drums, snare(0.35 + 0.05 * k), tb + k * BEAT / 4, 0.5)
    for k in range(4):
        put(drums, snare(0.8 + 0.05 * k), tb + 1.5 + k * BEAT / 8, 0.5)
    # crash at the end of the return section / start of the night
    cr = sosf(hp(3000, 2), nz(int(3.5 * SR))) * np.exp(-np.arange(int(3.5 * SR)) / SR / 0.9) * 0.35
    put(drums, cr, S["night"] - 0.02, 0.5)
    put(drums, cr, S["drop"], 0.4)
    # reversed swells before drop and before the title
    put(plucks, swell_reverse(BAR * 2), S["drop"] - 4.0, 1.0)
    put(plucks, swell_reverse(BAR * 2), S["title"] - 4.0, 0.9)
    put(plucks, swell_reverse(3.0), S["pad"] - 3.0, 0.7)

    # ---------------- buses
    dry = pad * 0.9 + bells * 0.55 + plucks * 0.9
    echo = pingpong(bells + plucks, delay=BEAT * 0.75, fb=0.38)
    ir = make_reverb_ir(rt60=4.6, predelay=0.03, damp_hz=5200, lowcut=150, seed=12, early=False)
    send = pad * 0.45 + bells * 0.95 + plucks * 0.8 + echo * 0.5
    wet = convolve_stereo(send, ir)[: n + int(3 * SR)]
    room = make_reverb_ir(rt60=0.5, predelay=0.004, damp_hz=7000, lowcut=250, seed=13, early=True)
    dwet = convolve_stereo(drums, room)[: n + int(1 * SR)]
    full = np.zeros((len(wet), 2))
    full[:n] += dry + echo * 0.32 + drums * 0.62 + low * 1.0
    full += wet * 0.55
    full[: len(dwet)] += dwet * 0.12
    x = sosf(hp(30, 2), full)
    total = int(dur * SR)
    x = x[:total]
    # tail: music fades out over the last 5 s
    x = fade(x, 0.0, 5.0)
    x = np.tanh(x * 1.1) / 1.1
    cur = lufs(x)
    x *= 10 ** ((-15.0 - cur) / 20)
    pk = np.max(np.abs(x))
    if pk > 0.7:
        x *= 0.7 / pk
    return x


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--duration", type=float, default=56.0)
    ap.add_argument("--out", default=str(AUDIO / "cine" / "music.wav"))
    a = ap.parse_args()
    from pathlib import Path
    Path(a.out).parent.mkdir(parents=True, exist_ok=True)
    x = build(a.duration)
    write_wav(a.out, x)
    print("cine music", a.out, "dur %.1f s  lufs %.1f  peak %.1f dBFS" % (len(x) / SR, lufs(x), db(np.max(np.abs(x)))))


if __name__ == "__main__":
    main()
