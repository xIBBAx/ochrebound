"""Sparks, chips and specks that fly out of an in-place flipbook's box fade out before its edge (27 Nov 2026, the
border audit: two of the smith's frames had a spark streak reach the right edge of his box at full strength, so it
ended on a straight line in mid-air; the owner: "no video, flipbook or sprite can ever clip a limb").

An in-place book's frames play inside one fixed box of the painting (flipbook.py); whatever the Flow clip threw past it
was cut. Here every frame's pieces that touch the box's content edge and are small (a spark, under 2 % of the box and
not joined to the figure) lose their alpha toward that edge over RAMP px, so they thin out as they leave. The figure
and anything joined to it are never touched. The frames are softened already (ink_soften.book), so each edited
frame's new hash is written into the book's ink.json, or the next softening pass would soften it twice.

    ~/.venvs/ochrebound/bin/python -I tools/art/book_edge_fade.py BOOK [--check]     # e.g. smith
Originals go to ArtDirection/flipbooks_pre_edge/BOOK/ (git-ignored, like flipbooks_pre_twos).
"""
from __future__ import annotations

import hashlib
import json
import shutil
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
FB = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
BACK = ROOT / "ArtDirection/flipbooks_pre_edge"
RAMP = 10.0


def main(book, check):
    d = FB / book
    j = json.loads((d / f"{book}.json").read_text())
    rec_p = d / "ink.json"
    rec = json.loads(rec_p.read_text()) if rec_p.exists() else {}
    edited = 0
    for lp in j["loops"]:
        for i, fn in enumerate(lp["files"]):
            p = d / fn
            im = np.asarray(Image.open(p).convert("RGBA")).copy()
            wp, hp, w, h = lp["sizes"][4 * i:4 * i + 4]
            box = im[hp - h:hp, :w]                       # content at the padded image's bottom-left
            a = box[..., 3].astype(np.float32) / 255
            m = (a > 0.06).astype(np.uint8)
            n, lb, st, _ = cv2.connectedComponentsWithStats(m, 8)
            yy, xx = np.mgrid[0:h, 0:w]
            dist = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx)).astype(np.float32)
            ramp = np.clip(dist / RAMP, 0, 1); ramp = ramp * ramp * (3 - 2 * ramp)
            fade = np.ones((h, w), np.float32); hit = 0
            for c in range(1, n):
                x, y, cw, ch, area = st[c]
                touches = x == 0 or y == 0 or x + cw >= w or y + ch >= h
                if touches and area < 0.02 * w * h:
                    sel = cv2.dilate((lb == c).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
                    fade[sel] = np.minimum(fade[sel], ramp[sel])
                    hit += 1
            if not hit:
                continue
            na = (a * fade * 255 + 0.5).astype(np.uint8)
            edge_after = max(int((na[0] > 15).sum()), int((na[-1] > 15).sum()), int((na[:, 0] > 15).sum()), int((na[:, -1] > 15).sum()))
            print(f"{fn}: {hit} small piece(s) on the box edge faded; edge px > 15 after: {edge_after}")
            if check:
                continue
            (BACK / book / Path(fn).parent).mkdir(parents=True, exist_ok=True)
            if not (BACK / book / fn).exists():
                shutil.copy(p, BACK / book / fn)
            # stored premultiplied in linear light (edge_premultiply: sRGB(linear(rgb) x a)): scale in linear light
            k = np.where(a > 0, (na.astype(np.float32) / 255) / np.maximum(a, 1e-6), 0)[..., None]
            g = box[..., :3].astype(np.float32) / 255
            lin = np.where(g <= 0.04045, g / 12.92, ((g + 0.055) / 1.055) ** 2.4) * k
            g2 = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(np.clip(lin, 0, 1), 1 / 2.4) - 0.055)
            box[..., :3] = np.clip(g2 * 255 + 0.5, 0, 255).astype(np.uint8)
            box[..., 3] = na
            im[hp - h:hp, :w] = box
            Image.fromarray(im, "RGBA").save(p)
            if fn in rec:
                rec[fn]["sha"] = hashlib.sha256(p.read_bytes()).hexdigest()
            edited += 1
    if not check and edited:
        rec_p.write_text(json.dumps(rec, indent=0))
    print(f"{book}: {edited} frame(s) edited" + (" (check only)" if check else ""))


if __name__ == "__main__":
    main(sys.argv[1], "--check" in sys.argv)
