"""The loader's acrobat (3 Dec 2026, owner: "Ishia should do butter smooth acrobatics, every action unique, at least 7,
like Vector's stances").

Real parkour motion capture (Mixamo, the owner's account: ArtDirection/acrobat/sources/*.json, joints dumped from the FBX by
D:/ochrebound-tools/acro/fbx_joints.py) seen side-on, retimed into one seamless run: a sprint, and seven tricks that each
answer something on the walkway (a parapet, a baker's table, a long bench, a trough, an iron bar, a pot cart, rubble).

Output (tools/web/menu/acrobat.json): a 2D rig (bone lengths, shapes), and per-frame tracks at 30 Hz for every bone
(its joint's place in its parent's frame and its angle there), the scarf and the ponytail (simulated here, so they whip
and settle with her real motion), the camera's travel (the stones and obstacles slide under her at her own speed, so no
foot ever skates), the obstacles' places, and the dust at her real landings. The page turns each track into a compositor
animation (Web Animations, transform only): she moves at the display's own refresh rate and never freezes while the
engine downloads or compiles.

    python tools/art/acrobat.py [--sheet OUT.png]
"""
import argparse
import json
import math
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parents[2]
SRC = HERE / "ArtDirection/acrobat/sources"
OUT = HERE / "tools/web/menu/acrobat.json"
FPS = 30
PPM = 31.0            # CSS px per metre: her standing height ~53 px (the old runner's cell was 56)

# the choreography: (clip, obstacle kind); a run joins each to the next
SPRINT = "running"     # the pack's run (4.75 m/s, loops at 21 frames): the slide, flip and swing clips start from this very cycle
TRICKS = [("vault_one_hand", "parapet"), ("running_slide", "table"), ("vault_two_hands", "block"),
          ("running_forward_flip", "trough"), ("run_and_swing", "bar"), ("jump_over_dive_roll", "cart"),
          ("front_twist_flip", "rubble")]
MIN_RUN = 13          # frames of sprint at least between two tricks (the next obstacle has time to come into view)
PARTS = HERE / "ArtDirection/acrobat/parts.json"
# her cloth (lengths from the approved ready-crouch drawing; the rig drawing streams them longer): host bone, length (m), links,
# air drag, bend stiffness, flutter strength and rate, and whether the ribbon turns (shows its edge, then its face)
CHAIN_SPECS = {
    # drag: a light ribbon in a 4.7 m/s airflow settles in ~0.05 s (drag ~20/s), so it streams nearly level and droops only
    # when she slows; the ponytail is heavier (it hangs more); flutter: the travelling push that makes cloth wave
    "scarf": {"on": "chest", "len": 1.1, "links": 9, "drag": 22.0, "stiff": 0.04, "flutter": 3.0, "hz": 3.6, "twist": True},
    # the ponytail (3 Dec 2026 review): her drawing's length (0.8 of the scarf tail, as in the approved crouch; it was 0.62 m and
    # read as a stub), held by its tie (tie: how firmly) in the direction she is drawn with it, lowered by droop degrees for the
    # hair's own weight (the drawing streams it in a wind), supple toward its end (stiff -> stiff_tip): it turns with her head,
    # lags and curls through the flips, and stands up over an upright head on 13 frames of 491 (the 0.62 m rope: 28), with one
    # link turn over 90 degrees between keys (was 4)
    "pony": {"on": "head", "len": 0.84, "links": 10, "drag": 8.0, "stiff": 0.06, "stiff_tip": 0.003, "flutter": 0.8, "hz": 2.4,
             "tie": 0.35, "droop": 30.0},
    "sashA": {"on": "pelvis", "len": 0.42, "links": 4, "drag": 14.0, "stiff": 0.08, "flutter": 2.0, "hz": 4.2, "twist": True},
    "sashB": {"on": "pelvis", "len": 0.36, "links": 4, "drag": 14.0, "stiff": 0.08, "flutter": 2.0, "hz": 4.6, "twist": True},
}
BLEND_MIN, BLEND_MAX = 5, 14   # frames of crossfade at a join: longer where the two poses differ more (2 deg a frame)

