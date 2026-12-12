"""Voice-over for FPV KOBLENZ: synthesise V1..V7 with the free CC0 Piper voice Thorsten (de_DE-thorsten-high),
trim silence, shape the sound (high-pass, presence, compression, tiny room), match loudness, write
film/audio/voice/V<n>.wav (48 kHz mono, 24 bit) and film/audio/voice_timing.json.

Only the free Thorsten voice is used. No other voice is cloned or imitated.
Usage: python voice.py [--variant NAME] [--only V1,V2] [--length 1.1] [--noise 0.5] [--noisew 0.6]
"""
import argparse
import json
import sys
import wave

import numpy as np
from scipy import signal

from common import (AUDIO, SR, db, fade, hp, lufs, make_reverb_ir, peaking, read_wav, resample, sosf,
                    write_wav, low_shelf, high_shelf)

MODEL = AUDIO / "voices" / "de_DE-thorsten-high.onnx"

# Spoken text (what the narrator says) and the respelling that makes the German voice pronounce
# FPV jargon the way pilots say it. A segment list: strings are spoken, floats are pauses in seconds.
LINES = {
    # --- whole lines as in the storyboard (V1..V7), then the phrases the edit lays over single pictures ---
    "V1": ("Ich bin Claude, eine KI. Ein FPV-Pilot hat mir einen Auftrag gegeben: Bau einen Simulator, und stell ihn vor.",
           ["Ich bin Klohd, eine Ka I.", 0.3, "Ein Ef Pe Fau Pilot hat mir einen Auftrag gegeben:", 0.15,
            "Bau einen Simulator, und stell ihn vor."]),
    "V1a": ("Ich bin Claude, eine KI.", ["Ich bin Klohd, eine Ka I."]),
    "V1b": ("Ein FPV-Pilot hat mir einen Auftrag gegeben: Bau einen Simulator, und stell ihn vor.",
            ["Ein Ef Pe Fau Pilot hat mir einen Auftrag gegeben:", 0.15, "Bau einen Simulator, und stell ihn vor."]),
    "V2": ("Es begann mit einer Wiese. Dann wurde daraus Koblenz, gebaut aus amtlichen Vermessungsdaten, Haus für Haus, "
           "an seinem echten Platz.",
           ["Es begann mit einer Wiese.", 0.3, "Dann wurde daraus Koblenz,", 0.2, "gebaut aus amtlichen Vermessungsdaten,",
            0.12, "Haus für Haus,", 0.12, "an seinem echten Platz."]),
    "V2a": ("Es begann mit einer Wiese.", ["Es begann mit einer Wiese."]),
    "V2b": ("Dann wurde daraus Koblenz, gebaut aus amtlichen Vermessungsdaten, Haus für Haus, an seinem echten Platz.",
            ["Dann wurde daraus Koblenz,", 0.2, "gebaut aus amtlichen Vermessungsdaten,", 0.12, "Haus für Haus,", 0.12,
             "an seinem echten Platz."]),
    "V3": ("Das Deutsche Eck, die Gassen der Altstadt, die Seilbahn zur Festung. Ich habe jede Ecke gegen echte Fotos geprüft.",
           ["Das Deutsche Eck,", 0.2, "die Gassen der Altstadt,", 0.2, "die Seilbahn zur Festung.", 0.3,
            "Ich habe jede Ecke gegen echte Fotos geprüft."]),
    "V3a": ("Das Deutsche Eck,", ["Das Deutsche Eck,"]),
    "V3b": ("die Gassen der Altstadt,", ["die Gassen der Altstadt,"]),
    "V3c": ("die Seilbahn zur Festung.", ["die Seilbahn zur Festung."]),
    "V3d": ("Ich habe jede Ecke gegen echte Fotos geprüft.", ["Ich habe jede Ecke gegen echte Fotos geprüft."]),
    "V4": ("Mit dem Whoop durch den Spielplatz, mit dem Freestyler über den Rhein. Ich kann nicht selbst fliegen. "
           "Der Pilot sagt: Es fühlt sich gut an.",
           ["Mit dem Wuhp durch den Spielplatz,", 0.15, "mit dem Friistailer über den Rhein.", 0.3,
            "Ich kann nicht selbst fliegen.", 0.2, "Der Pilot sagt:", 0.1, "Es fühlt sich gut an."]),
    "V4a": ("Mit dem Whoop durch den Spielplatz,", ["Mit dem Wuhp durch den Spielplatz,"]),
    "V4b": ("mit dem Freestyler über den Rhein.", ["mit dem Friistailer über den Rhein."]),
    "V4c": ("Ich kann nicht selbst fliegen. Der Pilot sagt: Es fühlt sich gut an.",
            ["Ich kann nicht selbst fliegen.", 0.2, "Der Pilot sagt:", 0.1, "Es fühlt sich gut an."]),
    "V5": ("Rates, PIDs und Gaskurve, eingestellt wie in Betaflight. Oder importiere dein Setup.",
           ["Reits, Pe I Des und Gaskurve, eingestellt wie in Beetaflait.", 0.25, "Oder importiere dein Sett-App."]),
    "V6": ("Und wenn die Sonne untergeht, beginnt Koblenz zu leuchten. Das ist sein Lieblingsmodus.",
           ["Und wenn die Sonne untergeht,", 0.25, "beginnt Koblenz zu leuchten.", 0.3, "Das ist sein Lieblingsmodus."]),
    "V6a": ("Und wenn die Sonne untergeht, beginnt Koblenz zu leuchten.",
            ["Und wenn die Sonne untergeht,", 0.25, "beginnt Koblenz zu leuchten."]),
    "V6b": ("Das ist sein Lieblingsmodus.", ["Das ist sein Lieblingsmodus."]),
    "V7": ("Das ist FPV Koblenz. Gebaut von einer KI, geflogen von dir.",
           ["Das ist Ef Pe Fau Koblenz.", 0.3, "Gebaut von einer Ka I,", 0.15, "geflogen von dir."]),
    "V7a": ("Das ist FPV Koblenz.", ["Das ist Ef Pe Fau Koblenz."]),
    "V7b": ("Gebaut von einer KI, geflogen von dir.", ["Gebaut von einer Ka I,", 0.15, "geflogen von dir."]),
}

