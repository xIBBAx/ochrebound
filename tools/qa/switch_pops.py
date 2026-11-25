"""Rest <-> video switches of the giants on the live page, measured from a screencast (25 Nov 2026; web_proof.js URL OUT
giants with ?ochre-giants-qa, where they switch every few seconds). A giant at rest is a still drawing; when a loop
starts, the video's first frames are that same pose, crossfaded in over 0.35 s, and at its end the video's last frames
fade back into the still drawing. So in every small tile of the frame over a giant:
  - an ONSET is a tile that has been still for >= 0.6 s and starts to change; the switch is clean when the tile's mean
    brightness over the first 4 changing frames equals its still level (a colour/gamma mismatch between the PNG and the
    MP4 would add a step right there, before any real motion);
  - an OFFSET is a tile that has been changing and comes to rest for >= 0.6 s; clean when the still level equals the
    last 4 changing frames.
Also reports every interval between screencast frames over 100 ms while giants were switching (a decode stall).
    ~/.venvs/ochrebound/bin/python -I tools/qa/switch_pops.py CASTDIR [--json OUT]
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

d = Path(sys.argv[1]); fs = sorted(d.glob("f*.jpg"))
times = np.array([t for _, t in json.loads((d.parent / "cast_times.json").read_text())])
T = 32
Y = []
for f in fs:
    g = cv2.imread(str(f), cv2.IMREAD_GRAYSCALE)
    g = cv2.resize(g, (g.shape[1] // 2, g.shape[0] // 2), interpolation=cv2.INTER_AREA).astype(np.float32)[: int(g.shape[0] * 0.3)]
    h, w = g.shape
    Y.append(g[: h // T * T, : w // T * T].reshape(h // T, T, w // T, T).mean((1, 3)))
Y = np.stack(Y)                                       # frames x rows x cols (tile means)
step = np.abs(np.diff(Y, axis=0))                     # per-frame change
n = len(Y)
dt = np.diff(times)
win = lambda t, s: int(round(s / max(1e-3, float(np.median(dt)))))
STILL = win(0, 0.6)
onsets, offsets = [], []
for r in range(Y.shape[1]):
    for c in range(Y.shape[2]):
        moving = step[:, r, c] > 0.6                  # the tile changed this frame
        # smooth: a frame is "active" if any change within +-2 frames (video at 24 fps, screencast at ~70)
        act = np.convolve(moving.astype(float), np.ones(5), "same") > 0
        i = 0
        while i < len(act):
            if not act[i]:
                j = i
                while j < len(act) and not act[j]:
                    j += 1
                still_len = j - i
                if still_len >= STILL and j < len(act):          # still for >= 0.6 s, then it starts: an onset
                    k = j
                    while k < len(act) and act[k]:
                        k += 1
                    if k - j >= win(0, 0.5):                    # a real loop, not a flicker
                        lvl = Y[max(i, j - STILL):j, r, c].mean()
                        after = Y[j + 1:j + 5, r, c].mean()
                        onsets.append((float(times[j] - times[0]), r, c, float(after - lvl)))
                if still_len >= STILL and i > 0:                # was changing, now still for >= 0.6 s: an offset
                    lvl = Y[i:i + STILL, r, c].mean()
                    before = Y[max(0, i - 4):i, r, c].mean()
                    offsets.append((float(times[i] - times[0]), r, c, float(before - lvl)))
                i = j
            else:
                i += 1
on = np.array([o[3] for o in onsets]) if onsets else np.zeros(1)
off = np.array([o[3] for o in offsets]) if offsets else np.zeros(1)
rep = {"frames": n, "seconds": round(float(times[-1] - times[0]), 1),
       "cast_interval_ms": {"median": round(float(np.median(dt)) * 1000, 1), "p99": round(float(np.percentile(dt, 99)) * 1000, 1),
                            "over_100ms": [[round(float(times[i] - times[0]), 2), round(float(dt[i]) * 1000)] for i in np.nonzero(dt > 0.1)[0]]},
       "onsets": len(onsets), "onset_step": {"median_abs": round(float(np.median(np.abs(on))), 2), "p95_abs": round(float(np.percentile(np.abs(on), 95)), 2), "max_abs": round(float(np.abs(on).max()), 2), "mean_signed": round(float(on.mean()), 2)},
       "offsets": len(offsets), "offset_step": {"median_abs": round(float(np.median(np.abs(off))), 2), "p95_abs": round(float(np.percentile(np.abs(off), 95)), 2), "max_abs": round(float(np.abs(off).max()), 2), "mean_signed": round(float(off.mean()), 2)},
       "worst_onsets": sorted(onsets, key=lambda o: -abs(o[3]))[:6], "worst_offsets": sorted(offsets, key=lambda o: -abs(o[3]))[:6]}
print(json.dumps(rep, indent=1))
if "--json" in sys.argv:
    Path(sys.argv[sys.argv.index("--json") + 1]).write_text(json.dumps(rep, indent=1))