# the 2D rig: (bone, parent, joint it starts at, joint it points to); joints are Mixamo names
BONES = [("pelvis", None, "Hips", "Spine1"), ("chest", "pelvis", "Spine1", "Neck"), ("head", "chest", "Neck", "HeadTop_End"),
         ("thighF", "pelvis", "RightUpLeg", "RightLeg"), ("shinF", "thighF", "RightLeg", "RightFoot"), ("footF", "shinF", "RightFoot", "RightToe_End"),
         ("armF", "chest", "RightArm", "RightForeArm"), ("foreF", "armF", "RightForeArm", "RightHand"), ("handF", "foreF", "RightHand", "RightHandMiddle4"),
         ("thighN", "pelvis", "LeftUpLeg", "LeftLeg"), ("shinN", "thighN", "LeftLeg", "LeftFoot"), ("footN", "shinN", "LeftFoot", "LeftToe_End"),
         ("armN", "chest", "LeftArm", "LeftForeArm"), ("foreN", "armN", "LeftForeArm", "LeftHand"), ("handN", "foreN", "LeftHand", "LeftHandMiddle4")]
# (the camera sits on her left: Mixamo's Left* limbs are the near ones, N; Right* the far ones, F)
MATCH = ["pelvis", "chest", "thighF", "shinF", "thighN", "shinN", "armF", "foreF", "armN", "foreN"]


def load(name):
    d = json.loads((SRC / f"{name}.json").read_text())
    fr = d["frames"]
    joints = {j: np.array([[f[j][0], f[j][1], f[j][2]] for f in fr]) for j in fr[0]}
    # side-on: forward is -Y in Blender (every clip travels along it), up is +Z
    return {j: np.stack([-p[:, 1], p[:, 2]], axis=1) for j, p in joints.items()}, len(fr)


def ang(v):
    return np.arctan2(v[..., 1], v[..., 0])


def unwrap(a):
    return np.unwrap(a)


def world_angles(J):
    return {b: unwrap(ang(J[t] - J[f])) for b, _, f, t in BONES}


def params(J, n):
    """Per frame: root (hips x, y, pelvis angle), and for every other bone its joint in its parent's frame + local angle.
    Everything y-up metres / radians here; the page gets CSS px and degrees (y down)."""
    W = world_angles(J)
    P = {"x": J["Hips"][:, 0].copy(), "y": J["Hips"][:, 1].copy(), "a_pelvis": W["pelvis"]}
    for b, parent, f, t in BONES:
        if parent is None:
            continue
        pa = W[parent]
        po = J[[x for x in BONES if x[0] == parent][0][2]]
        d = J[f] - po
        c, s = np.cos(-pa), np.sin(-pa)
        P["ox_" + b] = c * d[:, 0] - s * d[:, 1]
        P["oy_" + b] = s * d[:, 0] + c * d[:, 1]
        P["a_" + b] = unwrap(W[b] - pa)
    P["w"] = W
    return P


def pose_vec(W, i):
    return np.array([W[b][i] for b in MATCH])


def pose_dist(Wa, i, Wb, j):
    d = pose_vec(Wa, i) - pose_vec(Wb, j)
    d = (d + np.pi) % (2 * np.pi) - np.pi
    return float(np.sqrt(np.mean(d * d)))


def lengths(J):
    return {b: float(np.median(np.linalg.norm(J[t] - J[f], axis=1))) for b, _, f, t in BONES}


