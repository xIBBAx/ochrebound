"""Motion bursts from the live page (winnode/web_proof.js ... bursts): what a player would see as a frozen actor, a
stuck video ending or a brightness pop, measured from the 30 fps screencast of each 16 s stop (25 Nov 2026, the live
audit D-10/D-11/D-12; owner: 0 freezes > 0.3 s, 0 luma pops).

The kids stand still during a burst and the camera does not move, so every change on screen is the town's own life.
The frame is cut into 16 x 16 px blocks (at half size). A block is LIVE when something moves in it for most of the burst
(changes between consecutive frames on >= ACTIVE of the burst's time): a worker's hands, a giant, a bird. For a live
block, a FREEZE is the longest time its picture stays the same (mean |difference| to the start of the run under
STILL levels): a video holding its last frame, a flipbook resting in one drawing. A POP is a frame where a group of
blocks jumps in brightness together, by more than POP levels, while neither the frame before nor the one after moves
much there (a gamma or exposure step, not motion).
Page stalls: the longest gap between two screencast frames (the page painted nothing new).

    ~/.venvs/ochrebound/bin/python -I tools/qa/burst_report.py OUTDIR [--still 1.2] [--freeze 0.3]
"""
import argparse
import json
from pathlib import Path

import cv2
import numpy as np

B = 16            # block size at half resolution
ACTIVE = 0.55     # share of the burst's time a live block is moving
MOVE = 1.6        # mean |diff| between consecutive frames that counts as moving (JPEG noise is ~0.5)
POP = 3.0         # luma levels


def load(d):
    fs = sorted(d.glob("f*.jpg"))
    times = dict((i, t) for i, t in json.loads((d / "times.json").read_text()))
    ts = np.array([times.get(i, np.nan) for i in range(len(fs))], np.float64)
    ims = []
    for f in fs:
        g = cv2.imread(str(f), cv2.IMREAD_GRAYSCALE)
        ims.append(cv2.resize(g, (g.shape[1] // 2, g.shape[0] // 2), interpolation=cv2.INTER_AREA))
    a = np.stack(ims).astype(np.float32)
    H, W = a.shape[1] // B * B, a.shape[2] // B * B
    return a[:, :H, :W], ts


def blocks(x):
    n, H, W = x.shape
    return x.reshape(n, H // B, B, W // B, B).mean((2, 4))


def stop_report(d, still, freeze_s):
    a, ts = load(d)
    n = len(a)
    if n < 10:
        return {"frames": n, "note": "too few frames"}
    dur = ts[-1] - ts[0]
    gaps = np.diff(ts)
    bm = blocks(a)                                             # mean luma per block
    dd = blocks(np.abs(np.diff(a, axis=0)))                    # mean |diff| per block, consecutive frames
    moving = dd > MOVE
    # time-weighted activity: each frame interval that moved counts its own length
    act = (moving * gaps[:, None, None]).sum(0) / max(dur, 1e-6)
    live = act >= ACTIVE
    # freezes in live blocks: runs where the block stays within STILL of the run's first frame
    worst = []
    by, bx = np.nonzero(live)
    for y, x in zip(by, bx):
        y0, y1, x0, x1 = y * B, (y + 1) * B, x * B, (x + 1) * B
        s = 0; best = (0.0, 0, 0)
        for t in range(1, n):
            if np.abs(a[t, y0:y1, x0:x1] - a[s, y0:y1, x0:x1]).mean() > still:
                if ts[t - 1] - ts[s] > best[0]:
                    best = (ts[t - 1] - ts[s], s, t - 1)
                s = t
        if ts[n - 1] - ts[s] > best[0]:
            best = (ts[n - 1] - ts[s], s, n - 1)
        worst.append((best[0], int(x), int(y), best[1], best[2]))
    worst.sort(reverse=True)
    frozen = [w for w in worst if w[0] > freeze_s]
    # pops: a group of blocks stepping together in brightness, with quiet frames on both sides
    dm = np.diff(bm, axis=0)                                    # (n-1, by, bx): luma step into frame t+1
    pops = []
    for t in range(1, len(dm) - 1):
        for sgn in (1, -1):
            m = ((sgn * dm[t]) > POP) & (np.abs(dm[t - 1]) < 1.0) & (np.abs(dm[t + 1]) < 1.0)
            if m.sum() < 6:
                continue
            k, lab, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), 8)
            for i in range(1, k):
                if st[i, 4] >= 6:
                    sel = lab == i
                    pops.append({"frame": t + 1, "t": round(float(ts[t + 1] - ts[0]), 2), "blocks": int(st[i, 4]),
                                 "step": round(float(dm[t][sel].mean()), 2),
                                 "at_px": [int((st[i, 0] + st[i, 2] / 2) * B * 2), int((st[i, 1] + st[i, 3] / 2) * B * 2)]})
    return {"frames": n, "seconds": round(float(dur), 2), "max_gap_s": round(float(np.nanmax(gaps)), 3),
            "gaps_over_0.3s": int((gaps > 0.3).sum()), "live_blocks": int(live.sum()),
            "freezes_over_limit": len(frozen),
            "longest_freezes": [{"s": round(w[0], 2), "at_px": [w[1] * B * 2 + B, w[2] * B * 2 + B],
                                 "from_t": round(float(ts[w[3]] - ts[0]), 2)} for w in worst[:6]],
            "pops": pops[:20], "pop_count": len(pops)}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out"); ap.add_argument("--still", type=float, default=1.2); ap.add_argument("--freeze", type=float, default=0.3)
    a = ap.parse_args()
    rep = {}
    for d in sorted(Path(a.out).glob("stop*")):
        if d.is_dir():
            rep[d.name] = stop_report(d, a.still, a.freeze)
            r = rep[d.name]
            print(f"{d.name}: {r.get('frames')} frames / {r.get('seconds')} s, max gap {r.get('max_gap_s')} s, live blocks "
                  f"{r.get('live_blocks')}, freezes > {a.freeze} s: {r.get('freezes_over_limit')}, pops: {r.get('pop_count')}")
            for w in r.get("longest_freezes", [])[:3]:
                print(f"    longest still in a live block: {w['s']} s at {w['at_px']} from t={w['from_t']}")
            for p in r.get("pops", [])[:5]:
                print(f"    pop: frame {p['frame']} t={p['t']} s, {p['blocks']} blocks, step {p['step']} at {p['at_px']}")
    (Path(a.out) / "burst_report.json").write_text(json.dumps(rep, indent=1))


if __name__ == "__main__":
    main()
