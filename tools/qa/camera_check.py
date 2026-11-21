"""Camera acceptance from a capture's telemetry (tools/unity.sh capture camtest ...).

    python3 tools/qa/camera_check.py captures/camtest [--base 2.8] [--json out.json]

Checks (owner's bug report: "the camera zooms in or out whenever she jumps"):
  1. lens: |orthographicSize - base| <= 0.001 on every frame the gameplay camera is live (no authored shot);
  2. flat-ground jumps: the camera does not move vertically from takeoff to 0.5 s after landing (<= 0.01 m);
  3. framing: her whole body stays inside the frame at every jump apex (head below the top edge);
  4. turnarounds: horizontal camera motion settles without back-and-forth jitter (direction flips <= 1).
Exit code 1 if any check fails.
"""
import argparse
import csv
import json
import sys
from pathlib import Path

HEAD_M = 1.62          # tallest protagonist (Kai) incl. hair, for the framing check


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("capture")
    ap.add_argument("--base", type=float, default=2.8)
    ap.add_argument("--json", default="")
    a = ap.parse_args()
    rows = list(csv.DictReader(open(Path(a.capture) / "telemetry.csv")))
    rows = [r for r in rows if r.get("live") and r["live"] != "-"]
    f = lambda r, k: float(r[k])
    res = {"frames": len(rows), "checks": {}}

    gameplay = [r for r in rows if r["live"] == "CM_Gameplay_Wide"]
    dev = max((abs(f(r, "ortho") - a.base) for r in gameplay), default=0.0)
    res["checks"]["ortho_max_delta"] = {"value": round(dev, 6), "limit": 0.001, "pass": dev <= 0.001}

    # jumps: contiguous airborne runs; flat if takeoff and landing heights match
    jumps, i = [], 0
    while i < len(rows):
        if rows[i]["phase"] != "Grounded":
            j = i
            while j < len(rows) and rows[j]["phase"] != "Grounded":
                j += 1
            if 0 < i and j < len(rows):
                jumps.append((i - 1, j))
            i = j
        i += 1
    worst_dy, worst_head = 0.0, -9.0
    per = []
    for s, e in jumps:
        y0, y1 = f(rows[s], "y"), f(rows[e], "y")
        if abs(y0 - y1) > 0.02:
            continue
        win = rows[max(0, s - 2): min(len(rows), e + 30)]
        cy = [f(r, "camy") for r in win]
        dy = max(cy) - min(cy)
        apex = max(f(r, "y") for r in rows[s:e])
        top = max(f(r, "camy") + a.base for r in rows[s:e])
        head_margin = top - (apex + HEAD_M)
        per.append({"from": s, "to": e, "apex_m": round(apex, 3), "cam_dy_m": round(dy, 5), "head_margin_m": round(head_margin, 3)})
        worst_dy = max(worst_dy, dy)
        worst_head = head_margin if worst_head == -9.0 else min(worst_head, head_margin)
    res["jumps"] = per
    res["checks"]["flat_jump_cam_dy"] = {"value": round(worst_dy, 5), "limit": 0.01, "pass": bool(per) and worst_dy <= 0.01}
    res["checks"]["apex_head_in_frame"] = {"value": round(worst_head, 3), "limit": 0.0, "pass": bool(per) and worst_head >= 0.0}

    # turnarounds: where input reverses; count direction flips of camera x over the next 1.5 s
    flips_worst = 0
    for k in range(1, len(rows)):
        a0, a1 = float(rows[k - 1]["input"]), float(rows[k]["input"])
        if a0 * a1 < 0:
            win = rows[k: k + 90]
            d = [f(win[n + 1], "camx") - f(win[n], "camx") for n in range(len(win) - 1)]
            sig = [1 if v > 1e-4 else -1 if v < -1e-4 else 0 for v in d]
            sig = [v for v in sig if v]
            flips = sum(1 for n in range(1, len(sig)) if sig[n] != sig[n - 1])
            flips_worst = max(flips_worst, flips)
    res["checks"]["turnaround_cam_flips"] = {"value": flips_worst, "limit": 1, "pass": flips_worst <= 1}
    ok = all(c["pass"] for c in res["checks"].values())
    res["pass"] = ok
    for k, c in res["checks"].items():
        print(f"{'PASS' if c['pass'] else 'FAIL'}  {k:24s} {c['value']}  (limit {c['limit']})")
    for j in per:
        print("   jump", j)
    if a.json:
        Path(a.json).write_text(json.dumps(res, indent=1))
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