def smoothstep(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def build():
    SJ, sn = load(SPRINT)
    S = params(SJ, sn)
    period = 21
    rig_len = lengths(SJ)
    clips = {}
    for name, kind in TRICKS:
        J, n = load(name)
        clips[name] = (J, n, params(J, n), kind)

    # entry and exit of each trick: the frames whose pose a sprint phase matches best (its own run-up and run-out kept)
    plan = []
    for name, kind in TRICKS:
        J, n, P, _ = clips[name]
        best_in = min(((pose_dist(P["w"], i, S["w"], p), i, p) for i in range(0, int(n * 0.4)) for p in range(period)))
        best_out = min(((pose_dist(P["w"], i, S["w"], p), i, p) for i in range(int(n * 0.62), n) for p in range(period)))
        plan.append({"clip": name, "kind": kind, "in": best_in[1], "in_phase": best_in[2], "in_err": best_in[0],
                     "out": best_out[1], "out_phase": best_out[2], "out_err": best_out[0]})

    # the sequence of source frames: ("S", phase) or (clip, frame); a join blends the two sources over BLEND frames
    seq = []
    phase0 = (plan[0]["in_phase"] - MIN_RUN) % period
    p = phase0
    for k, st in enumerate(plan):
        # sprint up to the phase that matches this trick's entry
        need = (st["in_phase"] - p) % period
        while need < MIN_RUN:
            need += period
        for _ in range(need):
            seq.append(("S", p % period)); p += 1
        for i in range(st["in"], st["out"] + 1):
            seq.append((st["clip"], i))
        p = st["out_phase"] + 1
    # back to the start: sprint until the phase we began at (the loop closes on a sprint frame)
    need = (phase0 - p) % period
    for _ in range(need):
        seq.append(("S", p % period)); p += 1
    N = len(seq)

    def src_params(s):
        if s[0] == "S":
            return S, s[1]
        return clips[s[0]][2], s[1]

    keys = [k for k in S if k not in ("w", "x", "y")]
    out = {k: np.zeros(N) for k in keys}
    vx = np.zeros(N); hy = np.zeros(N)
    # per frame value from its own source; root forward velocity from the source's own step
    for t, s in enumerate(seq):
        P, i = src_params(s)
        n = len(P["x"])
        for k in keys:
            out[k][t] = P[k][i]
        i0, i1 = (i - 1, i) if i > 0 else (i, i + 1)
        if s[0] == "S":
            i0, i1 = (i - 1) % period, i % period
            dx = P["x"][i1] - P["x"][i0] if i1 > i0 else P["x"][i1 + period] - P["x"][i1 + period - 1] if i1 + period < n else P["x"][1] - P["x"][0]
        else:
            dx = P["x"][min(i1, n - 1)] - P["x"][min(i0, n - 1)]
        vx[t] = dx
        hy[t] = P["y"][i]

    # crossfades: at every change of source, blend from the old source continued to the new one over BLEND frames
    def continued(s, step):
        if s[0] == "S":
            return ("S", (s[1] + step) % period)
        P = clips[s[0]][2]
        return (s[0], int(np.clip(s[1] + step, 0, len(P["x"]) - 1)))

    joins = [t for t in range(1, N) if seq[t][0] != seq[t - 1][0]]
    errs = {}
    for st in plan:
        errs[(st["clip"], "in")] = st["in_err"]; errs[(st["clip"], "out")] = st["out_err"]
    for t in joins:
        prev = seq[t - 1]
        e = errs.get((seq[t][0], "in")) if seq[t][0] != "S" else errs.get((prev[0], "out"), 0.0)
        BLEND = int(np.clip(round(math.degrees(e or 0.0) / 2.0), BLEND_MIN, BLEND_MAX))
        for j in range(BLEND):
            tt = t + j
            if tt >= N:
                break
            w = smoothstep((j + 1) / (BLEND + 1))
            Pp, ip = src_params(continued(prev, j + 1))
            for k in keys:
                a = Pp[k][ip]
                b = out[k][tt]
                if k.startswith("a_"):
                    a = b + ((a - b + np.pi) % (2 * np.pi) - np.pi)   # nearest turn of the old angle
                out[k][tt] = a * (1 - w) + b * w
            hy[tt] = Pp["y"][ip] * (1 - w) + hy[tt] * w
    # continuity of every angle over the whole run (flips accumulate turns, the next sprint continues from them)
    for k in keys:
        if k.startswith("a_"):
            out[k] = np.unwrap(out[k])
    # velocity: smooth the steps across joins (a 5-frame box around each join) so speed never jumps
    for t in joins:
        lo, hi = max(0, t - 3), min(N, t + 4)
        vx[lo:hi] = np.convolve(np.pad(vx, 3, mode="wrap"), np.ones(7) / 7, mode="same")[3:-3][lo:hi]
    x = np.cumsum(vx)
    x -= x[0]
    D = x[-1] + vx[0]          # travel over one loop (the next loop starts here)
    return dict(seq=seq, plan=plan, N=N, out=out, x=x, y=hy, vx=vx, D=D, rig=rig_len, clips=clips, S=S, SJ=SJ, phase0=phase0)


def camera(x, vx, N, sigma_s=0.30):
    """The camera's travel: her own speed, smoothed (a circular Gaussian, so it loops), so she drifts ahead in a surge and
    back on the bar while the walkway slides at her real pace."""
    sig = sigma_s * FPS
    r = int(3 * sig)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sig) ** 2); k /= k.sum()
    v = np.convolve(np.pad(vx, r, mode="wrap"), k, mode="same")[r:-r]
    c = np.cumsum(v); c -= c[0]
    off = x - c
    c += off.mean()
    return c


