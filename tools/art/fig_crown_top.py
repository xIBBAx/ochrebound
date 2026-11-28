"""The fig over the dye-makers' stair, completed (owner, 28 Nov 2026, on the climb to the High Parapet: "a half cut tree
is shown ... show everything completely, nothing should be cut in half").

The street's painting (L4, panels 3 and 4) ends in a straight line at texture row 190: the fig's crown was sliced flat
there. In the street that line sits exactly on the frame's top edge, but the crane to the parapet lowers the street and
showed it. The owner's ChatGPT (thread "Repaint Lower Scene", GPT-6.2, thinking High) painted the rest of the crown over
the plate's own top edge on flat magenta (ArtDirection/vista/crown/crown_in.png -> chatgpt_crown_v1.png). Here it is
registered back (SIFT + RANSAC affine on the untouched lower part, < 1.5 px), keyed off the magenta with the spill taken
out, and joined to the original crown along a minimum-difference seam a little under the old cut (never the straight
line itself). The result is one sprite on the street plane (Plane L4, order -29, above both panels), placed by
HeroFrameBuilder.FigCrownTop() from crown_top.json; the plates themselves are untouched.

    ~/.venvs/ochrebound/bin/python -I tools/art/fig_crown_top.py
"""
from __future__ import annotations

import json
from pathlib import Path

import cv2
import numpy as np

ROOT = Path("/mnt/d/ochrebound")
CROWN = ROOT / "ArtDirection/vista/crown"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/Panel4"
X0, PAD = -300, 360             # crown_in.png: panel-4 texture columns from X0, PAD magenta rows above texture row 0
PPM = 4096 / (47.14 - 28.46)    # the street plates' density (px per m)
P4_X0, P4_TOP = 40.95, 8.48      # panel 4's world left edge and top (at rest, before any vista drop)
CUT_MAX = 297 + 2               # the plates' straight cut rows (190, and 297 on panel 3's step)
BAND = (6, 90)                  # the seam stays this many rows under each column's cut


