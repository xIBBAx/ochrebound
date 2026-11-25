"""Offline depth/quality check of a giant's packed video loops (tools/art/giants.py video): the decoded frames composited
over the game's own far view at their box exactly as GiantLit draws them (straight colour x coverage, coverage stored
sRGB-encoded in the lower half), one sheet per loop: composite on top, coverage below.

    giant_vcheck.py G1 laugh_ear 0,48,96,144 OUT.jpg [--zoom]
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

R = Path("/mnt/d/ochrebound")
name, loop, frames, out = sys.argv[1], sys.argv[2], [int(x) for x in sys.argv[3].split(",")], sys.argv[4]
G = R / ("ArtDirection/titan" if name == "T" else "ArtDirection/giants")
vj = json.loads((R / f"unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks/giant_{name}/giant_{name}_video.json").read_text())
x0, y0, bw, bh = vj["box"]; wp, hp, w_, h_ = vj["tex"]
view = G / f"{name}_view_now.png"
base = G / f"{name}_input.png"
base = base if base.exists() else G / f"{name}_input_full.png"
inp = np.asarray(Image.open(view if view.exists() else base).convert("RGB")).astype(np.float32) / 255
bg = cv2.resize(inp[y0:y0 + bh, x0:x0 + bw], (w_, h_), interpolation=cv2.INTER_AREA)
lin = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
cap = cv2.VideoCapture(str(R / "unity/Ochrebound/Assets/StreamingAssets" / [l["file"] for l in vj["loops"] if l["key"] == loop][0]))
res, i = [], 0
while True:
    ok, f = cap.read()
    if not ok:
        break
    if i in frames:
        f = cv2.cvtColor(f, cv2.COLOR_BGR2RGB).astype(np.float32) / 255
        col = f[:hp][hp - h_:, :w_]; al = lin(f[hp:][hp - h_:, :w_, 1])
        c = col * al[..., None] + bg * (1 - al[..., None])
        res.append(np.concatenate([c, np.repeat(al[..., None], 3, 2)], 0))
    i += 1
s = np.concatenate(res, 1)
if "--zoom" not in sys.argv:
    s = cv2.resize(s, (min(2400, s.shape[1]), int(s.shape[0] * min(2400, s.shape[1]) / s.shape[1])), interpolation=cv2.INTER_AREA)
Image.fromarray((np.clip(s, 0, 1) * 255).astype(np.uint8)).save(out, quality=88)
print(name, loop, "frames", i, "sheet", s.shape)
