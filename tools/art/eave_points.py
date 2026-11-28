"""Eave lips on the street plane (L4): where a Giant's pressure front shakes dust and mortar loose (SeismicEmpowerment).

Measured on the painting, never guessed: in every street panel, a column's eave lip is the lowest pixel of a run of
terracotta roof tiles at the top of the building's silhouette (sky above), 6-50 cm thick, with opaque wall under it. Where panels overlap, the panel drawn on top
(the higher sorting order) owns the column wherever it is opaque. Prints C# Vector2 literals (world metres) and writes a
check image per panel with the points marked.

usage: python tools/art/eave_points.py OUT_DIR
"""
import sys, json, colorsys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
# world bounds per panel (Unity, 28 Nov 2026: SpriteRenderer.bounds of Plane L4's plates; the street plane sits at x 0)
PANELS = [  # name, file, xmin, ymin, xmax, ymax, order
    ("panel 1", "L4.png", -0.8584, -0.8584, 17.8197, 8.4807, -33),
    ("panel 2", "Panel2/L4.png", 14.1116, -0.8584, 32.7897, 8.4807, -32),
    ("panel 3", "Panel3/L4.png", 28.4635, -0.8584, 47.1416, 8.4807, -31),
    ("panel 4", "Panel4/L4.png", 40.9528, -0.8584, 78.3090, 8.4807, -30),
]
Y_LO, Y_HI = 3.6, 6.6          # above the children's heads, below the far roofs' line
SPACING = 0.55                 # metres between kept points along a lip


def tiles(rgb):
    r, g, b = [rgb[..., i] / 255.0 for i in range(3)]
    mx = np.max(rgb, axis=2) / 255.0; mn = np.min(rgb, axis=2) / 255.0
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    hue = np.zeros_like(mx)
    m = (mx == r) & (mx > mn)
    hue[m] = ((g[m] - b[m]) / (mx[m] - mn[m])) % 6
    hue = hue * 60.0
    # measured 28 Nov 2026 on Panel3/L4 (tiles vs wall): tiles hue ~26, sat ~0.6, value ~0.55, r/g ~1.5; the ochre walls
    # (and their bare plaster patches) hue ~29.5, sat ~0.41, value ~0.8, r/g ~1.26
    return (sat > 0.5) & (mx > 0.25) & (mx < 0.85) & ((hue < 33) | (hue > 350)) & (r > g * 1.35)


def main(out):
    out = Path(out); out.mkdir(parents=True, exist_ok=True)
    owned = []   # (world x, world y, order)
    for name, f, x0, y0, x1, y1, order in PANELS:
        im = np.asarray(Image.open(ROOT / f).convert("RGBA")).astype(np.float32)
        h, w = im.shape[:2]
        rgb, a = im[..., :3], im[..., 3] / 255.0
        t = tiles(rgb) & (a > 0.9)
        # a 3x3 majority: single speckles in the stone are not roofs
        k = np.zeros_like(t, dtype=np.int32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                k += np.roll(np.roll(t, dy, 0), dx, 1)
        t = k >= 6
        mpp_x = (x1 - x0) / w; mpp_y = (y1 - y0) / h
        row_lo = int((y1 - Y_HI) / mpp_y); row_hi = int((y1 - Y_LO) / mpp_y)
        pts = []
        step = max(1, int(0.05 / mpp_x))
        for c in range(0, w, step):
            col = t[row_lo:row_hi, c]
            if col.sum() < 12: continue
            ys = np.nonzero(col)[0] + row_lo
            # runs of tiles; a lip = run bottom with opaque non-tile below (wall or soffit), run at least 10 px tall
            runs = np.split(ys, np.nonzero(np.diff(ys) > 2)[0] + 1)
            # the silhouette's top in this column (the sky above it is transparent): a roof is AT the top of a building
            opaque = np.nonzero(a[:row_hi, c] > 0.9)[0]
            if len(opaque) == 0: continue
            top = opaque[0]
            for run in runs:
                thick = (run[-1] - run[0]) * mpp_y
                if len(run) < 10 or thick < 0.06 or thick > 0.5: continue
                if (run[0] - top) * mpp_y > 0.3: continue                 # a wall's plaster patch, not a roof
                bot = run[-1]
                below = a[bot + 3:bot + 14, c]
                if len(below) < 8 or below.min() < 0.9 or t[bot + 3:bot + 14, c].any(): continue
                pts.append((c, bot))
        img = Image.open(ROOT / f).convert("RGB")
        small = img.resize((w // 4, h // 4))
        d = ImageDraw.Draw(small)
        for c, r in pts: d.ellipse((c // 4 - 2, r // 4 - 2, c // 4 + 2, r // 4 + 2), fill=(0, 255, 255))
        small.save(out / f"eaves_{name.replace(' ', '')}.jpg", quality=85)
        for c, r in pts:
            owned.append((x0 + (c + 0.5) * mpp_x, y1 - (r + 1) * mpp_y, order, name, a, c, r))
    # the panel on top owns a column where it is opaque: drop points of a lower panel that a higher opaque panel covers
    keep = []
    for (x, y, order, name, a, c, r) in owned:
        covered = False
        for (n2, f2, x0, y0, x1, y1, o2) in PANELS:
            if o2 <= order or not (x0 <= x <= x1): continue
            im2 = Image.open(ROOT / f2)
            u = int((x - x0) / (x1 - x0) * im2.width); v = int((y1 - y) / (y1 - y0) * im2.height)
            if im2.getpixel((min(u, im2.width - 1), min(v, im2.height - 1)))[3] > 128: covered = True; break
        if not covered: keep.append((x, y))
    keep.sort()
    thin = []
    for x, y in keep:
        if not thin or x - thin[-1][0] >= SPACING: thin.append((x, y))
    print(f"{len(owned)} lip columns, {len(keep)} visible, {len(thin)} kept")
    print(",\n".join(f"new Vector2({x:.2f}f, {y:.2f}f)" for x, y in thin))
    json.dump([[round(x, 3), round(y, 3)] for x, y in thin], open(out / "eaves.json", "w"))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "eaves_out")
