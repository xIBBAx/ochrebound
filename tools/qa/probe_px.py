"""Which painted plane carries a screen pixel (25 Nov 2026, the live audit's repaint list): for a camera x and a point on
a 16:9 screen (fractions or 1366x768 px), every plane/panel's canvas px (painted size, the plane_patch.py box space)
and its coverage there, front to back. Mirrors tools/qa/plane_view.py (ParallaxLayer + HeroFrameBuilder).

    ~/.venvs/ochrebound/bin/python -I tools/qa/probe_px.py CAMX SX SY [SX SY ...]     # px on a 1366x768 screen
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
A = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
SW, SH = 1366, 768


def planes():
    hf = json.loads((A / "hero_frame.json").read_text())
    out = [(k, 1, lj["scroll"], A / lj["file"], 0) for k, lj in hf["layers"].items()]
    for pn in (2, 3, 4, 5):
        pj = A / f"Panel{pn}/panel{pn}.json"
        if not pj.exists():
            break
        m = json.loads(pj.read_text())
        out += [(k, pn, lj["scroll"], A / f"Panel{pn}" / lj["file"], m["origin_px"][0]) for k, lj in m["layers"].items()]
    return hf, out


def probe(camx, pts):
    hf, ls = planes()
    ppm, pad = hf["ppm"], hf["pad_px"]
    Wm, Hm = hf["plate_px"][0] / ppm, hf["plate_px"][1] / ppm
    ref = np.array([Wm / 2, Hm / 2]); cam = np.array([camx, Hm / 2])
    halfH = Hm / 2; halfW = halfH * SW / SH
    ps = json.loads((A / "pad4.json").read_text()).get("scale", 1.0)
    cache = {}
    for sx, sy in pts:
        x = cam[0] - halfW + (sx + 0.5) / SW * 2 * halfW
        y = cam[1] + halfH - (sy + 0.5) / SH * 2 * halfH
        print(f"screen ({sx}, {sy}) cam {camx}:")
        for k, pn, s, p, ox in sorted(ls, key=lambda t: (-int(t[0][1]), -t[1])):
            if p not in cache:
                cache[p] = np.asarray(Image.open(p).convert("RGBA"))
            a = cache[p]; CH, CW = a.shape[:2]
            F = 1 - s
            lx = x - F * (cam[0] - ref[0]); ly = y - F * (cam[1] - ref[1])
            px = (lx * ppm - (ox - pad)) * ps; py = CH - (ly * ppm + pad) * ps
            if 0 <= px < CW and 0 <= py < CH:
                al = a[int(py), int(px), 3]
                if al > 0:
                    print(f"   {k} panel{pn}: canvas ({px / ps:.0f}, {py / ps:.0f}) alpha {al} rgb {tuple(a[int(py), int(px), :3])}")


if __name__ == "__main__":
    v = sys.argv[1:]
    camx = float(v[0]); nums = [float(t) for t in v[1:]]
    probe(camx, list(zip(nums[0::2], nums[1::2])))
