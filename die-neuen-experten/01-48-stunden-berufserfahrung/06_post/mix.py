"""Audio mix: VO + music (ducked, hard stop at S07, restart at S10) + SFX. Writes stems and mix_premaster.wav."""
import json, os, subprocess, sys
import numpy as np, soundfile as sf, pyloudnorm as pyln
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from timeline import scene_starts, vo_placements

HERE = os.path.dirname(os.path.abspath(__file__))
AUD = os.path.join(HERE, "../05_audio")
SR = 48000
ST, TOTAL = scene_starts()
N = int((TOTAL + 0.5) * SR)
meter = pyln.Meter(SR)


def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "2", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, 2).copy()


def rms_db(x):
    return 20 * np.log10(np.sqrt(np.mean(x ** 2)) + 1e-9)


def fades(x, fi=0.01, fo=0.01):
    a, b = int(fi * SR), int(fo * SR)
    if a: x[:a] *= np.linspace(0, 1, a)[:, None]
    if b: x[-b:] *= np.linspace(1, 0, b)[:, None]
    return x


def place(bus, x, t, gain_db=0.0):
    i = int(round(t * SR))
    x = x[: max(0, min(len(x), len(bus) - i))]
    bus[i:i + len(x)] += x * 10 ** (gain_db / 20)


def sfx(name, start=0.0, dur=None, level=-30.0, fi=0.005, fo=0.03, peak=-9.0):
    """cut a piece of an SFX file, normalise its RMS to `level` dBFS, never peaking above `peak`"""
    x = load(os.path.join(AUD, "sfx", name + ".mp3"))
    x = x[int(start * SR):]
    if dur: x = x[: int(dur * SR)]
    x = fades(x.copy(), fi, fo)
    x = x * 10 ** ((level - rms_db(x)) / 20)
    pk = 20 * np.log10(np.abs(x).max() + 1e-9)
    return x * 10 ** (min(0.0, peak - pk) / 20)


vo = np.zeros((N, 2), np.float32)
music = np.zeros((N, 2), np.float32)
fx = np.zeros((N, 2), np.float32)

# --- VO ---------------------------------------------------------------
for line, t in vo_placements():
    x, sr = sf.read(os.path.join(HERE, "vo_lines", line + ".wav"), dtype="float32")
    assert sr == SR
    place(vo, np.stack([x, x], 1), t)
vo *= 10 ** ((-16 - meter.integrated_loudness(vo)) / 20)

# --- Music --------------------------------------------------------------
m = load(os.path.join(AUD, "music_score.mp3"))
m *= 10 ** ((-23 - meter.integrated_loudness(m)) / 20)
act1 = fades(m[: int(ST["S07"] * SR)].copy(), 0.3, 0.012)           # hard stop on the S07 cut
place(music, act1, 0.0)
tail = TOTAL + 0.5 - ST["S10"]
act3 = fades(m[: int(tail * SR)].copy(), 0.02, 2.2)                  # restarts "fresh" with the new business
place(music, act3, ST["S10"])

# sidechain-style ducking from VO envelope
env = np.abs(vo[:, 0])
win = int(0.25 * SR)
env = np.convolve(env, np.ones(win) / win, mode="same")
active = (env > 10 ** (-45 / 20)).astype(np.float32)
sm = int(0.12 * SR)
active = np.convolve(active, np.ones(sm) / sm, mode="same")
music *= (10 ** (-7 * active / 20))[:, None]

# --- SFX ----------------------------------------------------------------
room = sfx("roomtone_kitchen", 10, ST["S07"] + 0.05, -44, 0.2, 0.01)
place(fx, room, 0)
place(fx, sfx("clock_tick", 2, 4.2, -40, 0.3, 0.2), 0.0)                       # S01 Monday 9:00
place(fx, sfx("keyboard_close", 3, 1.1, -38, 0.05, 0.3), ST["S01"] + 2.9)
place(fx, sfx("low_hit", 0, 2.0, -32, 0.002, 1.2), ST["S02"])                     # Wednesday: founder
place(fx, sfx("tape_rip", 0, 1.4, -30), ST["S03"] + 0.15)                         # sign on door
place(fx, sfx("keyboard_close", 10, 1.05, -30, 0.02, 0.25), ST["S04"])             # typing ...
place(fx, sfx("enter_key", 0, None, -26, 0.001, 0.02, peak=-8), ST["S04"] + 2.86)          # ... Enter
place(fx, sfx("call_connect", 0, 1.6, -32), ST["S05"] + 0.05)                     # client call
place(fx, sfx("marker", 0, 3.0, -31, 0.01, 0.3), ST["S06"] + 0.2)                 # whiteboard
place(fx, sfx("riser", 4.4 - 1.6, 1.6, -34, 0.8, 0.002), ST["S07"] - 1.6)         # riser into silence
# Act 2: night. Music gone. Only room, clock, drone.
place(fx, sfx("roomtone_kitchen", 40, ST["S10"] - ST["S07"], -47, 0.002, 0.01), ST["S07"])
place(fx, sfx("clock_tick", 20, ST["S10"] - ST["S07"], -33, 0.002, 0.01), ST["S07"])
place(fx, sfx("drone", 5, ST["S10"] - ST["S08"], -40, 1.5, 0.01), ST["S08"])
kauft_end = dict(vo_placements())["L08b"] + json.load(open(os.path.join(HERE, "vo_lines/words.json")))["L08b"][3][2]
place(fx, sfx("error_tone", 0, None, -27), kauft_end + 0.12)
place(fx, sfx("low_hit", 0, 2.5, -27, 0.002, 1.5), kauft_end + 0.12)
place(fx, sfx("typing_slow", 4, ST["S10"] - ST["S09"], -31, 0.01, 0.01), ST["S09"])
# Act 3: Monday, lights on
place(fx, sfx("switch_click", 0, 0.5, -26), ST["S10"])
place(fx, sfx("roomtone_kitchen", 70, TOTAL - ST["S10"] - ST["S12"] + ST["S12"], -46, 0.01, 0.5), ST["S10"])
place(fx, sfx("low_hit", 0, 3.0, -33, 0.002, 2.0), ST["S12"])                     # end card

os.makedirs(os.path.join(HERE, "stems"), exist_ok=True)
for name, b in [("vo", vo), ("music", music), ("sfx", fx)]:
    sf.write(os.path.join(HERE, "stems", name + ".wav"), b[: int(TOTAL * SR)], SR, subtype="FLOAT")
mix = (vo + music + fx)[: int(TOTAL * SR)]
sf.write(os.path.join(HERE, "stems", "mix_premaster.wav"), mix, SR, subtype="FLOAT")
print("premaster LUFS", round(meter.integrated_loudness(mix), 2), "peak", round(20 * np.log10(np.abs(mix).max()), 2))
