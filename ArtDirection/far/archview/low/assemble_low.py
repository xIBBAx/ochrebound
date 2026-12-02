"""Assemble the downward-extended valley panorama (valley_pano_full.png) from valley_pano.png + ChatGPT out_d1/2/3.

Input layout:
  valley_pano.png: 3240 x 1020 (solid cols 6..3239; canvas row 850 maps to pano row 600 at scale 1.038).
  in_d1/2/3: 1536 x 1024 tiles whose top 600 rows equal valley_pano[420:1020, x0:x0+1536] for x0 in [6, 858, 1704].
  out_d1/2/3: ChatGPT GPT-6.2 (thinking High) chained seamless downward outpaints (rows 600..1024 -> pano rows 1020..1444).

Output:
  valley_pano_full.png: 3240 x 1444 (solid cols 6..3239, solid rows 0..1443).
  Top 1000 rows are 100% EXACT original valley_pano.png; rows 980..1020 blend smoothly over 40 px into the
  quantile-tone-matched, min-error-seamed downward extension (rows 1020..1444).
"""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
DIR = Path(__file__).resolve().parent
PARENT = DIR.parent


def sift_M(img: np.ndarray, ref: np.ndarray):
    s = cv2.SIFT_create(8000)
    ka, da = s.detectAndCompute(cv2.cvtColor(ref.astype(np.uint8), cv2.COLOR_RGB2GRAY), None)
    kb, db = s.detectAndCompute(cv2.cvtColor(img.astype(np.uint8), cv2.COLOR_RGB2GRAY), None)
    mm = [m for m, n in cv2.BFMatcher().knnMatch(db, da, k=2) if m.distance < 0.75 * n.distance]
    pb = np.float32([kb[m.queryIdx].pt for m in mm])
    pa = np.float32([ka[m.trainIdx].pt for m in mm])
    M, inl = cv2.estimateAffinePartial2D(pb, pa, method=cv2.RANSAC, ransacReprojThreshold=3.0)
    return M, int(inl.sum()), len(mm)


def tone_match(src: np.ndarray, ref: np.ndarray, valid: np.ndarray, ov: np.ndarray) -> np.ndarray:
    out = src.copy()
    qs = np.linspace(0, 100, 101)
    for c in range(3):
        xq = np.percentile(out[..., c][ov], qs)
        yq = np.percentile(ref[..., c][ov], qs)
        xq = np.maximum.accumulate(xq + np.arange(101) * 1e-4)
        out[..., c] = np.where(valid, np.interp(out[..., c], xq, yq), out[..., c])
    return out


def min_error_vseam(a: np.ndarray, b: np.ndarray, ov: np.ndarray, x_lo: int, x_hi: int) -> np.ndarray:
    """Minimum-error vertical seam path in [x_lo, x_hi) over rows 0..H-1."""
    H = a.shape[0]
    d = np.abs(cv2.GaussianBlur(a, (0, 0), 2.0) - cv2.GaussianBlur(b, (0, 0), 2.0)).sum(2)[:, x_lo:x_hi]
    d[~ov[:, x_lo:x_hi]] = 1e4
    acc = d.copy()
    back = np.zeros(d.shape, np.int8)
    for r in range(1, H):
        prev = np.stack([np.r_[1e9, acc[r - 1, :-1]], acc[r - 1], np.r_[acc[r - 1, 1:], 1e9]])
        k = prev.argmin(0)
        back[r] = k - 1
        acc[r] += prev.min(0)
    path = np.zeros(H, int)
    j = int(acc[-1].argmin())
    for r in range(H - 1, -1, -1):
        path[r] = j
        j = j + int(back[r, j])
    return path + x_lo


