"""Numerical motion QA gate for Ishia and Kai: hard measurements instead of judging motion by eye.

    ~/.venvs/ochrebound/bin/python tools/qa/motion_gate.py [--chars ishia,kai] [--capture captures/camtest ...]
        [--out captures/qa/motion_report]

Inputs: art/build/<id>/qa/curves.json (tools/qa/dump_curves.py: every joint of every drawing through the
production pose path), the painted frames (silhouettes), and optionally capture telemetry from the real Windows
build (foot drift as the game actually draws it).

Method adapted from squall01337/mixamo-llm-mocap (MIT): pipeline/qa_clip.py (support-foot skate, hip pops,
grounded "airborne" frames) and compare_reference.py (proportion-robust quantities: hand height against the
head, limb inside the torso), with reference ranges from running biomechanics normalised by leg / arm length
(see THRESHOLDS). A direct comparison against Quaternius' CC0 Universal Animation Library slots in via
--reference once its files are in art/incoming/reference/ (the site's download is a browser-only flow).
Numbers can pass while motion is wrong: the montage and the live playtest are still the last word.
"""
import argparse
import csv
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
PX_PER_M = 1080 / (2 * 2.8)   # gameplay camera: ortho 2.8 at 1080p (CameraRigBuilder.BaseOrtho)
CROUCH_BOX_M = 0.86           # MovementTuning.CrouchHeight
LOW_BEAM_CLEAR_M = 1.12       # the Gate room's low beam underside above the bank (GateRoomBuilder): the drawn crouch passes under

# Reference ranges. Leg length L = hip to ankle, arm length A = shoulder to wrist.
THRESHOLDS = {
    # owner's acceptance: <= 1 px of foot drift per stance frame at real travel speed
    "skate_px": 1.0,
    # vertical oscillation of the pelvis over a run cycle: human running ~5-10 cm for a ~0.9 m leg
    # (Cavagna et al.; Farley & Ferris) -> 0.05-0.11 L. Above 0.10 L reads as bounding / hopping.
    "run_bounce_L": (0.03, 0.10),
    # duty factor per foot (fraction of the cycle on the ground): jogging/running ~0.25-0.40; at top speed
    # sprinters touch down ~0.09-0.10 s per ~0.45 s stride, ~0.20 (Weyand et al. 2000). The v1 hop was 0.17.
    "run_duty": (0.18, 0.45),
    "walk_duty": (0.55, 0.75),
    # fore-aft hand excursion in the screen plane: running arm swing ~0.7-1.0 arm length
    "run_arm_span_A": 0.70,
    # forward hand at its highest: above the shoulder line minus half an arm, not above the crown
    # (compare_reference: "hands at face level instead of chest")
    # trunk lean from vertical (pelvis to neck) while running: forward, whole-body (10-28 deg)
    "run_lean_deg": (10.0, 28.0),
    # hip pop: no drawing-to-drawing pelvis jump larger than 3x the median step (+1 cm)
    "hip_pop_factor": 3.0,
    # jump push-off drawing: the lowest foot point still on the ground line (toes leaving it)
    "push_toe_m": 0.04,
}


def lin(p):
    return np.array(p, dtype=float)


