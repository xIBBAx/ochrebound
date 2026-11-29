"""Mends for the far planes where the High Parapet shows what the street always hid (owner, 28 Nov 2026: "EVERY OBJECT
INSIDE THIS WORLD SHOULD BE FILLED STRICTLY"; later the same day: "show everything completely, nothing should be cut").

From the parapet the camera has risen 4 m, so the far planes show parts the street's roofs always covered: holes in the
hills' plate under Orom-Bael (it was never painted there: a pale torn strip, two discs, pale flecks through the arches),
the aqueduct's deck torn where the King was matted out of the plate, and Ashkar-Dun's eastern ridge (the Scar), a flat,
see-through grey slope.

The owner's ChatGPT (thread "Repaint Lower Scene", GPT-6.2, thinking High) repainted the finished view WITH ALL FOUR
GIANTS HIDDEN (ArtDirection/vista/far_final_R4_nogiants.png; um/s11/far_ref.cs: rise 4, tilt 0.726, camera 43.44 /
3.806867), registered with a full affine (SIFT + RANSAC, < 3 px).

v3 (28 Nov, session 8a912b85), after the live check showed v2's patches torn (masks taken from wherever the repaint
differed: shredded hulls, a rectangular hole leaving the grey slab, smeared Telea fills): every patch's cover is the
defect itself, never a difference mask, and its colour is only that plane's own land:

  ashkar_ridge      Plane Titan (Ashkar-Dun)  order -87  cover = the Scar's own coverage (its alpha, measured from its
                    render), the whole Scar, so it reads painted from every street position too; over the Scar (-88)
                    and the Titan's hidden body (-89), under the sky-ships (L1, -85), which sail on above it
  hills_under_orom  Plane Titan (F 0.88 = the hills')  order -90  cover = the hills' plate's own holes below its skyline
                    (grown 10 px, feathered), behind Orom-Bael (-89), the palace (-88), the city (L2) and the King
  king_deck         Plane L2  order -78  cover = one solid deck band, from the coping's fitted line down the deck's own
                    measured depth, feathered at its ends, in front of the King's waist

What belongs to other planes is taken out of a patch's colour before it is cut: the city's stone (aqueduct, tower,
roofs; grown and closed into a hull so LaMa never sees an arch-shaped hole), the sky-ships' hulls (live sprites; the
repaint copied them) and anything outside the repaint; those holes are repainted by LaMa (plate_layers.lama_tiled) over
a push-pull context of the patch's own land (hero_frame.pushpull), so no frozen copy of anything live or nearer can
ever show, whatever the parallax.

Colour: per plane the render pipeline is measured (the plane rendered alone vs its own texture: affine RGB fit) and the
patch colours are taken back through its inverse, so after the game renders them they land on the repaint.

    ~/.venvs/ochrebound/bin/python -I tools/art/vista_far_mend.py
"""
from __future__ import annotations

import json
from pathlib import Path

import cv2
import numpy as np

