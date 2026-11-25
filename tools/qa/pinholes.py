"""Small see-through holes enclosed by solid paint on the shipped planes (25 Nov 2026: a white speck in the forge's
ceiling at cam 22.5-24 was the sky showing through a hole in the street plane). A hole = a connected region of
alpha < 0.5 whose whole rim is solid (alpha > 0.9) and whose area is small (an arch opening or the sky is large).
    python tools/qa/pinholes.py [--max-area 6000]
"""
import json, sys
from pathlib import Path
import numpy as np, cv2
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
A = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
MAX = int(sys.argv[sys.argv.index("--max-area") + 1]) if "--max-area" in sys.argv else 6000
planes = [A / f"L{i}.png" for i in range(1, 6)] + [A / f"Panel{p}/L{i}.png" for p in (2, 3) for i in range(1, 6)]
out = {}
for p in planes:
    if not p.exists(): continue
    a = np.asarray(Image.open(p).convert("RGBA"))[..., 3].astype(np.float32) / 255
    clear = (a < 0.5).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(clear, 4)
    hits = []
    for i in range(1, n):
        x, y, w, h, area = st[i]
        if area > MAX or x == 0 or y == 0 or x + w >= a.shape[1] or y + h >= a.shape[0]: continue
        m = (lab[y:y + h, x:x + w] == i).astype(np.uint8)
        pad = np.pad(m, 3); rim = cv2.dilate(pad, np.ones((7, 7), np.uint8)) - pad
        ys, xs = np.nonzero(rim); ys += y - 3; xs += x - 3
        ok = (ys >= 0) & (xs >= 0) & (ys < a.shape[0]) & (xs < a.shape[1])
        if ok.sum() and (a[ys[ok], xs[ok]] > 0.9).mean() > 0.97:
            hits.append([int(x), int(y), int(w), int(h), int(area)])
    out[p.relative_to(A).as_posix()] = hits
    print(f"{p.relative_to(A).as_posix():14s} {len(hits)} enclosed holes, {sum(h[4] for h in hits)} px" + (f"  largest {sorted(hits, key=lambda h: -h[4])[:4]}" if hits else ""))
Path("/tmp/claude-1000/pinholes.json").write_text(json.dumps(out))
