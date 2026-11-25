"""Brightness continuity of the giants on the live WebGL page (25 Nov 2026), from a screencast of real Chrome
(tools: D:/ochrebound-tools/winnode/web_proof.js URL OUT giants). Each giant switches between its still rest drawing
and its playing video every few seconds there (?ochre-giants-qa). A colour/gamma mismatch between the two shows as a
sudden shift of the giant's whole mean brightness at a switch; motion only moves paint around. Boxes = the moving
regions of the upper frame (temporal std). Per box: the mean-luma step between consecutive frames; a POP is a step
above max(1.5/255, 5 x the box's median step) that is not part of a sustained move.
    python tools/qa/cast_parity.py CASTDIR [--json OUT]
"""
import json, sys
from pathlib import Path
import numpy as np, cv2

d = Path(sys.argv[1]); fs = sorted(d.glob("f*.jpg"))
times = json.loads((d.parent / "cast_times.json").read_text()) if (d.parent / "cast_times.json").exists() else None
def gray(f):   # half resolution, streamed (a 45 s cast at 1080p no longer fits in memory at once, 25 Nov 2026)
    im = cv2.imread(str(f), cv2.IMREAD_GRAYSCALE)
    return cv2.resize(im, (im.shape[1] // 2, im.shape[0] // 2), interpolation=cv2.INTER_AREA).astype(np.float32)
# pass 1: per-pixel temporal std of the upper frame (Welford), to find the moving regions
n0 = 0; mean = None; m2 = None
for f in fs:
    g = gray(f); H, W = g.shape; g = g[: int(H * 0.6)]
    if mean is None: mean = np.zeros_like(g); m2 = np.zeros_like(g)
    n0 += 1; d = g - mean; mean += d / n0; m2 += d * (g - mean)
sd = np.sqrt(m2 / max(1, n0 - 1)) * 1.0
mov = (cv2.GaussianBlur(sd, (0, 0), 6) > 2.5).astype(np.uint8)
n, lab, st, _ = cv2.connectedComponentsWithStats(mov, 8)
boxes = [tuple(int(v) for v in st[i][:4]) for i in range(1, n) if st[i][4] > 750]   # (3000 at full size)
# pass 2: each box's mean luma per frame
M = np.zeros((len(fs), len(boxes)), np.float32)
for k, f in enumerate(fs):
    g = gray(f)
    for j, (x, y, w, h) in enumerate(boxes):
        M[k, j] = g[y:y + h, x:x + w].mean()
res = {"frames": len(fs), "size": [W, H], "boxes": []}
if times:
    ts = np.array([t for _, t in times]); dt = np.diff(ts); res["cast_interval_ms"] = {"median": round(float(np.median(dt)) * 1000, 1), "max": round(float(dt.max()) * 1000, 1)}
for j, (x, y, w, h) in enumerate(boxes):
    m = M[:, j]
    step = np.abs(np.diff(m))
    thr = max(1.5, 5 * float(np.median(step)))
    pops = []
    for i in np.nonzero(step > thr)[0]:
        # a sustained move (several frames of change in a row) is motion; a lone jump is a pop
        ctx = step[max(0, i - 2):i + 3]
        if (ctx > thr * 0.5).sum() <= 1:
            pops.append([int(i), round(float(m[i + 1] - m[i]), 2)])
    res["boxes"].append({"box": [2 * x, 2 * y, 2 * w, 2 * h], "mean_luma": round(float(m.mean()), 1), "median_step": round(float(np.median(step)), 3),
                         "max_step": round(float(step.max()), 2), "threshold": round(thr, 2), "pops": pops})
print(json.dumps(res, indent=1))
if "--json" in sys.argv: Path(sys.argv[sys.argv.index("--json") + 1]).write_text(json.dumps(res, indent=1))
