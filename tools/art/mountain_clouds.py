"""Extract painterly gouache mountain-cloud and valley-mist sprites from ChatGPT sheets on pure #000000 black.

Sources (GPT-6.2, thinking High; ArtDirection/far/clouds/LEDGER.md):
  mountain_clouds_sheet_1.png: Row 2 (billowing cumulus bank), Row 4 (mid-altitude broken cloud wisp)
  mountain_clouds_sheet_2.png: Row 1 (silky valley-fog veil), Row 2 (orographic mountain cloud scarf),
                               Row 3 (high-altitude wispy cirrus/stratus), Row 4 (morning valley fog bank)

Unpremultiplication against pure black uses local colour-bleed normalization in the faint wisps so zero dark
halo ever appears when composited over bright cerulean sky or sunlit ochre mountains. Output sizes are
multiples of 4 for WebGL block compression.
"""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "ArtDirection/far/clouds"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Atmosphere"
DBG = Path("/mnt/d/ochrebound-tools/work/agy_dec2/inspect")


def find_rows(im: np.ndarray, thresh: float = 0.04):
    """Find separated horizontal bands (y0, y1) of bright pixels over pure black."""
    row_max = im.max(axis=(1, 2))
    active = row_max > thresh
    bands = []
    in_b = False
    y0 = 0
    for y, v in enumerate(active):
        if v and not in_b:
            y0 = y
            in_b = True
        elif not v and in_b:
            if y - y0 > 30:
                bands.append((y0, y))
            in_b = False
    if in_b and len(active) - y0 > 30:
        bands.append((y0, len(active)))
    return bands


