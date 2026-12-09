#!/usr/bin/env python3
"""The title folio as five depth planes for the page (9 Dec 2026; supersedes folio_parallax.py's three).

    folio_depth.py FOLIO MID BACK RIDGE SKY OUTDIR

Each repaint takes one more layer out of the drawing (made one from the other, in order):
  MID    the near roofs taken out          BACK   ... and the aqueduct and the town
  RIDGE  ... and the sleeping giant        SKY    ... and the clouds
All four are registered onto the folio (SIFT + RANSAC homography). The page stacks, back to front:
  far     the folio itself (already loaded) with a patch of SKY where something nearer can move off it
  clouds  ink only: how much the clouds darken the paper, multiplied onto the far plane, so the clouds drift and the
          paper grain stays put
  titan   ink only, the same way: the sleeping giant breathes on his ridge without his paper moving
  town    the aqueduct and the hill and lower town, cut out (the folio's own pixels; behind the roofs, MID)
  near    the near roofs, cut out (the folio's own pixels)
A plane carries what lies behind a nearer one only in the strip the parallax can uncover (RING px), never the whole
area. At rest the stack IS the folio (the script measures it). Writes content-hashed webps, folio_depth.json and a
preview of the masks into OUTDIR.
"""
import hashlib
import json
import sys
from pathlib import Path

import cv2
import numpy as np

# where each plane may be (folio fractions x, y): a repaint also redraws a little elsewhere, and only the change inside
# its region belongs to that plane
NEAR_ZONE = [(0.40, 1.0), (0.40, 0.86), (0.46, 0.81), (0.53, 0.76), (0.60, 0.73), (0.70, 0.70), (0.76, 0.62), (0.80, 0.53),
             (0.83, 0.47), (0.88, 0.45), (0.90, 0.36), (0.94, 0.33), (0.97, 0.38), (1.0, 0.40), (1.0, 1.0)]
TOWN_ZONE = [(0.20, 0.56), (0.40, 0.47), (0.55, 0.36), (0.66, 0.31), (1.0, 0.31), (1.0, 1.0), (0.20, 1.0)]
TITAN_ZONE = [(0.50, 0.06), (1.0, 0.06), (1.0, 0.36), (0.50, 0.36)]
SKY_ZONE = [(0.18, 0.0), (1.0, 0.0), (1.0, 0.22), (0.18, 0.22)]
RING = {"near": 56, "town": 40, "titan": 20, "clouds": 90}                # px of a nearer plane's edge the planes behind fill


def load(p):
    im = cv2.imread(str(p), cv2.IMREAD_COLOR)
    if im is None:
        sys.exit(f"cannot read {p}")
    return im


def register(src, ref):
    g1, g2 = cv2.cvtColor(src, cv2.COLOR_BGR2GRAY), cv2.cvtColor(ref, cv2.COLOR_BGR2GRAY)
    s = 1600 / ref.shape[1]
    sx, sy = s * ref.shape[1] / src.shape[1], s * ref.shape[0] / src.shape[0]
    a, b = cv2.resize(g1, None, fx=sx, fy=sy), cv2.resize(g2, None, fx=s, fy=s)
    sift = cv2.SIFT_create(6000)
    k1, d1 = sift.detectAndCompute(a, None)
    k2, d2 = sift.detectAndCompute(b, None)
    good = [x for x, y in cv2.BFMatcher().knnMatch(d1, d2, k=2) if x.distance < 0.72 * y.distance]
    H, inl = cv2.findHomography(np.float32([k1[x.queryIdx].pt for x in good]), np.float32([k2[x.trainIdx].pt for x in good]), cv2.RANSAC, 2.0)
    Hf = np.diag([1 / s, 1 / s, 1.0]) @ H @ np.diag([sx, sy, 1.0])
    return cv2.warpPerspective(src, Hf, (ref.shape[1], ref.shape[0]), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT), int(inl.sum()), len(good)


def change(a, b, thr):
    return (cv2.GaussianBlur(np.abs(a.astype(np.int16) - b.astype(np.int16)).max(axis=2).astype(np.uint8), (0, 0), 3) > thr).astype(np.uint8)


