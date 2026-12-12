"""Synthesised sound effects for FPV KOBLENZ (numpy only, no foreign recordings).

Writes 48 kHz stereo 24 bit wavs to film/audio/sfx/: whoosh_short/long (up/down), whip (fast pan whoosh), riser,
impact_title, sub_drop, prop_whoop_loop, prop_5inch_loop, wind_loop, water_loop, city_night_loop, cablecar_loop,
ui_tick. Loops are seamless (frequency-domain noise, periodic modulations).
Usage: python sfx.py [name ...]
"""
import sys

import numpy as np
from scipy import signal

from common import (AUDIO, SR, bp, convolve_stereo, db, fade, hp, lp, lufs, make_reverb_ir, peaking, sosf, write_wav)

SFX = AUDIO / "sfx"
SFX.mkdir(parents=True, exist_ok=True)


def rngs(seed):
    return np.random.default_rng(seed)


def shaped_noise(n, shape, seed):
    """Periodic noise of n samples with magnitude spectrum shape(f_hz). Seamless when looped."""
    r = rngs(seed)
    f = np.fft.rfftfreq(n, 1 / SR)
    mag = shape(np.maximum(f, 1.0))
    mag[0] = 0
    ph = r.uniform(0, 2 * np.pi, len(f))
    x = np.fft.irfft(mag * np.exp(1j * ph), n)
    return x / (np.std(x) + 1e-12)


def pink(f):
    return 1 / np.sqrt(f)


def sweep_bandpass(x, f0, f1, q=2.0, curve=lambda u: u, block=256, log=True):
    """Resonant band-pass whose centre moves from f0 to f1 (stateful across blocks)."""
    n = len(x)
    y = np.zeros(n)
    zi = np.zeros(2)
    nb = int(np.ceil(n / block))
    for i in range(nb):
        u = curve((i + 0.5) / nb)
        fc = f0 * (f1 / f0) ** u if log else f0 + (f1 - f0) * u
        fc = float(np.clip(fc, 30, SR * 0.45))
        w = 2 * np.pi * fc / SR
        al = np.sin(w) / (2 * q)
        b = np.array([al, 0, -al])
        a = np.array([1 + al, -2 * np.cos(w), 1 - al])
        seg = x[i * block:(i + 1) * block]
        yy, zi = signal.lfilter(b / a[0], a / a[0], seg, zi=zi)
        y[i * block:i * block + len(seg)] = yy
    return y


def pan_stereo(x, p):
    """p: array (n,) in [-1,1] or scalar."""
    p = np.broadcast_to(np.asarray(p, dtype=float), x.shape)
    ang = (p + 1) * np.pi / 4
    return np.stack([x * np.cos(ang), x * np.sin(ang)], axis=1)


def decorrelated(n, shape, seed, mod=None):
    a = shaped_noise(n, shape, seed)
    b = shaped_noise(n, shape, seed + 101)
    if mod is not None:
        a, b = a * mod, b * mod
    return np.stack([a, b], axis=1)


def norm_peak(x, peak_db=-3.0):
    pk = np.max(np.abs(x)) + 1e-12
    return x * (10 ** (peak_db / 20) / pk)


def whoosh(dur, direction="up", seed=1, bright=1.0, pan=0.0, body=True):
    n = int(dur * SR)
    u = np.linspace(0, 1, n)
    noise = rngs(seed).standard_normal(n)
    f0, f1 = (350, 6500 * bright) if direction == "up" else (6500 * bright, 350)
    if direction == "pass":
        f0, f1 = 700, 2600 * bright
    y = sweep_bandpass(noise, f0, f1, q=1.6, curve=lambda t: t ** 1.4)
    y += 0.35 * sweep_bandpass(noise[::-1].copy(), f0 * 0.5, f1 * 0.6, q=0.9)
    env = np.sin(np.pi * np.clip(u, 0, 1) ** (1.25 if direction != "down" else 0.8)) ** 2
    y = y * env
    if body:                                              # air body low in the spectrum
        low = sosf(lp(260, 2), rngs(seed + 5).standard_normal(n)) * env ** 2 * 0.5
        y += low * 2.5
    p = pan * np.linspace(-1, 1, n) if pan else 0.0
    st = pan_stereo(y / (np.std(y) + 1e-9) * 0.25, p)
    # a touch of width
    st[:, 1] = np.roll(st[:, 1], 29)
    return fade(norm_peak(st, -4.0), 0.004, 0.03)