def simulate_chain(anchor, travel, n_seg, seg_len, drag, gravity=9.8, stiff=0.0, flutter=0.0, flutter_hz=3.5, loops=3, stiff_tip=None,
                   host=None, root_rel=0.0, root_k=0.0):
    """A verlet chain hung from a moving anchor (world metres, per 30 Hz frame), in the still air she runs through: drag pulls
    each link toward the relative wind, gravity down, a little bend stiffness, and the flutter of cloth in a fast airflow (a
    transverse push travelling from the knot to the tip, growing with the airspeed squared). Simulated at 240 Hz over
    several loops (the anchor keeps travelling, one loop's distance further each time) so the last loop is the steady,
    periodic one. Returns per frame the world angle of every link (y-up radians).

    stiff_tip: the bend stiffness at the tip, eased from stiff at the root (a ponytail is held firm by its tie and is free at
    its ends, so it curls through a flip instead of swinging up whole like a rod); None keeps one stiffness.
    host, root_rel, root_k: the tie. host is the world angle of the bone it hangs from (per frame), root_rel the direction
    her drawing gives the first link from that bone, root_k how firmly the tie holds it there: the root turns with her
    head through a flip while the length lags behind it (follow-through), and a drop curls the tail instead of
    standing it up."""
    stiff_at = np.full(n_seg, float(stiff)) if stiff_tip is None else np.linspace(float(stiff), float(stiff_tip), n_seg)
    N = len(anchor)
    hu = np.unwrap(np.asarray(host, float)) if host is not None and root_k > 0 else None
    T = N / FPS
    f_hz = max(1, round(flutter_hz * T)) / T                    # a whole number of flutters per loop: it closes
    sub = 8
    dt = 1.0 / (FPS * sub)
    pts = np.array([anchor[0] + np.array([-seg_len * (i + 1), 0.0]) for i in range(n_seg)])
    prev = pts.copy()
    angles = np.zeros((N, n_seg))
    shift = np.array([travel, 0.0])
    for loop in range(loops):
        for t in range(N):
            a1 = anchor[t] + shift * loop
            a0 = anchor[t - 1] + shift * loop if t > 0 else anchor[N - 1] + shift * (loop - 1)
            for s_ in range(sub):
                f = (s_ + 1) / sub
                A = a0 * (1 - f) + a1 * f
                if hu is not None:
                    h1 = hu[t]; h0 = hu[t - 1] if t > 0 else hu[N - 1] - round((hu[N - 1] - hu[0]) / (2 * np.pi)) * 2 * np.pi
                    hr = h0 * (1 - f) + h1 * f + root_rel
                    tie = A + seg_len * np.array([math.cos(hr), math.sin(hr)])
                time = (t + f) / FPS
                vel = (pts - prev)
                acc = np.zeros_like(pts)
                acc[:, 1] -= gravity
                rel = -vel / dt                                  # the air's velocity relative to each point
                acc += drag * rel
                if flutter:
                    q = np.vstack([A, pts[:-1]])
                    d = pts - q
                    nrm = np.stack([-d[:, 1], d[:, 0]], 1) / (np.linalg.norm(d, axis=1, keepdims=True) + 1e-9)
                    sp2 = np.sum(rel * rel, axis=1, keepdims=True)
                    i = np.arange(n_seg)[:, None]
                    acc += nrm * flutter * sp2 * ((i + 1) / n_seg) * np.sin(2 * np.pi * f_hz * time - 1.1 * i)
                newp = pts + vel * 0.995 + acc * dt * dt
                prev = pts
                pts = newp
                for _ in range(4):
                    if hu is not None:
                        pts[0] += (tie - pts[0]) * root_k
                    q = A
                    for i in range(n_seg):
                        d = pts[i] - q
                        L = np.linalg.norm(d) + 1e-9
                        pts[i] = q + d * (seg_len / L)
                        q = pts[i]
                    if stiff_at.any():
                        for i in range(1, n_seg - 1):
                            mid = (pts[i - 1] + pts[i + 1]) * 0.5
                            pts[i] += (mid - pts[i]) * stiff_at[i]
            q = a1
            for i in range(n_seg):
                d = pts[i] - q
                angles[t, i] = math.atan2(d[1], d[0])
                q = pts[i]
    return np.unwrap(angles, axis=0), f_hz


