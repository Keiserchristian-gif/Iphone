#!/usr/bin/env python3
"""Writes tools/film/kino_shots_cine.txt: the shots of the second film ("cine", 16:9) in the text format of Core/KinoPath.cs.

The whoop line at the Wasserspielplatz (P1, Deutsches Eck) is designed here from way points: a spline through points (x, z, height
above the ground) with a speed at each, sampled every 0.1 s into the keys of one leader flight (`zz_lead_p1`). The clips fly after it:
FPV (`opt ride`), chase (`opt chase`, offsets in the drone's heading frame) and a fixed camera that tracks it (`opt track`).
Run: python3 tools/film/gen_cine.py   (no arguments)."""
import math, os

# ------------------------------------------------------------------------------------------------ the line at P1
C_POST = (-173.8, -153.5)       # post 1 of the playground (1.6 m high), the whoop wraps round it
R_ORB = 2.2


def orbit(beta0, beta1, step, h):
    pts = []
    b = beta0
    while b <= beta1 + 1e-6:
        r = math.radians(b)
        pts.append((C_POST[0] + R_ORB * math.sin(r), C_POST[1] + R_ORB * math.cos(r), h))
        b += step
    return pts


# (x, z, height above ground, speed m/s)
WAY = [
    (-206.5, -168.5, 0.60, 7.0),     # start, low over the paving, heading north-north-east
    (-203.0, -162.0, 0.45, 8.0),
    (-201.8, -158.3, 0.42, 8.5),     # between two stumps
    (-199.9, -153.5, 0.50, 8.5),
    (-197.0, -150.6, 0.65, 8.5),
    (-193.3, -148.6, 0.75, 8.5),
    (-190.0, -146.8, 0.72, 8.5),     # over the stone basin (rim 0.36 m)
    (-186.0, -145.6, 0.75, 8.0),
    (-182.0, -146.6, 0.58, 7.5),     # through the ring of stumps
    (-178.0, -148.0, 0.70, 6.5),
] + [(x, z, h, 5.6) for (x, z, h) in orbit(37, 300, 22, 1.0)] + [
    (-173.5, -148.6, 2.4, 6.5),      # punch out upwards, towards the monument
    (-170.3, -143.0, 5.5, 8.0),
    (-166.0, -136.0, 9.5, 9.5),
    (-160.0, -128.0, 14.0, 10.5),
    (-152.0, -119.0, 18.5, 11.0),
    (-142.0, -109.0, 22.0, 11.0),
]


def catmull(points, n_per=24):
    """Centripetal Catmull-Rom through 3D points; returns a dense list."""
    P = [points[0]] + points + [points[-1]]
    P[0] = tuple(2 * points[0][i] - points[1][i] for i in range(3))
    P[-1] = tuple(2 * points[-1][i] - points[-2][i] for i in range(3))
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        d = lambda a, b: max(math.dist(a, b) ** 0.5, 1e-3)
        t0 = 0.0; t1 = t0 + d(p0, p1); t2 = t1 + d(p1, p2); t3 = t2 + d(p2, p3)
        for k in range(n_per):
            t = t1 + (t2 - t1) * k / n_per
            def lerp(a, b, ta, tb): return tuple(a[j] + (b[j] - a[j]) * (t - ta) / (tb - ta) for j in range(3))
            a1 = lerp(p0, p1, t0, t1); a2 = lerp(p1, p2, t1, t2); a3 = lerp(p2, p3, t2, t3)
            b1 = lerp(a1, a2, t0, t2); b2 = lerp(a2, a3, t1, t3)
            out.append(lerp(b1, b2, t1, t2))
    out.append(points[-1])
    return out