ROOT = Path("/mnt/d/ochrebound")
VISTA = ROOT / "ArtDirection/vista"
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
LIVE = VISTA / "far_final_R4_nogiants.png"
# the giants-free repaint with the two sailing ships painted out too (same thread, 28 Nov: "remove the two sailing ships
# ... and paint what is behind them"), so the ridge behind them is painted rock, not a fill
PAINT = VISTA / "chatgpt_far_mend_noships_v1.png"
PAINT_X4 = VISTA / "chatgpt_far_mend_noships_v1_x4.png"
L2STONE = VISTA / "far_final_R4_L2stone.png"
SCAR = VISTA / "far_final_R4_scar.png"
GIANTS = VISTA / "far_final_R4_giants.png"        # the four giants alone (far_ref, everything else cleared)
OUT = ART / "vista"
RENDER = {"rise": 4.0, "tilt": 0.726, "camera_x": 43.44, "camera_y": 3.806867, "ortho": 3.806867, "px": [3840, 1218]}
# colour calibration per plate: (render of that plate alone at the finished crane, its texture, its world bounds there:
# x0, y0, x1, y1 as the editor reports them at k = 1, um/s12_planes.cs)
CAL = {
    "L0": (VISTA / "far_final_R4_L0only.png", ART / "L0.png", (33.53, -0.29, 52.21, 9.05)),
    "L1": (VISTA / "far_final_R4_L1only.png", ART / "L1.png", (30.67, -0.61, 49.35, 8.73)),
    "L2": (L2STONE, ART / "L2.png", (26.37, -1.09, 45.05, 8.25)),
}
# the sky-ships (L1 "Plate ship_big/_small") are live sprites that sail on above every patch; the repaint no longer
# carries copies of them, so no hull is cut for them (the list stays for a repaint that would)
SHIPS: list[tuple[int, int, int, int]] = []
UP = 2                         # patch density: twice the render's (render 160 px/m -> 320 px/m)
GROW = 16                      # render px the city's stone is grown by before it is taken out of a patch's colour
HULL = 41                      # closing kernel (render px) that turns the stone's arches into one hull for LaMa
ARCH_VIEW = 90                 # render px under the deck's soffit searched for the hills' plate's scraps


def covered(path: Path) -> np.ndarray:
    """A far_ref render cleared to magenta: True where the kept renderers drew."""
    im = cv2.imread(str(path)).astype(np.float32)
    return np.linalg.norm(im - np.array([255, 0, 255], np.float32), axis=2) > 90


def coverage(path: Path) -> np.ndarray:
    """A far_ref render cleared to magenta -> the kept renderers' alpha (0..1): C = a S + (1 - a) M; the magenta excess
    min(B, R) - G is the graded clear's own value on the background (measured: ~0.93, the clear goes through the grade
    too) and the plate's own small chroma where it is opaque."""
    im = cv2.imread(str(path)).astype(np.float32) / 255
    v = np.minimum(im[..., 0], im[..., 2]) - im[..., 1]
    cov = covered(path)
    bg = float(np.median(v[~cov])); c = float(np.median(v[cov & (v < 0.25)]))
    a = np.clip((bg - v) / max(1e-3, bg - c), 0, 1)
    a[~cv2.dilate(cov.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)] = 0
    print(f"coverage {path.name}: clear {bg:.3f}, plate {c:.3f}")
    return a


