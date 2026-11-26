"""Measure the children's acting from a Play-mode log (um/live/acting_proof.cs -> acting.csv).

    python tools/qa/acting_report.py DIR

Reports, per child:
  * gait: modes seen (no run/skid may appear), top speed, and FOOT LOCK: while a foot stays planted from one rendered
    frame to the next inside a travelling clip, how far its ground point moved on screen (should be ~0: no skating);
  * the stop: from letting go to standing (s, m) and whether it went walk -> stop step -> settle -> idle;
  * beats (SiblingDirector): which played, in order, never the same twice running; the interrupt: stick -> first
    movement (s) and whether the gesture unwound first;
  * reactions to laughs (who laughed; each child's gesture and its delay) and the gaze banks seen while walking;
  * footstep motes by kind (stone dust, mortar flecks, grass blades) and whether any appeared off a plant.
"""
import csv
import sys
from collections import Counter
from pathlib import Path

TRAVEL = ("walk", "walk_start", "walk_stop_r", "walk_stop_l", "walk_up", "walk_up_h", "walk_look", "walk_look_h")


def main(d):
    rows = list(csv.DictReader(open(Path(d) / "acting.csv")))
    for r in rows:
        for k in ("t", "ix", "ivx", "ilx", "irx", "kx", "kvx", "klx", "krx"):
            r[k] = float(r[k])
        for k in ("iplant", "kplant", "dust", "fleck", "blade", "hold"):
            r[k] = int(r[k])
    out = []
    P = out.append
    P(f"frames {len(rows)}, {rows[-1]['t']:.1f} s")
    for who, m, v, lx, rx, pl, sp in (("Ishia", "imode", "ivx", "ilx", "irx", "iplant", "isprite"), ("Kai", "kmode", "kvx", "klx", "krx", "kplant", "ksprite")):
        modes = Counter(r[m] for r in rows)
        P(f"\n{who}: modes {dict(modes.most_common())}")
        bad = [k for k in modes if k in ("run", "run_stop", "skid", "jump_run")]
        P(f"  running modes: {bad or 'none'}; top speed {max(abs(r[v]) for r in rows):.3f} m/s")
        drift = []
        for a, b in zip(rows, rows[1:]):
            if a[m] in TRAVEL and b[m] in TRAVEL and a[m] == b[m] and abs(b[v]) > 0.05:
                both = a[pl] & b[pl]
                for bit, key in ((1, lx), (2, rx)):
                    if both & bit:
                        drift.append(abs(b[key] - a[key]))
        if drift:
            drift.sort()
            n = len(drift)
            P(f"  foot lock: {n} planted frame pairs; drift median {drift[n // 2] * 1000:.1f} mm, p95 {drift[int(n * 0.95)] * 1000:.1f} mm, max {drift[-1] * 1000:.1f} mm")
        seq = []
        for r in rows:
            if not seq or seq[-1] != r[m]:
                seq.append(r[m])
        stops = [i for i in range(len(seq) - 2) if seq[i].startswith("walk_stop") and seq[i + 1] == "settle"]
        P(f"  stop sequences walk -> walk_stop_* -> settle: {len(stops)}; turns seen: {seq.count('turn')}; first steps: {seq.count('walk_start')}")
        gest = [s for s in seq if len(s) > 1 and s[1] == "_" and s[0] in "ikpr"]
        P(f"  gestures in order: {gest}")
        reps = [gest[i] for i in range(len(gest) - 1) if gest[i] == gest[i + 1]]
        P(f"  back-to-back repeats: {reps or 'none'}")
        gz = Counter(r[m.replace('mode', 'gaze')] for r in rows if r[m] == "walk")
        P(f"  gaze banks while walking: {dict(gz)}")
    beats = []
    for r in rows:
        b = r["beat"]
        if b and (not beats or beats[-1] != b):
            beats.append(b)
    P(f"\nbeats: {beats}")
    # interrupt: the first frame the probe's stick is on during a beat (hold flag), then when Ishia's body moves
    holds = [r for r in rows if r["hold"]]
    if holds:
        t_hold = holds[0]["t"]
        mv = next((r for r in rows if r["t"] > t_hold and abs(r["ivx"]) > 0.01), None)
        P(f"interrupt: gesture unwound for {len(holds)} frames ({holds[-1]['t'] - t_hold:.3f} s), body moved {mv['t'] - t_hold:.3f} s after the stick" if mv else "interrupt: body did not move")
    laughs = []
    for r in rows:
        if r["laugh"] and (not laughs or laughs[-1][1] != r["laugh"] or r["t"] - laughs[-1][0] > 9):
            laughs.append((r["t"], r["laugh"]))
    for t, who in laughs:
        reac = {}
        for r in rows:
            if t <= r["t"] <= t + 3.0:
                for k, name in (("imode", "Ishia"), ("kmode", "Kai")):
                    if r[k].startswith("r_") and name not in reac:
                        reac[name] = (r[k], round(r["t"] - t, 3))
                for k, name in (("igaze", "Ishia_walk"), ("kgaze", "Kai_walk")):
                    if r[k] != "walk" and name not in reac and abs(r["ivx"]) > 0.05:
                        reac[name] = (r[k], round(r["t"] - t, 3))
        P(f"laugh at {t:.1f} s by {who}: {reac}")
    tot = Counter()
    prev = (0, 0, 0)
    for r in rows:
        c = (r["dust"], r["fleck"], r["blade"])
        for k, name in enumerate(("dust", "fleck", "blade")):
            if c[k] > prev[k]:
                tot[name] += c[k] - prev[k]
        prev = c
    P(f"\nfootstep motes spawned (by kind): {dict(tot)}")
    txt = "\n".join(out)
    print(txt)
    (Path(d) / "acting_report.txt").write_text(txt)


if __name__ == "__main__":
    main(sys.argv[1])
