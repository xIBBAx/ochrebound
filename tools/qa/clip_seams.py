"""Loop-seam audit of every 1080p Flow clip the game uses (25 Nov 2026: Flow's 1080p export drops the last 2 of 192
frames). For each clip: frame count, the frame-to-frame step distribution (mean |dY| on 0..255 luma at 480x270), the
seam (last frame -> frame 0, what a clip that loops whole shows), and the same for its 720p original when kept.
A seam is CLEAN when it is no bigger than the clip's own 95th-percentile step (it reads as one more frame of motion).
    python tools/qa/clip_seams.py [--json OUT]
"""
import json, subprocess, sys
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
GLOBS = ["cinematic/actors/clip_*.mp4", "cinematic/opening/flip_*.mp4", "cinematic/porter_job/clip_*.mp4",
         "ArtDirection/giants/G*_*.mp4", "ArtDirection/titan/T_*.mp4"]
W, H = 480, 270


def frames(p):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(p), "-vf", f"scale={W}:{H}:flags=area,format=gray",
                          "-f", "rawvideo", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.uint8).reshape(-1, H, W).astype(np.float32)


def stats(f):
    steps = np.abs(np.diff(f, axis=0)).mean(axis=(1, 2))
    seam = float(np.abs(f[-1] - f[0]).mean())
    return {"frames": int(len(f)), "step_mean": round(float(steps.mean()), 3), "step_p95": round(float(np.percentile(steps, 95)), 3),
            "step_max": round(float(steps.max()), 3), "seam": round(seam, 3),
            "seam_over_p95": round(seam / max(float(np.percentile(steps, 95)), 1e-3), 2)}


rows = []
for g in GLOBS:
    for p in sorted(ROOT.glob(g)):
        f = frames(p)
        r = {"clip": p.relative_to(ROOT).as_posix(), **stats(f)}
        o = p.parent / "720p" / p.name
        if o.exists():
            fo = frames(o); so = stats(fo)
            r["orig_frames"] = so["frames"]; r["orig_seam"] = so["seam"]; r["orig_seam_over_p95"] = so["seam_over_p95"]
            n = min(len(f), len(fo))
            r["drift_vs_orig"] = round(float(np.abs(f[:n] - fo[:n]).mean(axis=(1, 2)).max()), 3)   # same frames, max mean |dY|
        r["clean"] = r["seam_over_p95"] <= 1.0
        rows.append(r)
        print(f"{'OK ' if r['clean'] else 'SEAM'} {r['clip']:52s} {r['frames']:4d}f step {r['step_mean']:.2f}/p95 {r['step_p95']:.2f} "
              f"seam {r['seam']:.2f} ({r['seam_over_p95']:.2f}x p95)"
              + (f"  720p {r['orig_frames']}f seam {r['orig_seam']:.2f} ({r['orig_seam_over_p95']:.2f}x), drift {r['drift_vs_orig']:.2f}" if "orig_frames" in r else ""), flush=True)
if "--json" in sys.argv:
    Path(sys.argv[sys.argv.index("--json") + 1]).write_text(json.dumps(rows, indent=1))
print(f"{sum(r['clean'] for r in rows)}/{len(rows)} clips loop clean as whole clips")
