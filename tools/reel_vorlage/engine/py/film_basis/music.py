"""Synthesised background music for FPV KOBLENZ (no samples, no foreign recordings).

~72 bpm, D minor with added ninth. Layers: detuned band-limited saw pads (filter opens over time), slow FM bell /
pluck arpeggios with ping-pong echo, a soft low sine pulse, synthetic convolution reverb (generated impulse response).
Structure (seconds scale with --duration; chord grid stays on the bar): bare opening (meadow), build in the city/day,
peak in the night part (--night), long fade-out.

Usage: python music.py [--duration 50] [--night 33.3] [--out film/audio/music.wav]
"""
import argparse

import numpy as np
from scipy import signal

from common import (AUDIO, SR, bp, convolve_stereo, db, fade, hp, lp, lufs, make_reverb_ir, sosf, write_wav)

BPM = 72.0
BEAT = 60.0 / BPM
BAR = 4 * BEAT                      # 3.333 s
rng = np.random.default_rng(20261211)


def mtof(m):
    return 440.0 * 2 ** ((np.asarray(m, dtype=float) - 69) / 12.0)


# --- chord set (MIDI), two bars each ---
DM9 = [50, 57, 62, 64, 65]          # D3 A3 D4 E4 F4   Dm(add9)
BBM7 = [46, 53, 57, 62, 65]         # Bb2 F3 A3 D4 F4  Bbmaj7
BBM7S = [46, 53, 57, 62, 64, 69]    # + E (sharp 11) lifted
GM9 = [43, 55, 58, 62, 69]          # G2 G3 Bb3 D4 A4  Gm(add9)
AM11 = [45, 52, 55, 60, 62, 64]     # A2 E3 G3 C4 D4 E4 Am7(add11)
PROG = [DM9, BBM7, GM9, AM11, DM9, BBM7S, GM9, DM9]
ROOT = [38, 34, 31, 33, 38, 34, 31, 38]          # D2 Bb1 G1 A1 ... bass notes (low sine pulse)


def polyblep_saw(f, n, phase0=0.0, sr=SR):
    dt = f / sr
    ph = (phase0 + dt * np.arange(n)) % 1.0
    y = 2.0 * ph - 1.0
    t = ph / dt
    m1 = ph < dt
    y[m1] -= (t[m1] + t[m1] - t[m1] ** 2 - 1.0)
    m2 = ph > 1 - dt
    tt = (ph[m2] - 1.0) / dt
    y[m2] -= (tt * tt + tt + tt + 1.0)
    return y


def smooth(points, n_samples, sr=SR):
    """Piecewise-linear curve through [(t, v), ...] sampled per sample, smoothed."""
    ts = np.array([p[0] for p in points])
    vs = np.array([p[1] for p in points])
    t = np.arange(n_samples) / sr
    y = np.interp(t, ts, vs)
    k = int(0.4 * sr)
    w = np.hanning(k)
    w /= w.sum()
    return np.convolve(np.pad(y, (k, k), mode="edge"), w, mode="same")[k:-k]


