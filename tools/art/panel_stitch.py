"""Panel 2 onto Panel 1: register the owner's next painted plate to the first, lock its colour and grain to it, and cut
the join where the two paintings agree. 2D art only: every pixel is one of the two paintings.

    ~/.venvs/ochrebound/bin/python -I tools/art/panel_stitch.py                       # Panel 2 onto Panel 1
    ~/.venvs/ochrebound/bin/python -I tools/art/panel_stitch.py --panel 3 --raw ArtDirection/raw_plates/panel_03_raw.png \
        --base ArtDirection/plate_12_x2.png --out ArtDirection/plate_123_x2.png     # Panel 3 onto the stitched plate

ChatGPT painted Panel 2 from Panel 1's right edge (ArtDirection/anchors/panel01_right_anchor.png), so its left part
repaints that edge (the Door, its steps, the bridge). That overlap gives:
  - the registration: SIFT matches between the two overlaps, a RANSAC similarity (scale, shift; rotation checked ~0);
  - the colour lock: a quadratic RGB transform fitted on the overlap pixels where the two paintings agree;
  - the grain lock: Panel 2's fine texture (what a guided filter leaves out) scaled to Panel 1's measured strength;
  - the seam: a minimum-difference path down the overlap, right of the Door (dynamic programming), feathered.
Outputs (ArtDirection/work/p2/): p2_global.png (Panel 2 warped into Panel 1's plate frame, plate px = reference x 2),
p2_valid.png, seam.npy (the join's x for every plate row), stitch.json; ArtDirection/plate_12_x2.png (both panels on one
plate) and a small preview with the seam drawn.
"""
from __future__ import annotations

import json
import subprocess
import sys
from pathlib import Path

import cv2
import numpy as np

AD = Path("/mnt/d/ochrebound/ArtDirection")
WK = AD / "work/p2"
ESRGAN = Path("/mnt/d/ochrebound-tools/realesrgan/realesrgan-ncnn-vulkan.exe")
S = 2
SEAM_BAND = (1650 * S, 1770 * S)          # where the join may run: right of the Door, inside Panel 1's own width
FEATHER = 10                              # plate px either side of the seam


def win(p: Path) -> str:
    return subprocess.run(["wslpath", "-w", str(p)], capture_output=True, text=True).stdout.strip()


def register(p1, p2):
    """Similarity Panel 2 (raw) -> Panel 1 (reference px) from the repainted overlap."""
    g1 = cv2.cvtColor(p1, cv2.COLOR_BGR2GRAY); g2 = cv2.cvtColor(p2, cv2.COLOR_BGR2GRAY)
    m1 = np.zeros_like(g1); m1[:, int(p1.shape[1] * 0.62):] = 255
    m2 = np.zeros_like(g2); m2[:, :int(p2.shape[1] * 0.47)] = 255
    sift = cv2.SIFT_create(8000)
    k1, d1 = sift.detectAndCompute(g1, m1); k2, d2 = sift.detectAndCompute(g2, m2)
    good = [m for m, n in cv2.BFMatcher(cv2.NORM_L2).knnMatch(d2, d1, k=2) if m.distance < 0.75 * n.distance]
    src = np.float32([k2[m.queryIdx].pt for m in good]); dst = np.float32([k1[m.trainIdx].pt for m in good])
    M, inl = cv2.estimateAffinePartial2D(src, dst, method=cv2.RANSAC, ransacReprojThreshold=4, maxIters=20000, confidence=0.999)
    inl = inl.ravel().astype(bool)
    # a painter's continuation keeps the horizon level: refit scale and shift on the inliers with no rotation (the
    # overlap is narrow, so any rotation RANSAC finds is noise that would tilt the road across the whole panel)
    sp, dp = src[inl], dst[inl]
    A = np.zeros((2 * len(sp), 3)); A[0::2, 0] = sp[:, 0]; A[0::2, 1] = 1; A[1::2, 0] = sp[:, 1]; A[1::2, 2] = 1
    (sc, tx, ty), *_ = np.linalg.lstsq(A, dp.reshape(-1), rcond=None)
    M = np.array([[sc, 0.0, tx], [0.0, sc, ty]])
    res = np.linalg.norm((sp @ M[:, :2].T + M[:, 2]) - dp, axis=1)
    return M, int(inl.sum()), float(np.median(res))


def guided(I, p, r=4, eps=1e-3):
    box = lambda x: cv2.blur(x, (2 * r + 1, 2 * r + 1))
    mI, mp = box(I), box(p)
    a = (box(I * p) - mI * mp) / (box(I * I) - mI * mI + eps)
    b = mp - a * mI
    return box(a) * I + box(b)


