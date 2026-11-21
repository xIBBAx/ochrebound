"""Wall contact for both protagonists: wall_bump (contact, absorb, brace), wall_push (sustained, breathing), wall_release.

The body stops at the wall on the first physics step; the drawings then show it meeting the wall. The collision box is
0.42 m wide, so the wall plane is 0.21 m in front of the sprite pivot on screen: palms land at x 0.205 and fingertips
never pass 0.215 (no hands through walls). Arm angles are solved per character by tools/anim/wall_fit.py (Blender) and
read from art/build/<id>/qa/wall_arms.json; feet stay planted throughout (no travel, no slide).
"""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WALL_X = 0.205          # palm centre, metres in front of the pivot on screen
TIP_MAX = 0.215         # fingertips never beyond this
# palm heights as a fraction of the character's shoulder height; the far (right) hand sits higher, forearm on the wall
TARGETS = {
    "contact":  {"L": 1.04, "R": 1.10},
    "absorb":   {"L": 0.96, "R": 1.04},
    "brace":    {"L": 1.00, "R": 1.08},
    "push_in":  {"L": 1.00, "R": 1.08},
    "push_out": {"L": 1.00, "R": 1.08},
    "pull":     {"L": 1.02, "R": 1.04, "x": 0.11},   # release: hands drawn back off the wall before the body straightens
}
FEET = {"foot_L": {"loc": [0.0, -0.10, 0.0], "rot": [0, 0, -4]},
        "foot_R": None, "toe_R": [-16, 0, 0], "knee_L": [0.04, -0.12, 0.0], "knee_R": [-0.04, -0.12, 0.0]}


def body(key, upright=0.0, head_k=1.0):
    """Body for a key, arms excluded (they come from the fit). Leaning in, far shoulder turned toward the wall."""
    P = {
        "contact":  ({"loc": [0, -0.05, -0.03], "rot": [15, 0, 7]}, [4, 0, -3], [6, 0, 14], [-6, 0, -4], [-14, 0, -10]),
        "absorb":   ({"loc": [0, -0.06, -0.07], "rot": [18, 0, 8]}, [5, 0, -3], [8, 0, 16], [-8, 0, -6], [-16, 0, -14]),
        "brace":    ({"loc": [0, -0.06, -0.05], "rot": [16, 0, 7]}, [4, 0, -3], [6, 0, 15], [-7, 0, -5], [-13, 0, -12]),
        "push_in":  ({"loc": [0, -0.065, -0.052], "rot": [16.5, 0, 7]}, [4.5, 0, -3], [7, 0, 15], [-7, 0, -5], [-13.5, 0, -12]),
        "push_out": ({"loc": [0, -0.055, -0.048], "rot": [15.5, 0, 7]}, [4, 0, -3], [5.5, 0, 14.5], [-7, 0, -5], [-12.5, 0, -11.5]),
        "pull":     ({"loc": [0, -0.03, -0.035], "rot": [10, 0, 5]}, [2, 0, -2], [3, 0, 9], [-5, 0, -3], [-8, 0, -7]),
    }[key]
    hips, spine, chest, neck, head = P
    chest = [chest[0] + upright, chest[1], chest[2]]
    return {"hips": hips, "spine": spine, "chest": chest, "neck": [v * head_k for v in neck], "head": [v * head_k for v in head],
            "grip_L": "open", "grip_R": "open"}


def feet(base_mod, body_dims, idle_pose=None):
    """Front foot exactly where the idle stance has it (so it never has to move on release); back foot on its ball."""
    import locomotion as L
    f = dict(FEET)
    if idle_pose and "foot_L" in idle_pose:
        f["foot_L"] = idle_pose["foot_L"]
    f["foot_R"] = L.roll_about(body_dims, body_dims.ball, 22, 0.14)
    return f


def arms(cid):
    p = ROOT / f"art/build/{cid}/qa/wall_arms.json"
    return json.loads(p.read_text()) if p.exists() else {}


def full_pose(key, base_mod, body_dims, cid, upright=0.0, head_k=1.0, idle_pose=None):
    s = body(key, upright, head_k)
    s.update(feet(base_mod, body_dims, idle_pose))
    s.update(arms(cid).get(key, {}))
    return s


