"""The framing leaves (L5 sprites, the blurred near foliage in the frame's corners) without straight edges (25 Nov 2026,
the live audit D-08: a 1 px rounded-rectangle outline around the bottom-right bush, a straight vertical fade band
through two of them, a hard vertical cut and a grey diagonal smear in the bottom-left one).

  - a straight fade band (alpha ramped down column by column toward one side over a dark blur that is no leaf) is cut
    away: the sprite ends where the band begins, and that side fades like every other border
  - a light, cold smear inside the dark foliage (the bottom-left sprite) takes the foliage's own dark colour
  - every border then fades out over ~22 px along an uneven, noise-shaped line, so a quad edge never shows (the borders
    kept 10-25 % coverage, up to 255 on some sides)

    ~/.venvs/ochrebound/bin/python -I tools/art/leaves_fix.py FILE.png [FILE.png ...]
"""
import sys

import cv2
import numpy as np
from PIL import Image


def band_edges(a):
    """Columns whose brightest coverage falls short of the sprite's opaque level, in a contiguous run at one side: a fade
    band. Returns (left, right): how many columns to drop on each side."""
    H, W = a.shape
    colmax = np.array([np.percentile(a[:, x], 99.5) for x in range(W)])
    full = np.percentile(colmax[colmax > 0.5], 60) if (colmax > 0.5).any() else 1.0
    r = np.clip(colmax / max(full, 1e-3), 0, 1)
    cut = [0, 0]
    for k, xs in ((1, range(W - 1, -1, -1)), (0, range(W))):
        run = []
        for x in xs:
            if r[x] < 0.97 and (not run or r[x] <= r[run[-1]] + 0.05):
                run.append(x)
            else:
                break
        if len(run) >= 24:
            cut[k] = len(run)
            print(f"  fade band: {len(run)} columns at the {'right' if k else 'left'}, cut away")
    return cut


def cold_smear(rgb, a):
    """Light, cold pixels in dark foliage: pulled to the foliage's own dark tone."""
    f = rgb.astype(np.float32) / 255
    L = f @ np.float32([0.299, 0.587, 0.114])
    cold = (f[..., 2] - f[..., 0] > 0.015) & (L > 0.12) & (a > 0.5)
    m = cv2.GaussianBlur(cold.astype(np.float32), (0, 0), 6)
    m = np.clip(m * 2.0, 0, 1)
    if m.max() < 0.3:
        return rgb
    dark = np.median(f[(a > 0.8) & ~cold], 0)
    print(f"  cold smear: {int(cold.sum())} px pulled to {np.round(dark, 3)}")
    return np.clip((f * (1 - m[..., None]) + dark * m[..., None]) * 255, 0, 255).astype(np.uint8)


def feather(a, px=22, seed=5, cut=(0, 0)):
    H, W = a.shape
    rng = np.random.default_rng(seed)
    n = cv2.GaussianBlur(rng.standard_normal((H, W)).astype(np.float32), (0, 0), 9)
    n = n / (n.std() + 1e-6)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    x0, x1 = cut[0], W - 1 - cut[1]
    d = np.minimum(np.minimum(xx - x0, x1 - xx), np.minimum(yy, H - 1 - yy))
    # the noise only bends the line inside the band; the outermost 2 px are always empty
    t = np.clip((d - 2 + n * px * 0.25 * np.clip((d - 2) / px, 0, 1)) / px, 0, 1)
    t[d < 2] = 0
    return a * (t * t * (3 - 2 * t))


for p in sys.argv[1:]:
    im = np.asarray(Image.open(p).convert("RGBA"))
    rgb, a = im[..., :3].copy(), im[..., 3].astype(np.float32) / 255
    print(p, im.shape[1::-1])
    cut = band_edges(a)
    rgb = cold_smear(rgb, a)
    a = feather(a, px=40 if any(cut) else 22, cut=cut)
    edge = max(a[0].max(), a[-1].max(), a[:, 0].max(), a[:, -1].max())
    print(f"  border coverage now <= {edge:.3f}")
    Image.fromarray(np.dstack([rgb, (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)]), "RGBA").save(p)
