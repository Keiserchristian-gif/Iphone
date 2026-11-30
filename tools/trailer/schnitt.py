"""Schneidet die aufgenommenen Szenen zum Trailer: Bildfolge + Musik + mitgeschriebene Spielgeräusche.
Aufruf: TRAILER_OUT=<Ordner mit Szenen> python3 schnitt.py <ziel.mp4>"""
import os, sys, json, subprocess, random, shutil
import numpy as np
HOCH = os.environ.get('TRAILER_FORMAT') == 'hoch'
OUT = os.environ['TRAILER_OUT'] + ('_hoch' if HOCH else ''); SND = os.path.join(os.path.dirname(__file__), '../../prototype/assets/snd'); SR = 44100; FPS = 30
ORDER = ['pg_idee', 'alt_0', 'alt_1', 'alt_2', 'pg_zahlen', 'pg_titel', 'kl_ritter', 'kl_jaeger', 'kl_magier', 'kl_schurke', 'welt', 'th_0', 'th_1', 'th_2', 'th_3', 'th_4', 'beute', 'boss', 'pg_ende']
SNDN = {'swing': 2, 'hit': 3, 'clang': 2, 'hurt': 2, 'bones': 2, 'ghoul': 2, 'ogre': 2, 'slime': 2, 'coin': 2}
random.seed(7)
HERE = os.path.dirname(os.path.abspath(__file__))
# Sprecher: (Szene, Sekunden nach Szenenbeginn, Datei). Texte stehen in sprecher/texte.txt
STIMME = [('pg_idee', .2, 0), ('pg_idee', 2.85, 1), ('alt_0', .15, 2), ('alt_1', .15, 3), ('alt_2', .1, 4), ('pg_zahlen', .25, 5), ('pg_zahlen', 5.0, 6),
          ('pg_titel', .8, 7), ('pg_titel', 2.55, 8), ('kl_ritter', .4, 9), ('kl_jaeger', .2, 10), ('kl_magier', .2, 11), ('kl_schurke', .2, 12),
          ('welt', .15, 13), ('th_0', .2, 14), ('beute', .9, 15), ('boss', .6, 16), ('pg_ende', .5, 17)]
