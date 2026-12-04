"""The loader's acrobatics, done by the approved runner herself (owner, 3 Dec 2026: "ISHIA's original spinner, that
character should do [the acrobatics] ... this is some stickman looking character which I don't approve").

The runner (tools/art/shadow_spinner.py) is a 12-drawing stride traced from a Flow sprint. Each trick is a Flow clip made
FROM that sprint (its frame 51, upscaled 2x, given as the first frame: ArtDirection/spinner/tricks/LEDGER.md), so the
figure, her ponytail and her terracotta scarf are the same drawing at exactly twice the sprint's resolution. Every clip
frame goes through the runner's own pipeline (soft ink / scarf segmentation with a stricter ink curve so the props' dark
bricks never join her, signed distance fields, a one-pixel anti-aliased re-threshold, iron-gall ink and terracotta only)
on the runner's own geometry, rebuilt step for step (run_geometry, checked against runner.png): the same scale, ground
row, 28 degree lean (the same ankle shear, eased off over the take-off so a planted hand stays on the prop) and centroid
column.

Props: drawn per frame from the same clip (Flow draws them in perspective: a bar frame narrows 30 % as it passes, so no
rigid sprite can follow it), a flat ink wash at 1x, in the world's own coordinates; the camera's pan is measured from them
(the shift that best overlays the prop on the next frame, counting only pixels the figure hides in neither). They come
out of the haze ahead of her (a mask at the clip camera's edges) while she still runs the stride.

Cuts: late, a few drawings before the take-off (earlier only when that close in she is gathering, not running), on the
stride drawing that matches best (body and scarf IoU at the output size; a foot-plant preferred in, a push-off out), with
two morph drawings each way (signed distance fields blended a third and two thirds of the way, or at the nearest weight
that keeps her whole: a straight blend can thin a limb that lies in different places in the two drawings until the foot
comes off; breaks of a few px are joined back by an ankle capsule). Wholeness: the props' own dark parts that are not her
(the cart's wheels) are dropped from her ink, and no layer is ever hidden by opacity: an idle one shows an empty cell or
steps off its window (stacked faint layers drew a ghost runner; an opacity-0 layer can be culled). Time: every drawing lasts
whole 60 Hz refreshes (Gemini Neon High): the stride 50 ms, the clip's run 66.7 ms on twos (its 20-frame stride in the
stride's 0.6 s, so its camera pan is the stones' pace), the trick 33.3 ms on ones, 50 ms of hang time on the three
highest drawings, 66.7 ms on the landing.

Output (tools/web/menu/, content-hashed names: /menu/* is cached for a year): trick_her<n>.<hash>.png (one grid atlas per
trick, <= 2048 px), trick_props.<hash>.png, tricks.<hash>.css (one compositor timeline: the stride, each trick, the props,
the walkway's dashes, the kick flecks and the landing dust; transform and opacity only, so the whole scene keeps moving
while the engine holds the page) and tricks.json (what webgl_site.py hands the page). Cache: ~/.cache/ochrebound_tricks.

Usage: python tools/art/shadow_tricks.py [--clips DIR] [--out DIR] [--sheet OUT.png]
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

import shadow_spinner as ss

ROOT = Path(__file__).resolve().parents[2]
RUN = ROOT / "ArtDirection/spinner/sources/flow_sprint_360p_v1.mp4"
READY = ROOT / "ArtDirection/spinner/sources/chatgpt_ready_crouch_v2.png"
MENU = ROOT / "tools/web/menu"


def run_geometry(frames_n: int = 12, height: int = 112, lean: float = 28.0, pmin: int = 20, pmax: int = 30) -> dict:
    """shadow_spinner.main()'s geometry, recomputed step for step (same defaults as the shipped runner): the stride's
    period and start, the ground row, the lean shear, the centroid column, the output box and scale."""
    frames = ss.read_video(RUN)
    rule = ss.find_rule(frames)
    segs = [ss.segment(f, rule) for f in frames]
    inks = [ss.keep_figure(i) for i, _ in segs]
    scarves = [ss.keep_figure(s, 0.02) for _, s in segs]
    bodies = [(i > 0.5) | (s > 0.5) for i, s in zip(inks, scarves)]
    P, s0, _, _ = ss.find_loop(bodies, pmin, pmax)
    ground = float(rule[1]) if rule else float(max(np.nonzero(b.any(1))[0].max() for b in bodies))
    d_ink = [ss.sdf(inks[s0 + j]) for j in range(P + 1)]
    d_scarf = []
    for j in range(P + 1):
        w = float(ss.smoothstep((j / P - 0.6) / 0.4))
        d_scarf.append((1 - w) * ss.sdf(scarves[s0 + j]) + w * ss.sdf(scarves[s0 + j - P]) if w > 0 else ss.sdf(scarves[s0 + j]))
    N = frames_n
    samp_i, samp_s = [], []
    for k in range(N):
        t = k * P / N; i = int(np.floor(t)); f = t - i
        samp_i.append((1 - f) * d_ink[i] + f * d_ink[i + 1])
        samp_s.append((1 - f) * d_scarf[i] + f * d_scarf[i + 1])
    lean0 = float(np.mean([ss.lean_deg(np.clip(0.5 - d, 0, 1), ground) for d in samp_i]))
    shear = float(np.tan(np.radians(lean)) - np.tan(np.radians(lean0)))
    Ms = np.float32([[1, -shear, shear * ground], [0, 1, 0]])
    tilt = lambda d: cv2.warpAffine(d, Ms, (d.shape[1], d.shape[0]), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=64.0)
    samp_i = [tilt(d) for d in samp_i]; samp_s = [tilt(d) for d in samp_s]
    cxs = [ss.centroid_x(np.clip(0.5 - d, 0, 1)) for d in samp_i]
    cx = float(np.mean(cxs))
    samp_i = [ss.shift(d, cx - c) for d, c in zip(samp_i, cxs)]
    samp_s = [ss.shift(d, cx - c) for d, c in zip(samp_s, cxs)]
    body_area = float(np.mean([(d < 0).sum() for d in samp_i]))
    Hs, Ws = frames[0].shape[:2]
    d_ready_i, d_ready_s, _ = ss.ready_from_still(READY, body_area, ground, cx, (Hs, Ws))
    allc = [d < 0.5 for d in samp_i + samp_s + [d_ready_i, d_ready_s]]
    union = np.logical_or.reduce(allc)
    ys, xs = np.nonzero(union)
    y_top, y_bot = ys.min(), max(int(np.ceil(ground)), ys.max())
    PAD = 3
    scale = (height - 2 * PAD) / float(y_bot + 1 - y_top)
    m = int(np.ceil(PAD / scale)) + 1
    x0, y0, x1, y1 = xs.min() - m, y_top - m, xs.max() + m + 1, y_bot + m + 1
    W = int(round((x1 - x0) * scale)); H = height
    if W % 2:
        W += 1; x1 = x0 + int(round(W / scale))
    sx, sy = (x1 - x0) / W, (y1 - y0) / H
    return {"P": P, "s0": s0, "ground": ground, "shear": shear, "cx": cx, "box": (int(x0), int(y0), int(x1), int(y1)),
            "W": W, "H": H, "sx": sx, "sy": sy, "rule": rule, "src_hw": (Hs, Ws),
            "samp_i": samp_i, "samp_s": samp_s}


# ---------------------------------------------------------------------------------------------------------------------
# the clips
# ---------------------------------------------------------------------------------------------------------------------
CLIP_RULE = (661, 666)          # the clips' ground rule (720p): 2x the sprint's rows 331-332, fixed in every frame
WASH = np.array([80, 48, 14], np.float32)      # the walkway's own ink (the stones, the arches), as a wash
WASH_ALPHA = 0.46
WATERMARK = (1132, 566, 1194, 632)             # Flow's four-point sparkle (fixed on screen): never trusted as obstacle


def clip_rule(frames) -> tuple[int, int]:
    """The ground rule from the opening frames (before any obstacle reaches the frame edges)."""
    try:
        r = ss.find_rule(frames[:10])
    except SystemExit:
        r = None
    return r if r else CLIP_RULE


def segment_clip(rgb: np.ndarray, rule: tuple[int, int]) -> tuple[np.ndarray, np.ndarray]:
    """The runner's segmentation with a stricter ink curve: the obstacles' darkest bricks (L ~128) must never become ink.
    0.5 at L = 100: against white the anti-aliased edge moves inwards by a fraction of a 720p pixel (1/10 of an output
    pixel), against a grey wall it lands where the true half-coverage is."""
    L = rgb.mean(-1)
    red = rgb[..., 0] - np.maximum(rgb[..., 1], rgb[..., 2])
    scarf = np.clip((red - 22.0) / 38.0, 0, 1) * (L < 235)
    ink = np.clip((150.0 - L) / 100.0, 0, 1) * (1 - scarf)
    y0, y1 = rule
    band = ink[y0:y1 + 1]
    band[L[y0:y1 + 1] > 60] = 0
    return keep_body(ink), ss.keep_figure(scarf, 0.02)


def keep_body(cov: np.ndarray) -> np.ndarray:
    """Her body is one island: islands under 3 % of it that do not touch it are props' dark parts (the cart's wheels),
    not her (shadow_spinner.keep_figure keeps anything over 0.4 %, right for a clip with nothing else in it)."""
    m = (cov > 0.5).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n <= 2:
        return cov
    areas = stats[1:, cv2.CC_STAT_AREA]; big = 1 + int(np.argmax(areas))
    near = cv2.dilate((lab == big).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    keep = np.zeros(n, bool); keep[big] = True
    for i in range(1, n):
        if i != big and (areas[i - 1] >= 0.03 * areas.max() or (near & (lab == i)).any()):
            keep[i] = True
    grown = cv2.dilate(keep[lab].astype(np.uint8), np.ones((3, 3), np.uint8))
    return cov * grown


def her_pieces(ink: np.ndarray) -> np.ndarray:
    """Her big pieces (islands of at least 6 % of her ink: the scarf can split her in two or three)."""
    n, lab, stt, _ = cv2.connectedComponentsWithStats((ink > 0.5).astype(np.uint8), connectivity=8)
    if n <= 1:
        return np.zeros(ink.shape, bool)
    areas = stt[1:, cv2.CC_STAT_AREA]
    return np.isin(lab, 1 + np.nonzero(areas >= 0.06 * areas.sum())[0])


def drop_prop_ink(rgb: np.ndarray, ink: np.ndarray, rule: tuple[int, int], far_px: float = 60.0,
                  beside: np.ndarray | None = None) -> np.ndarray:
    """A prop's own dark parts that keep_body could not tell from her (the cart's black wheels: islands that pass its 3 %
    test whenever the scarf cuts her silhouette in two): islands near the ground (their top within 80 px of the rule),
    under 6 % of her ink, mostly bordering the prop's grey, AND a ring, a round disc standing on the ground (a wheel under
    its grey caster) or a speck under 60 px. Her own foot can be cut off by a post drawn across her leg and border the grey
    too: it is long, not round, so it stays."""
    m = (ink > 0.5).astype(np.uint8)
    n, lab, stt, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n <= 2:
        return ink
    areas = stt[1:, cv2.CC_STAT_AREA]; total = areas.sum(); big = 1 + int(np.argmax(areas))
    L = rgb.mean(-1); sat = rgb.max(-1) - rgb.min(-1)
    near = cv2.dilate(((L < 240) & (L > 90) & (sat < 48)).astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    her = np.isin(lab, 1 + np.nonzero(areas >= 0.06 * total)[0]).astype(np.uint8)   # her big pieces (the scarf splits her)
    gap = cv2.distanceTransform(1 - her, cv2.DIST_L2, 5)               # clip px from the nearest of them
    drop = np.zeros(n, bool); far = np.zeros(n, bool)
    for k in range(1, n):
        a = int(areas[k - 1])
        if k == big or a >= 0.06 * total or stt[k, cv2.CC_STAT_TOP] <= rule[0] - 80:
            continue
        isl = (lab == k)
        frac = float((near & isl).sum()) / a
        if frac <= 0.3:
            continue
        # far from all of her: never a part of her (a foot cut off by a post lies a post's width away, 10-20 px; the
        # cart's wheels 250-520 px, one cut by the frame's edge, one at fill 0.498, both missed by the disc test below
        # and cut by the floor into an arc on the ground: the dive roll's drawings 37 and 39 in build 8). The distance is
        # a share of her own height (far_px), and a piece that touches her body one frame before or after (beside) is
        # kept: a limb can be cut off for a frame, a wheel never sits where she was (Gemini Neon High, 3 Dec 2026)
        if gap[isl].min() >= far_px and not (beside is not None and (beside & isl).any()):
            drop[k] = far[k] = True
            continue
        x, y, w, h = stt[k, cv2.CC_STAT_LEFT], stt[k, cv2.CC_STAT_TOP], stt[k, cv2.CC_STAT_WIDTH], stt[k, cv2.CC_STAT_HEIGHT]
        sub = isl[y:y + h, x:x + w].astype(np.uint8)
        filled = sub.copy()
        cnts, _ = cv2.findContours(sub, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
        cv2.drawContours(filled, cnts, -1, 1, thickness=cv2.FILLED)
        ring = filled.sum() > 1.1 * sub.sum()
        # a wheel on the ground: round-ish, small, almost all of it beside the prop's grey (its caster bracket lies over
        # it); her feet cut off by a post are bigger and only half beside the grey (measured: 0.55 vs 0.74+)
        disc = (0.8 <= w / max(1, h) <= 1.25 and a / float(w * h) > 0.5 and y + h >= rule[0] - 6
                and frac > 0.65 and a < 1800)                          # clip px: the cart's wheels 1128-1467, her feet 2097
        if ring or disc or a < 60:
            drop[k] = True
    if not drop.any():
        return ink
    gone = cv2.dilate(drop[lab].astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    gone |= cv2.dilate(far[lab].astype(np.uint8), np.ones((5, 5), np.uint8)) > 0    # with its anti-aliased rim (2 px)
    return ink * ~gone


def obstacle_mask(rgb: np.ndarray, ink: np.ndarray, scarf: np.ndarray, rule: tuple[int, int]) -> tuple[np.ndarray, np.ndarray]:
    """(grey prop pixels, pixels that can be trusted): neutral mid-greys that are not the figure; the figure (dilated over
    its anti-aliased rim), the ground rule and the watermark corner are untrusted."""
    L = rgb.mean(-1)
    sat = rgb.max(-1) - rgb.min(-1)
    fig = cv2.dilate(((ink > 0.12) | (scarf > 0.12)).astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    dark_prop = (L < 110) & (ink <= 0.5) & (scarf < 0.12)      # a prop's own dark parts (the cart's wheels) once dropped from her ink
    grey = ((L < 240) & (sat < 48) & ~fig) | (dark_prop & ~cv2.dilate((ink > 0.5).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool))
    grey[rule[0] - 4:] = False                                  # the rule's soft upper rows are not a prop
    grey = cv2.morphologyEx(grey.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 0
    trust = ~fig
    trust[rule[0] - 4:] = False
    x0, y0, x1, y1 = WATERMARK
    trust[y0:y1, x0:x1] = False
    grey &= trust
    return grey, trust


def pan_steps(greys: list[np.ndarray], trusts: list[np.ndarray]) -> tuple[np.ndarray, np.ndarray]:
    """The camera's pan per frame (clip px, negative = the world moves left), from the prop itself: the shift that best
    overlays its mask on the next frame's, counting only pixels the figure hides in neither frame (the props are drawn in
    perspective, so they are not rigid over the whole clip, but they are from one frame to the next). Robustly smoothed (a median over 9 steps, then a mean
    over 5); where the prop is out of view, the nearest smoothed step. Returns (steps[n-1], measured[n-1])."""
    n = len(greys)
    raw = np.full(n - 1, np.nan)
    for i in range(n - 1):
        a, b = greys[i], greys[i + 1]
        if a.sum() < 600 or b.sum() < 600:
            continue
        rows = np.nonzero((a | b).any(1))[0]
        r0, r1 = rows.min(), rows.max() + 1
        A, B = a[r0:r1].astype(np.float32), b[r0:r1].astype(np.float32)
        TA, TB = trusts[i][r0:r1].astype(np.float32), trusts[i + 1][r0:r1].astype(np.float32)
        Wd = A.shape[1]
        best, bdx, scores = -1.0, None, {}
        for dx in range(-60, 16):                              # frame i's x lands at x + dx in frame i + 1
            if dx >= 0:
                sa, sb = slice(0, Wd - dx), slice(dx, Wd)
            else:
                sa, sb = slice(-dx, Wd), slice(0, Wd + dx)
            v = TA[:, sa] * TB[:, sb]                          # trusted in both: the figure hides neither
            ga, gb = A[:, sa] * v, B[:, sb] * v
            na, nb = float(ga.sum()), float(gb.sum())
            if na < 300 or nb < 300:
                continue
            sc = float((ga * gb).sum()) / np.sqrt(na * nb)
            scores[dx] = sc
            if sc > best:
                best, bdx = sc, dx
        if bdx is None or best < 0.6:
            continue
        off = 0.0
        l, r = scores.get(bdx - 1), scores.get(bdx + 1)
        if l is not None and r is not None and (l - 2 * best + r) < 0:
            off = float(np.clip(0.5 * (l - r) / (l - 2 * best + r), -0.5, 0.5))
        raw[i] = bdx + off
    if np.isfinite(raw).sum() < 3:
        raise SystemExit("the camera's pan could not be measured from the prop")
    med = np.array([np.nanmedian(raw[max(0, i - 4):i + 5]) if np.isfinite(raw[max(0, i - 4):i + 5]).any() else np.nan for i in range(n - 1)])
    gi = np.nonzero(np.isfinite(med))[0]
    med = np.interp(np.arange(n - 1), gi, med[gi])
    med = np.convolve(np.pad(med, 2, mode="edge"), np.ones(5) / 5, mode="valid")
    return med, raw


def prop_cover(grey: np.ndarray, trust: np.ndarray) -> np.ndarray:
    """The prop in one frame: its grey pixels, and the rim the figure's dilation took from it closed again (the figure is
    drawn over the prop, so only a thin rim round her could ever show)."""
    rim = ~trust
    rim[CLIP_RULE[0] - 4:] = False
    near = cv2.dilate(grey.astype(np.uint8), np.ones((13, 13), np.uint8)) > 0
    closed = cv2.morphologyEx(grey.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((13, 13), np.uint8)) > 0
    out = grey | (rim & near & closed)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(out.astype(np.uint8), connectivity=8)
    keep = [i for i in range(1, n) if stats[i, cv2.CC_STAT_AREA] >= 120]
    return np.isin(lab, keep)


# ---------------------------------------------------------------------------------------------------------------------
# one trick: her drawings, the prop's drawings, the cuts
# ---------------------------------------------------------------------------------------------------------------------
PADR = 64                                       # room round the sprint's 640x360 frame (a flip leaves it at the top)
CLIP_SCALE = 0.5                                # clip px -> sprint px (the clips are the sprint at exactly 2x)


def to_run_sdf(cov: np.ndarray, sigma: float = 2.0) -> np.ndarray:
    """A clip-resolution coverage as a signed distance field in sprint pixels on the padded sprint canvas."""
    d = ss.sdf(cov, sigma=sigma)                                        # clip px
    small = cv2.resize(d, (int(d.shape[1] * CLIP_SCALE), int(d.shape[0] * CLIP_SCALE)), interpolation=cv2.INTER_AREA) * CLIP_SCALE
    out = np.full((small.shape[0] + 2 * PADR, small.shape[1] + 2 * PADR), 64.0, np.float32)
    out[PADR:PADR + small.shape[0], PADR:PADR + small.shape[1]] = small
    return out


def warp(d: np.ndarray, shear: float, ground: float, dx: float) -> np.ndarray:
    """The runner's ankle shear (weight already in `shear`) about the ground row, then a horizontal shift (sprint px, on
    the padded canvas)."""
    g = ground + PADR
    M = np.float32([[1, -shear, shear * g + dx], [0, 1, 0]])
    return cv2.warpAffine(d, M, (d.shape[1], d.shape[0]), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=64.0)


def cell_render(d: np.ndarray, g: dict, ox: int, oy: int, wc: int, hc: int) -> np.ndarray:
    """Coverage of a padded-canvas SDF in an output cell placed (ox, oy) output px from the runner's frame, on the
    runner's own pixel grid (ox even, oy a multiple of 28: whole sprint pixels)."""
    x0, y0, _, _ = g["box"]
    bx0 = x0 + ox * g["sx"] + PADR; by0 = y0 + oy * g["sy"] + PADR
    box = (int(round(bx0)), int(round(by0)), int(round(bx0 + wc * g["sx"])), int(round(by0 + hc * g["sy"])))
    if box[0] < 0 or box[1] < 0 or box[2] > d.shape[1] or box[3] > d.shape[0]:
        raise SystemExit(f"cell {box} leaves the padded canvas {d.shape[::-1]}: raise PADR")   # (a negative slice would wrap)
    return ss.render(d, 1.0 / ((g["sx"] + g["sy"]) / 2), box, (wc, hc))


