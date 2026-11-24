"""Check an in-place v2 flipbook (tools/art/flipbook.py v2): frames composited over the still surroundings at even
steps, the loop seam (last -> first) next to an ordinary step, and a stillness map (how far any pixel of the
composite ever moves from the surroundings: only the actor may light up).

    ~/.venvs/ochrebound/bin/python -I tools/qa/flip_check.py NAME OUT.jpg
"""
import json, sys
from pathlib import Path
import numpy as np
from PIL import Image

A = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
name, out = sys.argv[1], sys.argv[2]
d = A / name
m = json.loads((d / f"{name}.json").read_text())
def ld(f):
    return np.asarray(Image.open(d / f).convert("RGBA")).astype(np.float32) / 255
base = ld(m["base"]["file"])
bh, bw = base.shape[:2]
H0 = bh
sc = m["scale"]
def comp(k, i):
    c = m["clips"][k]
    f = ld(c["files"][i]); wp, hp, w, h = c["sizes"][i]; ox, oy = c["offsets_px"][i]
    img = base.copy()
    x0 = int(round(ox * sc)); y0 = (bh - int(round(m["size_px"][1] * sc))) + int(round(oy * sc))
    sub = f[hp - h:, :w]
    y1, x1 = min(bh, y0 + h), min(bw, x0 + w)
    seg = img[y0:y1, x0:x1]
    s = sub[:y1 - y0, :x1 - x0]
    seg[..., :3] = s[..., :3] + seg[..., :3] * (1 - s[..., 3:4])
    seg[..., 3:4] = s[..., 3:4] + seg[..., 3:4] * (1 - s[..., 3:4])
    return img
rows = []
bg = np.array([0.35, 0.45, 0.35], np.float32)
for k, c in m["clips"].items():
    n = len(c["files"])
    idx = [0, n // 5, 2 * n // 5, 3 * n // 5, 4 * n // 5, n - 1]
    tiles = [comp(k, i) for i in idx]
    tiles = [t[..., :3] + bg * (1 - t[..., 3:4]) for t in tiles]
    rows.append(np.concatenate(tiles, 1))
    stack = [comp(k, i)[..., :3] for i in range(0, n, 3)]
    mv = np.max([np.abs(s - stack[0]).max(2) for s in stack], 0)
    inside = base[..., 3] > 0.5
    print(f"{k}: still surroundings: {(mv[inside] < 3 / 255).mean():.1%} of the matte never moves by 3/255; moving {(mv[inside] >= 3 / 255).mean():.1%}")
    rows.append(np.concatenate([np.dstack([np.clip(mv * 4, 0, 1)] * 3)] + [np.zeros_like(tiles[0])] * 5, 1))
im = np.concatenate(rows, 0)
Image.fromarray((np.clip(im, 0, 1) * 255).astype(np.uint8)).resize((1800, int(1800 * im.shape[0] / im.shape[1]))).save(out)
print(json.dumps(m.get("seams")))
