"""Night of the Basin (5 Dec 2026): each artisan's stall with nobody in it, for the night when the workers have gone home.

A boxed worker's base drawing (Art/HeroFrame/flipbooks/KEY/base.png) holds the worker at rest in the stall; the night needs
the same stall empty. The base was laid on a flat grey-green canvas (KEY_in.png, layout.json) and Google Flow painted the
worker out (KEY_out.png, the same canvas, ledger: D:/ochrebound-handoff/night_mode/LEDGER.md). Here the edit is:
  * registered onto the input canvas (SIFT, similarity: Flow resizes and may nudge the frame),
  * sampled back onto the base drawing's own pixels (its size, its place, so the night sprite lies exactly on it),
  * colour-fitted per channel onto the original where nothing changed (Flow's repaint drifts a little in tone),
  * used ONLY where the worker was (strong change, closed and feathered), everywhere else the original pixels stay,
  * and with the base's alpha everywhere: the plate behind a cut-out has a hole in its shape, so a night drawing never
    clears a texel; a worker who stood free of the stall (her own island) stays as drawn, one quiet figure after curfew.
Flow's own mark (lower right of its canvas) never reaches a drawing: the base sits in the left 76 % of the canvas.

    ~/.venvs/ochrebound/bin/python -I tools/art/night_stalls.py [SRC_DIR]   (default D:/ochrebound-handoff/night_mode/stalls)
Writes unity/Ochrebound/Assets/Ochrebound/Art/Night/stalls/KEY.png and a check sheet SRC_DIR/check_KEY.jpg.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hero_frame_grade as hg  # noqa: E402  (srgb_to_linear, linear_to_srgb, edge_premultiply: the cut-out rule)

ROOT = Path("/mnt/d/ochrebound")
FLIP = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Night/stalls"
BG = np.float32([118, 124, 112])          # the canvas colour night_stalls inputs were laid on


def register(src, dst):
    """Similarity transform taking src (Flow's output) onto dst (the input canvas)."""
    s = cv2.SIFT_create(10000)
    g = lambda a: cv2.cvtColor(a, cv2.COLOR_RGB2GRAY)
    k1, d1 = s.detectAndCompute(g(src), None)
    k0, d0 = s.detectAndCompute(g(dst), None)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    p1 = np.float32([k1[m.queryIdx].pt for m in good]); p0 = np.float32([k0[m.trainIdx].pt for m in good])
    M, inl = cv2.estimateAffinePartial2D(p1, p0, ransacReprojThreshold=2.5)
    return M, len(good), int(inl.sum())


def one(key, src_dir, lay):
    base = np.asarray(Image.open(FLIP / key / "base.png").convert("RGBA")).astype(np.float32)
    # the base is stored premultiplied in linear light (hero_frame_grade.edge_premultiply: the cut-out materials blend
    # One / OneMinusSrcAlpha): back to straight colour for the work; the result is premultiplied the same way at the end
    a0 = base[..., 3:4] / 255
    lin = hg.srgb_to_linear(base[..., :3] / 255) / np.maximum(a0, 1 / 255)
    base[..., :3] = np.where(a0 > 1 / 255, hg.linear_to_srgb(np.clip(lin, 0, 1)) * 255, base[..., :3])
    canvas = np.asarray(Image.open(src_dir / f"{key}_in.png").convert("RGB"))
    edit = np.asarray(Image.open(src_dir / f"{key}_out.png").convert("RGB"))
    CH, CW = canvas.shape[:2]
    M, n, ni = register(edit, canvas)
    # canvas px of a base px: xy + (b - bbox0) * s ; compose: base -> canvas -> edit (inverse of M)
    L = lay[key]; s = L["scale"]; x0, y0 = L["xy"]; bx0, by0 = L["bbox"][:2]
    B2C = np.float64([[s, 0, x0 - bx0 * s], [0, s, y0 - by0 * s], [0, 0, 1]])
    E2C = np.vstack([M, [0, 0, 1]])
    B2E = np.linalg.inv(E2C) @ B2C
    H, W = base.shape[:2]
    shrink = float(np.hypot(*B2E[0, :2]))          # edit px per base px (> 1: the edit is sampled down, so pre-blur it)
    src_e = cv2.GaussianBlur(edit.astype(np.float32), (0, 0), 0.45 * shrink) if shrink > 1 else edit.astype(np.float32)
    # dst(base px) = edit(B2E . base px)
    e = cv2.warpAffine(src_e, B2E[:2], (W, H), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP, borderMode=cv2.BORDER_REPLICATE)
    rgb, a = base[..., :3], base[..., 3] / 255
    solid = a > 0.5
    # where the worker was: strong, coherent change (blurred colour distance), inside the drawing
    d = np.linalg.norm(cv2.GaussianBlur(e, (0, 0), 2.0) - cv2.GaussianBlur(rgb, (0, 0), 2.0), axis=2)
    calm = solid & (d < np.percentile(d[solid], 60))
    fit = np.empty_like(e)
    for c in range(3):
        A = np.vstack([e[..., c][calm], np.ones(calm.sum())]).T
        g_, o_ = np.linalg.lstsq(A, rgb[..., c][calm], rcond=None)[0]
        fit[..., c] = e[..., c] * g_ + o_
    d = np.linalg.norm(cv2.GaussianBlur(fit, (0, 0), 2.0) - cv2.GaussianBlur(rgb, (0, 0), 2.0), axis=2)
    m = ((d > 22) & solid).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    nlab, lab, st, _ = cv2.connectedComponentsWithStats(m)
    keep = np.zeros_like(m)
    for i in range(1, nlab):
        if st[i, cv2.CC_STAT_AREA] >= 0.004 * solid.sum():
            keep[lab == i] = 1
    keep = cv2.morphologyEx(keep, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (31, 31)))
    # a worker is one body: fill what the change outlines (a face whose tone matched the wall behind stays otherwise)
    ff = np.pad(keep, 1).copy(); cv2.floodFill(ff, None, (0, 0), 2); keep = np.where(ff[1:-1, 1:-1] == 2, 0, 1).astype(np.uint8)
    keep = cv2.dilate(keep, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15)))
    w = cv2.GaussianBlur(keep.astype(np.float32), (0, 0), 3.0) * (keep.max() > 0)
    w = np.clip(w * 1.6, 0, 1)
    # the tone, fitted again on what is certainly untouched: the drawing's own pixels outside the worker's place, which
    # meet the street plate exactly (5 Dec 2026: the reader's wall came out pale against the plate, a ghost of her
    # outline, when the first fit was taken from too few calm pixels)
    # and on the cut-out's own edge band (every base carries a margin of the plate's wall round its figure, the part that
    # must meet the plate): for the reader nearly the whole drawing changed and the untouched rim alone was too small
    edge = solid & (cv2.erode(solid.astype(np.uint8), np.ones((21, 21), np.uint8)) == 0)
    rim = (solid & (cv2.dilate(keep, np.ones((9, 9), np.uint8)) == 0)) | edge
    if rim.sum() > 0.02 * solid.sum():
        for c in range(3):
            x_, y_ = e[..., c][rim], rgb[..., c][rim]
            sel = np.ones(x_.shape, bool)
            for _ in range(2):          # robust: the worst 30 % (a shawl or a hand reaching the edge) out, fitted again
                A = np.vstack([x_[sel], np.ones(sel.sum())]).T
                g_, o_ = np.linalg.lstsq(A, y_[sel], rcond=None)[0]
                res = np.abs(x_ * g_ + o_ - y_); sel = res <= np.percentile(res, 70)
            fit[..., c] = e[..., c] * g_ + o_
    # The night drawing keeps the base's alpha EVERYWHERE (5 Dec 2026): the street plate behind every cut-out has a hole in
    # its shape (the base covers it by day) and behind that hole lies the Arch View, an unlit daylight valley; any texel
    # made clear here opened it at night as a bright silhouette (the reader's "ghost"). So where Flow painted only its
    # canvas grey-green (a worker who stood free of the stall, her own island: the press's assistant), nothing can be
    # painted that belongs there: that island keeps the base as it is (she stays, one quiet figure after curfew).
    gone = np.zeros(solid.shape, bool)
    nil, il, ist, _ = cv2.connectedComponentsWithStats((a > 0.02).astype(np.uint8))
    for i in range(1, nil):
        isl = il == i
        if ist[i, cv2.CC_STAT_AREA] > 500 and (w[isl] > 0.5).mean() > 0.70 and ist[i, cv2.CC_STAT_AREA] < 0.35 * solid.sum():
            gone |= isl
            print(f"{key}: island {i} ({ist[i, cv2.CC_STAT_AREA]} px) was the worker alone: kept as drawn (no plate behind it)", flush=True)
    w = np.where(cv2.dilate(gone.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0, 0.0, w)
    out_rgb = fit * w[..., None] + rgb * (1 - w[..., None])
    out_a = a
    clear = np.ones_like(a)
    out = np.dstack([np.clip(out_rgb, 0, 255), np.clip(out_a * 255, 0, 255)]).astype(np.uint8)
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(out, "RGBA").save(OUT / f"{key}.png")
    hg.edge_premultiply(OUT / f"{key}.png")      # as every cut-out the street draws (5 Dec 2026: written straight, a part-
                                                 # clear wall under the premultiplied blend glowed white, a ghost of the reader)
    # check sheet: day base, night base, the replaced region, all over a mid street tone
    def on(rgba):
        f = rgba[..., 3:4].astype(np.float32) / 255
        return (rgba[..., :3] * f + np.float32([96, 84, 70]) * (1 - f)).astype(np.uint8)
    sheet = np.concatenate([on(base.astype(np.uint8)), on(out), (np.dstack([w] * 3) * 255).astype(np.uint8)], 1)
    Image.fromarray(sheet).save(src_dir / f"check_{key}.jpg", quality=88)
    print(f"{key}: {W}x{H}, SIFT {n} matches / {ni} inliers, scale {np.hypot(*M[0, :2]):.4f}, "
          f"replaced {float((w > 0.5).sum()) / solid.sum() * 100:.1f} % of the drawing, cleared {float(((1 - clear) * w > 0.5).sum())} px",
          flush=True)


if __name__ == "__main__":
    src = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/mnt/d/ochrebound-handoff/night_mode/stalls")
    lay = json.loads((src / "layout.json").read_text())
    for k in lay:
        if (src / f"{k}_out.png").exists():
            one(k, src, lay)
