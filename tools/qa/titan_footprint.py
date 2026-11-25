"""The Titan's footprint on the real rendered frame (25 Nov 2026), from um/live/titan_loops.cs: for each loop and moment,
the game as drawn (_on) and the next frame with the Titan's renderer off (_off). Their difference is exactly what the
Titan adds to the picture, so this measures what a player sees, not the textures:
  - straight edges: long straight runs (>= 70 px, within 12 deg of horizontal or vertical) in the footprint's edge map,
    the signature of a box border or a cut line (his own outline is organic and never qualifies)
  - floating pieces: footprint components (>= 60 px) that do not touch his main body
  - presence: footprint area vs the loop's first moment (he never fades away: the owner's always-visible rule)
  - the top rows: does he reach the screen's top edge (his box top) without a visible cut line inside the view
Writes a contact sheet of the _on crops for review.
    ~/.venvs/ochrebound/bin/python -I tools/qa/titan_footprint.py DIR [SHEET.jpg]
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

d = Path(sys.argv[1])
pairs = sorted(d.glob("*_on.png"))
rect = None                                   # --rect x0,y0,x1,y1: the Titan's own screen box (from titan_rect.cs)
if "--rect" in sys.argv:
    rect = [int(v) for v in sys.argv[sys.argv.index("--rect") + 1].split(",")]
    sys.argv = sys.argv[:sys.argv.index("--rect")] + sys.argv[sys.argv.index("--rect") + 2:]
rep, crops = {}, []
for on in pairs:
    off = on.with_name(on.name.replace("_on", "_off"))
    if not off.exists():
        continue
    a = cv2.imread(str(on)).astype(np.float32); b = cv2.imread(str(off)).astype(np.float32)
    if a.shape != b.shape:
        continue
    diff = np.abs(a - b).max(2)
    if rect is not None:                      # what changed outside his own box is the rest of the living world
        keep = np.zeros_like(diff); x0r, y0r, x1r, y1r = rect
        keep[max(0, y0r):y1r, max(0, x0r):x1r] = 1; diff = diff * keep
    fp = cv2.GaussianBlur(diff, (0, 0), 1.0) > 4.0
    fp = cv2.morphologyEx(fp.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lb, st, _ = cv2.connectedComponentsWithStats(fp, 8)
    if n < 2:
        rep[on.stem[:-3]] = {"area": 0}; continue
    main = 1 + int(np.argmax(st[1:, 4]))
    near = cv2.dilate((lb == main).astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    floating = [int(st[i, 4]) for i in range(1, n) if i != main and st[i, 4] >= 60 and not near[lb == i].any()]
    x, y, w, h = st[main, :4]
    # straight runs on the footprint's own boundary
    edge = cv2.Canny((np.clip(cv2.GaussianBlur(diff, (0, 0), 1.2), 0, 64) * 4).astype(np.uint8), 40, 100)
    lines = cv2.HoughLinesP(edge, 1, np.pi / 180, threshold=60, minLineLength=70, maxLineGap=4)
    straight = []
    if lines is not None:
        for x1, y1, x2, y2 in lines.reshape(-1, 4):
            ang = abs(np.degrees(np.arctan2(y2 - y1, x2 - x1))) % 180
            if min(ang, 180 - ang) < 12 or abs(ang - 90) < 12:
                straight.append([int(x1), int(y1), int(x2), int(y2)])
    rep[on.stem[:-3]] = {"area": int(st[main, 4]), "box": [int(x), int(y), int(w), int(h)], "floating": floating,
                         "straight": straight[:6], "top_row_px": int(fp[0].sum()), "max_diff": round(float(diff.max()), 1)}
    pad = 30
    x0, y0 = max(0, x - pad), max(0, y - pad)
    c = a[y0:y + h + pad, x0:x + w + pad].astype(np.uint8)
    for x1, y1, x2, y2 in straight:
        cv2.line(c, (x1 - x0, y1 - y0), (x2 - x0, y2 - y0), (0, 0, 255), 2)
    crops.append((on.stem[:-3], c))
# presence per loop vs its first moment
loops = {}
for k, v in rep.items():
    loop, m = k.rsplit("_", 1)
    loops.setdefault(loop, []).append((int(m), v.get("area", 0)))
summary = {}
for loop, vals in loops.items():
    vals.sort(); a0 = max(1, vals[0][1])
    summary[loop] = {"areas": [v for _, v in vals], "min_vs_first": round(min(v for _, v in vals) / a0, 3)}
out = {"frames": len(rep), "straight_total": sum(len(v.get("straight", [])) for v in rep.values()),
       "floating_total": sum(len(v.get("floating", [])) for v in rep.values()), "loops": summary, "detail": rep}
print(json.dumps({k: v for k, v in out.items() if k != "detail"}, indent=1))
bad = {k: {kk: vv for kk, vv in v.items() if kk in ("straight", "floating")} for k, v in rep.items() if v.get("straight") or v.get("floating")}
if bad:
    print("FLAGGED", json.dumps(bad))
(d / "footprint.json").write_text(json.dumps(out, indent=1))
if len(sys.argv) > 2 and crops:
    W = max(c.shape[1] for _, c in crops); H = max(c.shape[0] for _, c in crops)
    cols = 5; rows = -(-len(crops) // cols)
    sheet = np.full((rows * (H + 22), cols * W, 3), 40, np.uint8)
    for i, (name, c) in enumerate(crops):
        r, q = divmod(i, cols)
        sheet[r * (H + 22) + 22:r * (H + 22) + 22 + c.shape[0], q * W:q * W + c.shape[1]] = c
        cv2.putText(sheet, name, (q * W + 4, r * (H + 22) + 16), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (255, 255, 255), 1)
    cv2.imwrite(sys.argv[2], sheet, [cv2.IMWRITE_JPEG_QUALITY, 88])