def feats(x):
    """Quadratic RGB basis (10 terms) for the colour lock."""
    r, g, b = x[:, 0], x[:, 1], x[:, 2]
    return np.stack([np.ones_like(r), r, g, b, r * r, g * g, b * b, r * g, r * b, g * b], 1)


def main():
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("--panel", type=int, default=2)
    ap.add_argument("--raw", default=str(AD / "raw_plates/panel_02_raw.png"))
    ap.add_argument("--base", default=None, help="the stitched plate so far (plate px); default: Panel 1")
    ap.add_argument("--out", default=str(AD / "plate_12_x2.png"))
    a_ = ap.parse_args()
    global WK, SEAM_BAND
    WK = AD / f"work/p{a_.panel}"
    raw = Path(a_.raw)
    WK.mkdir(parents=True, exist_ok=True)
    if a_.base:                                                    # a later panel: its reference is everything so far
        p1 = cv2.imread(a_.base).astype(np.float32) / 255
        p1r = cv2.resize((p1 * 255).astype(np.uint8), (p1.shape[1] // S, p1.shape[0] // S), interpolation=cv2.INTER_AREA)
        SEAM_BAND = (p1.shape[1] - 270, p1.shape[1] - 20)
    else:
        p1r = cv2.imread(str(AD / "reference_target.png"))
        p1 = cv2.imread(str(AD / "plate_x2_av3.png")).astype(np.float32) / 255
    p2r = cv2.imread(str(raw))
    M, n_in, med = register(p1r, p2r)
    s = float(np.hypot(M[0, 0], M[1, 0])); rot = float(np.degrees(np.arctan2(M[1, 0], M[0, 0])))
    print(f"registration: {n_in} inliers, median residual {med:.2f} px, scale {s:.4f}, rotation {rot:.3f} deg, shift {M[0, 2]:.1f},{M[1, 2]:.1f}")

    # the same upscaler and model as Panel 1, so both carry the same edge character
    x2 = WK / f"p{a_.panel}_x2_av3.png"
    if not x2.exists():
        subprocess.run([str(ESRGAN), "-i", win(raw), "-o", win(x2), "-n", "realesr-animevideov3", "-s", "2"], check=True, capture_output=True)
    p2 = cv2.imread(str(x2)).astype(np.float32) / 255
    H, W1 = p1.shape[:2]
    M2 = M.copy(); M2[:, 2] *= S                                       # plate px (reference x 2) on both sides
    GW = int(np.ceil(M2[0, 2] + p2.shape[1] * M2[0, 0]))
    w2 = cv2.warpAffine(p2, M2, (GW, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE)
    valid = cv2.warpAffine(np.ones(p2.shape[:2], np.float32), M2, (GW, H), flags=cv2.INTER_LINEAR) > 0.999
    gx0 = int(np.ceil(M2[0, 2])) + 2
    print("plate", GW, "x", H, "panel 2 from x", gx0)

    # where the two paintings agree inside the overlap (the Door, the steps, the bridge; not the re-imagined tree or ship)
    ov = np.zeros((H, GW), bool); ov[:, gx0 + 8:W1 - 4] = True; ov &= valid
    a = cv2.GaussianBlur(p1, (0, 0), 2.0); b = cv2.GaussianBlur(w2[:, :W1], (0, 0), 2.0)
    la = cv2.cvtColor(a, cv2.COLOR_BGR2LAB); lb = cv2.cvtColor(b, cv2.COLOR_BGR2LAB)
    de = np.linalg.norm(la - lb, axis=2)
    agree = ov[:, :W1] & (de < 14)
    print(f"overlap: {ov.sum()} px, agreeing {agree.sum()} px, mean dE before {de[ov[:, :W1]].mean():.2f} (agreeing {de[agree].mean():.2f})")

    # colour lock: quadratic RGB transform, least squares on the agreeing pixels
    rng = np.random.default_rng(7)
    idx = np.flatnonzero(agree.ravel()); idx = rng.choice(idx, min(len(idx), 300000), replace=False)
    X = feats(b.reshape(-1, 3)[idx]); Y = a.reshape(-1, 3)[idx]
    C, *_ = np.linalg.lstsq(X, Y, rcond=None)
    w2c = np.clip((feats(w2.reshape(-1, 3)) @ C).reshape(w2.shape), 0, 1).astype(np.float32)
    bc = cv2.GaussianBlur(w2c[:, :W1], (0, 0), 2.0)
    de2 = np.linalg.norm(la - cv2.cvtColor(bc, cv2.COLOR_BGR2LAB), axis=2)
    print(f"colour lock: mean dE after {de2[ov[:, :W1]].mean():.2f} (agreeing {de2[agree].mean():.2f})")

    # grain lock: the fine texture strength of Panel 2 brought to Panel 1's on the same painted surfaces
    def split(img):
        Y = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
        base = np.dstack([guided(Y, img[..., c], r=3, eps=2e-3) for c in range(3)])
        return base, img - base
    _, d1 = split(p1)
    base2, d2 = split(w2c)
    m = agree
    s1, s2 = float(d1[m].std()), float(d2[:, :W1][m].std())
    k = float(np.clip(s1 / max(s2, 1e-6), 0.5, 1.15))
    w2g = np.clip(base2 + d2 * k, 0, 1).astype(np.float32)
    print(f"grain: Panel 1 {s1:.4f}, Panel 2 {s2:.4f}, scaled by {k:.3f}")

    # the seam: the path of least difference down the band, one plate px of sideways travel per row at most
    x0, x1 = SEAM_BAND
    A = cv2.GaussianBlur(p1[:, x0:x1], (0, 0), 1.2); B = cv2.GaussianBlur(w2g[:, x0:x1], (0, 0), 1.2)
    cost = np.linalg.norm(cv2.cvtColor(A, cv2.COLOR_BGR2LAB) - cv2.cvtColor(B, cv2.COLOR_BGR2LAB), axis=2)
    cost += 0.4 * np.abs(cv2.Sobel(cost, cv2.CV_32F, 1, 0, ksize=3))
    acc = cost.copy(); back = np.zeros(cost.shape, np.int8)
    for y in range(1, H):
        prev = acc[y - 1]
        l = np.r_[np.inf, prev[:-1]]; r = np.r_[prev[1:], np.inf]
        stack = np.stack([l, prev, r]); arg = stack.argmin(0)
        acc[y] += stack[arg, np.arange(len(prev))]; back[y] = arg - 1
    seam = np.zeros(H, np.int32); seam[-1] = int(acc[-1].argmin())
    for y in range(H - 1, 0, -1):
        seam[y - 1] = np.clip(seam[y] + back[y, seam[y]], 0, x1 - x0 - 1)
    seam = cv2.GaussianBlur(seam.astype(np.float32).reshape(-1, 1), (1, 0), 6).ravel() + x0
    print(f"seam: x {seam.min():.0f}..{seam.max():.0f}, mean dE along it {cost[np.arange(H), (seam - x0).astype(int)].mean():.2f}")

    # one plate: Panel 1 left of the seam, Panel 2 right of it, feathered
    xs = np.arange(GW, dtype=np.float32)[None, :]
    t = np.clip((xs - (seam[:, None] - FEATHER)) / (2 * FEATHER), 0, 1); t = t * t * (3 - 2 * t)
    p1w = np.zeros((H, GW, 3), np.float32); p1w[:, :W1] = p1
    out = p1w * (1 - t[..., None]) + w2g * t[..., None]
    # where the new panel does not reach (it may sit a little high or low on the plate): continue the painting with LaMa
    # over a soft colour context, never the warp's smeared edge rows
    miss = (~valid) & (t > 0.5)
    if miss.any():
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        import hero_frame as hf, plate_layers as pl
        o8 = (np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)
        ctx = hf.pushpull(o8, ~hf.dil(miss, 4))
        fill = pl.lama_tiled(ctx, hf.dil(miss, 4).astype(np.uint8))
        out = fill.astype(np.float32) / 255
        print(f"filled where the panel does not reach: {int(miss.sum())} px")
    cv2.imwrite(a_.out, (out * 255 + 0.5).astype(np.uint8))
    cv2.imwrite(str(WK / "p2_global.png"), (w2g * 255 + 0.5).astype(np.uint8))
    cv2.imwrite(str(WK / "p2_valid.png"), valid.astype(np.uint8) * 255)
    np.save(WK / "seam.npy", seam)
    (WK / "stitch.json").write_text(json.dumps({"M_raw_to_ref": M.tolist(), "scale": s, "rotation_deg": rot, "inliers": n_in,
                                                "median_residual_px": med, "plate_px": [GW, H], "panel2_x0_px": gx0, "panel_x0_px": gx0,
                                                "colour_quadratic": C.tolist(), "grain_scale": k,
                                                "seam_px": [float(seam.min()), float(seam.max())], "feather_px": FEATHER}, indent=1))
    pv = (out * 255).astype(np.uint8).copy()
    for y in range(0, H, 2):
        pv[y, int(seam[y])] = (0, 0, 255)
    cv2.imwrite(str(WK / "stitch_preview.jpg"), cv2.resize(pv, (GW // 3, H // 3), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 90])
    cv2.imwrite(str(WK / "seam_crop.png"), pv[:, int(seam.min()) - 500:int(seam.max()) + 500])
    print("done")


if __name__ == "__main__":
    main()
