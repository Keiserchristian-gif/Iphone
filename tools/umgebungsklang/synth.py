#!/usr/bin/env python3
"""Synthetisiert die Umgebungsklaenge fuer FPV Koblenz vollstaendig selbst (numpy/scipy, keine fremden Aufnahmen, keine Samples, CC0).

Ausgabe: unity/FPVSim/Assets/FPVSim/Resources/Umgebung/*.ogg (Vorbis, mono, 32 kHz) und, wenn --wav angegeben, WAV daneben.
Aufruf (aus dem Repo-Wurzelordner):  python3 tools/umgebungsklang/synth.py [--nur wasser,wind,...] [--wav DIR]
Die Dauerbetten (Wasser, Wind, Blaetter, Verkehr, Stadt, Regen, Seilbahn) sind exakt periodisch (Rauschen im Frequenzbereich geformt, Modulationen mit ganzen
Zyklen je Schleife) oder per gleitender Ueberblendung geschlossen: an der Schleifennaht entsteht kein Sprung. Jedes Bett gibt es in zwei Laengen (A/B, teilerfremd),
die Unity mit zufaelligem Startpunkt und leicht verschiedener Tonhoehe mischt; die hoerbare Periode wird dadurch zum Vielfachen. Voegel, Glocken und Schiffe sind
Einzelklaenge, die zufaellig und mit Tonhoehenstreuung abgespielt werden (kein Loop).
Klangtreue: Glocken additiv mit den Teiltoenen einer Kirchenglocke (Unterton, Prim, Mollterz, Quinte, Oktave ...), Voegel mit Frequenzverlaeufen je Art."""
import argparse, os, subprocess, sys, wave
import numpy as np
from scipy import signal

FS = 32000
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Resources', 'Umgebung')

# ------------------------------------------------------------------ Werkzeuge

def rfreqs(n): return np.fft.rfftfreq(n, 1.0 / FS)

def shaped_noise(rng, n, gain_fn):
    """Weisses Rauschen, im Frequenzbereich mit gain_fn(f) geformt: exakt periodisch ueber n Samples."""
    spec = np.fft.rfft(rng.standard_normal(n))
    f = rfreqs(n)
    g = gain_fn(np.maximum(f, 1e-3)); g[0] = 0
    return np.fft.irfft(spec * g, n)

def band(f, lo, hi, slope=4.0):
    """Sanfter Bandpass-Verlauf (Flanken in dB/Oktave ca. 6*slope/... dimensionslos)."""
    return 1.0 / (1.0 + (lo / f) ** slope) / (1.0 + (f / hi) ** slope)

def peak(f, fc, q, amp=1.0):
    return amp * np.exp(-0.5 * ((f - fc) / (fc / q)) ** 2)

def periodic_env(rng, n, kmin, kmax, count, depth, floor=0.0):
    """Langsame Huellkurve aus Kosinuswellen mit ganzzahligen Zyklen je Schleife (kmin..kmax); Mittelwert 1."""
    t = np.arange(n) / n
    s = np.zeros(n)
    for _ in range(count):
        k = int(round(np.exp(rng.uniform(np.log(kmin), np.log(kmax + 0.5)))))
        s += rng.uniform(0.4, 1.0) * np.cos(2 * np.pi * (k * t + rng.uniform()))
    s /= max(1e-9, np.abs(s).max())
    e = np.exp(depth * s)
    e /= e.mean()
    return floor + (1 - floor) * e

def add_circ(dst, ev, pos):
    n = len(dst); m = len(ev)
    idx = (np.arange(m) + pos) % n
    np.add.at(dst, idx, ev)

def lowpass(x, fc, order=2):
    return signal.sosfilt(signal.butter(order, fc, 'low', fs=FS, output='sos'), x)

def bandpass(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [lo, hi], 'band', fs=FS, output='sos'), x)

def highpass(x, fc, order=2):
    return signal.sosfilt(signal.butter(order, fc, 'high', fs=FS, output='sos'), x)

def normalize_rms(x, db=-24.0, peak_db=-3.0):
    x = x - x.mean()
    r = np.sqrt(np.mean(x ** 2)); x = x / max(r, 1e-12) * 10 ** (db / 20)
    p = np.abs(x).max()
    lim = 10 ** (peak_db / 20)
    if p > lim:        # weich begrenzen statt hart: tanh ab 60 % der Grenze
        a = 0.6 * lim
        y = np.where(np.abs(x) > a, np.sign(x) * (a + (lim - a) * np.tanh((np.abs(x) - a) / (lim - a))), x)
        x = y
    return x

def normalize_peak(x, db=-3.0):
    return x / max(1e-9, np.abs(x).max()) * 10 ** (db / 20)