PARAMS = dict(length=1.06, noise=0.5, noisew=0.6, pitch_semitones=-0.8, target_lufs=-22.0)


def synth_segments(voice, segs, length, noise, noisew):
    from piper import SynthesisConfig
    cfg = SynthesisConfig(length_scale=length, noise_scale=noise, noise_w_scale=noisew, normalize_audio=True)
    parts = []
    sr_native = voice.config.sample_rate
    import tempfile, os
    for s in segs:
        if isinstance(s, float):
            parts.append(np.zeros(int(s * sr_native)))
            continue
        with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as t:
            tmp = t.name
        with wave.open(tmp, "wb") as w:
            voice.synthesize_wav(s, w, syn_config=cfg)
        a, sr = read_wav(tmp)
        os.unlink(tmp)
        sr_native = sr
        parts.append(a)
    return np.concatenate(parts), sr_native


def trim(x, sr, thresh_db=-42.0, pad=0.05):
    fl = int(0.01 * sr)
    n = len(x) // fl
    e = np.sqrt(np.mean(x[:n * fl].reshape(n, fl) ** 2, axis=1) + 1e-14)
    ref = np.percentile(e, 95)
    idx = np.where(20 * np.log10(e / ref + 1e-12) > thresh_db)[0]
    a = max(0, idx[0] * fl - int(pad * sr))
    b = min(len(x), (idx[-1] + 1) * fl + int(pad * sr))
    return x[a:b]


def compress(x, sr, thr_db=-26.0, ratio=2.4, att=0.008, rel=0.14, knee=6.0):
    """Feed-forward RMS-ish compressor with soft knee; returns processed signal."""
    lvl = np.abs(x)
    # smooth detector
    a_att = np.exp(-1.0 / (att * sr))
    a_rel = np.exp(-1.0 / (rel * sr))
    env = np.empty_like(lvl)
    e = 0.0
    # vectorised-ish loop in blocks (python loop over 100k samples is fine)
    for i in range(len(lvl)):
        v = lvl[i]
        e = a_att * e + (1 - a_att) * v if v > e else a_rel * e + (1 - a_rel) * v
        env[i] = e
    env_db = 20 * np.log10(env + 1e-9)
    over = env_db - thr_db
    gr = np.where(over <= -knee / 2, 0.0,
                  np.where(over >= knee / 2, over * (1 - 1 / ratio),
                           (over + knee / 2) ** 2 / (2 * knee) * (1 - 1 / ratio)))
    return x * 10 ** (-gr / 20)


def f0_median(x, sr):
    """Rough f0 estimate (autocorrelation) over voiced frames, in Hz."""
    fl, hop = int(0.04 * sr), int(0.02 * sr)
    f0s = []
    lo, hi = int(sr / 300), int(sr / 70)
    for i in range(0, len(x) - fl, hop):
        seg = x[i:i + fl]
        if np.sqrt(np.mean(seg ** 2)) < 0.02:
            continue
        seg = seg - seg.mean()
        ac = signal.correlate(seg, seg, mode="full", method="fft")[fl - 1:]
        if ac[0] <= 0:
            continue
        ac /= ac[0]
        k = lo + np.argmax(ac[lo:hi])
        if ac[k] > 0.5:
            f0s.append(sr / k)
    return float(np.median(f0s)) if f0s else 0.0