def fk(B):
    """World positions (y-up metres) of every bone's origin and its world angle, from the blended tracks."""
    out, x, y, N = B["out"], B["x"], B["y"], B["N"]
    org = {"pelvis": np.stack([x, y], 1)}
    A = {"pelvis": out["a_pelvis"]}
    for b, parent, f, t in BONES:
        if parent is None:
            continue
        pa = A[parent]
        c, s_ = np.cos(pa), np.sin(pa)
        ox, oy = out["ox_" + b], out["oy_" + b]
        org[b] = org[parent] + np.stack([c * ox - s_ * oy, s_ * ox + c * oy], 1)
        A[b] = pa + out["a_" + b]
    return org, A


def tip(org, A, b, L):
    return org[b] + np.stack([np.cos(A[b]) * L, np.sin(A[b]) * L], 1)


def rdp_keys(chans, tols):
    """Frames to keep so that linear interpolation between kept frames stays within tol on every channel."""
    n = len(chans[0])
    keep = np.zeros(n, bool); keep[0] = keep[-1] = True
    stack = [(0, n - 1)]
    while stack:
        a, b = stack.pop()
        if b - a < 2:
            continue
        worst, wi = 0.0, -1
        for c, tol in zip(chans, tols):
            t = np.arange(a + 1, b)
            lin = c[a] + (c[b] - c[a]) * (t - a) / (b - a)
            e = np.abs(c[a + 1:b] - lin) / tol
            j = int(np.argmax(e))
            if e[j] > worst:
                worst, wi = e[j], a + 1 + j
        if worst > 1.0:
            keep[wi] = True
            stack += [(a, wi), (wi, b)]
    return np.nonzero(keep)[0]


