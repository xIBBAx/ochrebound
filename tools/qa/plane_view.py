"""Offline view of the Hero Frame world's painted planes at a camera position (mirrors ParallaxLayer + HeroFrameBuilder:
plane root = (1 - scroll) * (cam - refCam); every panel's plane sits at (origin_px - pad) / ppm). Sprites are left out:
this is for finding which plane carries a blotch, not for judging the whole picture.

    ~/.venvs/ochrebound/bin/python -I tools/qa/plane_view.py OUT.png CAMX [--only L1,L2] [--panels 1,2,3] [--w 960]
"""
import argparse, json
from pathlib import Path
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
A = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
_cache = {}


def img(p):
    if p not in _cache:
        _cache[p] = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255
    return _cache[p]


def layers():
    hf = json.loads((A / "hero_frame.json").read_text())
    ppm, pad = hf["ppm"], hf["pad_px"]
    out = []
    for k, lj in hf["layers"].items():
        out.append((k, 1, lj["scroll"], A / lj["file"], 0))
    for pn in (2, 3, 4, 5):
        pj = A / f"Panel{pn}/panel{pn}.json"
        if not pj.exists():
            break
        m = json.loads(pj.read_text())
        for k, lj in m["layers"].items():
            out.append((k, pn, lj["scroll"], A / f"Panel{pn}" / lj["file"], m["origin_px"][0]))
    return hf, out


def render(camx, only=None, panels=None, w=960, camy=None, aspect=16 / 9):
    hf, ls = layers()
    ppm, pad = hf["ppm"], hf["pad_px"]
    Wm, Hm = hf["plate_px"][0] / ppm, hf["plate_px"][1] / ppm
    ref = np.array([Wm / 2, Hm / 2]); cam = np.array([camx, Hm / 2 if camy is None else camy])
    h = int(round(w / aspect)); halfH = Hm / 2; halfW = halfH * aspect
    xs = cam[0] - halfW + (np.arange(w) + 0.5) / w * 2 * halfW
    ys = cam[1] + halfH - (np.arange(h) + 0.5) / h * 2 * halfH
    out = np.zeros((h, w, 3), np.float32); out[:] = (0.78, 0.84, 0.9)
    order = {"L0": 0, "L1": 1, "L2": 2, "L3": 3, "L4": 4, "L5": 5}
    side = A / "pad4.json"
    ps = json.loads(side.read_text()).get("scale", 1.0) if side.exists() else 1.0   # tools/art/pad4.py resampling
    for k, pn, s, p, ox in sorted(ls, key=lambda t: (order[t[0]], t[1])):
        if only and k not in only or panels and pn not in panels:
            continue
        a = img(p); CH, CW = a.shape[:2]
        F = 1 - s
        lx = xs - F * (cam[0] - ref[0]); ly = ys - F * (cam[1] - ref[1])
        px = ((lx * ppm - (ox - pad)) * ps).astype(int); py = (CH - (ly * ppm + pad) * ps).astype(int)
        okx = (px >= 0) & (px < CW); oky = (py >= 0) & (py < CH)
        if not okx.any() or not oky.any():
            continue
        sub = a[np.clip(py, 0, CH - 1)][:, np.clip(px, 0, CW - 1)]
        al = sub[..., 3:4] * okx[None, :, None] * oky[:, None, None]
        out = out * (1 - al) + sub[..., :3] * al
    return (np.clip(out, 0, 1) * 255).astype(np.uint8)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("out"); ap.add_argument("camx", type=float)
    ap.add_argument("--only", default=None); ap.add_argument("--panels", default=None); ap.add_argument("--w", type=int, default=960)
    a = ap.parse_args()
    im = render(a.camx, a.only.split(",") if a.only else None, [int(x) for x in a.panels.split(",")] if a.panels else None, a.w)
    Image.fromarray(im).save(a.out)
