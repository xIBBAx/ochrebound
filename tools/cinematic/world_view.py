"""Compose a still of the Sunlit Margin from the game's own painted layers (Art/World/world_art.json), seen from a
camera at (cx, cy) with each layer's parallax, the way the game's ParallaxLayer places them. Used to make reference
plates for the Seedance package (docs/cinematic/seedance) without inventing any scenery.

    python tools/cinematic/world_view.py --cx 76 --cy 4.6 --w 11 --out plate.png [--px 1920] [--layers far,mid,near,play,fore]
"""
import argparse
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/World"


def view(cx, cy, w, px=1920, aspect=16 / 9, layers=("far", "mid", "near", "play", "fore"), sky=True, loader=None):
    """loader(layer, file) -> RGBA Image overrides where a tile comes from (e.g. a repainted look not yet exported)."""
    spec = json.loads((ART / "world_art.json").read_text())
    h = w / aspect
    W, H = px, int(round(px / aspect))
    s = W / w                                       # pixels per metre on screen
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    if sky:
        sky_img = loader("sky", "sky.png") if loader else Image.open(ART / "sky.png").convert("RGBA")
        out.alpha_composite(sky_img.convert("RGBA").resize((W, H), Image.LANCZOS))
    for name in layers:
        L = spec["layers"][name]; p = L["parallax"]
        ox, oy = cx * (1 - p), cy * (1 - p)        # the layer travels p of the camera's way
        for t in L["tiles"]:
            sz = t["size_m"]
            x0, y0 = t["x"] - ox, t["y"] - oy           # tile bottom-left relative to the camera
            if x0 > w / 2 or x0 + sz < -w / 2 or y0 > h / 2 or y0 + sz < -h / 2:
                continue
            im = loader(name, t["file"]) if loader else Image.open(ART / t["file"]).convert("RGBA")
            n = max(1, int(round(sz * s)))
            im = im.resize((n, n), Image.LANCZOS)
            X = int(round((x0 + w / 2) * s)); Y = int(round(H - (y0 + sz + h / 2) * s))
            out.alpha_composite(im, (X, Y)) if X >= 0 and Y >= 0 else _paste(out, im, X, Y)
    return out


def _paste(out, im, X, Y):
    cx0, cy0 = max(0, -X), max(0, -Y)
    crop = im.crop((cx0, cy0, im.width, im.height))
    if crop.width and crop.height:
        out.alpha_composite(crop, (max(0, X), max(0, Y)))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--cx", type=float, required=True); ap.add_argument("--cy", type=float, default=1.8)
    ap.add_argument("--w", type=float, default=11.0); ap.add_argument("--px", type=int, default=1920)
    ap.add_argument("--layers", default="far,mid,near,play,fore"); ap.add_argument("--out", required=True)
    a = ap.parse_args()
    view(a.cx, a.cy, a.w, a.px, layers=a.layers.split(",")).convert("RGB").save(a.out)
    print(a.out)
