"""The High Parapet's painted foreground (owner, 28 Nov 2026: "realistic ... nothing should repeat ... even the trees are
not full ... EVERY OBJECT INSIDE THIS WORLD SHOULD BE FILLED").

The street's planes were painted to cover the street's view only; seen from the parapet, the town on the aqueduct plane
(L2) is a pale strip and the stair's landing floats. So the parapet has a painting of its own: the owner's ChatGPT
(thread "Repaint Lower Scene", GPT-6.2, thinking High) repainted only the lower part of the live far view
(ArtDirection/vista/far_ref_R1.6.png, rendered in the editor at the crane's height), keeping the sky, the Titans, the
King, the Queen and the aqueduct where they were; a second turn widened the walkway (v2). Only what is NEW in that
painting is kept, so every Giant and the aqueduct stay the live, animated ones:

  1. register the painting to the far view (SIFT, similarity; it agrees to ~2 px: ChatGPT kept the upper scene);
  2. the matte = where the painting differs from the far view, only the parts joined to the terrace (roofs, olive and
     fig trees, cypresses, the chapel, the dovecote, the wall), filled down every column (nothing see-through under a
     roof), feathered 2 px at the final scale;
  3. the colour comes from the x4 upscale (realesrgan-x4plus, local), cut to the matte's box.

    ~/.venvs/ochrebound/bin/python -I tools/art/vista_parapet.py            # build
Writes unity/.../Art/HeroFrame/vista/parapet.png (RGBA) + parapet.json (its box in the far view's metres) and a check
sheet ArtDirection/vista/parapet_check.png (the layer over the far view, and on a checkerboard).
"""
from __future__ import annotations

import json
from pathlib import Path

import cv2
import numpy as np

ROOT = Path("/mnt/d/ochrebound")
VISTA = ROOT / "ArtDirection/vista"
PAINT = VISTA / "chatgpt_parapet_v2.png"
PAINT_X4 = VISTA / "chatgpt_parapet_v2_x4.png"
FAR = VISTA / "far_ref_R1.6.png"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/vista"
# the far view's own geometry (um/s11/far_ref.cs: R 1.6, camera x 43.44, ortho 3.806867, 3840 x 1218 px)
FAR_R, FAR_CX, FAR_ORTHO = 1.6, 43.44, 3.806867
ZONE_TOP = 640                # far-view px: nothing above this is ever the painting's (the aqueduct's lower deck)
DIFF_ON = 34.0                # Lab distance (after a 3 px blur) above which the painting is new content


def register(paint: np.ndarray, far: np.ndarray) -> np.ndarray:
    s = far.shape[1] / paint.shape[1]
    a = cv2.resize(paint, (far.shape[1], int(round(paint.shape[0] * s))), interpolation=cv2.INTER_CUBIC)
    g1, g2 = (cv2.cvtColor(x, cv2.COLOR_BGR2GRAY) for x in (a, far))
    m1 = np.zeros_like(g1); m1[: int(g1.shape[0] * 0.5)] = 255
    m2 = np.zeros_like(g2); m2[: int(g2.shape[0] * 0.6)] = 255
    sift = cv2.SIFT_create(10000)
    k1, d1 = sift.detectAndCompute(g1, m1); k2, d2 = sift.detectAndCompute(g2, m2)
    good = [m for m, n in cv2.BFMatcher().knnMatch(d1, d2, k=2) if m.distance < 0.75 * n.distance]
    src = np.float32([k1[m.queryIdx].pt for m in good]); dst = np.float32([k2[m.trainIdx].pt for m in good])
    M, inl = cv2.estimateAffinePartial2D(src, dst, method=cv2.RANSAC, ransacReprojThreshold=5.0)
    res = np.hypot(*(cv2.transform(src[None], M)[0] - dst).T)[inl[:, 0] == 1]
    print(f"registered: {int(inl.sum())} inliers, scale {np.hypot(M[0, 0], M[1, 0]):.4f}, "
          f"shift ({M[0, 2]:.1f}, {M[1, 2]:.1f}) px, residual median {np.median(res):.2f} px")
    assert int(inl.sum()) >= 30 and np.median(res) < 3.0, "the painting no longer agrees with the far view"
    # in terms of the painting's own pixels: far = M2 . paint
    M2 = M.copy(); M2[:, :2] *= s
    return M2


