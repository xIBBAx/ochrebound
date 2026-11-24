"""The sky as a living sky (owner, 24 Nov 2026: "the clouds should be moving; this is an actual earth"): one clean sky
base for the whole walk plus every painted cloud cut out as its own soft sprite that drifts.

  * sky region: flood-filled from the top of the far panorama (strip_full.png, global canvas px) over pixels that read
    as sky or cloud (close to the sky's own row colour, or bright and soft), stopped by the painted land (ink, texture);
  * base: the clear sky's colour per row (median over the whole panorama) plus its slow left-right drift (a wide blur
    of the clear sky's residual), so no bars, seams or patches;
  * clouds: inside the sky region, alpha from each pixel's distance to the base (soft watercolour edges kept), colour
    un-premultiplied over the base; connected pieces become sprites (premultiplied PNG + where they sit);
  * the opening view's own sky (orig/L0.png, Panel 1 canvas) is cut the same way, so its distant mountains stay on the
    sky plane exactly and its clouds drift too; at t = 0 every cloud sits where it was painted.

    ~/.venvs/ochrebound/bin/python -I tools/art/sky_clouds.py check     # masks and pieces -> ArtDirection/far/sky_check_*.jpg
"""
from __future__ import annotations

import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
FAR = ROOT / "ArtDirection/far"
Y0, Y1 = 200, 1974