def clean(m, close, min_area):
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (close, close)))
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
    keep = np.zeros_like(m)
    for i in range(1, n):
        if st[i, cv2.CC_STAT_AREA] >= min_area:
            keep[lab == i] = 1
    filled = keep.copy()
    cnts, _ = cv2.findContours(keep, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    cv2.drawContours(filled, cnts, -1, 1, thickness=cv2.FILLED)
    return filled


def disk(r):
    return cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))


def feather(m, px):
    return np.clip(cv2.GaussianBlur(cv2.dilate(m, disk(px)).astype(np.float32), (0, 0), px * 0.6), 0, 1)


def ring(m, r):
    """The strip of a nearer plane's area its movement can uncover: r px inside its edge."""
    return (m & (1 - cv2.erode(m, disk(r)))).astype(np.uint8)


def encode(img, out, stem, q=80):
    ok, buf = cv2.imencode(".webp", img, [cv2.IMWRITE_WEBP_QUALITY, q])
    data = buf.tobytes()
    name = f"{stem}.{hashlib.sha256(data).hexdigest()[:10]}.webp"   # /menu/* is cached for a year: the name is the content
    for old in out.glob(f"{stem}.*.webp"):
        old.unlink()
    (out / name).write_bytes(data)
    return name, len(data)


def crop_box(alpha, pad=2):
    ys, xs = np.where(alpha > 0.004)
    x0, y0 = max(0, int(xs.min()) - pad), max(0, int(ys.min()) - pad)
    x1, y1 = min(alpha.shape[1], int(xs.max()) + 1 + pad), min(alpha.shape[0], int(ys.max()) + 1 + pad)
    return x0, y0, x1, y1


def cutout(rgb, alpha, out, stem):
    x0, y0, x1, y1 = crop_box(alpha)
    rgba = cv2.cvtColor(rgb[y0:y1, x0:x1], cv2.COLOR_BGR2BGRA)
    rgba[..., 3] = np.clip(alpha[y0:y1, x0:x1] * 255 + 0.5, 0, 255).astype(np.uint8)
    name, size = encode(rgba, out, stem)
    return {"file": name, "box": [x0, y0, x1 - x0, y1 - y0], "blend": "normal"}, size


def ink(fg, bg, mask, out, stem):
    """How much the ink darkens the paper (fg = bg * factor), white elsewhere: the page multiplies it onto the plane below."""
    f = np.clip((fg.astype(np.float32) + 1) / (bg.astype(np.float32) + 1), 0, 1)
    m = mask[..., None]
    factor = (f * m + (1 - m)) * 255
    x0, y0, x1, y1 = crop_box(mask)
    name, size = encode(np.clip(factor[y0:y1, x0:x1] + 0.5, 0, 255).astype(np.uint8), out, stem, 84)
    return {"file": name, "box": [x0, y0, x1 - x0, y1 - y0], "blend": "multiply"}, size, factor / 255


