"""Shared helpers for the FPV KOBLENZ film tools (paths, wav io, filters, loudness).

All film tools are pure numpy/scipy + the ffmpeg binary that ships with imageio-ffmpeg.
FILM_ROOT defaults to the film folder on the SSD (two levels above tools/scripts) and can be
overridden with the environment variable FILM_ROOT (used for tests in the container).
"""
import os
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np
from scipy import signal

SR = 48000

_env = os.environ.get("FILM_ROOT")
if _env:
    FILM = Path(_env)
else:
    here = Path(__file__).resolve()
    # film/tools/scripts/common.py -> film ; repo layout tools/film/common.py -> fall back to SSD path
    if here.parent.name == "scripts":
        FILM = here.parents[2]
    else:
        FILM = Path("/Volumes/Externe SSD/FPV-Sim/film") if Path("/Volumes/Externe SSD/FPV-Sim/film").exists() else Path.cwd() / "film"

AUDIO = FILM / "audio"
SHOTS = FILM / "shots"
SHOTS_TEST = FILM / "shots_test"
OUT = FILM / "out"
WORK = FILM / "work"
for d in (AUDIO, OUT, WORK):
    d.mkdir(parents=True, exist_ok=True)


def ffmpeg_exe():
    if os.environ.get("FFMPEG"):
        return os.environ["FFMPEG"]
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except Exception:
        return "ffmpeg"


def run(cmd, **kw):
    print("+", " ".join(str(c) for c in cmd)[:300], flush=True)
    return subprocess.run([str(c) for c in cmd], check=True, **kw)


def write_wav(path, x, sr=SR):
    """x: float array (n,) or (n,2) in [-1,1]; writes 24-bit PCM wav."""
    x = np.asarray(x, dtype=np.float64)
    if x.ndim == 1:
        x = x[:, None]
    x = np.clip(x, -1.0, 1.0)
    ints = np.round(x * 8388607.0).astype(np.int32)
    b = bytearray()
    raw = ints.reshape(-1)
    # pack 24 bit little endian
    b3 = np.empty((raw.size, 3), dtype=np.uint8)
    u = raw.astype(np.int64) & 0xFFFFFF
    b3[:, 0] = u & 0xFF
    b3[:, 1] = (u >> 8) & 0xFF
    b3[:, 2] = (u >> 16) & 0xFF
    with wave.open(str(path), "wb") as w:
        w.setnchannels(x.shape[1])
        w.setsampwidth(3)
        w.setframerate(sr)
        w.writeframes(b3.tobytes())


def read_wav(path):
    """Returns (float array (n,) or (n,ch), sr). Supports 16/24/32-bit PCM."""
    with wave.open(str(path), "rb") as w:
        n, ch, sw, sr = w.getnframes(), w.getnchannels(), w.getsampwidth(), w.getframerate()
        raw = w.readframes(n)
    if sw == 2:
        a = np.frombuffer(raw, dtype="<i2").astype(np.float64) / 32768.0
    elif sw == 3:
        b = np.frombuffer(raw, dtype=np.uint8).reshape(-1, 3).astype(np.int32)
        v = b[:, 0] | (b[:, 1] << 8) | (b[:, 2] << 16)
        v = np.where(v & 0x800000, v - 0x1000000, v)
        a = v.astype(np.float64) / 8388608.0
    elif sw == 4:
        a = np.frombuffer(raw, dtype="<i4").astype(np.float64) / 2147483648.0
    else:
        raise ValueError("unsupported sample width %d" % sw)
    if ch > 1:
        a = a.reshape(-1, ch)
    return a, sr


