"""The two downloaded nature templates, filtered into Ochrebound's gouache (session c5579595, 29 Nov 2026; owner: 2-4
downloaded CC0/MIT templates, never built from scratch, re-tinted into the palette; ArtDirection/nature/LEDGER.md).

  1. Kenney "Particle Pack" (CC0, kenney.nl / opengameart.org/content/particle-pack-80-sprites): smoke_01, smoke_02 (wisps,
     for the valley fog) and smoke_07 (soft puffs, for the curling chimney smoke). Their luminance becomes coverage (the
     PNGs are grey on opaque black); colour is white (the particle's own tint carries the palette); 3 cells of 256 px.
  2. OpenGameArt "Random Nature Assets - LeafA.png" (CC0): one leaf, posterised to 3 values and recoloured to the fig
     crown's olive-ochre gouache with an iron-gall edge, 128 px; the particles tint it olive, ochre-green or sere.

    python3 tools/art/nature_templates.py KENNEY_PNG_DIR LEAF_PNG
Writes unity/Ochrebound/Assets/Ochrebound/Resources/Nature/{smoke_sheet.png, leaf.png}.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Nature"


def smoke(src: Path):
    cells = []
    for name in ("smoke_01.png", "smoke_02.png", "smoke_07.png"):
        im = Image.open(src / name).convert("L").resize((256, 256), Image.Resampling.LANCZOS)
        a = np.asarray(im, np.float32) / 255.0
        a = np.clip((a - 0.04) / 0.96, 0, 1) ** 1.15                 # the black floor to clear, a little gamma: soft gouache
        # a radial fade, so no cell ever shows its square
        y, x = np.mgrid[0:256, 0:256]; r = np.hypot(x - 127.5, y - 127.5) / 128.0
        a *= np.clip((1.0 - r) / 0.18, 0, 1)
        cell = np.dstack([np.full_like(a, 255), np.full_like(a, 255), np.full_like(a, 255), a * 255]).astype(np.uint8)
        cells.append(cell)
    sheet = np.concatenate(cells, axis=1)
    Image.fromarray(sheet, "RGBA").save(OUT / "smoke_sheet.png", optimize=True)
    return sheet.shape


def leaf(src: Path):
    im = Image.open(src).convert("RGBA")
    im.thumbnail((128, 128), Image.Resampling.LANCZOS)
    rgb = im.convert("RGB").filter(ImageFilter.MedianFilter(5))           # flat gouache areas, not photographic veins
    a = np.dstack([np.asarray(rgb, np.float32), np.asarray(im, np.float32)[..., 3]])
    al = a[..., 3] / 255.0
    lum = (a[..., :3] @ np.array([0.299, 0.587, 0.114])) / 255.0
    # three gouache values from the leaf's own light: shade, body, light (the fig crown's olive and ochre-green)
    shade, body, light = np.array([78, 84, 38]), np.array([128, 128, 58]), np.array([176, 166, 92])
    t = np.clip((lum - lum[al > 0.5].min()) / max(1e-3, np.ptp(lum[al > 0.5])), 0, 1)
    col = np.where(t[..., None] < 0.38, shade, np.where(t[..., None] < 0.72, body, light)).astype(np.float32)
    # an iron-gall edge: where coverage falls off
    edge = np.clip((0.95 - al) * 3.0, 0, 1) * (al > 0.05)
    col = col * (1 - edge[..., None] * 0.6) + np.array([42, 28, 20]) * (edge[..., None] * 0.6)
    out = np.dstack([col, al * 255]).clip(0, 255).astype(np.uint8)
    img = Image.fromarray(out, "RGBA")
    canvas = Image.new("RGBA", (128, 128), (0, 0, 0, 0)); canvas.paste(img, ((128 - img.width) // 2, (128 - img.height) // 2), img)
    canvas.save(OUT / "leaf.png", optimize=True)
    return canvas.size


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    print("smoke sheet", smoke(Path(sys.argv[1])), "leaf", leaf(Path(sys.argv[2])))
