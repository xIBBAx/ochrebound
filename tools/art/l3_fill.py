"""Panel 1's mid-town plane (L3) continued to the left of its white house, where the press house hid the town in the
owner's painting and the walk reveals it (gap_scan.py: camera x ~10.8-14.3 m). The continuation is painted in his
ChatGPT thread from ArtDirection/fill/l3_left_input.png (the far planes and L3 as the hero camera sees them, press house
removed); this script cuts it in:

    ~/.venvs/ochrebound/bin/python -I tools/art/l3_fill.py ArtDirection/fill/l3_left_chatgpt.png

  1. register the painting onto the input on what both share (the white house and the upper town on the right): SIFT,
     similarity only (no shear), refit with RANSAC
  2. keep only the zone that was empty or LaMa-smeared (left of the house's own painted pixels)
  3. drop the painted sky (Depth Anything V2: the far end of its depth), feathered, so the real sky plane shows there
  4. match tone to the input on a band beside the house (per channel mean and spread)
  5. write ArtDirection/fill/l3_left_fill.png: an RGBA layer on L3's own canvas, merged by living_extras.py
"""
from __future__ import annotations

import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import plate_layers as pl                                            # noqa: E402  (Depth Anything V2 runner)

ROOT = Path("/mnt/d/ochrebound")
FILL = ROOT / "ArtDirection/fill"
X0, Y0 = 150, 450                                                     # the input crop's corner on L3's canvas
HOUSE_X = 1253 - X0                                                   # the white house's own pixels start here (crop px)


