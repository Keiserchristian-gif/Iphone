"""Single source of truth for the edit: scene timing, VO placement, subtitle cues."""
import json, os

HERE = os.path.dirname(os.path.abspath(__file__))
W, H, FPS = 1080, 1920, 30

# scene, clip file, clip in-point (s), scene duration (s), [(vo line, offset in scene)]
SCENES = [
    ("S01", "S01.mp4", 0.0, 4.25, [("L01", 0.30)]),
    ("S02", "S02.mp4", 0.0, 3.85, [("L02", 0.10)]),
    ("S03", "S03.mp4", 0.3, 3.25, [("L03", 0.25)]),
    ("S04", "S04.mp4", 1.0, 2.95, [("L04", 0.10)]),
    ("S05", "S05.mp4", 0.0, 5.20, [("L05", 0.20)]),
    ("S06", "S06.mp4", 0.0, 4.90, [("L06", 0.10)]),
    ("S07", "S07.mp4", 0.0, 4.30, [("L07", 0.55)]),
    ("S08", "S08.mp4", 0.0, 3.90, [("L08a", 0.15), ("L08b", 2.00)]),
    ("S09", "S09.mp4", 0.3, 2.20, []),
    ("S10", "S10.mp4", 0.0, 3.00, [("L09", 0.20)]),
    ("S11", "S11.mp4", 0.0, 4.25, [("L10", 0.15)]),
    ("S12", None,      0.0, 2.95, []),
]

def scene_starts():
    t, out = 0.0, {}
    for s in SCENES:
        out[s[0]] = round(t, 3)
        t += s[3]
    return out, round(t, 3)

def vo_placements():
    st, _ = scene_starts()
    return [(line, round(st[s[0]] + off, 3)) for s in SCENES for line, off in s[4]]

# subtitle cues: (line, first word idx, last word idx, text). **x** = highlighted word
CUES = [
    ("L01", 0, 2, "Montag, 9 Uhr."),
    ("L01", 3, 8, "Tobias öffnet zum\nersten Mal **Claude**."),
    ("L02", 0, 2, "Mittwoch, 9 Uhr."),
    ("L02", 3, 6, "Tobias gründet eine\n**Softwareagentur**."),
    ("L03", 0, 1, "Brenner Digital."),
    ("L03", 2, 5, "Ein Mitarbeiter.\nEin **Abo**."),
    ("L04", 0, 6, "Er beschreibt. Claude schreibt.\nEr drückt **Enter**."),
    ("L05", 0, 6, "Dem ersten Kunden verspricht\ner einen Onlineshop."),
    ("L05", 7, 10, "Skalierbar. Sicher.\nBis **Freitag**."),
    ("L06", 0, 1, "Mit Microservices."),
    ("L06", 2, 7, "Was das ist, weiß er nicht."),
    ("L06", 8, 12, "Aber es klingt nach **Tagessatz**."),
    ("L07", 0, 3, "Freitag, 23:41 Uhr."),
    ("L07", 4, 7, "Der Shop ist online."),
    ("L08a", 0, 2, "Er funktioniert sogar."),
    ("L08b", 0, 3, "Bis jemand etwas **kauft**."),
    ("L09", 0, 0, "Montag."),
    ("L09", 1, 5, "Tobias hat ein neues\n**Geschäftsmodell**."),
    ("L10", 0, 10, "Er zeigt anderen, wie man in\n**48 Stunden** eine Agentur gründet."),
]

def cue_times():
    words = json.load(open(os.path.join(HERE, "vo_lines/words.json")))
    place = dict(vo_placements())
    raw = []
    for line, a, b, text in CUES:
        w = words[line]
        raw.append([place[line] + w[a][1], place[line] + w[b][2] + 0.30, text])
    cuts = sorted(scene_starts()[0].values())
    for i in range(len(raw) - 1):  # no flicker: bridge short gaps, never overlap
        if raw[i + 1][0] - raw[i][1] < 0.45:
            raw[i][1] = raw[i + 1][0]
        raw[i][1] = min(raw[i][1], raw[i + 1][0])
        # a finished sentence never carries over a picture cut
        cut = next((c for c in cuts if c > raw[i][0]), None)
        if cut is not None and raw[i][2] and raw[i][1] > cut and (raw[i][1] - cut) < 0.6:
            raw[i][1] = cut
    return [(round(s, 3), round(e, 3), t) for s, e, t in raw]

if __name__ == "__main__":
    st, total = scene_starts()
    print("scene starts", st, "total", total)
    print("vo", vo_placements())
    for c in cue_times():
        print(c)