def closed_by_crossfade(x, n, xf):
    """x hat n + xf Samples; schliesst die Schleife mit gleitender Ueberblendung (gleiche Leistung) der Schwanzstuecke in den Anfang."""
    t = np.linspace(0, np.pi / 2, xf)
    y = x[:n].copy()
    y[:xf] = x[:xf] * np.sin(t) + x[n:n + xf] * np.cos(t)
    return y

def fade(x, a=0.004, b=0.04):
    n = len(x); y = x.copy()
    na, nb = int(a * FS), int(b * FS)
    y[:na] *= np.linspace(0, 1, na); y[n - nb:] *= np.linspace(1, 0, nb)
    return y

def write_wav(path, x):
    x = np.clip(x, -1, 1)
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(FS)
        w.writeframes((x * 32767).astype('<i2').tobytes())

def save(name, x, wavdir=None, q=4):
    os.makedirs(OUT, exist_ok=True)
    tmp = os.path.join(OUT, '_tmp_' + name + '.wav')
    write_wav(tmp, x)
    dst = os.path.join(OUT, name + '.ogg')
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', tmp, '-c:a', 'libvorbis', '-q:a', str(q), '-ac', '1', dst], check=True)
    if wavdir:
        os.makedirs(wavdir, exist_ok=True); os.replace(tmp, os.path.join(wavdir, name + '.wav'))
    else:
        os.remove(tmp)
    return dst

# ------------------------------------------------------------------ Dauerbetten

def drops_kernel(rng, f0, decay_ms, n=None):
    n = n or int(FS * decay_ms * 6 / 1000)
    t = np.arange(n) / FS
    return np.sin(2 * np.pi * f0 * t) * np.exp(-t / (decay_ms / 1000.0))

def bubbles(rng, n, rate, flo, fhi, amp_pow=2.0, dur=(0.012, 0.05), rise=(1.2, 2.0)):
    """Blasen: aufwaerts gleitende Sinustoene mit schnellem Abklingen (Plaetschern)."""
    out = np.zeros(n)
    cnt = int(rate * n / FS)
    for _ in range(cnt):
        d = rng.uniform(*dur); m = int(d * FS * 4)
        t = np.arange(m) / FS
        f0 = np.exp(rng.uniform(np.log(flo), np.log(fhi)))
        f = f0 * (1 + (rng.uniform(*rise) - 1) * np.minimum(1, t / d))
        ph = 2 * np.pi * np.cumsum(f) / FS
        ev = np.sin(ph) * np.exp(-t / d) * (rng.uniform() ** amp_pow)
        add_circ(out, ev, rng.integers(0, n))
    return out

def water(seed, dur, kind):
    rng = np.random.default_rng(seed)
    n = int(dur * FS)
    if kind == 'rhein':
        # breiter, tiefer Strom: Grundrauschen (Rumpeln), rauschende Waschzone, wenige grosse Blasen
        low = shaped_noise(rng, n, lambda f: band(f, 40, 260, 3) * 1.6)
        mid = shaped_noise(rng, n, lambda f: band(f, 250, 1800, 2.5))
        hi = shaped_noise(rng, n, lambda f: band(f, 1500, 7000, 2))
        env_l = periodic_env(rng, n, 2, 14, 5, 0.5)
        env_m = periodic_env(rng, n, 3, 34, 8, 0.45)
        env_h = periodic_env(rng, n, 3, 30, 8, 0.4)
        x = low * env_l * 1.0 + mid * env_m * 0.9 + hi * env_h * 0.30
        x += bubbles(rng, n, 14, 300, 1800, 2.2) * 0.55
    else:
        # Mosel am Kai: ruhiger, mehr Plaetschern und Anschlagen an der Mauer
        low = shaped_noise(rng, n, lambda f: band(f, 60, 400, 3) * 0.9)
        mid = shaped_noise(rng, n, lambda f: band(f, 350, 2500, 2.5))
        hi = shaped_noise(rng, n, lambda f: band(f, 2000, 8000, 2))
        env_l = periodic_env(rng, n, 2, 18, 5, 0.5)
        env_m = periodic_env(rng, n, 3, 40, 8, 0.5)
        env_h = periodic_env(rng, n, 4, 40, 8, 0.5)
        x = low * env_l * 0.6 + mid * env_m * 0.8 + hi * env_h * 0.26
        x += bubbles(rng, n, 40, 500, 3600, 1.8) * 0.55
        # Wellenschlag: gedaempfte Stoesse in unregelmaessigen Abstaenden
        slaps = np.zeros(n)
        for _ in range(int(dur * 0.5)):
            m = int(0.25 * FS); t = np.arange(m) / FS
            ev = lowpass(rng.standard_normal(m), rng.uniform(250, 600)) * np.exp(-t / rng.uniform(0.05, 0.12))
            add_circ(slaps, ev * rng.uniform(0.3, 1.0), rng.integers(0, n))
        x += slaps * 1.6
    return normalize_rms(x, -23)