def matte(warp: np.ndarray, far: np.ndarray, valid: np.ndarray) -> np.ndarray:
    H = warp.shape[0]
    ref = np.zeros_like(warp); ref[: far.shape[0]] = far
    la = cv2.cvtColor(cv2.GaussianBlur(warp, (0, 0), 3), cv2.COLOR_BGR2LAB).astype(np.float32)
    lb = cv2.cvtColor(cv2.GaussianBlur(ref, (0, 0), 3), cv2.COLOR_BGR2LAB).astype(np.float32)
    d = np.sqrt(((la - lb) ** 2).sum(2))
    d[far.shape[0]:] = 255                                   # below the far view: only the painting exists
    new = (d > DIFF_ON) & valid
    new[:ZONE_TOP] = False
    new = cv2.morphologyEx(new.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    new = cv2.morphologyEx(new, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    # only what is joined to the terrace (the wall runs the whole width at the bottom)
    n, lab = cv2.connectedComponents(new)
    keep = np.unique(lab[H - 40:H - 2][new[H - 40:H - 2] > 0])
    m = np.isin(lab, keep[keep > 0])
    # filled down every column: nothing under a roof or a tree is see-through
    top = np.where(m.any(0), m.argmax(0), H)
    rows = np.arange(H)[:, None]
    m = rows >= top[None, :]
    return m & valid


def main() -> None:
    paint = cv2.imread(str(PAINT)); far = cv2.imread(str(FAR)); big = cv2.imread(str(PAINT_X4))
    assert paint is not None and far is not None and big is not None
    M2 = register(paint, far)
    k = big.shape[1] / paint.shape[1]                         # x4
    # where the painting lands in the far view (it reaches below it)
    corners = cv2.transform(np.float32([[[0, 0], [paint.shape[1], 0], [0, paint.shape[0]], [paint.shape[1], paint.shape[0]]]]), M2)[0]
    H = int(np.floor(corners[:, 1].max())) - 1
    W = far.shape[1]
    warp = cv2.warpAffine(paint, M2, (W, H), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)
    valid = cv2.warpAffine(np.full(paint.shape[:2], 255, np.uint8), M2, (W, H), flags=cv2.INTER_NEAREST) > 0
    m = matte(warp, far, valid)
    ys, xs = np.nonzero(m)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    print(f"matte box in the far view: x {x0}-{x1}, y {y0}-{y1} px (far view {W} x {far.shape[0]})")
    # final scale: the x4 painting's own density, on the far view's grid
    ppm_far = far.shape[0] / (2 * FAR_ORTHO)
    S = k * np.hypot(M2[0, 0], M2[1, 0]) ** -1                 # final px per far px
    Wo, Ho = int(round((x1 - x0) * S)), int(round((y1 - y0) * S))
    # final px -> far px -> painting x4 px
    A = np.array([[1 / S, 0, x0], [0, 1 / S, y0]], np.float64)
    Minv = cv2.invertAffineTransform(M2)                        # far -> paint
    F = np.vstack([Minv, [0, 0, 1]]) @ np.vstack([A, [0, 0, 1]])
    F[:2] *= k                                                  # paint -> paint x4
    col = cv2.warpAffine(big, F[:2], (Wo, Ho), flags=cv2.WARP_INVERSE_MAP | cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE)
    mf = cv2.resize(m[y0:y1, x0:x1].astype(np.float32), (Wo, Ho), interpolation=cv2.INTER_LINEAR)
    mf = cv2.GaussianBlur(mf, (0, 0), 1.2)
    a = np.clip((mf - 0.5) * 2.2 + 0.5, 0, 1)
    a[-int(S * 4):] = 1.0                                     # the terrace runs off the bottom
    rgba = np.dstack([col, (a * 255).astype(np.uint8)])
    OUT.mkdir(parents=True, exist_ok=True)
    cv2.imwrite(str(OUT / "parapet.png"), rgba)
    meta = {
        "source": "ArtDirection/vista/chatgpt_parapet_v2.png (+ x4 realesrgan-x4plus)",
        "far_view": {"file": "ArtDirection/vista/far_ref_R1.6.png", "R": FAR_R, "camera_x": FAR_CX, "ortho": FAR_ORTHO,
                     "px": [W, far.shape[0]], "px_per_m": ppm_far},
        "box_far_px": [int(x0), int(y0), int(x1), int(y1)],
        # metres from the far view's camera centre (x right, y up)
        "box_m": [round((x0 - W / 2) / ppm_far, 4), round((far.shape[0] / 2 - y1) / ppm_far, 4),
                  round((x1 - W / 2) / ppm_far, 4), round((far.shape[0] / 2 - y0) / ppm_far, 4)],
        "px": [Wo, Ho], "px_per_m": round(ppm_far * S, 3),
    }
    (OUT / "parapet.json").write_text(json.dumps(meta, indent=1))
    print(f"wrote {OUT / 'parapet.png'} {Wo}x{Ho} ({meta['px_per_m']} px/m), box {meta['box_m']} m from the camera")
    # check sheet: over the far view, and on a checkerboard
    over = np.zeros((H, W, 3), np.uint8); over[: far.shape[0]] = far
    a_small = cv2.resize(a, (x1 - x0, y1 - y0))[..., None]
    c_small = cv2.resize(col, (x1 - x0, y1 - y0), interpolation=cv2.INTER_AREA)
    over[y0:y1, x0:x1] = (c_small * a_small + over[y0:y1, x0:x1] * (1 - a_small)).astype(np.uint8)
    cb = ((np.indices((y1 - y0, x1 - x0)).sum(0) // 24) % 2 * 60 + 120).astype(np.uint8)[..., None].repeat(3, 2)
    chk = (c_small * a_small + cb * (1 - a_small)).astype(np.uint8)
    sheet = np.vstack([cv2.resize(over, (1920, int(H * 1920 / W))), cv2.resize(chk, (1920, int((y1 - y0) * 1920 / (x1 - x0))))])
    cv2.imwrite(str(VISTA / "parapet_check.png"), sheet)


if __name__ == "__main__":
    main()