TEMPO = {13: 1.07, 14: 1.07}     # zwei lange Zeilen etwas zügiger, damit die nächste rechtzeitig einsetzt
def stimme(i):
    '''Sprecherzeile laden, lange Pausen kürzen, Ränder beschneiden, dann Bass, Druck und etwas Hall dazugeben.'''
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(HERE, 'sprecher', 'z%02d.mp3' % i), '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True).stdout
    a = np.frombuffer(raw, dtype=np.float32).astype(np.float64); k = int(.02 * SR)
    env = np.convolve(np.abs(a), np.ones(k) / k, 'same'); laut = env > .012; idx = np.where(laut)[0]
    a = a[max(0, idx[0] - int(.03 * SR)):idx[-1] + int(.08 * SR)]; laut = laut[max(0, idx[0] - int(.03 * SR)):idx[-1] + int(.08 * SR)]
    out = []; i0 = 0; n = len(a); j = 0; keep = int(.12 * SR); mn = int(.3 * SR)
    while j < n:
        if not laut[j]:
            e = j
            while e < n and not laut[e]: e += 1
            if e - j > mn and e < n: out.append(a[i0:j + keep]); i0 = e - keep
            j = e
        else: j += 1
    out.append(a[i0:]); a = np.concatenate(out); a /= max(.2, np.abs(a).max())
    fx = ('atempo=%.2f,' % TEMPO[i] if i in TEMPO else '') + 'highpass=f=55,equalizer=f=105:t=q:w=1:g=4,equalizer=f=3200:t=q:w=1.2:g=2.5,acompressor=threshold=0.12:ratio=3.5:attack=4:release=140:makeup=2.2,apad=pad_dur=0.9,aecho=0.9:0.55:75|150|290:0.2|0.13|0.07'
    r = subprocess.run(['ffmpeg', '-v', 'error', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-af', fx, '-ac', '2', '-f', 'f32le', '-'], input=a.astype(np.float32).tobytes(), capture_output=True).stdout
    return np.frombuffer(r, dtype=np.float32).reshape(-1, 2).astype(np.float64), len(a) / SR / TEMPO.get(i, 1)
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
N = int((total + .5) * SR); mix = np.zeros((N, 2)); musik = np.zeros((N, 2)); sprech = np.zeros((N, 2))
def add(t, a, g, ziel=None):
    ziel = mix if ziel is None else ziel; i = int(max(0, t) * SR)
    if i >= N or a is None: return
    a = a[:N - i]; ziel[i:i + len(a)] += a * g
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
musik[:len(m)] += m * g[:, None] * .95
# vor dem Einsatz der Musik: leises Gewölbe-Rauschen, damit der Anfang nicht stumm ist
amb = buf('amb_dungeon'); la = min(len(amb), int((max(0, -off) + 2.5) * SR)); ga = np.ones(la); ga[:int(.4 * SR)] = np.linspace(0, 1, int(.4 * SR)); ga[-int(2.2 * SR):] = np.linspace(1, 0, int(2.2 * SR)); musik[:la] += amb[:la] * ga[:, None] * .7
# Spielgeräusche
for t, k, vol, rate in events:
    name = k + str(random.randint(1, SNDN[k])) if k in SNDN else k
    a = buf(name)
    if a is None: continue
    if abs(rate - 1) > .03:
        idx = np.arange(0, len(a) - 1, rate); a = np.stack([np.interp(idx, np.arange(len(a)), a[:, c]) for c in (0, 1)], axis=1)
    add(t, a, .5 * min(1.2, vol))
# Akzente: Einschlag zum Titel, Donner und Fanfare
add(T_TITEL - .02, buf('slam'), 1.1); add(T_TITEL, buf('thunder'), .7); add(T_TITEL + .05, buf('bossroar'), .35)
add(starts['pg_ende'], buf('slam'), .9); add(starts['pg_ende'] + .1, buf('victory'), .7)
for sc in ORDER:
    if sc.startswith(('kl_', 'th_', 'welt', 'beute', 'alt_')): add(starts[sc] - .03, buf('swingh'), .55)
for i in range(4): add(2.7 + i * .775 - .03, buf('swing1'), .5)
# Sprecher einsetzen; jede Zeile wartet, bis die vorige zu Ende ist
frei = 0; aktiv = np.zeros(N)
for sc, dt, i in STIMME:
    a, dauer = stimme(i); t = max(starts[sc] + dt, frei + .12); frei = t + dauer
    add(t, a, 1.5 if t < T_TITEL else 2.0, sprech); aktiv[int(t * SR):int((t + dauer) * SR)] = 1
    print('  Stimme %02d  %5.2f–%5.2f s  (%s +%.2f)' % (i, t, t + dauer, sc, t - starts[sc]))
# Musik und Geräusche weichen der Stimme: schnell absenken, langsam zurückkommen
k1 = int(.12 * SR); duck = np.convolve(aktiv, np.ones(k1) / k1, 'same'); k2 = int(.35 * SR)
duck = np.maximum(duck, np.convolve(duck, np.ones(k2) / k2, 'same'))
tief = np.where(np.arange(N) / SR < T_TITEL, .55, .78)     # im lauten Teil stärker absenken
mix = musik * (1 - tief * duck)[:, None] + mix * (1 - .7 * duck)[:, None] + sprech
mix = np.tanh(mix * 1.05) * .97          # weiche Begrenzung statt Übersteuern
wav = os.path.join(OUT, '_ton.f32'); mix.astype(np.float32).tofile(wav)
ziel = sys.argv[1]
subprocess.check_call(['ffmpeg', '-v', 'error', '-y', '-framerate', str(FPS), '-i', os.path.join(allf, '%06d.jpg'), '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', wav,
    '-c:v', 'libx264', '-preset', 'slow', '-crf', '21', '-maxrate', '7M', '-bufsize', '14M', '-pix_fmt', 'yuv420p', '-profile:v', 'high', '-movflags', '+faststart',
    '-c:a', 'aac', '-b:a', '192k', '-shortest', ziel])
print(ziel, round(os.path.getsize(ziel) / 1e6, 1), 'MB')
klein = ziel.replace('.mp4', '-720p.mp4')
subprocess.check_call(['ffmpeg', '-v', 'error', '-y', '-i', ziel, '-vf', 'scale=720:1280:flags=lanczos' if HOCH else 'scale=1280:720:flags=lanczos', '-c:v', 'libx264', '-preset', 'slow', '-crf', '25', '-maxrate', '2000k', '-bufsize', '4M', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', '-c:a', 'aac', '-b:a', '128k', klein])
print(klein, round(os.path.getsize(klein) / 1e6, 1), 'MB')
