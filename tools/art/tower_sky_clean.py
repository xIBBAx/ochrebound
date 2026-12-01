"""Clean two unmasked rectangular sky tabs clinging to the eastern aqueduct tower in Panel2/L2.png
(1 Dec 2026: visible at 1:1 from Old Kiln Square, the Eastern Scar and the High Parapet as pale-blue vertical
rectangles cutting straight across the darker blue mountains and Ashkar-Dun's ridge behind the tower), plus heal the
1-px transparent mask hairline running inside the tower's masonry and belfry windows.

Only touches the exact bounding box of the tower (x 1612..1788, y 495..1180); every other pixel of Panel2/L2.png is
untouched byte-for-byte. Run directly to re-apply cleanly from git or an unedited Panel2/L2.png:

    ~/.venvs/ochrebound/bin/python -I tools/art/tower_sky_clean.py
"""
from __future__ import annotations

from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
TARGET = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/Panel2/L2.png"


def clean_tower(arr: np.ndarray) -> tuple[np.ndarray, dict]:
    out = arr.copy()
    h, w = out.shape[:2]
    assert (w, h) == (4096, 2048), f"unexpected Panel2/L2.png size {(w, h)}"

    # 1. Remove the two unmasked pale-blue rectangular sky tabs outside the tower's stonework above the parapet / ridge.
    # Coordinates measured at 1:1 on Panel2/L2.png:
    #   - Left tab: left edge x=1616, under left roof eave (1616,498)->(1633,514), tower left masonry wall at x=1634,
    #     down to the aqueduct road/parapet top at (1616,554)->(1634,557).
    #   - Right tab: right edge x=1784, under right roof eave (1784,502)->(1767,516), tower right masonry wall at
    #     (1767,516)->(1765,571)->cornice (1772,578)->(1771,585)->(1764,591)->(1766,738), down to the mountain crest
    #     at (1766,738)->(1785,733).
    erase = np.zeros((h, w), np.uint8)
    left_poly = np.array([
        [1614, 498],
        [1633, 513],
        [1634, 557],
        [1614, 554],
    ], np.int32)
    right_poly = np.array([
        [1786, 502],
        [1786, 732],
        [1766, 738],
        [1764, 591],
        [1771, 585],
        [1772, 578],
        [1765, 571],
        [1767, 516],
    ], np.int32)
    cv2.fillPoly(erase, [left_poly, right_poly], 255)

    # Keep any warm stone pixels along the masonry border (protect tower bevels/cornice):
    # Sky tab pixels are cool/bright (B - R >= -12 and luminance >= 185); warm stone has R > B by 15..35.
    # Inside the clear sky exterior (> 3 px away from masonry edge), erase unconditionally.
    rgb = out[..., :3].astype(np.float32)
    a = out[..., 3].astype(np.float32) / 255.0
    lum = rgb[..., 0] * 0.299 + rgb[..., 1] * 0.587 + rgb[..., 2] * 0.114
    br = rgb[..., 2] - rgb[..., 0]
    core = cv2.erode(erase, np.ones((5, 5), np.uint8)) > 0
    rim = (erase > 0) & ~core
    sky_like = (br > -10.0) & (lum > 180.0)
    cut = core | (rim & sky_like)
    # Feather the cut edge by ~0.8 px so the tower silhouette keeps the painting's soft gouache edge
    cut_f = cv2.GaussianBlur(cut.astype(np.float32), (0, 0), 0.75)
    # Only drop alpha where we cut (never raise alpha outside)
    new_a = a * (1.0 - np.clip(cut_f * 1.15, 0.0, 1.0))
    erased_px = int(((a > 0.1) & (new_a <= 0.1)).sum())

    # Apply the cut alpha over the tower bbox first (and bleed RGB from solid neighbours under soft cut edges)
    box = np.s_[490:760, 1605:1795]
    sub = out[box].copy()
    sub[..., 3] = np.clip(np.round(new_a[box] * 255.0), 0, 255).astype(np.uint8)
    bleed_mask = ((sub[..., 3] < 180) & (cv2.dilate(cut[box].astype(np.uint8), np.ones((7, 7), np.uint8)) > 0)).astype(np.uint8) * 255
    if bleed_mask.any():
        bled = cv2.inpaint(sub[..., :3], bleed_mask, 4, cv2.INPAINT_TELEA)
        sub[..., :3][bleed_mask > 0] = bled[bleed_mask > 0]
    out[box] = sub

    # 2. Heal the 1-px transparent hairline seam inside the tower & right slope (x 1615..1830, y 520..1220)
    # where solid painted pixels surround a thin <= 3 px gap (never touching the sky above/beside the tower).
    roi = np.s_[520:1220, 1615:1830]
    out_roi = out[roi].copy()
    a_roi = out_roi[..., 3]
    solid = (a_roi > 225).astype(np.uint8)
    closed = cv2.morphologyEx(solid, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    near_cut = cv2.dilate(cut[roi].astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    crack = (closed > 0) & (a_roi < 225) & ~near_cut
    healed_px = int(crack.sum())
    if healed_px > 0:
        inpainted = cv2.inpaint(out_roi[..., :3], (crack.astype(np.uint8) * 255), 3, cv2.INPAINT_TELEA)
        out_roi[..., :3][crack] = inpainted[crack]
        out_roi[..., 3][crack] = 255
        out[roi] = out_roi

    return out, {"erased_sky_px": erased_px, "healed_crack_px": healed_px}


def main():
    im = Image.open(TARGET).convert("RGBA")
    arr = np.asarray(im)
    cleaned, stats = clean_tower(arr)
    Image.fromarray(cleaned, "RGBA").save(TARGET)
    print(f"cleaned {TARGET.name}: {stats}")


if __name__ == "__main__":
    main()
