"""One continuous far backdrop for the whole street (Panels 1-3): the mountains (L1) and the upper city with its
aqueducts (L2) painted complete, so no camera along the walk ever sees a void, a misty island edge or a floating scrap.

Why: the depth split only ever had what Panel 1's opening view shows of the far city. Everything the near houses hid
(left of the press house, under the aqueducts, right of the Door's hill) was never painted, and the walk reveals it:
the far planes scroll at 12 % and 24 %, so over the 31 m street they slide 3.7 m and 7.4 m against the houses.
Panels 2 and 3 only added their own small fragments. Far planes are one parallax-consistent backdrop (they can never
line up with a later panel's painting without breaking Panel 1's opening frame), so they are painted as ONE strip in
Panel 1's coordinates ("global px": Panel 1's canvas px; Panel 2's canvas starts at global 3488).

Coverage the walk needs (camera 6.77-37.63 m, half view 6.77 m, ppm 233, pad 200):
    L1 (scroll 0.12): global x 372-4392      L2 (scroll 0.24): global x 349-5233      rows 200-1974 (the plate)

The painting is done in the owner's ChatGPT thread, chunk by chunk (3:2, rows 200-1974):
    MID   x 1100-3761  the opening view's far city with every hidden part as a flat grey hole
    RIGHT x 3100-5761  MID's painted right part as the anchor, the rest a hole
    LEFT  x -400-2261  MID's painted left part as the anchor, the rest a hole
and once more with the city taken away (mountains, hills and haze only) for L1, which the city covers and the
aqueduct arches look through.

    ~/.venvs/ochrebound/bin/python -I tools/art/far_backdrop.py input mid|right|left [--from FULL_STRIP]
    ~/.venvs/ochrebound/bin/python -I tools/art/far_backdrop.py place CHUNK PAINTING.png [--kind full|hills]
    ~/.venvs/ochrebound/bin/python -I tools/art/far_backdrop.py planes          (called by living_extras.py)

Every pixel the opening view shows of a far plane is kept exactly (the hero frame stays pixel-identical); the new paint
only goes where that view never looked.
"""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
WK = ROOT / "ArtDirection/work/living"
FAR = ROOT / "ArtDirection/far"
CH, CW = 2174, 3948                       # a panel canvas (painted size)
Y0, Y1 = 200, 1974                        # the plate's rows: the only rows any camera sees
STRIP_W = 5800                            # global px the strip spans (0 .. STRIP_W)
CHUNKS = {"mid": (1100, 3761), "right": (3100, 5465), "left": (-100, 2265)}   # mid 3:2; the rest 4:3 (ChatGPT's own)
HOLE = (150, 150, 150)
NEAR_VIS = None                            # set by hero_far: how much of each canvas pixel the near planes let through
P2_OX = 3488


def rgba(p):
    return np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255


def hero_far():
    """The opening view's far planes (graded originals) composited, and where that view actually sees them."""
    L0 = rgba(FAR / "orig/L0.png")                       # the sky plane as graded (kept before this script changed it)
    L1 = rgba(WK / "HeroFrame_L1.png"); L2 = rgba(WK / "HeroFrame_L2.png")
    comp = L0[..., :3] * L0[..., 3:4]
    for a in (L1, L2):
        comp = comp * (1 - a[..., 3:4]) + a[..., :3] * a[..., 3:4]
    # visibility through the near planes as shipped (living_extras' last output, kept exactly by pad4), any at all
    near = np.ones((CH, CW), np.float32)
    for p in (ROOT / "ArtDirection/work/pad4/L3.png", ROOT / "ArtDirection/work/pad4/L4.png", ROOT / "ArtDirection/hero_frame/L5.png"):
        near *= 1 - rgba(p)[..., 3]
    global NEAR_VIS
    NEAR_VIS = near
    seen = near > 0.004
    view = np.zeros((CH, CW), bool); view[Y0:Y1, 397:3552] = True      # the opening camera's window (global px)
    seen &= view
    # the far planes' own paint (not the grade's misty margins): solid L1/L2, or open sky (L0 alone)
    a12 = np.maximum(L1[..., 3], L2[..., 3])
    painted = (a12 > 0.9) | ((a12 < 0.05) & (L0[..., 3] > 0.9))
    return comp, seen, painted, L1, L2