def whip(dur=0.42, seed=2, direction=1):
    """Fast whip pan: very short, sharp, high-to-low rush with Doppler-like drop, pans across."""
    n = int(dur * SR)
    u = np.linspace(0, 1, n)
    noise = rngs(seed).standard_normal(n)
    y = sweep_bandpass(noise, 7500, 500, q=1.2, curve=lambda t: t ** 0.7)
    env = np.exp(-((u - 0.42) / 0.20) ** 2)
    y = y * env
    thump = sosf(lp(220, 2), rngs(seed + 3).standard_normal(n)) * np.exp(-((u - 0.45) / 0.12) ** 2) * 2.0
    y = y + thump
    st = pan_stereo(y / (np.std(y) + 1e-9) * 0.25, direction * np.linspace(-0.9, 0.9, n))
    return fade(norm_peak(st, -3.0), 0.003, 0.02)


def riser(dur=3.0, seed=3):
    """Noise + sine sweep rising and gaining level, short silence at the end (reverse-style)."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    u = t / dur
    noise = rngs(seed).standard_normal(n)
    y = sweep_bandpass(noise, 180, 9000, q=1.4, curve=lambda v: v ** 1.8)
    env = (u ** 2.2)
    y *= env
    # tonal sweep + octave
    ph = 2 * np.pi * np.cumsum(130 * (14 ** (u ** 1.2))) / SR
    tone = (np.sin(ph) + 0.4 * np.sin(2 * ph) + 0.25 * np.sin(1.5 * ph)) * env * 0.35
    y = y / (np.std(y) + 1e-9) * 0.2 + tone * 0.35
    stereo = np.stack([y, np.roll(y, 41)], axis=1)
    # a bit of rising sub swell
    sub = np.sin(2 * np.pi * np.cumsum(40 + 25 * u) / SR) * env * 0.25
    stereo += sub[:, None]
    tail = int(0.08 * SR)
    stereo[-tail:] *= np.linspace(1, 0, tail)[:, None]
    return norm_peak(stereo, -3.5)


def impact(dur=4.5, seed=4):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = 32 + 70 * np.exp(-t / 0.18)                         # downward pitch sweep
    sub = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 1.25)
    sub2 = np.sin(2 * np.pi * np.cumsum(f * 2.01) / SR) * np.exp(-t / 0.5) * 0.35
    burst = sosf(lp(1500, 2), rngs(seed).standard_normal(n)) * np.exp(-t / 0.22)
    click = sosf(bp(1500, 6000, 1), rngs(seed + 1).standard_normal(n)) * np.exp(-t / 0.012) * 0.8
    dry = sub * 1.1 + sub2 + burst * 0.45 + click * 0.3
    dry = np.tanh(dry * 1.3)
    st = np.stack([dry, dry], axis=1)
    ir = make_reverb_ir(rt60=3.2, predelay=0.012, damp_hz=3800, lowcut=100, seed=11, early=False)
    wet = convolve_stereo(dry * 0.6, ir)[:n]
    st = st + wet * 0.45
    return fade(norm_peak(st, -2.5), 0.0, 0.5)


def sub_drop(dur=1.6, seed=5):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = 28 + 55 * np.exp(-t / 0.35)
    y = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.7)
    y = np.tanh(y * 1.2)
    return fade(norm_peak(np.stack([y, y], axis=1), -4), 0.002, 0.2)


def prop_loop(kind="whoop", dur=6.0, seed=6):
    """Propeller / motor drone. Periodic: all modulations complete integer cycles over the loop."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    k1, k2, k3 = 2, 5, 11                                   # integer cycles per loop
    if kind == "whoop":
        base, motorwhine, nblades = 540.0, 5200.0, 3
        gain_noise = 0.35
    else:
        base, motorwhine, nblades = 255.0, 2300.0, 3
        gain_noise = 0.5
    mod = 1 + 0.045 * np.sin(2 * np.pi * k1 * t / dur) + 0.02 * np.sin(2 * np.pi * k2 * t / dur + 1.0) \
        + 0.008 * np.sin(2 * np.pi * k3 * t / dur + 2.1)    # throttle pitch wobble
    f = base * mod
    ph = np.cumsum(f) / SR
    ph = ph - ph[-1] * t / (n / SR) * 0   # phase is not forced periodic; cross-fade handles the seam
    y = np.zeros(n)
    for h, a in [(1, 1.0), (2, 0.6), (3, 0.5), (4, 0.28), (5, 0.2), (6, 0.12), (8, 0.06)]:
        y += a * np.sin(2 * np.pi * h * ph * (1.0 if h % nblades else 1.0))
    # blade-pass flutter (amplitude modulation at nblades * rotation/ some Hz)
    y *= 1 + 0.25 * np.sin(2 * np.pi * np.cumsum(f * 0.5) / SR)
    # high motor whine (rising and falling with the throttle) and broadband air
    wf = motorwhine * mod
    whine = np.sin(2 * np.pi * np.cumsum(wf) / SR) * 0.18 + 0.07 * np.sin(2 * np.pi * np.cumsum(wf * 1.5) / SR)
    air = shaped_noise(n, lambda ff: pink(ff) * (ff > 150) * (1 / (1 + (ff / 4500) ** 2)), seed) * gain_noise * 0.35
    y = y * 0.5 + whine + air
    # stereo decorrelation: tiny delay + different air noise
    air2 = shaped_noise(n, lambda ff: pink(ff) * (ff > 150) * (1 / (1 + (ff / 4500) ** 2)), seed + 50) * gain_noise * 0.35
    L = y
    R = np.roll(y, 23) * 0.95 - air * 0.0 + (air2 - air) * 0.0
    st = np.stack([L, R], axis=1)
    st = sosf(hp(90, 2), st)
    # seamless loop: crossfade the last 0.5 s into the beginning
    xf = int(0.5 * SR)
    head = st[:xf].copy()
    tail = st[-xf:].copy()
    w = np.linspace(0, 1, xf)[:, None]
    st[:xf] = head * w + tail * (1 - w)
    st = st[:-xf]
    return norm_peak(st, -6.0)


