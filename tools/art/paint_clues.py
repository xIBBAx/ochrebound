"""Paint the small clue textures the town's canon calls for (deterministic, same gouache palette as the world).

    ~/.venvs/ochrebound/bin/python tools/art/paint_clues.py
  thumb_large.png / thumb_small.png   an ochre thumbprint (whorl ridges, pressed edge, a little ink spread):
                                      the Ochre Oath's mark on checked plans, the Claude door frame, bridge posts
  chalk_slot.png                      a chalk outline of a future building on a wall: rough strokes, an arched door,
                                      measurement ticks (room to grow, docs/STORY.md Stage 0)
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
DST = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Clues"
OCHRE = np.array([176, 98, 46]) / 255


def noise(n, cell, seed):
    rng = np.random.default_rng(seed)
    g = rng.random((n // cell + 2, n // cell + 2))
    return np.asarray(Image.fromarray((g * 255).astype(np.uint8)).resize((n + 2 * cell, n + 2 * cell), Image.BICUBIC), float)[cell:cell + n, cell:cell + n] / 255


def thumb(size, seed, aspect=1.28):
    n = size
    y, x = (np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1)
    x = x * aspect          # a thumbprint is taller than it is wide
    r = np.sqrt(x * x + y * y)
    warp = 0.10 * (noise(n, 24, seed) - 0.5) + 0.05 * (noise(n, 8, seed + 1) - 0.5)
    ang = np.arctan2(y, x)
    # whorl: ridges follow distorted ellipses with a slight spiral, a delta-like flattening at the bottom
    rr = r + warp + 0.035 * ang / math.pi + 0.06 * np.clip(y, 0, 1) ** 2
    ridge = 0.5 + 0.5 * np.cos(rr * 2 * math.pi * 11.0)
    edge = np.clip((1.0 - r) / 0.18, 0, 1) ** 1.2                     # pressed edge: ink thins toward the rim
    press = 0.55 + 0.45 * noise(n, 32, seed + 2)                       # uneven pressure
    a = np.clip(ridge ** 1.6 * edge * press * 1.25, 0, 1)
    a = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)), float) / 255
    col = OCHRE * (0.85 + 0.25 * noise(n, 16, seed + 3))[..., None]
    rgba = np.dstack([np.clip(col, 0, 1), a * 0.9])
    return Image.fromarray((rgba * 255).astype(np.uint8), "RGBA")


def chalk_slot(w=768, h=640, seed=5):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    rng = np.random.default_rng(seed)
    def stroke(p0, p1, width=5):
        n = int(math.dist(p0, p1) / 6) + 2
        pts = [(p0[0] + (p1[0] - p0[0]) * t + rng.normal(0, 1.2), p0[1] + (p1[1] - p0[1]) * t + rng.normal(0, 1.2)) for t in np.linspace(0, 1, n)]
        for a, b in zip(pts, pts[1:]):
            if rng.random() < 0.93:                                   # chalk skips on the stone
                d.line([a, b], fill=(244, 241, 230, int(rng.uniform(150, 235))), width=width)
    m = 40
    for p0, p1 in (((m, h - m), (w - m, h - m)), ((m, h - m), (m, m + 90)), ((w - m, h - m), (w - m, m + 90)),
                   ((m, m + 90), (w - m, m + 90)), ((m - 14, m + 90), (w - m + 14, m + 90))):
        stroke(p0, p1)
    cx, dw, dh = w // 2, 150, 260                                     # an arched door, drawn twice (the first try)
    for k in range(2):
        o = k * 3
        stroke((cx - dw // 2 + o, h - m), (cx - dw // 2 + o, h - m - dh + 75))
        stroke((cx + dw // 2 + o, h - m), (cx + dw // 2 + o, h - m - dh + 75))
        arc = [(cx + o + dw // 2 * math.cos(t), h - m - dh + 75 - 75 * math.sin(t)) for t in np.linspace(0, math.pi, 14)]
        for a, b in zip(arc, arc[1:]):
            stroke(a, b, 4)
    for k in range(9):                                               # measurement ticks along the base
        x = m + k * (w - 2 * m) / 8
        stroke((x, h - m + 6), (x, h - m + 22), 3)
    return im.filter(ImageFilter.GaussianBlur(0.6))


def main():
    DST.mkdir(parents=True, exist_ok=True)
    thumb(256, 3).save(DST / "thumb_large.png")
    thumb(192, 8, aspect=1.32).save(DST / "thumb_small.png")
    chalk_slot().save(DST / "chalk_slot.png")
    print("clues ->", DST)


if __name__ == "__main__":
    main()