def hero_known():
    """The opening view's far paint (L0 sky + solid L1/L2) where that view sees it: the strip's sacred start."""
    comp, seen, painted, _, _ = hero_far()
    seen = seen & (NEAR_VIS > 0.5)
    ok = seen & painted
    ok = cv2.morphologyEx(ok.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    ok = cv2.morphologyEx(ok, cv2.MORPH_CLOSE, np.ones((17, 17), np.uint8)).astype(bool) & seen   # misty-fringe seams
    n, lab, st, _ = cv2.connectedComponentsWithStats(ok.astype(np.uint8), 8)
    ok &= np.isin(lab, [i for i in range(1, n) if st[i, 4] >= 20000])                          # stray specks
    s = np.zeros((CH, STRIP_W, 4), np.float32)
    s[:, :CW, :3][ok] = comp[ok]; s[:, :CW, 3][ok] = 1
    return s


def strip(kind):
    p = FAR / f"strip_{kind}.png"
    if p.exists():
        return rgba(p)
    s = hero_known()
    save_strip(kind, s)
    return s


def save_strip(kind, s):
    FAR.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(s, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(FAR / f"strip_{kind}.png", compress_level=3)
    v = s[..., :3] * s[..., 3:4] + np.array(HOLE, np.float32) / 255 * (1 - s[..., 3:4])
    Image.fromarray((np.clip(v[Y0:Y1], 0, 1) * 255).astype(np.uint8)).resize((STRIP_W // 4, (Y1 - Y0) // 4)).save(FAR / f"strip_{kind}_view.jpg", quality=88)


def chunk(s, which):
    """(rgb, known) of a chunk at full res, rows Y0..Y1; outside the strip counts as a hole."""
    x0, x1 = CHUNKS[which]
    crop = np.zeros((CH, x1 - x0, 4), np.float32)
    gx0, gx1 = max(0, x0), min(STRIP_W, x1)
    crop[:, gx0 - x0:gx1 - x0] = s[:, gx0:gx1]
    crop = crop[Y0:Y1]
    rgb = crop[..., :3] * crop[..., 3:4] + np.array(HOLE, np.float32) / 255 * (1 - crop[..., 3:4])
    return rgb, crop[..., 3] > 0.5


def make_input(which, kind="full"):
    s = strip(kind)
    rgb, known = chunk(s, which)
    h = 1024 if rgb.shape[1] / rgb.shape[0] > 1.4 else 1086
    im = Image.fromarray((np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)).resize((int(round(rgb.shape[1] * h / rgb.shape[0])), h), Image.LANCZOS)
    out = FAR / f"in_{kind}_{which}.png"
    im.save(out)
    print(f"input {kind} {which}: global x {CHUNKS[which]}, rows {Y0}..{Y1} -> {out} (known {known.mean():.0%})")


def register(paint, ref, mask):
    """Similarity (scale, shift, rotation refit to 0) taking the painting onto the reference, SIFT + RANSAC on the
    reference's known pixels; identity if the match is weak."""
    g1 = cv2.cvtColor((ref * 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
    g2 = cv2.cvtColor((paint * 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
    m = cv2.erode(mask.astype(np.uint8) * 255, np.ones((15, 15), np.uint8))
    sift = cv2.SIFT_create(12000)
    k1, d1 = sift.detectAndCompute(g1, m); k2, d2 = sift.detectAndCompute(g2, None)
    if d1 is None or d2 is None:
        return np.float32([[1, 0, 0], [0, 1, 0]]), 0
    good = [a for a, b in cv2.BFMatcher().knnMatch(d2, d1, k=2) if a.distance < 0.72 * b.distance]
    if len(good) < 12:
        return np.float32([[1, 0, 0], [0, 1, 0]]), len(good)
    sp = np.float32([k2[g.queryIdx].pt for g in good]); dp = np.float32([k1[g.trainIdx].pt for g in good])
    A, inl = cv2.estimateAffinePartial2D(sp, dp, method=cv2.RANSAC, ransacReprojThreshold=3.0, maxIters=20000)
    if A is None or inl.sum() < 25:
        return np.float32([[1, 0, 0], [0, 1, 0]]), 0 if A is None else int(inl.sum())
    sc = float(np.hypot(A[0, 0], A[1, 0]))
    if not 0.7 < sc < 1.45:
        return np.float32([[1, 0, 0], [0, 1, 0]]), int(inl.sum())
    # no rotation (the painting is level): refit scale + shift on the inliers
    i = inl.ravel().astype(bool); a_, b_ = sp[i], dp[i]
    ca, cb = a_.mean(0), b_.mean(0)
    sc = float(np.sqrt(((b_ - cb) ** 2).sum() / max(1e-6, ((a_ - ca) ** 2).sum())))
    t = cb - sc * ca
    return np.float32([[sc, 0, t[0]], [0, sc, t[1]]]), int(i.sum())


def place(which, painting, kind="full"):
    s = strip(kind)
    x0, x1 = CHUNKS[which]
    ref, known = chunk(s, which)
    H, W = ref.shape[:2]
    p0 = np.asarray(Image.open(painting).convert("RGB")).astype(np.float32) / 255
    # ChatGPT may answer in another aspect (4:3 for a 3:2 input: a centre crop): keep the painting's own aspect
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_CUBIC)
    A, n_in = register(big, ref, known)
    reg = cv2.warpAffine(big, A, (W, H), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    valid = cv2.warpAffine(np.ones((H, W), np.float32), A, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT) > 0.99
    # tone: per channel mean and spread on what both show
    both = known & valid
    if both.sum() > 5000:
        for c in range(3):
            mi, si = ref[..., c][both].mean(), ref[..., c][both].std() + 1e-4
            mo, so = reg[..., c][both].mean(), reg[..., c][both].std() + 1e-4
            reg[..., c] = (reg[..., c] - mo) * (si / so) + mi
    reg = np.clip(reg, 0, 1)
    err = float(np.abs(reg - ref)[both].mean() * 255) if both.any() else -1
    # new paint only into the holes; a 24 px blend inside the hole edge toward the known paint's own colours
    hole = ~known & valid
    d = cv2.distanceTransform(hole.astype(np.uint8), cv2.DIST_L2, 5)
    kf = known.astype(np.float32)
    ext = cv2.GaussianBlur(ref * kf[..., None], (0, 0), 5) / np.maximum(cv2.GaussianBlur(kf, (0, 0), 5), 1e-4)[..., None]
    w = np.clip(d / 24.0, 0, 1)[..., None]
    near = cv2.GaussianBlur(kf, (0, 0), 5)[..., None] > 0.02
    newc = np.where(near, reg * w + ext * (1 - w) * 0.5 + reg * (1 - w) * 0.5, reg)
    gx = np.arange(x0, x1); ok = (gx >= 0) & (gx < STRIP_W)
    rows = slice(Y0, Y1)
    seg = s[rows][:, gx[ok]]
    hz = hole[:, ok]
    seg[..., :3] = np.where(hz[..., None], newc[:, ok], seg[..., :3]); seg[..., 3] = np.where(hz, 1.0, seg[..., 3])
    s[rows, gx[ok][0]:gx[ok][-1] + 1] = seg
    save_strip(kind, s)
    print(f"placed {kind} {which}: {n_in} SIFT inliers, scale {A[0, 0]:.3f}, shift ({A[0, 2]:.0f}, {A[1, 2]:.0f}); "
          f"error on known {err:.1f}/255; {int(hz.sum())} px painted; strip now {(s[Y0:Y1, 349:5233, 3] > 0.5).mean():.0%} complete over the walk")


def _feats(rgb8):
    """Per-pixel features (quarter resolution): colour, local tone and texture, height."""
    lab = cv2.cvtColor(rgb8, cv2.COLOR_RGB2LAB).astype(np.float32)
    hsv = cv2.cvtColor(rgb8, cv2.COLOR_RGB2HSV).astype(np.float32)
    L = lab[..., 0]
    f = [cv2.GaussianBlur(lab[..., c], (0, 0), 1.0) for c in range(3)]
    f += [cv2.GaussianBlur(lab[..., c], (0, 0), 5.0) for c in range(3)]
    m = cv2.GaussianBlur(L, (0, 0), 2.5); sd = np.sqrt(np.maximum(cv2.GaussianBlur(L * L, (0, 0), 2.5) - m * m, 0))
    f += [sd, cv2.GaussianBlur(sd, (0, 0), 6), cv2.GaussianBlur(hsv[..., 1], (0, 0), 1.5)]
    gx = cv2.Sobel(L, cv2.CV_32F, 1, 0, ksize=3); gy = cv2.Sobel(L, cv2.CV_32F, 0, 1, ksize=3)
    f += [cv2.GaussianBlur(np.hypot(gx, gy), (0, 0), 2)]
    yy = np.repeat(np.linspace(0, 255, rgb8.shape[0], dtype=np.float32)[:, None], rgb8.shape[1], 1)
    f += [yy]
    return np.dstack(f)


def classify(S):
    """0 sky, 1 mountains / far hills, 2 city and aqueducts: random trees trained on the opening view, where the real
    planes say which is which (L0 alone = sky, L1 over L2-transparent = hills, L2 = city), applied to the strip."""
    q = 4
    _, seen, _, L1, L2 = hero_far()
    lab_full = np.full((CH, CW), -1, np.int8)
    a1, a2 = L1[..., 3], L2[..., 3]
    lab_full[seen & (a1 < 0.05) & (a2 < 0.05)] = 0
    lab_full[seen & (a1 > 0.95) & (a2 < 0.05)] = 1
    lab_full[seen & (a2 > 0.95)] = 2
    rgb8 = (np.clip(S[Y0:Y1, :, :3], 0, 1) * 255).astype(np.uint8)
    small = cv2.resize(rgb8, (rgb8.shape[1] // q, rgb8.shape[0] // q), interpolation=cv2.INTER_AREA)
    F = _feats(small)
    lab_s = cv2.resize(lab_full[Y0:Y1].astype(np.float32), (CW // q, (Y1 - Y0) // q), interpolation=cv2.INTER_NEAREST).astype(np.int8)
    lab_s = cv2.erode((lab_s + 1).astype(np.uint8), np.ones((3, 3), np.uint8)).astype(np.int8) - 1   # away from edges
    Fh = F[:, :CW // q]
    rng = np.random.default_rng(3)
    X, Y = [], []
    for c in range(3):
        idx = np.argwhere(lab_s == c)
        if len(idx) == 0:
            continue
        idx = idx[rng.choice(len(idx), min(15000, len(idx)), replace=False)]
        X.append(Fh[idx[:, 0], idx[:, 1]]); Y.append(np.full(len(idx), c, np.int32))
    X = np.concatenate(X).astype(np.float32); Y = np.concatenate(Y)
    from sklearn.ensemble import RandomForestClassifier
    rt = RandomForestClassifier(n_estimators=80, max_depth=16, min_samples_leaf=6, n_jobs=-1, random_state=3)
    rt.fit(X, Y)
    cls = rt.predict(F.reshape(-1, F.shape[2]).astype(np.float32)).reshape(F.shape[:2]).astype(np.int32)
    # smooth: one-hot, blur, argmax
    oh = np.dstack([cv2.GaussianBlur((cls == c).astype(np.float32), (0, 0), 1.5) for c in range(3)])
    cls = oh.argmax(2)
    # self-check on the opening view's own labels
    ok = lab_s >= 0
    acc = float((cls[:, :CW // q][ok] == lab_s[ok]).mean())
    print(f"classifier: {len(Y)} samples, agreement with the opening view's planes {acc:.1%}", flush=True)
    return cls, q


def _grounded(m, min_area):
    """Components of m that reach the strip's bottom rows, or are big; then everything below them in each column."""
    n, lab, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), 8)
    h = m.shape[0]
    keep = [i for i in range(1, n) if st[i, 1] + st[i, 3] >= h - 3 or st[i, 4] >= min_area]
    g = np.isin(lab, keep)
    return np.maximum.accumulate(g.astype(np.uint8), axis=0).astype(bool)


LAST_CLS = None


def titan_footprint():
    """Where Orom-Bael (flipbooks/giant_T: drawn on the range's depth, over L1 and under L2) passes behind the city's
    plane on any camera of the walk, in Panel 1's canvas px (L2's own): his rest silhouette grown by 60 px (his loops
    lift his head and arms), swept by the parallax between the two planes (L1 at 0.88, L2 at 0.76: on camera c he sits
    27.96 * (c - 7.61) px further right on L2) over every camera from the street's start to its end. None without him."""
    T = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks/giant_T"
    jp, rp = T / "giant_T_video.json", T / "rest.png"
    if not (jp.exists() and rp.exists()):
        return None
    j = json.loads(jp.read_text()); wp, hp, w_, h_ = j["tex"]
    al = np.asarray(Image.open(rp).convert("RGBA"))[hp - h_:, :w_, 3] > 20
    x0, y0 = j["canvas_x0"] + j["box"][0], j["canvas_y0"] + j["box"][1]
    m = np.zeros((CH, CW), np.uint8)
    ys, xs = slice(max(0, y0), min(CH, y0 + h_)), slice(max(0, x0), min(CW, x0 + w_))
    m[ys, xs] = al[ys.start - y0:ys.stop - y0, xs.start - x0:xs.stop - x0]
    m = cv2.dilate(m, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (121, 121)))
    out = np.zeros_like(m)
    for sh in range(-10, 1331, 6):                                   # cameras 7.2 .. 55.3 m
        if sh >= 0:
            out[:, sh:] |= m[:, :CW - sh]
        else:
            out[:, :sh] |= m[:, -sh:]
    return out.astype(bool)


def build_planes():
    """The new L1 and L2 as global strips (RGBA float, CH x STRIP_W) plus their sacred masks for Panel 1's canvas."""
    S = strip("full")
    hole = S[Y0:Y1, :, 3] < 0.5
    if hole[:, 349:5233].mean() > 0.0005:
        raise SystemExit(f"strip not complete over the walk: {hole[:, 349:5233].mean():.2%} holes")
    if hole[:, 349:5233].any():                                # a few stray pixels at a chunk's edge: from around them
        band = S[Y0:Y1]
        k = (~hole).astype(np.float32)
        fill = cv2.GaussianBlur(band[..., :3] * k[..., None], (0, 0), 4) / np.maximum(cv2.GaussianBlur(k, (0, 0), 4), 1e-4)[..., None]
        inner = hole.copy(); inner[:, :349] = False; inner[:, 5233:] = False
        band[..., :3][inner] = fill[inner]; band[..., 3][inner] = 1
        S[Y0:Y1] = band
        hole = S[Y0:Y1, :, 3] < 0.5
    # edges beyond the painted strip: carry the last painted column on (never seen, only keeps filtering clean)
    cols = np.nonzero(~hole.all(0))[0]
    S[:, :cols.min()] = S[:, cols.min():cols.min() + 1]; S[:, cols.max() + 1:] = S[:, cols.max():cols.max() + 1]
    cls, q = classify(S)
    global LAST_CLS
    LAST_CLS = cls                                          # living_extras.titan_clear reads the same split
    hq, wq = cls.shape
    city = cls == 2
    city = cv2.morphologyEx(city.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)
    below_sky = _grounded(city, 4000)                       # L2: everything from the city's skyline down
    # clouds: bright and not blue (the painted sky is); they float over the sky plane, they are not ground
    lab8 = cv2.cvtColor((np.clip(S[Y0:Y1, :, :3], 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    Lf, bf = lab8[..., 0] / 2.55, lab8[..., 2] - 128
    ckey = np.clip((Lf - 78) / 10, 0, 1) * np.clip((bf + 4) / 8, 0, 1)
    ckey_q = cv2.resize(ckey, (wq, hq), interpolation=cv2.INTER_AREA)
    land = (cls == 2) | ((cls == 1) & (ckey_q < 0.5))
    land = cv2.morphologyEx(land.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)
    below_ridge = _grounded(land, 4000) | below_sky          # L1: everything from the mountains' ridge down
    hills = below_ridge & ~below_sky
    def up(m, soft):
        a = cv2.resize(m.astype(np.float32), (STRIP_W, Y1 - Y0), interpolation=cv2.INTER_LINEAR)
        a = cv2.GaussianBlur(a, (0, 0), soft)
        return np.clip((a - 0.5) * 3 + 0.5, 0, 1)
    a2 = np.zeros((CH, STRIP_W), np.float32); a2[Y0:Y1] = up(below_sky, 1.2); a2[Y1:] = 1
    # pennants and their poles above the skyline stay on the city's plane (on the hills' they would drift off their
    # poles as the walk goes): red cloth, and thin structures standing on the skyline, at full resolution
    band_rgb = (np.clip(S[Y0:Y1, :, :3], 0, 1) * 255).astype(np.uint8)
    hsv = cv2.cvtColor(band_rgb, cv2.COLOR_RGB2HSV)
    red = (((hsv[..., 0] <= 12) | (hsv[..., 0] >= 172)) & (hsv[..., 1] > 90) & (hsv[..., 2] > 80)).astype(np.uint8)
    base = (a2[Y0:Y1] > 0.5).astype(np.uint8)
    above = cv2.dilate(base, np.ones((90, 3), np.uint8), anchor=(1, 0)) & (1 - base)    # 90 px above the skyline
    labf = cv2.cvtColor(band_rgb, cv2.COLOR_RGB2LAB).astype(np.float32)
    bg = cv2.medianBlur(band_rgb, 21)
    labb = cv2.cvtColor(bg, cv2.COLOR_RGB2LAB).astype(np.float32)
    diff = np.linalg.norm(labf - labb, axis=2)
    struct = ((diff > 14) & (above > 0)).astype(np.uint8)
    thin = struct & (1 - cv2.morphologyEx(struct, cv2.MORPH_OPEN, np.ones((7, 7), np.uint8)))
    cand = ((thin | cv2.dilate(red, np.ones((3, 3), np.uint8))) & above).astype(np.uint8)
    base_c = cv2.dilate(base, np.ones((11, 11), np.uint8))          # a pole may stand a few px above the deck's cap
    n_, lab_, _, _ = cv2.connectedComponentsWithStats(cand | base_c, 8)
    keep = np.unique(lab_[base_c > 0])
    poles = np.isin(lab_, keep[keep > 0]) & (cand > 0)
    a2[Y0:Y1] = np.maximum(a2[Y0:Y1], cv2.GaussianBlur(poles.astype(np.float32), (0, 0), 0.6))
    print(f"far: {int(poles.sum())} px of pennants and poles kept on the city's plane", flush=True)
    a1 = np.zeros((CH, STRIP_W), np.float32); a1[Y0:Y1] = up(below_ridge, 1.6); a1[Y1:] = 1
    # right of the domes the painting has no hills above the aqueduct's deck, only sky: there the hills plane starts
    # at the city's own top (the split's ridge line ran flat across the sky and left slabs of painted sky on this
    # plane, which slid over the real sky as pale blocks on the walk); eased in over 160 px
    top2 = np.where((a2 > 0.5).any(0), (a2 > 0.5).argmax(0), CH).astype(np.float32)
    top2 = cv2.erode(top2[None], np.ones((1, 25), np.uint8))[0]
    xs_ = np.arange(STRIP_W)
    right = np.clip((xs_ - 3100) / 160.0, 0, 1)
    rows_ = np.arange(CH)[:, None]
    above = (rows_ < top2[None, :] - 2).astype(np.float32)
    a1 = a1 * (1 - above * right[None, :])
    # the painted clouds are the sky plane's own paint (sky(): the strip's sky, clouds and all), so they do not ride
    # on the hills' plane too: two copies at 4 % and 12 % scroll would slide apart into a doubled cloud on the walk
    # L1 behind the city: the hills' own colours carried down into valley haze (seen only beside a tower as it slides)
    rgb = S[..., :3].copy()
    hm = np.zeros((CH, STRIP_W), np.float32); hm[Y0:Y1] = cv2.resize(hills.astype(np.float32), (STRIP_W, Y1 - Y0)) > 0.99
    num = cv2.GaussianBlur(rgb * hm[..., None], (0, 0), 40); den = cv2.GaussianBlur(hm, (0, 0), 40)[..., None]
    ext = num / np.maximum(den, 1e-4)
    hz = np.percentile(rgb[hm > 0], 70, axis=0) if hm.any() else np.array([0.82, 0.85, 0.9], np.float32)
    dist = cv2.distanceTransform((hm < 0.5).astype(np.uint8), cv2.DIST_L2, 5)
    t = np.clip(dist / 260.0, 0, 1)[..., None]
    valley = np.where(den > 0.02, ext, hz) * (1 - t * 0.6) + hz * t * 0.6
    rgb1 = np.where((hm > 0)[..., None], rgb, valley)
    blend = cv2.GaussianBlur(hm, (0, 0), 3)[..., None]                    # soft hand-over at the hills' foot
    rgb1 = rgb * blend + rgb1 * (1 - blend)
    # the pennants and poles now on the city's plane leave the hills' plane (else a ghost copy drifts behind them)
    pm = np.zeros((CH, STRIP_W), np.uint8); pm[Y0:Y1] = cv2.dilate(poles.astype(np.uint8), np.ones((7, 7), np.uint8))
    if pm.any():
        r8 = (np.clip(rgb1, 0, 1) * 255).astype(np.uint8)
        ys_, xs_ = np.nonzero(pm)
        y0_, y1_, x0_, x1_ = max(0, ys_.min() - 20), ys_.max() + 21, max(0, xs_.min() - 20), xs_.max() + 21
        r8[y0_:y1_, x0_:x1_] = cv2.inpaint(np.ascontiguousarray(r8[y0_:y1_, x0_:x1_]), pm[y0_:y1_, x0_:x1_], 6, cv2.INPAINT_TELEA)
        rgb1 = r8.astype(np.float32) / 255
    # rows no camera sees (below the plate): the last painted row carried down, so no filtering bleeds a dark edge
    rgb = rgb.copy(); rgb[Y1:] = rgb[Y1 - 1:Y1]; rgb[:Y0] = rgb[Y0:Y0 + 1]
    rgb1 = rgb1.copy(); rgb1[Y1:] = rgb1[Y1 - 1:Y1]; rgb1[:Y0] = rgb1[Y0:Y0 + 1]
    L1g = np.dstack([rgb1, a1]); L2g = np.dstack([rgb, a2])
    L1new, L2new = L1g[:, :CW].copy(), L2g[:, :CW].copy()
    L0g = sky(S, below_ridge, q)
    # the opening view's own pixels: exact, alpha and all
    _, seen, _, L1o, L2o = hero_far()
    sac2 = seen
    sac1 = seen & (NEAR_VIS * (1 - L2o[..., 3]) > 0.004)
    # inside the mountains' and the city's mass, the opening view's own pixels are baked whole: the plane takes the
    # colour that view shows there (the planes behind it composited in), fully opaque. That view is unchanged, and on
    # every other camera the plane moves as one painting instead of tearing at its old misty fringes and holes
    # (which only matched the old sky behind them). Above the ridge / skyline the originals stay as they were.
    L0o = rgba(FAR / "orig/L0.png")
    sky0 = L0o[..., :3] * L0o[..., 3:4] + L0g[:, :CW, :3] * (1 - L0o[..., 3:4])   # the old sky over the new (its torn end)
    comp01 = sky0 * (1 - L1o[..., 3:4]) + L1o[..., :3] * L1o[..., 3:4]
    comp012 = comp01 * (1 - L2o[..., 3:4]) + L2o[..., :3] * L2o[..., 3:4]
    for g, o, sac, nw, k, comp in ((L1g, L1o, sac1, L1new, "L1", comp01), (L2g, L2o, sac2, L2new, "L2", comp012)):
        part = g[:, :CW]
        mass = sac & (nw[..., 3] > 0.5)
        rest = sac & ~mass
        # outside the mass, what the opening view barely sees (under 40 %: behind a near plane's soft rim, a leaf)
        # takes the backdrop's own paint: there the old plane held near-house beams and mist that float on the walk
        vis = NEAR_VIS * ((1 - L2o[..., 3]) if k == "L1" else 1.0)
        keep_o = rest & (vis >= 0.4)
        part[keep_o] = o[keep_o]
        low = rest & (vis < 0.4)
        part[low] = nw[low]
        part[mass, :3] = comp[mass]; part[mass, 3] = 1.0
        # a near house's dark scrap the split left on a far plane, hidden in the opening view (only its edge leaks
        # through a near plane's soft rim): it would float free on the walk, so the backdrop's own paint goes there
        im8 = (np.clip(part, 0, 1) * 255).astype(np.uint8)
        labl = cv2.cvtColor(np.ascontiguousarray(im8[..., :3]), cv2.COLOR_RGB2LAB)[..., 0].astype(np.float32) / 2.55
        hsv_ = cv2.cvtColor(np.ascontiguousarray(im8[..., :3]), cv2.COLOR_RGB2HSV)
        green = (hsv_[..., 0] >= 22) & (hsv_[..., 0] <= 95) & (hsv_[..., 1] > 25)
        dk = cv2.morphologyEx(((im8[..., 3] > 200) & (labl < 45) & ~green & sac).astype(np.uint8), cv2.MORPH_CLOSE,
                              np.ones((5, 5), np.uint8))
        n_, lab_, st_, _ = cv2.connectedComponentsWithStats(dk, 8)
        gone = 0
        for i in range(1, n_):
            if st_[i, 4] < 150:
                continue
            cm = lab_ == i
            if float(NEAR_VIS[cm].mean()) < 0.1:
                cmd = cv2.dilate(cm.astype(np.uint8), np.ones((7, 7), np.uint8)).astype(bool)
                part[cmd] = nw[cmd]; gone += 1
        if gone:
            print(f"far: {gone} hidden near-house scrap(s) on {k} replaced by the backdrop's paint", flush=True)
    Image.fromarray((cls * 120).astype(np.uint8)).save(FAR / "classes_view.png")
    return L0g, L1g, L2g, sac1, sac2


def sky(S=None, below_ridge=None, q=4):
    """The sky plane (L0): every pixel the opening view shows of it exactly; everywhere else a smooth field of the
    sky's own clear colours (the opening view's clear sky and the panorama's, clouds left out), so no painted chunk's
    seam, no block of another sky and no flat grey field can slide into view on the walk. The clouds that move are the
    drifting deck (tools/art/sky_clouds.py strip_clouds -> Runtime SkyDrift), in front of this plane. Solid everywhere:
    a soft pixel the opening view shows takes its colour over the camera's clear colour (what that view showed)."""
    import sky_clouds as sc
    _, seen, _, L1, L2 = hero_far()
    L0 = rgba(FAR / "orig/L0.png")
    vis = seen & (NEAR_VIS * (1 - L1[..., 3]) * (1 - L2[..., 3]) > 0.004)
    if S is None:
        S = strip("full")
    rgb = S[..., :3].copy()
    clearc = np.array([0.78, 0.84, 0.9], np.float32)
    v0 = L0[..., :3] * L0[..., 3:4] + clearc * (1 - L0[..., 3:4])
    rgb[:, :CW][vis] = v0[vis]
    rgb[:Y0] = rgb[Y0:Y0 + 1]; rgb[Y1:] = rgb[Y1 - 1:Y1]
    lb = sc.lab(rgb); Ls, Bs = lb[..., 0], lb[..., 2]
    tex = sc.texture(Ls)
    clear = (Bs < -4) & (Ls > 62) & (tex < 2.0)
    clear[:Y0] = False
    if below_ridge is not None:                              # land never counts as sky
        land = np.zeros_like(clear); land[Y0:Y1] = cv2.resize(below_ridge.astype(np.uint8), (STRIP_W, Y1 - Y0), interpolation=cv2.INTER_NEAREST) > 0
        clear &= ~land
    field = sc.local_base(rgb, clear, sigma=90)
    field[:Y0] = field[Y0:Y0 + 1]
    g = np.zeros((CH, STRIP_W, 4), np.float32); g[..., 3] = 1
    # how much of each pixel the opening view really shows (through the hills, the city and the near planes): exact
    # where it shows a real share, the field where it showed almost nothing (the split left blocks and bars there
    # that the walk uncovered), a smooth ramp between and a 16 px easing into the field
    share = (NEAR_VIS * (1 - L1[..., 3]) * (1 - L2[..., 3])) * seen
    wv = np.zeros((CH, STRIP_W), np.float32)
    x = np.clip((share - 0.02) / 0.23, 0, 1); wv[:, :CW] = x * x * (3 - 2 * x)
    wv = np.maximum(wv, np.clip(1 - cv2.distanceTransform((wv < 0.999).astype(np.uint8), cv2.DIST_L2, 5) / 16.0, 0, 1) * (wv > 0))
    src = np.zeros((CH, STRIP_W, 3), np.float32); src[:, :CW] = v0
    g[..., :3] = src * wv[..., None] + field * (1 - wv[..., None])
    return g


def canvases():
    """{(panel, plane): (rgba uint8 canvas, normal uint8 canvas)}: Panel 1 = strip[0:3948], Panel 2 = strip[3488:7436]
    (alpha ramping in over 3600-3800, under Panel 1's own copy), Panel 3 = empty (never on screen)."""
    sys_path = str(Path(__file__).resolve().parent)
    import sys
    if sys_path not in sys.path:
        sys.path.insert(0, sys_path)
    import hero_frame as hf
    L0g, L1g, L2g, sac1, sac2 = build_planes()
    out = {}
    _, seen, _, L1o, L2o = hero_far()
    sac0 = seen & (NEAR_VIS * (1 - L1o[..., 3]) * (1 - L2o[..., 3]) > 0.004)
    n0o = np.asarray(Image.open(FAR / "orig/L0_n.png").convert("RGBA"))
    c0 = (np.clip(L0g[:, :CW], 0, 1) * 255 + 0.5).astype(np.uint8)
    n0 = hf.normal_map(np.ascontiguousarray(c0[..., :3]), np.ones((CH, CW), np.float32))
    n0[sac0] = n0o[sac0]
    out[(1, "L0")] = (c0, n0)
    for pn in (2, 3, 4, 5):                                  # Panel 1's sky now covers the whole walk
        out[(pn, "L0")] = (np.zeros((CH, CW, 4), np.uint8), np.zeros((CH, CW, 4), np.uint8))
    for k, g, sac in (("L1", L1g, sac1), ("L2", L2g, sac2)):
        on = ROOT / "ArtDirection/hero_frame" / f"{k}_n.png"                  # the shipped normals, exactly
        n1o = np.asarray(Image.open(on).convert("RGBA")) if on.exists() else None
        for panel, gx0 in ((1, 0), (2, P2_OX)):
            c = np.zeros((CH, CW, 4), np.float32)
            w = min(CW, STRIP_W - gx0)
            c[:, :w] = g[:, gx0:gx0 + w]
            if panel == 2:
                ramp = np.clip((np.arange(CW) + gx0 - 3600) / 200.0, 0, 1)
                c[..., 3] *= ramp[None, :]
            c8 = (np.clip(c, 0, 1) * 255 + 0.5).astype(np.uint8)
            n8 = hf.normal_map(np.ascontiguousarray(c8[..., :3]), c[..., 3])
            if panel == 1 and n1o is not None:
                n8[sac] = n1o[sac]
            out[(panel, k)] = (c8, n8)
        for pn in (3, 4, 5):                                 # never on screen: Panels 1-2's planes cover the walk
            out[(pn, k)] = (np.zeros((CH, CW, 4), np.uint8), np.zeros((CH, CW, 4), np.uint8))
    return out


# Near-plane gaps that held far paint or LaMa fog (panel canvas px, painted size): Panel 2's alley right of the
# carpenter (the porter's fog and a hazy copy of the far aqueduct), Panel 3's far-aqueduct piece over the stairs.
# Inside a box only what reads as far (classifier trained on Panel 1's real planes) opens; KEEP boxes never do.
GAPS = {2: {"open": [(2440, 540, 2690, 1500), (2690, 540, 2870, 1060)], "keep": [(2690, 1060, 2870, 1500)]},
        3: {"open": [(2760, 300, 3260, 700)], "keep": []}}
_NEARFAR = None


def _near_far():
    """Random forest: near (Panel 1's L4) vs far (its far planes as the opening view sees them)."""
    global _NEARFAR
    if _NEARFAR is None:
        from sklearn.ensemble import RandomForestClassifier
        q = 4
        comp, seen, _, L1, L2 = hero_far()
        L4 = rgba(WK / "HeroFrame_L4.png")
        img = comp * (1 - L4[..., 3:4]) + L4[..., :3] * L4[..., 3:4]
        lab = np.full(seen.shape, -1, np.int8)
        lab[L4[..., 3] > 0.95] = 1
        lab[seen & (L4[..., 3] < 0.05) & (np.maximum(L1[..., 3], L2[..., 3]) > 0.9)] = 0
        sm = cv2.resize(np.clip(img, 0, 1), (CW // q, CH // q), interpolation=cv2.INTER_AREA)
        F = _feats((sm * 255).astype(np.uint8))[..., :-1]
        ls = cv2.resize(lab.astype(np.float32), (F.shape[1], F.shape[0]), interpolation=cv2.INTER_NEAREST).astype(np.int8)
        ls = cv2.erode((ls + 1).astype(np.uint8), np.ones((3, 3), np.uint8)).astype(np.int8) - 1
        rng = np.random.default_rng(1); X, Y = [], []
        for c in (0, 1):
            idx = np.argwhere(ls == c); idx = idx[rng.choice(len(idx), min(20000, len(idx)), replace=False)]
            X.append(F[idx[:, 0], idx[:, 1]]); Y.append(np.full(len(idx), c))
        _NEARFAR = RandomForestClassifier(n_estimators=80, max_depth=16, min_samples_leaf=6, n_jobs=-1,
                                          random_state=1).fit(np.concatenate(X), np.concatenate(Y))
    return _NEARFAR


def open_gaps(a, panel):
    """a: a near plane (RGBA uint8, painted size). Returns it with the far / fog paint inside the GAPS boxes opened
    (alpha to 0, 3 px soft), so the far backdrop shows there; and the opened mask."""
    g = GAPS.get(panel)
    opened = np.zeros(a.shape[:2], np.float32)
    if not g or not (FAR / "strip_full.png").exists():
        return a, opened
    q = 4
    rf = _near_far()
    sm = cv2.resize(a.astype(np.float32) / 255, (a.shape[1] // q, a.shape[0] // q), interpolation=cv2.INTER_AREA)
    F = _feats((np.clip(sm[..., :3], 0, 1) * 255).astype(np.uint8))[..., :-1]
    pf = rf.predict_proba(F.reshape(-1, F.shape[2]))[:, 0].reshape(F.shape[:2]).astype(np.float32)
    pf = cv2.GaussianBlur(pf, (0, 0), 1.2)
    far = cv2.resize(pf, (a.shape[1], a.shape[0]), interpolation=cv2.INTER_LINEAR) > 0.45
    box = np.zeros(a.shape[:2], bool)
    for x0, y0, x1, y1 in g["open"]:
        box[y0:y1, x0:x1] = True
    for x0, y0, x1, y1 in g["keep"]:
        box[y0:y1, x0:x1] = False
    m = (far & box).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
    m = np.isin(lab, [i for i in range(1, n) if st[i, 4] >= 1500]).astype(np.float32)
    opened = np.clip(cv2.GaussianBlur(m, (0, 0), 1.5) * 1.5, 0, 1) * box
    out = a.copy()
    out[..., 3] = (a[..., 3].astype(np.float32) * (1 - opened) + 0.5).astype(np.uint8)
    return out, opened


ALLEY_P2 = (2250, 800)                       # in_alley_p2.png's corner on Panel 2's L4 canvas (painted size)


def place_alley(painting):
    """Panel 2's alley (where the porter stood; LaMa had left a flat pale smear): the repaint from the owner's ChatGPT
    thread, registered onto in_alley_p2.png on everything outside the hole, tone-matched on a ring round it, written
    as an RGBA patch on Panel 2's L4 canvas (ArtDirection/far/alley_p2_patch.png; living_extras lays it in)."""
    inp = np.asarray(Image.open(FAR / "in_alley_p2.png").convert("RGB")).astype(np.float32) / 255
    zone = np.load(FAR / "in_alley_p2_zone.npy")
    H, W = inp.shape[:2]
    p0 = np.asarray(Image.open(painting).convert("RGB")).astype(np.float32) / 255
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_CUBIC)
    A, n_in = register(big, inp, ~cv2.dilate(zone.astype(np.uint8), np.ones((25, 25), np.uint8)).astype(bool))
    reg = cv2.warpAffine(big, A, (W, H), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    ring = cv2.dilate(zone.astype(np.uint8), np.ones((61, 61), np.uint8)).astype(bool) & ~zone
    for c in range(3):
        mi, si = inp[..., c][ring].mean(), inp[..., c][ring].std() + 1e-4
        mo, so = reg[..., c][ring].mean(), reg[..., c][ring].std() + 1e-4
        reg[..., c] = (reg[..., c] - mo) * (si / so) + mi
    reg = np.clip(reg, 0, 1)
    err = float(np.abs(reg - inp)[ring].mean() * 255)
    # the whole alley block is the painting's (the white house, its eave and plants, the alley wall and steps): only
    # its NEAR paint is kept; its sky and distant city through the alley open onto the real far backdrop
    block = np.zeros((H, W), bool); block[180:697, 206:600] = True
    rf = _near_far(); q = 4
    sm = cv2.resize(reg, (W // q, H // q), interpolation=cv2.INTER_AREA)
    F = _feats((sm * 255).astype(np.uint8))[..., :-1]
    pn = rf.predict_proba(F.reshape(-1, F.shape[2]))[:, 1].reshape(F.shape[:2]).astype(np.float32)
    near = cv2.resize(cv2.GaussianBlur(pn, (0, 0), 1.0), (W, H), interpolation=cv2.INTER_LINEAR) > 0.5
    near = cv2.morphologyEx((near & block).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(near, 8)
    near = np.isin(lab, [i for i in range(1, n) if st[i, 4] >= 800 and st[i, 1] + st[i, 3] >= 640])   # standing on the street
    near = cv2.morphologyEx(near.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8)).astype(bool)
    near |= zone & (np.arange(H)[:, None] > 600)                                              # the steps' foot always
    alpha = cv2.GaussianBlur(near.astype(np.float32), (0, 0), 1.1) * block
    clear = cv2.GaussianBlur(block.astype(np.float32), (0, 0), 1.1)
    L4 = Image.open(ROOT / "ArtDirection/work/pad4/Panel2/L4.png")
    canvas = np.zeros((L4.size[1], L4.size[0], 4), np.float32)
    cl = np.zeros((L4.size[1], L4.size[0]), np.float32)
    x0, y0 = ALLEY_P2
    canvas[y0:y0 + H, x0:x0 + W, :3] = reg; canvas[y0:y0 + H, x0:x0 + W, 3] = alpha
    cl[y0:y0 + H, x0:x0 + W] = clear
    Image.fromarray((canvas * 255 + 0.5).astype(np.uint8), "RGBA").save(FAR / "alley_p2_patch.png")
    Image.fromarray((cl * 255 + 0.5).astype(np.uint8), "L").save(FAR / "alley_p2_clear.png")
    under = inp * (1 - clear[..., None]) + np.array([1.0, 0, 1.0]) * clear[..., None]         # magenta = far backdrop
    chk = under * (1 - alpha[..., None]) + reg * alpha[..., None]
    Image.fromarray((chk * 255).astype(np.uint8)).save(FAR / "alley_p2_check.png")
    print(f"alley: {n_in} SIFT inliers, scale {A[0, 0]:.3f}, shift ({A[0, 2]:.0f}, {A[1, 2]:.0f}); ring error {err:.1f}/255; "
          f"patch {int((alpha > 0.5).sum())} px -> {FAR / 'alley_p2_patch.png'}")


def viewer(extra=None):
    """tools/qa/plane_view with the new far planes (and any extra {(panel, plane): rgba uint8} at painted size) put
    in its cache in place of the live files."""
    sys.path.insert(0, str(ROOT / "tools/qa"))
    import plane_view as pv
    cv = {k: v[0] for k, v in canvases().items()}
    cv.update(extra or {})
    side = json.loads((ART / "pad4.json").read_text()) if (ART / "pad4.json").exists() else {}
    for (panel, k), c8 in cv.items():
        d = ART if panel == 1 else ART / f"Panel{panel}"
        a = c8.astype(np.float32) / 255
        if side.get("scale", 1.0) != 1.0:
            pad = np.zeros((2176, 4352, 4), np.float32); pad[2176 - a.shape[0]:, :a.shape[1]] = a   # pad4: right + top
            a = cv2.resize(pad, (4096, 2048), interpolation=cv2.INTER_AREA)
        pv._cache[d / f"{k}.png"] = a
    return pv


def preview(out_png, cams=(7.614, 11, 14.9, 18, 21.2, 25, 29.0, 33, 37.0), extra=None):
    """Offline walk sheet of the new far planes (+ the real near planes) before anything is written."""
    pv = viewer(extra)
    tiles = []
    for c in cams:
        im = pv.render(c, w=800).copy(); cv2.putText(im, f"cam {c}", (8, 26), 0, 0.8, (255, 0, 0), 2); tiles.append(im)
    while len(tiles) % 3:
        tiles.append(np.zeros_like(tiles[0]))
    rows = [np.concatenate(tiles[i:i + 3], 1) for i in range(0, len(tiles), 3)]
    Image.fromarray(np.concatenate(rows, 0)).save(out_png, quality=85)
    print("preview", out_png)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    a1 = sub.add_parser("input"); a1.add_argument("which", choices=list(CHUNKS)); a1.add_argument("--kind", default="full")
    a2 = sub.add_parser("place"); a2.add_argument("which", choices=list(CHUNKS)); a2.add_argument("painting"); a2.add_argument("--kind", default="full")
    sub.add_parser("preview")
    a3 = sub.add_parser("alley"); a3.add_argument("painting")
    args = ap.parse_args()
    if args.cmd == "input":
        make_input(args.which, args.kind)
    elif args.cmd == "place":
        place(args.which, args.painting, args.kind)
    elif args.cmd == "alley":
        place_alley(args.painting)
    elif args.cmd == "preview":
        preview(FAR / "walk_preview.jpg")
