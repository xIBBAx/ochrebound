"""The places' marginalia sigils (owner, 29 Nov 2026): one tiny hand-inked glyph per place, set at the centre of the place
card's terracotta rule, so arriving somewhere new feels like turning to a fresh page of the ledger.

Each glyph is a few brush strokes in the scribe's red (#9A3B22): every stroke swells in the middle and tapers to a fine
point at both ends (a pointed brush's pressure), with round tips; rendered 4x4 supersampled from the stroke geometry, so
the edges are clean at any size. Restraint over illustration: each reads at 26 px.

  bridge   The Shared Bridge      a deck over two arches
  door     The Door of the Kiln   an arch with its keystone
  lane     Artisans' Lane         an anvil, three sparks
  square   Old Kiln Square        the well's ring, its rope
  steps    Dye-Makers' Steps      a rod with three hanging threads
  parapet  The High Parapet       a twin mountain crest
  scar     The Eastern Scar       a peak split by a crack
  walled   The Walled-Up Arch     an arch closed with courses of stone

Output: unity/.../Resources/Menu/place_sigils.png, 8 cells of 64 x 64 (PlaceLedger reads the cell by place id, same order)
    python3 tools/art/place_sigils.py [OUT.png] [--sheet REVIEW.png]
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ORDER = ["bridge", "door", "lane", "square", "steps", "parapet", "scar", "walled"]
CELL, SS = 64, 4
RUBRIC = (0x9A, 0x3B, 0x22)


def arc(cx, cy, r, a0, a1, n=24):
    """Points along an arc (degrees, 0 = right, 90 = down in image space)."""
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def line(*pts, n=12):
    out = []
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        out += [(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n) for i in range(n)]
    return out + [pts[-1]]


# strokes in a 64 px cell: (points, max width px); the glyph sits in ~8..56
GLYPHS = {
    "bridge": [(line((8, 26), (56, 26)), 3.2),
               (arc(20, 42, 10, 180, 360), 2.6), (arc(44, 42, 10, 180, 360), 2.6),
               (line((8, 26), (8, 44)), 2.4), (line((56, 26), (56, 44)), 2.4)],
    "door": [(line((18, 54), (18, 30)) + arc(32, 30, 14, 180, 360)[1:] + line((46, 30), (46, 54))[1:], 3.0),
             (line((29, 12), (35, 12), (33.5, 20), (30.5, 20), (29, 12)), 2.4),
             (line((24, 54), (40, 54)), 2.2)],
    "lane": [(line((12, 38), (22, 36), (44, 36), (52, 34)), 3.4),
             (line((22, 36), (24, 44), (40, 44), (42, 36)), 3.0),
             (line((26, 44), (22, 54), (42, 54), (38, 44)), 2.6),
             (line((30, 26), (27, 16)), 2.0), (line((35, 25), (37, 13)), 2.0), (line((40, 27), (46, 19)), 2.0)],
    "square": [(arc(32, 38, 15, 0, 360, n=48), 3.0),
               (arc(32, 38, 9, 200, 340), 1.8),
               (line((32, 23), (32, 10)), 2.0), (line((24, 10), (40, 10)), 2.6)],
    "steps": [(line((10, 14), (54, 14)), 3.2),
              ([(18 + 2.2 * math.sin(t / 3.0), 14 + t) for t in np.linspace(0, 30, 24)], 2.2),
              ([(32 + 2.2 * math.sin(t / 3.0 + 1.5), 14 + t) for t in np.linspace(0, 40, 28)], 2.2),
              ([(46 + 2.2 * math.sin(t / 3.0 + 3.0), 14 + t) for t in np.linspace(0, 22, 20)], 2.2)],
    "parapet": [(line((6, 50), (22, 20), (32, 36), (44, 14), (58, 50)), 3.2),
                (line((16, 32), (20, 29)), 1.6), (line((40, 24), (44, 21)), 1.6)],
    "scar": [(line((8, 52), (32, 12), (56, 52)), 3.2),
             (line((32, 14), (29, 24), (35, 31), (30, 40), (34, 48)), 2.2)],
    "walled": [(line((16, 54), (16, 32)) + arc(32, 32, 16, 180, 360)[1:] + line((48, 32), (48, 54))[1:], 3.0),
               (line((18, 36), (46, 36)), 1.7), (line((18, 45), (46, 45)), 1.7),
               (line((27, 36), (27, 45)), 1.5), (line((38, 36), (38, 45)), 1.5),
               (line((22, 45), (22, 53)), 1.5), (line((33, 45), (33, 53)), 1.5), (line((43, 45), (43, 53)), 1.5),
               (line((24, 26), (40, 26)), 1.6)],
}


def stroke_cover(pts, wmax, size):
    """Coverage of one tapered stroke on a (size x size) supersampled grid."""
    s = size / CELL
    p = np.array(pts, np.float32) * s
    seg_len = np.linalg.norm(np.diff(p, axis=0), axis=1)
    cum = np.concatenate([[0], np.cumsum(seg_len)]); L = max(cum[-1], 1e-3)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5
    best = np.full((size, size), np.inf, np.float32); tbest = np.zeros((size, size), np.float32)
    for i in range(len(p) - 1):
        a, b = p[i], p[i + 1]; d = b - a; ll = float(d @ d) + 1e-9
        t = np.clip(((xx - a[0]) * d[0] + (yy - a[1]) * d[1]) / ll, 0, 1)
        dist = np.hypot(xx - (a[0] + t * d[0]), yy - (a[1] + t * d[1]))
        m = dist < best
        best[m] = dist[m]; tbest[m] = ((cum[i] + t * seg_len[i]) / L)[m]
    # brush pressure: swells to wmax at the middle, ~30 % at the tips
    w = wmax * s * (0.3 + 0.7 * np.clip(np.sin(np.pi * np.clip(tbest, 0, 1)), 0, 1) ** 0.6)
    return (best <= w * 0.5).astype(np.float32)


def glyph(name):
    size = CELL * SS
    cov = np.zeros((size, size), np.float32)
    for pts, w in GLYPHS[name]:
        cov = np.maximum(cov, stroke_cover(pts, w, size))
    return cov.reshape(CELL, SS, CELL, SS).mean(axis=(1, 3))


def main():
    root = Path(__file__).resolve().parents[2]
    argv = sys.argv[1:]
    sheet = Path(argv[argv.index("--sheet") + 1]) if "--sheet" in argv else None
    if sheet is not None:
        i = argv.index("--sheet"); argv = argv[:i] + argv[i + 2:]
    out = Path(argv[0]) if argv else root / "unity/Ochrebound/Assets/Ochrebound/Resources/Menu/place_sigils.png"
    atlas = np.zeros((CELL, CELL * len(ORDER), 4), np.uint8)
    for i, n in enumerate(ORDER):
        c = glyph(n)
        if c[0].max() > 0.02 or c[-1].max() > 0.02 or c[:, 0].max() > 0.02 or c[:, -1].max() > 0.02:
            raise SystemExit(f"sigil {n} touches its cell border")
        atlas[:, i * CELL:(i + 1) * CELL, :3] = RUBRIC
        atlas[:, i * CELL:(i + 1) * CELL, 3] = np.round(c * 255).astype(np.uint8)
    Image.fromarray(atlas, "RGBA").save(out, optimize=True)
    print(out, atlas.shape[1], "x", atlas.shape[0], out.stat().st_size, "B; order:", ",".join(ORDER))
    if sheet is not None:
        bg = Image.new("RGB", (atlas.shape[1] * 3 + 40, CELL * 3 + 60), (0xF3, 0xE9, 0xDC))
        big = Image.fromarray(atlas, "RGBA").resize((atlas.shape[1] * 3, CELL * 3), Image.Resampling.LANCZOS)
        bg.paste(big, (20, 10), big)
        small = Image.fromarray(atlas, "RGBA").resize((atlas.shape[1] * 26 // 64, 26), Image.Resampling.LANCZOS)
        bg.paste(small, (20, CELL * 3 + 20), small)
        bg.save(sheet); print("sheet", sheet)


if __name__ == "__main__":
    main()