def resample(x, sr_in, sr_out):
    if sr_in == sr_out:
        return x
    from math import gcd
    g = gcd(int(sr_in), int(sr_out))
    return signal.resample_poly(x, sr_out // g, sr_in // g, axis=0)


# ---------- biquad EQ (RBJ cookbook) ----------
def _norm(b0, b1, b2, a0, a1, a2):
    return np.array([[b0 / a0, b1 / a0, b2 / a0, 1.0, a1 / a0, a2 / a0]])


def peaking(f0, gain_db, q, sr=SR):
    A = 10 ** (gain_db / 40)
    w = 2 * np.pi * f0 / sr
    al = np.sin(w) / (2 * q)
    c = np.cos(w)
    return _norm(1 + al * A, -2 * c, 1 - al * A, 1 + al / A, -2 * c, 1 - al / A)


def low_shelf(f0, gain_db, sr=SR, s=1.0):
    A = 10 ** (gain_db / 40)
    w = 2 * np.pi * f0 / sr
    c, sn = np.cos(w), np.sin(w)
    al = sn / 2 * np.sqrt((A + 1 / A) * (1 / s - 1) + 2)
    t = 2 * np.sqrt(A) * al
    return _norm(A * ((A + 1) - (A - 1) * c + t), 2 * A * ((A - 1) - (A + 1) * c),
                 A * ((A + 1) - (A - 1) * c - t), (A + 1) + (A - 1) * c + t,
                 -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - t)


def high_shelf(f0, gain_db, sr=SR, s=1.0):
    A = 10 ** (gain_db / 40)
    w = 2 * np.pi * f0 / sr
    c, sn = np.cos(w), np.sin(w)
    al = sn / 2 * np.sqrt((A + 1 / A) * (1 / s - 1) + 2)
    t = 2 * np.sqrt(A) * al
    return _norm(A * ((A + 1) + (A - 1) * c + t), -2 * A * ((A - 1) + (A + 1) * c),
                 A * ((A + 1) + (A - 1) * c - t), (A + 1) - (A - 1) * c + t,
                 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - t)


def hp(f0, order=2, sr=SR):
    return signal.butter(order, f0, "highpass", fs=sr, output="sos")


def lp(f0, order=2, sr=SR):
    return signal.butter(order, f0, "lowpass", fs=sr, output="sos")


def bp(lo, hi, order=2, sr=SR):
    return signal.butter(order, [lo, hi], "bandpass", fs=sr, output="sos")


def sosf(sos, x):
    return signal.sosfilt(sos, x, axis=0)


# ---------- loudness (ITU-R BS.1770 K-weighting, gated) ----------
def _kweight_sos(sr):
    # pre-filter (high shelf) and RLB high-pass, coefficients derived for arbitrary sr
    f0, G, Q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    K = np.tan(np.pi * f0 / sr)
    Vh = 10 ** (G / 20)
    Vb = Vh ** 0.4996667741545416
    a0 = 1 + K / Q + K * K
    b = [(Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0]
    a = [1, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0]
    s1 = np.array([[b[0], b[1], b[2], 1, a[1], a[2]]])
    f0, Q = 38.13547087602444, 0.5003270373238773
    K = np.tan(np.pi * f0 / sr)
    a0 = 1 + K / Q + K * K
    s2 = np.array([[1 / a0 * 1, -2 / a0, 1 / a0, 1, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0]])
    return np.vstack([s1, s2])


def lufs(x, sr=SR, gated=True):
    """Integrated loudness (BS.1770-4 with relative gate) of mono/stereo float array."""
    x = np.asarray(x, dtype=np.float64)
    if x.ndim == 1:
        x = x[:, None]
    sos = _kweight_sos(sr)
    y = signal.sosfilt(sos, x, axis=0)
    blk = int(0.4 * sr)
    hop = int(0.1 * sr)
    if len(y) < blk:
        ms = np.mean(y ** 2, axis=0)
        return -0.691 + 10 * np.log10(max(ms.sum(), 1e-12))
    nblk = 1 + (len(y) - blk) // hop
    z = np.empty(nblk)
    for i in range(nblk):
        seg = y[i * hop:i * hop + blk]
        z[i] = np.mean(seg ** 2, axis=0).sum()
    l = -0.691 + 10 * np.log10(np.maximum(z, 1e-12))
    if not gated:
        return -0.691 + 10 * np.log10(max(z.mean(), 1e-12))
    keep = l > -70
    if not keep.any():
        return -70.0
    rel = -0.691 + 10 * np.log10(z[keep].mean()) - 10
    keep = keep & (l > rel)
    if not keep.any():
        return -70.0
    return -0.691 + 10 * np.log10(z[keep].mean())


def db(x):
    return 20 * np.log10(max(float(x), 1e-12))


def fade(x, fin=0.0, fout=0.0, sr=SR, curve="cos"):
    x = np.array(x, dtype=np.float64)
    n = len(x)
    if fin > 0:
        m = min(int(fin * sr), n)
        t = np.linspace(0, 1, m)
        g = 0.5 - 0.5 * np.cos(np.pi * t) if curve == "cos" else t
        x[:m] *= g[:, None] if x.ndim > 1 else g
    if fout > 0:
        m = min(int(fout * sr), n)
        t = np.linspace(1, 0, m)
        g = 0.5 - 0.5 * np.cos(np.pi * t) if curve == "cos" else t
        x[n - m:] *= g[:, None] if x.ndim > 1 else g
    return x


def make_reverb_ir(rt60=2.5, sr=SR, predelay=0.02, damp_hz=6000, lowcut=120, seed=1, stereo=True, length=None, early=True):
    """Synthetic impulse response: decaying noise, frequency dependent decay, optional early reflections."""
    rng = np.random.default_rng(seed)
    n = int((length or rt60 * 1.15) * sr)
    chans = []
    for c in range(2 if stereo else 1):
        noise = rng.standard_normal(n)
        t = np.arange(n) / sr
        # darker tail: time-varying lowpass approximated by mixing three bands with different decay
        hi = sosf(hp(damp_hz * 0.5, 1, sr), noise)
        mid = sosf(bp(lowcut, damp_hz * 0.5, 1, sr), noise)
        lo = sosf(lp(lowcut, 1, sr), noise)
        env_mid = np.exp(-6.9078 * t / rt60)
        env_hi = np.exp(-6.9078 * t / (rt60 * 0.45))
        env_lo = np.exp(-6.9078 * t / (rt60 * 0.8))
        ir = mid * env_mid + 0.7 * hi * env_hi + 0.5 * lo * env_lo
        # fade-in (diffusion build up)
        ir *= np.minimum(1.0, t / 0.03)
        if early:
            for k in range(7):
                d = int((0.011 + 0.017 * k + rng.random() * 0.006) * sr)
                if d < n:
                    ir[d] += (0.9 ** k) * (0.6 if k else 0) * np.max(np.abs(ir[: int(0.2 * sr)]))
        pd = int(predelay * sr)
        ir = np.concatenate([np.zeros(pd), ir])[:n]
        chans.append(ir)
    ir = np.stack(chans, axis=1)
    ir /= np.sqrt(np.sum(ir ** 2, axis=0, keepdims=True)) + 1e-12
    return ir


def convolve_stereo(x, ir):
    """x (n,2) or (n,), ir (m,2). Uses FFT convolution; returns len(x)+len(ir)-1 samples."""
    if x.ndim == 1:
        x = np.stack([x, x], axis=1)
    out = np.stack([signal.fftconvolve(x[:, c], ir[:, c]) for c in range(2)], axis=1)
    return out
