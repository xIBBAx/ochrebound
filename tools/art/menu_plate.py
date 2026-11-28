"""The main menu's living painting (owner, 28 Nov 2026: "a calm, living painterly framing of Ochrebound ... unique, not the
same as the gameplay environment cinematics").

Source: ArtDirection/menu/menu_plate_chatgpt.png (his ChatGPT thread, 16:9, the plate) and menu_plate_skykey_chatgpt.png
(the same picture with the sky flat magenta: used ONLY as a mask, never as pixels). The plate is upscaled 4x by
Real-ESRGAN (x4plus) and brought to 2x (3344 x 1880, both sides multiples of 4 for block compression).

Layers, back to front (the game and the web page draw them the same way):
  base.png      the land of the plate under the sky of his clear-sky twin (menu_plate_clearsky_chatgpt.png, toned to the
                plate's own clear sky; the twin's land is never used);
  cloud_N.png   each painted cloud as its own soft-edged sprite (colour un-mixed from the sky behind it), placed by
                layers.json; they drift slowly to the right;
  land.png      the land (mountains, Orom-Bael, the city) over the clouds, cut by the magenta mask (feathered 2 px),
                cropped to the band the clouds cross, so a drifting cloud passes behind the giant and the ridge.
Writes ArtDirection/menu/out/ (masters) and the shipped copies:
  unity/Ochrebound/Assets/Ochrebound/Resources/Menu/  (PNG; the importer block-compresses them)
  tools/web/menu/                                     (WebP for the page)

    ~/.venvs/ochrebound/bin/python -I tools/art/menu_plate.py [--x4 PATH]
"""
from __future__ import annotations

import argparse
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
W, H = 3344, 1880


def lum(a):
    return a @ np.float32([0.299, 0.587, 0.114])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--x4", default="/mnt/d/ochrebound-tools/realesrgan/menu_x4.png")
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True); UNITY.mkdir(parents=True, exist_ok=True); WEB.mkdir(parents=True, exist_ok=True)

    big = Image.open(a.x4).convert("RGB").resize((W, 1882), Image.LANCZOS)
    plate = np.asarray(big).astype(np.float32)[1:1881] / 255.0             # 1882 -> 1880 rows (one off each edge)
    key = np.asarray(Image.open(SRC / "menu_plate_skykey_chatgpt.png").convert("RGB")).astype(np.float32)
    mag = ((key[..., 0] > 200) & (key[..., 1] < 70) & (key[..., 2] > 200)).astype(np.float32)
    sky = cv2.resize(mag, (W, 1882), interpolation=cv2.INTER_LINEAR)[1:1881]
    sky = cv2.GaussianBlur(sky, (0, 0), 1.2)                                 # ~2 px feather at 2x
    sky_core = sky > 0.98

    # the sky without its clouds: his clear-sky twin of the same painting (menu_plate_clearsky_chatgpt.png, SKY ONLY:
    # the land is always the original), toned to the original's own clear sky by a smooth correction field, so the
    # ridge meets it with no halo. (Fitting a sky field from the painting itself left a warm ghost where the big cloud
    # was: the painter's glow round it.)
    twin = np.asarray(Image.open(SRC / "menu_plate_clearsky_chatgpt.png").convert("RGB").resize((W, 1882), Image.LANCZOS)).astype(np.float32)[1:1881] / 255.0
    dist0 = np.abs(plate - twin).max(2)
    clear = sky_core & (dist0 < 0.04)
    wgt = cv2.GaussianBlur(clear.astype(np.float32), (0, 0), 40)
    corr = np.stack([cv2.GaussianBlur((plate[..., c] - twin[..., c]) * clear, (0, 0), 40) for c in range(3)], 2) / np.maximum(wgt, 1e-3)[..., None]
    field = np.clip(twin + corr, 0, 1)
    dist = np.abs(plate - field).max(2)
    cloud_a = np.clip((dist - 0.025) / 0.08, 0, 1) * sky_core
    cloud_a = cv2.GaussianBlur(cloud_a.astype(np.float32), (0, 0), 1.5)
    n, lab, st, _ = cv2.connectedComponentsWithStats((cloud_a > 0.08).astype(np.uint8), 8)
    clouds = []
    keep = np.zeros(cloud_a.shape, bool)
    for i in range(1, n):
        x, y, w, h, area = st[i]
        if area < 1500 or y + h > H * 0.40:          # the clouds are high in the sky; nothing near the ridge is a cloud
            continue
        keep |= lab == i
        clouds.append((x, y, w, h))
    region = cv2.dilate(keep.astype(np.uint8), np.ones((25, 25), np.uint8)) > 0
    alpha = np.where(region, cloud_a, 0.0)
    # the base: the toned clear sky everywhere the sky is, the original painting everywhere else
    base = plate * (1 - sky[..., None]) + field * sky[..., None]
    # each cloud's colour, un-mixed from the sky behind it
    col = np.clip((plate - field * (1 - alpha[..., None])) / np.maximum(alpha[..., None], 1e-3), 0, 1)
    meta = {"size": [W, H], "clouds": [], "land": None}
    for k, (x, y, w, h) in enumerate(sorted(clouds, key=lambda b: b[0])):
        pad = 24
        x0, y0, x1, y1 = max(0, x - pad), max(0, y - pad), min(W, x + w + pad), min(H, y + h + pad)
        rgba = np.dstack([col[y0:y1, x0:x1], alpha[y0:y1, x0:x1]])
        Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / f"cloud_{k}.png")
        meta["clouds"].append({"file": f"cloud_{k}", "x": int(x0), "y": int(y0), "w": int(x1 - x0), "h": int(y1 - y0)})
    # the land over the clouds, cropped to the band they cross (plus room for their drift)
    if clouds:
        ylo = max(0, min(b[1] for b in clouds) - 60); yhi = min(H, max(b[1] + b[3] for b in clouds) + 260)
    else:
        ylo, yhi = 0, H // 3
    land_a = 1 - sky
    rows = np.where(land_a[ylo:yhi].max(1) > 0.01)[0]
    ly0 = ylo + (int(rows[0]) if rows.size else 0); ly1 = yhi
    ly0 -= ly0 % 4; ly1 += (4 - ly1 % 4) % 4; ly1 = min(H, ly1)
    land = np.dstack([plate[ly0:ly1], land_a[ly0:ly1]])
    Image.fromarray((land * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / "land.png")
    meta["land"] = {"file": "land", "x": 0, "y": int(ly0), "w": W, "h": int(ly1 - ly0)}
    Image.fromarray((np.clip(base, 0, 1) * 255 + 0.5).astype(np.uint8)).save(OUT / "base.png")
    Image.fromarray((np.clip(plate, 0, 1) * 255 + 0.5).astype(np.uint8)).save(OUT / "plate_2x.png")
    (OUT / "layers.json").write_text(json.dumps(meta, indent=1))
    # shipped copies
    for f in ["base.png", "land.png"] + [c["file"] + ".png" for c in meta["clouds"]]:
        im = Image.open(OUT / f)
        im.save(UNITY / f)
        im.save(WEB / f.replace(".png", ".webp"), "WEBP", quality=90 if f == "base.png" else 92, method=6)
    (UNITY / "layers.json").write_text(json.dumps(meta, indent=1))
    (WEB / "layers.json").write_text(json.dumps(meta, indent=1))
    print(json.dumps(meta))
    print("cloud texels", int((alpha > 0.05).sum()), "sky correction mean", float(np.abs(corr[sky_core]).mean()))


if __name__ == "__main__":
    main()
