"""The Titan's relief (owner, 24 Nov 2026: "Depth Anything V2 ... 2.5D relief, rim light, breathing"). Depth Anything V2
(small, ONNX, local) on ChatGPT's Titan painting, focused on the Titan: the depth is taken on a crop round his matte
(so the network spends its resolution on the face and hands), normalised inside his silhouette only (near = 1), moved
into the game's view with the same registration as his keys, and cut to each loop's box at the key texture's size and
padding (giant_T/<loop>/relief.png, 8-bit). GiantLit reads it for a camera-driven parallax of the brow and nose, a warm
rim on the sunward slopes, and the slow heave of his shoulders.

    ~/.venvs/ochrebound/bin/python -I tools/art/titan_relief.py
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import plate_layers as pl  # noqa: E402

ROOT = Path("/mnt/d/ochrebound")
TD = ROOT / "ArtDirection/titan"
FB = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks/giant_T"

A = np.asarray(Image.open(TD / "T_chatgpt1.png").convert("RGB"))
K = np.load(TD / "T_key_matte.npy").astype(np.uint8)
ys, xs = np.nonzero(K)
m = 40
x0, y0, x1, y1 = max(0, xs.min() - m), max(0, ys.min() - m), min(A.shape[1], xs.max() + m), min(A.shape[0], ys.max() + m)
crop = A[y0:y1, x0:x1]
tmp = TD / "T_relief_crop.png"
Image.fromarray(crop).save(tmp)
pl.depth(str(tmp), TD / "T_relief_crop.npy")
d = np.load(TD / "T_relief_crop.npy")
full = np.zeros(A.shape[:2], np.float32); full[y0:y1, x0:x1] = d
inside = cv2.erode(K, np.ones((5, 5), np.uint8)) > 0
lo, hi = np.percentile(full[inside], 2), np.percentile(full[inside], 98)
full = np.clip((full - lo) / max(hi - lo, 1e-4), 0, 1) * (cv2.GaussianBlur(K.astype(np.float32), (0, 0), 3) > 0.2)
full = cv2.GaussianBlur(full, (0, 0), 1.5)
pj = json.loads((TD / "T_pair.json").read_text())
M1 = np.float32(pj["to_input"]["M"]); IW, IH = pj["size"]
dv = cv2.warpAffine(full, M1, (IW, IH), flags=cv2.INTER_LINEAR)
vb = FB / "giant_T_video.json"
if vb.exists():
    # the video book (giants.py video, 25 Nov 2026): one box for every loop, the rest drawing's relief serves them all
    # (the Titan's head barely moves within a loop; the brow and nose keep their camera parallax)
    v = json.loads(vb.read_text())
    bx, by, bw, bh = v["box"]; wp, hp, w_, h_ = v["tex"]
    c = cv2.resize(dv[by:by + bh, bx:bx + bw], (w_, h_), interpolation=cv2.INTER_AREA)
    img = np.zeros((hp, wp), np.uint8); img[hp - h_:, :w_] = (np.clip(c, 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(img).save(FB / "rest_relief.png")
    v["relief"] = "rest_relief.png"
    vb.write_text(json.dumps(v, indent=1))
    print("relief for the video book", (bx, by, bw, bh))
    raise SystemExit
book = json.loads((FB / "giant_T.json").read_text())
sc = book["scale"]
for lp in book["loops"]:
    bx, by, bw, bh = lp["box"]; wp, hp, w_, h_ = lp["tex"]
    c = cv2.resize(dv[by:by + bh, bx:bx + bw], (w_, h_), interpolation=cv2.INTER_AREA)
    img = np.zeros((hp, wp), np.uint8); img[hp - h_:, :w_] = (np.clip(c, 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(img).save(FB / lp["key"] / "relief.png")
    lp["relief"] = f"{lp['key']}/relief.png"
(FB / "giant_T.json").write_text(json.dumps(book, indent=1))
print("relief for", [lp["key"] for lp in book["loops"]], "crop", (x0, y0, x1, y1))
