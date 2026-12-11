"""Atmo-Betten aus tools/film/sfx.py (selbst erzeugt): Schleifen auf die gewuenschte Laenge legen."""
import numpy as np
import sfx
from common import SR

LEVEL = {"wind": 0.045, "water": 0.06, "night": 0.07, "prop_whoop": 0.05, "prop_free": 0.045}


def _loop(kind):
    if kind == "wind":
        return sfx.wind_loop(8.0, 7)
    if kind == "water":
        return sfx.water_loop(8.0, 8)
    if kind == "night":
        return sfx.city_night_loop(10.0, 9)
    if kind == "prop_whoop":
        return sfx.prop_loop("whoop", 6.0, 6)
    if kind == "prop_free":
        return sfx.prop_loop("freestyler", 6.0, 6)
    return None


def bed(kind, dur):
    lp = _loop(kind)
    if lp is None:
        return None
    n = int(dur * SR)
    xf = int(0.4 * SR)
    out = np.zeros((n + len(lp), 2))
    pos = 0
    w = np.linspace(0, 1, xf)[:, None]
    first = True
    while pos < n:
        seg = lp.copy()
        if not first:
            seg[:xf] *= w
            out[pos:pos + xf] *= (1 - w)
        out[pos:pos + len(seg)] += seg
        pos += len(lp) - xf
        first = False
    return out[:n]