def process(x, sr_native, pitch_semitones, target_lufs):
    # optional pitch lowering by resampling (formants move with it: a bigger, calmer voice); duration compensated by
    # the caller via a slightly smaller length scale
    if pitch_semitones:
        ratio = 2 ** (pitch_semitones / 12.0)       # <1: lower and slower
        x = resample(x, int(round(sr_native * ratio)), sr_native) if False else signal.resample(x, int(len(x) / ratio))
    x = resample(x, sr_native, SR)
    x = trim(x, SR)
    # EQ
    x = sosf(hp(70, 2), x)
    for stage in (low_shelf(160, 1.5), peaking(3200, 2.5, 0.9), peaking(250, -1.5, 1.0), high_shelf(9000, -2.0)):
        x = sosf(stage, x)
    x = compress(x, SR)
    # tiny room (6 % wet, short rt60)
    ir = make_reverb_ir(rt60=0.45, predelay=0.012, damp_hz=5000, lowcut=200, seed=7, stereo=False, early=False)[:, 0]
    wet = signal.fftconvolve(x, ir)[:len(x) + int(0.35 * SR)]
    dry = np.concatenate([x, np.zeros(len(wet) - len(x))])
    y = dry + 0.11 * wet
    y = fade(y, 0.012, 0.18)
    cur = lufs(y)
    y = y * 10 ** ((target_lufs - cur) / 20)
    # soft peak limiter: above -9 dBFS the peaks are rounded off towards a ceiling of -5 dBFS
    thr, ceil = 0.355, 0.56
    ay = np.abs(y)
    over = ay > thr
    y = np.where(over, np.sign(y) * (thr + (ceil - thr) * np.tanh((ay - thr) / (ceil - thr))), y)
    return y


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--variant", default="")
    ap.add_argument("--only", default="")
    ap.add_argument("--length", type=float, default=PARAMS["length"])
    ap.add_argument("--noise", type=float, default=PARAMS["noise"])
    ap.add_argument("--noisew", type=float, default=PARAMS["noisew"])
    ap.add_argument("--pitch", type=float, default=PARAMS["pitch_semitones"])
    ap.add_argument("--target", type=float, default=PARAMS["target_lufs"])
    a = ap.parse_args()
    from piper import PiperVoice
    voice = PiperVoice.load(str(MODEL))
    outdir = AUDIO / ("voice_" + a.variant if a.variant else "voice")
    outdir.mkdir(parents=True, exist_ok=True)
    only = [s for s in a.only.split(",") if s] or list(LINES)
    timing = {}
    # pitch lowering by p semitones makes speech slower by the same factor; compensate in the length scale
    comp = 2 ** (a.pitch / 12.0)
    for k in only:
        text, segs = LINES[k]
        raw, srn = synth_segments(voice, segs, a.length * comp, a.noise, a.noisew)
        f0 = f0_median(raw, srn)
        y = process(raw, srn, a.pitch, a.target)
        write_wav(outdir / (k + ".wav"), y)
        active = np.where(np.abs(y) > 10 ** (-45 / 20))[0]
        timing[k] = dict(file="voice/%s.wav" % k if not a.variant else "voice_%s/%s.wav" % (a.variant, k),
                         text=text, duration=float(round(len(y) / SR, 3)),
                         speech_start=float(round(active[0] / SR, 3)), speech_end=float(round(active[-1] / SR, 3)),
                         lufs=float(round(lufs(y), 2)), peak_dbfs=float(round(db(np.max(np.abs(y))), 2)),
                         f0_hz_native=round(f0, 1), f0_hz_processed=round(f0 * 2 ** (a.pitch / 12.0), 1))
        print(k, timing[k], flush=True)
    meta = dict(model="de_DE-thorsten-high (Thorsten-Voice, CC0, Piper)", length_scale=a.length, noise_scale=a.noise,
                noise_w=a.noisew, pitch_semitones=a.pitch, sample_rate=SR, lines=timing)
    path = AUDIO / ("voice_timing_%s.json" % a.variant if a.variant else "voice_timing.json")
    if only != list(LINES) and path.exists():
        old = json.loads(path.read_text())
        old["lines"].update(timing)
        meta["lines"] = old["lines"]
    path.write_text(json.dumps(meta, indent=1, ensure_ascii=False))
    print("wrote", path)


if __name__ == "__main__":
    main()
