"""The title page's Folio (owner, 28 Nov 2026: the menu must look strictly different from the gameplay; "the ink sketch
based menu idea, I love it"): a sepia ink-and-wash study of the basin on parchment (ArtDirection/menu/folio_A_chatgpt.png,
his ChatGPT thread, after Pinterest research and his Gemini's design spec) and its watercolour twin
(folio_colour_chatgpt.png) for the way into the game: pigment bleeds into the drawing's lines (Gemini's "capillary"
transition), then the street.

  folio.png         the drawing at 2x (3344 x 1880): the original's own colour and paper tooth, sharpened only by
                    Real-ESRGAN x4plus's fine line detail (its high-pass; ESRGAN alone flattened the paper and lifted the tone);
  folio_colour.png  the watercolour twin, registered to the drawing (SIFT + similarity), the same treatment, its bare
                    parchment (where the drawing has none) replaced by the drawing's own paper so nothing changes there;
  bleed.png         512 x 288, the order in which pigment arrives (0 first .. 1 last): the drawing's darkest, busiest ink first,
                    spreading through it in soft capillary blooms; bare paper last (and never visibly, the twin is paper there).
Shipped copies: unity/.../Resources/Menu/ (PNG) and tools/web/menu/ (WebP; bleed as PNG).

    ~/.venvs/ochrebound/bin/python -I tools/art/menu_folio.py
"""
from __future__ import annotations

import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "ArtDirection/menu"
OUT = SRC / "out"
UNITY = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Menu"
WEB = ROOT / "tools/web/menu"
ESR = Path("/mnt/d/ochrebound-tools/realesrgan")
W, H = 3344, 1880


def upscale(name: str, esr: Path | None) -> np.ndarray:
    src = Image.open(SRC / name).convert("RGB")
    lz = np.asarray(src.resize((W, 1882), Image.LANCZOS)).astype(np.float32)[1:1881] / 255
    if esr is None or not esr.exists():
        return lz
    es = np.asarray(Image.open(esr).convert("RGB").resize((W, 1882), Image.LANCZOS)).astype(np.float32)[1:1881] / 255
    detail = es - cv2.GaussianBlur(es, (0, 0), 2.0)
    return np.clip(lz + 0.8 * detail, 0, 1)


def register(moving: np.ndarray, fixed: np.ndarray) -> np.ndarray:
    g1 = cv2.cvtColor((fixed * 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
    g2 = cv2.cvtColor((moving * 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
    sift = cv2.SIFT_create(8000)
    k1, d1 = sift.detectAndCompute(g1, None); k2, d2 = sift.detectAndCompute(g2, None)
    m = cv2.BFMatcher().knnMatch(d2, d1, k=2)
    good = [a for a, b in m if a.distance < 0.75 * b.distance]
    src = np.float32([k2[a.queryIdx].pt for a in good]); dst = np.float32([k1[a.trainIdx].pt for a in good])
    A, inl = cv2.estimateAffinePartial2D(src, dst, method=cv2.RANSAC, ransacReprojThreshold=4.0)
    print("register: matches", len(good), "inliers", int(inl.sum()) if inl is not None else 0, "A", np.round(A, 4).tolist())
    return cv2.warpAffine(moving, A, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)


def main():
    OUT.mkdir(parents=True, exist_ok=True); UNITY.mkdir(parents=True, exist_ok=True); WEB.mkdir(parents=True, exist_ok=True)
    ink = upscale("folio_A_chatgpt.png", ESR / "folio_x4.png")
    has_colour = (SRC / "folio_colour_chatgpt.png").exists()
    colour = upscale("folio_colour_chatgpt.png", ESR / "folio_colour_x4.png") if has_colour else None
    # where the drawing is: ink darkness against the paper (the paper is the drawing's bright, low-detail field)
    L = cv2.cvtColor((ink * 255).astype(np.uint8), cv2.COLOR_RGB2LAB)[..., 0].astype(np.float32) / 255
    paper = cv2.GaussianBlur(cv2.dilate(L, np.ones((15, 15), np.uint8)), (0, 0), 25)
    dark = np.clip((paper - L) / 0.35, 0, 1)
    density = cv2.GaussianBlur(dark, (0, 0), 30)
    density /= max(1e-4, float(np.percentile(density, 99.5)))
    drawn = np.clip(density * 3, 0, 1)
    if colour is not None:
        colour = register(colour, ink)
        # bare parchment stays the drawing's own paper (no tint creeps into the words' side)
        keep = cv2.GaussianBlur(drawn, (0, 0), 12)[..., None]
        colour = colour * keep + ink * (1 - keep)
    # the bleed order: busy ink first, then outward in soft blooms
    rng = np.random.default_rng(7)
    small = cv2.resize(density, (512, 288), interpolation=cv2.INTER_AREA)
    blooms = np.zeros((288, 512), np.float32)
    for s, wgt in [(6, 0.5), (14, 0.3), (30, 0.2)]:
        blooms += wgt * cv2.GaussianBlur(rng.random((288, 512)).astype(np.float32), (0, 0), s)
    blooms = (blooms - blooms.min()) / max(1e-6, blooms.max() - blooms.min())
    order = 0.62 * (1 - np.clip(small * 1.4, 0, 1)) + 0.38 * blooms
    order = (order - order.min()) / max(1e-6, order.max() - order.min())
    Image.fromarray((order * 255 + 0.5).astype(np.uint8), "L").save(OUT / "bleed.png")
    Image.fromarray((ink * 255 + 0.5).astype(np.uint8)).save(OUT / "folio.png")
    files = ["folio.png", "bleed.png"]
    if colour is not None:
        Image.fromarray((np.clip(colour, 0, 1) * 255 + 0.5).astype(np.uint8)).save(OUT / "folio_colour.png"); files.append("folio_colour.png")
    meta = {"size": [W, H], "clouds": [], "land": None, "colour": colour is not None}
    (OUT / "layers.json").write_text(json.dumps(meta))
    for f in files:
        im = Image.open(OUT / f)
        im.save(UNITY / f)
        if f == "bleed.png":
            im.save(WEB / f)
        else:
            im.save(WEB / f.replace(".png", ".webp"), "WEBP", quality=88, method=6)
    (UNITY / "layers.json").write_text(json.dumps(meta)); (WEB / "layers.json").write_text(json.dumps(meta))
    print("folio written:", files)


if __name__ == "__main__":
    main()
