#!/usr/bin/env python3
"""
Shots der Whoop-Linien v2 (p2_schaukel_v2.csv, p1_wasser_v2.csv) fuer den Kino-Renderer.

  python3 gen_whoop2.py cand <csvdir> <out_shots.txt>        Kandidaten fuer feste Kameras (Ring um jeden Trick), nur fuer den Pfadcheck
  python3 gen_whoop2.py final <csvdir> <chkdir> <out.txt>    waehlt je Trick die beste Kamera aus den Pfadcheck-Ergebnissen
                                                             (chkdir/<id>/<id>.check.json) und schreibt die endgueltigen Shots

Feste Kamera = `opt track`: Standpunkt in Weltkoordinaten, schwenkt der Whoop nach. Der Whoop (Meteor75, im Bild ca. 8,5 cm breit) soll
im ganzen Trickfenster mindestens PX Pixel breit sein: aus der weitesten Entfernung im Fenster folgt das Sichtfeld.
Auswahl: Kamera-Huelle 0,5 m ohne Treffer, Sicht auf den Whoop nicht durch Collider oder Kronen verdeckt, dann das groesste Sichtfeld.
"""
import csv, json, math, os, sys

W = 1920
WHOOP_M = 0.085          # mittlere Breite des Whoop-Modells im Bild (gemessen: 6 bis 12 cm je nach Lage)
PX = 165.0               # Ziel: mindestens 150 px, mit Reserve
HANDLE = 0.35            # s vor und nach dem Trick
FOV_MIN, FOV_MAX = 11.0, 44.0

LINES = {
    "p2": {"csv": "p2_schaukel_v2.csv", "dur": 23.1, "ground": 6.38,
           "tricks": [("powerloop", 6.23, 8.80), ("rolle", 9.73, 10.78), ("splits", 14.07, 15.16), ("frontflip", 16.65, 17.62),
                          ("dive", 18.57, 19.74), ("kettenluecke", 20.15, 20.93)], "max_clips": 4},
    "p1": {"csv": "p1_wasser_v2.csv", "dur": 22.0, "ground": 4.90,
           "tricks": [("rolle", 3.28, 4.12), ("splits", 11.56, 12.75), ("backflip", 14.46, 15.36), ("dive", 18.75, 19.75)], "max_clips": 4},
}


def load(path):
    rows = list(csv.DictReader(open(path)))
    return [(float(r["t"]), float(r["x"]), float(r["y"]), float(r["z"])) for r in rows]


def window(rows, t0, t1):
    return [r for r in rows if t0 <= r[0] <= t1]


def fov_for(dmax):
    # px = W * WHOOP_M / (2 d tan(fov/2))
    f = 2 * math.degrees(math.atan(W * WHOOP_M / (2 * PX * dmax)))
    return max(FOV_MIN, min(FOV_MAX, f))


def px_min(dmax, fov):
    return W * WHOOP_M / (2 * dmax * math.tan(math.radians(fov) / 2))


def cands(rows, t0, t1):
    win = window(rows, t0 - HANDLE, t1 + HANDLE)
    cx = sum(r[1] for r in win) / len(win); cy = sum(r[2] for r in win) / len(win); cz = sum(r[3] for r in win) / len(win)
    out = []
    for r_ in (2.2, 3.0, 4.2):
        for k in range(18):
            a = math.radians(20 * k)
            for dy in (0.0, 1.2, 2.4):
                p = (cx + r_ * math.sin(a), cy + dy, cz + r_ * math.cos(a))
                d = [math.dist(p, (r[1], r[2], r[3])) for r in win]
                dmax = max(d); dmin = min(d)
                if dmin < 1.0 or dmax > 5.6:
                    continue
                out.append((p, dmax, dmin))
    return out, (cx, cy, cz)


def shot_text(cid, line, t0, t1, p, fov, note, sub=8, shutter=0.3):
    dur = t1 - t0 + 2 * HANDLE
    lead = f"zz_lead_{line}"
    return (f"shot {cid}\nnote {note}\ndur {dur:.2f} ; ease 0 ; sub {sub} ; shutter {shutter}\n"
            f"opt leader {lead}\nopt track\nopt tofs {t0 - HANDLE:.2f}\nopt drone meteor75pro 0 0 0\nopt dronefly 10\n"
            f"opt grade -8 0 0.5 0.12\nopt sun 38 200 1.0 0.9 0.92 0.95\nopt envelope 0.5 0.09\nopt seed {cid}\n"
            f"key 0 {p[0]:.2f} {p[1]:.2f} {p[2]:.2f} look 0 0 0 fov {fov:.1f}\n"
            f"key {dur:.2f} {p[0]:.2f} {p[1]:.2f} {p[2]:.2f} look 0 0 0 fov {fov:.1f}\nend\n\n")


def leader(line):
    L = LINES[line]
    return (f"shot zz_lead_{line}\nnote Flugbahn {L['csv']} (CSV), wird nicht selbst gerendert\ndur {L['dur']} ; ease 0 ; sub 1\n"
            f"opt csv {L['csv']} 0 0 0 0\nkey 0 0 0 0 fov 90\nkey {L['dur']} 0 0 0 fov 90\nend\n\n")


def fpv(line, name, grade, lens, sub=8, shutter=0.5, tilt=32, fov=128):
    L = LINES[line]
    return (f"shot W_{line}_{name}\nnote FPV der ganzen Linie {line}, ein Take, {name}\ndur {L['dur']} ; ease 0 ; sub {sub} ; shutter {shutter} ; tilt {tilt}\n"
            f"opt leader zz_lead_{line}\nopt ride\nopt tofs 0\nopt lens {lens}\nopt grade {grade}\nopt sun 38 200 1.0 0.9 0.92 0.95\n"
            f"opt envelope 0.15 0.09\nopt seed W{line}\nkey 0 0 0 0 fov {fov}\nkey {L['dur']} 0 0 0 fov {fov}\nend\n\n")


