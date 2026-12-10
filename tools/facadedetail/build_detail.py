#!/usr/bin/env python3
"""Packs the detail texture of the facades (FPVSim/Facade shader) from CC0 plaster scans of ambientCG.

  R  fine plaster tone around 0.5 (PaintedPlaster017, colour with the large variation removed)
  G  fine roughness variation around 0.5 (PaintedPlaster017, roughness)
  B  large soft stains around 0.5 (Plaster005, colour, blurred) - the shader samples this channel about 12 m wide
  A  rain streaks 0..1 (generated, tileable) - the shader samples this channel stretched vertically

Usage: python3 -I build_detail.py <folder with PaintedPlaster017/ and Plaster005/ unpacked 1K-JPG sets> <out.png>
The normal map of the fine plaster is the scan's own NormalGL file, copied as it is.
"""
import sys
import numpy as np
from PIL import Image, ImageFilter

N = 1024


def lum(path):
    return np.asarray(Image.open(path).convert("L").resize((N, N), Image.LANCZOS), dtype=np.float32) / 255.0


def wrap_blur(a, radius):
    """Gaussian blur that wraps around, so the result still tiles."""
    t = np.tile(a, (3, 3))
    img = Image.fromarray(np.clip(t * 255.0, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius))
    return np.asarray(img, dtype=np.float32)[N:2 * N, N:2 * N] / 255.0


def around_half(a, spread):
    a = (a - a.mean()) / max(a.std(), 1e-5)
    return np.clip(0.5 + a * spread, 0.0, 1.0)


def streaks(seed):
    """Tileable streaks: white noise filtered in the frequency domain, narrow across and long along the streak."""
    rng = np.random.default_rng(seed)
    f = np.fft.fft2(rng.standard_normal((N, N)))
    fy = np.fft.fftfreq(N)[:, None] * N
    fx = np.fft.fftfreq(N)[None, :] * N
    f *= np.exp(-(fx / 46.0) ** 2 - (fy / 2.2) ** 2)
    n = np.real(np.fft.ifft2(f))
    n = (n - n.mean()) / n.std()
    return np.clip((n - 0.55) / 1.6, 0.0, 1.0)


def main():
    src, out = sys.argv[1], sys.argv[2]
    fine_col = lum(f"{src}/PaintedPlaster017/PaintedPlaster017_1K-JPG_Color.jpg")
    fine_rough = lum(f"{src}/PaintedPlaster017/PaintedPlaster017_1K-JPG_Roughness.jpg")
    stain = lum(f"{src}/Plaster005/Plaster005_1K-JPG_Color.jpg")
    r = around_half(fine_col - wrap_blur(fine_col, 24), 0.16)
    g = around_half(fine_rough - wrap_blur(fine_rough, 24), 0.16)
    b = around_half(wrap_blur(stain, 5), 0.2)
    a = streaks(20241)
    rgba = np.stack([r, g, b, a], axis=-1)
    Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), "RGBA").save(out, optimize=True)
    for name, ch in zip("RGBA", (r, g, b, a)):
        print(name, "mean %.3f std %.3f" % (ch.mean(), ch.std()))


if __name__ == "__main__":
    main()
