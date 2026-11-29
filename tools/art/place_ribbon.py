"""The place card's vellum (owner, 29 Nov 2026: the arrival titles were lost against bright sky and roofs).

A strip of warm translucent vellum, torn by hand at both ends, its long edges deckled, a faint paper tooth, and two fine
terracotta hairlines ruled along it. Drawn white-balanced to the Folio's parchment (#F3E9DC) at ~86 % in the middle, so
the iron-gall name (#24160E) reads over the brightest sky and the darkest roof alike, while the painting still shows
through it. Never a box: the ends dissolve into fibres, the edges wander.

The texture is laid out for 9-slicing (PlaceLedger: Image.Type.Sliced): the outer END px on each side hold the tears,
the middle is even paper that may stretch. Deterministic (fixed seed).

    python3 tools/art/place_ribbon.py [OUT.png]   (default: unity/.../Resources/Menu/place_ribbon.png)
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

W, H, END = 1024, 192, 320            # texture size; each torn end's width (the slice border)
VELLUM = np.array([0xF3, 0xE9, 0xDC], np.float32)
FIBRE = np.array([0xE2, 0xD2, 0xBA], np.float32)   # the torn edge's own slightly darker fibres
RUBRIC = np.array([0x9A, 0x3B, 0x22], np.float32)
ALPHA = 0.86
rng = np.random.default_rng(1129)


def noise1(n, scales, amps):
    """Smooth 1-D noise: a sum of linearly interpolated random lattices."""
    out = np.zeros(n, np.float32)
    x = np.arange(n, dtype=np.float32)
    for s, a in zip(scales, amps):
        k = int(np.ceil(n / s)) + 2
        lat = rng.uniform(-1, 1, k).astype(np.float32)
        i = (x / s).astype(int); f = x / s - i
        f = f * f * (3 - 2 * f)
        out += a * (lat[i] * (1 - f) + lat[i + 1] * f)
    return out


def noise2(h, w, scale):
    """Smooth 2-D value noise in [-1, 1]."""
    gh, gw = int(np.ceil(h / scale)) + 2, int(np.ceil(w / scale)) + 2
    lat = rng.uniform(-1, 1, (gh, gw)).astype(np.float32)
    y = np.arange(h, dtype=np.float32)[:, None] / scale; x = np.arange(w, dtype=np.float32)[None, :] / scale
    iy, ix = y.astype(int), x.astype(int); fy, fx = y - iy, x - ix
    fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
    a = lat[iy, ix]; b = lat[iy, ix + 1]; c = lat[iy + 1, ix]; d = lat[iy + 1, ix + 1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Resources/Menu/place_ribbon.png"
    ys = np.arange(H, dtype=np.float32)[:, None]
    xs = np.arange(W, dtype=np.float32)[None, :]

    # long edges: deckled, wandering a few px, softened over ~5 px
    top = 22 + noise1(W, (90, 23, 6), (4.0, 1.6, 0.7))[None, :]
    bot = (H - 22) + noise1(W, (110, 29, 7), (4.0, 1.6, 0.7))[None, :]
    edge_v = smooth((ys - top) / 5.0) * smooth((bot - ys) / 5.0)

    # torn ends: the tear line wanders along y; inside it the paper thins out into a wash over ~END px (fibres first)
    def tear(dist_from_end, slant):
        # where the paper actually stops: a torn line runs on a slant, with a few bites and fibres along it
        line = 52 + slant * (ys - H / 2) + noise1(H, (52, 17, 5), (30.0, 10.0, 3.5))[:, None]
        fib = noise2(H, W, 3.0) * 6.0                                           # fibrous tear
        inside = dist_from_end - line - fib
        hard = smooth(inside / 3.0)                                             # the torn edge itself
        wash = 0.6 + 0.4 * smooth(inside / (END - 90.0))                        # a little thinner near the tear, full in the middle
        return hard * wash, np.clip(1 - np.abs(inside) / 4.0, 0, 1)             # alpha, fibre-edge weight
    aL, fL = tear(xs, 0.32)
    aR, fR = tear(W - 1 - xs, -0.24)
    a_end = np.minimum(aL, aR)
    fibre_w = np.maximum(fL, fR)

    # paper tooth: two octaves, very faint; fewer pigment where it is thin
    tooth = noise2(H, W, 2.2) * 0.55 + noise2(H, W, 7.0) * 0.45
    alpha = ALPHA * edge_v * a_end * (1 + 0.035 * tooth)
    rgb = VELLUM[None, None, :] * (1 + 0.018 * tooth[..., None])
    rgb = rgb * (1 - 0.6 * fibre_w[..., None]) + FIBRE[None, None, :] * (0.6 * fibre_w[..., None])

    # two terracotta hairlines ruled along the strip (1.4 px), stopping short of the tears with a taper
    for y0 in (36.0, H - 36.0):
        wob = y0 + noise1(W, (180, 41), (0.6, 0.25))[None, :]
        d = np.abs(ys - wob)
        line = np.clip(1.2 - d, 0, 1)                                          # ~1.4 px with soft sides
        taper = smooth((np.minimum(xs, W - 1 - xs) - 150.0) / 140.0) * (0.85 + 0.15 * noise1(W, (37,), (1.0,))[None, :])
        k = (0.52 * line * taper)[..., None]
        rgb = rgb * (1 - k) + RUBRIC[None, None, :] * k
        alpha = np.maximum(alpha, (0.52 * line * taper) * edge_v * (a_end > 0.2))

    img = np.dstack([np.clip(rgb, 0, 255), np.clip(alpha, 0, 1) * 255]).astype(np.uint8)
    out.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(img, "RGBA").save(out, optimize=True)
    mid = img[H // 2, W // 2]
    print(f"{out} {W}x{H} slice border {END}px, centre RGBA {tuple(int(v) for v in mid)}, {out.stat().st_size} B")


if __name__ == "__main__":
    main()
