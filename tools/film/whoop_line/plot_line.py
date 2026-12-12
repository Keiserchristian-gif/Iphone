#!/usr/bin/env python3
"""Draufsicht (Karte, Bahn farbcodiert nach Trick, Hindernisse) und Zeitleiste einer Linie. Aufruf: plot_line.py <linienname> <P1|P2>"""
import csv, json, math, os, sys
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon, Ellipse

here = os.path.dirname(os.path.abspath(__file__)); out = os.path.join(here, "out")
name, pg = sys.argv[1], sys.argv[2]
rows = list(csv.DictReader(open(os.path.join(out, name + ".csv"))))
evs = list(csv.DictReader(open(os.path.join(out, name + "_ereignisse.csv"))))
obs = json.load(open(os.path.join(out, "hindernisse_" + pg + ".json")))
t = [float(r["t"]) for r in rows]; x = [float(r["x"]) for r in rows]; z = [float(r["z"]) for r in rows]; y = [float(r["y"]) for r in rows]
sp = [float(r["speed"]) for r in rows]; hg = [float(r["height_agl"]) for r in rows]
cols = ["#e6194b", "#3cb44b", "#4363d8", "#f58231", "#911eb4", "#008080", "#9a6324", "#800000", "#808000", "#000075", "#f032e6", "#469990"]
cidx = {}
def col(i): return cols[i % len(cols)]
x0, x1, z0, z1 = min(x) - 12, max(x) + 12, min(z) - 10, max(z) + 10
fig, ax = plt.subplots(figsize=(12, 12 * (z1 - z0) / (x1 - x0)))
for o in obs:
    if o["t"] == "ell":
        cx, cz = o["c"]
        if x0 < cx < x1 and z0 < cz < z1: ax.add_patch(Ellipse((cx, cz), 2 * o["r"][0], 2 * o["r"][1], color="#9bd29b", alpha=0.25, lw=0))
for o in obs:
    if o["t"] == "box":
        pts = o["p"]; xs = [p[0] for p in pts]; zs = [p[1] for p in pts]
        if max(xs) < x0 or min(xs) > x1 or max(zs) < z0 or min(zs) > z1: continue
        # konvexe Huelle der Projektion
        P = sorted(set(map(tuple, pts)))
        def cross(o_, a, b): return (a[0] - o_[0]) * (b[1] - o_[1]) - (a[1] - o_[1]) * (b[0] - o_[0])
        lo = []
        for p in P:
            while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0: lo.pop()
            lo.append(p)
        up = []
        for p in reversed(P):
            while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0: up.pop()
            up.append(p)
        hull = lo[:-1] + up[:-1]
        ax.add_patch(Polygon(hull, closed=True, fc="#8a6d4b", ec="#4a3a28", lw=0.6, alpha=0.9))
    elif o["t"] == "cyl":
        cx, cz = o["c"]
        if x0 < cx < x1 and z0 < cz < z1: ax.add_patch(Circle((cx, cz), o["r"], fc="#d9c9a3" if "Sand" in o["n"] or "Ring" in o["n"] else "#9aa7b3", ec="#555", lw=0.6, alpha=0.8))
    elif o["t"] == "cap":
        a, b = o["a"], o["b"]
        if not (x0 < a[0] < x1 and z0 < a[1] < z1): continue
        n = o["n"]
        c = "#2f6b2f" if "Baumstamm" in n else "#6b4f2f"
        if "Becken-Rand" in n: c = "#6f6f78"
        if "Findling" in n: c = "#777777"
        ax.plot([a[0], b[0]], [a[1], b[1]], color=c, lw=max(1.0, 2 * o["r"] * 72 * 12 / (x1 - x0) / 1.4), solid_capstyle="round", alpha=0.9)
for i, e in enumerate(evs):
    a, b = float(e["t_start_s"]), float(e["t_end_s"])
    ax.plot([xx for tt, xx in zip(t, x) if a <= tt <= b], [zz for tt, zz in zip(t, z) if a <= tt <= b], color=col(i), lw=3.2, solid_capstyle="round", label=f'{a:.1f}-{b:.1f} s {e["name"]}')
ax.plot(x, z, color="#333333", lw=0.8, zorder=1, alpha=0.7)
ax.plot(x[0], z[0], "ko"); ax.annotate("Start", (x[0], z[0]), fontsize=8)
for k in range(0, len(t), 60):
    ax.annotate(f"{t[k]:.0f}", (x[k], z[k]), fontsize=6, color="#333333", xytext=(2, 2), textcoords="offset points")
ax.set_xlim(x0, x1); ax.set_ylim(z0, z1); ax.set_aspect("equal"); ax.set_xlabel("x Ost (m)"); ax.set_ylabel("z Nord (m)")
ax.set_title(f"{name} - Draufsicht (Zahlen = Sekunden, Farbe = Element)")
ax.legend(fontsize=7, loc="upper left", ncol=1, framealpha=0.85)
fig.tight_layout(); fig.savefig(os.path.join(out, "karte_" + name + ".png"), dpi=110); plt.close(fig)

fig, axs = plt.subplots(4, 1, figsize=(13, 8), sharex=True, gridspec_kw={"height_ratios": [1, 1, 1, 1.2]})
axs[0].plot(t, sp, color="#d62728"); axs[0].set_ylabel("Tempo m/s"); axs[0].axhline(5, color="#999", ls=":"); axs[0].axhline(7, color="#999", ls=":")
axs[1].plot(t, hg, color="#1f77b4"); axs[1].set_ylabel("Hoehe ueber Grund m")
axs[2].plot(t, [float(r["stick_roll"]) for r in rows], lw=0.8, label="Roll"); axs[2].plot(t, [float(r["stick_pitch"]) for r in rows], lw=0.8, label="Nick")
axs[2].plot(t, [float(r["stick_yaw"]) for r in rows], lw=0.8, label="Gier"); axs[2].plot(t, [float(r["stick_thr"]) for r in rows], lw=0.8, label="Gas"); axs[2].set_ylabel("Sticks"); axs[2].legend(ncol=4, fontsize=7, loc="upper right")
for i, e in enumerate(evs):
    a, b = float(e["t_start_s"]), float(e["t_end_s"])
    for ax_ in axs[:3]: ax_.axvspan(a, b, color=col(i), alpha=0.12)
    axs[3].barh(i, b - a, left=a, color=col(i)); axs[3].text(b + 0.05, i, e["name"], va="center", fontsize=7)
axs[3].set_yticks([]); axs[3].invert_yaxis(); axs[3].set_xlabel("Zeit (s)"); axs[3].set_xlim(0, max(t) + 4)
fig.suptitle(f"{name} - Zeitleiste"); fig.tight_layout(); fig.savefig(os.path.join(out, "zeitleiste_" + name + ".png"), dpi=100)
print("Bilder:", "karte_" + name + ".png", "zeitleiste_" + name + ".png")
