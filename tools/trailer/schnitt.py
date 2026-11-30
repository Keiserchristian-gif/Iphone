"""Schneidet die aufgenommenen Szenen zum Trailer: Bildfolge + Musik + mitgeschriebene Spielgeräusche.
Aufruf: TRAILER_OUT=<Ordner mit Szenen> python3 schnitt.py <ziel.mp4>"""
import os, sys, json, subprocess, random, shutil
import numpy as np
OUT = os.environ['TRAILER_OUT']; SND = os.path.join(os.path.dirname(__file__), '../../prototype/assets/snd'); SR = 44100; FPS = 30
ORDER = ['pg_idee', 'alt_0', 'alt_1', 'alt_2', 'pg_zahlen', 'pg_titel', 'kl_ritter', 'kl_jaeger', 'kl_magier', 'kl_schurke', 'welt', 'th_0', 'th_1', 'th_2', 'th_3', 'th_4', 'beute', 'boss', 'pg_ende']
SNDN = {'swing': 2, 'hit': 3, 'clang': 2, 'hurt': 2, 'bones': 2, 'ghoul': 2, 'ogre': 2, 'slime': 2, 'coin': 2}
random.seed(7)
def dec(name):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(SND, name + '.mp3'), '-ac', '2', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True).stdout
    return np.frombuffer(raw, dtype=np.float32).reshape(-1, 2).astype(np.float64)
cache = {}
def buf(name):
    if name not in cache:
        cache[name] = dec(name) if os.path.exists(os.path.join(SND, name + '.mp3')) else None
    return cache[name]
# Bilder in einer Reihe verlinken
allf = os.path.join(OUT, '_alle'); shutil.rmtree(allf, ignore_errors=True); os.makedirs(allf)
n = 0; starts = {}; events = []
for sc in ORDER:
    d = os.path.join(OUT, sc); meta = json.load(open(os.path.join(d, 'meta.json'))); starts[sc] = n / FPS
    last = {}
    for t, k, vol, rate in meta['sfx']:
        if t - last.get(k, -1) < .05: continue          # das Spiel selbst drosselt gleiche Geräusche
        last[k] = t; events.append((n / FPS + t, k, vol, rate))
    for i in range(meta['frames']):
        os.symlink(os.path.join(d, '%05d.jpg' % i), os.path.join(allf, '%06d.jpg' % n)); n += 1
total = n / FPS; print('Länge %.2f s, %d Bilder, %d Geräusche' % (total, n, len(events))); print({k: round(v, 2) for k, v in starts.items()})
mix = np.zeros((int((total + .5) * SR), 2))
def add(t, a, g):
    i = int(t * SR)
    if i >= len(mix) or a is None: return
    a = a[:len(mix) - i]; mix[i:i + len(a)] += a * g
# Musik: der laute Teil des Boss-Stücks setzt genau mit dem Titel ein
mus = buf('mus_boss'); env = np.abs(mus[:, 0]); win = SR // 10
rms = np.array([np.sqrt(np.mean(env[i:i + win] ** 2)) for i in range(0, len(env) - win, win)])
seg = rms[150:200]; drop = (150 + int(np.argmax(seg > (rms[100:150].mean() + rms[200:300].mean()) / 2))) / 10
T_TITEL = starts['pg_titel'] + .2; off = drop - T_TITEL; print('Musik-Einsatz bei %.1f s im Stück, Titel bei %.2f s' % (drop, T_TITEL))
m = mus[int(max(0, off) * SR):]
if off < 0: m = np.concatenate([np.zeros((int(-off * SR), 2)), m])
m = np.concatenate([m, mus])[:len(mix)] if len(m) < len(mix) else m[:len(mix)]
g = np.ones(len(m)); fi = int(1.2 * SR); g[:fi] = np.linspace(0, 1, fi); fo = int(2.2 * SR); g[-fo:] = np.linspace(1, 0, fo)
# während der Entstehungs-Szenen etwas leiser, ab dem Titel volle Lautstärke
pre = int(T_TITEL * SR); g[:pre] *= .8
mix[:len(m)] += m * g[:, None] * .95
# Spielgeräusche
for t, k, vol, rate in events:
    name = k + str(random.randint(1, SNDN[k])) if k in SNDN else k
    a = buf(name)
    if a is None: continue
    if abs(rate - 1) > .03:
        idx = np.arange(0, len(a) - 1, rate); a = np.stack([np.interp(idx, np.arange(len(a)), a[:, c]) for c in (0, 1)], axis=1)
    add(t, a, .5 * min(1.2, vol))
# Akzente: Einschlag zum Titel, Donner und Fanfare
add(T_TITEL - .02, buf('slam'), 1.1); add(T_TITEL, buf('thunder'), .9); add(T_TITEL + .05, buf('bossroar'), .5)
add(starts['pg_ende'], buf('slam'), .9); add(starts['pg_ende'] + .1, buf('victory'), .7)
for sc in ORDER:
    if sc.startswith(('kl_', 'th_', 'welt', 'beute', 'alt_')): add(starts[sc] - .03, buf('swingh'), .55)
for i in range(4): add(1.9 + i * .675 - .03, buf('swing1'), .5)
mix = np.tanh(mix * 1.05) * .97          # weiche Begrenzung statt Übersteuern
wav = os.path.join(OUT, '_ton.f32'); mix.astype(np.float32).tofile(wav)
ziel = sys.argv[1]
subprocess.check_call(['ffmpeg', '-v', 'error', '-y', '-framerate', str(FPS), '-i', os.path.join(allf, '%06d.jpg'), '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', wav,
    '-c:v', 'libx264', '-preset', 'slow', '-crf', '21', '-maxrate', '7M', '-bufsize', '14M', '-pix_fmt', 'yuv420p', '-profile:v', 'high', '-movflags', '+faststart',
    '-c:a', 'aac', '-b:a', '192k', '-shortest', ziel])
print(ziel, round(os.path.getsize(ziel) / 1e6, 1), 'MB')
klein = ziel.replace('.mp4', '-720p.mp4')
subprocess.check_call(['ffmpeg', '-v', 'error', '-y', '-i', ziel, '-vf', 'scale=1280:720:flags=lanczos', '-c:v', 'libx264', '-preset', 'slow', '-crf', '25', '-maxrate', '2000k', '-bufsize', '4M', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', '-c:a', 'aac', '-b:a', '128k', klein])
print(klein, round(os.path.getsize(klein) / 1e6, 1), 'MB')
