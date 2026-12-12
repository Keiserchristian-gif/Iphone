"""Extra synthesised sound effects for the cinematic film (Doppler fly-bys, dynamic propeller, mast pass, slow-motion
hits). Reuses the effect bank of sfx.py (whooshes, riser, impact, wind, water, city night, cable car loops).

Usage: python cine_sfx.py            -> film/audio/cine/sfx/*.wav  (+ base bank in film/audio/sfx if missing)
"""
import sys

import numpy as np

import sfx as base
from common import AUDIO, SR, bp, db, fade, hp, lp, sosf, write_wav

OUT = AUDIO / "cine" / "sfx"
rngs = base.rngs


def doppler_pass(dur=2.4, base_f=540.0, whine_f=5200.0, v=14.0, d_min=1.2, direction=1, seed=61, closest=0.5):
    """Tiny quad flying past the listener: observed pitch falls, level peaks at closest approach, pans across.
    f_obs = f / (1 + v_r / c) with v_r the radial speed (positive = receding)."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    c = 343.0
    t0 = dur * closest
    x = direction * v * (t - t0)                       # lateral position along the track (m)
    r = np.sqrt(x * x + d_min * d_min)
    vr = 2.5 * direction * v * (x / r)                 # radial speed; x2.5 exaggerated for the cinematic effect
    f_scale = 1.0 / (1.0 + vr / c)
    jit = 1 + 0.02 * np.sin(2 * np.pi * 3.1 * t) + 0.01 * np.sin(2 * np.pi * 7.7 * t + 1)
    ph = 2 * np.pi * np.cumsum(base_f * f_scale * jit) / SR
    y = np.zeros(n)
    for h, a in [(1, 1.0), (2, 0.6), (3, 0.5), (4, 0.28), (5, 0.2), (6, 0.12)]:
        y += a * np.sin(h * ph)
    y *= 1 + 0.25 * np.sin(0.5 * ph)
    phw = 2 * np.pi * np.cumsum(whine_f * f_scale * jit) / SR
    y = y * 0.5 + 0.2 * np.sin(phw) + 0.08 * np.sin(1.5 * phw)
    air = sosf(bp(400, 6000, 1), rngs(seed).standard_normal(n)) * 0.25
    y += air
    gain = (d_min / r) ** 1.0                          # inverse distance
    y = y * gain
    # air absorption: darker when far
    far = sosf(lp(2500, 1), y)
    w = np.clip((r - d_min) / 8.0, 0, 1)
    y = y * (1 - w) + far * w
    pan = np.clip(x / 6.0, -1, 1)
    l = np.sqrt(0.5 * (1 - pan))
    rr = np.sqrt(0.5 * (1 + pan))
    st = np.stack([y * l, y * rr], axis=1) * 1.414
    st = sosf(hp(80, 2), st)
    return base.norm_peak(fade(st, 0.05, 0.2), -6.0)


def prop_dynamic(dur, pitch, kind="whoop", seed=62):
    """Propeller drone following a pitch multiplier curve. pitch: array of (t_s, factor) points."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    pts = np.array(pitch, dtype=float)
    pf = np.interp(t, pts[:, 0], pts[:, 1])
    k = int(0.12 * SR)
    pf = np.convolve(np.pad(pf, (k, k), mode="edge"), np.hanning(k) / np.hanning(k).sum(), mode="same")[k:-k]
    if kind == "whoop":
        bf, wf, g = 540.0, 5200.0, 0.35
    else:
        bf, wf, g = 255.0, 2300.0, 0.5
    mod = (1 + 0.04 * np.sin(2 * np.pi * 0.6 * t) + 0.02 * np.sin(2 * np.pi * 1.9 * t + 1.0)) * pf
    ph = 2 * np.pi * np.cumsum(bf * mod) / SR
    y = np.zeros(n)
    for h, a in [(1, 1.0), (2, 0.6), (3, 0.5), (4, 0.28), (5, 0.2), (6, 0.12), (8, 0.06)]:
        y += a * np.sin(h * ph)
    y *= 1 + 0.25 * np.sin(0.5 * ph)
    phw = 2 * np.pi * np.cumsum(wf * mod) / SR
    whine = np.sin(phw) * 0.18 + 0.07 * np.sin(1.5 * phw)
    air = base.shaped_noise(n, lambda ff: base.pink(ff) * (ff > 150) * (1 / (1 + (ff / 4500) ** 2)), seed) * g * 0.35
    air2 = base.shaped_noise(n, lambda ff: base.pink(ff) * (ff > 150) * (1 / (1 + (ff / 4500) ** 2)), seed + 50) * g * 0.35
    L = y * 0.5 + whine + air
    R = np.roll(y, 23) * 0.5 * 0.95 + np.roll(whine, 23) + air2
    st = sosf(hp(90, 2), np.stack([L, R], axis=1))
    return base.norm_peak(st, -6.0)


