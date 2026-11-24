"""The porter's job (owner, 24 Nov: "he is just walking here and there; some action should be done"): keyframes for the
Flow clips, all in the exact frame of his loaded walk loop (cinematic/opening/flip_porter_frame.png, 1280x720, flat
beige backdrop), so every clip's first and last frames are shared and the flipbooks chain without a pop.

    ~/.venvs/ochrebound/bin/python -I tools/art/porter_keys.py register RAW.png OUT.png [--legs]

register: ChatGPT's repaint is scaled to 1280x720, aligned onto the loaded frame by SIFT (similarity, on the legs,
which the repaints keep), its backdrop keyed (soft Lab distance from its own border) and laid on the loop's exact
backdrop colour.
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
JOB = ROOT / "cinematic/porter_job"
W0 = JOB / "W0_loaded.png"
BG = np.array([196, 182, 160], np.float32)


def load(p):
    return np.asarray(Image.open(p).convert("RGB"))


def key(rgb, bg=None):
    """Alpha of everything that is not the flat backdrop (soft Lab distance, closed, feathered)."""
    if bg is None:
        b = np.concatenate([rgb[:12].reshape(-1, 3), rgb[-12:].reshape(-1, 3), rgb[:, :12].reshape(-1, 3), rgb[:, -12:].reshape(-1, 3)])
        bg = np.median(b, 0)
    lab = cv2.cvtColor(rgb, cv2.COLOR_RGB2LAB).astype(np.float32)
    lb = cv2.cvtColor(np.uint8([[bg]]), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
    d = np.sqrt(((lab - lb) ** 2).sum(2))
    a = np.clip((d - 9.0) / 14.0, 0, 1)
    m = (a > 0.5).astype(np.uint8)
    n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
    keep = np.zeros_like(m, bool)
    for i in range(1, n):
        if st[i, 4] > 400:
            keep |= lab_ == i
    keep = cv2.dilate(keep.astype(np.uint8), np.ones((7, 7), np.uint8)).astype(bool)
    return a * keep, bg


def register(raw, out, legs=True):
    ref = load(W0)
    im = cv2.resize(load(raw), (1280, 720), interpolation=cv2.INTER_AREA)
    sift = cv2.SIFT_create(4000)
    mask = np.zeros((720, 1280), np.uint8)
    if legs:
        mask[470:660, 420:900] = 255                     # boots and shins: the repaint keeps them
    else:
        mask[100:660, 420:900] = 255
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(im, cv2.COLOR_RGB2GRAY), mask)
    k0, d0 = sift.detectAndCompute(cv2.cvtColor(ref, cv2.COLOR_RGB2GRAY), mask)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.75 * n.distance]
    src = np.float32([k1[m.queryIdx].pt for m in good]); dst = np.float32([k0[m.trainIdx].pt for m in good])
    M, inl = cv2.estimateAffinePartial2D(src, dst, method=cv2.RANSAC, ransacReprojThreshold=3.0)
    s = float(np.hypot(M[0, 0], M[0, 1])); ang = float(np.degrees(np.arctan2(M[1, 0], M[0, 0])))
    print(f"register {Path(raw).name}: {int(inl.sum())}/{len(good)} inliers, scale {s:.3f}, rotation {ang:.2f} deg, shift {M[0, 2]:.1f},{M[1, 2]:.1f}")
    a, bg = key(im)
    rgba = np.dstack([im.astype(np.float32), a * 255])
    w = cv2.warpAffine(rgba, M, (1280, 720), flags=cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0))
    al = w[..., 3:4] / 255
    comp = w[..., :3] * al + BG * (1 - al)
    Image.fromarray(np.clip(comp, 0, 255).astype(np.uint8)).save(out)
    return M


if __name__ == "__main__":
    if sys.argv[1] == "register":
        register(sys.argv[2], sys.argv[3], "--body" not in sys.argv)


def compose():
    """E1s = E1 with the sack from ChatGPT's K2 (registered on his boots) lying ahead of him; mirrored keys for the
    walk back. LIFT starts on mirror(E1s) (facing left, the sack ahead of him); DROP ends on mirror(E1) with the sack
    where he set it down (behind him, unmirrored); the empty loop is E1 (played mirrored for the walk back)."""
    e1 = load(JOB / "E1_empty.png").astype(np.float32)
    register(JOB / "K2_sack_raw.png", JOB / "K2_sack_reg.png")
    k2 = load(JOB / "K2_sack_reg.png")
    a_e1, _ = key(e1.astype(np.uint8), BG)
    a_k2, _ = key(k2, BG)
    xs = np.nonzero(a_e1[560:660].max(0) > 0.5)[0]
    toe = int(xs.max())                                   # his front boot's toe (E1, facing right)
    m = (a_k2 > 0.5).astype(np.uint8); m[:, :toe + 4] = 0
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
    big = 1 + int(np.argmax(st[1:, 4]))
    sack = cv2.dilate((lab == big).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    sa = a_k2 * sack
    x0, y0, w, h = st[big, :4]
    print(f"sack: x {x0}..{x0 + w}, y {y0}..{y0 + h}, his toe at x {toe}, body x {xs.min()}..{toe}")
    s4 = np.dstack([k2.astype(np.float32), sa * 255])
    np.save(JOB / "sack_rgba.npy", s4)

    def over(base, top):
        al = top[..., 3:4] / 255
        return top[..., :3] * al + base * (1 - al)
    e1s = over(e1, s4)
    Image.fromarray(np.clip(e1s, 0, 255).astype(np.uint8)).save(JOB / "E1s_sack_ahead.png")
    Image.fromarray(np.clip(e1s[:, ::-1], 0, 255).astype(np.uint8)).save(JOB / "L0_lift_first.png")     # facing left, sack ahead
    d_last = over(e1[:, ::-1], s4)                                                                         # facing left, sack behind
    Image.fromarray(np.clip(d_last, 0, 255).astype(np.uint8)).save(JOB / "D1_drop_last.png")
    a_m = a_e1[:, ::-1]
    overlap = ((a_m > 0.5) & (sa > 0.5)).sum()
    print("drop-last overlap of his back heel and the sack (px):", int(overlap))


if __name__ == "__main__" and sys.argv[1] == "compose":
    compose()
