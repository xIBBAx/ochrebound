"""Scraps floating in the far range's haze (26 Nov 2026, the environment pass).

Below its painted ridge, each panel's range plane (L1) is a flat field of the far air's haze: the city's plane (L2)
covers it almost everywhere. A few small pieces of other paint were left in that field when the paintings were split
(a pier's chunk, roof and wall scraps). Where the walk's parallax slides them into one of the aqueduct's open arches
they float there as loose stones (Panel 1's L1 at canvas 3322, 642, seen in an arch at cam 12.5 m).

A SCRAP is a connected piece of paint that differs from the haze around it, small (under MAX_AREA canvas px) and
ringed by haze (>= RING of the pixels just outside it are haze). It is replaced by the haze's own colour (normalised
convolution of the surrounding haze; the field is flat, so nothing is smeared) when:
  * some camera of the walk sees it (tools/qa/reveal_map.py's seen map, every camera of the walk at 4:3, 16:9 and
    21:9), and
  * only on pixels the opening camera does NOT see (the game's first frame, at every aspect, stays identical).
Runs on the SHIPPED planes (after pad4.apply, before seam_seal: living_extras.main), in their texture space, the same
space reveal_map measures; pad4.json and living's .written marks take the new hashes, so pad4.undo still restores the
painted-size originals on the next run (and this step runs again).

    ~/.venvs/ochrebound/bin/python -I tools/art/far_clean.py [--check]
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
sys.path.insert(0, str(ROOT / "tools/qa"))
MAX_AREA = 6000         # debris only: larger pieces are painted windows (sky, valley) the haze must not flatten
RING = 0.85
DIFF = 0.075
OPEN_CAM = 7.6137                       # the opening camera (refs_m[0])
GRID = 4


def _vis():
    import reveal_map as rm
    depth, geo = rm.load_planes(GRID)
    hm = geo["Hm"] / 2
    halves = [hm * a for a in (4 / 3, 16 / 9, 21 / 9)]
    open_seen = rm.visibility(depth, geo, [OPEN_CAM] * 3, halves)
    # the walk: every 0.25 m of the clamped camera range, each aspect (as reveal_map does)
    cams, wins = [], []
    for h in halves:
        lo, hi = h, geo["WmAll"] - h
        for c in np.arange(lo, hi + 1e-6, 0.25):
            cams.append(float(c)); wins.append(h)
    walk_seen = rm.visibility(depth, geo, cams, wins)
    return open_seen, walk_seen, geo


BUMP_MAX_W = 200        # a box rising out of the haze's top edge: narrower than this...
BUMP_MIN_H = 10         # ...and at least this tall above the edge either side of it
BUMP_STD = 0.025        # ...and blank: luminance std inside it (the block 0.017; the range's painted hills 0.034-0.042)
BUMP_CHROMA = 0.06      # ...and colourless (the block 0.04; hills 0.07-0.15)


def haze_bumps(out, haze, vo, vw, flagzone, pn):
    """Blank boxes standing on the haze field's top edge (AGY sweep 26 Nov, cams 22.5-35: "pale grey-blue rectangular
    box atop the aqueduct"; Panel 1's L1 at tex ~3450-3510 and Panel 2's L1 at its fade-in over the same spot). Where no
    city plane stands in front, a haze-coloured block left above the field's edge by the split reads as an empty slab in
    the sky. A BUMP is a run of columns whose first painted row sits >= BUMP_MIN_H above the edge's level either side
    (median of the columns within 150 px), no wider than BUMP_MAX_W, with steep sides (a box, not a hill's slope), made
    blank (a cream or haze block with no paint in it: BUMP_STD, BUMP_CHROMA). Its texels above that level become clear (the sky behind shows, as it does
    either side), only where the opening camera does not see and some walk camera does. Edits `out` in place."""
    H, W = out.shape[:2]
    a = out[..., 3] > 0.05
    band = np.zeros((H, W), bool); band[int(H * 0.12):int(H * 0.75)] = True
    has = (a & band).any(0)
    top = np.where(has, np.argmax(a & band, 0), -1).astype(np.float32)
    valid = top >= 0
    base = np.full(W, -1.0, np.float32)
    for x in np.nonzero(valid)[0]:
        lo, hi = max(0, x - 150), min(W, x + 151)
        t = top[lo:hi][valid[lo:hi]]
        base[x] = np.median(t)
    up = valid & (base >= 0) & (base - top >= BUMP_MIN_H)
    found = changed = 0
    x = 0
    while x < W:
        if not up[x]:
            x += 1; continue
        x0 = x
        while x < W and up[x]:
            x += 1
        x1 = x                                                          # columns [x0, x1)
        w = x1 - x0
        if w > BUMP_MAX_W or w < 4:
            continue
        h = float(np.median(base[x0:x1] - top[x0:x1]))
        # steep sides: the edge jumps by most of the bump's height within 4 columns at each end
        lj = top[max(0, x0 - 4)] - top[min(W - 1, x0 + 1)] if valid[max(0, x0 - 4)] else h
        rj = top[min(W - 1, x1 + 3)] - top[max(0, x1 - 2)] if valid[min(W - 1, x1 + 3)] else h
        if lj < 0.6 * h or rj < 0.6 * h:
            continue
        sel = np.zeros((H, W), bool)
        for cx in range(x0, x1):
            sel[int(top[cx]):int(base[cx]), cx] = True
        sel &= a
        if not sel.any() or flagzone[sel].any():
            continue
        # whole bumps only: one the opening view shows anywhere stays (a cut along the view's edge would show)
        if (vo[sel] >= 0.02).any():
            continue
        # (alpha > 0.3: Panel 2's copy sits in its fade-in over Panel 1, at ~0.4)
        inner = cv2.erode(sel.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool) & (out[..., 3] > 0.3)
        if inner.sum() < 30:
            continue
        lum = out[..., :3].mean(-1)[inner]; rgbi = out[..., :3][inner]
        if lum.std() > BUMP_STD or (rgbi.max(-1) - rgbi.min(-1)).mean() > BUMP_CHROMA:
            continue
        if vw[sel].max() < 0.05:
            continue                                                    # never on screen
        sel = cv2.dilate(sel.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool) & a   # its soft rim
        for cx in range(max(0, x0 - 1), min(W, x1 + 1)):                # never below the edge's level
            if base[cx] >= 0:
                sel[int(base[cx]):, cx] = False
        sel &= vo < 0.02                                                # (its soft rim too)
        if not sel.any():
            continue
        found += 1; changed += int(sel.sum())
        out[sel, 3] = 0.0
        print(f"far_clean Panel{pn}/L1: haze box cleared at tex x {x0}-{x1}, rows {int(top[x0:x1].min())}-{int(base[x0:x1].max())} ({int(sel.sum())} px)")
    return found, changed


NEEDLE_RISE = 60        # a column whose painted top stands this far above its neighbours' level...
NEEDLE_MAX_W = 120      # ...in a run no wider than this


def sky_needles(out, vo, vw, pn):
    """Sky columns standing up out of the range (AGY T7, 26 Nov: "vertical blue sky needles" over the aqueduct at
    cams 32.5-54.4). far_east.range_twin read clear sky under the twin's clouds as land and copied whole sky columns
    down Panel 2's L1 (tex ~540, ~1690-1790, ~1805). A NEEDLE is a run of columns <= NEEDLE_MAX_W wide whose first
    painted row stands >= NEEDLE_RISE px above the median top of the columns within 150 px; its SKY-coloured texels
    (light, near-neutral or blue: the twin's sky and clouds) above that level are cleared, never below it, only where
    the opening camera does not see (seen by the walk or not). Edits `out` in place."""
    H, W = out.shape[:2]
    a = out[..., 3] > 0.08
    has = a.any(0)
    top = np.where(has, np.argmax(a, 0), H).astype(np.float32)
    base = np.full(W, -1.0, np.float32)
    for x in np.nonzero(has)[0]:
        lo, hi = max(0, x - 150), min(W, x + 151)
        base[x] = np.median(top[lo:hi][has[lo:hi]])
    spike = has & (base >= 0) & (base - top >= NEEDLE_RISE)
    lab8 = cv2.cvtColor((np.clip(out[..., :3], 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    sky = (lab8[..., 0] > 178) & (np.abs(lab8[..., 1] - 128) < 12) & (lab8[..., 2] < 150)   # blue sky and white cloud
    found = changed = 0
    x = 0
    while x < W:
        if not spike[x]:
            x += 1; continue
        x0 = x
        while x < W and spike[x]:
            x += 1
        x1 = x
        if x1 - x0 > NEEDLE_MAX_W:
            continue
        sel = np.zeros((H, W), bool)
        for cx in range(max(0, x0 - 2), min(W, x1 + 2)):
            if base[cx] >= 0:
                sel[:int(base[cx]), cx] = True
        sel &= a & sky
        # (no walk-visibility test: a needle is never meant to be anywhere, and the reveal model undercounts the street's
        # east end, where the stills show the 1738-1797 one plainly)
        if not sel.any() or (vo[sel] >= 0.02).any():
            import os
            if os.environ.get("FAR_CLEAN_DEBUG"):
                print(f"  needle run {x0}-{x1} skipped: sel {int(sel.sum())} opening-seen {int((vo[sel] >= 0.02).sum()) if sel.any() else 0}")
            continue
        found += 1; changed += int(sel.sum())
        out[sel, 3] = 0.0
        # what the sky test left of it (warm cloud flecks): small pieces wholly above the level, detached from the ridge
        bx0, bx1 = max(0, x0 - 2), min(W, x1 + 2)
        lvl = int(np.median(base[bx0:bx1]))
        sub = (out[:lvl, bx0:bx1, 3] > 0.02).astype(np.uint8)
        nn, lb, st, _ = cv2.connectedComponentsWithStats(sub, 8)
        for i in range(1, nn):
            xx, yy, ww, hh, ar = st[i]
            if ar < 400 and yy + hh < lvl - 2:
                m = lb == i
                out[:lvl, bx0:bx1, 3][m] = 0.0
                changed += int(ar)
        print(f"far_clean Panel{pn}/L1: sky needle cleared at tex x {x0}-{x1} (top {int(top[x0:x1].min())}, level {int(np.median(base[x0:x1]))}, {int(sel.sum())} px)")
    return found, changed


HAZE_SLABS = {1: (3440, 3720), 2: (100, 572)}   # texel columns of the flat haze filler with no city in front
HAZE_SLAB_TOP = 545                              # the aqueduct's rail line in these texels (every camera: no vertical parallax)


def haze_slab(out, haze, vo, pn):
    """The flat valley-haze filler east of Panel 1's range and west of Panel 2's land twin (AGY T7 + fresh stills, cams
    45-52: "pale-blue rectangular box" between the Queen and the bell tower). Its top stood ~60 texels above the
    aqueduct's rail, with nothing in front: a blank slab in the sky. The filler's haze texels above the rail line are
    cleared (6 px soft edge), never on what the opening frame sees. Edits `out` in place."""
    if pn not in HAZE_SLABS:
        return 0
    x0, x1 = HAZE_SLABS[pn]
    H = out.shape[0]
    sel = np.zeros(out.shape[:2], bool); sel[:HAZE_SLAB_TOP, x0:x1] = True
    sel &= (out[..., 3] > 0.02) & (vo < 0.02)
    sel &= cv2.dilate(haze.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    if not sel.any():
        return 0
    fade = np.clip((np.arange(H) - (HAZE_SLAB_TOP - 6)) / 6.0, 0, 1)[:, None]
    out[..., 3] = np.where(sel, out[..., 3] * fade, out[..., 3])
    print(f"far_clean Panel{pn}/L1: haze filler above the rail cleared at tex x {x0}-{x1} ({int(sel.sum())} px)")
    return int(sel.sum())


def clean(check=False):
    open_seen, walk_seen, geo = _vis()
    panels = [(1, ART, 0)]
    for pn in (2, 3, 4):
        pj = ART / f"Panel{pn}/panel{pn}.json"
        if pj.exists():
            panels.append((pn, ART / f"Panel{pn}", json.loads(pj.read_text())["origin_px"][0]))
    total = 0
    for pn, d, ox in panels:
        f = d / "L1.png"
        if not f.exists():
            continue
        im = np.asarray(Image.open(f).convert("RGBA")).astype(np.float32) / 255
        H, W = im.shape[:2]
        if im[..., 3].max() == 0:
            continue
        # the haze: the plane's flat field (its most common colour below the ridge), per pixel by distance
        a = im[..., 3] > 0.99
        rgb = im[..., :3]
        lower = np.zeros((H, W), bool); lower[int(H * 0.30):] = True
        samp = rgb[a & lower]
        if samp.size == 0:
            continue
        q = np.round(samp * 32).astype(int); key = q[:, 0] * 1089 + q[:, 1] * 33 + q[:, 2]
        mode = np.bincount(key).argmax(); haze_col = np.array([mode // 1089, (mode // 33) % 33, mode % 33], np.float32) / 32
        # haze = opaque and close to the field's colour after a light blur (the field carries paper grain only)
        sm = cv2.GaussianBlur(rgb, (0, 0), 2.0)
        dist = np.abs(sm - haze_col).max(-1)
        haze = a & (dist < DIFF)
        paint = (im[..., 3] > 0.05) & ~haze
        n, lab, stats, _ = cv2.connectedComponentsWithStats(paint.astype(np.uint8), 8)
        # visibility on this plane's texels: texel (tx, ty) is global px (tx / ps + ox, CANVAS_H - (H - ty) / ps)
        ps = json.loads((ART / "pad4.json").read_text()).get("scale", 1.0)
        gy = 2174 - (H - np.arange(H)) / ps
        gx = np.arange(W) / ps + ox
        ys = np.clip((gy / GRID).astype(int), 0, open_seen["L1"].shape[0] - 1)
        xs = np.clip((gx / GRID).astype(int), 0, open_seen["L1"].shape[1] - 1)
        vo = open_seen["L1"][ys][:, xs]; vw = walk_seen["L1"][ys][:, xs]
        out = im.copy(); changed = 0; pieces = 0
        # the haze's own local colour (normalised convolution of haze pixels only)
        hz = haze.astype(np.float32)
        num = cv2.GaussianBlur(rgb * hz[..., None], (0, 0), 24); den = cv2.GaussianBlur(hz, (0, 0), 24)[..., None]
        local = np.where(den > 1e-3, num / np.maximum(den, 1e-3), haze_col)
        # pennants: saturated red-orange cloth and the 60 px below it (the pole) are never touched
        hsv = cv2.cvtColor((np.clip(rgb, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2HSV)
        cloth = (((hsv[..., 0] <= 14) | (hsv[..., 0] >= 170)) & (hsv[..., 1] > 80) & (hsv[..., 2] > 70) & (im[..., 3] > 0.3))
        flagzone = cv2.dilate(cloth.astype(np.uint8), np.ones((25, 25), np.uint8))
        flagzone = np.maximum(flagzone, cv2.dilate(flagzone, np.ones((121, 1), np.uint8), anchor=(0, 0))).astype(bool)
        # the haze's own grain (paper texture), laid back over a filled piece from haze just beside it
        grain = rgb - cv2.GaussianBlur(rgb, (0, 0), 2.0)
        for i in range(1, n):
            x, y, w, h, area = stats[i]
            if area > MAX_AREA or area < 6:
                continue
            m = lab[y:y + h, x:x + w] == i
            if flagzone[y:y + h, x:x + w][m].any():
                continue
            # whole pieces only: a piece the opening view shows anywhere is the painting's own and stays whole (cutting
            # it along the opening's edge would leave a straight cut through it)
            if (vo[y:y + h, x:x + w][m] >= 0.02).any():
                continue
            # ringed by haze?
            pad = 6
            y0, y1, x0, x1 = max(0, y - pad), min(H, y + h + pad), max(0, x - pad), min(W, x + w + pad)
            mm = np.zeros((y1 - y0, x1 - x0), np.uint8); mm[y - y0:y - y0 + h, x - x0:x - x0 + w] = m
            ring = cv2.dilate(mm, np.ones((9, 9), np.uint8)).astype(bool) & ~mm.astype(bool)
            hr = haze[y0:y1, x0:x1][ring]
            if hr.size == 0 or hr.mean() < RING:
                continue
            seen_w = vw[y:y + h, x:x + w][m]
            if seen_w.max() < 0.05:
                continue                                           # never on screen: leave it
            sel = np.zeros((H, W), bool); sel[y:y + h, x:x + w] = m
            sel = cv2.dilate(sel.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)   # its soft rim too
            sel &= vo < 0.02                                       # the opening frame stays the painting's own
            sel &= ~flagzone
            if not sel.any():
                continue
            # grain from the haze beside the piece (shifted by its width + 12 px, right if that side is haze, else left)
            sy, sx = np.nonzero(sel)
            for dx in (w + 12, -(w + 12), 0):
                tx = np.clip(sx + dx, 0, W - 1)
                if dx == 0 or haze[sy, tx].mean() > 0.9:
                    break
            pieces += 1; changed += int(sel.sum())
            out[sy, sx, :3] = np.clip(local[sy, sx] + (grain[sy, tx] if dx else 0), 0, 1); out[sy, sx, 3] = 1.0
        print(f"far_clean Panel{pn}/L1: {pieces} scraps in the haze replaced by the haze ({changed} px), opening view untouched")
        nb, cb = haze_bumps(out, haze, vo, vw, flagzone, pn)
        changed += cb
        nn, cn = sky_needles(out, vo, vw, pn)
        changed += cn
        changed += haze_slab(out, haze, vo, pn)
        import os
        pv = os.environ.get("FAR_CLEAN_PREVIEW")
        if pv and changed:
            diff = np.abs(out - im).max(-1) > 0.002
            vis = im.copy(); vis[..., 3] = 1
            bg = np.dstack([np.ones((H, W)), np.zeros((H, W)), np.ones((H, W))]).astype(np.float32)
            comp = im[..., :3] * im[..., 3:4] + bg * (1 - im[..., 3:4])
            comp2 = out[..., :3] * out[..., 3:4] + bg * (1 - out[..., 3:4])
            ov = comp.copy(); ov[diff] = ov[diff] * 0.4 + np.array([1, 0.1, 0.1]) * 0.6
            sheet = np.concatenate([ov, comp2], 0)
            Image.fromarray((sheet * 255).astype(np.uint8)).resize((W // 4, H // 2)).save(f"{pv}/far_clean_P{pn}.jpg", quality=88)
            ys_, xs_ = np.nonzero(diff)
            bx0, bx1, by0, by1 = max(0, xs_.min() - 60), min(W, xs_.max() + 60), max(0, ys_.min() - 60), min(H, ys_.max() + 60)
            z = np.concatenate([comp[by0:by1, bx0:bx1], comp2[by0:by1, bx0:bx1]], 1)
            Image.fromarray((z * 255).astype(np.uint8)).save(f"{pv}/far_clean_P{pn}_zoom.jpg", quality=92)
        total += changed
        if not check and changed:
            import hashlib
            sha = lambda q: hashlib.sha256(Path(q).read_bytes()).hexdigest()
            before = sha(f)
            Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(f, compress_level=6)
            side = json.loads((ART / "pad4.json").read_text())
            rel = str(f.relative_to(ART))
            if rel in side.get("files", {}) and side["files"][rel]["done"] == before:
                side["files"][rel]["done"] = sha(f)
                (ART / "pad4.json").write_text(json.dumps(side, indent=1))
            mark = ROOT / "ArtDirection/work/living" / f"{f.parent.name}_{f.name}.written"
            if mark.exists() and mark.read_text() == before:
                mark.write_text(sha(f))
    return total


if __name__ == "__main__":
    clean("--check" in sys.argv)
