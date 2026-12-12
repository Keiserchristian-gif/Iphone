"""Gemeinsame Effekt-Bausteine (aus audio_story.py kopiert, damit audio_quiz.py ohne Nebenwirkungen importieren kann)."""
import os
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
os.environ.setdefault("FILM_ROOT", str(ROOT / "film" / "out_story" / "work" / "_film"))
sys.path.insert(0, str(ROOT / "tools" / "film"))
import numpy as np
from common import SR


def place(buf, x, t, gain=1.0):
    i = int(round(t * SR))
    if i < 0:
        x = x[-i:]
        i = 0
    if x.ndim == 1:
        x = np.stack([x, x], axis=1)
    j = min(len(buf), i + len(x))
    if j > i:
        buf[i:j] += x[: j - i] * gain


def pop_sound(f=620, dur=0.14, seed=0):
    n = int(dur * SR)
    t = np.arange(n) / SR
    fr = f * (1.0 + 0.9 * np.exp(-t / 0.018))
    ph = 2 * np.pi * np.cumsum(fr) / SR
    y = np.sin(ph) * np.exp(-t / 0.045) + 0.3 * np.sin(2 * ph) * np.exp(-t / 0.02)
    y *= np.minimum(1, t / 0.002)
    return np.stack([y, y], axis=1) * 0.5


def chime(f=1318.5, dur=1.8):
    n = int(dur * SR)
    t = np.arange(n) / SR
    y = np.zeros(n)
    for k, (m, a, d) in enumerate([(1.0, 1.0, 0.9), (2.0, 0.45, 0.6), (3.01, 0.25, 0.4), (4.2, 0.12, 0.3)]):
        y += a * np.sin(2 * np.pi * f * m * t + 0.3 * k) * np.exp(-t / d)
    y2 = np.sin(2 * np.pi * f * 1.5 * t) * np.exp(-t / 0.7) * 0.35
    st = np.stack([y + y2, np.roll(y + y2, 37)], axis=1)
    st[:int(0.002 * SR)] *= np.linspace(0, 1, int(0.002 * SR))[:, None]
    return st * 0.4