def mast_pass(dur=1.6, seed=63):
    """Cable car pylon passing close: sheave-train clatter, creak, thump, air rush."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    r = rngs(seed)
    y = np.zeros(n)
    c0 = int(0.45 * dur * SR)
    for k in range(7):                                  # roller train: clack clack clack
        i0 = c0 + int((k * 0.055 - 0.1) * SR)
        m = int(0.14 * SR)
        tt = np.arange(m) / SR
        burst = sosf(bp(600, 3500, 2), r.standard_normal(m)) * np.exp(-tt / 0.03)
        thump = np.sin(2 * np.pi * 82 * tt) * np.exp(-tt / 0.07) * 0.8
        a = [0.5, 0.8, 1.0, 0.9, 0.7, 0.5, 0.35][k]
        if 0 <= i0 and i0 + m < n:
            y[i0:i0 + m] += (burst + thump) * a
    # air rush and low whump when the pylon crosses the frame
    env = np.exp(-((t - 0.45 * dur) / 0.16) ** 2)
    rush = base.sweep_bandpass(r.standard_normal(n), 300, 4500, q=1.0, curve=lambda u: u ** 1.2) * env
    whump = np.sin(2 * np.pi * 52 * t) * np.exp(-((t - 0.45 * dur) / 0.1) ** 2) * 1.5
    y = y * 0.9 + rush * 1.4 + whump
    # steel creak
    f = 700 + 180 * np.sin(2 * np.pi * 5 * t)
    creak = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-((t - 0.55 * dur) / 0.3) ** 2) * 0.05
    y = y + creak
    pan = np.linspace(-0.5, 0.5, n)
    st = base.pan_stereo(y / (np.std(y) + 1e-9) * 0.2, pan)
    return base.norm_peak(fade(st, 0.004, 0.2), -3.0)


def cabin_pass(dur=4.0, seed=64):
    """Gondola cabin gliding by: hum + wheel clatter + gentle creak, slow Doppler on the hum."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    c0 = 0.5 * dur
    x = 6.0 * (t - c0)
    r = np.sqrt(x * x + 4.0)
    vr = 6.0 * x / r
    fs = 1 / (1 + vr / 343.0)
    hum = np.zeros(n)
    ph = 2 * np.pi * np.cumsum(118 * fs) / SR
    for h, a in [(1, 1.0), (2, 0.5), (3, 0.3), (5, 0.12)]:
        hum += a * np.sin(h * ph)
    r2 = rngs(seed)
    clat = np.zeros(n)
    for k in range(int(dur * 4)):
        i0 = int((k + r2.random() * 0.2) / 4 * SR)
        m = int(0.08 * SR)
        tt = np.arange(m) / SR
        b = sosf(bp(500, 3000, 2), r2.standard_normal(m)) * np.exp(-tt / 0.02)
        if i0 + m < n:
            clat[i0:i0 + m] += b * (0.5 + 0.5 * r2.random())
    creak = np.sin(2 * np.pi * np.cumsum(430 + 60 * np.sin(2 * np.pi * 1.3 * t)) / SR) * 0.03 * np.exp(-((t - c0 - 0.4) / 0.8) ** 2)
    y = (hum * 0.12 + clat * 0.5 + creak) * (2.0 / r)
    pan = np.clip(x / 8, -1, 1)
    st = base.pan_stereo(y / (np.std(y) + 1e-9) * 0.2, pan)
    return base.norm_peak(fade(st, 0.3, 0.6), -5.0)


