"""Panel 1's mid-town plane (L3) where it meets the market's red awning (owner, 24 Nov: "when walking ahead the background
environment is getting torn"). The painting ties the awning's far end to the wooden post on the white house's roof, so
the depth split left a strip of the awning's edge and its knot on L3 (they slid off the awning on the walk: orange
streamers in mid air) and LaMa painted a pale ghost of the awning on L3 behind it (it slid into view as a translucent
banner). The fix:

  * the awning's bits that the opening view sees on L3 move onto the awning's own plane (L4), laid under its paint, so
    the opening view is unchanged and they travel with the awning;
  * everything the opening view cannot see in that band (the ghost, the smears) is repainted in the owner's ChatGPT
    thread from ArtDirection/fill/l3_junction_input.png (grey = hole) as more of the white house and open sky.

    ~/.venvs/ochrebound/bin/python -I tools/art/l3_junction.py place PAINTING.png   # -> ArtDirection/fill/l3_junction_fill.png

living_extras.junction() applies both (after every other L3 step).
"""
from __future__ import annotations

import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
FILL = ROOT / "ArtDirection/fill"
X0, X1, Y0, Y1 = 850, 1983, 450, 1300                 # the input crop on L3's canvas (painted size)
SKY = np.array([0.80, 0.86, 0.93], np.float32)         # the input's stand-in for open sky


