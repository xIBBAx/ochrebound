"""Measure a real walk (or gesture) from a BVH capture: the numbers that set the kids' stroll and idles.

    python tools/anim/mocap/bvh_study.py FILE.bvh [FILE2.bvh ...] [--json OUT.json]

Forward kinematics in numpy (BVH Euler channels in their declared order, offsets in the file's units), then per clip:
speed, cadence and stride from the foot contacts (foot low and slow), stride per leg length and the Froude number
(v^2 / g L), and the upper body the drawings must carry: upper-arm swing in the walking plane (mean and range,
degrees from hanging straight down, + = forward), elbow bend (mean and range), shoulder-line yaw against the
pelvis (counter-twist), pelvis bob, head pitch, and how far the arm swing lags the opposite leg (fraction of a
cycle). Study only: nothing here ships; the measured numbers go into tools/anim/*_moves.py.
Data: Bandai Namco Research Motion Dataset (github.com/BandaiNamcoResearchInc/Bandai-Namco-Research-Motiondataset).
"""
import json, math, sys
import numpy as np


def parse(path):
    toks = open(path).read().split()
    i = 0; joints = []; stack = []; chans = []
    while toks[i] != "MOTION":
        t = toks[i]
        if t in ("ROOT", "JOINT"):
            joints.append({"name": toks[i + 1], "parent": stack[-1] if stack else -1, "offset": None, "ch": []}); i += 2
        elif t == "End":
            joints.append({"name": stack and joints[stack[-1]]["name"] + "_end", "parent": stack[-1], "offset": None, "ch": [], "end": True}); i += 2
        elif t == "{":
            stack.append(len(joints) - 1); i += 1
        elif t == "}":
            stack.pop(); i += 1
        elif t == "OFFSET":
            joints[stack[-1]]["offset"] = np.array([float(x) for x in toks[i + 1:i + 4]]); i += 4
        elif t == "CHANNELS":
            n = int(toks[i + 1]); joints[stack[-1]]["ch"] = toks[i + 2:i + 2 + n]; i += 2 + n
        else:
            i += 1
    i += 1
    nf = int(toks[i + 1]); dt = float(toks[i + 4]); i += 5
    ncol = sum(len(j["ch"]) for j in joints)
    data = np.array([float(x) for x in toks[i:i + nf * ncol]]).reshape(nf, ncol)
    return joints, data, dt


def rot(axis, deg):
    a = np.radians(deg); c, s = np.cos(a), np.sin(a); n = len(a)
    R = np.zeros((n, 3, 3)); R[:, 0, 0] = R[:, 1, 1] = R[:, 2, 2] = 1
    k = "XYZ".index(axis); u, v = [x for x in range(3) if x != k]
    R[:, u, u] = c; R[:, v, v] = c; R[:, u, v] = -s; R[:, v, u] = s
    if axis == "Y":                                   # Ry = [[c, 0, s], [0, 1, 0], [-s, 0, c]]
        R[:, 0, 2] = s; R[:, 2, 0] = -s
    return R


def fk(joints, data):
    nf = data.shape[0]; col = 0
    G = {}; P = {}
    for ji, j in enumerate(joints):
        R = np.tile(np.eye(3), (nf, 1, 1)); T = np.tile(j["offset"], (nf, 1))
        for c in j["ch"]:
            v = data[:, col]; col += 1
            if c.endswith("position"):
                T = T.copy(); T[:, "XYZ".index(c[0])] = v + (0 if j["parent"] >= 0 else 0)
            else:
                R = R @ rot(c[0], v)
        if j["parent"] < 0:
            G[ji] = R; P[ji] = T
        else:
            G[ji] = G[j["parent"]] @ R
            P[ji] = P[j["parent"]] + np.einsum("nij,nj->ni", G[j["parent"]], T)
    return {joints[k]["name"]: P[k] for k in P}