def slowmo_in(dur=1.2, seed=65):
    """Pitch-falling whoosh with a soft thud: entry into slow motion."""
    n = int(dur * SR)
    u = np.linspace(0, 1, n)
    nz = rngs(seed).standard_normal(n)
    y = base.sweep_bandpass(nz, 5200, 220, q=1.2, curve=lambda v: v ** 0.8) * np.sin(np.pi * np.clip(u * 1.1, 0, 1)) ** 1.5
    thump = np.sin(2 * np.pi * np.cumsum(70 - 35 * u) / SR) * np.exp(-u * 4) * 1.4
    y = y / (np.std(y) + 1e-9) * 0.25 + thump * 0.5
    return base.norm_peak(fade(np.stack([y, np.roll(y, 25)], axis=1), 0.004, 0.2), -4.0)


def slowmo_out(dur=0.9, seed=66):
    """Pitch-rising snap back to full speed."""
    n = int(dur * SR)
    u = np.linspace(0, 1, n)
    nz = rngs(seed).standard_normal(n)
    y = base.sweep_bandpass(nz, 250, 7500, q=1.2, curve=lambda v: v ** 1.2) * (u ** 1.5) * np.exp(-((u - 1) / 0.5) ** 2 * 0)
    y[-int(0.05 * SR):] *= np.linspace(1, 0, int(0.05 * SR))
    y = y / (np.std(y) + 1e-9) * 0.25
    return base.norm_peak(np.stack([y, np.roll(y, 25)], axis=1), -4.0)


def tick_hit(seed=67):
    """Soft cut accent (low thump + tiny click) for cuts on the beat."""
    n = int(0.35 * SR)
    t = np.arange(n) / SR
    y = np.sin(2 * np.pi * np.cumsum(90 * np.exp(-t / 0.05) + 40) / SR) * np.exp(-t / 0.10)
    y += 0.3 * sosf(bp(1500, 6000, 1), rngs(seed).standard_normal(n)) * np.exp(-t / 0.006)
    return base.norm_peak(np.stack([y, y], axis=1), -6.0)


CINE = {
    "doppler_lr": lambda: doppler_pass(2.4, direction=1, seed=61),
    "doppler_rl": lambda: doppler_pass(2.4, direction=-1, seed=62),
    "doppler_fast_lr": lambda: doppler_pass(1.6, v=22.0, d_min=1.0, direction=1, seed=68, closest=0.55),
    "mast_pass": lambda: mast_pass(1.6, 63),
    "cabin_pass": lambda: cabin_pass(4.0, 64),
    "slowmo_in": lambda: slowmo_in(1.2, 65),
    "slowmo_out": lambda: slowmo_out(0.9, 66),
    "tick_hit": lambda: tick_hit(67),
    "riser_4": lambda: base.riser(4.0, 71),
    "riser_6": lambda: base.riser(6.0, 72),
    "impact_big": lambda: base.impact(5.5, 73),
    "impact_soft": lambda: base.sub_drop(2.4, 74),
}


def ensure_base():
    base.SFX.mkdir(parents=True, exist_ok=True)
    for k, fn in base.BANK.items():
        p = base.SFX / (k + ".wav")
        if not p.exists():
            write_wav(p, fn())
            print("base sfx", k, flush=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    ensure_base()
    names = sys.argv[1:] or list(CINE)
    for k in names:
        x = CINE[k]()
        write_wav(OUT / (k + ".wav"), x)
        print("%-18s %.2f s  peak %.1f dBFS  rms %.1f dB" % (k, len(x) / SR, db(np.max(np.abs(x))), db(np.sqrt(np.mean(x ** 2)))), flush=True)


if __name__ == "__main__":
    main()