def lab(rgb):
    return cv2.cvtColor((np.clip(rgb, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32) * \
        np.array([100 / 255, 1, 1], np.float32) - np.array([0, 128, 128], np.float32)


def texture(L, s=2.5):
    m = cv2.GaussianBlur(L, (0, 0), s)
    return np.sqrt(np.maximum(cv2.GaussianBlur(L * L, (0, 0), s) - m * m, 0))


def base_field(rgb, clear):
    """Row median of the clear sky + its slow horizontal drift."""
    H, W = clear.shape
    row = np.zeros((H, 3), np.float32)
    for y in range(H):
        m = clear[y]
        if m.sum() > 50:
            row[y] = np.median(rgb[y][m], 0)
        else:
            row[y] = np.nan
    ok = ~np.isnan(row[:, 0])
    ys = np.arange(H)
    for c in range(3):
        row[:, c] = np.interp(ys, ys[ok], row[ok, c])
    row = cv2.GaussianBlur(row[:, None, :], (0, 0), sigmaX=0.1, sigmaY=18)[:, 0, :]
    res = (rgb - row[:, None, :]) * clear[..., None]
    q = 8
    small = cv2.resize(res, (W // q, H // q), interpolation=cv2.INTER_AREA)
    wsm = cv2.resize(clear.astype(np.float32), (W // q, H // q), interpolation=cv2.INTER_AREA)
    drift = cv2.GaussianBlur(small, (0, 0), 40) / np.maximum(cv2.GaussianBlur(wsm, (0, 0), 40), 1e-3)[..., None]
    drift = cv2.resize(drift, (W, H), interpolation=cv2.INTER_CUBIC)
    return row[:, None, :] + np.clip(drift, -0.06, 0.06)


def sky_region(rgb):
    """(sky-or-cloud region, clear-sky mask, base) for an RGB panorama (rows Y0..Y1 meaningful)."""
    H, W = rgb.shape[:2]
    rgb = rgb.copy()
    rgb[:Y0] = rgb[Y0:Y0 + 1]                 # the unpainted margins carry the plate's edge rows (no false edge)
    rgb[Y1:] = rgb[Y1 - 1:Y1]
    lb = lab(rgb)
    L, B = lb[..., 0], lb[..., 2]
    tex = texture(L)
    blueish = (B < -4) & (L > 62) & (tex < 2.2)
    cloud = (L > 82) & (B > -8) & (tex < 3.5)
    clear0 = blueish.copy(); clear0[:Y0] = False; clear0[Y1:] = False
    base = base_field(rgb, clear0)
    d = np.linalg.norm(lb - lab(base), axis=2)
    skyish = ((d < 9) & (tex < 2.6)) | cloud
    skyish[:Y0] = True                        # the canvas margin above the plate counts as sky (flood seed)
    skyish = cv2.morphologyEx(skyish.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, labm = cv2.connectedComponents(skyish, connectivity=4)
    top = np.unique(labm[0][skyish[0] > 0])
    region = np.isin(labm, top[top > 0])
    region = cv2.morphologyEx(region.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)).astype(bool)
    # holes inside the sky (a cloud's darker core, a bird) are sky too
    inv = (~region).astype(np.uint8)
    n2, lab2, st2, _ = cv2.connectedComponentsWithStats(inv, 8)
    for i in range(1, n2):
        x, y, w, h, a = st2[i]
        if a < 6000 and y + h < Y1 - 5:
            region[lab2 == i] = True
    clear = region & (d < 6)
    base = base_field(rgb, clear & ~cloud)
    return region, clear, base


def cloud_alpha(rgb, base, region):
    d = np.linalg.norm(lab(rgb) - lab(base), axis=2)
    a = np.clip((d - 2.5) / 14.0, 0, 1) * region
    a = cv2.GaussianBlur(a, (0, 0), 0.7)
    return a


def pieces(rgb, base, a, min_area=900, pad=12, core=0.06):
    """Clouds as sprites: (x0, y0, premultiplied RGBA) per connected piece (pieces split where alpha < core)."""
    m = (a > core).astype(np.uint8)
    m = cv2.dilate(m, np.ones((5, 5), np.uint8)) if core <= 0.1 else cv2.dilate(m, np.ones((3, 3), np.uint8))
    n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
    out = []
    for i in range(1, n):
        x, y, w, h, area = st[i]
        if area < min_area:
            continue
        x0, y0 = max(0, x - pad), max(0, y - pad)
        x1, y1 = min(rgb.shape[1], x + w + pad), min(rgb.shape[0], y + h + pad)
        al = a[y0:y1, x0:x1] * (cv2.dilate((lab_[y0:y1, x0:x1] == i).astype(np.uint8), np.ones((9, 9), np.uint8)) > 0)
        col = (rgb[y0:y1, x0:x1] - base[y0:y1, x0:x1] * (1 - al[..., None])) / np.maximum(al[..., None], 1e-3)
        col = np.clip(col, 0, 1)
        out.append((int(x0), int(y0), np.dstack([col * al[..., None], al])))
    return out


def check():
    S = np.asarray(Image.open(FAR / "strip_full.png").convert("RGB")).astype(np.float32) / 255
    region, clear, base = sky_region(S)
    a = cloud_alpha(S, base, region)
    vis = S.copy()
    vis[~region] = vis[~region] * 0.45 + np.array([0.9, 0.2, 0.2]) * 0.55
    rows = [vis, np.dstack([a] * 3), base]
    im = np.concatenate([r[150:1400] for r in rows], 0)
    Image.fromarray((np.clip(im, 0, 1) * 255).astype(np.uint8)).resize((2000, int(2000 * im.shape[0] / im.shape[1]))).save(FAR / "sky_check_strip.jpg")
    ps = pieces(S, base, a)
    print(f"strip: sky region {region[Y0:Y1].mean():.1%} of plate rows, {len(ps)} cloud pieces")


if __name__ == "__main__":
    if sys.argv[1] == "check":
        check()


def local_base(rgb, clear, sigma=70):
    """The clear sky's own colour, locally (a normalised wide blur of the clear pixels), filled outward from wider
    blurs where there is none, so a cloud's old place shows the sky that surrounds it, not an average."""
    q = 4
    H, W = clear.shape
    small = cv2.resize(rgb * clear[..., None], (W // q, H // q), interpolation=cv2.INTER_AREA)
    w = cv2.resize(clear.astype(np.float32), (W // q, H // q), interpolation=cv2.INTER_AREA)
    out, have = None, None
    for s in (sigma / q, sigma * 3 / q, sigma * 10 / q):
        den = cv2.GaussianBlur(w, (0, 0), s)
        f = cv2.GaussianBlur(small, (0, 0), s) / np.maximum(den, 1e-4)[..., None]
        if out is None:
            out, have = f, den > 0.05
        else:
            out = np.where(have[..., None], out, f); have = have | (den > 0.002)
    return cv2.resize(out, (W, H), interpolation=cv2.INTER_CUBIC)


def split_sky_plane(L0):
    """L0 (RGBA float, a panel canvas): returns (L0 without its clouds, cloud pieces, sky region). The region is
    flood-filled from the top over sky-or-cloud pixels; the distant mountains painted on the sky plane stay."""
    rgb = L0[..., :3].copy()
    H, W = rgb.shape[:2]
    rgb[:Y0] = rgb[Y0:Y0 + 1]; rgb[Y1:] = rgb[Y1 - 1:Y1]
    lb = lab(rgb); L, B = lb[..., 0], lb[..., 2]
    tex = texture(L)
    clear0 = (B < -4) & (L > 62) & (tex < 2.0)
    base = local_base(rgb, clear0)
    d = np.linalg.norm(lb - lab(base), axis=2)
    cloud = (L > 80) & (B > -10) & (tex < 4.0)
    skyish = ((d < 7) & (tex < 2.2)) | cloud
    skyish[:Y0] = True
    skyish = cv2.morphologyEx(skyish.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, labm = cv2.connectedComponents(skyish, connectivity=4)
    top = np.unique(labm[0][skyish[0] > 0])
    region = np.isin(labm, top[top > 0])
    region = cv2.morphologyEx(region.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)).astype(bool)
    clear = region & (d < 5) & (tex < 1.8)
    base = local_base(rgb, clear)
    a = cloud_alpha(rgb, base, region)
    # only bright, soft things are clouds (never a mountain's pale flank): a piece must be mostly brighter than the sky
    ps = []
    for x0, y0, piece in pieces(rgb, base, a, min_area=700):
        h, w = piece.shape[:2]
        al = piece[..., 3]
        bright = (lab(np.clip(rgb[y0:y0 + h, x0:x0 + w], 0, 1))[..., 0] > lab(base[y0:y0 + h, x0:x0 + w])[..., 0] + 3)
        if (al > 0.3).sum() == 0 or bright[al > 0.3].mean() < 0.55:
            continue
        ps.append((x0, y0, piece))
    acc = np.zeros((H, W), np.float32)
    for x0, y0, piece in ps:
        h, w = piece.shape[:2]
        acc[y0:y0 + h, x0:x0 + w] = np.maximum(acc[y0:y0 + h, x0:x0 + w], piece[..., 3])
    out = L0.copy()
    out[..., :3] = np.where((acc > 0)[..., None], base * 1.0, L0[..., :3]) * (acc[..., None] > 0) + L0[..., :3] * (acc[..., None] == 0)
    out[..., 3] = np.where(region, 1.0, L0[..., 3])          # the sky plane is solid sky wherever it is sky
    return out, ps, region, base


def strip_clouds(x_min=3000, out_dir=None):
    """The clean painted clouds of the far panorama's right side (the ChatGPT strip: soft watercolour puffs on open
    sky), cut as sprites (straight alpha) for the drifting cloud deck. Pieces that touch a painted chunk's straight
    edge (a rectangle's side) or the land are left out."""
    S = np.asarray(Image.open(FAR / "strip_full.png").convert("RGB")).astype(np.float32) / 255
    region, clear, base = sky_region(S)
    a = cloud_alpha(S, base, region)
    a[:, :x_min] = 0
    a[700:] = 0                                              # the sky band only (below it the land's own haze)
    out = []
    for x0, y0, piece in pieces(S, base, a, min_area=1500, pad=14, core=0.3):
        h, w = piece.shape[:2]
        al = piece[..., 3]
        solid = al > 0.5
        if solid.sum() < 1500 or y0 + h > 700:
            continue
        # straight sides: a long run of high alpha along a piece's own bounding column/row is a chunk edge
        cols = (al > 0.4).sum(0); rows = (al > 0.4).sum(1)
        if cols.max() > 0.92 * h or rows.max() > 0.92 * w:
            continue
        fill = solid.sum() / float(w * h)
        if fill > 0.7:
            continue
        col = piece[..., :3] / np.maximum(al[..., None], 1e-3)
        out.append((x0, y0, np.dstack([np.clip(col, 0, 1), al])))
    if out_dir is not None:
        out_dir.mkdir(parents=True, exist_ok=True)
        for f in out_dir.glob("cloud_*.png"):
            f.unlink()
        meta = []
        for i, (x0, y0, p) in enumerate(out):
            Image.fromarray((np.clip(p, 0, 1) * 255 + 0.5).astype(np.uint8)).save(out_dir / f"cloud_{i:02d}.png")
            meta.append({"file": f"cloud_{i:02d}.png", "at_px": [x0, y0], "size_px": [p.shape[1], p.shape[0]]})
        (out_dir / "clouds.json").write_text(__import__("json").dumps(meta, indent=1))
    return out