def obstacles(B, org, A):
    """Each trick's obstacle, placed where her real body says: hand plants on the vaults, the bar where her hands hang,
    and under the flights at the height that still clears every joint by a margin."""
    seq, N, x = B["seq"], B["N"], B["x"]
    obs = []
    span = {}
    for t, s in enumerate(seq):
        if s[0] != "S":
            span.setdefault(s[0], [t, t])[1] = t
    rig = B["rig"]
    hands = {k: tip(org, A, "fore" + k, rig["fore" + k]) for k in "FN"}
    feet = {k: tip(org, A, "foot" + k, rig["foot" + k]) for k in "FN"}
    # every point of her body that must clear an obstacle (joints, hand and toe tips, head top)
    pts = [org[b] for b in org] + [tip(org, A, b, rig[b]) for b in org]
    pts = np.stack(pts, 1)                                                     # (N, P, 2)
    for name, kind in TRICKS:
        t0, t1 = span[name]
        mid = slice(t0 + (t1 - t0) // 5, t1 - (t1 - t0) // 5)
        if kind in ("parapet", "block"):
            # the plant: the frame where a hand is lowest relative to the hips, while it nearly stops
            best = None
            for k in "FN":
                h = hands[k][mid]
                v = np.linalg.norm(np.diff(hands[k], axis=0), axis=1)[mid]
                rel = h[:, 1] - B["y"][mid]
                score = v * 30 + np.where(rel < 0, 0, 5)
                i = int(np.argmin(score))
                if best is None or score[i] < best[0]:
                    best = (score[i], k, i + mid.start)
            _, k, tp = best
            top = float(hands[k][tp, 1]) - 0.03
            w = 0.5 if kind == "parapet" else 0.95
            cx = float(hands[k][tp, 0]) + (0.05 if kind == "parapet" else 0.28)
            obs.append({"kind": kind, "x": cx, "w": w, "h": top, "trick": name, "t": tp})
        elif kind == "bar":
            hh = (hands["F"] + hands["N"]) / 2
            v = np.linalg.norm(np.diff(hh, axis=0), axis=1)
            sel = [t for t in range(t0, t1) if hh[t, 1] > 1.7 and v[t] < 0.04]
            bx, by = float(np.mean(hh[sel, 0])), float(np.mean(hh[sel, 1]))
            obs.append({"kind": kind, "x": bx, "w": 0.06, "h": by + 0.02, "trick": name, "t": sel[len(sel) // 2], "hang": [sel[0], sel[-1]]})
        else:
            apex = t0 + int(np.argmax(B["y"][t0:t1]))
            cx = float(x[apex])
            w = {"table": 1.2, "trough": 0.9, "cart": 1.15, "rubble": 0.8}[kind]
            if kind == "table":
                # the baker's trestle table: centred where her head passes lowest, its top above everything of her that
                # passes under it (the whole slide), its legs at the two ends
                head = tip(org, A, "head", rig["head"])
                low = t0 + int(np.argmin(head[t0:t1, 1]))
                cx = float(head[low, 0])
                lo, hi = cx - w / 2, cx + w / 2
                under = []
                for t in range(t0, t1):
                    m = (pts[t, :, 0] > lo) & (pts[t, :, 0] < hi)
                    if np.any(m):
                        under.append(float(np.max(pts[t, m, 1])))
                clear = max(under)
                obs.append({"kind": kind, "x": cx, "w": w, "h": clear + 0.07, "clear": clear, "trick": name, "t": low})
                continue
            lo, hi = cx - w / 2, cx + w / 2
            over = []
            for t in range(t0, t1):
                m = (pts[t, :, 0] > lo - 0.05) & (pts[t, :, 0] < hi + 0.05)
                if np.any(m):
                    over.append(float(np.min(pts[t, m, 1])))
            clear = min(over) if over else 1.0
            h = float(np.clip(clear - 0.22, 0.3, {"trough": 0.55, "cart": 1.05, "rubble": 0.55}[kind]))
            obs.append({"kind": kind, "x": cx, "w": w, "h": h, "clear": clear, "trick": name, "t": apex})
    return obs, feet


def landings(B, feet):
    """Frames where a foot comes down after a flight (both feet up for 0.2 s): a soft puff of dust there."""
    N = B["N"]
    lowF = np.minimum(feet["F"][:, 1], feet["N"][:, 1])
    up = lowF > 0.14
    ev = []
    run = 0
    for t in range(N):
        if up[t]:
            run += 1
        else:
            if run >= 6:
                ev.append(t)
            run = 0
    return ev


def export(B):
    org, A = fk(B)
    rig = B["rig"]
    N, D = B["N"], B["D"]
    cam = camera(B["x"], B["vx"], N)
    # her drawn parts (tools/art/acrobat_parts.py): limbs stretched along their length to meet the capture's joints, her
    # drawn widths kept; the head, fists and boots keep her drawn proportions (one scale, set by her torso)
    P = json.loads(PARTS.read_text())
    g = (rig["chest"] + rig["pelvis"]) / (P["parts"]["chest"]["len_px"] + P["parts"]["pelvis"]["len_px"])      # metres per drawn px
    stretch = {"pelvis": "pelvis", "chest": "chest", "arm": "armN", "fore": "foreN", "thigh": "thighN", "shin": "shinN"}
    parts_css = {}
    for n, v in P["parts"].items():
        sx = rig[stretch[n]] / v["len_px"] if n in stretch else g
        parts_css[n] = [[round(u * sx * PPM, 2), round(w * g * PPM, 2)] for u, w in v["outline"]]
    # the cloth: scarf tail, ponytail, two sash tails, hung where she wears them, simulated in the air she runs through
    chains, chain_ang, chain_twist = {}, {}, {}
    tt = np.arange(N)[:, None] / FPS
    for n, spec in CHAIN_SPECS.items():
        c = P["chains"][n]
        host = spec["on"]
        u, w = c["at_px"][0] * g, -c["at_px"][1] * g                    # y-up, in the host bone's frame
        anchor = org[host] + np.stack([np.cos(A[host]) * u - np.sin(A[host]) * w, np.sin(A[host]) * u + np.cos(A[host]) * w], 1)
        links, link = spec["links"], spec["len"] / spec["links"]
        root_rel = 0.0
        if spec.get("tie"):
            # the tie's direction: the chain's first run in her drawing, measured from her head's axis (neck to crown), y-up
            jn, jc = P["joints_px"]["neck"], P["joints_px"]["crown"]
            root_rel = math.radians(-c["dir0"] + spec.get("droop", 0.0)) - math.atan2(-(jc[1] - jn[1]), jc[0] - jn[0])
        ang, hz = simulate_chain(anchor, D, links, link, drag=spec["drag"], stiff=spec["stiff"], flutter=spec["flutter"], flutter_hz=spec["hz"],
                                 stiff_tip=spec.get("stiff_tip"), host=A[host] if spec.get("tie") else None, root_rel=root_rel,
                                 root_k=spec.get("tie", 0.0))
        k = 6
        for j in range(k):                                                 # loop seam (the steady state nearly closes)
            wgt = (j + 1) / (k + 1)
            ang[N - k + j] = ang[N - k + j] * (1 - wgt) + (ang[0] + np.round((ang[N - k + j] - ang[0]) / (2 * np.pi)) * 2 * np.pi) * wgt
        wp = np.array(c["widths_px"], float)
        wp[0] = max(wp[0], wp[1]) if wp[0] <= 0 else min(wp[0], wp[1] * 1.15)
        wp = np.maximum(wp, 0.6 / (g * PPM))
        st = np.linspace(0, 1, len(wp))
        wb = np.interp(np.linspace(0, 1, links + 1), st, wp) * g * PPM      # full width at each link boundary, CSS px
        wb[-1] = max(0.4, wb[-1])
        chains[n] = {"on": host, "links": links, "len": round(link * PPM, 3), "at": [round(c["at_px"][0] * g * PPM, 2), round(c["at_px"][1] * g * PPM, 2)],
                     "w": [round(float(x), 2) for x in wb]}
        chain_ang[n] = ang
        if spec.get("twist"):
            ii = np.arange(links)[None, :]
            chain_twist[n] = 0.55 + 0.45 * np.abs(np.cos(2 * np.pi * (hz * 0.5) * tt - 0.7 * ii))
    obs, feet = obstacles(B, org, A)
    dust = landings(B, feet)
    # the walkway's stones: a dash period that divides one loop's travel exactly, so the loop never jumps
    travel_px = D * PPM
    dash = travel_px / round(travel_px / 24.0)

    def px(v):
        return np.round(np.asarray(v) * PPM * 10).astype(int)

    def deg(v):
        return np.round(-np.degrees(np.asarray(v)) * 10).astype(int)

    tracks = {}
    # root: her place relative to the camera, hips height, pelvis angle (CSS: y down, clockwise degrees)
    rx, ry, ra = (B["x"] - cam), B["y"], B["out"]["a_pelvis"]
    tracks["pelvis"] = [px(rx), -px(ry), deg(ra)]
    for b, parent, f, t in BONES:
        if parent is None:
            continue
        tracks[b] = [px(B["out"]["ox_" + b]), -px(B["out"]["oy_" + b]), deg(B["out"]["a_" + b])]
    # chains: world angles -> angles local to what each link hangs from (the host bone, then the previous link)
    for n, ang in chain_ang.items():
        loc = np.zeros_like(ang)
        loc[:, 0] = ang[:, 0] - A[chains[n]["on"]]; loc[:, 1:] = np.diff(ang, axis=1)
        for i in range(ang.shape[1]):
            ch = [deg(np.unwrap(loc[:, i]))]
            if n in chain_twist:
                ch.append(np.round(chain_twist[n][:, i] * 1000).astype(int))
            tracks[f"{n}{i}"] = ch
    tracks["cam"] = [px(cam)]
    # keyframe thinning: linear between kept frames within 0.12 px and 0.35 deg (the compositor interpolates between them)
    packed = {}
    raw = kept = 0
    for name, chans in tracks.items():
        # tolerances in the packed units (0.1 px, 0.1 deg): 0.2 px for places, 0.6 deg for angles (0.15 px on a 14 px limb)
        tols = [2.0 if j < 2 else 6.0 for j in range(len(chans))]
        if name[:-1] in CHAIN_SPECS or name[:-2] in CHAIN_SPECS:
            tols = [12.0, 40.0][:len(chans)]          # cloth: 1.2 deg, its turn 4 % (it never holds still to be judged)
        if name == "cam":
            tols = [1.0]
        keep = rdp_keys([c.astype(float) for c in chans], tols)
        raw += N; kept += len(keep)
        # one flat list per track: frame deltas, then each channel's deltas (small ints pack and compress well)
        flat = np.diff(keep, prepend=0).tolist()
        for c in chans:
            flat += np.diff(c[keep], prepend=0).tolist()
        packed[name] = [len(chans), len(keep)] + flat
    meta = {
        "fps": FPS, "frames": N, "ppm": PPM, "travel": round(travel_px, 2), "dash": round(dash, 4),
        "bones": [[b, p] for b, p, _, _ in BONES],
        "len": {b: round(rig[b] * PPM, 2) for b in rig},
        "parts": parts_css, "chains": chains,
        "obstacles": [{"kind": o["kind"], "x": round(o["x"] * PPM, 1), "w": round(o["w"] * PPM, 1), "h": round(o["h"] * PPM, 1), "t": int(o["t"])} for o in obs],
        "dust": [{"t": int(t), "x": round(float(min(feet["F"][t, 0], feet["N"][t, 0])) * PPM, 1)} for t in dust],
        "slide": None,
        "tracks": packed,
    }
    for st in B["plan"]:
        if st["clip"] == "running_slide":
            ts = [t for t, s in enumerate(B["seq"]) if s[0] == "running_slide"]
            low = [t for t in ts if B["y"][t] < 0.55]
            if low:
                meta["slide"] = [int(low[0]), int(low[-1])]
    return meta, dict(org=org, A=A, cam=cam, obs=obs, dust=dust, feet=feet, raw=raw, kept=kept)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true")
    a = ap.parse_args()
    B = build()
    print("frames", B["N"], "seconds", round(B["N"] / FPS, 2), "travel m", round(B["D"], 2))
    for st in B["plan"]:
        print(f'{st["clip"]:22s} in {st["in"]:3d} (run phase {st["in_phase"]:2d}, err {math.degrees(st["in_err"]):5.1f} deg)  '
              f'out {st["out"]:3d} (phase {st["out_phase"]:2d}, err {math.degrees(st["out_err"]):5.1f} deg)')
    meta, X = export(B)
    off = (B["x"] - X["cam"]) * PPM
    print("her drift from the camera: px", round(off.min(), 1), "..", round(off.max(), 1))
    print("keys kept", X["kept"], "of", X["raw"], f"({100 * X['kept'] / X['raw']:.0f} %)")
    for o in X["obs"]:
        print("obstacle", o["kind"], "x", round(o["x"], 2), "w", o["w"], "h", round(o["h"], 2), "clear", round(o.get("clear", -1), 2))
    print("landings", X["dust"], "slide", meta["slide"])
    if not a.dry:
        OUT.write_text(json.dumps(meta, separators=(",", ":")))
        print("wrote", OUT, OUT.stat().st_size, "bytes")


if __name__ == "__main__":
    main()