def pad_layer(n, dur, sections):
    """Chord pads: returns stereo array (n,2) *before* filtering, plus brightness curve."""
    L = np.zeros(n)
    R = np.zeros(n)
    detL = np.array([-11, -4, 6]) / 1200.0
    detR = np.array([11, 4, -6]) / 1200.0
    nch = int(np.ceil(dur / (2 * BAR)))
    for ci in range(nch):
        chord = PROG[ci % len(PROG)] if ci < len(PROG) else PROG[-1]
        t0 = ci * 2 * BAR
        last = (t0 + 2 * BAR) >= dur - 1e-6 or ci == len(PROG) - 1
        hold = 2 * BAR if not last else max(dur - t0, 2 * BAR)
        rel = 2.2
        seg_n = int((hold + rel) * SR)
        s0 = int(t0 * SR)
        if s0 >= n:
            break
        seg_n = min(seg_n, n - s0)
        env = np.ones(seg_n)
        a = min(int(1.6 * SR), seg_n)           # slow swell (Vorlage: kurze Reste abfangen)
        env[:a] = 0.5 - 0.5 * np.cos(np.pi * np.arange(a) / a)
        r = int(rel * SR)
        h = int(hold * SR)
        if h < seg_n:
            env[h:h + r] *= 0.5 + 0.5 * np.cos(np.pi * np.arange(min(r, seg_n - h)) / r)
            env[h + r:] = 0
        segL = np.zeros(seg_n)
        segR = np.zeros(seg_n)
        for k, note in enumerate(chord):
            f = mtof(note)
            g = 1.0 if note < 55 else 0.8
            for d in detL:
                segL += g * polyblep_saw(f * (1 + d), seg_n, rng.random())
            for d in detR:
                segR += g * polyblep_saw(f * (1 + d), seg_n, rng.random())
            # pan spreading of single notes
            pan = (k - (len(chord) - 1) / 2) / max(1, len(chord)) * 0.5
            if pan > 0:
                segL *= 1 - 0.0
        L[s0:s0 + seg_n] += segL * env / (3 * len(chord)) * 1.6
        R[s0:s0 + seg_n] += segR * env / (3 * len(chord)) * 1.6
    return np.stack([L, R], axis=1)


def brightness(n, dur, night):
    """0..1 filter-opening curve."""
    return smooth([(0, 0.05), (4.5, 0.12), (8, 0.35), (19, 0.62), (night - 1, 0.85), (night + 4, 1.0),
                   (dur - 9, 0.75), (dur - 3, 0.3), (dur, 0.2)], n)


def tv_lowpass(x, b):
    """Time-varying low-pass by crossfading four fixed filters (cutoffs 450/1000/2200/4800 Hz)."""
    cuts = [450, 1000, 2200, 4800]
    outs = [signal.sosfilt(signal.butter(2, c, "lowpass", fs=SR, output="sos"), x, axis=0) for c in cuts]
    pos = np.clip(b, 0, 1) * 3.0
    y = np.zeros_like(x)
    for i in range(4):
        w = np.clip(1 - np.abs(pos - i), 0, 1)
        y += outs[i] * w[:, None]
    return y


def fm_bell(f, dur, vel=1.0, bright=1.0, kind="bell"):
    n = int(dur * SR)
    t = np.arange(n) / SR
    if kind == "bell":
        ratio, idx0, idt, ad = 3.5, 2.2 * bright, 0.30, 1.1
    else:  # pluck: harmonic ratio, quick decaying index
        ratio, idx0, idt, ad = 2.0, 1.6 * bright, 0.12, 0.55
    idx = idx0 * np.exp(-t / idt)
    y = np.sin(2 * np.pi * f * t + idx * np.sin(2 * np.pi * f * ratio * t))
    if kind == "bell":
        y += 0.25 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t / 0.5)     # inharmonic partial
        y += 0.12 * np.sin(2 * np.pi * f * 5.4 * t) * np.exp(-t / 0.25)
    env = np.exp(-t / ad)
    att = int(0.003 * SR)
    env[:att] *= np.linspace(0, 1, att)
    return y * env * vel


