"""The Titan along the whole walk (25 Nov 2026), from um/live/titan_walk.cs: at every 0.75 m of camera travel, right to
the street's end and back, the frame as drawn and the next with the Titan's renderer off, plus his screen rectangle.
Per capture, inside his own rectangle (the King's and Queen's rectangles, whose videos change between the two frames,
are left out of the detached-piece test):
  - footprint: the pixels he adds (|on - off| > 4); visible = footprint / his unoccluded footprint (the 90th percentile
    of the walk's captures with his rectangle fully on screen)
  - straight: long straight runs (>= 70 px within 12 deg of horizontal/vertical) on the footprint's edge map
  - detached: footprint pieces >= 60 px not touching his main body
Writes walk.json and a contact sheet of every capture's crop.
    ~/.venvs/ochrebound/bin/python -I tools/qa/titan_walk_report.py DIR [SHEET.jpg]
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

d = Path(sys.argv[1])
rows = []
for line in (d / "rects.txt").read_text().splitlines():
    if not line.startswith("w"):
        continue
    t = line.split()
    rect = lambda s: [int(float(v)) for v in s.split(",")]
    rows.append({"id": t[0], "cam": float(t[2]), "leg": int(t[4]), "titan": rect(t[6]), "loop": t[7], "state": t[8],
                 "king": rect(t[10]), "queen": rect(t[13])})
res = []
crops = []
for r in rows:
    on, off, off2 = d / f"{r['id']}_on.png", d / f"{r['id']}_off.png", d / f"{r['id']}_off2.png"
    if not (on.exists() and off.exists()):
        continue
    a = cv2.imread(str(on)).astype(np.float32); b = cv2.imread(str(off)).astype(np.float32)
    # off -> on -> off: a pixel is his only if the frame with him differs from BOTH frames without him while those two
    # agree (anything else that animated between the frames - a ship gliding, smoke, cloth, a bird - is not his)
    b2 = cv2.imread(str(off2)).astype(np.float32) if off2.exists() else b
    calm = np.abs(b - b2).max(2) <= 3.0
    H, W = a.shape[:2]
    x0, y0, x1, y1 = r["titan"]
    cx0, cy0, cx1, cy1 = max(0, x0), max(0, y0), min(W, x1), min(H, y1)
    if cx1 <= cx0 or cy1 <= cy0:
        res.append({**r, "onscreen": 0.0, "area": 0}); continue
    onscreen = (cx1 - cx0) * (cy1 - cy0) / max(1, (x1 - x0) * (y1 - y0))
    diff = np.zeros((H, W), np.float32)
    dd = np.minimum(np.abs(a - b).max(2), np.abs(a - b2).max(2)) * calm
    diff[cy0:cy1, cx0:cx1] = dd[cy0:cy1, cx0:cx1]
    fp = cv2.morphologyEx((cv2.GaussianBlur(diff, (0, 0), 1.0) > 4.0).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    others = np.zeros((H, W), np.uint8)
    for k in ("king", "queen"):
        kx0, ky0, kx1, ky1 = r[k]
        others[max(0, ky0 - 12):max(0, min(H, ky1 + 12)), max(0, kx0 - 12):max(0, min(W, kx1 + 12))] = 1
    n, lb, st, _ = cv2.connectedComponentsWithStats(fp, 8)
    area, straight, detached = 0, [], []
    if n > 1:
        main = 1 + int(np.argmax(st[1:, 4])); area = int(st[main, 4])
        near = cv2.dilate((lb == main).astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
        for i in range(1, n):
            if i != main and st[i, 4] >= 60 and not near[lb == i].any() and not others[lb == i].any():
                detached.append([int(v) for v in st[i]])
        edge = cv2.Canny((np.clip(cv2.GaussianBlur(diff, (0, 0), 1.2), 0, 64) * 4).astype(np.uint8), 40, 100)
        edge[others > 0] = 0
        lines = cv2.HoughLinesP(edge, 1, np.pi / 180, threshold=60, minLineLength=70, maxLineGap=4)
        if lines is not None:
            for x1_, y1_, x2_, y2_ in lines.reshape(-1, 4):
                ang = abs(np.degrees(np.arctan2(y2_ - y1_, x2_ - x1_))) % 180
                if min(ang, 180 - ang) < 12 or abs(ang - 90) < 12:
                    straight.append([int(x1_), int(y1_), int(x2_), int(y2_)])
    res.append({**r, "onscreen": round(onscreen, 3), "area": area, "straight": straight, "detached": detached})
    if area:
        c = a[max(0, cy0 - 10):min(H, cy1 + 20), max(0, cx0 - 10):min(W, cx1 + 10)].astype(np.uint8).copy()
        for x1_, y1_, x2_, y2_ in straight:
            cv2.line(c, (x1_ - max(0, cx0 - 10), y1_ - max(0, cy0 - 10)), (x2_ - max(0, cx0 - 10), y2_ - max(0, cy0 - 10)), (0, 0, 255), 2)
        crops.append((f"{r['id']} cam {r['cam']:.1f} {r['loop']}", c))
full = np.percentile([x["area"] for x in res if x.get("onscreen", 0) >= 0.9 and x["area"] > 0] or [1], 90)
for x in res:
    x["visible"] = round(x["area"] / full, 3) if full else 0
rep = {"captures": len(res), "full_area_px": int(full),
       "straight_total": sum(len(x.get("straight", [])) for x in res),
       "detached_total": sum(len(x.get("detached", [])) for x in res),
       "onscreen_captures": sum(1 for x in res if x.get("onscreen", 0) > 0),
       "min_visible_when_on_screen": min([x["visible"] for x in res if x.get("onscreen", 0) >= 0.9] or [0]),
       "cams_below_50pct_visible": [(x["cam"], x["visible"], x["onscreen"]) for x in res if x["visible"] < 0.5]}
print(json.dumps(rep, indent=1))
for x in res:
    flag = ("STRAIGHT " if x.get("straight") else "") + ("DETACHED " if x.get("detached") else "")
    print(f"{x['id']} leg {x['leg']} cam {x['cam']:6.2f} on-screen {x.get('onscreen', 0):.2f} visible {x['visible']:.2f} {x['loop']:<13} {x['state']:<7} {flag}{x.get('straight') or ''}{x.get('detached') or ''}")
(d / "walk.json").write_text(json.dumps({"report": rep, "captures": res}, indent=1))
if len(sys.argv) > 2 and crops:
    W_ = max(c.shape[1] for _, c in crops); H_ = max(c.shape[0] for _, c in crops); cols = 4; rws = -(-len(crops) // cols)
    sheet = np.full((rws * (H_ + 20), cols * W_, 3), 40, np.uint8)
    for i, (name, c) in enumerate(crops):
        rr, q = divmod(i, cols)
        sheet[rr * (H_ + 20) + 20:rr * (H_ + 20) + 20 + c.shape[0], q * W_:q * W_ + c.shape[1]] = c
        cv2.putText(sheet, name, (q * W_ + 4, rr * (H_ + 20) + 15), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (255, 255, 255), 1)
    cv2.imwrite(sys.argv[2], sheet, [cv2.IMWRITE_JPEG_QUALITY, 85])