def study(path):
    joints, data, dt = parse(path)
    p = fk(joints, data)
    up = np.array([0, 1, 0.0])                                   # BVH: Y up
    hips = p["Hips"]; fps = 1 / dt
    leg = np.linalg.norm(p["UpperLeg_L"][0] - p["LowerLeg_L"][0]) + np.linalg.norm(p["LowerLeg_L"][0] - p["Foot_L"][0])
    hip_h = hips[:, 1] - np.minimum(p["Foot_L"][:, 1], p["Foot_R"][:, 1])
    vel = np.gradient(hips[:, [0, 2]], dt, axis=0); speed = np.linalg.norm(vel, axis=1)
    moving = speed > 0.25 * np.median(speed) if np.median(speed) > 5 else np.ones_like(speed, bool)
    fwd = vel / np.maximum(speed[:, None], 1e-6)
    fwd3 = np.stack([fwd[:, 0], np.zeros(len(fwd)), fwd[:, 1]], 1)
    side3 = np.cross(up, fwd3)
    out = {"file": path.split("/")[-1], "frames": len(data), "fps": round(fps, 1), "leg_cm": round(float(leg), 1)}
    # contacts: foot height low and foot speed low
    cont = {}
    for s in "LR":
        f = p[f"Foot_{s}"]; fv = np.linalg.norm(np.gradient(f[:, [0, 2]], dt, axis=0), axis=1)
        low = f[:, 1] < f[:, 1].min() + 0.25 * (np.percentile(f[:, 1], 95) - f[:, 1].min())
        c = low & (fv < 0.35 * np.median(speed[moving]))
        cont[s] = np.nonzero(np.diff(c.astype(int)) == 1)[0]
    strikes = np.sort(np.concatenate([cont["L"], cont["R"]]))
    mv = moving & (np.arange(len(speed)) > 15) & (np.arange(len(speed)) < len(speed) - 15)
    v = float(np.median(speed[mv])) if mv.any() else 0.0
    out["speed_cm_s"] = round(v, 1)
    if len(strikes) > 3:
        step_t = float(np.median(np.diff(strikes))) * dt
        out["cadence_steps_min"] = round(60 / step_t, 1); out["step_cm"] = round(v * step_t, 1)
        out["step_per_leg"] = round(v * step_t / leg, 3)
        out["froude"] = round((v / 100) ** 2 / (9.81 * leg / 100), 3)
        out["cycle_s"] = round(2 * step_t, 3)
    sel = mv if mv.any() else np.ones(len(speed), bool)
    for s in "LR":
        sh, el, wr = p[f"UpperArm_{s}"], p[f"LowerArm_{s}"], p[f"Hand_{s}"]
        ua = el - sh; fa = wr - el
        # swing: angle of the upper arm from straight down, in the forward-up plane (+ forward)
        ang = np.degrees(np.arctan2((ua * fwd3).sum(1), -(ua * up).sum(1)))
        lower = np.degrees(np.arctan2(np.abs((ua * side3).sum(1)), -(ua * up).sum(1)))
        bend = np.degrees(np.arccos(np.clip((ua * fa).sum(1) / (np.linalg.norm(ua, axis=1) * np.linalg.norm(fa, axis=1)), -1, 1)))
        wrist_below_hip = (hips[:, 1] - wr[:, 1])
        out[f"arm_{s}"] = {"swing_mean": round(float(ang[sel].mean()), 1), "swing_p5_p95": [round(float(np.percentile(ang[sel], 5)), 1), round(float(np.percentile(ang[sel], 95)), 1)],
                           "abduct_mean": round(float(lower[sel].mean()), 1),
                           "elbow_bend_mean": round(float(bend[sel].mean()), 1), "elbow_p5_p95": [round(float(np.percentile(bend[sel], 5)), 1), round(float(np.percentile(bend[sel], 95)), 1)],
                           "wrist_vs_hip_cm_mean": round(float(-wrist_below_hip[sel].mean()), 1)}
        out[f"_swing_{s}"] = ang
    # counter-twist: shoulder line vs pelvis line yaw
    def yaw(a, b):
        d = p[b] - p[a]; return np.degrees(np.arctan2(d[:, 2], d[:, 0]))
    sy = yaw("UpperArm_R", "UpperArm_L"); py = yaw("UpperLeg_R", "UpperLeg_L")
    tw = (sy - py + 180) % 360 - 180
    out["counter_twist_deg_p5_p95"] = [round(float(np.percentile(tw[sel] - np.median(tw[sel]), 5)), 1), round(float(np.percentile(tw[sel] - np.median(tw[sel]), 95)), 1)]
    pt = (py - np.median(py[sel]) + 180) % 360 - 180
    out["pelvis_yaw_p5_p95"] = [round(float(np.percentile(pt[sel], 5)), 1), round(float(np.percentile(pt[sel], 95)), 1)]
    out["pelvis_bob_cm"] = round(float(np.percentile(hips[sel, 1], 95) - np.percentile(hips[sel, 1], 5)), 2)
    hn = p["Head"] - p["Neck"]
    out["head_pitch_mean"] = round(float(np.degrees(np.arctan2((hn * fwd3).sum(1), (hn * up).sum(1)))[sel].mean()), 1)
    tr = p["Neck"] - hips
    out["trunk_lean_mean"] = round(float(np.degrees(np.arctan2((tr * fwd3).sum(1), (tr * up).sum(1)))[sel].mean()), 1)
    # arm lag: cross-correlate the left arm's swing with the right thigh's swing
    th = p["LowerLeg_R"] - p["UpperLeg_R"]; tha = np.degrees(np.arctan2((th * fwd3).sum(1), -(th * up).sum(1)))
    a = out["_swing_L"][sel] - out["_swing_L"][sel].mean(); b = tha[sel] - tha[sel].mean()
    if "cycle_s" in out and len(a) > 40:
        cyc = int(round(out["cycle_s"] * fps)); best = max(range(-cyc // 2, cyc // 2), key=lambda k: float((np.roll(a, k) * b).sum()))
        out["arm_lags_opposite_thigh_cycles"] = round(-best / cyc, 3)
    for s in "LR": out.pop(f"_swing_{s}")
    return out


if __name__ == "__main__":
    a = sys.argv[1:]; js = None
    if "--json" in a: js = a[a.index("--json") + 1]; a = a[:a.index("--json")]
    res = [study(f) for f in a]
    for r in res: print(json.dumps(r))
    if js: json.dump(res, open(js, "w"), indent=1)