def arp_layer(n, dur, night, sections):
    """Slow arpeggios. Returns (dry stereo, send stereo). sections: dict of density curves in 8th-note steps."""
    out = np.zeros((n, 2))
    eighth = BEAT / 2
    steps = int(dur / eighth)
    for s in range(steps):
        t = s * eighth
        ci = min(int(t // (2 * BAR)), len(PROG) - 1)
        chord = PROG[ci]
        pcs = sorted({(m % 12) for m in chord})
        notes = []
        for pc in pcs:
            m = 72 + ((pc - 72) % 12)           # C5..B5
            notes.append(m)
        notes = sorted(notes)
        seq = notes + notes[-2:0:-1]            # up and back
        pos = s % len(seq)
        d = sections(t)
        # d = probability/density in 0..1 ; deterministic gating pattern
        gate = ((s * 7 + ci * 3) % 11) / 11.0
        if gate >= d:
            continue
        note = seq[pos]
        oct_up = 12 if (d > 0.8 and s % 4 == 2) else 0
        kind = "bell" if (s % 3 != 1) else "pluck"
        vel = 0.5 + 0.5 * d
        y = fm_bell(mtof(note + oct_up), 3.2, vel=vel * (0.9 if kind == "bell" else 0.7), kind=kind, bright=0.6 + 0.6 * d)
        pan = np.sin(s * 1.7) * 0.6
        gl, gr = np.sqrt(0.5 * (1 - pan)), np.sqrt(0.5 * (1 + pan))
        i0 = int(t * SR)
        m = min(len(y), n - i0)
        if m <= 0:
            break
        out[i0:i0 + m, 0] += y[:m] * gl
        out[i0:i0 + m, 1] += y[:m] * gr
    return out


def pulse_layer(n, dur, night):
    """Low sine heartbeat: beats 1 and 3 strong, 2 and 4 faint, in the build/night parts; plus long sub drone."""
    out = np.zeros(n)
    beat_idx = 0
    t = 0.0
    while t < dur:
        ci = min(int(t // (2 * BAR)), len(PROG) - 1)
        f = mtof(ROOT[ci]) if ROOT[ci] >= 33 else mtof(ROOT[ci] + 12)
        pos = beat_idx % 4
        amp = {0: 1.0, 1: 0.0, 2: 0.55, 3: 0.0}[pos]
        if t > night - 0.1 and pos in (1, 3):
            amp = 0.28
        if amp > 0:
            m = int(1.2 * SR)
            tt = np.arange(m) / SR
            fe = f * (1 + 1.0 * np.exp(-tt / 0.03))                    # little pitch drop = soft thump
            ph = 2 * np.pi * np.cumsum(fe) / SR
            y = (np.sin(ph) + 0.35 * np.sin(2 * ph)) * np.exp(-tt / 0.38)
            y[: int(0.004 * SR)] *= np.linspace(0, 1, int(0.004 * SR))
            i0 = int(t * SR)
            mm = min(m, n - i0)
            if mm > 0:
                out[i0:i0 + mm] += y[:mm] * amp
        beat_idx += 1
        t += BEAT
    return out


def drone_layer(n, dur):
    t = np.arange(n) / SR
    out = np.zeros(n)
    for ci in range(int(np.ceil(dur / (2 * BAR)))):
        c = min(ci, len(PROG) - 1)
        f = mtof(ROOT[c]) * (2 if ROOT[c] < 33 else 1)
        i0 = int(ci * 2 * BAR * SR)
        m = min(int((2 * BAR + 2.5) * SR), n - i0)
        if m <= 0:
            break
        tt = np.arange(m) / SR
        env = np.minimum(1, tt / 1.5) * np.where(tt < 2 * BAR, 1, 0.5 + 0.5 * np.cos(np.pi * np.clip((tt - 2 * BAR) / 2.5, 0, 1)))
        out[i0:i0 + m] += (np.sin(2 * np.pi * f * tt) + 0.2 * np.sin(4 * np.pi * f * tt)) * env
    return out


def pingpong(x, delay=BEAT * 0.75, fb=0.38, sr=SR, taps=5):
    """Dotted eighth ping-pong echo, darker each repeat."""
    d = int(delay * sr)
    y = np.zeros((len(x) + d * taps, 2))
    cur = x.copy()
    for k in range(1, taps + 1):
        cur = sosf(lp(3200 / (1 + 0.25 * k), 1), cur) * fb
        sw = cur[:, ::-1] if k % 2 else cur
        y[d * k:d * k + len(x)] += sw
    return y[:len(x)]


def build(dur=50.0, night=33.3):
    n = int(dur * SR)
    # density of arpeggio over time (0..1)
    def dens(t):
        if t < 1.5:
            return 0.0
        if t < 5:
            return 0.10                 # meadow: one note in a while
        if t < 19:
            return 0.22 + 0.16 * (t - 5) / 14
        if t < night:
            return 0.45 + 0.2 * (t - 19) / max(1, night - 19)
        if t < dur - 5.5:
            return 0.85
        return max(0.0, 0.5 - 0.5 * (t - (dur - 5.5)) / 5.5)  # thinning out
    pad = pad_layer(n, dur, None)
    b = brightness(n, dur, night)
    pad = tv_lowpass(pad, b)
    # level of the pad over the film
    padlev = smooth([(0, 0.25), (5, 0.45), (19, 0.7), (night, 1.0), (dur - 7, 0.85), (dur, 0.0)], n)
    padlev = padlev * (1 - 0 * padlev)
    pad = pad * padlev[:, None]
    # light sidechain pumping in the pulse parts
    pulse_amt = smooth([(0, 0), (8, 0), (11, 0.12), (night, 0.18), (dur - 8, 0.1), (dur - 3, 0)], n)
    tt = (np.arange(n) / SR) % BEAT
    pump = 1 - pulse_amt * np.exp(-tt / 0.22)
    pad = pad * pump[:, None]
    arp = arp_layer(n, dur, night, dens)
    arp_echo = pingpong(arp)
    pulse = pulse_layer(n, dur, night)
    pulse_gain = smooth([(0, 0), (7.5, 0), (10.5, 0.38), (night, 0.55), (night + 7, 0.6), (dur - 7, 0.3), (dur - 2, 0)], n)
    pulse = pulse * pulse_gain
    drone = drone_layer(n, dur) * smooth([(0, 0.35), (6, 0.25), (night, 0.3), (dur - 4, 0.15), (dur, 0)], n)
    # dry mix
    dry = pad * 0.95 + arp * 0.42 + arp_echo * 0.30
    low = np.stack([pulse + drone * 0.5, pulse + drone * 0.5], axis=1) * 1.5
    # reverb send
    ir = make_reverb_ir(rt60=4.2, predelay=0.03, damp_hz=5200, lowcut=150, seed=3, early=False)
    send = pad * 0.5 + arp * 0.9 + arp_echo * 0.6
    wet = convolve_stereo(send, ir)
    wet = wet[:n + int(2.5 * SR)]
    full = np.zeros((len(wet), 2))
    full[:n] += dry + low
    full += wet * 0.55
    x = full
    x = sosf(hp(32, 2), x)
    # master fades: slow start, long end
    total = int(dur * SR)
    x = x[:total + int(1.0 * SR)]
    x = fade(x, 0.8, 0.0)
    fo = int(5.5 * SR)
    g = np.ones(len(x))
    s_end = total
    g[s_end - fo:s_end] = 0.5 + 0.5 * np.cos(np.pi * np.arange(fo) / fo)
    g[s_end:] = 0
    x = x * g[:, None]
    x = x[:total]
    # gentle tape-like saturation (keeps peaks round) and loudness target
    x = np.tanh(x * 1.15) / 1.15
    cur = lufs(x)
    x *= 10 ** ((-16.0 - cur) / 20)
    pk = np.max(np.abs(x))
    if pk > 0.85:
        x *= 0.85 / pk
    return x


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--duration", type=float, default=50.0)
    ap.add_argument("--night", type=float, default=33.3)
    ap.add_argument("--out", default=str(AUDIO / "music.wav"))
    a = ap.parse_args()
    x = build(a.duration, a.night)
    write_wav(a.out, x)
    print("music", a.out, "dur %.1f s  lufs %.1f  peak %.1f dBFS" % (len(x) / SR, lufs(x), db(np.max(np.abs(x)))))


if __name__ == "__main__":
    main()