def wind(seed, dur):
    rng = np.random.default_rng(seed)
    n = int(dur * FS)
    x = np.zeros(n)
    for fc, q, amp, kmax in [(160, 1.2, 1.0, 9), (420, 1.4, 0.8, 14), (900, 1.6, 0.5, 18), (1900, 1.6, 0.22, 26)]:
        nz = shaped_noise(rng, n, lambda f, fc=fc, q=q: peak(f, fc, q) + 0.05 * band(f, 60, 3000, 2))
        x += nz * periodic_env(rng, n, 1, kmax, 5, 0.9) * amp
    # pfeifende Kanten: schmale Baender, nur in den Boeen
    boe = periodic_env(rng, n, 1, 8, 3, 1.5) ** 3
    for fc in (rng.uniform(520, 640), rng.uniform(800, 980)):
        nz = shaped_noise(rng, n, lambda f, fc=fc: peak(f, fc, 28))
        x += nz * boe / boe.max() * 0.9
    return normalize_rms(x, -24)

def leaves(seed, dur):
    rng = np.random.default_rng(seed)
    n = int(dur * FS)
    air = shaped_noise(rng, n, lambda f: band(f, 1800, 9000, 2.5))
    # Knistern: spitze, kurze Ereignisse in dichter Folge, per FFT-Faltung (periodisch)
    imp = np.zeros(n)
    k = int(dur * 220)
    imp[rng.integers(0, n, k)] = rng.exponential(1.0, k)
    ker = np.exp(-np.arange(int(0.012 * FS)) / (0.003 * FS))
    crackle = np.fft.irfft(np.fft.rfft(imp) * np.fft.rfft(ker, n), n)
    crackle = np.sqrt(np.maximum(crackle, 0))
    rustle = air * (0.35 + 0.65 * crackle / (crackle.mean() * 2.5))
    gust = periodic_env(rng, n, 1, 12, 5, 0.8)
    x = rustle * gust
    x += shaped_noise(rng, n, lambda f: band(f, 300, 1500, 2)) * gust * 0.12
    return normalize_rms(x, -25)

def traffic(seed, dur):
    rng = np.random.default_rng(seed)
    n = int(dur * FS); xf = int(3.0 * FS)
    nn = n + xf
    low = shaped_noise(rng, nn, lambda f: band(f, 35, 220, 3))
    mid = shaped_noise(rng, nn, lambda f: band(f, 220, 1400, 2.5))
    x = low * 1.0 * periodic_env(rng, nn, 2, 10, 4, 0.4) + mid * 0.5 * periodic_env(rng, nn, 3, 24, 5, 0.6)
    # vorbeifahrende Fahrzeuge: Rauschband mit wandernder Mitte (Doppler-aehnlich), Gauss-Huelle 2 bis 5 s
    for _ in range(int(dur / 4.0)):
        w = rng.uniform(1.5, 3.2); m = int(w * 6 * FS); t = (np.arange(m) / FS - w * 3) / w
        env = np.exp(-0.5 * t ** 2) * rng.uniform(0.2, 1.0)
        nz = rng.standard_normal(m)
        fc = 700 * (1.0 + 0.35 * np.tanh(-t * 1.5)) * rng.uniform(0.8, 1.3)
        # zeitvariabler Bandpass durch Mischen zweier fester Baender
        lo = bandpass(nz, 150, 600); hi = bandpass(nz, 600, 2600)
        mix = 0.5 + 0.5 * np.tanh(-t * 1.5)
        ev = (lo * mix + hi * (1 - mix)) * env * 1.4
        pos = rng.integers(0, nn - m)
        x[pos:pos + m] += ev
    x = closed_by_crossfade(x, n, xf)
    return normalize_rms(x, -24)