def extract_band(im: np.ndarray, y0: int, y1: int, core_pct: float = 96.0, alpha_gamma: float = 0.92,
                 target_w: int = 1024) -> np.ndarray:
    """Extract one horizontal cloud band into straight-alpha RGBA with clean colour-bled wisps (zero dark edge)."""
    pad_y, pad_x = 3, 8
    H, W = im.shape[:2]
    ya, yb = max(0, y0 - pad_y), min(H, y1 + pad_y)
    crop = im[ya:yb].copy()
    # Find tight horizontal bounds
    col_max = crop.max(axis=(0, 2))
    xs = np.nonzero(col_max > 0.025)[0]
    xa = max(0, int(xs.min()) - pad_x)
    xb = min(W, int(xs.max()) + pad_x + 1)
    crop = crop[:, xa:xb]

    # Luminance-based alpha from pure black background
    peak = crop.max(axis=2)
    # Subtract faint black floor (compression noise <= 0.015)
    sig = np.clip((peak - 0.016) / (1.0 - 0.016), 0.0, 1.0)
    nz = sig[sig > 0.04]
    core = float(np.percentile(nz, core_pct)) if nz.size else 0.85
    core = max(0.55, min(0.95, core))
    alpha = np.clip(sig / core, 0.0, 1.0) ** alpha_gamma

    # Soft feather at the 4 crop edges (12 px) so a sprite never has a rectangular clip line
    ch, cw = alpha.shape
    fx = np.minimum(np.linspace(0, 1, cw), np.linspace(1, 0, cw)) * (cw / 14.0)
    fy = np.minimum(np.linspace(0, 1, ch), np.linspace(1, 0, ch)) * (ch / 10.0)
    edge_fade = np.clip(fx, 0, 1)[None, :] * np.clip(fy, 0, 1)[:, None]
    alpha *= edge_fade

    # Unpremultiply with smooth colour-bleed into transparent tendrils -> ZERO dark fringe!
    # In opaque regions (alpha >= 0.45): exact C / max(alpha, 0.45) preserves full sunlit cream + cool slate shading.
    # In faint wisps (alpha < 0.45): blend smoothly toward local blurred chroma (weighted by alpha^2) so wisps stay bright & airy.
    num = cv2.GaussianBlur(crop * alpha[..., None], (0, 0), 18.0)
    den = cv2.GaussianBlur(alpha * alpha, (0, 0), 18.0)[..., None] + 1e-5
    bleed = np.clip(num / den, 0.0, 1.0)
    # Lift bleed slightly so mist wisps never look muddy grey
    bleed = np.clip(bleed * 0.85 + np.float32([0.94, 0.93, 0.91]) * 0.15, 0.0, 1.0)

    raw_unpremul = np.clip(crop / np.maximum(alpha[..., None], 0.18), 0.0, 1.0)
    mix = np.clip((alpha - 0.12) / 0.42, 0.0, 1.0)[..., None]
    mix = mix * mix * (3.0 - 2.0 * mix)
    rgb = bleed * (1.0 - mix) + raw_unpremul * mix
    # Real sunlit mist / alpine clouds scatter light and are never darker than pale sky-slate:
    # lift any residual black-background darkening while preserving warm-cream vs cool-periwinkle hue ratios.
    luma = rgb[..., 0] * 0.299 + rgb[..., 1] * 0.587 + rgb[..., 2] * 0.114
    floor_l = 0.82
    gain = np.where(luma > 1e-3, np.maximum(1.0, (floor_l + (1.0 - floor_l) * luma) / np.maximum(luma, 1e-3)), 1.0)
    rgb = np.clip(rgb * gain[..., None], 0.0, 1.0)

    # Resize uniformly (preserving exact aspect ratio!) to target_w x multiple-of-4 height
    scale = min(1.0, target_w / float(cw))
    nw = max(4, int(round(cw * scale / 4.0)) * 4)
    nh = max(4, int(round(ch * scale / 4.0)) * 4)
    rgba = np.dstack([rgb, alpha])
    rgba_r = cv2.resize(rgba, (nw, nh), interpolation=cv2.INTER_AREA if scale < 1.0 else cv2.INTER_LANCZOS4)
    return np.clip(rgba_r, 0.0, 1.0)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    DBG.mkdir(parents=True, exist_ok=True)

    s1 = np.asarray(Image.open(SRC / "mountain_clouds_sheet_1.png").convert("RGB")).astype(np.float32) / 255.0
    s2 = np.asarray(Image.open(SRC / "mountain_clouds_sheet_2.png").convert("RGB")).astype(np.float32) / 255.0
    b1 = find_rows(s1)
    b2 = find_rows(s2)
    print("Sheet 1 bands:", b1)
    print("Sheet 2 bands:", b2)

    specs = [
        ("mtn_cumulus.png", s1, b1[1], 95.0, 0.88, 1024),       # billowing sunlit cumulus behind mountain crests
        ("mtn_wisp_broken.png", s1, b1[3], 94.0, 0.92, 960),    # mid-altitude broken puffs
        ("mtn_valley_veil.png", s2, b2[0], 92.0, 0.96, 1024),   # long silky valley fog veil
        ("mtn_ridge_scarf.png", s2, b2[1], 94.0, 0.90, 1024),   # curling golden-rimmed orographic mountain scarf
        ("mtn_cirrus.png", s2, b2[2], 90.0, 0.96, 960),         # wispy high-altitude wind-sheared streaks
        ("mtn_fog_bank.png", s2, b2[3], 94.0, 0.92, 1024),      # soft pillowy low valley fog bank
    ]

    # Build visual proof sheet over bright Ochrebound sky-blue & distant blue-slate mountain gradient
    previews = []
    for name, src, (y0, y1), cp, gam, tw in specs:
        rgba = extract_band(src, y0, y1, core_pct=cp, alpha_gamma=gam, target_w=tw)
        Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / name, compress_level=6)
        print(f"Wrote {name}: {rgba.shape[1]}x{rgba.shape[0]}, max_a={rgba[...,3].max():.2f}, mean_a={rgba[...,3].mean():.3f}")

        # Composite onto a split test backdrop: left half cerulean sky, right half deep mountain blue-ochre
        h, w = rgba.shape[:2]
        bg = np.zeros((h, w, 3), np.float32)
        bg[:, :w // 2] = np.float32([0.56, 0.74, 0.90])
        bg[:, w // 2:] = np.float32([0.36, 0.45, 0.56])
        comp = bg * (1.0 - rgba[..., 3:4]) + rgba[..., :3] * rgba[..., 3:4]
        # Pad to fixed width 1024 for vertical stack preview
        row = np.full((h + 12, 1024, 3), 0.15, np.float32)
        xoff = (1024 - w) // 2
        row[6:6 + h, xoff:xoff + w] = comp
        previews.append((row * 255).astype(np.uint8))

    sheet = np.vstack(previews)
    Image.fromarray(sheet).save(DBG / "mountain_clouds_extracted_proof.jpg", quality=92)
    print("Saved proof sheet:", DBG / "mountain_clouds_extracted_proof.jpg")


if __name__ == "__main__":
    main()
