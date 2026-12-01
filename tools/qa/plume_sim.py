"""Offline look-check of a ChimneySmoke plume (1 Dec 2026): particles born at a mouth with the component's own curves
(lifetime, rise, size, colour/alpha over life, one billow cell each, wind lean, noise curl) composited over a still of
the street, alpha-blended like the particle shader (straight alpha, vertex colour x texture). Not the engine: a
look-check of the drawing and the curves at game scale, to pick values before the build proves them.
    ~/.venvs/ochrebound/bin/python -I tools/qa/plume_sim.py SHEET.png BG.png OUT.png mouth_x mouth_y ppm [params.json]
(its defaults are the curves that shipped on 29 Nov; the 1 Dec 2026 curves of World.ChimneySmoke, for the kiln (Strength
1.25), are tools/qa/plume_sim_chimney.json)"""
import json, sys
import numpy as np, cv2
from PIL import Image
sheet = np.asarray(Image.open(sys.argv[1]).convert("RGBA")).astype(np.float32) / 255
bg = np.asarray(Image.open(sys.argv[2]).convert("RGB")).astype(np.float32) / 255
out, mx, my, ppm = sys.argv[3], float(sys.argv[4]), float(sys.argv[5]), float(sys.argv[6])
P = json.loads(open(sys.argv[7]).read()) if len(sys.argv) > 7 else {}
g = lambda k, d: P.get(k, d)
rng = np.random.default_rng(3)
rate, life0, life1 = g("rate", 6.9), g("life0", 8.0), g("life1", 11.0)
size0, size1 = g("size0", 0.38 * 0.85), g("size1", 0.38 * 1.2)
up = g("up", 0.62 * 1.25); upk = g("upk", [[0, 1], [0.25, 0.62], [1, 0.28]])
szk = g("szk", [[0, 0.55], [0.15, 1.05], [0.6, 2.9], [1, 4.2]])
colk = g("colk", [[0, 0.5], [0.16, 0.7], [0.5, 0.88], [1, 0.95]])
alk = g("alk", [[0, 0], [0.05, 0.85], [0.25, 0.62], [0.62, 0.3], [1, 0]])
a0 = g("a0", 0.665); lean = g("lean", 0.09); mouthw = g("mouthw", 0.42)
interp = lambda k, t: np.interp(t, [p[0] for p in k], [p[1] for p in k])
T = 30.0; dt = 1 / 30
parts = []
t = 0.0; acc = 0.0
while t < T:
    acc += rate * dt
    while acc >= 1:
        acc -= 1
        parts.append(dict(b=t, L=rng.uniform(life0, life1), x=rng.uniform(-mouthw / 2, mouthw / 2), y=0.0, s=rng.uniform(size0, size1),
                          c=int(rng.integers(0, 8)), r=rng.uniform(0, 6.28), vx=rng.uniform(-0.03, 0.05), ph=rng.uniform(0, 100)))
    for p in parts:
        age = (t - p["b"]) / p["L"]
        if age > 1: continue
        p["y"] += up * interp(upk, age) * dt
        p["x"] += (p["vx"] + lean * (t - p["b"]) + 0.3 * g("curl", 0.3) * interp([[0, 0.15], [0.4, 0.75], [1, 1]], age) * np.sin(p["ph"] + 0.7 * t)) * dt
    t += dt
img = bg.copy(); H, W = img.shape[:2]
live = [p for p in parts if (T - p["b"]) / p["L"] <= 1]
live.sort(key=lambda p: p["b"])                      # oldest first: youngest in front
for p in live:
    age = (T - p["b"]) / p["L"]
    sz = p["s"] * interp(szk, age) * ppm
    n = max(4, int(sz))
    r_, c_ = divmod(p["c"], 4)
    cell = sheet[r_ * 256:(r_ + 1) * 256, c_ * 256:(c_ + 1) * 256]
    M = cv2.getRotationMatrix2D((128, 128), np.degrees(p["r"]), 1.0)
    cell = cv2.warpAffine(cell, M, (256, 256))
    cell = cv2.resize(cell, (n, n), interpolation=cv2.INTER_AREA)
    cx, cy = mx + p["x"] * ppm, my - p["y"] * ppm
    x0, y0 = int(cx - n / 2), int(cy - n / 2)
    xs0, ys0, xs1, ys1 = max(0, x0), max(0, y0), min(W, x0 + n), min(H, y0 + n)
    if xs1 <= xs0 or ys1 <= ys0: continue
    c = cell[ys0 - y0:ys1 - y0, xs0 - x0:xs1 - x0]
    tint = interp(colk, age); al = interp(alk, age) * a0
    rgb = c[..., :3] * tint; a = c[..., 3:4] * al
    img[ys0:ys1, xs0:xs1] = rgb * a + img[ys0:ys1, xs0:xs1] * (1 - a)
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(out)
print(out, len(live), "live")
