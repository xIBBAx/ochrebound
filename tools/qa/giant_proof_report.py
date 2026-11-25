"""Report on a Play-mode giant proof log (D:/ochrebound-tools/um/live/giant_proof.cs -> proof/TAG.csv), 25 Nov 2026.
    python tools/qa/giant_proof_report.py CSV [CSV ...]
Per run: the states the giant went through and when (Help -> Notice -> Laugh -> Settle -> Help), the lag from the
notice to its eyes turning (look starts moving), how its look follows Ishia's live x while she walks back and forth
(correlation of the look with the target's side), the video mix ramps (no jump bigger than one frame's share of the
0.35 s fade), Kai's spacing (min), and the frame times."""
import csv, sys, json
import numpy as np

for path in sys.argv[1:]:
    rows = list(csv.DictReader(open(path)))
    if not rows: print(path, "empty"); continue
    f = lambda k: np.array([float(r[k]) for r in rows])
    t, rt, dt, ph = f("t"), f("rt"), f("dt"), f("phase")
    st = [r["state"] for r in rows]; loop = [r["loop"] for r in rows]
    look, mix, sep, ish, tgt, vis = f("look"), f("mix"), f("sep"), f("ishia"), f("targetx"), f("visible")
    seq = []
    for i, s in enumerate(st):
        if not seq or seq[-1][0] != s or seq[-1][2] != loop[i]: seq.append((s, round(rt[i], 2), loop[i]))
    i_notice = next((i for i, p in enumerate(ph) if p >= 2), None)
    eng = np.array([s in ("Notice", "Laugh") for s in st])
    lag = None
    if i_notice is not None:
        moving = np.nonzero((np.abs(look - look[i_notice]) > 0.002) & (np.arange(len(t)) > i_notice))[0]
        lag = round(float(rt[moving[0]] - rt[i_notice]), 2) if len(moving) else None
    m = eng & (tgt > -900)
    corr = None
    if m.sum() > 30 and np.std(look[m]) > 1e-4:
        side = ish[m] - np.median(ish[m])
        corr = round(float(np.corrcoef(-look[m], side)[0, 1]), 3)
    dm = np.abs(np.diff(mix)); fade_step = np.maximum(dt[1:] / 0.35, 1e-3)
    jumps = int((dm > fade_step * 1.5 + 0.02).sum())
    rep = {"run": path.split("/")[-1], "frames": len(rows), "seconds": round(float(rt[-1] - rt[0]), 1),
           "sequence": seq[:14], "look_lag_s": lag, "look_vs_ishia_side_corr": corr,
           "look_range": [round(float(look.min()), 4), round(float(look.max()), 4)],
           "mix_jumps_over_fade": jumps, "mix_max": round(float(mix.max()), 3),
           "kai_sep_min_m": round(float(sep[sep > 0].min()), 3) if (sep > 0).any() else None,
           "titan_visible_max": round(float(vis.max()), 3),
           "dread_frames": int(f("dread").sum()),
           "dt_ms": {"p50": round(float(np.median(dt)) * 1000, 1), "p99": round(float(np.percentile(dt, 99)) * 1000, 1), "max": round(float(dt.max()) * 1000, 1)},
           "stills": int(f("shots").max())}
    print(json.dumps(rep, indent=1))
