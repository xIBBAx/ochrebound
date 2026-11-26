"""The foot of Panel 3's well wall (26 Nov 2026, AGY T7 REG-02: "cyan sky smear right of the well amphora", cams
30-42.5). The depth split opened the hazy greenery behind the amphora; plane_patch p3_wellwall repainted a stone wall
there down to canvas y 1380, but the opening runs to ~1421, so a strip at the wall's foot stayed see-through and the
far sky showed between the amphora and the potter's shelf, under the weeds.

The strip is closed with the wall itself: the rows of painted stone just above the hole, carried down under the paint
that is there (the weeds and the amphora's edge stay in front), in the colour plane and its normal map alike.
Runs on the SHIPPED planes (after pad4.apply, beside far_clean: living_extras.main); pad4.json and the living marks
take the new hashes.

    ~/.venvs/ochrebound/bin/python -I tools/art/wall_foot.py [--check]
"""
from __future__ import annotations

import hashlib
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
SEARCH = (1600, 1230, 1900, 1360)       # shipped Panel3/L4 texels round the strip (x0, y0, x1, y1)


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def fill(check=False):
    f, fn = ART / "Panel3/L4.png", ART / "Panel3/L4_n.png"
    im = np.asarray(Image.open(f).convert("RGBA")).astype(np.float32) / 255
    nm = np.asarray(Image.open(fn).convert("RGBA")).astype(np.float32) / 255
    x0, y0, x1, y1 = SEARCH
    hole = im[y0:y1, x0:x1, 3] < 0.98
    n, lb, st, _ = cv2.connectedComponentsWithStats(hole.astype(np.uint8), 8)
    if n < 2:
        print("wall_foot: no opening left at the well wall's foot"); return 0
    k = 1 + int(np.argmax(st[1:, 4]))
    hx, hy, hw, hh, ar = st[k]
    hx += x0; hy += y0
    m = np.zeros(im.shape[:2], bool); m[y0:y1, x0:x1] = lb == k
    m = cv2.dilate(m.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    # the wall above, shifted down by the strip's height (+ a few rows so the copy comes from solid stone)
    sh = hh + 6
    src_c = np.zeros_like(im); src_n = np.zeros_like(nm)
    src_c[sh:] = im[:-sh]; src_n[sh:] = nm[:-sh]
    if src_c[m, 3].min() < 0.98:
        print("wall_foot: the rows above are not solid stone, nothing done"); return 0
    a = im[..., 3:4]
    out, outn = im.copy(), nm.copy()
    out[m, :3] = (im[..., :3] * a + src_c[..., :3] * (1 - a))[m]      # under the paint that is there
    out[m, 3] = 1.0
    outn[m, :3] = (nm[..., :3] * a + src_n[..., :3] * (1 - a))[m]
    outn[m, 3] = np.maximum(nm[m, 3], 1.0)
    print(f"wall_foot: opening at texels {hx}-{hx + hw} x {hy}-{hy + hh} ({int(ar)} px) closed with the wall {sh} rows above")
    if check:
        return int(m.sum())
    for path, arr in ((f, out), (fn, outn)):
        before = sha(path)
        Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, compress_level=6)
        side = json.loads((ART / "pad4.json").read_text())
        rel = str(path.relative_to(ART))
        if rel in side.get("files", {}) and side["files"][rel]["done"] == before:
            side["files"][rel]["done"] = sha(path)
            (ART / "pad4.json").write_text(json.dumps(side, indent=1))
        mark = ROOT / "ArtDirection/work/living" / f"{path.parent.name}_{path.name}.written"
        if mark.exists() and mark.read_text() == before:
            mark.write_text(sha(path))
    return int(m.sum())


if __name__ == "__main__":
    fill("--check" in sys.argv)