def strip_tiles() -> tuple[list[np.ndarray], dict]:
    strip = np.asarray(Image.open(MENU / "runner.png").convert("RGBA"))
    info = json.loads((MENU / "runner.json").read_text())
    W = info["frame_w"]
    return [strip[:, W * i:W * (i + 1)] for i in range(info["frames"])], info


def sil_score(a: np.ndarray, b: np.ndarray) -> float:
    """Likeness of two RGBA drawings: the body's IoU (dark) weighted over the scarf's (terracotta)."""
    ia, ib = (a[..., 3] > 127) & (a[..., 0] < 80), (b[..., 3] > 127) & (b[..., 0] < 80)
    sa, sb = (a[..., 3] > 127) & (a[..., 0] >= 80), (b[..., 3] > 127) & (b[..., 0] >= 80)
    return 0.7 * ss.iou(ia, ib) + 0.3 * ss.iou(sa, sb)


def process_clip(path: Path, g: dict, tiles: list[np.ndarray], info: dict, log=print) -> dict:
    fr = ss.read_video(path)
    rule = clip_rule(fr)
    n = len(fr)
    segs = [segment_clip(f, rule) for f in fr]
    # the cart's wheels are the cart's: islands far from her (18 % of her height, her running height being the 90th
    # percentile of her box over the clip) that do not touch her body in the frame before or after
    pieces = [her_pieces(i) for i, _ in segs]
    hts = [int(np.ptp(np.nonzero(p_.any(1))[0])) for p_ in pieces if p_.any()]
    far_px = FAR_SHARE * float(np.percentile(hts, 90))
    k9 = np.ones((9, 9), np.uint8)
    beside = [cv2.dilate((pieces[max(0, j - 1)] | pieces[min(n - 1, j + 1)]).astype(np.uint8), k9) > 0 for j in range(n)]
    segs = [(drop_prop_ink(f, i, rule, far_px, beside[j]), s_) for j, (f, (i, s_)) in enumerate(zip(fr, segs))]
    log(f"  {path.name}: her height {np.percentile(hts, 90):.0f} clip px, far islands from {far_px:.0f} px")
    obs = [obstacle_mask(f, i, s, rule) for f, (i, s) in zip(fr, segs)]
    greys, trusts = [o[0] for o in obs], [o[1] for o in obs]
    pans, raw = pan_steps(greys, trusts)
    X = np.concatenate([[0.0], np.cumsum(pans)])                        # the world's place in the camera (clip px)
    props = [prop_cover(gr, tr) for gr, tr in zip(greys, trusts)]
    area = np.array([p.sum() for p in props])
    vis = np.nonzero(area > 300)[0]
    if not len(vis):
        raise SystemExit(f"{path.name}: no prop")
    p0, p1 = int(vis.min()), int(vis.max())
    # her: feet, top, contact with the prop
    ground = rule[0]
    feet, top, contact = np.zeros(n), np.zeros(n), np.zeros(n, bool)
    for i, (ink, sc) in enumerate(segs):
        m = ink > 0.5
        ys = np.nonzero(m.any(1))[0]
        feet[i], top[i] = ys.max(), ys.min()
        near = cv2.dilate(m.astype(np.uint8), np.ones((15, 15), np.uint8)) > 0
        contact[i] = bool((near & props[i]).sum() > 25)
    height = feet - top
    run_h = float(np.median(height[:8]))
    lift = ground - feet
    # in the air (a running stride's flight lifts her feet up to ~38 px), low (a slide, a roll, a crouch), or on the prop
    core = (lift > 60) | (height < 0.74 * run_h) | (contact & (lift > 45))
    core = cv2.dilate(core.astype(np.uint8)[None, :], np.ones((1, 5), np.uint8))[0].astype(bool)
    core[:max(0, p0 - 10)] = False; core[min(n, p1 + 10):] = False
    cf = np.nonzero(core)[0]
    c0, c1 = int(cf.min()), int(cf.max())
    # the shear weight: the runner's lean on the run, eased off over the take-off and back after the landing
    def wgt(f):
        if f <= c0 - 7 or f >= c1 + 7:
            return 1.0
        if c0 - 1 <= f <= c1 + 1:
            return 0.0
        return float(ss.smoothstep((c0 - 1 - f) / 6.0)) if f < c0 else float(ss.smoothstep((f - c1 - 1) / 6.0))
    # her SDFs (sprint px, padded)
    cache_i, cache_s = {}, {}
    def di_(f):
        if f not in cache_i:
            cache_i[f] = to_run_sdf(segs[f][0])
        return cache_i[f]
    def ds_(f):
        if f not in cache_s:
            cache_s[f] = to_run_sdf(segs[f][1])
        return cache_s[f]
    def cx_of(f):                                                      # her body centroid (sprint px) at the frame's weight
        m = segs[f][0]
        small = cv2.resize(m, (m.shape[1] // 2, m.shape[0] // 2), interpolation=cv2.INTER_AREA)
        ys, xs = np.mgrid[0:small.shape[0], 0:small.shape[1]]
        sh = g["shear"] * wgt(f)
        xw = xs + sh * (g["ground"] - ys)
        return float((small * xw).sum() / max(1e-6, small.sum()))
    cxs = np.array([cx_of(f) for f in range(n)])
    W, H = g["W"], g["H"]

    def at_run(f):                                                     # frame f drawn exactly as a stride drawing
        sh = g["shear"] * wgt(f); dx = g["cx"] - cxs[f]
        ci = cell_render(warp(di_(f), sh, g["ground"], dx), g, 0, 0, W, H)
        cs = cell_render(warp(ds_(f), sh, g["ground"], dx), g, 0, 0, W, H)
        return ss.compose(ci, cs)

    # cut in on a foot-plant drawing, out on a push-off (Gemini Neon High): a small preference, the likeness decides
    planted = [j for j in range(info["frames"]) if info["ground_touch"][j]]
    def best_cut(lo, hi, prefer, parity_from=None, late=None, early=None):
        best = (-1, None, None, -1)
        for f in range(max(1, lo), min(n - 2, hi) + 1):
            if parity_from is not None and (f - parity_from) % 2:
                continue
            t = at_run(f)
            for j in range(info["frames"]):
                s = sil_score(t, tiles[j])
                v = s + (0.02 if j in prefer else 0.0) - (0.0015 * max(0, f - late) if late is not None else 0.0) \
                    - (0.002 * max(0, early - f) if early is not None else 0.0)
                if v > best[3]:
                    best = (s, f, j, v)
        return best[:3]
    # the cut in comes late (a few drawings before the take-off): the approved stride carries the run, the clip only the trick
    sa, a, ja = best_cut(c0 - 15, c0 - 7, planted)
    if sa < 0.62:                                                      # a gather, not a run, so close to the take-off: earlier
        sa, a, ja = best_cut(max(1, c0 - 40), c0 - 7, planted, early=c0 - 15)
    if a is None:
        raise SystemExit(f"{path.name}: no entry cut before the prop (p0 {p0}, core {c0})")
    b_lo = max(p1, c1 + 7)
    sb, b, jb = best_cut(b_lo, b_lo + 30, info["toe_off"], parity_from=c1 + 1, late=b_lo + 8)   # longer runs out cost a little
    if b is None:
        raise SystemExit(f"{path.name}: no exit cut after the prop (p1 {p1}, core {c1})")
    # landing: the first frame after the core's last airborne frame where a foot is back on the ground
    air = np.nonzero(lift > 60)[0]
    land = None
    if len(air):
        for f in range(int(air.max()) + 1, min(n, c1 + 12)):
            if lift[f] < 6:
                land = f; break
    land_x = None
    if land is not None:
        m = segs[land][0] > 0.5
        ys, xs = np.nonzero(m[ground - 10:ground])
        if len(xs):
            land_x = float(xs.mean())
    # the drawings: twos on the run, ones through the core
    lead = list(range(a, c0 - 1, 2))
    cs_ = lead[-1] + 2 if lead else a
    core_f = list(range(cs_, c1 + 2))
    tail = list(range(core_f[-1] + 2, b + 1, 2))
    frames = lead + core_f + tail
    if frames[-1] != b:
        raise SystemExit(f"{path.name}: the exit cut {b} is not on the tail's twos")
    kinds = ["two"] * len(lead) + ["one"] * len(core_f) + ["two"] * len(tail)
    for lo, hi, step in SPEED.get(path.stem, []):                    # every step-th clip frame of [lo, hi), each one CORE_DT
        pre = [(f, k) for f, k in zip(frames, kinds) if f < lo]; post = [(f, k) for f, k in zip(frames, kinds) if f >= hi]
        seg = [(f, "one") for f in range(lo, hi, step)]
        frames = [f for f, _ in pre + seg + post]; kinds = [k for _, k in pre + seg + post]
    # each drawing's time: twos 2 frames, ones 1, the three highest airborne drawings hang, the landing drawing weighs
    airf = [f for f, k in zip(frames, kinds) if k == "one" and lift[f] > 60]
    apex = set(sorted(airf, key=lambda f: -lift[f])[:3]) if airf else set()
    durs = []
    for i, (f, k) in enumerate(zip(frames, kinds)):
        if k == "two":
            d = (frames[i + 1] - f) * LEAD_DT if i + 1 < len(frames) and kinds[i + 1] == "one" else 2 * LEAD_DT
        else:
            d = APEX_DT if f in apex else CORE_DT
        durs.append(d)
    if land is not None and land in frames:
        durs[frames.index(land)] = LAND_DT
    # placement: the centroid slides linearly from the cut-in column to the cut-out one (both the runner's)
    def dxf(f):
        lin = cxs[a] + (cxs[b] - cxs[a]) * (f - a) / max(1, b - a)
        return g["cx"] - lin
    # contact frames hold the prop to her drawing (no glide while a hand or foot is on it)
    hold = [bool(contact[f]) for f in frames]
    log(f"  {path.name}: prop {p0}-{p1}, core {c0}-{c1}, cut in {a} (stride {ja}, {sa:.3f}), cut out {b} (stride {jb}, {sb:.3f}), "
        f"{len(frames)} drawings ({len(core_f)} on ones), pan {np.median(pans):.1f} px/frame, landing {land}")
    # the prop's drawings before the cut (it comes into view while she still runs the stride), on the same twos
    pre = [f for f in range(a - 2, -1, -2) if f >= p0 - 4][::-1]
    return {"name": path.stem, "n": n, "rule": rule, "frames": frames, "kinds": kinds, "durs": durs, "hold": hold, "a": a, "b": b, "pre": pre,
            "ja": ja, "jb": jb, "score_in": sa, "score_out": sb, "p0": p0, "p1": p1, "c0": c0, "c1": c1,
            "X": X, "pans": pans, "props": props, "di": di_, "ds": ds_, "wgt": wgt, "dxf": dxf, "land": land, "land_x": land_x,
            "segs": segs, "cxs": cxs}


# ---------------------------------------------------------------------------------------------------------------------
# the scene: atlases, one timeline, the CSS
# ---------------------------------------------------------------------------------------------------------------------
ORDER = ["t1_speed_vault", "t2_slide", "t3_kong_vault", "t5_underbar", "t4_front_flip", "t6_dive_roll", "t7_twist_flip"]
# a clip's dead moments played faster (frame from, frame to, keep every n-th; each kept frame one CORE_DT): the slide's
# Flow take stands her up with a limp scarf for a third of a second before she runs again: it springs up instead
SPEED = {"t2_slide": [(60, 75, 3)]}
# Every drawing lasts a whole number of 60 Hz refreshes (Gemini Neon High, 3 Dec 2026: "multiples of 16.67 ms only"):
STRIP_DT = 0.050          # a stride drawing (3 refreshes; the 0.60 s stride)
LEAD_DT = 1 / 30          # a clip frame: the run on twos is 66.7 ms a drawing (4 refreshes), the trick on ones 33.3 ms (2)
APEX_DT = 0.050           # hang time: the trick's three highest airborne drawings (3 refreshes)
LAND_DT = 1 / 15          # the landing drawing's weight (4 refreshes)
CORE_DT = LEAD_DT
RUN0, RUN_GAP, RUN_END = 30, 32, 24   # stride drawings before the first trick, between tricks, before the loop restarts
STONES_PX_S = 80.0        # the walkway's pace on the plain run (the page's stones)
ATLAS_MAX = 2048
GUTTER = 4                # output px between cells (2 css px)


def fmt(v: float) -> str:
    s = f"{v:.3f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def pct(t: float, L: float) -> str:
    return f"{100.0 * t / L:.4f}%"


CACHE_V = "11"            # bump when the tracing or drawing code changes (the cache holds each clip's finished drawings)
BIG = (-88, -28, 304, 168)   # the measuring cell (output px from the runner's frame: x, y, w, h): inside the padded canvas


FAR_SHARE = 0.18          # a far island (a prop's, not hers): this share of her height from all her big pieces
MAX_GAP = 6.0             # output px: the widest break a morph may leave at an ankle and have joined back


def reattach(ink: np.ndarray, scarf: np.ndarray) -> tuple[np.ndarray, int]:
    """A morph (a straight blend of two drawings' distance fields) thins a limb that lies in different places in the two,
    and at the ankle it can fall under the half-coverage line: the foot comes off (build 8: the entry and hand-back morphs
    of six tricks, 33-50 ms each). Each piece of her ink cut off from the figure (ink and scarf together) by at most
    MAX_GAP output px is joined back by a capsule as thick as the thinner of its two ends. Morphs only: in a clip frame a
    gap is a post drawn across her leg, and the prop behind her shows through it."""
    alpha = ink + scarf * (1 - ink)
    lab_n, lab, stt, _ = cv2.connectedComponentsWithStats((alpha > 0.5).astype(np.uint8), connectivity=8)
    if lab_n <= 2:
        return ink, 0
    big = 1 + int(np.argmax(stt[1:, cv2.CC_STAT_AREA]))
    main = (lab == big).astype(np.uint8)
    out = ink.copy(); joined = 0; S = 4
    for k in np.argsort(-stt[1:, cv2.CC_STAT_AREA]) + 1:
        if k == big:
            continue
        isl = (lab == k) & (ink > 0.5)
        if not isl.any():
            continue                                                   # a loose bit of scarf, not her
        dmain = cv2.distanceTransform(1 - main, cv2.DIST_L2, 5)
        ys, xs = np.nonzero(isl)
        j = int(np.argmin(dmain[ys, xs]))
        if dmain[ys[j], xs[j]] > MAX_GAP:
            continue
        p1 = np.array([xs[j], ys[j]], np.float32)
        my, mx = np.nonzero(main)
        q = int(np.argmin((mx - p1[0]) ** 2 + (my - p1[1]) ** 2)); p2 = np.array([mx[q], my[q]], np.float32)
        r_i = cv2.distanceTransform(isl.astype(np.uint8), cv2.DIST_L2, 5)
        r_m = cv2.distanceTransform(main, cv2.DIST_L2, 5)
        win = lambda d, p: float(d[max(0, int(p[1]) - 3):int(p[1]) + 4, max(0, int(p[0]) - 3):int(p[0]) + 4].max())
        r = float(np.clip(min(win(r_i, p1), win(r_m, p2)), 1.0, 3.0))
        big_c = np.zeros((ink.shape[0] * S, ink.shape[1] * S), np.uint8)
        a_ = tuple(int(round((v + 0.5) * S)) for v in p1); b_ = tuple(int(round((v + 0.5) * S)) for v in p2)
        cv2.line(big_c, a_, b_, 255, thickness=max(1, int(round(2 * r * S))), lineType=cv2.LINE_8)
        cv2.circle(big_c, a_, int(round(r * S)), 255, -1); cv2.circle(big_c, b_, int(round(r * S)), 255, -1)
        cap = cv2.resize(big_c.astype(np.float32) / 255.0, (ink.shape[1], ink.shape[0]), interpolation=cv2.INTER_AREA)
        out = np.maximum(out, cap)
        main = (main | (lab == k) | (cap > 0.5)).astype(np.uint8)
        joined += 1
    return out, joined


def pieces_left(ink: np.ndarray, scarf: np.ndarray) -> int:
    """Pieces of her ink still cut off from the figure (ink and scarf together), specks of 1 px aside, counted twice: at
    0.5 coverage (a foot that hangs on by a faint ankle is cut off) and at 0.2 (a faint remnant of one drawing's foot,
    build 9: the slide's first entry morph, 2x4 px at 0.44, 13 px from her, is a loose smudge too)."""
    alpha = ink + scarf * (1 - ink)
    left = 0
    for th in (0.5, 0.2):
        n, lab, stt, _ = cv2.connectedComponentsWithStats((alpha > th).astype(np.uint8), connectivity=8)
        if n <= 2:
            continue
        big = 1 + int(np.argmax(stt[1:, cv2.CC_STAT_AREA]))
        left += sum(1 for k in range(1, n) if k != big and stt[k, cv2.CC_STAT_AREA] >= 2 and ((lab == k) & (ink > th)).any())
    return left


def morph_whole(a_i, a_s, b_i, b_s, w: float, lo: float, hi: float, render) -> tuple[np.ndarray, float, int]:
    """The morph (1 - w) * a + w * b nearest the weight w within [lo, hi] that leaves her in one piece: breaks of at most
    MAX_GAP output px joined back (reattach), wider ones (a whole shin lost in the blend, up to 14 px in build 8) never
    drawn in; the search steps away from w by 0.02 and ends on a real drawing (0 or 1) at worst."""
    ws = sorted({round(min(hi, max(lo, w + d)), 4) for d in np.arange(-1.0, 1.0001, 0.02)}, key=lambda x: (abs(x - w), x))
    for w_ in ws:
        ci_c, cs_c = render((1 - w_) * a_i + w_ * b_i), render((1 - w_) * a_s + w_ * b_s)
        ci_j, nj = reattach(ci_c, cs_c)
        if pieces_left(ci_j, cs_c) == 0:
            return ss.compose(ci_j, cs_c), w_, nj
    raise SystemExit("no whole morph between two drawings: one of them is broken")


def trick_drawings(path: Path, g: dict, tiles, info, log, cache_dir: Path) -> dict:
    """One clip's drawings, finished: her RGBA in the measuring cell, the prop's coverage in the world's own coordinates,
    and the numbers the timeline needs. Cached per clip (its size, mtime and CACHE_V)."""
    st_ = path.stat()
    cf = cache_dir / f"{path.stem}.{st_.st_size}-{int(st_.st_mtime)}-{CACHE_V}.npz"
    if cf.exists():
        z = np.load(cf, allow_pickle=False)
        meta = json.loads(str(z["meta"]))
        meta["cells"] = list(z["cells"]); meta["props"] = [z[f"p{i}"] for i in range(meta["nprops"])]
        log(f"  {path.name}: cached ({len(meta['frames'])} drawings)")
        return meta
    tr = process_clip(path, g, tiles, info, log)
    bx, by, bw, bh = BIG
    cells = []
    for f in tr["frames"]:
        sh = g["shear"] * tr["wgt"](f); dx = tr["dxf"](f)
        ci = cell_render(warp(tr["di"](f), sh, g["ground"], dx), g, bx, by, bw, bh)
        cs = cell_render(warp(tr["ds"](f), sh, g["ground"], dx), g, bx, by, bw, bh)
        cells.append(ss.compose(ci, cs))
    # the hand-back: two morph drawings from the clip's run into the stride (the clip's frames b+2 and b+4, placed exactly as a
    # stride drawing, blended a third and two thirds of the way towards stride drawings jb+1 and jb+2), then the stride
    # goes on at jb+3: the lean, the stride length and the scarf settle into the runner's over 100 ms instead of at a cut
    def padded(d):
        out = np.full((d.shape[0] + 2 * PADR, d.shape[1] + 2 * PADR), 64.0, np.float32)
        out[PADR:PADR + d.shape[0], PADR:PADR + d.shape[1]] = d
        return out
    n_cl = len(tr["cxs"])
    bridges, joins = [], []
    rend = lambda d: cell_render(d, g, bx, by, bw, bh)
    for k, wb in ((1, 1 / 3), (2, 2 / 3)):
        f = min(n_cl - 1, tr["b"] + 2 * k)
        dx = g["cx"] - tr["cxs"][f]
        ci = warp(tr["di"](f), g["shear"], g["ground"], dx)
        cs = warp(tr["ds"](f), g["shear"], g["ground"], dx)
        j = (tr["jb"] + k) % 12
        cell, w_, nj = morph_whole(ci, cs, padded(g["samp_i"][j]), padded(g["samp_s"][j]), wb, *((0.0, 0.49) if k == 1 else (0.51, 1.0)), rend)
        bridges.append(cell); joins.append((round(wb, 2), w_, nj))
    cells += bridges
    tr["frames"] = tr["frames"] + [-1, -2]
    tr["kinds"] = tr["kinds"] + ["bridge", "bridge"]
    tr["durs"] = tr["durs"] + [STRIP_DT, STRIP_DT]
    tr["hold"] = tr["hold"] + [False, False]
    tr["jb_resume"] = (tr["jb"] + 2) % 12
    # and the way in: stride drawings ja-2 and ja-1 become morphs a third and two thirds of the way towards the clip's
    # frames a-4 and a-2 (placed exactly as stride drawings), so the clip's lean and scarf arrive over 100 ms
    entry = []
    for k, wb in ((2, 1 / 3), (1, 2 / 3)):
        f = max(0, tr["a"] - 2 * k)
        dx = g["cx"] - tr["cxs"][f]
        ci = warp(tr["di"](f), g["shear"], g["ground"], dx)
        cs = warp(tr["ds"](f), g["shear"], g["ground"], dx)
        j = (tr["ja"] - k) % 12
        cell, w_, nj = morph_whole(padded(g["samp_i"][j]), padded(g["samp_s"][j]), ci, cs, wb, *((0.0, 0.49) if k == 2 else (0.51, 1.0)), rend)
        entry.append(cell); joins.append((round(wb, 2), w_, nj))
    if any(w_ != t_ or nj for t_, w_, nj in joins):
        log(f"  {path.name}: morphs kept whole (target weight, weight used, ankles joined; hand-back 1, 2, entry 1, 2): {joins}")
    cells = entry + cells
    tr["frames"] = [-3, -4] + tr["frames"]
    tr["kinds"] = ["bridge", "bridge"] + tr["kinds"]
    tr["durs"] = [STRIP_DT, STRIP_DT] + tr["durs"]
    tr["hold"] = [False, False] + tr["hold"]
    # the prop, per drawing, in the world's own coordinates (the camera's pan taken out)
    rule0 = tr["rule"][0]
    us, tops = [], []
    for f in tr["pre"] + tr["frames"]:
        if f < 0:
            continue
        m = tr["props"][f]
        if m.sum() < 20:
            continue
        yy, xx = np.nonzero(m)
        us += [xx.min() - tr["X"][f], xx.max() + 1 - tr["X"][f]]; tops.append(yy.min())
    u0, u1 = int(np.floor(min(us))) - 4, int(np.ceil(max(us))) + 4
    ytop = int(min(tops)) - 4
    props, prop_x, world = [], [], []
    x0b = g["box"][0]
    dx_pre = tr["dxf"](tr["a"])                                        # before the cut: the camera's offset at the cut, held
    for k, f in enumerate(tr["pre"] + [f_ for f_ in tr["frames"] if f_ not in (-3, -4)]):
        dxf = (lambda _f: dx_pre) if k < len(tr["pre"]) else tr["dxf"]
        if f < 0:                                                      # a hand-back drawing: the world goes on at the stride's pace
            props.append(np.zeros_like(props[-1])); prop_x.append(prop_x[-1] - STONES_PX_S * STRIP_DT)       # css px
            world.append(world[-1] - STONES_PX_S * STRIP_DT * 2 * g["sx"])                                    # sprint px
            continue
        m = tr["props"][f].astype(np.float32)
        m[rule0 - 4:rule0 + 1] = np.maximum(m[rule0 - 4:rule0 + 1], m[rule0 - 5][None, :])   # down to the rule
        xi = int(round(tr["X"][f])) + u0
        canvas = np.zeros((rule0 + 1 - ytop, u1 - u0), np.float32)
        a0, a1 = max(0, xi), min(m.shape[1], xi + (u1 - u0))
        if a1 > a0:
            canvas[:, a0 - xi:a1 - xi] = m[ytop:rule0 + 1, a0:a1]
        props.append(canvas.astype(np.float16))
        run_x = (xi + (tr["X"][f] - round(tr["X"][f]))) * CLIP_SCALE + dxf(f)
        prop_x.append(float((run_x - x0b) / (2 * g["sx"])))
        world.append(float(tr["X"][f] * CLIP_SCALE + dxf(f)))
    land_x = None
    if tr["land"] is not None and tr["land_x"] is not None:
        land_x = float((tr["land_x"] * CLIP_SCALE + tr["dxf"](tr["land"]) - x0b) / (2 * g["sx"]))
    meta = {k: tr[k] for k in ("name", "frames", "kinds", "durs", "hold", "a", "b", "ja", "jb", "jb_resume", "score_in", "score_out",
                               "p0", "p1", "c0", "c1", "land", "pre")}
    meta = json.loads(json.dumps(meta, default=lambda o: o.item() if hasattr(o, "item") else str(o)))
    meta.update({"land_x": land_x, "prop_x": prop_x, "world": world, "prop_h_clip": rule0 + 1 - ytop, "nprops": len(props),
                 "npre": len(tr["pre"])})
    cache_dir.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(cf, meta=json.dumps(meta), cells=np.stack(cells), **{f"p{i}": p for i, p in enumerate(props)})
    meta["cells"] = cells; meta["props"] = props
    return meta


def build(clips_dir: Path, out: Path, log=print, cache_dir: Path = Path.home() / ".cache/ochrebound_tricks") -> dict:
    g = run_geometry()
    tiles, info = strip_tiles()
    W, H = g["W"], g["H"]
    x0b, y0b = g["box"][0], g["box"][1]
    tricks = []
    for name in ORDER:
        p = clips_dir / f"{name}.mp4"
        if not p.exists():
            log(f"  {name}: missing, skipped"); continue
        try:
            tricks.append(trick_drawings(p, g, tiles, info, log, cache_dir))
        except SystemExit as e:
            log(f"  {name}: SKIPPED ({e})")
    if not tricks:
        raise SystemExit("no tricks")
    # ---- her drawings: one cell and one atlas per trick (each its own union: the dive's long reach costs only the dive)
    big_ox, big_oy, big_w, big_h = BIG
    PAD = 3
    her = []
    FLOOR = 111                                                        # output px: 3 below the ground row (107.7); the roll's
    for tr in tricks:                                                  # body sinks under the line in Flow: nothing is below it
        for d in tr["cells"]:
            d[max(0, FLOOR - big_oy):, :, 3] = 0
        union = np.logical_or.reduce([d[..., 3] > 2 for d in tr["cells"]])
        ys, xs = np.nonzero(union)
        ux0, ux1 = xs.min() - PAD + big_ox, xs.max() + PAD + 1 + big_ox  # output px from the runner's frame
        uy0, uy1 = ys.min() - PAD + big_oy, min(FLOOR + 1, ys.max() + PAD + 1 + big_oy)
        ox = int(np.floor(ux0 / 2.0)) * 2
        oy = int(np.floor(uy0 / 28.0)) * 28
        wc = int(np.ceil((ux1 - ox) / 2.0)) * 2
        hc = int(np.ceil((max(uy1, H) - oy) / 28.0)) * 28
        if ox < big_ox or oy < big_oy or ox + wc > big_ox + big_w or oy + hc > big_oy + big_h:
            raise SystemExit(f"{tr['name']}: the union ({ux0},{uy0})-({ux1},{uy1}) leaves the measuring cell: widen BIG")
        cells = [d[oy - big_oy:oy - big_oy + hc, ox - big_ox:ox - big_ox + wc] for d in tr["cells"]]
        for i, c in enumerate(cells):
            al = c[..., 3]
            if al[0].max() > 2 or al[-1].max() > 2 or al[:, 0].max() > 2 or al[:, -1].max() > 2:
                raise SystemExit(f"{tr['name']}: drawing {i} touches its cell's border")
        px_, py_ = wc + GUTTER, hc + GUTTER
        cols = ATLAS_MAX // px_
        rows = int(math.ceil(len(cells) / cols))
        if rows * py_ > ATLAS_MAX:
            raise SystemExit(f"{tr['name']}: its drawings need more than one {ATLAS_MAX} px atlas")
        her.append({"ox": ox, "oy": oy, "wc": wc, "hc": hc, "cols": cols, "px": px_, "py": py_, "cells": cells})
        log(f"  {tr['name']}: cell {wc}x{hc} at ({ox},{oy}), {len(cells)} drawings, atlas {cols * px_}x{rows * py_}")
    cells = [c for h_ in her for c in h_["cells"]]
    # ---- the props: per drawing, at 1x (css px), standing on the ground row
    pw = int(math.ceil(max(tr["props"][0].shape[1] for tr in tricks) / 10.0)) + 2
    # clip px -> css px: x 0.5 (sprint) / sx (output) * 0.5 (css) = 1/10; y 0.5 / sy * 0.5 = 1 / (4 sy)
    ph = int(math.ceil(max(tr["prop_h_clip"] for tr in tricks) / (4 * g["sy"]))) + 2
    pcells = []
    for tr in tricks:
        for canvas in tr["props"]:
            canvas = canvas.astype(np.float32)
            tw, th = int(round(canvas.shape[1] / (4 * g["sx"]))), int(round(canvas.shape[0] / (4 * g["sy"])))
            cov = cv2.resize(canvas, (tw, th), interpolation=cv2.INTER_AREA)
            cell = np.zeros((ph, pw, 4), np.uint8)
            cell[ph - th:, :tw, :3] = WASH.astype(np.uint8)
            cell[ph - th:, :tw, 3] = np.clip(cov * WASH_ALPHA * 255, 0, 255).astype(np.uint8)
            pcells.append(cell)
    # identical prop drawings (above all the empty ones: before it comes into view, after it has gone, the hand-back) share
    # one cell of the atlas
    uniq, pmap = {}, []
    for c in pcells:
        k_ = c.tobytes()
        if k_ not in uniq:
            uniq[k_] = len(uniq)
        pmap.append(uniq[k_])
    empty_c = np.zeros_like(pcells[0])
    if empty_c.tobytes() not in uniq:                                  # the cell an idle prop layer shows
        uniq[empty_c.tobytes()] = len(uniq)
    p_empty = uniq[empty_c.tobytes()]
    ucells = [None] * len(uniq)
    for c, u in zip(pcells, pmap):
        ucells[u] = c
    ucells[p_empty] = empty_c
    log(f"  props: {len(pcells)} drawings, {len(ucells)} distinct")
    pcells_all, pcells = pcells, ucells
    ppitch_x, ppitch_y = pw + 2, ph + 2
    pcols, prows = ATLAS_MAX // ppitch_x, ATLAS_MAX // ppitch_y
    if len(pcells) > pcols * prows:
        raise SystemExit("the props need more than one atlas")
    log(f"  prop cell {pw}x{ph} css px; {len(pcells)} drawings in {pcols} columns")
    # ---- write atlases (content-hashed names: /menu/* is cached for a year)
    out.mkdir(parents=True, exist_ok=True)
    for old in list(out.glob("trick_*.png")) + list(out.glob("tricks.*.css")):
        old.unlink()
    import hashlib
    girl_files = []
    for n_t, (tr, h_) in enumerate(zip(tricks, her)):
        rr = int(math.ceil((len(h_["cells"]) + 1) / h_["cols"]))         # + the empty cell an idle layer shows
        atl = Image.new("RGBA", (h_["cols"] * h_["px"], rr * h_["py"]), (0, 0, 0, 0))
        for i, c in enumerate(h_["cells"]):
            atl.paste(Image.fromarray(c, "RGBA"), ((i % h_["cols"]) * h_["px"] + GUTTER // 2, (i // h_["cols"]) * h_["py"] + GUTTER // 2))
        b_ = ss.palette_png(atl, 32)
        fn = f"trick_her{n_t}.{hashlib.sha256(b_).hexdigest()[:10]}.png"
        (out / fn).write_bytes(b_)
        girl_files.append({"file": fn, "w": atl.width, "h": atl.height, "bytes": len(b_), "trick": tr["name"]})
    prr = int(math.ceil(len(pcells) / pcols))
    patl = Image.new("RGBA", (pcols * ppitch_x, prr * ppitch_y), (0, 0, 0, 0))
    for i, c in enumerate(pcells):
        patl.paste(Image.fromarray(c, "RGBA"), ((i % pcols) * ppitch_x + 1, (i // pcols) * ppitch_y + 1))
    pb = ss.palette_png(patl, 24)
    prop_file = {"file": f"trick_props.{hashlib.sha256(pb).hexdigest()[:10]}.png", "w": patl.width, "h": patl.height, "bytes": len(pb)}
    (out / prop_file["file"]).write_bytes(pb)

    # ---- the timeline
    t = 0.0
    run_keys = []        # (t, drawing, visible)
    girl_keys = []       # (t, trick, its drawing) or (t, None, None)
    prop_keys = []       # (t, prop drawing index or None, x css, hold)
    stones = [(0.0, 0.0)]
    kicks = {4: [], 10: []}
    dust = []
    runs = []
    s_now = 0.0

    def run_seg(j0: int, count: int):
        nonlocal t, s_now
        t0 = t
        for k in range(count):
            j = (j0 + k) % 12
            run_keys.append((t, j))
            if j in kicks:
                kicks[j].append(t + STRIP_DT)
            t += STRIP_DT
        s_now += STONES_PX_S * (t - t0)
        stones.append((t, s_now))
        runs.append((t0, t))
        girl_keys.append((t0, None, None)); prop_keys.append((t0, None, None, False))

    pidx = 0
    j_next = 0
    for n_t, tr in enumerate(tricks):
        need = RUN0 if n_t == 0 else RUN_GAP
        nent = sum(1 for f in tr["frames"] if f in (-3, -4))          # the way-in morphs stand for stride drawings ja-2, ja-1
        count = need + ((tr["ja"] - nent - (j_next + need)) % 12)
        t_run0 = t
        run_seg(j_next, count)
        npre = tr["npre"]
        t_a = t + nent * STRIP_DT                                      # the clip's frame a, after the morphs
        # the prop comes into view while she still runs the stride: its drawings before the cut, the walkway moving with it
        pre_t = [t_a - (tr["a"] - f) * LEAD_DT for f in tr["pre"]]
        keep = [i for i in range(npre) if pre_t[i] >= t_run0 + 0.2]
        if keep:
            tl, sl = stones.pop()[:2]
            i0 = keep[0]
            s_p0 = sl - STONES_PX_S * (tl - pre_t[i0])
            w0 = tr["world"][i0]
            for i in keep:
                prop_keys.append((pre_t[i], pidx + i, tr["prop_x"][i], False))
                stones.append((pre_t[i], s_p0 - (tr["world"][i] - w0) / (2 * g["sx"])))
            s_now = s_p0 - (tr["world"][npre] - w0) / (2 * g["sx"])
        else:
            s_now += STONES_PX_S * (t_a - t)                             # no prop yet: the walkway keeps the stride's pace
        # the trick (the way-in morphs first: drawings only, the prop's own drawings cover their time)
        world0 = tr["world"][npre]
        s_base = s_now
        k = 0                                                          # the trick's own drawings that carry a prop drawing
        for i, f in enumerate(tr["frames"]):
            dt = tr["durs"][i]
            girl_keys.append((t, n_t, i))
            if f not in (-3, -4):
                prop_keys.append((t, pidx + npre + k, tr["prop_x"][npre + k], tr["hold"][i]))
                s_now = s_base - (tr["world"][npre + k] - world0) / (2 * g["sx"])
                stones.append((t, s_now, tr["hold"][i]))
                k += 1
            if tr["land"] is not None and f >= tr["land"] and not any(d[2] == n_t for d in dust) and tr["land_x"] is not None:
                dust.append((t, tr["land_x"], n_t))
            t += dt
        pidx += npre + k
        s_now += STONES_PX_S * tr["durs"][-1]                       # the last drawing's own stretch of walkway
        stones.append((t, s_now))
        j_next = (tr.get("jb_resume", tr["jb"]) + 1) % 12
    count = RUN_END + ((0 - (j_next + RUN_END)) % 12)
    run_seg(j_next, count)
    L = t
    # the stones close the loop on their own 24 px pattern: the last run's pace is nudged by a hair
    s_end = stones[-1][1]
    target = round(s_end / 24.0) * 24.0
    if target <= stones[-2][1]:
        target += 24.0
    stones[-1] = (L, target)
    log(f"  loop {L:.2f} s: {len(tricks)} tricks, {len(cells)} drawings of her, stones {target:.0f} px")

    # ---- CSS
    css = []
    sel = "#grun.tricks"
    css.append(f"/* generated by tools/art/shadow_tricks.py: the loader's acrobatics (do not edit by hand) */")
    css.append(f"{sel} .vault, {sel} .arch {{ animation: none; }} {sel} .arch {{ visibility: hidden; }}")
    # the stride
    # (no layer is ever hidden by opacity: idle ones show nothing by transform. Parked layers at opacity 0.004 summed
    # to a faint runner behind the tricks, and an opacity-0 layer may be culled and its texture evicted by WebKit or
    # WebRender, popping in late (Gemini Neon High, 3 Dec 2026). The plain runner steps off its own window while a
    # trick plays: its strip sits one drawing to the right of the mask.)
    ev = [(tk, j) for (tk, j) in run_keys] + [(t1, None) for (t0, t1) in runs[:-1]]
    kf = []
    for (tk, j) in sorted(ev, key=lambda e: (e[0], e[1] is not None)):
        x = 62 if j is None else -62 * j
        kf.append(f"{pct(tk, L)} {{ transform: translate3d({x}px, 0, 0); animation-timing-function: step-end; }}")
    kf.append(f"100% {{ transform: translate3d(0, 0, 0); }}")
    css.append(f"@keyframes tk-run {{ {' '.join(kf)} }}")
    css.append(f"{sel} .runner i {{ animation: tk-run {L:.4f}s infinite; }}")
    # her trick drawings: one window per atlas
    css.append(f"{sel} .tks {{ position: absolute; left: 0; top: 0; width: 62px; height: 56px; pointer-events: none; }}")
    for k, (gf, h_) in enumerate(zip(girl_files, her)):
        cell_at = lambda i: f"transform: translate3d({-(i % h_['cols']) * h_['px'] // 2 - GUTTER // 4}px, {-(i // h_['cols']) * h_['py'] // 2 - GUTTER // 4}px, 0)"
        idle = cell_at(len(h_["cells"]))                               # the empty cell after her drawings
        kf_pos = [f"0% {{ {idle}; animation-timing-function: step-end; }}"]
        last = False
        for (tk, tn, i) in girl_keys:
            on = tn == k
            if on:
                kf_pos.append(f"{pct(tk, L)} {{ {cell_at(i)}; animation-timing-function: step-end; }}")
            elif last:
                kf_pos.append(f"{pct(tk, L)} {{ {idle}; animation-timing-function: step-end; }}")
            last = on
        kf_pos.append(f"100% {{ {idle}; }}")
        css.append(f"@keyframes tk-her{k} {{ {' '.join(kf_pos)} }}")
        css.append(f"{sel} .tk{k} {{ position: absolute; left: {h_['ox'] // 2}px; top: {h_['oy'] // 2}px; width: {h_['wc'] // 2}px; height: {h_['hc'] // 2}px; overflow: hidden; contain: strict; }}")
        css.append(f"{sel} .tk{k} img {{ position: absolute; left: 0; top: 0; width: {gf['w'] // 2}px; height: {gf['h'] // 2}px; max-width: none; "
                   f"will-change: transform; animation: tk-her{k} {L:.4f}s infinite; }}")
    # the props: a window in the camera's view (its edges fade like haze), the cell gliding along with the world
    cam_l = (0 - x0b) / (2 * g["sx"]); cam_r = (640 - x0b) / (2 * g["sx"])
    cam_w = cam_r - cam_l
    fade = 22.0 / cam_w * 100
    ptop = (g["ground"] + 1 - y0b) / (2 * g["sy"]) - ph
    css.append(f"{sel} .tpw {{ position: absolute; left: {fmt(cam_l)}px; top: {fmt(ptop)}px; width: {fmt(cam_w)}px; height: {ph}px; overflow: hidden; pointer-events: none; "
               f"-webkit-mask-image: linear-gradient(90deg, transparent, #000 {fade:.1f}%, #000 {100 - fade:.1f}%, transparent); mask-image: linear-gradient(90deg, transparent, #000 {fade:.1f}%, #000 {100 - fade:.1f}%, transparent); }}")
    pcell_at = lambda u: f"transform: translate3d({-(u % pcols) * ppitch_x - 1}px, {-(u // pcols) * ppitch_y - 1}px, 0)"
    kf_x, kf_c = [], [f"0% {{ {pcell_at(p_empty)}; animation-timing-function: step-end; }}"]
    last = False
    for idx, (tk, gi, x, hold) in enumerate(prop_keys):
        on = gi is not None
        if on:
            kf_x.append(f"{pct(tk, L)} {{ transform: translate3d({x - cam_l:.2f}px, 0, 0); animation-timing-function: {'step-end' if hold else 'linear'}; }}")
            kf_c.append(f"{pct(tk, L)} {{ {pcell_at(pmap[gi])}; animation-timing-function: step-end; }}")
        elif last:
            kf_c.append(f"{pct(tk, L)} {{ {pcell_at(p_empty)}; animation-timing-function: step-end; }}")
        last = on
    kf_c.append(f"100% {{ {pcell_at(p_empty)}; }}")
    css.append(f"@keyframes tk-propx {{ {' '.join(kf_x)} }}")
    css.append(f"@keyframes tk-propc {{ {' '.join(kf_c)} }}")
    css.append(f"{sel} .tp {{ position: absolute; left: 0; top: 0; width: {pw}px; height: {ph}px; overflow: hidden; contain: strict; will-change: transform; "
               f"animation: tk-propx {L:.4f}s infinite; }}")
    css.append(f"{sel} .tp img {{ position: absolute; left: 0; top: 0; width: {prop_file['w']}px; height: {prop_file['h']}px; max-width: none; will-change: transform; animation: tk-propc {L:.4f}s infinite; }}")
    # the stones (the walkway's dashes): keyed to the clips' own pan in a trick, the plain pace between
    kf = [f"{pct(e[0], L)} {{ transform: translate3d({-e[1]:.2f}px, 0, 0);{' animation-timing-function: step-end;' if len(e) > 2 and e[2] else ''} }}" for e in stones]
    css.append(f"@keyframes tk-stones {{ {' '.join(kf)} }}")
    css.append(f"{sel} .stones {{ width: {int(target + 300)}px; animation: tk-stones {L:.4f}s linear infinite; }}")
    # the kick flecks after her push-off drawings, only on the plain run; the dust where each trick lands
    for nth, j in ((1, 4), (2, 10)):
        kf = []
        for te in kicks[j]:
            kf.append(f"{pct(max(0.0, te - 0.001), L)} {{ transform: translate3d(0, 0, 0) scale(1); opacity: 0; }}")
            kf.append(f"{pct(te, L)} {{ transform: translate3d(0, 0, 0) scale(1); opacity: 0; }}")
            kf.append(f"{pct(te + 0.066, L)} {{ opacity: .9; }}")
            kf.append(f"{pct(min(L, te + 0.55), L)} {{ transform: translate3d(-26px, -3px, 0) scale(.6); opacity: 0; }}")
        css.append(f"@keyframes tk-kick{nth} {{ 0% {{ opacity: 0; }} {' '.join(kf)} 100% {{ opacity: 0; }} }}")
        css.append(f"{sel} > b:nth-of-type({nth}) {{ animation: tk-kick{nth} {L:.4f}s linear infinite; }}")
    for nth, (dx, dy, sc) in ((1, (-15, -3, 1.3)), (2, (9, -2, 1.1))):
        kf = []
        for (td, lx, _) in dust:
            kf.append(f"{pct(max(0.0, td - 0.001), L)} {{ transform: translate3d({lx:.1f}px, 0, 0) scale(.3); opacity: 0; }}")
            kf.append(f"{pct(td + 0.05, L)} {{ transform: translate3d({lx + dx * 0.2:.1f}px, {dy * 0.2:.1f}px, 0) scale(.55); opacity: .6; }}")
            kf.append(f"{pct(min(L, td + 0.42), L)} {{ transform: translate3d({lx + dx:.1f}px, {dy}px, 0) scale({sc}); opacity: 0; }}")
        css.append(f"@keyframes tk-dust{nth} {{ 0% {{ opacity: 0; }} {' '.join(kf)} 100% {{ opacity: 0; }} }}")
        css.append(f"{sel} .dust{':first-of-type' if nth == 1 else ' + .dust'} {{ left: 0; animation: tk-dust{nth} {L:.4f}s ease-out infinite; }}")
    # arrival and Reduced Motion: none of it (the ready crouch stays as the page draws it). Never display:none on the
    # showing loader (4 Dec 2026, owner: it cancels the animations and restarts them out of phase): visibility; calm is the
    # page's [data-calm] on the host (set by its Spinner from the option or the system's setting, never by a quality tier)
    # arrival: the stride stops so the page's ready crouch shows (this sheet comes after the page's own
    # `#grun.arrived .runner i` at equal specificity and won: she vanished for 0.9 s at the end of the line, live 07a6a25a)
    css.append(f"#grun.tricks.arrived .tks, #grun.tricks.arrived .tpw {{ visibility: hidden; }} #grun.tricks.arrived .runner i {{ animation: none; transform: none; }}")
    css.append(f"[data-calm] #grun.tricks .tks, [data-calm] #grun.tricks .tpw {{ visibility: hidden; }} [data-calm] #grun.tricks .runner i {{ transform: none !important; }}")
    css_text = "\n".join(css) + "\n"
    css_name = f"tricks.{hashlib.sha256(css_text.encode()).hexdigest()[:10]}.css"
    (out / css_name).write_text(css_text)
    meta = {"css": css_name, "her": girl_files, "props": prop_file, "loop_s": round(L, 4), "runs": [[round(a, 4), round(b, 4)] for a, b in runs],
            "cells": [{"trick": tr["name"], "x": h_["ox"], "y": h_["oy"], "w": h_["wc"], "h": h_["hc"], "cols": h_["cols"]} for tr, h_ in zip(tricks, her)],
            "prop_cell": {"w": pw, "h": ph, "cols": pcols}, "drawings": len(cells),
            "timing_s": {"stride_drawing": STRIP_DT, "clip_frame_run": LEAD_DT, "clip_frame_trick": round(CORE_DT, 5)},
            "decoded_mb": round(sum(f["w"] * f["h"] * 4 for f in girl_files + [prop_file]) / 2 ** 20, 1),
            "bytes": sum(f["bytes"] for f in girl_files) + prop_file["bytes"] + len(css_text.encode()),
            "tricks": [{"name": tr["name"], "cut_in": [tr["a"], tr["ja"], round(tr["score_in"], 3)], "cut_out": [tr["b"], tr["jb"], round(tr["score_out"], 3)],
                        "prop": [tr["p0"], tr["p1"]], "core": [tr["c0"], tr["c1"]], "drawings": len(tr["frames"]),
                        "ones": tr["kinds"].count("one"), "landing": tr["land"], "seconds": round(sum(tr["durs"]), 3)} for tr in tricks]}
    (out / "tricks.json").write_text(json.dumps(meta, indent=1) + "\n")
    log(f"  {css_name}: {len(css_text) // 1024} KB; atlases {[f['file'] for f in girl_files]} + {prop_file['file']}; decoded {meta['decoded_mb']} MB; download {meta['bytes'] // 1024} KB")
    return {"meta": meta, "cells": cells, "pcells": pcells, "tricks": tricks}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--clips", default=str(ROOT / "ArtDirection/spinner/tricks"))
    ap.add_argument("--out", default=str(MENU))
    ap.add_argument("--sheet", default="")
    a = ap.parse_args()
    r = build(Path(a.clips), Path(a.out))
    if a.sheet:
        # every drawing of every trick on the gold (2x pixels), one row group per trick
        cells = r["cells"]
        cw = max(c.shape[1] for c in cells); ch = max(c.shape[0] for c in cells)
        per_row = 14
        rows = int(math.ceil(len(cells) / per_row))
        sheet = Image.new("RGB", (per_row * (cw + 6), rows * (ch + 6)), (0xF3, 0xC7, 0x7A))
        for i, c in enumerate(cells):
            im = Image.fromarray(c, "RGBA")
            sheet.paste(im, ((i % per_row) * (cw + 6), (i // per_row) * (ch + 6)), im)
        sheet.save(a.sheet)
        print("sheet", a.sheet)


if __name__ == "__main__":
    main()
