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

The range's plane too (29 Nov 2026, Stage B audit note from session 8a912b85: "a ragged far bridge piece right of
Orom-Bael"): L1 still carried a fragment of the old aqueduct from the original far painting (a grey deck slab with
blocky, half-cut crumbs and a broken arch, a cream coping line running left of it, dashes running right), floating in
its pale sky wash just above the far aqueduct (L2). The street's roofs always hid it; from the parapet it read as a
broken bridge in the sky. L1_REMNANT holds its regions (shipped L1 px, measured by registering the parapet's L1-only
render to L1.png: SIFT affine, 806 inliers, median 0.37 px); they are filled with the wash around them (hero_frame.pushpull,
a smooth membrane from the edges) plus grain of the wash's own measured strength (seeded noise scaled to the high-pass
spread (MAD) of clean wash 10-30 px around the hole, monochrome; the wash beside it carries the palace and the range, so
there is no clean donor to copy), pulled only from clean opaque wash 7 px clear of the fragment, never Telea
(it smears a large hole into streaks). Only the band above plate row 612 is filled: below row ~594 the far aqueduct
covers L1 from every crane height (its plane drops more than the range's as the camera rises). Idempotent: a region
with no stone left in it (luminance under 0.80 of white) is not touched again.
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


# L1 (shipped px): (polygon, ...) of the old aqueduct fragment; the donor is clean wash of the same rows beside it
L1_REMNANT = {
    "L1.png": {
        "regions": [
            [(2541, 553), (2676, 544), (2676, 557), (2541, 566)],      # the coping line running left of the slab
            [(2668, 529), (2955, 523), (2958, 575), (2668, 575)],      # the slab, its end blocks, the crumbs under it
            [(2951, 522), (3041, 520), (3041, 550), (2951, 552)],      # the dashes running on to the right
            [(2681, 568), (2912, 568), (2912, 612), (2681, 612)],      # the broken arch and spandrels, down to where L2 hides it
            [(2592, 559), (2618, 559), (2618, 576), (2592, 576)],      # two crumbs still touching the range's edge
        ],
        "box": (2500, 490, 3080, 640),
        "hidden_below": 612,                                           # plate row under which L2 covers L1 at every crane height
    },
}


def l1_remnant(check: bool = False) -> int:
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    from hero_frame import pushpull
    total = 0
    for name, spec in L1_REMNANT.items():
        p = ART / name
        a = np.asarray(Image.open(p).convert("RGBA")).copy()
        x0, y0, x1, y1 = spec["box"]
        sub = a[y0:y1, x0:x1]
        hole = np.zeros(sub.shape[:2], np.uint8)
        for poly in spec["regions"]:
            cv2.fillPoly(hole, [np.int32([(x - x0, y - y0) for x, y in poly])], 1)
        rgb = sub[..., :3].astype(np.float32) / 255
        lum = 0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2]
        # and the fragment's loose crumbs around those regions: small (< 300 px) neutral-grey stone islands in the wash,
        # above the row the far aqueduct hides, never near a pennant's red cloth, never the blue range
        hsv = cv2.cvtColor(np.ascontiguousarray(sub[..., :3]), cv2.COLOR_RGB2HSV)
        red = ((hsv[..., 0] <= 14) | (hsv[..., 0] >= 170)) & (hsv[..., 1] > 80)
        near_red = cv2.dilate(red.astype(np.uint8), np.ones((41, 41), np.uint8)).astype(bool)
        crumbs = ((lum < 0.80) & (sub[..., 3] == 255) & ~near_red & (hole == 0)).astype(np.uint8)   # islands once the regions go
        crumbs[spec["hidden_below"] - y0:] = 0
        n, lab, st, _ = cv2.connectedComponentsWithStats(crumbs, connectivity=8)
        for i in range(1, n):
            if st[i, cv2.CC_STAT_AREA] >= 300:
                continue
            sel = lab == i                                              # the old stone is neutral grey; the range behind
            if abs(float((rgb[..., 2] - rgb[..., 0])[sel].mean())) < 0.035 and abs(float((rgb[..., 1] - rgb[..., 0])[sel].mean())) < 0.035:
                hole[sel] = 1                                           # it is blue (B - R ~ 0.14): never touched
        hole = cv2.dilate(hole, np.ones((3, 3), np.uint8)).astype(bool)
        stone = int((hole & (lum < 0.80)).sum())
        print(f"vista scraps: {name}: old aqueduct fragment: {stone} px of stone {'found' if check else 'to fill'}", flush=True)
        total += stone
        if check or stone == 0:
            continue
        alpha = sub[..., 3]
        # the membrane is pulled only from clean, opaque wash at least 7 px from the fragment (its soft fringe, the clouds'
        # cream and the transparent sky beyond the plane's edge must never bleed in)
        keep = ~cv2.dilate(hole.astype(np.uint8), np.ones((15, 15), np.uint8)).astype(bool) & (alpha == 255) & (lum >= 0.80)
        fill = pushpull(sub[..., :3], keep).astype(np.float32)
        # the grain: the wash's own fine texture, measured (robust: MAD) in its luminance 10-30 px around the hole; one
        # monochrome field (the wash's tooth is in its value, not in its hue)
        lum8 = lum * 255
        hp = lum8 - cv2.GaussianBlur(lum8, (0, 0), 4)
        far = cv2.dilate(hole.astype(np.uint8), np.ones((61, 61), np.uint8)).astype(bool)
        near = cv2.dilate(hole.astype(np.uint8), np.ones((21, 21), np.uint8)).astype(bool)
        ring = far & ~near & keep
        sd = float(1.4826 * np.median(np.abs(hp[ring] - np.median(hp[ring])))) if ring.any() else 0.0
        noise = np.random.default_rng(29).normal(0, 1, hole.shape).astype(np.float32)
        noise = cv2.GaussianBlur(noise, (0, 0), 0.7); noise /= max(float(noise.std()), 1e-6)
        out = np.clip(fill + (noise * sd)[..., None] * hole[..., None], 0, 255)
        print(f"vista scraps: {name}: wash grain (luminance high-pass, robust sd) {sd:.2f} levels", flush=True)
        h32 = hole.astype(np.float32)
        soft = np.maximum(h32, cv2.GaussianBlur(h32, (0, 0), 1.2))[..., None]     # the hole fully, a soft edge only outward
        sub[..., :3] = (out * soft + sub[..., :3].astype(np.float32) * (1 - soft) + 0.5).astype(np.uint8)
        sub[..., 3][hole] = 255
        a[y0:y1, x0:x1] = sub
        Image.fromarray(a).save(p)
    return total


def apply(check: bool = False) -> int:
    total = l1_remnant(check)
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
