"""Ghost outlines off the aqueduct's plane where the High Parapet shows it (owner, 28 Nov 2026: "EVERY OBJECT INSIDE
THIS WORLD SHOULD BE FILLED STRICTLY").

From the street the town's roofs always covered the band just above the far city's skyline. From the High Parapet the
camera has risen 4 m and that band is in plain view: the city's plane (L2, Panels 1 and 2) still carries the faint white
outlines of objects cut out of it long ago (wire loops over the square tower, the hollow shapes of removed houses, torn
white rims along the deck where the King was matted out, pale matte crumbs inside the upper arches). They read as
scratches on the painting.

What goes: a loose piece (not within 3 px of the plane's solid paint), pale (mean luminance > 0.62), small
(< 3000 px), and either thin (at most 3.5 px from its own edge) or half-transparent. What stays: everything solid, the
blend ramps where the panels meet (large), every pennant and its pole (anything within 30 px of red cloth), dark thin
strokes (poles, branches), and warm cream highlights along a solid edge (a coping's sunlit top: mean R - B > 0.06,
mostly within 7 px of solid paint). Only inside the band the parapet's view shows (BANDS: shipped-plane px). Idempotent: a
second run finds nothing.

    ~/.venvs/ochrebound/bin/python -I tools/art/vista_scraps.py [--check]
Run by living_extras.main() after far_clean (it works on the shipped, padded planes).
"""
from __future__ import annotations

import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ART = Path("/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame")
# plane file -> (x0, x1, y0, y1) in its own pixels (y from the top): the far city's sky band seen from the parapet
BANDS = {
    "L2.png": (1523, 4096, 0, 700),
    "Panel2/L2.png": (0, 2400, 0, 700),
}


def find(a: np.ndarray, x0: int, x1: int, y0: int, y1: int) -> np.ndarray:
    al = a[..., 3].astype(np.float32) / 255
    rgb = a[..., :3].astype(np.float32) / 255
    lum = 0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2]
    solid = cv2.morphologyEx((al > 0.5).astype(np.uint8), cv2.MORPH_OPEN,
                             cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)))
    near = cv2.dilate(solid, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))).astype(bool)
    edge = cv2.dilate(solid, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15))).astype(bool)
    warm = rgb[..., 0] - rgb[..., 2]
    hsv = cv2.cvtColor(np.ascontiguousarray(a[..., :3]), cv2.COLOR_RGB2HSV)
    red = ((hsv[..., 0] <= 14) | (hsv[..., 0] >= 170)) & (hsv[..., 1] > 80) & (hsv[..., 2] > 70) & (al > 0.3)
    near_red = cv2.dilate(red.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (61, 61))).astype(bool)
    band = np.zeros(al.shape, bool); band[y0:y1, x0:x1] = True
    cand = band & (al > 0.02) & ~near & ~near_red
    n, lab, st, _ = cv2.connectedComponentsWithStats(cand.astype(np.uint8), connectivity=8)
    gone = np.zeros(al.shape, bool)
    for i in range(1, n):
        area = st[i, cv2.CC_STAT_AREA]
        if area >= 3000:
            continue
        x, y, w, h = st[i, 0], st[i, 1], st[i, 2], st[i, 3]
        sel = lab[y:y + h, x:x + w] == i
        if lum[y:y + h, x:x + w][sel].mean() <= 0.62:
            continue
        # a sunlit coping or cornice: warm cream paint lying along the solid edge (within 7 px) is the painting's own
        if edge[y:y + h, x:x + w][sel].mean() > 0.5 and warm[y:y + h, x:x + w][sel].mean() > 0.06:
            continue
        thick = cv2.distanceTransform(np.pad(sel.astype(np.uint8), 1), cv2.DIST_L2, 5).max()
        if thick <= 3.5 or al[y:y + h, x:x + w][sel].mean() < 0.9:
            gone[y:y + h, x:x + w] |= sel
    return gone


def apply(check: bool = False) -> int:
    total = 0
    for name, (x0, x1, y0, y1) in BANDS.items():
        p = ART / name
        a = np.asarray(Image.open(p).convert("RGBA")).copy()
        gone = find(a, x0, x1, y0, y1)
        k = int(gone.sum()); total += k
        print(f"vista scraps: {name}: {k} px of loose pale outline {'found' if check else 'cleared'}", flush=True)
        if k and not check:
            a[..., 3][gone] = 0
            Image.fromarray(a).save(p)
    return total


if __name__ == "__main__":
    apply(check="--check" in sys.argv)
