"""Strict 1080p for every Flow clip the game uses (owner, 24 Nov 2026: "every video generated/exported via Google Flow
MUST be 1080p; never stretch low-res/720p clips onto high-res painted art").

    flow1080.py match            # staged downloads (ArtDirection/flow1080/*.mp4) -> which 720p original each one is
    flow1080.py adopt            # put every confident match in place; the 720p original moves to <dir>/720p/

Flow's 1080p export is its own upscale of the same generation, so frame for frame it matches the 720p original: each
staged clip is matched by its frames at 1, 3 and 5 s (64x36 grey, mean absolute difference) against every original.
"""
from __future__ import annotations

import json
import shutil
import subprocess
import sys
from pathlib import Path

import cv2
import numpy as np

ROOT = Path("/mnt/d/ochrebound")
STAGE = ROOT / "ArtDirection/flow1080"
ORIGS = sorted([*ROOT.glob("cinematic/actors/clip_*.mp4"), *ROOT.glob("ArtDirection/giants/G[12]_*.mp4"),
                *ROOT.glob("ArtDirection/titan/T_*.mp4"), *ROOT.glob("cinematic/opening/flip_*.mp4"),
                *ROOT.glob("cinematic/porter_job/clip_*.mp4")])


def probe(p):
    o = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height,nb_frames",
                        "-of", "csv=p=0", str(p)], capture_output=True, text=True).stdout.strip().split(",")
    return int(o[0]), int(o[1]), int(o[2])


def sig(p, times=(1.0, 3.0, 5.0)):
    cap = cv2.VideoCapture(str(p)); out = []
    for t in times:
        cap.set(cv2.CAP_PROP_POS_MSEC, t * 1000)
        ok, f = cap.read()
        if not ok:
            out.append(np.zeros((36, 64), np.float32)); continue
        out.append(cv2.resize(cv2.cvtColor(f, cv2.COLOR_BGR2GRAY), (64, 36), interpolation=cv2.INTER_AREA).astype(np.float32))
    cap.release()
    return np.stack(out)


def match():
    orig = [(p, sig(p)) for p in ORIGS if probe(p)[0] < 1920]
    res = {}
    for s in sorted(STAGE.glob("*.mp4")):
        w, h, n = probe(s)
        ss = sig(s)
        d = sorted((float(np.abs(ss - so).mean()), str(p.relative_to(ROOT))) for p, so in orig)
        best, second = d[0], d[1] if len(d) > 1 else (999, "")
        ok = w == 1920 and h == 1080 and best[0] < 6.0 and second[0] > best[0] * 2
        res[s.name] = {"size": [w, h], "frames": n, "match": best[1], "d": round(best[0], 2), "next": second[1],
                       "d_next": round(second[0], 2), "ok": ok}
        print(f"{s.name}: {w}x{h} {n}f -> {best[1]} (d {best[0]:.2f}; next {second[1]} {second[0]:.2f}) {'OK' if ok else 'CHECK'}")
    (STAGE / "match.json").write_text(json.dumps(res, indent=1))
    return res


def adopt():
    res = json.loads((STAGE / "match.json").read_text())
    taken = [r["match"] for r in res.values()]
    for name, r in res.items():
        # a close match that no other staged clip claims is the same generation (the two Titan laughs look alike)
        if not r["ok"] and r["size"] == [1920, 1080] and r["d"] < 3.0 and taken.count(r["match"]) == 1:
            r["ok"] = True
        if not r["ok"]:
            print("skip", name); continue
        dst = ROOT / r["match"]
        keep = dst.parent / "720p" / dst.name
        keep.parent.mkdir(exist_ok=True)
        if not keep.exists():
            shutil.move(dst, keep)
        shutil.copy(STAGE / name, dst)
        (STAGE / "adopted").mkdir(exist_ok=True)
        shutil.move(STAGE / name, STAGE / "adopted" / f"{name[:-4]}__{dst.name}")
        print(f"{name} -> {r['match']} (720p kept in {keep.relative_to(ROOT)})")


if __name__ == "__main__":
    {"match": match, "adopt": adopt}[sys.argv[1]]()