def slow(line, name, t0, t1, grade, lens, sub=4, shutter=0.25, tilt=32, fov=128):
    """FPV in 0,5-facher Zeit: mit -kinofps 60 rendern (1 Bild = 1/60 s Flug) und mit 30 fps abspielen. dur in Flugzeit."""
    return (f"shot W_{line}_{name}\nnote FPV Zeitlupe 0,5x (mit -kinofps 60 rendern, mit 30 fps abspielen), Flugzeit {t0} bis {t1} s\n"
            f"dur {t1 - t0:.2f} ; ease 0 ; sub {sub} ; shutter {shutter} ; tilt {tilt}\n"
            f"opt leader zz_lead_{line}\nopt ride\nopt tofs {t0}\nopt lens {lens}\nopt grade {grade}\nopt sun 38 200 1.0 0.9 0.92 0.95\n"
            f"opt envelope 0.15 0.09\nopt seed W{line}\nkey 0 0 0 0 fov {fov}\nkey {t1 - t0:.2f} 0 0 0 fov {fov}\nend\n\n")


def main():
    mode = sys.argv[1]
    csvdir = sys.argv[2]
    data = {k: load(os.path.join(csvdir, v["csv"])) for k, v in LINES.items()}
    if mode == "cand":
        out = "".join(leader(k) for k in LINES)
        n = 0
        for line, L in LINES.items():
            for name, t0, t1 in L["tricks"]:
                cs, c = cands(data[line], t0, t1)
                for i, (p, dmax, dmin) in enumerate(cs):
                    f = fov_for(dmax)
                    out += shot_text(f"c_{line}_{name}_{i}", line, t0, t1, p, f, f"Kandidat dmax {dmax:.2f} dmin {dmin:.2f}", sub=1)
                    n += 1
        open(sys.argv[3], "w").write(out)
        print(n, "Kandidaten")
        return
    chk = sys.argv[3]
    out = ("# ======================================================================================================================\n"
           "# Whoop-Linien v2 (gen_whoop2.py): FPV je Linie in zwei Faerbungen (matt, hell) und feste Kameras je Trick (Whoop >= 150 px breit).\n"
           "# Feste Kameras: aus bis zu 162 Kandidaten je Trick gewaehlt (Huelle 0,5 m ohne Treffer, Sicht nicht verdeckt, dann groesstes Sichtfeld).\n"
           "# ======================================================================================================================\n")
    out += "".join(leader(k) for k in LINES)
    # FPV: hell = weniger Entsaettigung, mehr Belichtung, kaum Vignette, schwaecheres Fischauge mit Zoom gegen schwarze Ecken
    for line in LINES:
        out += fpv(line, "matt", "-35 -10 0 0.35", "-0.5")
        out += fpv(line, "hell", "-8 0 0.55 0.08", "-0.42 1.18")
    out += slow("p2", "powerloop_zeitlupe", 5.5, 10.0, "-8 0 0.55 0.08", "-0.42 1.18")
    report = []
    picks = []
    for line, L in LINES.items():
        for name, t0, t1 in L["tricks"]:
            best = None
            cs, _ = cands(data[line], t0, t1)
            for i, (p, dmax, dmin) in enumerate(cs):
                cid = f"c_{line}_{name}_{i}"
                f = os.path.join(chk, cid, cid + ".check.json")
                if not os.path.exists(f):
                    continue
                j = json.load(open(f))
                if j.get("treffer_kamera", 1) != 0:
                    continue
                occ = j.get("sicht_verdeckt_anteil")
                occ = 1.0 if occ is None else occ
                fov = fov_for(dmax)
                key = (round(occ, 2), -fov, -(j.get("kleinster_abstand_kamera_m") or 99))
                if best is None or key < best[0]:
                    best = (key, i, p, fov, dmax, dmin, j)
            if best is None:
                report.append(f"{line} {name}: KEIN Kandidat ohne Treffer")
                continue
            picks.append((best[0][0], line, name, t0, t1, best))
    for line, L in LINES.items():
        mine = sorted([x for x in picks if x[1] == line], key=lambda x: x[0])
        for occ, _, name, t0, t1, best in mine:
            if occ > 0.40 or sum(1 for q in mine if q[0] < occ or (q[0] == occ and q[2] < name)) >= L["max_clips"]:
                report.append(f"{line} {name}: verworfen (Sicht verdeckt {occ})")
                continue
            _, i, p, fov, dmax, dmin, j = best
            cid = f"W_{line}_{name}_fest"
            out += shot_text(cid, line, t0, t1, p, fov,
                             f"feste Kamera, {name}, Whoop >= {px_min(dmax, fov):.0f} px (dmax {dmax:.1f} m), Abstand zu festen Flaechen {j.get('kleinster_abstand_kamera_m')}, Sicht verdeckt {j.get('sicht_verdeckt_anteil')}")
            report.append(f"{cid}: Kamera ({p[0]:.2f}, {p[1]:.2f}, {p[2]:.2f}) fov {fov:.1f} dmax {dmax:.2f} dmin {dmin:.2f} px_min {px_min(dmax, fov):.0f} "
                          f"abstand {j.get('kleinster_abstand_kamera_m')} laub {j.get('kleinster_abstand_laub_m')} verdeckt {j.get('sicht_verdeckt_anteil')}")
    open(sys.argv[4], "w").write(out)
    print("\n".join(report))


if __name__ == "__main__":
    main()
