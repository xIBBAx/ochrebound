"""Parallax gaps along the whole street: pixels where no painted plane but the sky (L0) covers the view, in the band
where the sky can never be seen (from the bridge's top up to the town's roofs). Mirrors plane_view's camera maths.

    ~/.venvs/ochrebound/bin/python -I tools/qa/gap_scan.py [--from 6.77] [--to 37.63] [--step 0.5] [--sheet OUT.jpg]
"""
import argparse, json, sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).resolve().parent))
import plane_view as pv


def coverage(camx, w=480, skip=("L0",)):
    hf, ls = pv.layers()
    ppm, pad = hf["ppm"], hf["pad_px"]
    Wm, Hm = hf["plate_px"][0] / ppm, hf["plate_px"][1] / ppm
    side = pv.A / "pad4.json"
    ps = json.loads(side.read_text()).get("scale", 1.0) if side.exists() else 1.0
    ref = np.array([Wm / 2, Hm / 2]); cam = np.array([camx, Hm / 2])
    h = int(round(w * 9 / 16)); halfH = Hm / 2; halfW = halfH * 16 / 9
    xs = cam[0] - halfW + (np.arange(w) + 0.5) / w * 2 * halfW
    ys = cam[1] + halfH - (np.arange(h) + 0.5) / h * 2 * halfH
    cov = np.zeros((h, w), np.float32)
    for k, pn, s, p, ox in ls:
        if k in skip:
            continue
        a = pv.img(p); CH, CW = a.shape[:2]; F = 1 - s
        lx = xs - F * (cam[0] - ref[0]); ly = ys - F * (cam[1] - ref[1])
        px = ((lx * ppm - (ox - pad)) * ps).astype(int); py = (CH - (ly * ppm + pad) * ps).astype(int)
        okx = (px >= 0) & (px < CW); oky = (py >= 0) & (py < CH)
        al = a[np.clip(py, 0, CH - 1)][:, np.clip(px, 0, CW - 1), 3] * okx[None, :] * oky[:, None]
        cov = cov + al * (1 - cov)
    return cov, ys


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--from", dest="x0", type=float, default=6.77); ap.add_argument("--to", type=float, default=37.63)
    ap.add_argument("--step", type=float, default=0.5); ap.add_argument("--y0", type=float, default=1.55)
    ap.add_argument("--y1", type=float, default=3.6); ap.add_argument("--sheet", default=None)
    a = ap.parse_args()
    worst, tiles, total = [], [], 0
    for c in np.arange(a.x0, a.to + 1e-6, a.step):
        cov, ys = coverage(c)
        band = (ys >= a.y0) & (ys <= a.y1)
        gap = (cov < 0.5) & band[:, None]
        n = int(gap.sum()); total += n
        worst.append((n, round(float(c), 2)))
        if a.sheet and n:
            v = np.dstack([cov * 255] * 3).astype(np.uint8); v[gap] = (255, 0, 255); tiles.append((c, v))
    worst.sort(reverse=True)
    print("gap px (of 480x270 per camera) in the band, worst cameras:", worst[:8], " total", total)
    if a.sheet and tiles:
        import cv2
        tiles = sorted(tiles, key=lambda t: -int((t[1] == (255, 0, 255)).all(2).sum()))[:8]
        ims = []
        for c, v in tiles:
            v = v.copy(); cv2.putText(v, f"cam {c:.2f}", (6, 20), 0, 0.6, (0, 0, 255), 2); ims.append(v)
        while len(ims) % 2: ims.append(np.zeros_like(ims[0]))
        Image.fromarray(np.concatenate([np.concatenate(ims[i:i + 2], 1) for i in range(0, len(ims), 2)], 0)).save(a.sheet, quality=85)
