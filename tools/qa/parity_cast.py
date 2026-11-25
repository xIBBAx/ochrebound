"""Rest-PNG vs MP4 parity in the real player, from web_proof.js URL OUT parity (?ochre-parity-qa, 25 Nov 2026): every 2 s
each giant switches, with no fade, between its rest drawing and its first loop's video held on that loop's first frame
(the same pose). The console line of each switch carries the giant's screen rectangle. For each switch: the cast frames
0.05-0.30 s before and 0.08-0.33 s after, inside the rectangle; the change at the switch is compared with the change
between two windows that both lie before it (the noise of the capture and of everything else moving there).
  bias = mean signed luma change over the rectangle's pixels that belong to the giant (pixels that differ from the
         rectangle's own sky/background by the giant's presence are unknown, so all rectangle pixels are used and the
         result is also given over the pixels that changed at all)
A colour/gamma mismatch shows as a bias that repeats with alternating sign at every switch, well above the control.
    ~/.venvs/ochrebound/bin/python -I tools/qa/parity_cast.py OUTDIR
"""
import json
import re
import sys
from pathlib import Path

import cv2
import numpy as np

out = Path(sys.argv[1])
res = json.loads((out / "result.json").read_text())
times = np.array([t for _, t in json.loads((out / "cast_times.json").read_text())])
fs = sorted((out / "cast").glob("f*.jpg"))
ev = []
for t, line in res.get("parity", []):
    m = re.search(r"\[parity\] (.+?) video=(\d) t=([\d.]+) rect=(-?\d+),(-?\d+),(-?\d+),(-?\d+) screen=(\d+)x(\d+)", line)
    if m:
        ev.append({"t": t, "who": m.group(1), "video": int(m.group(2)), "rect": [int(m.group(i)) for i in range(4, 8)],
                   "screen": [int(m.group(8)), int(m.group(9))]})
cache = {}
def Y(i):
    if i not in cache:
        cache[i] = cv2.cvtColor(cv2.imread(str(fs[i])), cv2.COLOR_BGR2GRAY).astype(np.float32)
    return cache[i]
def mean_frames(t0, t1):
    idx = np.nonzero((times >= t0) & (times <= t1))[0]
    return (np.mean([Y(i) for i in idx], 0), len(idx)) if len(idx) else (None, 0)
rows = []
for e in ev:
    if e["t"] < times[0] + 1.0 or e["t"] > times[-1] - 0.5:
        continue
    before, nb = mean_frames(e["t"] - 0.30, e["t"] - 0.05)
    after, na = mean_frames(e["t"] + 0.08, e["t"] + 0.33)
    c0, n0 = mean_frames(e["t"] - 0.80, e["t"] - 0.55)            # control: two windows both before the switch
    if before is None or after is None or c0 is None:
        continue
    H, W = before.shape
    sx, sy = W / e["screen"][0], H / e["screen"][1]
    x0, y0, x1, y1 = e["rect"]
    x0, x1 = max(0, int(x0 * sx)), min(W, int(x1 * sx)); y0, y1 = max(0, int(y0 * sy)), min(H, int(y1 * sy))
    if x1 - x0 < 20 or y1 - y0 < 20:
        continue
    d = (after - before)[y0:y1, x0:x1]; dc = (before - c0)[y0:y1, x0:x1]
    sign = 1 if e["video"] == 1 else -1                             # video - rest, whichever way it switched
    ch = np.abs(d) > 2.0
    rows.append({"who": e["who"], "to_video": e["video"], "t": round(e["t"] - times[0], 2), "frames": [nb, na, n0],
                 "bias_rect": round(float(sign * d.mean()), 3), "control_rect": round(float(dc.mean()), 3),
                 "abs_p95": round(float(np.percentile(np.abs(d), 95)), 2), "control_abs_p95": round(float(np.percentile(np.abs(dc), 95)), 2),
                 "changed_px": int(ch.sum()), "bias_changed": round(float(sign * d[ch].mean()), 2) if ch.any() else 0.0})
by = {}
for r in rows:
    by.setdefault(r["who"], []).append(r)
rep = {"switches": len(rows), "per_giant": {}}
for who, rr in by.items():
    b = np.array([r["bias_rect"] for r in rr]); c = np.array([r["control_rect"] for r in rr])
    rep["per_giant"][who] = {"switches": len(rr), "bias_video_minus_rest_mean": round(float(b.mean()), 3),
                             "bias_abs_max": round(float(np.abs(b).max()), 3), "control_abs_max": round(float(np.abs(c).max()), 3),
                             "abs_p95_median": round(float(np.median([r["abs_p95"] for r in rr])), 2),
                             "control_abs_p95_median": round(float(np.median([r["control_abs_p95"] for r in rr])), 2)}
print(json.dumps(rep, indent=1))
for r in rows:
    print(r)
(out / "parity.json").write_text(json.dumps({"report": rep, "switches": rows}, indent=1))
