"""The screen at the camera where each wash blob (tools/qa/reveal_map.py) is most exposed, the blob outlined in red.

    ~/.venvs/ochrebound/bin/python -I tools/qa/reveal_shots.py REVEAL_DIR OUT.jpg [--top 3]
"""
import argparse, json, sys
from pathlib import Path
import cv2, numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import plane_view as pv

ap = argparse.ArgumentParser(); ap.add_argument("rdir"); ap.add_argument("out"); ap.add_argument("--top", type=int, default=3)
a = ap.parse_args()
r = json.loads((Path(a.rdir) / "reveal.json").read_text())
hf, ls = pv.layers(); ppm, pad = hf["ppm"], hf["pad_px"]
Wm, Hm = hf["plate_px"][0] / ppm, hf["plate_px"][1] / ppm; ref = Wm / 2
scroll = {k: s for k, pn, s, p, ox in ls}
W = 960; H = 540; halfW = Hm / 2 * 16 / 9
tiles = []
for k, d in r["depths"].items():
    for b in d["wash_blobs_canvas_px"][:a.top]:
        x, y, w, h, area, c = b
        c = float(np.clip(c, halfW, r["range_m"][1]))
        im = pv.render(c, w=W).copy()
        F = 1 - scroll[k]
        def sx(G): return int(((G - pad) / ppm + F * (c - ref) - (c - halfW)) / (2 * halfW) * W)
        def sy(G): return int((G - pad) / hf["plate_px"][1] * H)
        cv2.rectangle(im, (sx(x), sy(y)), (sx(x + w), sy(y + h)), (255, 0, 0), 2)
        cv2.putText(im, f"{k} cam {c:.1f} {area}px", (8, 24), 0, 0.7, (255, 0, 0), 2)
        tiles.append(im)
while len(tiles) % 2: tiles.append(np.zeros_like(tiles[0]))
cv2.imwrite(a.out, cv2.cvtColor(np.concatenate([np.concatenate(tiles[i:i + 2], 1) for i in range(0, len(tiles), 2)]), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 85])
print(len(tiles), "shots")