def line_keys(dt=0.1):
    pts = [(w[0], w[1], w[2]) for w in WAY]
    dense = catmull(pts)
    # arc length of the dense path and the speed along it (interpolated between the way points)
    cum = [0.0]
    for a, b in zip(dense, dense[1:]):
        cum.append(cum[-1] + math.dist(a, b))
    way_s = []
    j = 0
    for w in pts:                  # arc length at each way point = the dense sample nearest to it
        best = min(range(len(dense)), key=lambda i: math.dist(dense[i], w))
        way_s.append(cum[best])
    speeds = [w[3] for w in WAY]

    def speed_at(s):
        if s <= way_s[0]: return speeds[0]
        for i in range(len(way_s) - 1):
            if s <= way_s[i + 1]:
                u = (s - way_s[i]) / max(way_s[i + 1] - way_s[i], 1e-6)
                u = u * u * (3 - 2 * u)
                return speeds[i] + (speeds[i + 1] - speeds[i]) * u
        return speeds[-1]
    # integrate time
    samples = []                   # (t, position)
    t = 0.0; s = 0.0; idx = 0
    h = 0.02
    while s < cum[-1]:
        if abs(t / dt - round(t / dt)) < h / dt * 0.5 + 1e-9 and (not samples or t - samples[-1][0] > dt * 0.5):
            samples.append((round(t / dt) * dt, point_at(dense, cum, s)))
        v = speed_at(s)
        s += v * h; t += h
    # smooth: moving average over 0.3 s, ends padded straight
    n = len(samples)
    k = 1
    sm = []
    for i in range(n):
        acc = [0.0, 0.0, 0.0]; cnt = 0
        for d in range(-k, k + 1):
            j = i + d
            if j < 0: p = tuple(2 * samples[0][1][c] - samples[min(-j, n - 1)][1][c] for c in range(3))
            elif j >= n: p = tuple(2 * samples[-1][1][c] - samples[max(n - 1 - (j - n + 1), 0)][1][c] for c in range(3))
            else: p = samples[j][1]
            for c in range(3): acc[c] += p[c]
            cnt += 1
        sm.append((samples[i][0], tuple(a / cnt for a in acc)))
    return sm


def point_at(dense, cum, s):
    lo, hi = 0, len(cum) - 1
    while hi - lo > 1:
        mid = (lo + hi) // 2
        if cum[mid] <= s: lo = mid
        else: hi = mid
    u = (s - cum[lo]) / max(cum[hi] - cum[lo], 1e-9)
    return tuple(dense[lo][c] + (dense[hi][c] - dense[lo][c]) * u for c in range(3))


def leader_text(keys):
    lines = ["shot zz_lead_p1", "note Flugbahn der Whoop-Linie am Wasserspielplatz (Spline mit Banking aus der Kurvenkruemmung), wird nicht selbst gerendert",
             f"dur {keys[-1][0]:.2f} ; agl 1 ; fpv 1 ; maxbank 62 ; ease 0"]
    for t, (x, z, h) in keys:
        lines.append(f"key {t:.2f} {x:.2f} {h:.2f} {z:.2f} fov 100")
    lines.append("end")
    return "\n".join(lines) + "\n"


def main():
    keys = line_keys()
    total = keys[-1][0]
    print(f"Linie: {total:.1f} s")
    out = ["# Shots of the second film (cine, 1920x1080). GENERATED by tools/film/gen_cine.py, do not edit by hand.\n"]
    if "--whoop-p1" in __import__("sys").argv:      # the first idea (a spline at P1); the real line comes as CSV from the flight model, see WHOOP_TECHNIK.md
        out.append(leader_text(keys))
    out.append(open(os.path.join(os.path.dirname(__file__), "cine_shots_static.txt")).read() if "--whoop-p1" in __import__("sys").argv else open(os.path.join(os.path.dirname(__file__), "cine_shots_main.txt")).read().replace("{TOTAL}", f"{total:.2f}"))
    path = os.path.join(os.path.dirname(__file__), "kino_shots_cine.txt")
    out.append(open(os.path.join(os.path.dirname(__file__), "cine_check_summary.txt")).read())
    open(path, "w").write("\n".join(out))


if __name__ == "__main__":
    main()