def clip_checks(name, clip, dims, findings):
    rows = clip["drawings"]
    n = len(rows)
    L, A = dims["leg_m"], dims["arm_m"]
    out = {}
    hips = np.array([r["w"]["hips"][2] for r in rows])
    if clip["index"] == "distance" and clip["stride_m"] > 0:
        step = clip["stride_m"] / n
        worst = 0.0
        for i in range(n):
            j = (i + 1) % n
            a, b = rows[i]["planted"], rows[j]["planted"]
            for foot in ("L", "R"):
                la = [p for p in a if p.startswith(foot)]
                lb = [p for p in b if p.startswith(foot)]
                if not la or not lb:
                    continue
                pt = "ball" if ("_ball" in la[0] or "_ball" in lb[0]) else "heel"
                xa = rows[i]["s"][f"{pt}_{foot}"][0]
                xb = rows[j]["s"][f"{pt}_{foot}"][0]
                worst = max(worst, abs((xb - xa) + step) * PX_PER_M)
        out["skate_px"] = round(worst, 3)
        duty = {f: sum(1 for r in rows if any(p.startswith(f) for p in r["planted"])) / n for f in ("L", "R")}
        out["duty"] = round(min(duty.values()), 3)
        out["bounce_L"] = round(float(np.ptp(hips)) / L, 4)
        hx = [np.ptp([r["s"][f"hand_{s}"][0] for r in rows]) for s in ("L", "R")]
        out["arm_span_A"] = round(float(max(hx)) / A, 3)
        lean = []
        for r in rows:
            h, nk = lin(r["w"]["hips"]), lin(r["w"]["neck"])
            d = nk - h
            horiz = math.hypot(d[0], d[1])
            lean.append(math.degrees(math.atan2(horiz, d[2])))
        out["lean_deg"] = round(float(np.mean(lean)), 1)
        top = []
        for r in rows:
            for s in ("L", "R"):
                top.append(r["w"][f"hand_{s}"][2] - r["w"][f"shoulder_{s}"][2])
        out["hand_peak_vs_shoulder_A"] = round(max(top) / A, 3)
    steps = np.abs(np.diff(np.array([r["w"]["hips"] for r in rows]), axis=0)).max(axis=1)
    if len(steps) > 2:
        med = float(np.median(steps))
        out["hip_pop_ratio"] = round(float(steps.max()) / (med + 0.01), 2)
    # limb inside the torso: elbows/hands within the torso radius of the pelvis->neck axis (3D)
    clear = 9.0
    for r in rows:
        h, nk = lin(r["w"]["hips"]), lin(r["w"]["neck"])
        rad = 0.42 * np.linalg.norm(lin(r["w"]["shoulder_L"]) - lin(r["w"]["shoulder_R"])) / 2
        for k in ("hand_L", "hand_R", "elbow_L", "elbow_R"):
            p = lin(r["w"][k])
            u = np.clip(np.dot(p - h, nk - h) / np.dot(nk - h, nk - h), 0, 1)
            clear = min(clear, float(np.linalg.norm(p - (h + u * (nk - h))) - rad))
    out["limb_torso_clearance_m"] = round(clear, 3)
    if name.startswith("wall_"):
        # palms on the wall plane (0.21 m in front of the pivot on screen), never through it; feet planted still
        palms, tips = [], []
        for r in rows[(2 if name == "wall_bump" else 0):(-3 if name == "wall_release" else None)]:
            for sd in ("L", "R"):
                h0, h1 = r["s"][f"hand_{sd}"], r["s"][f"handtip_{sd}"]
                palms.append((h0[0] + h1[0]) / 2); tips.append(max(h1[0], h0[0]))   # wrist or fingertip, whichever is further
        if palms:
            out["palm_x_range_m"] = [round(min(palms), 3), round(max(palms), 3)]
            out["fingertip_max_x_m"] = round(max(tips), 3)
        drift = 0.0
        for a_, b_ in zip(rows, rows[1:]):
            for k in ("ball_L", "heel_L", "ball_R"):
                drift = max(drift, abs(b_["s"][k][0] - a_["s"][k][0]) * PX_PER_M)
        out["planted_feet_drift_px"] = round(drift, 3)
    if clip["index"] == "air":
        r0 = rows[0]
        low = min(r0["w"][k][2] for k in ("ball_L", "ball_R", "ankle_L", "ankle_R") if k in r0["w"])
        out["push_lowest_foot_m"] = round(low, 3)
        hz = list(hips)
        rise, fall = hz[: n // 2 + 1], hz[n // 2:]
        out["arc_reversals"] = int(sum(1 for i in range(1, len(rise) - 1) if (rise[i] - rise[i - 1]) * (rise[i + 1] - rise[i]) < -1e-6))
    return out


def silhouette_top_m(cid, clip):
    d = ROOT / "art/build" / cid / "frames" / clip
    m = json.loads((d / "meta.json").read_text())
    tops = []
    for dr in m["drawings"]:
        a = np.array(Image.open(d / dr["file"]))[..., 3]
        ys = np.nonzero(a.max(axis=1) > 16)[0]
        if len(ys):
            tops.append((m["ground_px"] - ys.min()) / m["px_per_m"])
    return max(tops) if tops else None


def judge(name, m, f):
    T = THRESHOLDS
    def chk(key, ok, val, lim):
        f.append({"clip": name, "check": key, "value": val, "limit": lim, "pass": bool(ok)})
    if "skate_px" in m:
        chk("foot_skate_px", m["skate_px"] <= T["skate_px"], m["skate_px"], f"<= {T['skate_px']}")
    if name == "run":
        lo, hi = T["run_bounce_L"]; chk("pelvis_bounce_L", lo <= m["bounce_L"] <= hi, m["bounce_L"], f"{lo}-{hi}")
        lo, hi = T["run_duty"]; chk("duty_factor", lo <= m["duty"] <= hi, m["duty"], f"{lo}-{hi}")
        chk("arm_swing_span_A", m["arm_span_A"] >= T["run_arm_span_A"], m["arm_span_A"], f">= {T['run_arm_span_A']}")
        lo, hi = T["run_lean_deg"]; chk("trunk_lean_deg", lo <= m["lean_deg"] <= hi, m["lean_deg"], f"{lo}-{hi}")
        chk("forward_hand_height", -0.5 <= m["hand_peak_vs_shoulder_A"] <= 0.9, m["hand_peak_vs_shoulder_A"], "-0.5..0.9 A")
    if name == "walk":
        lo, hi = T["walk_duty"]; chk("duty_factor", lo <= m["duty"] <= hi, m["duty"], f"{lo}-{hi}")
    if "hip_pop_ratio" in m:
        chk("hip_pop", m["hip_pop_ratio"] <= T["hip_pop_factor"] or name in ("run_stop", "land", "crouch"), m["hip_pop_ratio"], f"<= {T['hip_pop_factor']}")
    if "fingertip_max_x_m" in m:
        chk("wall_no_pass_through", m["fingertip_max_x_m"] <= 0.222, m["fingertip_max_x_m"], "fingertips <= 0.222 m (wall at 0.21)")
        chk("wall_palms_touch", m["palm_x_range_m"][1] >= 0.18, m["palm_x_range_m"], "a palm reaches >= 0.18 m")
    if "planted_feet_drift_px" in m and name.startswith("wall_") and name != "wall_release":
        chk("wall_feet_planted", m["planted_feet_drift_px"] <= 1.0, m["planted_feet_drift_px"], "<= 1 px between drawings")
    if "push_lowest_foot_m" in m:
        chk("push_off_toe_on_ground", m["push_lowest_foot_m"] <= T["push_toe_m"], m["push_lowest_foot_m"], f"<= {T['push_toe_m']} m")
        chk("arc_no_flicker", m["arc_reversals"] == 0, m["arc_reversals"], "0 reversals on the way up")
    chk("limb_in_torso", m["limb_torso_clearance_m"] >= -0.01, m["limb_torso_clearance_m"], ">= -0.01 m")


def runtime_drift(capture, cid):
    """Foot drift as the build draws it: contact x = sprite x + facing * contact offset, frame to frame."""
    atlas = json.loads((ROOT / f"unity/Ochrebound/Assets/Ochrebound/Art/Characters/{cid.capitalize()}/{cid}_atlas.json").read_text())
    dr = {d["name"]: d for c in atlas["clips"] for d in c["drawings"]}
    rows = list(csv.DictReader(open(Path(capture) / "telemetry.csv")))
    per_mode = {}
    for a, b in zip(rows, rows[1:]):
        if a["phase"] != "Grounded" or b["phase"] != "Grounded" or a["mode"] != b["mode"]:
            continue
        if a["mode"] not in ("run", "walk", "crouch_walk"):
            continue
        da, db = dr.get(a["drawing"]), dr.get(b["drawing"])
        if not da or not db:
            continue
        for bit, (hi, bi) in ((1, (0, 1)), (2, (2, 3))):
            if not (da["planted"] & bit and db["planted"] & bit):
                continue
            fa, fb = float(a["facing"]), float(b["facing"])
            best = min(abs((float(b["visx"]) + fb * db["feet"][k]) - (float(a["visx"]) + fa * da["feet"][k])) for k in (hi, bi))
            per_mode.setdefault(a["mode"], []).append(best * PX_PER_M)
    return {k: {"frames": len(v), "max_px": round(max(v), 3), "p95_px": round(float(np.percentile(v, 95)), 3)} for k, v in per_mode.items()}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--chars", default="ishia,kai")
    ap.add_argument("--capture", action="append", default=[], help="CHAR=captures/dir (telemetry from the build)")
    ap.add_argument("--out", default=str(ROOT / "captures/qa/motion_report"))
    a = ap.parse_args()
    report = {"px_per_m": round(PX_PER_M, 2), "thresholds": {k: v for k, v in THRESHOLDS.items()}, "characters": {}}
    allf = []
    for cid in a.chars.split(","):
        cur = json.loads((ROOT / "art/build" / cid / "qa/curves.json").read_text())
        res, f = {}, []
        for name, clip in cur["clips"].items():
            m = clip_checks(name, clip, cur["dims"], f)
            res[name] = m
            judge(name, m, f)
        for clip in ("crouch_idle", "crouch_walk"):
            top = silhouette_top_m(cid, clip)
            res.setdefault(clip, {})["silhouette_top_m"] = round(top, 3)
            f.append({"clip": clip, "check": "crouch_clearance", "value": round(top, 3), "limit": f"<= {LOW_BEAM_CLEAR_M} m (low beam)",
                      "pass": top <= LOW_BEAM_CLEAR_M})
        res["run"]["silhouette_top_m"] = round(silhouette_top_m(cid, "run"), 3)
        for cap in a.capture:
            c, d = cap.split("=", 1)
            if c == cid:
                rt = runtime_drift(d, cid)
                res.setdefault("runtime", {})[d] = rt
                for mode, v in rt.items():
                    f.append({"clip": f"build:{mode}", "check": "runtime_foot_skate_px_max", "value": v["max_px"],
                              "limit": f"<= {THRESHOLDS['skate_px']}", "pass": v["max_px"] <= THRESHOLDS["skate_px"]})
        report["characters"][cid] = {"dims": cur["dims"], "metrics": res, "findings": f}
        allf += [dict(x, character=cid) for x in f]
    out = Path(a.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.with_suffix(".json").write_text(json.dumps(report, indent=1, default=lambda o: o.item() if hasattr(o, "item") else str(o)))
    lines = ["| character | clip | check | value | limit | result |", "|---|---|---|---|---|---|"]
    for x in allf:
        lines.append(f"| {x['character']} | {x['clip']} | {x['check']} | {x['value']} | {x['limit']} | {'PASS' if x['pass'] else '**FAIL**'} |")
    out.with_suffix(".md").write_text("\n".join(lines) + "\n")
    fails = [x for x in allf if not x["pass"]]
    print(f"{len(allf) - len(fails)}/{len(allf)} checks pass")
    for x in fails:
        print("FAIL", x["character"], x["clip"], x["check"], x["value"], x["limit"])
    for cid, r in report["characters"].items():
        m = r["metrics"]
        print(cid, "run:", {k: v for k, v in m["run"].items()}, "| walk duty", m["walk"].get("duty"), "skate", m["walk"].get("skate_px"))


if __name__ == "__main__":
    main()