def main():
    pano = np.asarray(Image.open(PARENT / "valley_pano.png").convert("RGB")).astype(np.float32)
    H0, W = pano.shape[:2]  # 1020 x 3240
    H = 1444                # 420 + 1024
    # Warp each out_d{i} into full (H, W) coordinates
    xs = [6, 858, 1704]
    warped = []
    valids = []
    for i, x0 in enumerate(xs, 1):
        ref = np.asarray(Image.open(DIR / (f"in_d{i}.png" if i == 1 else f"in_d{i}_chained.png")).convert("RGB")).astype(np.float32)
        out = np.asarray(Image.open(DIR / f"out_d{i}.png").convert("RGB")).astype(np.float32)
        M, inl, tot = sift_M(out[:660], ref[:600])
        print(f"out_d{i}: SIFT {inl}/{tot}, M={M.round(4).tolist()}")
        # Map from tile coords to full (H, W): tx -> tx + x0, ty -> ty + 420
        Mf = M.copy()
        Mf[0, 2] += x0
        Mf[1, 2] += 420.0
        Wp = cv2.warpAffine(out, Mf, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_CONSTANT, borderValue=-1)
        valid = (Wp.min(2) >= 0)
        valid = cv2.erode(valid.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        # Tone match on the top overlap with original pano[460:1000]
        ov_top = np.zeros((H, W), bool)
        ov_top[460:1000, x0 + 20:x0 + 1516] = True
        ov_top &= valid
        Wp = tone_match(Wp, np.pad(pano, ((0, H - H0), (0, 0), (0, 0)), mode="edge"), valid, ov_top)
        print(f"  top overlap residual: {np.abs(Wp[ov_top] - np.pad(pano, ((0, H - H0), (0, 0), (0, 0)), mode='edge')[ov_top]).mean():.2f}")
        warped.append(Wp)
        valids.append(valid)

    # Combine the 3 downward tiles in rows [420..H) with min-error vertical seams across overlaps
    ext = np.zeros((H, W, 3), np.float32)
    ext_a = np.zeros((H, W), np.float32)
    # Start with tile 1
    m0 = valids[0]
    ext[m0] = warped[0][m0]
    ext_a[m0] = 1.0

    # Lay tile 2 over tile 1 in overlap [900..1490], then tile 3 over (1+2) in overlap [1750..2340]
    for idx, (x_lo, x_hi) in [(1, (900, 1490)), (2, (1750, 2340))]:
        Wp, valid = warped[idx], valids[idx]
        ov = valid & (ext_a > 0.5)
        ov[:500, :] = False
        seam_sub = min_error_vseam(ext[500:], Wp[500:], ov[500:], x_lo, x_hi)
        seam = np.full(H, (x_lo + x_hi) // 2, int)
        seam[500:] = seam_sub
        gx = np.arange(W)[None, :]
        # 1 to the RIGHT of seam (new piece), 0 to the LEFT (existing)
        wnew = np.clip((gx - (seam[:, None] - 18)) / 36.0, 0.0, 1.0)
        wnew = np.where(valid, wnew, 0.0)
        wnew = np.where(ext_a > 0.5, wnew, valid.astype(np.float32))
        ext = ext * (1.0 - wnew[..., None]) + Wp * wnew[..., None]
        ext_a = np.maximum(ext_a, valid.astype(np.float32))
        print(f"tile {idx+1} seam x range {seam[500:].min()}..{seam[500:].max()}")

    # Edge-fill the outermost 6 cols (0..6) & right edge if eroded
    valid_cols = np.nonzero(ext_a[1020:1438].min(0) > 0.5)[0]
    c0, c1 = int(valid_cols.min()), int(valid_cols.max())
    print(f"ext solid cols: {c0}..{c1}, rows solid up to {np.nonzero(ext_a[:, c0:c1].min(1) > 0.5)[0].max()}")
    if c0 > 0:
        ext[:, :c0] = ext[:, c0:c0 + 1]
    if c1 < W - 1:
        ext[:, c1 + 1:] = ext[:, c1:c1 + 1]
    max_r = int(np.nonzero(ext_a[:, c0:c1].min(1) > 0.5)[0].max())
    if max_r < H - 1:
        ext[max_r + 1:, :] = ext[max_r:max_r + 1, :]

    # Compose final: rows 0..960 are 100% original valley_pano.png; rows 960..1005 smooth feather into ext;
    # rows 1005..H are 100% ext (avoids any 1-2 px dark bottom border rows at the bottom of valley_pano.png).
    full = np.zeros((H, W, 3), np.float32)
    full[:H0] = pano
    full[H0:] = ext[H0:]
    for y in range(960, 1006):
        t = (y - 960) / 45.0
        t = t * t * (3.0 - 2.0 * t)
        full[y] = pano[y] * (1.0 - t) + ext[y] * t
    full[1006:] = ext[1006:]
    # Clean left 8 columns (black border in original valley_pano.png col 0..5)
    full[:, :8] = full[:, 8:9]

    out_path = PARENT / "valley_pano_full.png"
    Image.fromarray(np.clip(full + 0.5, 0, 255).astype(np.uint8), "RGB").save(out_path, compress_level=6)
    # Save preview for visual inspection
    Image.fromarray(np.clip(full + 0.5, 0, 255).astype(np.uint8), "RGB").resize((1620, 722), Image.LANCZOS).save(
        "/mnt/d/ochrebound-tools/work/agy_dec2/inspect/valley_pano_full_preview.jpg", quality=90
    )
    print(f"Saved {out_path} ({full.shape})")


if __name__ == "__main__":
    main()