def main():
    if len(sys.argv) != 7:
        sys.exit(__doc__)
    folio = load(sys.argv[1]); out = Path(sys.argv[6]); out.mkdir(parents=True, exist_ok=True)
    # each repaint against the one it was made from (registered already): they share far more than any one shares
    # with the folio once the town is gone
    L = [folio]
    for p in sys.argv[2:6]:
        im, inl, good = register(load(p), L[-1])
        print(f"registered {Path(p).name}: {inl}/{good} inliers")
        L.append(im)
    mid, back, ridge, sky = L[1:]
    H, W = folio.shape[:2]
    area = H * W

    def zone(pts):
        m = np.zeros((H, W), np.uint8)
        cv2.fillPoly(m, [np.int32([[x * W, y * H] for x, y in pts])], 1)
        return m

    near = clean(change(folio, mid, 22) & zone(NEAR_ZONE), 61, area // 400) & zone(NEAR_ZONE)
    town = clean(change(mid, back, 22) & zone(TOWN_ZONE), 31, area // 400) & zone(TOWN_ZONE) & (1 - near)
    titan = clean(change(back, ridge, 16) & zone(TITAN_ZONE), 21, area // 2000) & zone(TITAN_ZONE)
    clouds = clean(change(ridge, sky, 10) & zone(SKY_ZONE), 21, area // 4000) & zone(SKY_ZONE) & (1 - titan)

    near_a = feather(near, 14)
    town_a = feather(np.maximum(town, ring(near, RING["near"])), 6)
    # town: the folio's pixels; where it shows behind the roofs, MID (the town continued)
    town_rgb = np.where(near[..., None] > 0, mid, folio)
    # far patch: SKY wherever something nearer can move off it, and under the whole of the giant and the clouds (the
    # ink planes multiply onto clean paper and ridge)
    # ink planes: soft masks; under them the far plane must be paper (and ridge) at least as light as the folio, so the
    # ink factor folio / paper is never above 1 and the multiply gives the folio back exactly at rest
    titan_soft = feather(titan, 8)
    clouds_soft = feather(clouds, 14)
    under = np.where(titan[..., None] > 0, ridge, sky).astype(np.float32)
    ink_m = np.maximum(titan_soft, clouds_soft)
    paper = np.maximum(under, folio.astype(np.float32))
    far_rgb = np.where(np.maximum(ring(near, RING["near"]), ring(town, RING["town"]))[..., None] > 0, sky.astype(np.float32), folio.astype(np.float32))
    far_rgb = far_rgb * (1 - ink_m[..., None]) + paper * ink_m[..., None]
    far_m = np.maximum.reduce([ring(near, RING["near"]), ring(town, RING["town"]), (ink_m > 0.004).astype(np.uint8)])
    far_a = np.maximum(feather(np.maximum(ring(near, RING["near"]), ring(town, RING["town"])), 10), ink_m)
    far_rgb = np.clip(far_rgb, 0, 255).astype(np.uint8)

    plates, sizes = {}, {}
    plates["far"], sizes["far"] = cutout(far_rgb, far_a, out, "folio_far")
    plates["clouds"], sizes["clouds"], cl_f = ink(folio, far_rgb, clouds_soft, out, "folio_clouds")
    plates["titan"], sizes["titan"], ti_f = ink(folio, far_rgb, titan_soft, out, "folio_titan")
    plates["town"], sizes["town"] = cutout(town_rgb, town_a, out, "folio_town")
    plates["near"], sizes["near"] = cutout(folio, near_a, out, "folio_near")
    # the giant breathes about his belly: the bottom middle of his own drawing
    ys, xs = np.where(titan > 0)
    tb = plates["titan"]["box"]
    plates["titan"]["pivot"] = [round((xs.mean() - tb[0]) / tb[2], 4), round((ys.max() - tb[1]) / tb[3], 4)]

    # the rest composite, as the page draws it
    comp = folio.astype(np.float32)
    comp = comp * (1 - far_a[..., None]) + far_rgb * far_a[..., None]
    comp = comp * cl_f
    comp = comp * ti_f
    comp = comp * (1 - town_a[..., None]) + town_rgb * town_a[..., None]
    comp = comp * (1 - near_a[..., None]) + folio * near_a[..., None]
    err = np.abs(comp - folio).max(axis=2)
    for k in plates:
        plates[k]["box"] = [int(v) for v in plates[k]["box"]]
    depth = {"size": [W, H], "plates": plates}
    (out / "folio_depth.json").write_text(json.dumps(depth, separators=(",", ":")))
    print("data-depth:", json.dumps(depth, separators=(",", ":")))
    print(f"bytes {sizes} (total {sum(sizes.values()) / 1e6:.2f} MB)")
    print(f"rest composite vs folio: max {err.max():.1f}/255, mean {err.mean():.3f}, pixels > 3: {(err > 3).mean() * 100:.3f}%")
    prev = np.dstack([near * 255, town * 255, np.maximum(titan, clouds) * 255]).astype(np.uint8)
    cv2.imwrite(str(out / "masks_preview.jpg"), cv2.resize(prev, None, fx=0.25, fy=0.25))


if __name__ == "__main__":
    main()
