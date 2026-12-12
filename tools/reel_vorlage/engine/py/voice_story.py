"""Sprach-Bausteine (aus tools/story/voice_story.py: process_v3, word_times) -- Stimme fuer das Erklaervideo: synthetisiert jeden Beat einzeln mit der freien Piper-Stimme Thorsten
(de_DE-thorsten-high, CC0), misst die Dauer, legt die Wort-Zeitpunkte fest (Karaoke-Untertitel) und schreibt
work/timeline.json sowie work/voice_story.wav (Sprache auf der Zeitachse des Videos).

Es wird nur die freie Thorsten-Stimme benutzt; keine fremde Stimme wird nachgebildet.
Wiederverwendet wird tools/film/voice.py (nur gelesen/importiert).
Aufruf: python3 tools/story/voice_story.py [--length 1.0] [--lead 0.7]
"""
import argparse
import json
import os
import re
import sys
from pathlib import Path

import reel_paths
from reel_paths import MODELL as MODEL, WHISPER
WORK = reel_paths.MODELLE

import numpy as np
from scipy import signal

import voice as fv                       # film_basis/voice.py
from common import SR, read_wav, write_wav, lufs, db
import align_whisper



def syllables(w):
    w = re.sub(r"[^A-Za-zÄÖÜäöüß]", "", w).lower()
    if not w:
        return 1
    groups = re.findall(r"[aeiouyäöü]+", w)
    return max(1, len(groups))


def word_weights(words):
    return [syllables(w) * 1.0 + 0.12 * len(re.sub(r"\W", "", w)) for w in words]


def envelope(x, sr, win=0.02):
    n = int(win * sr)
    e = np.sqrt(np.convolve(x ** 2, np.ones(n) / n, mode="same"))
    return e


def voiced_segments(x, sr, thr_db=-38.0, min_gap=0.07):
    e = envelope(x, sr, 0.01)
    ref = np.percentile(e, 95)
    on = 20 * np.log10(e / ref + 1e-9) > thr_db
    idx = np.where(on)[0]
    if len(idx) == 0:
        return [(0, len(x))]
    segs = []
    a = idx[0]
    p = idx[0]
    for i in idx[1:]:
        if (i - p) / sr > min_gap:
            segs.append((a, p))
            a = i
        p = i
    segs.append((a, p))
    return segs


def word_times(x, sr, words):
    """Wort-Startzeiten (s, relativ zum Beat) und Endzeit. Gewicht ~ Silben; Pausen werden ausgespart;
    Grenzen rasten auf dem lokalen Energieminimum ein."""
    segs = voiced_segments(x, sr)
    lens = [b - a for a, b in segs]
    V = float(sum(lens))
    w = np.array(word_weights(words))
    cum = np.concatenate([[0], np.cumsum(w)]) / w.sum()
    def to_real(vpos):                        # vpos in 0..V samples
        acc = 0.0
        for (a, b), L in zip(segs, lens):
            if vpos < acc + L - 1e-9:
                return a + (vpos - acc)
            acc += L
        return segs[-1][1]
    bounds = [to_real(c * V) for c in cum[:-1]] + [segs[-1][1]]
    env = envelope(x, sr, 0.03)
    win = int(0.07 * sr)
    snapped = [bounds[0]]
    for b in bounds[1:-1]:
        b = int(b)
        # nur einrasten, wenn die Grenze nicht an einer Pause liegt
        in_gap = not any(a - 0.02 * sr <= b <= e_ + 0.02 * sr for a, e_ in segs) or any(
            abs(b - a) < 0.03 * sr for a, _ in segs)
        if in_gap:
            snapped.append(b)
            continue
        lo, hi = max(0, b - win), min(len(env), b + win)
        snapped.append(lo + int(np.argmin(env[lo:hi])))
    snapped.append(bounds[-1])
    snapped = np.maximum.accumulate(np.array(snapped, dtype=float))
    starts = (snapped[:-1] / sr).tolist()
    ends = (snapped[1:] / sr).tolist()
    return starts, ends


def process_v3(x, sr_native, pitch_semitones, target_lufs):
    """Wie fv.process (tools/film bleibt unveraendert), aber fuer Verstaendlichkeit: Hochpass 80 Hz, Praesenz
    +2,5 dB bei 3,2 kHz plus +1,5 dB bei 4 kHz, leichter De-Esser (6-9 kHz), sanfter Kompressor."""
    from common import hp, peaking, resample, fade
    ratio = 2 ** (pitch_semitones / 12.0)
    if pitch_semitones:
        x = signal.resample(x, int(len(x) / ratio))
    x = resample(x, sr_native, SR)
    x = fv.trim(x, SR)
    x = fv.sosf(hp(80, 2), x)
    for stage in (fv.low_shelf(160, 1.5), peaking(3200, 2.5, 0.9), peaking(4200, 1.5, 1.0), peaking(250, -1.5, 1.0), fv.high_shelf(9000, -2.0)):
        x = fv.sosf(stage, x)
    # De-Esser: Band 6,2-9 kHz, wenn die Huellkurve ueber der Schwelle liegt, um bis zu 6 dB absenken
    sos = signal.butter(2, [6200, 9000], btype="band", fs=SR, output="sos")
    band = signal.sosfilt(sos, x)
    env = signal.sosfilt(signal.butter(1, 60, fs=SR, output="sos"), np.abs(band))
    thr = 0.012
    g = np.clip(thr / np.maximum(env, 1e-9), 0.5, 1.0)
    x = x - band * (1 - g)
    x = fv.compress(x, SR, thr_db=-28.0, ratio=2.2)
    ir = fv.make_reverb_ir(rt60=0.45, predelay=0.012, damp_hz=5000, lowcut=200, seed=7, stereo=False, early=False)[:, 0]
    wet = signal.fftconvolve(x, ir)[:len(x) + int(0.35 * SR)]
    dry = np.concatenate([x, np.zeros(len(wet) - len(x))])
    y = dry + 0.08 * wet                     # etwas weniger Raum als vorher: klarer
    y = fade(y, 0.012, 0.18)
    y = y * 10 ** ((target_lufs - lufs(y)) / 20)
    thr2, ceil = 0.355, 0.56
    ay = np.abs(y)
    y = np.where(ay > thr2, np.sign(y) * (thr2 + (ceil - thr2) * np.tanh((ay - thr2) / (ceil - thr2))), y)
    return y