def wind_loop(dur=8.0, seed=7):
    n = int(dur * SR)
    t = np.arange(n) / SR
    gust = 0.55 + 0.25 * np.sin(2 * np.pi * 3 * t / dur + 0.4) + 0.15 * np.sin(2 * np.pi * 7 * t / dur + 1.9) \
        + 0.08 * np.sin(2 * np.pi * 13 * t / dur)
    st = decorrelated(n, lambda f: pink(f) * (1 / (1 + (f / 1200) ** 2)) * (f > 40), seed, mod=gust)
    return norm_peak(st, -6.0)


def water_loop(dur=8.0, seed=8):
    """River atmosphere: broad band wash with slow swell and bubbling ripple texture."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    wash = decorrelated(n, lambda f: pink(f) * (1 / (1 + (f / 1800) ** 2)) * (f > 60), seed)
    swell = 0.7 + 0.2 * np.sin(2 * np.pi * 4 * t / dur) + 0.1 * np.sin(2 * np.pi * 9 * t / dur + 2.0)
    wash *= swell[:, None]
    # ripples: band-passed noise at 700-3000 Hz with fast random amplitude (made periodic by FFT noise)
    rip = decorrelated(n, lambda f: ((f > 600) & (f < 3200)).astype(float) / np.sqrt(f), seed + 11)
    ripmod = np.maximum(0, shaped_noise(n, lambda f: (f < 14).astype(float) * 1.0, seed + 12)) ** 2
    ripmod = ripmod / (ripmod.max() + 1e-9)
    st = wash * 0.8 + rip * ripmod[:, None] * 0.5
    return norm_peak(st, -6.0)


def city_night_loop(dur=10.0, seed=9):
    """Quiet city hum: low rumble, distant traffic wash, faint mains-like hum, very low level."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    rumble = decorrelated(n, lambda f: ((f > 35) & (f < 140)).astype(float) / np.sqrt(f), seed)
    wash = decorrelated(n, lambda f: pink(f) * (f > 140) * (1 / (1 + (f / 700) ** 2)), seed + 3)
    swell = 0.8 + 0.2 * np.sin(2 * np.pi * 2 * t / dur) + 0.1 * np.sin(2 * np.pi * 5 * t / dur + 1.1)
    hum = (np.sin(2 * np.pi * 100 * t) * 0.15 + np.sin(2 * np.pi * 150 * t) * 0.06)[:, None]
    st = rumble * 1.0 + wash * 0.5 * swell[:, None] + hum
    return norm_peak(st, -9.0)


