"""Wort-Zeitpunkte aus der Spracherkennung (faster-whisper, lokal, frei) gewinnen und auf die Anzeigewoerter
abbilden. Faellt auf nichts zurueck, wenn die Erkennung fehlt: der Aufrufer nutzt dann die Silben-Heuristik."""
import difflib
import re
from pathlib import Path

import numpy as np
from scipy import signal

_model = None


def _norm(s):
    return re.sub(r"[^a-zäöüß0-9]", "", s.lower())


def whisper_words(y, sr, model_dir):
    global _model
    if _model is None:
        from faster_whisper import WhisperModel
        _model = WhisperModel("small", device="cpu", compute_type="int8", download_root=str(model_dir))
    x = signal.resample_poly(y, 16000, sr).astype(np.float32)
    x = np.concatenate([np.zeros(4000, np.float32), x, np.zeros(4000, np.float32)])   # 0,25 s Luft
    segs, _ = _model.transcribe(x, language="de", word_timestamps=True, beam_size=5, vad_filter=False,
                                condition_on_previous_text=False)
    out = []
    for s in segs:
        for w in s.words or []:
            out.append((w.word.strip(), w.start - 0.25, w.end - 0.25))
    return out


def map_words(display_words, ww):
    """Gibt (starts, ends) je Anzeigewort zurueck (relativ zum Beat) oder None."""
    if not ww:
        return None
    if len(ww) == len(display_words):
        return [w[1] for w in ww], [w[2] for w in ww]
    # Zeichenweise: jedes Zeichen der Erkennung hat eine Zeit (linear im Wort)
    ctext, ctime = [], []
    for w, s, e in ww:
        n = _norm(w)
        for i, ch in enumerate(n):
            ctext.append(ch)
            ctime.append(s + (e - s) * (i + 0.5) / max(1, len(n)))
    if len(ctext) < 3:
        return None
    dtext, dword = [], []
    for k, w in enumerate(display_words):
        for ch in _norm(w):
            dtext.append(ch)
            dword.append(k)
    sm = difflib.SequenceMatcher(None, "".join(dtext), "".join(ctext), autojunk=False)
    # Zuordnung Anzeigezeichen -> Zeit (nur fuer uebereinstimmende Bloecke), Rest interpoliert
    known = {}
    for a, b, n in sm.get_matching_blocks():
        for i in range(n):
            known[a + i] = ctime[b + i]
    if len(known) < 0.4 * len(dtext):
        return None
    idx = np.array(sorted(known))
    tim = np.array([known[i] for i in idx])
    allt = np.interp(np.arange(len(dtext)), idx, tim)
    starts, ends = [], []
    for k in range(len(display_words)):
        pos = [i for i, wk in enumerate(dword) if wk == k]
        starts.append(float(allt[pos[0]]))
        ends.append(float(allt[pos[-1]]))
    # Start = Zeit des ersten Zeichens minus eine halbe Zeichendauer, Ende = Start des naechsten Worts
    cd = 0.05
    starts = [max(0.0, s - cd) for s in starts]
    ends = [starts[i + 1] if i + 1 < len(starts) else ends[i] + cd for i in range(len(starts))]
    return starts, ends