def voice(rng, n, f0_base):
    """Eine 'Stimme' ohne Sprache: Pulszug mit wanderndem Grundton, Formanten wechseln im Silbentakt, Pausen. Kein verstaendlicher Inhalt."""
    out = np.zeros(n)
    pos = rng.integers(0, int(FS * 1.5))
    while pos < n:
        wl = rng.uniform(0.25, 0.9)                           # ein 'Wort'
        m = int(wl * FS)
        if pos + m >= n: break
        t = np.arange(m) / FS
        f0 = f0_base * (1 + 0.12 * np.sin(2 * np.pi * rng.uniform(0.7, 2.0) * t + rng.uniform(0, 6.28)) + 0.05 * np.linspace(rng.uniform(-1, 1), 0, m))
        ph = np.cumsum(f0) / FS
        pulses = np.sin(2 * np.pi * ph) ** 3 * 0 + signal.sawtooth(2 * np.pi * ph, 0.2)     # Zahnwelle als Glottis
        syl = int(max(1, wl * rng.uniform(3, 6)))
        seg = np.zeros(m)
        edges = np.linspace(0, m, syl + 1).astype(int)
        for a, b in zip(edges[:-1], edges[1:]):
            f1, f2 = rng.uniform(300, 800), rng.uniform(900, 2300)
            sos = np.vstack([signal.butter(2, [f1 * 0.85, f1 * 1.2], 'band', fs=FS, output='sos'), signal.butter(2, [f2 * 0.88, f2 * 1.15], 'band', fs=FS, output='sos')])
            piece = signal.sosfilt(sos, pulses[a:b]) * 3
            h = np.hanning(b - a)
            seg[a:b] += piece * h
        env = np.hanning(m) ** 0.5
        out[pos:pos + m] += seg * env * rng.uniform(0.3, 1.0)
        pos += m + int(rng.uniform(0.25, 2.2) * FS)
    return out

def city(seed, dur):
    rng = np.random.default_rng(seed)
    n = int(dur * FS); xf = int(3.0 * FS); nn = n + xf
    x = np.zeros(nn)
    for i in range(15):
        x += voice(rng, nn, rng.choice([105, 120, 140, 190, 215, 240])) * rng.uniform(0.4, 1.0)
    # Hintergrundrauschen der Strasse und Stimmengrund
    x = x / max(1e-9, np.abs(x).max()) * 0.8
    x += shaped_noise(rng, nn, lambda f: band(f, 150, 1200, 2)) * 0.25 * periodic_env(rng, nn, 2, 12, 3, 0.4)
    # Klirren von Geschirr/Glaesern, Schritte auf Pflaster
    for _ in range(int(dur * 0.35)):
        m = int(0.25 * FS); t = np.arange(m) / FS
        f = rng.uniform(2600, 6200); ev = (np.sin(2 * np.pi * f * t) + 0.6 * np.sin(2 * np.pi * f * 1.52 * t + 1)) * np.exp(-t / rng.uniform(0.02, 0.07))
        add_circ(x, ev * rng.uniform(0.05, 0.28), rng.integers(0, nn))
    for _ in range(int(dur * 1.1)):
        m = int(0.05 * FS); t = np.arange(m) / FS
        ev = lowpass(rng.standard_normal(m), rng.uniform(900, 2500)) * np.exp(-t / 0.008)
        add_circ(x, ev * rng.uniform(0.04, 0.2), rng.integers(0, nn))
    x = closed_by_crossfade(x, n, xf)
    return normalize_rms(x, -25)

def drop_kernels(rng, count):
    """Tropfenklaenge: kurze Rauschstoesse unterschiedlicher Mittenfrequenz und Dauer (breitbandig, nicht tonal)."""
    ks = []
    for _ in range(count):
        fc = np.exp(rng.uniform(np.log(1800), np.log(10500)))
        dms = rng.uniform(1.5, 7.0)
        m = int(FS * dms * 6 / 1000); t = np.arange(m) / FS
        nz = bandpass(rng.standard_normal(m + 64), fc * 0.6, min(fc * 1.6, 15000))[64:]
        ks.append(nz * np.exp(-t / (dms / 1000.0)))
    return ks