def cablecar_loop(dur=6.0, seed=10):
    """Cable car rolling: periodic roller clacks over a steel-cable hum and soft wind."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    y = np.zeros(n)
    r = rngs(seed)
    period = dur / 18.0                                      # 3 clacks per second
    for k in range(18):
        i0 = int(k * period * SR)
        m = int(0.12 * SR)
        tt = np.arange(m) / SR
        burst = sosf(bp(500, 2500, 2), r.standard_normal(m)) * np.exp(-tt / 0.028)
        thump = np.sin(2 * np.pi * 90 * tt) * np.exp(-tt / 0.06) * 0.6
        a = 0.7 + 0.3 * (k % 3 == 0)
        seg = (burst * 0.9 + thump) * a
        y[i0:i0 + m] += seg[:min(m, n - i0)]
    hum = (np.sin(2 * np.pi * 112 * t) + 0.5 * np.sin(2 * np.pi * 224 * t + 1) + 0.25 * np.sin(2 * np.pi * 336 * t + 2)) * 0.08
    hum *= 1 + 0.2 * np.sin(2 * np.pi * 2 * t / dur)
    wind = shaped_noise(n, lambda f: pink(f) * (f > 80) * (1 / (1 + (f / 900) ** 2)), seed + 1) * 0.25
    mono = y * 0.8 + hum + wind
    st = np.stack([mono, np.roll(mono, 17)], axis=1)
    return norm_peak(st, -6.0)


def ui_tick(seed=11):
    n = int(0.12 * SR)
    t = np.arange(n) / SR
    y = np.sin(2 * np.pi * 1800 * t) * np.exp(-t / 0.018) + 0.4 * sosf(bp(2500, 9000, 1), rngs(seed).standard_normal(n)) * np.exp(-t / 0.006)
    return norm_peak(np.stack([y, y], axis=1), -10.0)


def seam_ok(x):
    """Click check at loop seam: ratio of jump across the seam to typical sample difference."""
    d = np.abs(x[0] - x[-1]).max()
    typ = np.abs(np.diff(x, axis=0)).mean() + 1e-12
    return d / typ


BANK = {
    "whoosh_short_up": lambda: whoosh(0.55, "up", 21, 1.0, pan=0.5),
    "whoosh_short_down": lambda: whoosh(0.55, "down", 22, 1.0, pan=-0.5),
    "whoosh_long_up": lambda: whoosh(1.3, "up", 23, 1.0),
    "whoosh_long_down": lambda: whoosh(1.4, "down", 24, 0.9),
    "whoosh_pass": lambda: whoosh(0.9, "pass", 25, 1.0, pan=0.8),
    "whip_lr": lambda: whip(0.42, 26, 1),
    "whip_rl": lambda: whip(0.42, 27, -1),
    "riser": lambda: riser(3.0, 28),
    "impact_title": lambda: impact(4.5, 29),
    "sub_drop": lambda: sub_drop(1.6, 30),
    "prop_whoop_loop": lambda: prop_loop("whoop", 6.0, 31),
    "prop_5inch_loop": lambda: prop_loop("5inch", 6.0, 32),
    "wind_loop": lambda: wind_loop(8.0, 33),
    "water_loop": lambda: water_loop(8.0, 34),
    "city_night_loop": lambda: city_night_loop(10.0, 35),
    "cablecar_loop": lambda: cablecar_loop(6.0, 36),
    "ui_tick": lambda: ui_tick(37),
}


def main():
    names = sys.argv[1:] or list(BANK)
    for k in names:
        x = BANK[k]()
        write_wav(SFX / (k + ".wav"), x)
        extra = ""
        if k.endswith("_loop"):
            extra = "  seam jump/avg-diff %.1f" % seam_ok(x)
        print("%-20s %.2f s  peak %.1f dBFS  rms %.1f dB%s" % (k, len(x) / SR, db(np.max(np.abs(x))), db(np.sqrt(np.mean(x ** 2))), extra), flush=True)


if __name__ == "__main__":
    main()