def make_wall(base_mod, body_dims, cid, idle_pose, upright=0.0, head_k=1.0, settle=1.0):
    """settle > 1 stretches the absorb and the release (Kai takes longer to settle)."""
    P = lambda k: full_pose(k, base_mod, body_dims, cid, upright, head_k, idle_pose)
    bump = {"length": 8, "keys": [{"t": 0, "pose": P("contact"), "ease": "snap"}, {"t": 2, "pose": P("absorb"), "ease": "out"},
                                  {"t": 5, "pose": P("brace"), "ease": "smooth"}, {"t": 7, "pose": P("brace")}],
            "exposures": [[0, 1], [1, 1], [2, 1], [3, 1], [4, 2], [6, 2]], "pony_lift": 8.0}
    push = {"length": 32, "loop": True, "keys": [{"t": 0, "pose": P("push_in")}, {"t": 16, "pose": P("push_out")}],
            "exposures": [[f, 4] for f in range(0, 32, 4)], "pony_lift": 2.0}
    # release: hands pull back off the wall (never through it), the body straightens, the back foot takes one real
    # step (it lifts before it moves: no slide) into the idle stance; the front foot already stands where idle has it
    rel_len = max(8, round(8 * settle))
    pull = P("pull")
    mid = base_mod.blend(pull, idle_pose, 0.5)
    mid["foot_R"] = {"loc": [0.0, 0.07, 0.07], "rot": [16, 0, 0]}
    mid["foot_L"] = idle_pose.get("foot_L", pull.get("foot_L"))
    # arms come DOWN still bent (hands by the belly) before they hang: unfolding a raised, folded arm straight to
    # the idle angles swings the forearm forward through the wall (measured on Kai: fingertips to 0.33 m)
    mid["upper_arm_L"] = [8, 30, 4]; mid["forearm_L"] = [-55, 0, 0]; mid["hand_L"] = [-8, 0, 0]
    mid["upper_arm_R"] = [8, -30, -4]; mid["forearm_R"] = [-50, 0, 0]; mid["hand_R"] = [-8, 0, 0]
    mid.pop("toe_R", None)
    t_pull, t_mid = round(rel_len * 0.3), round(rel_len * 0.6)
    release = {"length": rel_len, "keys": [{"t": 0, "pose": P("brace"), "ease": "in"}, {"t": t_pull, "pose": pull, "ease": "smooth"},
                                           {"t": t_mid, "pose": mid, "ease": "smooth"}, {"t": rel_len, "pose": idle_pose}],
               "exposures": "ones", "pony_lift": 4.0}
    out = {"wall_bump": bump, "wall_push": push, "wall_release": release}
    apply_frame_arms(out, cid)
    return out


# ---------------------------------------------------------------------------------- per-drawing arm solving
# Interpolating joint angles between solved keys lets the hands drift through the wall between keys (measured:
# 3-4 cm). So the arms of every drawn frame of the push loop and the first part of the release are solved
# directly (tools/anim/wall_fit.py --frames): the palm follows an intended path, fixed on the wall while pushing,
# drawn straight back while letting go.
def palm_track(clip, t, length):
    """(x, z-fraction-of-shoulder) per arm for a drawn frame, or None when the hand is free of the wall."""
    if clip == "wall_push":
        return {"L": (WALL_X, 1.00), "R": (WALL_X, 1.08)}
    if clip == "wall_release":
        u = t / length
        if u <= 0.3:
            k = u / 0.3
            return {"L": (WALL_X + (0.11 - WALL_X) * k, 1.0 + 0.02 * k), "R": (WALL_X + (0.11 - WALL_X) * k, 1.08 - 0.04 * k)}
        if u <= 0.62:                       # then down and back to the hip, so a folded arm never unfolds forward
            k = (u - 0.3) / 0.32
            return {"L": (0.11 + (0.03 - 0.11) * k, 1.02 + (0.6 - 1.02) * k), "R": (0.11 + (-0.02 - 0.11) * k, 1.04 + (0.62 - 1.04) * k)}
        return None
    return None


def frame_arms(cid):
    p = ROOT / f"art/build/{cid}/qa/wall_frames.json"
    return json.loads(p.read_text()) if p.exists() else {}


def apply_frame_arms(anims, cid):
    """Replace the push and release keys with per-drawing keys whose arms were solved frame by frame."""
    fa = frame_arms(cid)
    from timeline import Timeline
    for clip in ("wall_push", "wall_release"):
        if clip not in fa:
            continue
        a = anims[clip]
        tl = Timeline(a["keys"], a["length"], loop=a.get("loop", False))
        solved = sorted(int(f) for f in fa[clip])
        keys = []
        for f in solved:
            pose = tl.sample(float(f))
            pose.update(fa[clip][str(f)])
            keys.append({"t": f, "pose": pose, "ease": "linear"})
        if not a.get("loop"):   # after the hands leave the wall, the original free-hand keys take over
            keys += [k for k in a["keys"] if k["t"] > (solved[-1] if solved else -1)]
        a["keys"] = keys