def place(src):
    inp = np.asarray(Image.open(FILL / "l3_junction_input.png").convert("RGB"))
    hole = np.load(FILL / "l3_junction_mask.npy")
    H, W = inp.shape[:2]
    p0 = np.asarray(Image.open(src).convert("RGB"))
    if p0.shape[:2] == (H, W):                           # ChatGPT's own composite: the same framing, pixel for pixel
        return keyed(p0.astype(np.float32) / 255, hole, inp)
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_LANCZOS4)
    # register on what both show (outside the hole, not the plain sky): SIFT similarity, RANSAC
    keep = (~cv2.dilate(hole.astype(np.uint8), np.ones((25, 25), np.uint8)).astype(bool)) & (np.abs(inp.astype(np.float32) / 255 - SKY).sum(2) > 0.08)
    sift = cv2.SIFT_create(6000)
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(big, cv2.COLOR_RGB2GRAY), None)
    k0, d0 = sift.detectAndCompute(cv2.cvtColor(inp, cv2.COLOR_RGB2GRAY), keep.astype(np.uint8) * 255)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    src_p = np.float32([k1[m.queryIdx].pt for m in good]); dst_p = np.float32([k0[m.trainIdx].pt for m in good])
    M, inl = cv2.estimateAffinePartial2D(src_p, dst_p, method=cv2.RANSAC, ransacReprojThreshold=2.5)
    s = float(np.hypot(M[0, 0], M[0, 1])); rot = float(np.degrees(np.arctan2(M[1, 0], M[0, 0])))
    M[:, :2] /= s; M[:, :2] *= s                         # similarity as fitted
    if abs(rot) > 0.6:                                   # no tilt: refit translation + scale only
        c, sn = np.cos(np.radians(rot)), np.sin(np.radians(rot))
        M[:, :2] = M[:, :2] @ np.array([[c, sn], [-sn, c]])
    reg = cv2.warpAffine(big, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT).astype(np.float32) / 255
    err = np.abs(reg - inp.astype(np.float32) / 255).mean(2)[keep]
    print(f"registered: {int(inl.sum())}/{len(good)} inliers, scale {s:.4f}, rotation {rot:.2f} deg, mean error {err.mean() * 255:.1f}/255")
    # tone: per channel mean/spread on a band of known paint around the hole
    ring = cv2.dilate(hole.astype(np.uint8), np.ones((61, 61), np.uint8)).astype(bool) & keep
    src_n = inp.astype(np.float32) / 255
    for c in range(3):
        a, b = reg[..., c][ring], src_n[..., c][ring]
        k = float(np.clip(b.std() / max(a.std(), 1e-4), 0.8, 1.25))
        reg[..., c] = (reg[..., c] - a.mean()) * k + b.mean()
    reg = np.clip(reg, 0, 1)
    # open sky stays open (the far planes show through): distance from the sky stand-in, and its own blue-pale look
    lab = cv2.cvtColor((reg * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    ls = cv2.cvtColor((SKY[None, None] * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
    d = np.sqrt(((lab - ls) ** 2).sum(2))
    built = np.clip((d - 6.0) / 10.0, 0, 1)
    built = cv2.morphologyEx((built > 0.5).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lab_, st, _ = cv2.connectedComponentsWithStats(built, 8)
    keepc = np.zeros_like(built, bool)
    for i in range(1, n):
        if st[i, 4] >= 600:
            keepc |= lab_ == i
    alpha = cv2.GaussianBlur(keepc.astype(np.float32), (0, 0), 0.9) * hole
    out = np.dstack([reg, alpha])
    Image.fromarray((out * 255 + 0.5).astype(np.uint8)).save(FILL / "l3_junction_fill.png")
    chk = (reg * alpha[..., None] + np.array([1.0, 0.0, 1.0]) * (1 - alpha[..., None]) * hole[..., None] + src_n * (1 - hole[..., None]))
    Image.fromarray((np.clip(chk, 0, 1) * 255).astype(np.uint8)).save(FILL / "l3_junction_check.png")
    print(f"fill: {int((alpha > 0.5).sum())} px built, {int((hole & (alpha <= 0.5)).sum())} px left open to the sky")


def keyed(reg, hole, inp, inpaint=True):
    """Open sky stays open: what is warm (stone, plaster, roof tiles) or dark (wood, ink, windows) is built; bluish or
    neutral-bright is air (the hole's leftover pale outlines included). Closed, specks under 600 px dropped. The
    awning's hem (l3_junction_inpaint.npy: moved to L4, still in this crop's pixels) is inpainted from around it."""
    ip = FILL / "l3_junction_inpaint.npy"
    if inpaint and ip.exists():
        m = cv2.dilate(np.load(ip).astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
        src = reg.copy()
        for dy in (16, 22, 28, -16):                     # the plastered wall right under the eave, a few rows down
            sh = np.roll(src, -dy, axis=0); ok = ~np.roll(m, -dy, axis=0)
            take = m & ok
            reg[take] = sh[take]; m = m & ~take
        w = cv2.GaussianBlur(cv2.dilate(np.load(ip).astype(np.uint8), np.ones((3, 3), np.uint8)).astype(np.float32), (0, 0), 1.2)[..., None]
        reg = reg * np.clip(w * 1.5, 0, 1) + src * (1 - np.clip(w * 1.5, 0, 1))
    lab = cv2.cvtColor((np.clip(reg, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    L, B = lab[..., 0] / 2.55, lab[..., 2] - 128
    built = ((B > 4) | (L < 75)).astype(np.uint8)
    built = cv2.morphologyEx(built, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    built = cv2.morphologyEx(built, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lab_, st, _ = cv2.connectedComponentsWithStats(built, 8)
    keepc = np.isin(lab_, [i for i in range(1, n) if st[i, 4] >= 600])
    alpha = cv2.GaussianBlur(keepc.astype(np.float32), (0, 0), 0.9) * hole
    Image.fromarray((np.dstack([reg, alpha]) * 255 + 0.5).astype(np.uint8)).save(FILL / "l3_junction_fill.png")
    src_n = inp.astype(np.float32) / 255
    chk = reg * alpha[..., None] + np.array([1.0, 0.0, 1.0]) * (1 - alpha[..., None]) * hole[..., None] + src_n * (1 - hole[..., None])
    Image.fromarray((np.clip(chk, 0, 1) * 255).astype(np.uint8)).save(FILL / "l3_junction_check.png")
    print(f"fill: {int((alpha > 0.5).sum())} px built, {int((hole & (alpha <= 0.5)).sum())} px left open to the sky")


def register(src, inp, hole):
    """ChatGPT's painting onto the input: SIFT similarity on what both show (outside the hole, not the plain sky)."""
    H, W = inp.shape[:2]
    p0 = np.asarray(Image.open(src).convert("RGB"))
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_LANCZOS4)
    keep = (~cv2.dilate(hole.astype(np.uint8), np.ones((25, 25), np.uint8)).astype(bool)) & (np.abs(inp.astype(np.float32) / 255 - SKY).sum(2) > 0.08)
    sift = cv2.SIFT_create(6000)
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(big, cv2.COLOR_RGB2GRAY), None)
    k0, d0 = sift.detectAndCompute(cv2.cvtColor(inp, cv2.COLOR_RGB2GRAY), keep.astype(np.uint8) * 255)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    M, inl = cv2.estimateAffinePartial2D(np.float32([k1[m.queryIdx].pt for m in good]), np.float32([k0[m.trainIdx].pt for m in good]),
                                         method=cv2.RANSAC, ransacReprojThreshold=2.5)
    reg = cv2.warpAffine(big, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT).astype(np.float32) / 255
    err = np.abs(reg - inp.astype(np.float32) / 255).mean(2)[keep]
    print(f"registered {Path(src).name}: {int(inl.sum())}/{len(good)} inliers, scale {np.hypot(M[0, 0], M[0, 1]):.4f}, mean error {err.mean() * 255:.1f}/255")
    ring = cv2.dilate(hole.astype(np.uint8), np.ones((61, 61), np.uint8)).astype(bool) & keep
    src_n = inp.astype(np.float32) / 255
    for c in range(3):
        a, b = reg[..., c][ring], src_n[..., c][ring]
        k = float(np.clip(b.std() / max(a.std(), 1e-4), 0.8, 1.25))
        reg[..., c] = (reg[..., c] - a.mean()) * k + b.mean()
    return np.clip(reg, 0, 1)


def place2_raw(src):
    """The second pass when ChatGPT answers with a fresh painting rather than a composite: it is registered onto the
    second input and only the band under the eave (mask2) is taken from it, over the first pass's result."""
    inp2 = np.asarray(Image.open(FILL / "l3_junction_input2.png").convert("RGB"))
    m2 = np.load(FILL / "l3_junction_mask2.npy")
    reg = register(src, inp2, m2)
    comp = np.asarray(Image.open(FILL / "l3_junction_pass1.png").convert("RGB")).astype(np.float32) / 255
    w = cv2.GaussianBlur(m2.astype(np.float32), (0, 0), 1.5)[..., None]
    comp = reg * w + comp * (1 - w)
    hole = np.load(FILL / "l3_junction_mask.npy") | m2
    inp = np.asarray(Image.open(FILL / "l3_junction_input.png").convert("RGB"))
    keyed(comp, hole, inp, inpaint=False)
    np.save(FILL / "l3_junction_mask.npy", hole)


def place2(src):
    """The second pass (the band under the eave, l3_junction_mask2.npy): ChatGPT's composite of the first pass's result
    with that band repainted; both holes are taken from it."""
    inp = np.asarray(Image.open(FILL / "l3_junction_input.png").convert("RGB"))
    hole = np.load(FILL / "l3_junction_mask.npy") | np.load(FILL / "l3_junction_mask2.npy")
    p0 = np.asarray(Image.open(src).convert("RGB"))
    if p0.shape[:2] != hole.shape:
        p0 = cv2.resize(p0, (hole.shape[1], hole.shape[0]), interpolation=cv2.INTER_LANCZOS4)
    keyed(p0.astype(np.float32) / 255, hole, inp, inpaint=False)
    np.save(FILL / "l3_junction_mask.npy", hole)


if __name__ == "__main__":
    if sys.argv[1] == "place":
        place(sys.argv[2])
    elif sys.argv[1] == "place2":
        place2(sys.argv[2])
    elif sys.argv[1] == "place2_raw":
        place2_raw(sys.argv[2])
