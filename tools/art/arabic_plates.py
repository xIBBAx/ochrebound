"""Typeset the town's Arabic and Persian names with HarfBuzz + Amiri and raster them as plates for Unity.

    ~/.venvs/ochrebound/bin/python -I tools/art/arabic_plates.py [--check]

TextMeshPro has no complex-script shaper, and Amiri's calligraphy lives in its OpenType layout (contextual forms,
connections, lam-alef and stacked joins): presentation-form shaping would join letters but lose most of the letterforms
(measured: glyph IoU 0.01-0.6 against HarfBuzz at most positions). So the fixed names are shaped here by HarfBuzz (the
shaper browsers and operating systems use) with the right language (ar / fa), drawn with FreeType at EM_PX per em and
written as white-on-alpha plates (tinted with the ink colour in Unity, mipmapped). Source of truth:
art/spec/world/places.json. Output: unity/.../Art/Places/<id>.png and places_art.json (em size, baseline, ink box, glyph
ids, and hashes of text and font). --check verifies every plate is up to date and contains no missing glyph.
"""
import argparse
import hashlib
import json
import sys
from pathlib import Path

import freetype
import numpy as np
import uharfbuzz as hb
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
FONT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Fonts/Amiri-Regular.ttf"
SPEC = ROOT / "art/spec/world/places.json"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Places"
EM_PX = 192
PAD = 12


def entries():
    spec = json.loads(SPEC.read_text())
    out = [{"id": "town", **spec["town"]}]
    out += [p for p in spec["places"] if p.get("native")]
    return out


def sha(b):
    return hashlib.sha256(b).hexdigest()[:16]


def shape(text, lang):
    face = hb.Face(hb.Blob.from_file_path(str(FONT)))
    font = hb.Font(face)
    upem = face.upem
    buf = hb.Buffer()
    buf.add_str(text)
    buf.direction, buf.script, buf.language = "rtl", "Arab", lang
    hb.shape(font, buf, {})
    return upem, list(zip(buf.glyph_infos, buf.glyph_positions))


def render(text, lang):
    upem, glyphs = shape(text, lang)
    k = EM_PX / upem
    ft = freetype.Face(str(FONT))
    ft.set_char_size(EM_PX * 64)
    placed, pen = [], 0.0
    for info, pos in glyphs:                       # HarfBuzz returns RTL runs in visual (left-to-right) order
        ft.load_glyph(info.codepoint, freetype.FT_LOAD_RENDER | freetype.FT_LOAD_NO_HINTING)
        g = ft.glyph
        bm = g.bitmap
        a = np.array(bm.buffer, np.uint8).reshape(bm.rows, bm.width) if bm.rows else np.zeros((0, 0), np.uint8)
        x = pen + pos.x_offset * k + g.bitmap_left
        y = -(pos.y_offset * k) - g.bitmap_top        # y down, baseline at 0
        placed.append((a, x, y))
        pen += pos.x_advance * k
    x0 = min([x for a, x, y in placed if a.size] + [0.0]); x1 = max([x + a.shape[1] for a, x, y in placed if a.size] + [pen])
    y0 = min(y for a, x, y in placed if a.size); y1 = max(y + a.shape[0] for a, x, y in placed if a.size)
    W, H = int(np.ceil(x1 - x0)) + 2 * PAD, int(np.ceil(y1 - y0)) + 2 * PAD
    canvas = np.zeros((H, W), np.float32)
    for a, x, y in placed:
        if not a.size:
            continue
        ox, oy = int(round(x - x0)) + PAD, int(round(y - y0)) + PAD
        canvas[oy:oy + a.shape[0], ox:ox + a.shape[1]] = np.maximum(canvas[oy:oy + a.shape[0], ox:ox + a.shape[1]], a / 255.0)
    rgba = np.zeros((H, W, 4), np.uint8)
    rgba[..., :3] = 255
    rgba[..., 3] = (canvas * 255 + 0.5).astype(np.uint8)
    meta = {"em_px": EM_PX, "pad_px": PAD, "width_px": W, "height_px": H, "baseline_from_top_px": round(-y0 + PAD, 2),
            "advance_px": round(pen, 2), "glyphs": [int(i.codepoint) for i, _ in glyphs],
            "missing_glyphs": sum(1 for i, _ in glyphs if i.codepoint == 0)}
    return rgba, meta


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    a = ap.parse_args()
    font_sha = sha(FONT.read_bytes())
    art_json = OUT / "places_art.json"
    have = {m["id"]: m for m in json.loads(art_json.read_text()).get("plates", [])} if art_json.exists() else {}
    out, problems = {}, []
    for e in entries():
        key = sha(f"{e['native']}|{e['lang']}|{EM_PX}".encode())
        if a.check:
            m = have.get(e["id"])
            if m is None or m.get("text_sha") != key or m.get("font_sha") != font_sha or not (OUT / f"{e['id']}.png").exists():
                problems.append(f"{e['id']}: plate missing or stale")
            elif m.get("missing_glyphs"):
                problems.append(f"{e['id']}: {m['missing_glyphs']} missing glyphs")
            continue
        rgba, meta = render(e["native"], e["lang"])
        if meta["missing_glyphs"]:
            problems.append(f"{e['id']}: {meta['missing_glyphs']} missing glyphs")
        OUT.mkdir(parents=True, exist_ok=True)
        Image.fromarray(rgba, "RGBA").save(OUT / f"{e['id']}.png", optimize=True)
        out[e["id"]] = {"id": e["id"], "png": f"{e['id']}.png", "native": e["native"], "lang": e["lang"], "text_sha": key, "font_sha": font_sha, **meta}
        print(f"{e['id']}: {e['native']} ({e['lang']}) {meta['width_px']}x{meta['height_px']} px, {len(meta['glyphs'])} glyphs")
    if not a.check:
        art_json.write_text(json.dumps({"plates": list(out.values())}, indent=1, ensure_ascii=False))
    for p in problems:
        print("FAIL", p)
    if a.check:
        print(f"{len(entries()) - len(problems)}/{len(entries())} plates current")
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
