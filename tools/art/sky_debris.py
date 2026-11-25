"""Torn sky on the far planes (owner, 24 Nov 2026: "when walking ahead the background environment is getting torn").
The far range plane (L1) carries a little of its painting's own sky and cloud above the mountains. Its top edge had
eight tiny opaque flecks floating free of the range (they read as white specks drifting in the sky as the planes
slide) and ten small enclosed pockets of transparency inside its painted clouds, through which the sky plane (L0)
showed in another tone (the "cloud bites" at the top of the view around cams 10-13). This removes the flecks and closes
the pockets with the cloud's own surrounding paint (OpenCV Telea inpainting of the colour, alpha made solid).

Only the top of the planes is touched (sky rows), and only small pieces (thresholds scale with the image), so the
range's real openings lower down are never filled.

    python3 tools/art/sky_debris.py live      # the shipped (pad4-resampled) planes + their pad4 originals, hashes kept
living_extras.py calls fix() on the painted-size planes in its own run (after sprite_holes), so a rerun keeps it.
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
KEEP = ROOT / "ArtDirection/work/pad4"
MARKS = ROOT / "ArtDirection/work/living"
SIDE = ART / "pad4.json"
PLANES = ["L0.png", "L1.png", "Panel2/L0.png", "Panel2/L1.png", "Panel3/L0.png", "Panel3/L1.png"]
TOP = 0.25          # fraction of the plane's height that is sky
ISLAND_MAX = 40000  # px at 4096 x 2048 (scaled by area for other sizes)
HOLE_MAX = 40000


def sha(p) -> str:
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


FAR_CITY = ["L2.png", "Panel2/L2.png", "Panel3/L2.png"]   # islands only: its enclosed pockets can be real arch openings


def fix(a: np.ndarray, holes: bool = True) -> tuple[np.ndarray, dict]:
    """In a copy of an RGBA plane: free-floating opaque flecks in the sky rows cleared, small enclosed transparent
    pockets in the sky rows filled with the surrounding paint. Returns (array, counts)."""
    a = a.copy()
    h, w = a.shape[:2]
    k = (w * h) / (4096 * 2048)
    top = int(h * TOP)
    m = (a[..., 3] > 128).astype(np.uint8)
    out = {"islands": 0, "island_px": 0, "holes": 0, "hole_px": 0}
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n > 1:
        big = 1 + int(np.argmax(st[1:, 4]))
        clear = np.zeros((h, w), np.uint8)
        for i in range(1, n):
            x, y, bw, bh, area = st[i]
            if i == big or area > ISLAND_MAX * k or y + bh > top:
                continue
            clear |= (lab == i).astype(np.uint8)
            out["islands"] += 1; out["island_px"] += int(area)
        if out["islands"]:
            r = max(2, int(round(3 * np.sqrt(k))))
            clear = cv2.dilate(clear, np.ones((2 * r + 1, 2 * r + 1), np.uint8)).astype(bool)
            clear &= ~cv2.dilate((lab == big).astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)   # never bite the range
            a[clear, 3] = 0
    if not holes:
        return a, out
    hole = (a[..., 3] <= 128).astype(np.uint8)
    n2, lab2, st2, _ = cv2.connectedComponentsWithStats(hole, connectivity=4)
    fill = np.zeros((h, w), np.uint8)
    for i in range(1, n2):
        x, y, bw, bh, area = st2[i]
        if x == 0 or y == 0 or x + bw >= w or y + bh >= h:          # open to the outside: the real sky, not a pocket
            continue
        if area > HOLE_MAX * k or y + bh > top:
            continue
        fill |= (lab2 == i).astype(np.uint8)
        out["holes"] += 1; out["hole_px"] += int(area)
    if out["holes"]:
        r = max(1, int(round(2 * np.sqrt(k))))
        grow = cv2.dilate(fill, np.ones((2 * r + 1, 2 * r + 1), np.uint8))
        known_bad = grow.astype(bool) & (a[..., 3] < 250)
        rgb = np.ascontiguousarray(a[..., :3])
        rgb = cv2.inpaint(rgb, known_bad.astype(np.uint8), 7, cv2.INPAINT_TELEA)
        a[..., :3] = np.where(known_bad[..., None], rgb, a[..., :3])
        a[grow.astype(bool), 3] = 255
    return a, out


NEAR = ["L4.png", "Panel2/L4.png", "Panel3/L4.png"]
NEAR_TOP = 0.5      # the street planes' sky rows (the street itself is far below)


def near_haze(a: np.ndarray) -> tuple[np.ndarray, dict]:
    """The street plane's sky (found 24 Nov at cam 22: olive, half-transparent smears of a vine the inpainting left
    above Panel 2's roof, hanging in the sky and sliding with the street): partial-alpha paint more than 6 px from any
    solid paint is cleared, and solid crumbs under 60 px with it. Solid painted things (beams, pennants, leaves) stay."""
    a = a.copy()
    h, w = a.shape[:2]
    k = (w * h) / (4096 * 2048)
    top = int(h * NEAR_TOP)
    al = a[..., 3]
    solid = (al >= 230).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(solid, connectivity=8)
    crumbs = np.zeros((h, w), bool)
    g = cv2.cvtColor(np.ascontiguousarray(a[..., :3]), cv2.COLOR_RGB2GRAY).astype(np.float32)
    lap = np.abs(cv2.Laplacian(g, cv2.CV_32F, ksize=3))
    bodies = np.zeros((h, w), np.uint8)
    for i in range(1, n):
        if st[i, 4] >= 4000 * k:
            bodies |= (lab == i).astype(np.uint8)
    rb = max(6, int(round(10 * np.sqrt(k))))
    by_body = cv2.dilate(bodies, np.ones((2 * rb + 1, 2 * rb + 1), np.uint8)).astype(bool)
    for i in range(1, n):
        if st[i, 1] + st[i, 3] > top:
            continue
        area = st[i, 4]
        if area >= 1500 * k or by_body[lab == i].any():           # big, or touching a building/tree: painted, keep
            continue
        if area < 400 * k:                                        # a lone crumb or lump hanging in the sky
            crumbs |= lab == i
        else:                       # a solid but blurred floating lump (inpainting residue); painted things are crisp
            cm = lab == i
            inner = cv2.erode(cm.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
            if inner.sum() > 5 and float(lap[inner].mean()) < 14.0:
                crumbs |= cm
    solid_kept = solid.astype(bool) & ~crumbs
    r = max(3, int(round(6 * np.sqrt(k))))
    near = cv2.dilate(solid_kept.astype(np.uint8), np.ones((2 * r + 1, 2 * r + 1), np.uint8)).astype(bool)
    rows = np.zeros((h, w), bool); rows[:top] = True
    # thin painted lines (ropes, poles, a pennant's staff) are half-transparent too: keep them (alpha top-hat)
    ell = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))
    thin = (al.astype(np.int16) - cv2.morphologyEx(al, cv2.MORPH_OPEN, ell).astype(np.int16)) > 50
    nt, lt, stt, _ = cv2.connectedComponentsWithStats(thin.astype(np.uint8), connectivity=8)
    longest = max(30, int(round(30 * np.sqrt(k))))
    keep_ids = [j for j in range(1, nt) if max(stt[j, 2], stt[j, 3]) >= longest]     # lines, not specks
    thin = np.isin(lt, keep_ids)
    thin = cv2.dilate(thin.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
    gone = rows & (al > 0) & ((~near & (al < 230) & ~thin) | crumbs)
    a[gone, 3] = 0
    return a, {"haze_px": int(gone.sum()), "crumbs": int(crumbs.sum())}


def live():
    side = json.loads(SIDE.read_text()) if SIDE.exists() else None
    for rel in PLANES + NEAR:
        p = ART / rel
        if not p.exists():
            continue
        fx = near_haze if rel in NEAR else fix
        before = sha(p)
        a = np.asarray(Image.open(p).convert("RGBA"))
        b, c = fx(a)
        if any(c.values()):
            Image.fromarray(b, "RGBA").save(p, compress_level=6)
            after = sha(p)
            if side and rel in side.get("files", {}) and side["files"][rel].get("done") == before:
                side["files"][rel]["done"] = after                      # still "ours" for pad4.undo
            mk = MARKS / f"{p.parent.name}_{p.name}.written"
            if mk.exists() and mk.read_text() == before:
                mk.write_text(after)
        kp = KEEP / rel                                                 # the painted-size original pad4.undo restores
        kc = None
        if kp.exists():
            ka = np.asarray(Image.open(kp).convert("RGBA"))
            kb, kc = fx(ka)
            if any(kc.values()):
                Image.fromarray(kb, "RGBA").save(kp, compress_level=6)
                if side and rel in side.get("files", {}):
                    side["files"][rel]["orig"] = sha(kp)
        print(rel, "live", c, "| pad4 original", kc, flush=True)
    if side:
        SIDE.write_text(json.dumps(side, indent=1))


if __name__ == "__main__":
    {"live": live}[sys.argv[1] if len(sys.argv) > 1 else "live"]()