def main() -> None:
    src = cv2.imread(str(CROWN / "crown_in.png")); orig = cv2.imread(str(CROWN / "crown_in_rgba.png"), cv2.IMREAD_UNCHANGED)
    paint = cv2.imread(str(CROWN / "chatgpt_crown_v1.png"))
    H, W = src.shape[:2]
    orig = np.pad(orig, ((H - orig.shape[0], 0), (0, 0), (0, 0)))              # the plate's rows under the PAD headroom
    s = W / paint.shape[1]
    a2 = cv2.resize(paint, (W, int(round(paint.shape[0] * s))), interpolation=cv2.INTER_CUBIC)
    m = np.zeros((H, W), np.uint8); m[PAD + 200:] = 255
    sift = cv2.SIFT_create(15000)
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(a2, cv2.COLOR_BGR2GRAY), None)
    k2, d2 = sift.detectAndCompute(cv2.cvtColor(src, cv2.COLOR_BGR2GRAY), m)
    good = [p for p, q in cv2.BFMatcher().knnMatch(d1, d2, k=2) if p.distance < 0.75 * q.distance]
    sp = np.float32([k1[g.queryIdx].pt for g in good]); dp = np.float32([k2[g.trainIdx].pt for g in good])
    M, inl = cv2.estimateAffine2D(sp, dp, method=cv2.RANSAC, ransacReprojThreshold=4.0)
    res = np.hypot(*(cv2.transform(sp[None], M)[0] - dp).T)[inl[:, 0] == 1]
    print(f"registered: {int(inl.sum())} inliers of {len(good)}, residual median {np.median(res):.2f} px, M {np.round(M, 4).tolist()}")
    assert int(inl.sum()) >= 200 and np.median(res) < 1.5, "the repaint does not sit on the plate"
    warp = cv2.warpAffine(a2, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_CONSTANT, borderValue=(255, 0, 255))
    # key: magenta excess min(B, R) - G, 1 on the clear, the leaves' own (green-yellow: negative) on the tree
    f = warp.astype(np.float32) / 255
    v = np.minimum(f[..., 0], f[..., 2]) - f[..., 1]
    bg = float(np.median(v[:60, :])); fg = float(np.percentile(v[PAD + 260:PAD + 420, 600:1400], 50))
    a = np.clip((bg - 0.04 - v) / max(1e-3, bg - 0.04 - fg), 0, 1)
    a = cv2.GaussianBlur(a, (0, 0), 0.6)
    mag = np.array([1.0, 0.0, 1.0], np.float32)
    col = np.clip((f - (1 - a[..., None]) * mag) / np.maximum(a[..., None], 1e-3), 0, 1)     # spill out
    col[a < 0.02] = 0
    print(f"key: clear {bg:.3f}, leaves {fg:.3f}")

    oa = orig[..., 3].astype(np.float32) / 255
    top = np.where((oa > 0.5).any(0), (oa > 0.5).argmax(0) - PAD, H)            # each column's first painted row (texture rows)
    cut_cols = (top <= CUT_MAX)                                               # columns the straight cut runs through
    # the seam: a left-to-right path through the band under the cut, where the repaint and the plate agree most
    o_rgb = orig[..., :3].astype(np.float32) / 255
    err = cv2.GaussianBlur(np.abs(o_rgb - col).sum(2) * (oa > 0.5) + (1 - (oa > 0.5)) * 3.0, (0, 0), 2.0)
    seam = np.full(W, -1, np.int32)
    xs = np.nonzero(cut_cols)[0]
    if len(xs):
        for run in np.split(xs, np.nonzero(np.diff(xs) > 1)[0] + 1):
            lo = np.array([PAD + top[x] + BAND[0] for x in run]); hi = np.array([PAD + top[x] + BAND[1] for x in run])
            y0, y1 = int(lo.min()), int(hi.max())
            C = err[y0:y1, run[0]:run[-1] + 1].copy()
            for j, x in enumerate(run):
                C[:lo[j] - y0, j] = 1e6; C[hi[j] - y0:, j] = 1e6
            D = C.copy(); back = np.zeros(C.shape, np.int8)
            for j in range(1, C.shape[1]):
                prev = D[:, j - 1]
                cand = np.stack([np.r_[1e9, prev[:-1]], prev, np.r_[prev[1:], 1e9]])
                back[:, j] = cand.argmin(0) - 1
                D[:, j] += cand.min(0)
            r = int(D[:, -1].argmin())
            for j in range(C.shape[1] - 1, -1, -1):
                seam[run[0] + j] = y0 + r
                r = int(np.clip(r + back[r, j], 0, C.shape[0] - 1))
    yy = np.arange(H)[:, None]
    # the sprite: the repaint above the seam on cut columns; elsewhere only where the plate is clear (never over it)
    keep = np.where(seam[None, :] >= 0, (yy < seam[None, :]).astype(np.float32), (oa < 0.02).astype(np.float32))
    keep = cv2.GaussianBlur(keep, (0, 0), 2.0)
    xs_c = np.nonzero(cut_cols)[0]
    span = np.zeros(W, np.float32); span[max(0, xs_c.min() - 160):min(W, xs_c.max() + 160)] = 1   # the crown's columns only
    span = cv2.GaussianBlur(span[None, :], (0, 0), 20)[0]
    alpha = a * keep * span[None, :]
    alpha[: max(0, int(np.nonzero(a.max(1) > 0.1)[0].min()) - 4)] = 0
    alpha[alpha < 0.03] = 0                                                   # no faint tail far under the crown
    ys, xs2 = np.nonzero(alpha > 0)
    bx0, by0, bx1, by1 = xs2.min() - 2, ys.min() - 2, xs2.max() + 3, ys.max() + 3
    rgba = np.dstack([(col * 255 + 0.5).astype(np.uint8), (np.clip(alpha, 0, 1) * 255 + 0.5).astype(np.uint8)])[by0:by1, bx0:bx1]
    cv2.imwrite(str(OUT / "crown_top.png"), rgba)
    wx0 = P4_X0 + (X0 + bx0) / PPM; wy0 = P4_TOP - (by1 - PAD) / PPM
    meta = {"file": "crown_top.png", "px_per_m": PPM, "world_bottom_left": [round(wx0, 4), round(wy0, 4)],
            "tex_left_px": int(X0 + bx0), "tex_bottom_row": int(by1 - PAD), "tex_h": 2048,
            "plane": "Plane L4", "order": -29, "plate": "L4 (panel 4)", "seam_cols": int((seam >= 0).sum()),
            "rise_above_cut_m": round((PAD + 190 - by0) / PPM, 3)}
    (OUT / "crown_top.json").write_text(json.dumps(meta, indent=1))
    print(json.dumps(meta))
    # proof: the plate with the crown, over a sky tone and over magenta
    for name, bgc in (("crown_check_sky.png", (235, 215, 190)), ("crown_check_mag.png", (255, 0, 255))):
        canvas = np.zeros((H, W, 3), np.float32); canvas[:] = bgc
        canvas = o_rgb * 255 * oa[..., None] + canvas * (1 - oa[..., None])
        full = np.zeros((H, W, 4), np.float32); full[by0:by1, bx0:bx1] = rgba
        aa = full[..., 3:4] / 255
        canvas = full[..., :3] * aa + canvas * (1 - aa)
        cv2.imwrite(str(CROWN / name), canvas.astype(np.uint8))


if __name__ == "__main__":
    main()
