"""The fig's nearest leaves for the High Parapet's crane (World.VistaOverlookZone, 28 Nov 2026).

The camera rises up through the fig's crown: its nearest leaves come down past the lens faster than anything and cover
the frame while the street gives way to the parapet. The owner's ChatGPT painted the crown seen from inside it
(ArtDirection/vista/chatgpt_fig_crown_wide.png: leaves edge to edge, ragged tips on flat magenta at the top and bottom).
Here: the magenta is keyed out (with despill, so no pink rim), and the leaves are put out of focus as a lens this close
would see them (a blur on premultiplied colour, so no dark halo).

    ~/.venvs/ochrebound/bin/python -I tools/art/vista_leaves.py
Writes unity/.../Art/HeroFrame/vista/leaves.png and prints the band (fractions of the height) that covers every column,
for VistaOverlookZone.LeavesCover.
"""
from __future__ import annotations

from pathlib import Path

import cv2
import numpy as np

ROOT = Path("/mnt/d/ochrebound")
SRC = ROOT / "ArtDirection/vista/chatgpt_fig_crown_wide.png"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/vista/leaves.png"
BLUR = 3.0          # px at the source's size: the leaves span 21.4 m, ~4 x magnified on a 4K frame, so ~12 px of defocus


def main() -> None:
    bgr = cv2.imread(str(SRC)).astype(np.float32) / 255.0
    b, g, r = bgr[..., 0], bgr[..., 1], bgr[..., 2]
    # magenta-ness: red and blue high together, green far below them
    m = np.clip((np.minimum(r, b) - g - 0.25) / 0.35, 0, 1)
    a = 1.0 - m
    a = cv2.GaussianBlur(a, (0, 0), 0.7)
    # despill: what is left of the key in a half-covered pixel comes out (c = (c - (1 - a) key) / a)
    key = np.array([1.0, 0.0, 1.0], np.float32)
    safe = np.maximum(a, 0.05)[..., None]
    col = np.clip((bgr - (1.0 - a)[..., None] * key) / safe, 0, 1)
    col = np.where(a[..., None] > 0.02, col, 0.0)
    # out of focus: blur colour premultiplied by alpha, and alpha with it
    pa = cv2.GaussianBlur(col * a[..., None], (0, 0), BLUR)
    ab = cv2.GaussianBlur(a, (0, 0), BLUR)
    col = np.where(ab[..., None] > 1e-3, pa / np.maximum(ab, 1e-3)[..., None], 0)
    out = np.dstack([np.clip(col * 255, 0, 255), np.clip(ab * 255, 0, 255)]).astype(np.uint8)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    cv2.imwrite(str(OUT), out)
    full = (ab > 0.985).all(1)
    rows = np.nonzero(full)[0]
    h = ab.shape[0]
    print(f"wrote {OUT} {out.shape[1]}x{out.shape[0]}")
    if len(rows):
        # bottom-up fractions (Unity's sprite y)
        print(f"covering band: rows {rows.min()}-{rows.max()} of {h} -> LeavesCover ({(h - rows.max()) / h:.3f}, {(h - rows.min()) / h:.3f})"
              f", every row inside covered: {bool(full[rows.min():rows.max() + 1].all())}")
    else:
        print("NO row is covered edge to edge")


if __name__ == "__main__":
    main()
