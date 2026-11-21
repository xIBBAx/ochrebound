"""Measure typefaces the way a player's screen will draw them (no captures: the fonts' own outlines).

    ~/.venvs/ochrebound/bin/python -I tools/qa/type_eval.py [font files...] [--json out.json]

Per font, from the outlines rendered with FreeType at 1000 px/em (fractions of the em, so they scale to any size):
  body       glyph extent from the lowest descender to the highest ascender ('bdfhklt' / 'gjpqy'): the "font size"
             the Xbox Accessibility Guidelines (XAG 101) measure (PC floor: 18 px at 1080p; console: 26 px)
  xheight    height of 'x'
  hairline   thinnest stroke: 5th percentile of stroke width along the skeleton of 'noeahsc' (the strokes that thin
             out first when a high-contrast face is drawn small)
  stem       median stroke width (main stems)
  contrast   stem / hairline
Then, for each em size given with --em (px), the hairline and x-height in pixels: a hairline under ~1 px at the
size it is used is drawn as a faint, flickering grey (SDF text cannot keep what the raster grid cannot hold).
"""
import argparse
import json
from pathlib import Path

import freetype
import numpy as np
from scipy import ndimage

EM = 1000


def glyph_bitmap(face, ch):
    face.load_char(ch, freetype.FT_LOAD_RENDER | freetype.FT_LOAD_NO_HINTING)
    b = face.glyph.bitmap
    a = np.array(b.buffer, np.uint8).reshape(b.rows, b.width) if b.rows else np.zeros((0, 0), np.uint8)
    return a, face.glyph.bitmap_top, b.rows


def skeleton_widths(a):
    m = a > 127
    if not m.any():
        return np.array([])
    d = ndimage.distance_transform_edt(m)
    # medial axis approximation: local maxima of the distance map along any direction
    mx = ndimage.maximum_filter(d, size=3)
    ridge = m & (d >= mx - 0.5) & (d > 1)
    return 2 * d[ridge]


def measure(path):
    face = freetype.Face(str(path))
    face.set_pixel_sizes(0, EM)
    tops, bots = [], []
    for ch in "bdfhklt":
        _a, top, _r = glyph_bitmap(face, ch); tops.append(top)
    for ch in "gjpqy":
        _a, top, rows = glyph_bitmap(face, ch); bots.append(top - rows)
    xa, xtop, xrows = glyph_bitmap(face, "x")
    widths = np.concatenate([skeleton_widths(glyph_bitmap(face, ch)[0]) for ch in "noeahsc"])
    hair, stem = float(np.percentile(widths, 5)), float(np.median(widths))
    return {"font": Path(path).name, "family": face.family_name.decode(errors="ignore"),
            "style": face.style_name.decode(errors="ignore"),
            "body": round((max(tops) - min(bots)) / EM, 4), "xheight": round(xtop / EM, 4),
            "hairline": round(hair / EM, 4), "stem": round(stem / EM, 4), "contrast": round(stem / max(hair, 1e-6), 2)}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("fonts", nargs="+")
    ap.add_argument("--em", default="13.6,20,24.4,36.7", help="em sizes in px to report (comma list)")
    ap.add_argument("--json", default="")
    a = ap.parse_args()
    ems = [float(x) for x in a.em.split(",") if x]
    rows = [measure(f) for f in a.fonts]
    for r in rows:
        r["at_em_px"] = {str(e): {"body_px": round(r["body"] * e, 1), "xheight_px": round(r["xheight"] * e, 1),
                                  "hairline_px": round(r["hairline"] * e, 2)} for e in ems}
        print(f"{r['family']} {r['style']}: body {r['body']:.3f} em, x {r['xheight']:.3f}, hairline {r['hairline']:.4f}, "
              f"stem {r['stem']:.4f}, contrast {r['contrast']}")
        print("   " + "  ".join(f"@{e:g}px: body {v['body_px']} x {v['xheight_px']} hair {v['hairline_px']}" for e, v in zip(ems, r["at_em_px"].values())))
    if a.json:
        Path(a.json).write_text(json.dumps(rows, indent=1))


if __name__ == "__main__":
    main()
