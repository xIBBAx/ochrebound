"""Painted grass tufts for the Door's grass (GrassField + Shaders/GrassTuft.shader) and a dry fig leaf for the footstep
motes (owner, 28 Nov 2026: "real interactive moving grass ... hand-painted grass tuft sprites"; "fallen fig leaves").

The palette is the painting's own: sampled from the Door's grassy bank in an editor still (hue 22-45, S > 70):
dark olive (0.235, 0.20, 0.09), olive (0.37, 0.325, 0.14), (0.51, 0.435, 0.20), sunlit gold-green (0.82, 0.67, 0.15),
highlight (0.98, 0.82, 0.33). Blades are tapered gouache strokes drawn at 3x and filtered down: dark at the root, warm and
sunlit at the tip, the sun side lighter (from the upper left, as in the plates), lost-and-found ink edges on a few,
seed heads on some. Deterministic (seeded).

    ~/.venvs/ochrebound/bin/python -I tools/art/grass_tufts.py
Writes unity/Ochrebound/Assets/Ochrebound/Art/World/grass/tuft_0..5.png (192 x 144, pivot bottom centre) and
Art/World/fx_leaf.png (64 x 64).
"""
from __future__ import annotations

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/World"
PAL = np.float32([[0.235, 0.20, 0.09], [0.37, 0.325, 0.14], [0.51, 0.435, 0.20], [0.82, 0.67, 0.15], [0.98, 0.82, 0.33]])
INK = (0.20, 0.15, 0.07)


def pal(t):
    t = float(np.clip(t, 0, 1)) * (len(PAL) - 1)
    i = min(int(t), len(PAL) - 2)
    return PAL[i] * (1 - (t - i)) + PAL[i + 1] * (t - i)


def blade(draw, rng, W, H, S, x0, height, lean, width, light, ink):
    """One tapered blade from (x0, ground) up, curving by lean; drawn as stacked quads at scale S."""
    n = 28
    pts = []
    for k in range(n + 1):
        u = k / n
        x = x0 + lean * height * (u ** 1.7) + rng.normal(0, 0.15)
        y = H - 2 - height * u * (1 - 0.12 * abs(lean) * u)
        pts.append((x, y, width * (1 - u) ** 0.85 + 0.25))
    for k in range(n):
        (xa, ya, wa), (xb, yb, wb) = pts[k], pts[k + 1]
        u = (k + 0.5) / n
        c = pal(0.15 + 0.75 * u ** 0.9 * light + rng.normal(0, 0.03))
        side = pal(min(1.0, 0.25 + 0.85 * u * light))                 # the sun side, lighter
        poly = [(xa - wa, ya), (xb - wb, yb), (xb + wb, yb), (xa + wa, ya)]
        draw.polygon([(p[0] * S, p[1] * S) for p in poly], fill=tuple(int(255 * v) for v in c) + (255,))
        half = [(xa - wa, ya), (xb - wb, yb), (xb - wb * 0.1, yb), (xa - wa * 0.1, ya)]
        draw.polygon([(p[0] * S, p[1] * S) for p in half], fill=tuple(int(255 * v) for v in side) + (235,))
    if ink:
        for k in range(n):
            if 0.25 < k / n < 0.8 and (k // 4) % 2 == 0:              # lost-and-found: the line comes and goes
                (xa, ya, wa), (xb, yb, wb) = pts[k], pts[k + 1]
                draw.line([((xa + wa) * S, ya * S), ((xb + wb) * S, yb * S)], fill=tuple(int(255 * v) for v in INK) + (120,), width=max(1, S // 2))
    return pts[-1]


def tuft(seed, W=192, H=144, S=3):
    rng = np.random.default_rng(seed)
    big = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    nb = int(rng.integers(16, 26))
    order = sorted(range(nb), key=lambda i: rng.random())
    for i in order:
        x0 = W / 2 + rng.normal(0, W * 0.13)
        height = rng.uniform(H * 0.42, H * 0.92)
        lean = rng.normal(0, 0.35) + (x0 - W / 2) / W * 0.9
        width = rng.uniform(1.6, 3.2)
        light = rng.uniform(0.55, 1.0)
        tip = blade(d, rng, W, H, S, x0, height, lean, width, light, rng.random() < 0.35)
        if rng.random() < 0.18:                                        # a seed head
            for k in range(5):
                cx, cy = (tip[0] + rng.normal(0, 1.2)) * S, (tip[1] + 2 + k * 2.2) * S
                r = rng.uniform(0.9, 1.5) * S
                c = pal(0.85 + rng.normal(0, 0.05))
                d.ellipse([cx - r, cy - r * 1.4, cx + r, cy + r * 1.4], fill=tuple(int(255 * v) for v in c) + (240,))
    im = big.resize((W, H), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32)
    # gouache tooth: a low-frequency value wobble, never a pattern
    yy, xx = np.mgrid[0:H, 0:W]
    tooth = 1 + 0.06 * np.sin(xx * 0.21 + seed) * np.sin(yy * 0.17 + seed * 0.7)
    a[..., :3] = np.clip(a[..., :3] * tooth[..., None], 0, 255)
    # straight colour bled under the alpha edge (no dark fringe when filtered)
    rgb = Image.fromarray(a[..., :3].astype(np.uint8)); alpha = a[..., 3]
    bled = np.asarray(rgb.filter(ImageFilter.MaxFilter(3))).astype(np.float32)
    w = (alpha / 255.0)[..., None]
    a[..., :3] = a[..., :3] * (w > 0.02) + bled * (w <= 0.02)
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def leaf(seed=11, N=64, S=4):
    rng = np.random.default_rng(seed)
    big = Image.new("RGBA", (N * S, N * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    c = N * S / 2
    pts = []
    for k in range(120):                                               # a fig leaf: five rounded lobes
        t = k / 120 * 2 * np.pi
        r = (0.30 + 0.12 * np.cos(5 * t) + 0.03 * rng.normal()) * N * S
        pts.append((c + r * np.cos(t), c + r * np.sin(t) * 0.9))
    dry = (0.66, 0.50, 0.24)
    d.polygon(pts, fill=tuple(int(255 * v) for v in dry) + (255,))
    for k in range(5):                                                 # veins
        t = k / 5 * 2 * np.pi
        d.line([(c, c), (c + 0.33 * N * S * np.cos(t), c + 0.3 * N * S * np.sin(t))], fill=(110, 76, 34, 200), width=S)
    d.line([(c, c), (c, c + 0.46 * N * S)], fill=(110, 76, 34, 220), width=S)       # the stalk
    return big.resize((N, N), Image.LANCZOS)


def main():
    (OUT / "grass").mkdir(parents=True, exist_ok=True)
    for i in range(6):
        tuft(101 + i * 17).save(OUT / "grass" / f"tuft_{i}.png")
    leaf().save(OUT / "fx_leaf.png")
    print("tufts and leaf written to", OUT)


if __name__ == "__main__":
    main()
