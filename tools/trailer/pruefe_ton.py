"""Hört den fertigen Film per Spracherkennung ab: bleibt die Stimme über Musik und Geräuschen verständlich?
Aufruf: python3 pruefe_ton.py <film.mp4>   (braucht das Paket faster-whisper)"""
import sys, subprocess, numpy as np
from faster_whisper import WhisperModel
a = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', sys.argv[1], '-vn', '-ac', '1', '-ar', '16000', '-f', 'f32le', '-'], capture_output=True).stdout, dtype=np.float32)
for s in WhisperModel('small', device='cpu', compute_type='int8').transcribe(a, language='de', beam_size=3)[0]: print('%5.1f–%5.1f  %s' % (s.start, s.end, s.text.strip()))
