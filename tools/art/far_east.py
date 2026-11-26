"""The far panorama continued east (26 Nov 2026, audit of the street's end): the strip (far_backdrop.py) stops at global
x ~5465, just past the far aqueduct's end tower, so from ~44 m on (16:9) and at 21:9 the end of the street showed the
range plane's flat placeholder haze with a straight top (a "shelf"), a ghost tower block in the sky and, through Old
Kiln Square's lower arches, a hard edge where the valley town stopped. The camera's furthest view needs the city plane
(scroll 0.24) to x ~6750 and the range (0.12) to ~5500 (StreetFraming: the view's right edge stops at 61.94 m).

    ~/.venvs/ochrebound/bin/python -I tools/art/far_east.py make            # -> ArtDirection/far/in_full_east.png
    ~/.venvs/ochrebound/bin/python -I tools/art/far_east.py place PAINTING  # -> ArtDirection/far/strip_east.png

The painting is the owner's ChatGPT thread's strict outpaint of the input (left = the strip, grey = paint), registered
by SIFT on the known paint (far_backdrop.register) and laid only into the grey. strip_east.png = strip_full.png widened
to EAST_W; far_east.planes() splits the new paint with far_backdrop.classify (sky / range / city) for Panel 2's planes.
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import far_backdrop as fb  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
EAST = (4400, 6765)          # global px of the input chunk (4:3 over rows Y0..Y1)
EAST_W = 6800


def widened():
    p = fb.FAR / "strip_east.png"
    if p.exists():
        return fb.rgba(p)
    s = fb.strip("full")
    w = np.zeros((fb.CH, EAST_W, 4), np.float32); w[:, :s.shape[1]] = s
    return w


def chunk(s):
    x0, x1 = EAST
    crop = s[fb.Y0:fb.Y1, x0:x1]
    rgb = crop[..., :3] * crop[..., 3:4] + np.array(fb.HOLE, np.float32) / 255 * (1 - crop[..., 3:4])
    return rgb, crop[..., 3] > 0.5


def make():
    rgb, known = chunk(widened())
    h = 1086
    im = Image.fromarray((np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)).resize((int(round(rgb.shape[1] * h / rgb.shape[0])), h), Image.LANCZOS)
    out = fb.FAR / "in_full_east.png"; im.save(out)
    print(f"input east: global x {EAST}, rows {fb.Y0}..{fb.Y1} -> {out} {im.size} (known {known.mean():.0%})")


def place(painting):
    """The outpaint into the widened strip, only where the strip had no paint (as far_backdrop.place does)."""
    s = widened()
    x0, x1 = EAST
    ref, known = chunk(s)
    H, W = ref.shape[:2]
    p0 = np.asarray(Image.open(painting).convert("RGB")).astype(np.float32) / 255
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_CUBIC)
    A, n_in = fb.register(big, ref, known)
    reg = cv2.warpAffine(big, A, (W, H), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    valid = cv2.warpAffine(np.ones((H, W), np.float32), A, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT) > 0.99
    both = known & valid
    for c in range(3):                                         # tone: mean and spread on what both show
        mi, si = ref[..., c][both].mean(), ref[..., c][both].std() + 1e-4
        mo, so = reg[..., c][both].mean(), reg[..., c][both].std() + 1e-4
        reg[..., c] = (reg[..., c] - mo) * (si / so) + mi
    reg = np.clip(reg, 0, 1)
    err = float(np.abs(reg - ref)[both].mean() * 255)
    hole = ~known & valid
    # the join: 32 px inside the strip's last paint the new paint takes over gradually (the outpaint kept that paint,
    # registered within a pixel or two), so no seam line survives at the strip's old edge
    d = cv2.distanceTransform((~known).astype(np.uint8), cv2.DIST_L2, 5)
    din = cv2.distanceTransform(known.astype(np.uint8), cv2.DIST_L2, 5)
    w = np.where(hole, 1.0, np.where(valid & known & (din < 32), 1 - din / 32.0, 0.0))[..., None]
    old = s[fb.Y0:fb.Y1, x0:x1].copy()
    new = old.copy()
    new[..., :3] = reg * w + old[..., :3] * (1 - w)
    new[..., 3] = np.maximum(old[..., 3], (w[..., 0] > 0).astype(np.float32))
    s[fb.Y0:fb.Y1, x0:x1] = new
    # rows above/below the plate's rows: carry the nearest painted row (never seen; keeps filtering clean)
    s[:fb.Y0, x0:x1] = s[fb.Y0:fb.Y0 + 1, x0:x1]; s[fb.Y1:, x0:x1] = s[fb.Y1 - 1:fb.Y1, x0:x1]
    Image.fromarray((np.clip(s, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(fb.FAR / "strip_east.png", compress_level=3)
    print(f"placed east: {n_in} SIFT inliers, scale {A[0, 0]:.3f}, shift ({A[0, 2]:.0f}, {A[1, 2]:.0f}); error on known "
          f"{err:.1f}/255; {int(hole.sum())} px painted; strip_east {EAST_W} px")


P2_OX = 3488


def city_extension(x_from=5200):
    """Panel 2's city plane (painted size) continued east from the strip_east paint: the far_backdrop split (sky /
    range / city forest trained on the opening view), the city's plane taking everything from the city's skyline down
    (as build_planes does), for global columns >= x_from. Returns (rgba strip CH x (EAST_W - x_from), alpha)."""
    S = widened()
    cls, q = fb.classify(S)
    hq, wq = cls.shape
    city = cls == 2
    city = cv2.morphologyEx(city.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)
    below_sky = fb._grounded(city, 4000)
    # past the aqueduct's tower the outpaint's valley has only scattered houses (the forest calls it hills), so there
    # the city's plane takes the LAND: from the range's ridge down (clouds keyed out as in build_planes). The tower,
    # on this plane, hides where this land meets the range plane's own mountains on its left at every camera; the sky
    # stays off this plane (a sky at 24 % scroll would slide against the sky plane's into a seam).
    lab8 = cv2.cvtColor((np.clip(S[fb.Y0:fb.Y1, :, :3], 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    Lf, bf = lab8[..., 0] / 2.55, lab8[..., 2] - 128
    ckey = np.clip((Lf - 78) / 10, 0, 1) * np.clip((bf + 4) / 8, 0, 1)
    ckey_q = cv2.resize(ckey, (wq, hq), interpolation=cv2.INTER_AREA)
    land = (cls == 2) | ((cls == 1) & (ckey_q < 0.5))
    land = cv2.morphologyEx(land.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)
    below_sky = fb._grounded(land, 4000) | below_sky
    a = cv2.resize(below_sky.astype(np.float32), (S.shape[1], fb.Y1 - fb.Y0), interpolation=cv2.INTER_LINEAR)
    a = np.clip((cv2.GaussianBlur(a, (0, 0), 1.2) - 0.5) * 3 + 0.5, 0, 1)
    a2 = np.zeros((fb.CH, S.shape[1]), np.float32); a2[fb.Y0:fb.Y1] = a; a2[fb.Y1:] = 1
    out = S[:, x_from:].copy(); out[..., 3] = a2[:, x_from:]
    return out


def _land_mask(S):
    """The outpaint's land (the magenta key from the same ChatGPT thread, aligned within 0.4 px), in chunk coords,
    lifted up to 40 px where the paint above the key's ridge is clearly darker than the sky (a peak the key clipped),
    and run down to the bottom."""
    x0, x1 = EAST; Hc = fb.Y1 - fb.Y0; Wc = x1 - x0
    k = np.asarray(Image.open(fb.FAR / "out_full_east_1_key.png").convert("RGB").resize((Wc, Hc), Image.LANCZOS)).astype(np.float32) / 255
    land = ~((k[..., 0] > 0.7) & (k[..., 1] < 0.35) & (k[..., 2] > 0.7))
    paint = S[fb.Y0:fb.Y1, x0:x1, :3]
    L = cv2.cvtColor((paint * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[..., 0] / 2.55
    top = np.where(land.any(0), land.argmax(0), Hc)
    add = np.zeros_like(land)
    for c in range(Wc):
        t = top[c]
        if t >= Hc or t < 45:
            continue
        sky = np.median(L[max(0, t - 75):t - 45, c])
        add[t - 40:t, c] = L[t - 40:t, c] < sky - 5
    add = cv2.morphologyEx(add.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)
    land = np.maximum.accumulate((land | add).astype(np.uint8), axis=0).astype(bool)
    return cv2.GaussianBlur(land.astype(np.float32), (0, 0), 0.8), paint


def extend_city(a2):
    """Panel 2's city plane (painted size, float RGBA) continued east of its old edge with the keyed outpaint land
    (no sky on this plane). Its own paint (aqueduct, end tower, town) stays."""
    S = widened()
    a, paint = _land_mask(S)
    x0, x1 = EAST
    H, W = a2.shape[:2]
    gx = np.arange(W) + P2_OX
    cols = np.nonzero((gx >= 5200) & (gx < x1))[0]
    ch = gx[cols] - x0
    oa = a2[fb.Y0:fb.Y1, cols, 3]
    take = oa < 0.5
    out = a2.copy()
    out[fb.Y0:fb.Y1, cols, :3] = np.where(take[..., None], paint[:, ch], a2[fb.Y0:fb.Y1, cols, :3])
    out[fb.Y0:fb.Y1, cols, 3] = np.where(take, np.maximum(oa, a[:, ch]), oa)
    last = cols[-1]
    out[:, last + 1:] = out[:, last:last + 1]                     # never seen (the view stops at 6747 at 21:9)
    out[fb.Y1:, cols] = out[fb.Y1 - 1:fb.Y1, cols]                # below the plate rows
    return out


def range_twin(a1):
    """Panel 2's range plane (painted size, float RGBA): inside far_twins' box D (global 4060..5460, rows 200..1250)
    the flat valley-haze filler (only ever meant to sit hidden behind the aqueduct; seen at the street's end since
    Old Kiln Square extended the walk) becomes the land twin (ChatGPT's same view with the aqueduct removed), from the
    twin's own painted ridge down, its tone fitted on the far range the strip shows through the aqueduct's arches.
    Panel 1's opening view never reaches this box."""
    import json as _json
    import far_twins as ft
    S = widened()
    boxes = _json.loads((ft.TW / "boxes.json").read_text()); gx0, y0, gx1, y1 = boxes["D"]
    H, W = a1.shape[:2]
    c0, c1 = gx0 - P2_OX, min(gx1 - P2_OX, W)
    land1 = ft.twin("out_D_land.png", boxes["D"])[:, :c1 - c0]
    L1 = a1[y0:y1, c0:c1]
    tl = cv2.cvtColor((np.clip(land1, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[..., 0] / 2.55
    hb = tl.shape[0]
    skyL = np.median(tl[:120], axis=0)
    # 26 Nov 2026 (AGY's T7 sweep): white clouds in the twin's top rows lift a column's median, and the clear blue sky
    # under them then counts as "dark" land from row 0: whole sky columns were copied down as needles. The sky level is
    # clamped to the clear sky's own (a quarter of the columns are cloud-free)
    skyL = np.minimum(skyL, float(np.percentile(skyL, 25)) + 1.5)
    dark = tl < (skyL[None, :] - 6)
    run = np.zeros_like(dark)
    for r in range(hb - 6):
        run[r] = dark[r:r + 6].all(0)
    ridge = np.where(run.any(0), run.argmax(0), hb).astype(np.float32)
    ridge = np.convolve(np.pad(ridge, (7, 7), mode="edge"), np.ones(15) / 15, "valid")
    landm = cv2.GaussianBlur((np.arange(hb)[:, None] >= ridge[None, :] - 1).astype(np.float32), (0, 0), 0.9)
    sp = S[y0:y1, gx0:gx0 + (c1 - c0), :3]
    ring = (landm > 0.9) & (np.abs(sp - land1).mean(-1) < 0.06)
    landt = ft.tone(land1, sp, ring) if ring.sum() > 2000 else land1
    body = (L1[..., 3] > 0.5) | (landm > 0.5)
    out = a1.copy()
    out[y0:y1, c0:c1, :3] = np.where((landm > 0.02)[..., None], landt, L1[..., :3])
    out[y0:y1, c0:c1, 3] = np.where(body, landm, L1[..., 3])
    return out


if __name__ == "__main__":
    if sys.argv[1] == "make":
        make()
    elif sys.argv[1] == "place":
        place(sys.argv[2])