def rain(seed, dur, heavy):
    rng = np.random.default_rng(seed)
    n = int(dur * FS)
    acc = np.zeros(n)
    rate = 2600 if heavy else 330
    kernels = drop_kernels(rng, 40)
    spec_sum = np.zeros(n // 2 + 1, dtype=complex)
    per = int(rate * dur / len(kernels))
    for ker in kernels:
        imp = np.zeros(n)
        imp[rng.integers(0, n, per)] = rng.exponential(1.0, per) ** 1.3
        spec_sum += np.fft.rfft(imp) * np.fft.rfft(ker, n)
    acc = np.fft.irfft(spec_sum, n)
    hiss = shaped_noise(rng, n, lambda f: band(f, 1500, 9500, 2))
    pad = shaped_noise(rng, n, lambda f: band(f, 120, 900, 2))
    if heavy:
        x = acc * 0.5 + hiss * 0.9 * periodic_env(rng, n, 2, 14, 5, 0.2) + pad * 0.55 * periodic_env(rng, n, 2, 14, 5, 0.3)
    else:
        x = acc * 1.0 + hiss * 0.18 * periodic_env(rng, n, 2, 14, 5, 0.3) + pad * 0.07
    return normalize_rms(x, -26 if not heavy else -22)

def seilbahn(seed, dur, kind):
    rng = np.random.default_rng(seed)
    n = int(dur * FS); t = np.arange(n) / FS
    if kind == 'motor':
        # Station: Getriebesurren (Zahneingriff), Antriebsmotor, Rollen der Umlenkscheibe, gelegentliches Klacken der Kabinen-Laufwerke
        f0 = round(48.0 * dur) / dur          # ganze Zyklen je Schleife
        x = np.zeros(n)
        for h, a in [(1, 0.9), (2, 0.55), (3, 0.35), (4, 0.2), (6, 0.12), (8, 0.08)]:
            wob = 0.004 * np.sin(2 * np.pi * (3 / dur) * t + rng.uniform(0, 6))
            x += a * np.sin(2 * np.pi * (f0 * h * t) + wob * h * 20 + rng.uniform(0, 6.28))
        gear = round(520.0 * dur) / dur
        x += 0.18 * np.sin(2 * np.pi * gear * t + 0.5 * np.sin(2 * np.pi * (5 / dur) * t)) * periodic_env(rng, n, 2, 9, 3, 0.4)
        x += shaped_noise(rng, n, lambda f: band(f, 150, 1400, 2)) * 0.45 * periodic_env(rng, n, 2, 14, 4, 0.4)
        # rollendes Seil auf der Scheibe
        x += shaped_noise(rng, n, lambda f: band(f, 600, 3500, 2)) * 0.12
        for _ in range(int(dur / 18)):
            m = int(0.3 * FS); tt = np.arange(m) / FS
            ev = (np.sin(2 * np.pi * 180 * tt) + lowpass(rng.standard_normal(m), 1800) * 1.5) * np.exp(-tt / 0.03)
            add_circ(x, ev * 0.9, rng.integers(0, n))
        return normalize_rms(x, -25)
    # Seil und Rollenbatterien: Rauschen 200 bis 2500 Hz, rhythmisches Klacken beim Ueberfahren der Stuetzenrollen
    x = shaped_noise(rng, n, lambda f: band(f, 180, 2600, 2.2)) * periodic_env(rng, n, 2, 12, 4, 0.5)
    x += shaped_noise(rng, n, lambda f: band(f, 40, 180, 3)) * 0.5
    per = dur / round(dur / 1.9)               # periodisch: ein Wagen alle ~1,9 s ueber eine Rollenbatterie
    for i in range(int(round(dur / per))):
        for j in range(6):                      # 6 Rollen hintereinander
            m = int(0.06 * FS); tt = np.arange(m) / FS
            ev = np.sin(2 * np.pi * rng.uniform(280, 420) * tt) * np.exp(-tt / 0.012) + lowpass(rng.standard_normal(m), 3000) * np.exp(-tt / 0.006)
            add_circ(x, ev * rng.uniform(0.55, 0.9), int((i * per + j * 0.048) * FS))
    return normalize_rms(x, -25)

# ------------------------------------------------------------------ Glocken

BELL_HZ = [196.0, 233.0, 175.0, 262.0]   # Grundtoene (Schlagton) der vier Glocken; muss zu Klang.cs (GlockenGrundHz) passen

def bell(hz, seed, dur=11.0):
    rng = np.random.default_rng(seed)
    n = int(dur * FS); t = np.arange(n) / FS
    # Teiltoene einer Glocke relativ zum Schlagton (Prim): Unterton 0,5, Prim 1, Mollterz 1,2, Quinte 1,5, Oktave 2, Dezime 2,5, Duodezime 3, Doppeloktave 4, 5, 6
    parts = [(0.5, 0.80, 11.0), (1.0, 1.00, 9.0), (1.2, 0.55, 7.0), (1.5, 0.45, 6.0), (2.0, 0.60, 4.5), (2.5, 0.30, 3.0), (3.0, 0.28, 2.4), (4.0, 0.22, 1.7), (5.0, 0.10, 1.0), (6.0, 0.07, 0.7), (7.1, 0.05, 0.55), (9.0, 0.04, 0.4), (11.2, 0.03, 0.28)]
    x = np.zeros(n)
    for r, a, tau in parts:
        f = hz * r * (1 + rng.uniform(-0.0015, 0.0015))
        beat = rng.uniform(0.4, 2.2)                         # leichte Schwebung: jede Glocke hat zwei nahe Toene
        ph = rng.uniform(0, 6.28)
        sig = np.sin(2 * np.pi * f * t + ph) + 0.55 * np.sin(2 * np.pi * (f + beat) * t + ph * 1.7)
        x += a * sig * np.exp(-t / tau * 1.0)
    # Anschlag des Kloeppels: kurzes, dumpfes Rauschen
    m = int(0.03 * FS); tt = np.arange(m) / FS
    click = lowpass(rng.standard_normal(m), 5500) * np.exp(-tt / 0.008)
    x[:m] += click * 1.6
    x *= np.minimum(1, t / 0.004)
    return fade(normalize_peak(x, -3), 0.0, 0.2)

# ------------------------------------------------------------------ Voegel

def tone(freq, env, harm=((1, 1.0),), noise=0.0, rng=None):
    ph = 2 * np.pi * np.cumsum(freq) / FS
    x = sum(a * np.sin(h * ph) for h, a in harm)
    if noise and rng is not None:
        x = x + noise * rng.standard_normal(len(freq)) * 0.3
    return x * env

def adsr(n, a, d, s, r):
    e = np.ones(n) * s
    na, nd, nr = int(a * n), int(d * n), int(r * n)
    e[:na] = np.linspace(0, 1, max(na, 1))
    e[na:na + nd] = np.linspace(1, s, max(nd, 1))[:len(e[na:na + nd])]
    e[n - nr:] = np.linspace(s, 0, max(nr, 1))
    return e

def seq(parts, gaps):
    out = []
    for p, g in zip(parts, gaps):
        out.append(p); out.append(np.zeros(int(g * FS)))
    return np.concatenate(out)

def glide(f0, f1, n, curve=1.0):
    u = np.linspace(0, 1, n) ** curve
    return f0 + (f1 - f0) * u

def amsel(rng):
    notes = []
    base = rng.uniform(1500, 2100)
    for i in range(rng.integers(4, 8)):
        d = rng.uniform(0.15, 0.38); n = int(d * FS)
        f0 = base * rng.uniform(0.8, 1.7); f1 = f0 * rng.uniform(0.7, 1.45)
        f = glide(f0, f1, n, 1.2) * (1 + 0.012 * np.sin(2 * np.pi * rng.uniform(15, 40) * np.arange(n) / FS) * (rng.uniform() < 0.4))
        notes.append(tone(f, adsr(n, 0.12, 0.2, 0.7, 0.3), ((1, 1), (2, 0.28), (3, 0.08))))
    gaps = [rng.uniform(0.05, 0.16) for _ in notes]
    x = seq(notes, gaps)
    if rng.uniform() < 0.6:                                  # leiser Schlusstriller
        n = int(rng.uniform(0.35, 0.7) * FS); tt = np.arange(n) / FS
        f = rng.uniform(3200, 4300) + 600 * np.sin(2 * np.pi * rng.uniform(14, 20) * tt)
        x = np.concatenate([x, np.zeros(int(0.08 * FS)), tone(f, adsr(n, 0.1, 0.1, 0.6, 0.3) * 0.25, ((1, 1), (2, 0.1)))])
    return x

def meise(rng):
    parts = []; gaps = []
    for r in range(rng.integers(2, 5)):
        for _ in range(2):
            n = int(rng.uniform(0.05, 0.08) * FS)
            f0 = rng.uniform(5200, 6800)
            parts.append(tone(glide(f0, f0 * 1.15, n), adsr(n, 0.2, 0.2, 0.7, 0.3), ((1, 1), (2, 0.12)))); gaps.append(0.04)
        n = int(rng.uniform(0.10, 0.16) * FS); tt = np.arange(n) / FS
        f = glide(3600, 3000, n) * (1 + 0.03 * np.sin(2 * np.pi * 70 * tt))
        parts.append(tone(f, adsr(n, 0.1, 0.2, 0.8, 0.3) * 0.9, ((1, 1), (2, 0.5), (3, 0.3), (4, 0.12)))); gaps.append(rng.uniform(0.12, 0.22))
    return seq(parts, gaps)

def rotkehlchen(rng):
    parts = []; gaps = []
    f = rng.uniform(5800, 7200)
    for i in range(rng.integers(10, 18)):
        n = int(rng.uniform(0.04, 0.11) * FS)
        f0 = f * rng.uniform(0.75, 1.1); f1 = f0 * rng.uniform(0.55, 0.9)
        parts.append(tone(glide(f0, f1, n), adsr(n, 0.2, 0.2, 0.6, 0.3), ((1, 1), (2, 0.07)))); gaps.append(rng.uniform(0.015, 0.09))
        f *= rng.uniform(0.9, 0.99)
    return seq(parts, gaps) * 0.8

def taube(rng):
    parts = []; gaps = []
    base = rng.uniform(430, 560)
    pat = [0.28, 0.16, 0.16, 0.30, 0.16][:rng.integers(4, 6)]
    for i, d in enumerate(pat):
        n = int(d * FS); tt = np.arange(n) / FS
        f = glide(base * (1.15 if i == 0 else 1.0), base * 0.95, n)
        parts.append(tone(f, adsr(n, 0.25, 0.3, 0.75, 0.35) * (1.0 if i % 2 == 0 else 0.8), ((1, 1), (2, 0.35), (3, 0.08)))); gaps.append(0.06 if i != 0 else 0.16)
    return seq(parts, gaps) * 0.9

def kraehe(rng):
    parts = []; gaps = []
    for _ in range(rng.integers(1, 4)):
        d = rng.uniform(0.28, 0.5); n = int(d * FS); tt = np.arange(n) / FS
        f0 = rng.uniform(150, 250) * (1 + 0.1 * np.exp(-tt / 0.1))
        ph = np.cumsum(f0) / FS
        pulses = signal.sawtooth(2 * np.pi * ph, 0.1)
        sos = np.vstack([signal.butter(2, [900, 1250], 'band', fs=FS, output='sos'), signal.butter(2, [1700, 2300], 'band', fs=FS, output='sos')])
        x = signal.sosfilt(sos, pulses) * 3.0 + 0.2 * highpass(rng.standard_normal(n), 800)
        parts.append(x * adsr(n, 0.05, 0.3, 0.7, 0.3)); gaps.append(rng.uniform(0.2, 0.45))
    return seq(parts, gaps)

def moewe(rng):
    parts = []; gaps = []
    top = rng.uniform(2200, 3000); k = rng.integers(3, 6)
    for i in range(k):
        d = rng.uniform(0.3, 0.55) * (1 + 0.1 * i); n = int(d * FS); tt = np.arange(n) / FS
        f = np.interp(np.linspace(0, 1, n), [0, 0.25, 1], [top * 0.55, top, top * 0.62]) * (1 - 0.03 * i)
        x = tone(f, adsr(n, 0.1, 0.2, 0.8, 0.3), ((1, 1), (2, 0.5), (3, 0.25), (4, 0.1)), noise=0.5, rng=rng)
        parts.append(x * (0.95 ** i)); gaps.append(rng.uniform(0.08, 0.18))
    return seq(parts, gaps)

def spatz(rng):
    parts = []; gaps = []
    for _ in range(rng.integers(3, 9)):
        n = int(rng.uniform(0.05, 0.11) * FS); tt = np.arange(n) / FS
        f = rng.uniform(2400, 4200) * (1 + 0.25 * np.sin(2 * np.pi * rng.uniform(25, 55) * tt))
        parts.append(tone(f, adsr(n, 0.1, 0.3, 0.6, 0.3), ((1, 1), (2, 0.5), (3, 0.3)), noise=0.8, rng=rng) * rng.uniform(0.6, 1.0)); gaps.append(rng.uniform(0.04, 0.2))
    return seq(parts, gaps)

def zilpzalp(rng):
    parts = []; gaps = []
    fa, fb = rng.uniform(4600, 5200), rng.uniform(3700, 4200)
    for i in range(rng.integers(6, 13)):
        f0 = fa if i % 2 == 0 else fb
        n = int(rng.uniform(0.06, 0.09) * FS)
        parts.append(tone(glide(f0 * 1.04, f0 * 0.94, n), adsr(n, 0.15, 0.2, 0.7, 0.3), ((1, 1), (2, 0.12))) * rng.uniform(0.8, 1.0)); gaps.append(rng.uniform(0.14, 0.2))
    return seq(parts, gaps)

BIRDS = [('amsel', amsel, 6), ('meise', meise, 6), ('rotkehlchen', rotkehlchen, 6), ('taube', taube, 3), ('kraehe', kraehe, 4), ('moewe', moewe, 5), ('spatz', spatz, 5), ('zilpzalp', zilpzalp, 4)]

# ------------------------------------------------------------------ Schiffe

def ship_engine(seed, dur=36.0):
    """Langsamer Schiffsdiesel aus der Ferne: Zuendstoesse (etwa 11 Hz, leicht unregelmaessig) regen Resonanzen des Rumpfes bei 70 bis 300 Hz an, dazu Maschinenraumrauschen und Bugwelle."""
    rng = np.random.default_rng(seed)
    n = int(dur * FS)
    fz = round(11.0 * dur) / dur
    imp = np.zeros(n)
    per = FS / fz
    for i in range(int(round(fz * dur))):
        imp[int(i * per + rng.normal(0, 0.0012 * FS)) % n] += rng.uniform(0.75, 1.0)
    acc = np.zeros(n)
    for f0, tau, a in [(72, 0.045, 1.0), (118, 0.035, 0.9), (190, 0.028, 0.6), (290, 0.02, 0.35), (460, 0.012, 0.18)]:
        m = int(tau * 7 * FS); tt = np.arange(m) / FS
        ker = np.sin(2 * np.pi * f0 * tt) * np.exp(-tt / tau) * a
        acc += np.fft.irfft(np.fft.rfft(imp) * np.fft.rfft(ker, n), n)
    x = acc * periodic_env(rng, n, 1, 6, 3, 0.25)
    x += shaped_noise(rng, n, lambda f: band(f, 60, 700, 3)) * 0.35 * periodic_env(rng, n, 2, 9, 3, 0.3)
    x += shaped_noise(rng, n, lambda f: band(f, 500, 4000, 2)) * 0.10 * periodic_env(rng, n, 3, 24, 4, 0.5)     # Bugwelle und Schraube
    x = highpass(x, 35, 2)
    return normalize_rms(x, -24)

def horn(seed):
    rng = np.random.default_rng(seed)
    parts = []
    for f, d in [(196.0, 0.5), (247.0, 1.7)]:
        n = int(d * FS); t = np.arange(n) / FS
        x = np.zeros(n)
        for h, a in [(1, 1.0), (2, 0.7), (3, 0.6), (4, 0.4), (5, 0.3), (6, 0.2), (7, 0.12)]:
            x += a * np.sin(2 * np.pi * f * h * t * (1 + 0.0008 * np.sin(2 * np.pi * 5 * t)))
        x += 0.5 * np.sin(2 * np.pi * f * 1.5 * t)      # gestimmter Doppelton
        x *= adsr(n, 0.06, 0.1, 0.9, 0.25)
        parts.append(x)
    x = np.concatenate([parts[0], np.zeros(int(0.1 * FS)), parts[1]])
    return fade(normalize_peak(lowpass(x, 3500), -4), 0.0, 0.05)

# ------------------------------------------------------------------ Hauptprogramm

DAUER = {'a': 41.0, 'b': 53.0}      # teilerfremde Laengen in Sekunden

def build(nur, wavdir):
    made = []
    def want(g): return nur is None or g in nur
    if want('wasser'):
        for k, (kind, s0) in enumerate([('rhein', 100), ('mosel', 200)]):
            for v, seed in (('a', s0), ('b', s0 + 1)):
                made.append(save('wasser_%s_%s' % (kind, v), water(seed, DAUER[v], kind), wavdir))
    if want('wind'):
        for v, s in (('a', 300), ('b', 301)): made.append(save('wind_' + v, wind(s, DAUER[v]), wavdir))
    if want('blaetter'):
        for v, s in (('a', 400), ('b', 401)): made.append(save('blaetter_' + v, leaves(s, DAUER[v]), wavdir))
    if want('verkehr'):
        for v, s in (('a', 500), ('b', 501)): made.append(save('verkehr_' + v, traffic(s, DAUER[v]), wavdir))
    if want('stadt'):
        for v, s in (('a', 600), ('b', 601)): made.append(save('stadt_' + v, city(s, DAUER[v]), wavdir))
    if want('regen'):
        for v, s in (('a', 700), ('b', 701)):
            made.append(save('regen_leicht_' + v, rain(s, DAUER[v], False), wavdir))
            made.append(save('regen_stark_' + v, rain(s + 10, DAUER[v], True), wavdir))
    if want('seilbahn'):
        made.append(save('seilbahn_motor', seilbahn(800, 24.0, 'motor'), wavdir))
        made.append(save('seilbahn_seil', seilbahn(801, 38.0, 'seil'), wavdir))
    if want('glocken'):
        for i, hz in enumerate(BELL_HZ): made.append(save('glocke_%d' % i, bell(hz, 900 + i), wavdir, q=6))
    if want('voegel'):
        for ai, (name, fn, nvar) in enumerate(BIRDS):
            for v in range(nvar):
                rng = np.random.default_rng(1000 + ai * 50 + v)
                x = fade(normalize_peak(fn(rng), -6), 0.004, 0.05)
                made.append(save('vogel_%s_%d' % (name, v), x, wavdir, q=5))
    if want('schiff'):
        made.append(save('schiff_diesel', ship_engine(1200), wavdir))
        made.append(save('schiff_horn', horn(1201), wavdir, q=6))
    return made

if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('--nur', default=None); ap.add_argument('--wav', default=None)
    a = ap.parse_args()
    nur = a.nur.split(',') if a.nur else None
    made = build(nur, a.wav)
    tot = sum(os.path.getsize(p) for p in made)
    print(len(made), 'Dateien,', round(tot / 1e6, 2), 'MB')
