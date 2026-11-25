"""The title -> film -> game handoff on the live page, measured (25 Nov 2026), from web_proof.js URL OUT handoff:
a 30 fps screencast of real GPU Chrome from the title through Play, the whole opening film, the golden breath and into
the game, plus the page's own timeline (film clock, layer opacities) sampled every 100 ms.

Reports
  - click latency: from the Play click to the first frame that differs from the title (the film's first frame coming up)
  - black frames anywhere (mean luma < 6/255) and the longest run of them
  - frozen spans while the film plays (consecutive frames that do not change for over 0.5 s) and film-clock stalls
    (the video's currentTime not advancing for over 0.3 s while it is playing)
  - the film's own length on screen vs its duration
  - the handoff: the luma path from the film's last frame through the gold to the game; any frame-to-frame jump that
    is not part of the golden ramp (a flash or a pop) and whether the first game frame after the gold is a drawn frame

    python tools/qa/handoff_cast.py OUTDIR [--json FILE]
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

out = Path(sys.argv[1])
fs = sorted((out / "cast").glob("f*.jpg"))
times = np.array([t for _, t in json.loads((out / "cast_times.json").read_text())])
tl = json.loads((out / "timeline.json").read_text())
res = json.loads((out / "result.json").read_text())
click, game = res["click_at"], res["game_at"]
small = []
for f in fs:
    im = cv2.imread(str(f), cv2.IMREAD_COLOR)
    small.append(cv2.resize(im, (240, 135), interpolation=cv2.INTER_AREA).astype(np.float32))
S = np.stack(small)
Y = S.mean(3).mean((1, 2))
D = np.abs(np.diff(S, axis=0)).mean((1, 2, 3))          # mean abs change per step, 0-255
rep = {"frames": len(fs), "seconds": round(float(times[-1] - times[0]), 2),
       "cast_interval_ms": {"median": round(float(np.median(np.diff(times))) * 1000, 1), "p99": round(float(np.percentile(np.diff(times), 99)) * 1000, 1)}}
ci = int(np.searchsorted(times, click))
after = np.nonzero(np.abs(S[ci:] - S[max(0, ci - 1)]).mean((1, 2, 3)) > 4.0)[0]
rep["click_to_first_change_ms"] = round(float(times[ci + after[0]] - click) * 1000, 0) if len(after) else None
black = Y < 6.0
runs, r = [], 0
for b in black:
    r = r + 1 if b else 0
    runs.append(r)
rep["black_frames"] = int(black.sum()); rep["longest_black_run"] = int(max(runs) if runs else 0)
# the film's window on the page timeline
film_on = [(t, s) for t, s in tl if not s["filmHidden"] and s["fp"]]
if film_on:
    f0, f1 = film_on[0][0], film_on[-1][0]
    rep["film_on_page_s"] = round(f1 - f0, 2)
    rep["film_clock_end_s"] = max(s["ft"] for _, s in film_on)
    stalls, last_t, last_v = [], None, None
    for t, s in film_on:
        if last_v is not None and s["ft"] == last_v and s["ft"] > 0:
            if t - last_t > 0.3: stalls.append([round(last_t - click, 2), round(t - last_t, 2)])
        else:
            last_t, last_v = t, s["ft"]
    rep["film_clock_stalls"] = stalls[:10]
    a, b = np.searchsorted(times, f0 + 0.5), np.searchsorted(times, f1 - 0.2)
    frozen, start = [], None
    for i in range(a, max(a, b - 1)):
        if D[i] < 0.25:
            start = i if start is None else start
        else:
            if start is not None and times[i] - times[start] > 0.5: frozen.append([round(times[start] - click, 2), round(times[i] - times[start], 2)])
            start = None
    rep["film_frozen_spans"] = frozen
# the handoff: from the last film frame through the gold into the game (2 s after the gold is gone)
gold = [(t, s["gold"]) for t, s in tl if s["gold"] > 0.01]
if gold and isinstance(game, float):
    g0 = gold[0][0]
    a, b = np.searchsorted(times, g0 - 0.5), np.searchsorted(times, game + 2.0)
    seg = Y[a:b]
    steps = np.abs(np.diff(seg))
    # the gold ramps (0.9 s in, 1.6 s out): a pop is a single step far above its neighbours
    pops = []
    for i in range(1, len(steps) - 1):
        nb = max(steps[i - 1], steps[i + 1])
        if steps[i] > 6.0 and steps[i] > 3.0 * max(nb, 0.5):
            pops.append([round(times[a + i] - click, 2), round(float(seg[i + 1] - seg[i]), 1)])
    rep["handoff"] = {"gold_from_s": round(g0 - click, 2), "game_at_s": round(game - click, 2),
                      "luma_path": [round(float(v), 1) for v in seg[:: max(1, len(seg) // 24)]],
                      "max_step": round(float(steps.max()), 2) if len(steps) else 0, "pops": pops,
                      "black_in_handoff": int((seg < 6).sum())}
    gi = int(np.searchsorted(times, game + 0.3))
    rep["game_frame_luma"] = round(float(Y[min(gi, len(Y) - 1)]), 1)
print(json.dumps(rep, indent=1))
if "--json" in sys.argv:
    Path(sys.argv[sys.argv.index("--json") + 1]).write_text(json.dumps(rep, indent=1))