def calibration(name: str):
    """Affine RGB map plate -> rendered (3x3 + offset), fitted where the plate is opaque, and its inverse."""
    rpath, tpath, (x0, y0, x1, y1) = CAL[name]
    R = cv2.cvtColor(cv2.imread(str(rpath)), cv2.COLOR_BGR2RGB).astype(np.float32) / 255
    T = cv2.cvtColor(cv2.imread(str(tpath), cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA).astype(np.float32) / 255
    H, W = R.shape[:2]; ppm = H / (2 * RENDER["ortho"])
    ry, rx = np.mgrid[0:H, 0:W]
    wx = RENDER["camera_x"] + (rx + 0.5 - W / 2) / ppm; wy = RENDER["camera_y"] + (H / 2 - ry - 0.5) / ppm
    tx = ((wx - x0) / (x1 - x0) * T.shape[1]).astype(int); ty = ((y1 - wy) / (y1 - y0) * T.shape[0]).astype(int)
    ok = (tx >= 0) & (tx < T.shape[1]) & (ty >= 0) & (ty < T.shape[0])
    tex = np.zeros_like(R); al = np.zeros(R.shape[:2], np.float32)
    tex[ok] = T[ty[ok], tx[ok], :3]; al[ok] = T[ty[ok], tx[ok], 3]
    sel = ok & (np.linalg.norm(R - np.array([1, 0, 1], np.float32), axis=2) > 0.4)
    sel &= cv2.erode((al > 0.98).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    a = cv2.GaussianBlur(tex, (0, 0), 1.5)[sel]; b = cv2.GaussianBlur(R, (0, 0), 1.5)[sel]
    X = np.c_[a, np.ones(len(a))]
    M = np.linalg.lstsq(X, b, rcond=None)[0]                     # rendered = plate @ M[:3] + M[3]
    rms = np.sqrt(((X @ M - b) ** 2).mean()); rms0 = np.sqrt(((a - b) ** 2).mean())
    print(f"calibration {name}: {len(a)} px, rms {rms * 255:.2f}/255 (identity {rms0 * 255:.2f}/255)")
    A, t = M[:3], M[3]; Ai = np.linalg.inv(A)
    return lambda rgb: np.clip((rgb - t) @ Ai, 0, 1)


def deck_line(stone: np.ndarray, x0: int, x1: int, y0: int, y1: int):
    """The deck's top line across the window (a straight line fitted robustly through the top of the city's stone where
    the deck is whole) and the deck's depth (median run of stone under that line on the whole columns)."""
    xs, ys = [], []
    for x in range(x0, x1):
        col = stone[y0 - 40:y1, x]
        run = np.convolve(col.astype(np.float32), np.ones(8), "valid") >= 8      # 8 stone rows in a row: the deck
        idx = np.nonzero(run)[0]
        if len(idx):
            xs.append(x); ys.append(y0 - 40 + idx[0])
    xs, ys = np.array(xs, np.float32), np.array(ys, np.float32)
    best = None
    rng = np.random.default_rng(3)
    for _ in range(400):                                            # RANSAC: the tear's columns are outliers
        i, j = rng.choice(len(xs), 2, replace=False)
        if xs[i] == xs[j]:
            continue
        k = (ys[j] - ys[i]) / (xs[j] - xs[i]); c = ys[i] - k * xs[i]
        inl = np.abs(ys - (k * xs + c)) < 2.0
        if best is None or inl.sum() > best[0].sum():
            best = (inl, k, c)
    inl = best[0]
    k, c = np.polyfit(xs[inl], ys[inl], 1)
    line = k * np.arange(x0, x1) + c
    depths = []
    for x, y in zip(xs[inl].astype(int), (k * xs[inl] + c)):
        col = stone[int(round(y)) + 2:int(round(y)) + 160, x]
        empty = np.convolve((~col).astype(np.float32), np.ones(4), "valid") >= 4     # a real opening, not a mortar joint
        idx = np.nonzero(empty)[0]
        if len(idx):
            depths.append(idx[0] + 2)
    depth = float(np.percentile(depths, 30)) if depths else 30.0     # arch crowns: the shallower columns
    print(f"deck line: y = {k:.4f} x + {c:.1f} ({int(inl.sum())} of {len(xs)} columns on it), depth {depth:.1f} px")
    return line, depth


def below_top(cov: np.ndarray) -> np.ndarray:
    """True under each column's first covered row (a plane's own skyline)."""
    has = cov.any(0)
    top = np.where(has, cov.argmax(0), cov.shape[0])
    return np.arange(cov.shape[0])[:, None] >= top[None, :]


def main() -> None:
    import sys
    sys.path.insert(0, str(Path(__file__).parent))
    import plate_layers as pl
    from hero_frame import pushpull
    live = cv2.imread(str(LIVE)); paint = cv2.imread(str(PAINT)); big = cv2.imread(str(PAINT_X4))
    assert live is not None and paint is not None and big is not None
    H, W = live.shape[:2]
    s = W / paint.shape[1]
    a2 = cv2.resize(paint, (W, int(round(paint.shape[0] * s))), interpolation=cv2.INTER_CUBIC)
    g1, g2 = (cv2.cvtColor(x, cv2.COLOR_BGR2GRAY) for x in (a2, live))
    sift = cv2.SIFT_create(12000)
    k1, d1 = sift.detectAndCompute(g1, None); k2, d2 = sift.detectAndCompute(g2, None)
    good = [m for m, n in cv2.BFMatcher().knnMatch(d1, d2, k=2) if m.distance < 0.75 * n.distance]
    src = np.float32([k1[m.queryIdx].pt for m in good]); dst = np.float32([k2[m.trainIdx].pt for m in good])
    M, inl = cv2.estimateAffine2D(src, dst, method=cv2.RANSAC, ransacReprojThreshold=4.0)
    res = np.hypot(*(cv2.transform(src[None], M)[0] - dst).T)[inl[:, 0] == 1]
    print(f"registered: {int(inl.sum())} inliers of {len(good)}, x scale {np.hypot(M[0, 0], M[1, 0]):.4f},"
          f" y scale {np.hypot(M[0, 1], M[1, 1]):.4f}, shift ({M[0, 2]:.1f}, {M[1, 2]:.1f}), residual median {np.median(res):.2f} px")
    assert int(inl.sum()) >= 100 and np.median(res) < 3.0, "the repaint no longer agrees with the render"
    M2 = M.copy(); M2[:, :2] *= s                                  # paint px -> render px
    k = big.shape[1] / paint.shape[1]
    Minv = np.vstack([cv2.invertAffineTransform(M2), [0, 0, 1]])
    ppm = H / (2 * RENDER["ortho"])
    cal = {n: calibration(n) for n in CAL}
    stone = covered(L2STONE)
    grown = cv2.dilate(stone.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * GROW + 1, 2 * GROW + 1)))
    hull = cv2.morphologyEx(grown, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (HULL, HULL))) > 0
    valid = cv2.warpAffine(np.full(paint.shape[:2], 255, np.uint8), M2, (W, H), flags=cv2.INTER_NEAREST,
                           borderMode=cv2.BORDER_CONSTANT, borderValue=0) > 0
    valid = cv2.erode(valid.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    ships = np.zeros((H, W), bool)
    for (sx0, sy0, sx1, sy1) in SHIPS:
        ships[max(0, sy0 - 24):sy1 + 24, max(0, sx0 - 24):sx1 + 24] = True
    scar_a = coverage(SCAR)
    # the hills' plate under Orom-Bael was left as a flat pale wash (never painted): flat (local deviation < 2.5/255),
    # pale, under the hills' own textured skyline
    l1img = cv2.cvtColor(cv2.imread(str(CAL["L1"][0])), cv2.COLOR_BGR2GRAY).astype(np.float32)
    mu = cv2.blur(l1img, (9, 9)); sd = np.sqrt(np.maximum(cv2.blur(l1img * l1img, (9, 9)) - mu * mu, 0))
    textured = cv2.morphologyEx((sd > 6.0).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)) > 0
    flat = (sd < 2.5) & (mu > 175) & covered(CAL["L1"][0])
    flat = cv2.morphologyEx(flat.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    flat = cv2.morphologyEx(flat, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (17, 17)))   # haze inside
    l1_holes = below_top(textured) & (flat > 0)                     # the painted hills (thin flat bits) never qualifies

    def bbox(m, pad):
        ys, xs = np.nonzero(m)
        return max(0, xs.min() - pad), max(0, ys.min() - pad), min(W, xs.max() + pad + 1), min(H, ys.max() + pad + 1)

    # name -> (cover in render px (float 0..1), plane, order, calibration plate, take the city's stone out?)
    PATCHES = {}
    yy = np.arange(H)[:, None].astype(np.float32)

    def above_deck(xa, xb, ya, yb):
        """1 above the aqueduct deck's measured line (plus 60 % of its depth, inside the stone), 0 below, per column of
        [xa, xb): a far patch ends inside the deck, so the arches keep the view they always had (a fill under the whole
        aqueduct shows through its arches as murk), and the seam is hidden by the stone."""
        ln, dp = deck_line(stone, xa, xb, ya, yb)
        cut = np.full(W, np.inf, np.float32); cut[xa:xb] = ln + 0.6 * dp
        return np.clip((cut[None, :] - yy) / 4.0 + 0.5, 0, 1)
    cov = scar_a * (scar_a > 0.02) * above_deck(2040, 2600, 130, 330)
    PATCHES["ashkar_ridge"] = (cov, "Plane Titan (Ashkar-Dun)", -87, "L1", True)
    # the repaint's own mountain line dips into a saddle below the Scar's flat top (under Ashkar-Dun's chin), so inside
    # the Scar's cover it carries painted sky: that sky is rock in the patch (repainted from the rock alone), never a lens
    warp = cv2.warpAffine(paint, M2, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    hsv = cv2.cvtColor(warp, cv2.COLOR_BGR2HSV).astype(np.float32)
    skyish = (hsv[..., 2] > 185) & (hsv[..., 1] < 90) & (warp[..., 0].astype(np.int16) > warp[..., 2].astype(np.int16) + 8)
    skyish = cv2.morphologyEx(skyish.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    inside = (skyish > 0) & (cov > 0.02)
    n_i, lab_i, st_i, _ = cv2.connectedComponentsWithStats(inside.astype(np.uint8))
    scov_ = covered(SCAR); top_ = np.where(scov_.any(0), scov_.argmax(0), H)
    rim = (yy >= top_[None, :]) & (yy < top_[None, :] + 4)                   # the Scar's own top line
    repaint_sky = np.zeros((H, W), bool)
    for i in np.unique(lab_i[rim & inside]):                               # the saddle's sky reaches down from the top
        if i and st_i[i, cv2.CC_STAT_AREA] >= 60:                          # line; the misty valley at the foot never does
            repaint_sky |= lab_i == i
    print(f"ridge: {int(repaint_sky.sum())} render px of the repaint's sky inside the Scar's cover, repainted as rock")
    EXTRA_HOLES = {"ashkar_ridge": cv2.dilate(repaint_sky.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0}
    hw = np.zeros((H, W), bool); hw[120:420, 260:1880] = True
    hm = cv2.dilate((l1_holes & hw).astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (21, 21)))
    n, lab, st, _ = cv2.connectedComponentsWithStats(hm)
    keep = np.zeros_like(hm)
    for i in range(1, n):
        if st[i, cv2.CC_STAT_AREA] >= 20000:                       # the strip itself, not haze specks
            keep[lab == i] = 1
    # 29 Nov 2026 (Stage B, the dark straight-edged slab right of Orom-Bael's head, gone with the mends off): below_top()
    # starts a column's "below the skyline" at its first textured row, a cloud's as well as the ridge's, so whole columns
    # of flat pale SKY under a cloud passed as the hills' holes and the patch painted the repaint's own sky there (bluer
    # and darker than the live sky plane). The repaint's open air (sky- or cloud-coloured, 4-connected to the top of the
    # frame) is never the hills: it leaves the cover, and the live sky shows there as it does with the mends off.
    airy = ((hsv[..., 2] > 185) & (hsv[..., 1] < 90) & (warp[..., 0].astype(np.int16) > warp[..., 2].astype(np.int16) + 8)) \
        | ((hsv[..., 2] > 200) & (hsv[..., 1] < 70))
    airy = cv2.morphologyEx(airy.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n_a, lab_a, _, _ = cv2.connectedComponentsWithStats(airy, connectivity=4)
    tops = np.unique(lab_a[0:3, :]); tops = tops[tops > 0]
    open_air = np.isin(lab_a, tops)
    keep = keep.astype(bool) & ~cv2.dilate(open_air.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    print(f"hills: {int((open_air & (hm > 0)).sum())} render px of the repaint's open air taken out of the hills' cover")
    hills = cv2.GaussianBlur(keep.astype(np.float32), (0, 0), 3.0) * above_deck(420, 1860, 200, 400)
    PATCHES["hills_under_orom"] = (hills, "Plane Titan", -90, "L1", True)
    # Through the arches' upper halves the hills' plate still carries hard-edged scraps (ghost shapes of the aqueduct left
    # in it, pale blue on its pale wash). Only those shapes are covered, in the wash's own colour (push-pull of the flat
    # wash around them): what shows through the arches stays the plate's own view. A scrap is a non-flat island in the
    # band under the deck's soffit that does not reach the band's lower edge (the distant hills there do).
    ln, dp = deck_line(stone, 420, 1860, 200, 400)
    soffit = np.full(W, np.inf, np.float32); soffit[420:1860] = ln + dp
    band_t = (yy > soffit[None, :] - 4) & (yy < soffit[None, :] + ARCH_VIEW)
    nonflat = band_t & ~((sd < 2.5) & (mu > 175)) & ~stone
    n, lab, st, _ = cv2.connectedComponentsWithStats(nonflat.astype(np.uint8))
    bottom_touch = np.zeros(n, bool)
    edge = band_t & ~np.roll(band_t, -1, axis=0)
    bottom_touch[np.unique(lab[edge & nonflat])] = True
    scraps = np.zeros((H, W), np.uint8)
    for i in range(1, n):
        if not bottom_touch[i] and st[i, cv2.CC_STAT_AREA] >= 40:
            scraps[lab == i] = 1
    scraps = cv2.dilate(scraps, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)))
    l1rgb = cv2.imread(str(CAL["L1"][0]))
    wash = cv2.cvtColor(pushpull(cv2.cvtColor(l1rgb, cv2.COLOR_BGR2RGB), ((sd < 2.5) & (mu > 175) & band_t & ~scraps.astype(bool))
                                 | ~cv2.dilate(band_t.astype(np.uint8), np.ones((31, 31), np.uint8)).astype(bool)), cv2.COLOR_RGB2BGR)
    print(f"arch scraps: {int(scraps.sum())} render px in {n - 1} islands checked")
    x0, y0, x1, y1 = 1120, 255, 1820, 330
    line, depth = deck_line(stone, x0, x1, y0, y1)
    band = np.zeros((H, W), np.float32)
    top = np.zeros(W, np.float32); top[x0:x1] = line
    inside = (yy >= top[None, :] - 0.5) & (yy <= top[None, :] + depth)
    band[inside] = 1; band[:, :x0] = 0; band[:, x1:] = 0
    ends = np.clip(np.minimum(np.arange(W) - x0, x1 - 1 - np.arange(W)) / 24.0, 0, 1)
    bottom = np.clip((top[None, :] + depth + 2 - yy) / 3.0, 0, 1)
    PATCHES["king_deck"] = (band * ends[None, :] * bottom, "Plane L2", -78, "L2", False)
    HAZE_NAME = "ashkar_behind"

    # Ashkar-Dun hauls himself out of the Scar: his loops lift his head, and between his chin and the ridge's flat top the
    # bright sky showed through as a pale lens (the old grey Scar had hidden it). Behind him (order -90, under the Titan
    # -89 and the Scar -88) his own rest-pose silhouette above the ridge is painted as the ridge's rock (the ridge patch's
    # rock mirrored up across the ridge line, so its grain runs on): at rest he covers it entirely; when he lifts, the
    # room he leaves shows rock that rises behind him, never sky.
    gcov = covered(GIANTS) & (np.arange(W)[None, :] > 2600)           # Ashkar-Dun only (the King, the Queen are left of it)
    scov = covered(SCAR)
    stop = np.where(scov.any(0), scov.argmax(0), H).astype(np.float32)
    haze = (gcov & (yy < stop[None, :] + 3)).astype(np.float32)
    haze = cv2.GaussianBlur(cv2.erode(haze, np.ones((5, 5), np.uint8)), (0, 0), 1.2)
    meta = {"render": RENDER, "px_per_m": ppm * UP, "source": PAINT.name, "patches": []}
    OUT.mkdir(parents=True, exist_ok=True)
    for f in OUT.glob("mend_*.png"):
        f.unlink()
    sheet = []
    for name, (cov, plane, order, calname, unstone) in PATCHES.items():
        bx0, by0, bx1, by1 = bbox(cov > 0.004, 6)
        Wo, Ho = (bx1 - bx0) * UP, (by1 - by0) * UP
        A = np.array([[1 / UP, 0, bx0], [0, 1 / UP, by0], [0, 0, 1]], np.float64)
        F = Minv @ A; F[:2] *= k
        col = cv2.warpAffine(big, F[:2], (Wo, Ho), flags=cv2.WARP_INVERSE_MAP | cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE)
        hole = ~valid | ships
        if unstone:
            hole |= hull
        if name in EXTRA_HOLES:
            hole |= EXTRA_HOLES[name]
        hole_o = cv2.resize(hole[by0:by1, bx0:bx1].astype(np.uint8), (Wo, Ho), interpolation=cv2.INTER_NEAREST)
        need = cv2.resize((cv2.dilate((cov > 0.004).astype(np.uint8), np.ones((15, 15), np.uint8)))[by0:by1, bx0:bx1], (Wo, Ho),
                          interpolation=cv2.INTER_NEAREST)
        hole_o &= need
        filled = int(hole_o.sum())
        if filled:
            rgb = cv2.cvtColor(col, cv2.COLOR_BGR2RGB)
            keep_ctx = hole_o == 0
            if name in EXTRA_HOLES:                       # the ridge's fills see its rock only, never the sky beside it
                cov_o = cv2.resize(cov[by0:by1, bx0:bx1], (Wo, Ho), interpolation=cv2.INTER_LINEAR)
                keep_ctx &= cov_o > 0.5
            ctx = pushpull(rgb, keep_ctx)
            rgb = pl.lama_tiled(ctx, hole_o.astype(np.uint8))
            col = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
        shown = col.copy()
        # back through the render pipeline's inverse: what the game renders from this lands on the repaint
        rgbf = cv2.cvtColor(col, cv2.COLOR_BGR2RGB).astype(np.float32) / 255
        rgbf = cal[calname](rgbf.reshape(-1, 3)).reshape(rgbf.shape)
        col = cv2.cvtColor((rgbf * 255 + 0.5).astype(np.uint8), cv2.COLOR_RGB2BGR)
        mm = cv2.resize(cov[by0:by1, bx0:bx1], (Wo, Ho), interpolation=cv2.INTER_LINEAR)
        rgba = np.dstack([col, (np.clip(mm, 0, 1) * 255 + 0.5).astype(np.uint8)])
        f = f"mend_{name}.png"
        cv2.imwrite(str(OUT / f), rgba)
        meta["patches"].append({"name": name, "file": f, "plane": plane, "order": order, "plate": calname,
                                "box_render_px": [int(bx0), int(by0), int(bx1), int(by1)],
                                "cover_px": int((cov > 0.5).sum()), "repainted_px": filled})
        print(f"{name}: cover {int((cov > 0.5).sum())} render px, {filled} patch px repainted by LaMa, patch {Wo}x{Ho} on {plane} (order {order})")
        over = live[by0:by1, bx0:bx1].astype(np.float32)
        a = cv2.resize(mm, (bx1 - bx0, by1 - by0))[..., None]
        c = cv2.resize(shown, (bx1 - bx0, by1 - by0), interpolation=cv2.INTER_AREA).astype(np.float32)
        sheet.append(np.hstack([over.astype(np.uint8), (c * a + over * (1 - a)).astype(np.uint8)]))
    if scraps.any():
        bx0, by0, bx1, by1 = bbox(scraps > 0, 6)
        Wo, Ho = (bx1 - bx0) * UP, (by1 - by0) * UP
        col = cv2.resize(wash[by0:by1, bx0:bx1], (Wo, Ho), interpolation=cv2.INTER_LINEAR)
        rgbf = cal["L1"](cv2.cvtColor(col, cv2.COLOR_BGR2RGB).astype(np.float32).reshape(-1, 3) / 255).reshape(Ho, Wo, 3)
        col = cv2.cvtColor((rgbf * 255 + 0.5).astype(np.uint8), cv2.COLOR_RGB2BGR)
        mm = cv2.resize(cv2.GaussianBlur(scraps.astype(np.float32), (0, 0), 1.5)[by0:by1, bx0:bx1], (Wo, Ho), interpolation=cv2.INTER_LINEAR)
        cv2.imwrite(str(OUT / "mend_arch_scraps.png"), np.dstack([col, (np.clip(mm, 0, 1) * 255 + 0.5).astype(np.uint8)]))
        meta["patches"].append({"name": "arch_scraps", "file": "mend_arch_scraps.png", "plane": "Plane L1", "order": -92,
                                "plate": "L1", "box_render_px": [int(bx0), int(by0), int(bx1), int(by1)],
                                "cover_px": int(scraps.sum()), "repainted_px": 0})
        print(f"arch_scraps: patch {Wo}x{Ho} on Plane L1 (order -92, over the hills' plate -93)")
    if haze.max() > 0:
        ridge = cv2.imread(str(OUT / "mend_ashkar_ridge.png"), cv2.IMREAD_UNCHANGED)
        rb = next(p for p in meta["patches"] if p["name"] == "ashkar_ridge")["box_render_px"]
        rr = cv2.resize(ridge, ((rb[2] - rb[0]) * UP, (rb[3] - rb[1]) * UP), interpolation=cv2.INTER_LINEAR)
        bx0, by0, bx1, by1 = bbox(haze > 0.004, 6)
        Wo, Ho = (bx1 - bx0) * UP, (by1 - by0) * UP
        col = np.zeros((Ho, Wo, 3), np.uint8)
        for j in range(Wo):                                            # per column: the rock under the line, mirrored up
            x = bx0 + j / UP; xi = int(round((x - rb[0]) * UP))
            if not (0 <= xi < rr.shape[1]):
                continue
            line = (stop[min(W - 1, int(x))] - rb[1]) * UP
            for i in range(Ho):
                y = (by0 + i / UP - rb[1]) * UP
                yy2 = int(round(2 * line - y + 2 * UP))                 # the mirror, a couple of rows inside the rock
                yy2 = min(max(yy2, 0), rr.shape[0] - 1)
                col[i, j] = rr[yy2, xi, :3]
        mm = cv2.resize(haze[by0:by1, bx0:bx1], (Wo, Ho), interpolation=cv2.INTER_LINEAR)
        rgba = np.dstack([col, (np.clip(mm, 0, 1) * 255 + 0.5).astype(np.uint8)])
        cv2.imwrite(str(OUT / f"mend_{HAZE_NAME}.png"), rgba)
        meta["patches"].append({"name": HAZE_NAME, "file": f"mend_{HAZE_NAME}.png", "plane": "Plane Titan (Ashkar-Dun)", "order": -90,
                                "plate": "L1", "box_render_px": [int(bx0), int(by0), int(bx1), int(by1)],
                                "cover_px": int((haze > 0.5).sum()), "repainted_px": 0})
        print(f"{HAZE_NAME}: his rest silhouette as rock, x {bx0}-{bx1}, patch {Wo}x{Ho} behind Ashkar-Dun (order -90)")
    (OUT / "mend.json").write_text(json.dumps(meta, indent=1))
    w = max(x.shape[1] for x in sheet)
    cv2.imwrite(str(VISTA / "mend_check.png"), np.vstack([np.pad(x, ((0, 8), (0, w - x.shape[1]), (0, 0))) for x in sheet]))


if __name__ == "__main__":
    main()