def main(src):
    inp = np.asarray(Image.open(FILL / "l3_left_input.png").convert("RGB"))
    H, W = inp.shape[:2]
    out0 = np.asarray(Image.open(src).convert("RGB"))
    sc = H / out0.shape[0]                                               # the painting's houses are at the input's scale
    big = cv2.resize(out0, (int(round(out0.shape[1] * sc)), H), interpolation=cv2.INTER_LANCZOS4)
    # 1. registration on what both show (the white house, the upper town): SIFT similarity; else a template match
    g1 = cv2.cvtColor(inp, cv2.COLOR_RGB2GRAY); g2 = cv2.cvtColor(big, cv2.COLOR_RGB2GRAY)
    m = np.zeros_like(g1); m[:, HOUSE_X + 40:] = 255
    sift = cv2.SIFT_create(8000)
    k1, d1 = sift.detectAndCompute(g1, m); k2, d2 = sift.detectAndCompute(g2, None)
    A = None
    if d1 is not None and d2 is not None:
        good = [a for a, b in cv2.BFMatcher().knnMatch(d2, d1, k=2) if a.distance < 0.72 * b.distance]
        if len(good) >= 12:
            sp = np.float32([k2[g.queryIdx].pt for g in good]); dp = np.float32([k1[g.trainIdx].pt for g in good])
            A, inl = cv2.estimateAffinePartial2D(sp, dp, method=cv2.RANSAC, ransacReprojThreshold=4.0)
            s_ = float(np.hypot(A[0, 0], A[1, 0])) if A is not None else 0
            print(f"registration: {len(good)} matches, {int(inl.sum()) if A is not None else 0} inliers, scale {s_:.3f}")
            if A is None or inl.sum() < 15 or not 0.7 < s_ < 1.4:
                A = None
    if A is None:                                                        # template: the house's edges, same scale
        e1 = cv2.Canny(cv2.GaussianBlur(g1, (0, 0), 2), 30, 90); e2 = cv2.Canny(cv2.GaussianBlur(g2, (0, 0), 2), 30, 90)
        tpl = cv2.GaussianBlur(e1[250:1150, HOUSE_X:HOUSE_X + 600].astype(np.float32), (0, 0), 3)
        res = cv2.matchTemplate(cv2.GaussianBlur(e2.astype(np.float32), (0, 0), 3), tpl, cv2.TM_CCOEFF_NORMED)
        _, score, _, loc = cv2.minMaxLoc(res)
        dx, dy = HOUSE_X - loc[0], 250 - loc[1]
        print(f"registration by template: score {score:.3f}, shift {dx},{dy}")
        A = np.float32([[1, 0, dx], [0, 1, dy]])
    # the painting's base on the white house's ground line (the crop's bottom edge), SIFT's scale and x kept
    A = np.float32(A)
    Hb, Wb = big.shape[:2]
    A[1, 2] = H - (A[1, 0] * Wb / 2 + A[1, 1] * Hb)
    out = cv2.warpAffine(big, A, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_CONSTANT)
    valid = cv2.warpAffine(np.ones(big.shape[:2], np.float32), A, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
    valid = cv2.erode((valid > 0.99).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(np.float32)
    # 2. the zone: everything left of the house's own pixels, feathered into the house's edge
    L3 = np.asarray(Image.open(ROOT / "ArtDirection/work/living/HeroFrame_L3.png").convert("RGBA"))[Y0:Y0 + H, X0:X0 + W]
    plate = np.asarray(Image.open(ROOT / "ArtDirection/hero_frame/plate_clean.png").convert("RGB")).astype(np.int16)
    pcan = np.zeros((2174, 3948, 3), np.int16); pcan[200:200 + plate.shape[0], 200:200 + plate.shape[1]] = plate
    pc = pcan[Y0:Y0 + H, X0:X0 + W]
    own = (L3[..., 3] > 200) & (np.abs(L3[..., :3].astype(np.int16) - pc).max(2) <= 6)
    own = cv2.morphologyEx(own.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)).astype(bool)
    n, lab, st, _ = cv2.connectedComponentsWithStats(own.astype(np.uint8), 8)
    house = lab == (1 + int(np.argmax(st[1:, 4]))) if n > 1 else own
    zone = np.zeros((H, W), np.float32)
    xs_house = np.nonzero(house.any(0))[0]
    xl = int(xs_house.min()) if len(xs_house) else W
    zone[:, :xl] = 1.0
    zone = cv2.GaussianBlur(zone, (0, 0), 10) * (~house)                 # never over the house's own paint
    # 3. no sky: Depth Anything (near = high); the sky is the low end, cut with a soft step
    Image.fromarray(out).save(FILL / "l3_left_registered.png")
    pl.depth(FILL / "l3_left_registered.png", FILL / "l3_left_depth.npy")
    d = np.load(FILL / "l3_left_depth.npy").astype(np.float32)
    # near houses read 0.35-0.52, the painted upper town 0.08-0.25, sky 0.03: keep only the near houses (the far
    # planes carry the upper city already)
    town = np.clip((d - 0.30) / 0.06, 0, 1)
    town = cv2.GaussianBlur(town, (0, 0), 2)
    # 4. tone: match the painting to the input on a band just inside the house
    band = np.zeros((H, W), bool); band[:, xl + 10:xl + 220] = True; band &= house
    o = out.astype(np.float32)
    if band.sum() > 500:
        for c in range(3):
            mi, si = inp[..., c][band].mean(), inp[..., c][band].std() + 1e-3
            mo, so = o[..., c][band].mean(), o[..., c][band].std() + 1e-3
            o[..., c] = (o[..., c] - mo) * (si / so) + mi
    o = np.clip(o, 0, 255)
    alpha = np.clip(zone * town * valid, 0, 1)
    canvas = np.zeros((2174, 3948, 4), np.uint8)
    canvas[Y0:Y0 + H, X0:X0 + W, :3] = o.astype(np.uint8)
    canvas[Y0:Y0 + H, X0:X0 + W, 3] = (alpha * 255 + 0.5).astype(np.uint8)
    Image.fromarray(canvas).save(FILL / "l3_left_fill.png")
    vis = (o * alpha[..., None] + np.array([255, 0, 255]) * (1 - alpha[..., None])).astype(np.uint8)
    Image.fromarray(vis).resize((W // 2, H // 2)).save(FILL / "l3_left_fill_check.jpg", quality=88)
    print(f"fill: zone left of x {xl + X0} (canvas), {int((alpha > 0.5).sum())} px of town kept, written")


if __name__ == "__main__":
    main(sys.argv[1])
