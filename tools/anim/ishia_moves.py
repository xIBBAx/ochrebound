"""Ishia's animations, as key poses. See tools/blender/poser.py for what each key means.

Conventions: the character faces -y (forward = negative y), x is her left, z up, metres and degrees.
Feet are IK: "foot_R": {"loc": ankle offset from rest, "rot": [x...]}; +x rotation points the toes down.
Upper-arm rotations apply side-first: [swing (negative = forward), lower toward the body, twist].

Acting brief (docs/CHARACTERS.md): Ishia leads with her head and hands, runs a little ahead of her own
feet, brakes late and bounces on landings. Her scarf tails are simulated in the engine, not here.
"""
import math

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from timeline import flatten, unflatten  # noqa: E402

FPS = 24
ANKLE_REST = (0.080, 0.014, 0.088)
BALL_REST = (0.080, -0.080, 0.022)
# The current body is the rigged maquette; its measured joints replace the old sculpt's (tools/blender/maquette_rig.py).
_DIMS = Path(__file__).resolve().parents[2] / "art/build/ishia/maquette/rig_dims.json"
if _DIMS.exists():
    import json as _json
    _d = _json.loads(_DIMS.read_text())
    ANKLE_REST, BALL_REST = tuple(_d["ankle_L"]), tuple(_d["ball_L"])


def foot_roll(ball_y, heel_up_deg, ball_z=0.0):
    """Ankle offset and rotation that keep the ball of the foot planted at ball_y while the heel lifts."""
    dy0 = ANKLE_REST[1] - BALL_REST[1]
    dz0 = ANKLE_REST[2] - BALL_REST[2]
    a = math.radians(heel_up_deg)
    dy = dy0 * math.cos(a) - dz0 * math.sin(a)
    dz = dy0 * math.sin(a) + dz0 * math.cos(a)
    ankle_y = ball_y + dy
    ankle_z = BALL_REST[2] + ball_z + dz
    return {"loc": [0.0, ankle_y - ANKLE_REST[1], ankle_z - ANKLE_REST[2]], "rot": [heel_up_deg, 0, 0]}


def foot(y, z, rot):
    return {"loc": [0.0, y, z], "rot": [rot, 0, 0]}


def mirror_x(spec):
    """Mirror a full-body spec left/right (used to build the second half of a cycle)."""
    out = {}
    for k, v in spec.items():
        k2 = k
        if k.endswith("_L"):
            k2 = k[:-2] + "_R"
        elif k.endswith("_R"):
            k2 = k[:-2] + "_L"
        if k in ("hips",) or k.startswith("foot_"):
            out[k2] = {kk: ([-vv[0], vv[1], vv[2]] if kk == "loc" else [vv[0], -vv[1], -vv[2]]) for kk, vv in v.items()}
        elif k.startswith("knee_"):
            out[k2] = [-v[0], v[1], v[2]]
        elif k in ("squash",) or isinstance(v, (int, float)):
            out[k2] = v
        elif k == "stretch":
            out[k2] = {(b[:-2] + ("_R" if b.endswith("_L") else "_L") if b[-2:] in ("_L", "_R") else b): s
                       for b, s in v.items()}
        else:
            out[k2] = [v[0], -v[1], -v[2]]
    return out


def merge(*specs):
    out = {}
    for s in specs:
        for k, v in s.items():
            out[k] = v
    return out


def blend(a, b, t):
    """Mix two specs; named values (hand shapes) come from whichever side t is nearer."""
    named = {k: (a.get(k) if t < 0.5 and k in a else b.get(k, a.get(k)))
             for k in set(a) | set(b) if isinstance(a.get(k), str) or isinstance(b.get(k), str)}
    fa = flatten({k: v for k, v in a.items() if k not in named})
    fb = flatten({k: v for k, v in b.items() if k not in named})
    keys = set(fa) | set(fb)
    out = unflatten({k: fa.get(k, 0.0) * (1 - t) + fb.get(k, 0.0) * t for k in keys})
    out.update({k: v for k, v in named.items() if v is not None})
    return out


# ------------------------------------------------------------------------------------------------ stand

STAND = {
    "upper_arm_L": [-4, 36, 4], "upper_arm_R": [-4, -36, -4],
    "forearm_L": [-14, 0, 0], "forearm_R": [-14, 0, 0],
    "fingers_L": 0.35, "fingers_R": 0.35, "thumb_L": 0.3, "thumb_R": 0.3,
}

# ------------------------------------------------------------------------------------------------ run
# 12 frames on ones at 24 fps = 0.5 s per cycle. The character runs turned 20 degrees toward the camera,
# so her forward axis reaches the screen at sin(70 deg): the planted foot moves G per frame along her
# forward axis so that on screen it moves exactly with the ground at RUN_SPEED (no skating).
FACING = math.radians(65.0)   # 25 degrees toward the camera: the face reads in three-quarter view
RUN_SPEED = 6.8
G = RUN_SPEED / FPS / math.sin(FACING)

# Right foot over the whole cycle: contact at 0, planted 0-2, toe-off, kick, knee drive, reach.
_C = -0.255
RUN_R = [
    foot(_C, 0.012, -7),               # 0 contact, mid-foot, slightly ahead of the hips
    foot(_C + G, 0.000, 0),            # 1 down: full weight, foot flat under the hips
    foot_roll(_C + 2 * G + ANKLE_REST[1] - (ANKLE_REST[1] - BALL_REST[1]), 36),  # 2 toe-off: ball planted
    foot(0.360, 0.120, 56),            # 3 leaves the ground behind
    foot(0.330, 0.300, 76),            # 4 kicks up
    foot(0.200, 0.400, 74),            # 5 heel tucked toward the seat
    foot(0.000, 0.385, 52),            # 6 passes under the hips, high
    foot(-0.175, 0.335, 28),           # 7 knee drives forward, foot under the knee
    foot(-0.290, 0.245, 8),            # 8 shin swings out
    foot(-0.330, 0.150, -4),           # 9 reach
    foot(-0.300, 0.070, -8),           # 10 paws back toward the ground
    foot(-0.270, 0.030, -8),           # 11 about to land
]
RUN_TOE_R = {2: [-32, 0, 0], 3: [-12, 0, 0]}

# Body for the first half (right foot forward); the second half mirrors it.
RUN_BODY = [
    # contact: arms at their extremes, trunk leaning in
    {"hips": {"loc": [0, 0, -0.055], "rot": [16, -2, 6]}, "spine": [5, 1, -3], "chest": [5, 0, -9],
     "neck": [-10, 0, 3], "head": [-11, 0, 5],
     "upper_arm_L": [-50, 28, 6], "forearm_L": [-100, 0, 0], "hand_L": [-12, 0, 0],
     "upper_arm_R": [42, -30, -6], "forearm_R": [-92, 0, 0], "hand_R": [10, 0, 0],
     "squash": [1.0, 1.0, 1.0]},
    # down: lowest, knee absorbs
    {"hips": {"loc": [0, 0, -0.080], "rot": [17, -3, 4]}, "spine": [6, 1, -2], "chest": [6, 0, -7],
     "neck": [-9, 0, 2], "head": [-8, 0, 4],
     "upper_arm_L": [-40, 28, 5], "forearm_L": [-104, 0, 0], "hand_L": [-10, 0, 0],
     "upper_arm_R": [36, -30, -5], "forearm_R": [-96, 0, 0], "hand_R": [8, 0, 0],
     "squash": [1.025, 1.025, 0.955]},
    # toe-off: drive
    {"hips": {"loc": [0, 0, -0.045], "rot": [16, -1, 1]}, "spine": [5, 0, -1], "chest": [5, 0, -3],
     "neck": [-8, 0, 1], "head": [-9, 0, 1],
     "upper_arm_L": [-18, 29, 3], "forearm_L": [-100, 0, 0], "hand_L": [-4, 0, 0],
     "upper_arm_R": [14, -30, -3], "forearm_R": [-98, 0, 0], "hand_R": [4, 0, 0],
     "squash": [0.99, 0.99, 1.02]},
    # flight: arms passing, body highest
    {"hips": {"loc": [0, 0, -0.018], "rot": [15, 0, -1]}, "spine": [5, 0, 0], "chest": [4, 0, 1],
     "neck": [-7, 0, 0], "head": [-8, 0, -1],
     "upper_arm_L": [6, 30, 0], "forearm_L": [-96, 0, 0], "hand_L": [0, 0, 0],
     "upper_arm_R": [-6, -30, 0], "forearm_R": [-98, 0, 0], "hand_R": [0, 0, 0],
     "squash": [0.985, 0.985, 1.03]},
    {"hips": {"loc": [0, 0, -0.010], "rot": [15, 1, -3]}, "spine": [5, -1, 1], "chest": [4, 0, 5],
     "neck": [-7, 0, -1], "head": [-8, 0, -3],
     "upper_arm_L": [26, 31, -4], "forearm_L": [-92, 0, 0], "hand_L": [6, 0, 0],
     "upper_arm_R": [-30, -29, 4], "forearm_R": [-102, 0, 0], "hand_R": [-6, 0, 0],
     "squash": [0.99, 0.99, 1.02]},
    # about to land (left)
    {"hips": {"loc": [0, 0, -0.035], "rot": [16, 2, -5]}, "spine": [5, -1, 2], "chest": [5, 0, 8],
     "neck": [-8, 0, -2], "head": [-9, 0, -4],
     "upper_arm_L": [38, 30, -6], "forearm_L": [-92, 0, 0], "hand_L": [10, 0, 0],
     "upper_arm_R": [-46, -28, 6], "forearm_R": [-102, 0, 0], "hand_R": [-10, 0, 0],
     "squash": [1.0, 1.0, 1.0]},
]
RUN_HANDS = {"fingers_L": 0.72, "fingers_R": 0.72, "thumb_L": 0.6, "thumb_R": 0.6,
             "knee_L": [0.03, -0.10, 0.02], "knee_R": [-0.03, -0.10, 0.02]}


def run_keys():
    keys = []
    for f in range(12):
        half = f // 6
        body = RUN_BODY[f % 6] if half == 0 else mirror_x(RUN_BODY[f % 6])
        fr = RUN_R[f]
        fl_src = RUN_R[(f + 6) % 12]
        fl = {"loc": [0.0, fl_src["loc"][1], fl_src["loc"][2]], "rot": fl_src["rot"]}
        spec = merge(body, RUN_HANDS, {"foot_R": fr, "foot_L": fl})
        if f in RUN_TOE_R:
            spec["toe_R"] = RUN_TOE_R[f]
        if (f + 6) % 12 in RUN_TOE_R:
            spec["toe_L"] = RUN_TOE_R[(f + 6) % 12]
        keys.append({"t": f, "pose": spec})
    return keys


# ------------------------------------------------------------------------------------------------ idle
# Weight on her right leg, right hand hooked on the satchel strap, breathing; a lean-and-look every
# second loop is an idle "flourish" played by the game, not part of this loop.
IDLE_BASE = {
    "hips": {"loc": [-0.018, 0, -0.012], "rot": [2, -3, -4]}, "spine": [-1, 1, 2], "chest": [-2, 2, 3],
    "neck": [2, -2, -4], "head": [-2, -3, 6],
    "upper_arm_R": [-36, -22, -18], "forearm_R": [-118, 0, 10], "hand_R": [-20, 0, 0],
    "upper_arm_L": [-4, 34, 6], "forearm_L": [-18, 0, 0], "hand_L": [6, 0, 0],
    "fingers_R": 0.85, "thumb_R": 0.7, "fingers_L": 0.38, "thumb_L": 0.3,
    "foot_L": {"loc": [0.012, -0.070, 0.0], "rot": [0, 0, -8]},
    "foot_R": {"loc": [-0.006, 0.040, 0.0], "rot": [0, 0, 6]},
    "knee_L": [0.02, -0.1, 0], "knee_R": [-0.02, -0.1, 0],
}


def idle_keys():
    breathe_in = merge(IDLE_BASE, {"chest": [-4, 2, 3], "spine": [-2, 1, 2], "hips": {"loc": [-0.018, 0, -0.008], "rot": [1, -3, -4]},
                                   "head": [-3, -3, 6], "upper_arm_L": [-5, 32, 6]})
    breathe_out = merge(IDLE_BASE, {"chest": [-1, 2, 3], "spine": [0, 1, 2], "hips": {"loc": [-0.020, 0, -0.016], "rot": [3, -3, -4]},
                                    "head": [-1, -3, 5], "upper_arm_L": [-3, 35, 6]})
    sway = merge(breathe_out, {"hips": {"loc": [-0.024, 0, -0.015], "rot": [3, -4, -5]}, "head": [-1, -4, 8]})
    return [{"t": 0, "pose": breathe_out}, {"t": 14, "pose": breathe_in}, {"t": 26, "pose": sway},
            {"t": 38, "pose": breathe_in}]


# ------------------------------------------------------------------------------------------------ walk
# 16 frames on twos (0.67 s for two steps, 3 steps a second). Stance is 10 frames and the planted foot
# stays inside the leg's reach: heel strike ahead, roll onto the ball behind, then lift.
WALK_SPEED = 1.25
WG = WALK_SPEED / FPS / math.sin(FACING)
_WC = -0.235
WALK_R = (
    [foot(_WC, 0.010, -16), foot(_WC + WG, 0.002, -6)]
    + [foot(_WC + i * WG, 0.0, 0) for i in range(2, 7)]
    + [foot_roll(_WC + i * WG + ANKLE_REST[1] - (ANKLE_REST[1] - BALL_REST[1]), h) for i, h in ((7, 12), (8, 24), (9, 38))]
    + [foot(0.17, 0.085, 36), foot(0.07, 0.115, 22), foot(-0.05, 0.100, 8), foot(-0.14, 0.070, -6),
       foot(-0.20, 0.040, -13), foot(-0.225, 0.020, -16)]
)
WALK_TOE = {8: [-18, 0, 0], 9: [-28, 0, 0]}


def walk_keys():
    keys = []
    for f in range(16):
        ph = f / 16.0 * 2 * math.pi
        bob = -0.030 - 0.012 * math.cos(2 * ph + 0.5)   # lowest at double support
        twist = 5 * math.cos(ph)
        body = {"hips": {"loc": [0.010 * math.sin(ph), 0, bob], "rot": [5, 2.5 * math.sin(ph), twist]},
                "spine": [2, 0, -twist * 0.4], "chest": [1, 0, -twist * 1.2], "neck": [-3, 0, twist * 0.3],
                "head": [-2, 0, twist * 0.4],
                "upper_arm_L": [-20 * math.cos(ph) - 2, 33, 4], "forearm_L": [-24 - 10 * max(0, math.cos(ph)), 0, 0],
                "upper_arm_R": [20 * math.cos(ph) - 2, -33, -4], "forearm_R": [-24 - 10 * max(0, -math.cos(ph)), 0, 0],
                "hand_L": [-4, 0, 0], "hand_R": [-4, 0, 0],
                "fingers_L": 0.42, "fingers_R": 0.42, "thumb_L": 0.32, "thumb_R": 0.32,
                "knee_L": [0.02, -0.1, 0], "knee_R": [-0.02, -0.1, 0]}
        fr = WALK_R[f]
        fl_src = WALK_R[(f + 8) % 16]
        spec = merge(body, {"foot_R": fr, "foot_L": {"loc": [0.0, fl_src["loc"][1], fl_src["loc"][2]], "rot": fl_src["rot"]}})
        if f in WALK_TOE:
            spec["toe_R"] = WALK_TOE[f]
        if (f + 8) % 16 in WALK_TOE:
            spec["toe_L"] = WALK_TOE[(f + 8) % 16]
        keys.append({"t": f, "pose": spec})
    return keys


# ------------------------------------------------------------------------------------------------ run start
def run_start_keys():
    # from idle she drops, throws her weight forward and her arms pump once before the cycle takes over
    k0 = merge(IDLE_BASE, {})
    k1 = merge(RUN_BODY[1], RUN_HANDS, {"hips": {"loc": [0, 0, -0.10], "rot": [24, 0, 2]}, "chest": [9, 0, -4],
                                         "head": [-14, 0, 2], "squash": [1.03, 1.03, 0.95],
                                         "foot_R": foot(-0.05, 0.0, 0), "foot_L": foot_roll(0.17 + ANKLE_REST[1] - 0.094, 30),
                                         "toe_L": [-26, 0, 0]})
    k2 = merge(mirror_x(RUN_BODY[4]), RUN_HANDS, {"hips": {"loc": [0, 0, -0.06], "rot": [22, 0, 2]},
                                                   "foot_R": foot_roll(0.12 + ANKLE_REST[1] - 0.094, 32), "toe_R": [-28, 0, 0],
                                                   "foot_L": foot(-0.20, 0.26, 26), "stretch": {"upper_arm_L": 1.06}})
    k3 = merge(run_keys()[0]["pose"], {})
    return [{"t": 0, "pose": k0, "ease": "in"}, {"t": 2, "pose": k1, "ease": "snap"},
            {"t": 5, "pose": k2, "ease": "smooth"}, {"t": 8, "pose": k3}]


# ------------------------------------------------------------------------------------------------ skid + turn
def skid_keys():
    # Ishia brakes late: front foot slams down ahead, she leans back, arms fly, the scarf keeps going
    # (engine side), then she spins through the camera and is facing the other way.
    brake = {"hips": {"loc": [0, 0.06, -0.12], "rot": [-12, 4, 8]}, "spine": [-8, 0, 4], "chest": [-6, 0, 10],
             "neck": [6, 0, 0], "head": [8, 4, 10],
             "upper_arm_L": [-70, -10, 10], "forearm_L": [-30, 0, 0], "upper_arm_R": [-40, -6, -20], "forearm_R": [-40, 0, 0],
             "fingers_L": 0.2, "fingers_R": 0.2, "thumb_L": 0.1, "thumb_R": 0.1,
             "foot_R": foot(-0.36, 0.0, -18), "foot_L": foot(0.10, 0.0, 10), "toe_L": [-14, 0, 0],
             "knee_L": [0.02, -0.1, 0], "knee_R": [-0.02, -0.1, 0], "squash": [1.03, 1.03, 0.96]}
    slide = merge(brake, {"hips": {"loc": [0, 0.08, -0.15], "rot": [-16, 6, 10]}, "head": [10, 6, 14],
                          "upper_arm_L": [-90, -18, 14], "upper_arm_R": [-55, -10, -26], "squash": [1.05, 1.05, 0.93],
                          "foot_R": foot(-0.40, 0.0, -24)})
    pivot = merge(STAND, {"hips": {"loc": [0, 0.0, -0.10], "rot": [10, 0, -4]}, "spine": [4, 0, -4], "chest": [6, 0, -6],
                          "neck": [-6, 0, -6], "head": [-6, 0, -12],
                          "upper_arm_L": [-34, 40, 6], "upper_arm_R": [-26, -40, -6], "forearm_L": [-84, 0, 0], "forearm_R": [-78, 0, 0],
                          "hand_L": [-10, 0, 0], "hand_R": [-10, 0, 0],
                          "fingers_L": 0.7, "fingers_R": 0.7, "thumb_L": 0.6, "thumb_R": 0.6,
                          "foot_R": foot_roll(-0.06 + ANKLE_REST[1] - 0.094, 20), "foot_L": foot(0.10, 0.10, 34),
                          "squash": [1.0, 1.0, 0.97], "yaw": -70})
    go = merge(run_keys()[1]["pose"], {"yaw": -140})
    return [{"t": 0, "pose": merge(run_keys()[0]["pose"], {}), "ease": "snap"},
            {"t": 2, "pose": brake, "ease": "smooth"}, {"t": 6, "pose": slide, "ease": "in"},
            {"t": 8, "pose": merge(slide, {"yaw": -25, "upper_arm_L": [-50, 30, 8], "forearm_L": [-86, 0, 0],
                                           "upper_arm_R": [-30, -32, -8], "forearm_R": [-88, 0, 0], "head": [0, 0, -10]}), "ease": "smooth"},
            {"t": 10, "pose": pivot, "ease": "out"}, {"t": 13, "pose": go}]


# ------------------------------------------------------------------------------------------------ jump
CROUCH = {"hips": {"loc": [0, 0.02, -0.15], "rot": [22, 0, 0]}, "spine": [8, 0, 0], "chest": [8, 0, 0],
          "neck": [-12, 0, 0], "head": [-10, 0, 0],
          "upper_arm_L": [38, 26, 0], "forearm_L": [-30, 0, 0], "upper_arm_R": [44, -26, 0], "forearm_R": [-26, 0, 0],
          "hand_L": [20, 0, 0], "hand_R": [20, 0, 0], "fingers_L": 0.5, "fingers_R": 0.5,
          "foot_L": foot(0.02, 0.0, 0), "foot_R": foot(-0.04, 0.0, 0),
          "knee_L": [0.03, -0.1, 0], "knee_R": [-0.03, -0.1, 0], "squash": [1.05, 1.05, 0.92]}
TAKEOFF = {"hips": {"loc": [0, -0.01, 0.06], "rot": [6, 0, 0]}, "spine": [2, 0, 0], "chest": [-4, 0, 0],
           "neck": [-6, 0, 0], "head": [-10, 0, 0],
           "upper_arm_L": [-150, 14, 0], "forearm_L": [-20, 0, 0], "upper_arm_R": [-138, -14, 0], "forearm_R": [-26, 0, 0],
           "hand_L": [-10, 0, 0], "hand_R": [-10, 0, 0], "fingers_L": 0.3, "fingers_R": 0.3,
           "foot_L": foot(0.10, 0.10, 52), "foot_R": foot(0.04, 0.06, 44), "toe_L": [-10, 0, 0], "toe_R": [-10, 0, 0],
           "squash": [0.94, 0.94, 1.09], "stretch": {"upper_arm_L": 1.06, "upper_arm_R": 1.06}}
RISE = merge(TAKEOFF, {"hips": {"loc": [0, -0.01, 0.04], "rot": [4, 0, 0]}, "chest": [-6, 0, 0],
                        "upper_arm_L": [-128, 18, 0], "upper_arm_R": [-118, -18, 0],
                        "foot_L": foot(0.04, 0.20, 40), "foot_R": foot(-0.06, 0.12, 30), "squash": [0.97, 0.97, 1.05],
                        "stretch": {}})
APEX = {"hips": {"loc": [0, 0.0, 0.10], "rot": [10, 0, 0]}, "spine": [4, 0, 0], "chest": [0, 0, 0],
        "neck": [-6, 0, 0], "head": [-12, 0, 0],
        "upper_arm_L": [-70, -16, 10], "forearm_L": [-40, 0, 0], "upper_arm_R": [-60, 16, -10], "forearm_R": [-44, 0, 0],
        "fingers_L": 0.25, "fingers_R": 0.25, "thumb_L": 0.2, "thumb_R": 0.2,
        "foot_L": foot(0.10, 0.36, 50), "foot_R": foot(-0.12, 0.30, 24),
        "knee_L": [0.03, -0.12, 0.05], "knee_R": [-0.03, -0.12, 0.05], "squash": [1.0, 1.0, 1.0]}
FALL = {"hips": {"loc": [0, 0.0, 0.05], "rot": [-2, 0, 0]}, "spine": [-2, 0, 0], "chest": [-5, 0, 0],
        "neck": [2, 0, 0], "head": [-10, 0, 0],
        "upper_arm_L": [-60, -40, 14], "forearm_L": [-46, 0, 0], "upper_arm_R": [-35, 46, -14], "forearm_R": [-38, 0, 0],
        "hand_L": [-14, 0, 0], "hand_R": [-10, 0, 0],
        "fingers_L": 0.2, "fingers_R": 0.2, "thumb_L": 0.15, "thumb_R": 0.15,
        "foot_L": foot(0.10, 0.20, 34), "foot_R": foot(-0.12, 0.05, -10),
        "knee_L": [0.03, -0.12, 0], "knee_R": [-0.03, -0.12, 0], "squash": [0.98, 0.98, 1.03]}
LAND = merge(CROUCH, {"hips": {"loc": [0, 0.03, -0.19], "rot": [26, 0, 0]}, "head": [-4, 0, 0],
                      "upper_arm_L": [-30, 20, 0], "forearm_L": [-50, 0, 0], "upper_arm_R": [-20, -20, 0], "forearm_R": [-56, 0, 0],
                      "foot_L": foot(0.04, 0.0, 0), "foot_R": foot(-0.06, 0.0, 0), "squash": [1.09, 1.09, 0.86]})
BOUNCE = merge(IDLE_BASE, {"hips": {"loc": [-0.01, 0, 0.012], "rot": [0, -2, -3]}, "head": [-6, -2, 4],
                           "upper_arm_L": [-10, 20, 6], "forearm_L": [-30, 0, 0], "squash": [0.97, 0.97, 1.04]})


ANIMS = {
    "stand": {"length": 1, "keys": [{"t": 0, "pose": STAND}], "exposures": [[0, 1]]},
    "idle": {"length": 48, "loop": True, "keys": idle_keys(), "exposures": "twos", "pony_lift": 0.0},
    "walk": {"length": 16, "loop": True, "keys": walk_keys(), "exposures": "twos", "speed": WALK_SPEED,
             "travel": [WALK_SPEED / FPS] * 16, "pony_lift": 4.0, "satchel_lean": 4.0,
             "planted": {str(f): ["R"] for f in range(0, 8, 2)} | {str(f): ["L"] for f in range(8, 16, 2)}},
    "run_start": {"length": 8, "keys": run_start_keys(), "exposures": "ones",
                  "travel": [0, 0.05, 0.12, 0.18, 0.22, 0.25, 0.27, 0.28], "pony_lift": 12.0, "satchel_lean": 10.0},
    "run": {"length": 12, "loop": True, "keys": run_keys(), "exposures": "ones",
            "speed": RUN_SPEED, "travel": [RUN_SPEED / FPS] * 12, "pony_lift": 22.0, "satchel_lean": 18.0,
            "planted": {"0": ["R"], "1": ["R"], "2": ["R_ball"], "6": ["L"], "7": ["L"], "8": ["L_ball"]}},
    "skid": {"length": 14, "keys": skid_keys(), "exposures": [[0, 1], [1, 1], [2, 2], [4, 2], [6, 2], [8, 1], [9, 1], [10, 2], [12, 2]],
             "travel": [0.28, 0.24, 0.2, 0.16, 0.12, 0.08, 0.05, 0.02, 0, 0, -0.03, -0.08, -0.14, -0.2],
             "pony_lift": 10.0, "satchel_lean": -14.0},
    "jump_anticip": {"length": 2, "keys": [{"t": 0, "pose": merge(IDLE_BASE, {"squash": [1.02, 1.02, 0.97]})}, {"t": 1, "pose": CROUCH}],
                     "exposures": "ones", "pony_lift": 0.0},
    "jump_takeoff": {"length": 3, "keys": [{"t": 0, "pose": CROUCH, "ease": "snap"}, {"t": 2, "pose": TAKEOFF}],
                     "exposures": "ones", "travel": [0, 0, 0], "pony_lift": -20.0},
    "jump_rise": {"length": 4, "loop": True, "keys": [{"t": 0, "pose": RISE}, {"t": 2, "pose": merge(RISE, {"chest": [-8, 0, 0], "upper_arm_L": [-132, 20, 0]})}],
                  "exposures": "twos", "pony_lift": -18.0},
    "jump_apex": {"length": 6, "keys": [{"t": 0, "pose": RISE, "ease": "out"}, {"t": 3, "pose": APEX}, {"t": 5, "pose": merge(APEX, {"head": [-10, 0, 3]})}],
                  "exposures": [[0, 1], [1, 2], [3, 3]], "pony_lift": 10.0},
    "fall": {"length": 4, "loop": True, "keys": [{"t": 0, "pose": FALL}, {"t": 2, "pose": merge(FALL, {"upper_arm_L": [-66, -46, 16], "upper_arm_R": [-30, 52, -12], "foot_L": foot(0.12, 0.23, 38)})}],
             "exposures": "twos", "pony_lift": 34.0},
    "land": {"length": 10, "keys": [{"t": 0, "pose": FALL, "ease": "snap"}, {"t": 1, "pose": LAND, "ease": "out"},
                                    {"t": 4, "pose": BOUNCE, "ease": "smooth"}, {"t": 9, "pose": IDLE_BASE}],
             "exposures": [[0, 1], [1, 2], [3, 1], [4, 2], [6, 2], [8, 2]], "pony_lift": 0.0},
}


# ================================================================================================ v2 (21 Nov)
# Owner playtest: the run read as hopping and the jump as being flung into the air. Root causes, measured:
#   * run: 0.5 s cycles at 6.8 m/s made 1.7 m steps (three leg lengths for a 0.55 m leg), so two thirds of
#     every step was flight, plus whole-body squash; the arms kept a ~100 deg elbow, so each hand moved only
#     0.18 m in front of the chest;
#   * jump: the first drawing threw both arms straight overhead with no visible leg push.
# v2: a quicker, grounded run (0.40 s cycle, ~45% ground contact, ~3.5 cm bob, no squash) whose elbows open
# on the backswing (hand behind the hip) and close on the forward swing (fist at the chin); ground-locked
# analytic feet (tools/anim/locomotion.py) drawn densely so the game picks drawings by distance travelled;
# standing and running jumps indexed by vertical speed, with a real push-off; a run stop; and a crouch.
import locomotion as _loco  # noqa: E402

if _DIMS.exists():
    BODY = _loco.Body(_json.loads(_DIMS.read_text()))
else:  # pragma: no cover
    BODY = _loco.Body({"ankle_L": ANKLE_REST, "ball_L": BALL_REST, "heel_L": (ANKLE_REST[0], 0.115, 0.0)})

RUN_HANDS_V2 = {"fingers_L": 0.72, "fingers_R": 0.72, "thumb_L": 0.55, "thumb_R": 0.55,
                "knee_L": [0.03, -0.10, 0.02], "knee_R": [-0.03, -0.10, 0.02]}

# Half a cycle, right foot planted, left arm forward. Times are timeline units (12 per cycle).
#   0 contact, 1.2 mid-stance (lowest, arms at their extremes), 2.7 toe-off, 4.3 mid-flight (highest).
RUN_BODY_V2 = [
    # Reference-driven (21 Nov): lean from the ankles as ONE mass (pelvis carried ~5 cm ahead of the feet and
    # tipped forward, little extra bend at the waist), head steady and level; pelvis drops on the swing side
    # during stance (obliquity, hips y); thorax counter-rotates against the pelvis; trunk extends at push-off.
    (0.0, {"hips": {"loc": [0, -0.020, -0.056], "rot": [21, 3, 7]}, "spine": [2, -1, -4], "chest": [2, -1, -12],
           "neck": [-10, 0, 4], "head": [-13, 0, 7], "clavicle_L": [0, 0, -9], "clavicle_R": [0, 0, -7],
           "upper_arm_L": [-68, 25, 6], "forearm_L": [-100, 0, 0], "hand_L": [-12, 0, 0],
           "upper_arm_R": [66, -25, -6], "forearm_R": [-86, 0, 0], "hand_R": [10, 0, 0]}),
    (1.2, {"hips": {"loc": [0, -0.020, -0.073], "rot": [22, 5, 3]}, "spine": [3, -1, -3], "chest": [3, -2, -8],
           "neck": [-10, 0, 3], "head": [-14, 1, 5], "clavicle_L": [0, 0, -11], "clavicle_R": [0, 0, -9],
           "upper_arm_L": [-74, 25, 6], "forearm_L": [-98, 0, 0], "hand_L": [-12, 0, 0],
           "upper_arm_R": [72, -25, -6], "forearm_R": [-82, 0, 0], "hand_R": [12, 0, 0]}),
    (2.7, {"hips": {"loc": [0, -0.022, -0.048], "rot": [21, 1, -1]}, "spine": [1, 0, -1], "chest": [-1, 0, -2],
           "neck": [-9, 0, 1], "head": [-12, 0, 1], "clavicle_L": [0, 0, -4], "clavicle_R": [0, 0, -3],
           "upper_arm_L": [-38, 26, 3], "forearm_L": [-100, 0, 0], "hand_L": [-4, 0, 0],
           "upper_arm_R": [36, -26, -3], "forearm_R": [-90, 0, 0], "hand_R": [4, 0, 0]}),
    (4.3, {"hips": {"loc": [0, -0.020, -0.036], "rot": [20, -1, -6]}, "spine": [2, 0, 2], "chest": [2, 0, 8],
           "neck": [-9, 0, -2], "head": [-12, 0, -5], "clavicle_L": [0, 0, 6], "clavicle_R": [0, 0, 5],
           "upper_arm_L": [30, 26, -4], "forearm_L": [-88, 0, 0], "hand_L": [8, 0, 0],
           "upper_arm_R": [-34, -26, 4], "forearm_R": [-102, 0, 0], "hand_R": [-8, 0, 0]}),
]
# Repair (22 Nov): arm arcs set against the side-on study of the Quaternius CC0 sprint loop (KinemIQ sprint_loop.glb,
# captures/repair/references/side/sprint_loop): the forward hand drives to chin height ~0.5 m ahead of the pelvis
# (0.25-0.38 s) and the rear elbow clears the back at mid-stance (0.29-0.38 s), elbows near 90 deg. With the arm
# weights repaired (tools/blender/weight_cleanup.py) the hands now leave the tunic instead of dragging it.
RUN_SWING_V2 = [(3.4, 0.31, 0.15, 64), (4.4, 0.22, 0.28, 70), (5.6, 0.04, 0.32, 50), (7.0, -0.16, 0.26, 22),
                (8.4, -0.27, 0.14, 0), (9.8, -0.29, 0.065, -8), (11.0, -0.25, 0.025, -9)]


def cycle_keys(half_body, extra):
    """Full-cycle body keys from the first half: the second half is the mirror, half a cycle later."""
    keys = []
    for t, pose in half_body:
        keys.append({"t": t, "pose": merge(pose, extra)})
    for t, pose in half_body:
        keys.append({"t": t + _loco.LENGTH / 2, "pose": merge(mirror_x(pose), extra)})
    return keys


def make_cycle(body, speed, cycle_s, contact_y, t_off, swing, half_body, extra, drawings, **gait_kw):
    g = _loco.Gait(body, speed, cycle_s, FACING, contact_y, t_off, swing, **gait_kw)
    return {"length": int(_loco.LENGTH), "loop": True, "keys": cycle_keys(half_body, extra), "drawings": drawings,
            "foot_fn": g.feet, "speed": speed, "stride_m": g.stride_m, "cycle_s": cycle_s, "index": "distance"}


def make_run(body, cycle_s=0.36, contact_y=-0.22, t_off=2.6, swing=RUN_SWING_V2, half_body=RUN_BODY_V2,
             drawings=22, toe_off=50.0, **kw):
    # Ishia, measured by tools/qa/motion_gate.py: at 0.40 s her toe-off foot left her reach and the solver
    # yanked the pelvis down 6 cm for two drawings (bounce 0.19 L, a hop). 0.36 s strides plus a sprinter's
    # 50 deg push keep the foot in reach: bounce ~0.07 L, no pop.
    kw.setdefault("toe_off", toe_off)
    a = make_cycle(body, RUN_SPEED, cycle_s, contact_y, t_off, swing, half_body, RUN_HANDS_V2, drawings, **kw)
    a.update(pony_lift=18.0, satchel_lean=12.0)
    return a


def walk_half_body(arm=20.0, lean=5.0):
    """Walk body over half a cycle (right foot planted from 0): pelvis twist, counter-swinging arms."""
    out = []
    for t in (0.0, 1.5, 3.0, 4.5):
        ph = t / _loco.LENGTH * 2 * math.pi
        bob = -0.022 - 0.012 * math.cos(2 * ph)          # lowest just after contact, highest at passing
        twist = 5 * math.cos(ph)
        out.append((t, {"hips": {"loc": [0.010 * math.sin(ph), 0, bob], "rot": [lean, 2.5 * math.sin(ph), twist]},
                        "spine": [2, 0, -twist * 0.4], "chest": [1, 0, -twist * 1.2], "neck": [-3, 0, twist * 0.3],
                        "head": [-2, 0, twist * 0.4],
                        "upper_arm_L": [-arm * math.cos(ph) - 2, 33, 4], "forearm_L": [-24 - 10 * max(0, math.cos(ph)), 0, 0],
                        "upper_arm_R": [arm * math.cos(ph) - 2, -33, -4], "forearm_R": [-24 - 10 * max(0, -math.cos(ph)), 0, 0],
                        "hand_L": [-4, 0, 0], "hand_R": [-4, 0, 0]}))
    return out


WALK_EXTRA = {"fingers_L": 0.42, "fingers_R": 0.42, "thumb_L": 0.32, "thumb_R": 0.32,
              "knee_L": [0.02, -0.1, 0], "knee_R": [-0.02, -0.1, 0]}
WALK_SWING_V2 = [(8.2, 0.20, 0.07, 34), (9.4, 0.07, 0.11, 18), (10.6, -0.10, 0.085, 2), (11.4, -0.17, 0.04, -10)]


def make_walk(body, cycle_s=0.64, contact_y=-0.20, half_body=None, drawings=16):
    a = make_cycle(body, WALK_SPEED, cycle_s, contact_y, 7.2, WALK_SWING_V2, half_body or walk_half_body(), WALK_EXTRA,
                   drawings, strike=-14.0, toe_off=36.0, t_flat=1.2, t_roll=4.6)
    a.update(pony_lift=4.0, satchel_lean=4.0)
    return a


# ------------------------------------------------------------------------------------------------ crouch
def crouch_pose(depth=0.37, lean=40.0):
    """Tucked down, weight over the feet, eyes up and ahead, hands ready by the knees. Deep enough that the
    silhouette passes under a 1.0 m beam (motion gate: crouch_clearance).
    Repair (22 Nov, audit + motion steer): the old pose pitched the PELVIS itself `lean` degrees and sat it 5 cm behind the
    feet, which swung the seat out behind the heels (the jutting rear of crouch drawing 2). The lean now comes from the
    spine and chest over a near-neutral pelvis carried over the feet, the knees travel forward over the toes and the
    ankles flex, as in a balanced squat (KinemIQ crouch idle and 100STYLE crouched walk, side view)."""
    pelvis = min(lean, 16.0)
    trunk = lean - pelvis                  # the rest of the forward lean, up the spine
    return {"hips": {"loc": [0, -0.03, -depth], "rot": [pelvis, 0, 2]}, "spine": [6 + 0.55 * trunk, 0, 0], "chest": [6 + 0.45 * trunk, 0, -2],
            "neck": [-24, 0, 0], "head": [-28 - 0.2 * trunk, 0, 2],
            "upper_arm_L": [-44, 30, 6], "forearm_L": [-58, 0, 0], "hand_L": [10, 0, 0],
            "upper_arm_R": [-34, -30, -6], "forearm_R": [-62, 0, 0], "hand_R": [10, 0, 0],
            "fingers_L": 0.45, "fingers_R": 0.45, "thumb_L": 0.35, "thumb_R": 0.35,
            "foot_L": {"loc": [0.0, -0.10, 0.0], "rot": [0, 0, -6]},
            "foot_R": roll_ball_pose(0.10, 24),
            "toe_R": [-20, 0, 0], "knee_L": [0.05, -0.30, 0], "knee_R": [-0.05, -0.30, 0]}


def roll_ball_pose(ball_shift_y, heel_deg, body=None):
    b = body or BODY
    return _loco.roll_about(b, b.ball, heel_deg, ball_shift_y)


CROUCH_SWING = [(8.4, 0.22, 0.08, 30), (9.6, 0.05, 0.12, 12), (10.8, -0.13, 0.085, -2), (11.5, -0.20, 0.04, -8)]


def crouch_walk_half(depth=0.37, lean=40.0):
    base = crouch_pose(depth, lean)
    out = []
    for t in (0.0, 1.5, 3.0, 4.5):
        ph = t / _loco.LENGTH * 2 * math.pi
        p = {k: v for k, v in base.items() if not k.startswith(("foot_", "toe_"))}
        p["hips"] = {"loc": [0.008 * math.sin(ph), -0.03, -depth - 0.012 * math.cos(2 * ph)], "rot": [base["hips"]["rot"][0], 2 * math.sin(ph), 5 * math.cos(ph)]}
        p["chest"] = [base["chest"][0] - 2, 0, -6 * math.cos(ph)]
        p["upper_arm_L"] = [-38 - 14 * math.cos(ph), 30, 6]
        p["upper_arm_R"] = [-30 + 14 * math.cos(ph), -30, -6]
        out.append((t, p))
    return out


def make_crouch_set(body, depth=0.37, walk_cycle_s=0.66, contact_y=-0.24, idle_pose=None, lean=40.0):
    cp = crouch_pose(depth, lean)
    cp["foot_R"] = roll_ball_pose(0.12, 20, body)
    ip = idle_pose or IDLE_BASE
    mid = blend(ip, cp, 0.6)
    enter = {"length": 4, "keys": [{"t": 0, "pose": ip, "ease": "in"}, {"t": 1.5, "pose": mid, "ease": "out"},
                                   {"t": 3, "pose": merge(cp, {"hips": {"loc": [0, -0.03, -depth - 0.02], "rot": [cp["hips"]["rot"][0] + 1, 0, 2]}}), "ease": "out"}],
             "exposures": "ones", "pony_lift": 6.0}
    breathe = merge(cp, {"chest": [cp["chest"][0] - 1, 0, -2], "hips": {"loc": [0, -0.03, -depth + 0.006], "rot": [cp["hips"]["rot"][0] - 1, 0, 2]}, "head": [cp["head"][0] - 1, 0, 3]})
    idle = {"length": 48, "loop": True, "keys": [{"t": 0, "pose": cp}, {"t": 24, "pose": breathe}],
            "exposures": [[f, 6] for f in range(0, 48, 6)], "pony_lift": 2.0}
    walk = make_cycle(body, 1.6, walk_cycle_s, contact_y, 7.4, CROUCH_SWING, crouch_walk_half(depth, lean),
                      {"knee_L": [0.05, -0.30, 0], "knee_R": [-0.05, -0.30, 0]}, 16,
                      strike=-10.0, toe_off=30.0, t_flat=0.9, t_roll=5.0)
    walk.update(pony_lift=5.0, satchel_lean=3.0)
    return {"crouch": enter, "crouch_idle": idle, "crouch_walk": walk}


# ------------------------------------------------------------------------------------------------ air
# Velocity-indexed: the game maps vertical speed to a position s on a 0..12 scale (0 = leaving the ground,
# 6 = apex, 12 = falling fast) and shows the nearest drawing. The first drawing is the push: legs still
# extending, toes leaving the ground, so the eye sees the jump come from the legs.
AIR_SAMPLES = [0.0, 0.9, 2.0, 3.4, 4.8, 6.0, 7.2, 8.6, 10.0, 12.0]

STAND_PUSH = {"hips": {"loc": [0, 0, 0.035], "rot": [8, 0, 0]}, "spine": [2, 0, 0], "chest": [-6, 0, 0],
              "neck": [-4, 0, 0], "head": [-8, 0, 0],
              "upper_arm_L": [-112, 24, 6], "forearm_L": [-24, 0, 0], "hand_L": [-8, 0, 0],
              "upper_arm_R": [-104, -24, -6], "forearm_R": [-28, 0, 0], "hand_R": [-8, 0, 0],
              "fingers_L": 0.35, "fingers_R": 0.35, "thumb_L": 0.25, "thumb_R": 0.25,
              "foot_L": None, "foot_R": None, "toe_L": [-8, 0, 0], "toe_R": [-8, 0, 0],
              "knee_L": [0.03, -0.10, 0], "knee_R": [-0.03, -0.10, 0]}
STAND_RISE = merge(STAND_PUSH, {"hips": {"loc": [0, 0, 0.05], "rot": [9, 0, 0]}, "chest": [-4, 0, 0], "head": [-8, 0, 0],
                                "upper_arm_L": [-120, 22, 6], "forearm_L": [-22, 0, 0], "upper_arm_R": [-112, -22, -6], "forearm_R": [-26, 0, 0],
                                "foot_L": {"loc": [0, -0.01, 0.12], "rot": [40, 0, 0]}, "foot_R": {"loc": [0, 0.04, 0.10], "rot": [44, 0, 0]},
                                "toe_L": [0, 0, 0], "toe_R": [0, 0, 0]})
STAND_KNEES = merge(STAND_RISE, {"hips": {"loc": [0, 0, 0.07], "rot": [12, 0, 0]}, "chest": [2, 0, 0], "head": [-9, 0, 0],
                                 "upper_arm_L": [-98, 22, 8], "forearm_L": [-40, 0, 0], "upper_arm_R": [-90, -22, -8], "forearm_R": [-44, 0, 0],
                                 "foot_L": {"loc": [0, -0.05, 0.25], "rot": [26, 0, 0]}, "foot_R": {"loc": [0, -0.01, 0.22], "rot": [30, 0, 0]},
                                 "knee_L": [0.04, -0.14, 0.04], "knee_R": [-0.04, -0.14, 0.04]})
STAND_TUCK = merge(STAND_KNEES, {"hips": {"loc": [0, 0, 0.10], "rot": [16, 0, 0]}, "spine": [5, 0, 0], "chest": [8, 0, 0],
                                 "neck": [-8, 0, 0], "head": [-12, 0, 0],
                                 "upper_arm_L": [-66, 26, 10], "forearm_L": [-58, 0, 0], "upper_arm_R": [-60, -26, -10], "forearm_R": [-62, 0, 0],
                                 "foot_L": {"loc": [0, -0.07, 0.36], "rot": [14, 0, 0]}, "foot_R": {"loc": [0, -0.03, 0.33], "rot": [18, 0, 0]},
                                 "knee_L": [0.05, -0.16, 0.06], "knee_R": [-0.05, -0.16, 0.06]})
STAND_OPEN = merge(STAND_TUCK, {"hips": {"loc": [0, 0, 0.08], "rot": [10, 0, 0]}, "chest": [2, 0, 0], "head": [-9, 0, 0],
                                "upper_arm_L": [-46, 8, 14], "forearm_L": [-46, 0, 0], "upper_arm_R": [-40, -8, -14], "forearm_R": [-48, 0, 0],
                                "foot_L": {"loc": [0, -0.07, 0.24], "rot": [6, 0, 0]}, "foot_R": {"loc": [0, -0.02, 0.21], "rot": [10, 0, 0]}})
STAND_REACH = merge(STAND_OPEN, {"hips": {"loc": [0, 0, 0.04], "rot": [4, 0, 0]}, "spine": [0, 0, 0], "chest": [-3, 0, 0],
                                 "neck": [0, 0, 0], "head": [-8, 0, 0],
                                 "upper_arm_L": [-30, -6, 18], "forearm_L": [-36, 0, 0], "upper_arm_R": [-24, 6, -18], "forearm_R": [-38, 0, 0],
                                 "fingers_L": 0.2, "fingers_R": 0.2, "thumb_L": 0.15, "thumb_R": 0.15,
                                 "foot_L": {"loc": [0, -0.08, 0.10], "rot": [8, 0, 0]}, "foot_R": {"loc": [0, 0.02, 0.07], "rot": [12, 0, 0]},
                                 "knee_L": [0.03, -0.12, 0.02], "knee_R": [-0.03, -0.12, 0.02]})
STAND_LAND_READY = merge(STAND_REACH, {"foot_L": {"loc": [0, -0.09, 0.04], "rot": [10, 0, 0]},
                                       "foot_R": {"loc": [0, 0.03, 0.03], "rot": [14, 0, 0]}, "chest": [-4, 0, 0]})

RUN_PUSH = {"hips": {"loc": [0, 0, 0.02], "rot": [18, 0, 4]}, "spine": [5, 0, -2], "chest": [6, 0, -6],
            "neck": [-10, 0, 2], "head": [-12, 0, 4],
            "upper_arm_R": [-84, -26, -4], "forearm_R": [-82, 0, 0], "hand_R": [-8, 0, 0],
            "upper_arm_L": [52, 26, 4], "forearm_L": [-48, 0, 0], "hand_L": [8, 0, 0],
            "fingers_L": 0.6, "fingers_R": 0.6, "thumb_L": 0.45, "thumb_R": 0.45,
            "foot_R": None, "toe_R": [-20, 0, 0],
            "foot_L": {"loc": [0, -0.18, 0.32], "rot": [28, 0, 0]},
            "knee_L": [0.04, -0.14, 0.04], "knee_R": [-0.03, -0.10, 0.02]}
RUN_HITCH = merge(RUN_PUSH, {"hips": {"loc": [0, 0, 0.05], "rot": [17, 0, 2]}, "chest": [5, 0, -3],
                             "upper_arm_R": [-92, -26, -4], "forearm_R": [-78, 0, 0], "upper_arm_L": [40, 26, 4], "forearm_L": [-56, 0, 0],
                             "foot_R": {"loc": [0, 0.30, 0.20], "rot": [70, 0, 0]}, "toe_R": [0, 0, 0],
                             "foot_L": {"loc": [0, -0.20, 0.37], "rot": [26, 0, 0]}})
RUN_FOLD = merge(RUN_HITCH, {"hips": {"loc": [0, 0, 0.08], "rot": [16, 0, 0]}, "chest": [6, 0, 0],
                             "upper_arm_R": [-70, -32, -6], "forearm_R": [-80, 0, 0], "upper_arm_L": [-10, 30, 4], "forearm_L": [-76, 0, 0],
                             "foot_R": {"loc": [0, 0.14, 0.34], "rot": [56, 0, 0]}, "foot_L": {"loc": [0, -0.17, 0.37], "rot": [24, 0, 0]}})
RUN_APEX = merge(RUN_FOLD, {"hips": {"loc": [0, 0, 0.10], "rot": [15, 0, 0]}, "chest": [6, 0, 0], "head": [-11, 0, 0],
                            "upper_arm_R": [-62, -38, -8], "forearm_R": [-76, 0, 0], "upper_arm_L": [-44, 36, 8], "forearm_L": [-74, 0, 0],
                            "foot_R": {"loc": [0, -0.02, 0.37], "rot": [34, 0, 0]}, "foot_L": {"loc": [0, -0.13, 0.39], "rot": [20, 0, 0]}})
RUN_EXTEND = merge(RUN_APEX, {"hips": {"loc": [0, 0, 0.07], "rot": [10, 0, 0]}, "chest": [2, 0, 0], "head": [-9, 0, 0],
                              "upper_arm_R": [-40, -10, -14], "forearm_R": [-50, 0, 0], "upper_arm_L": [-26, 10, 14], "forearm_L": [-48, 0, 0],
                              "foot_R": {"loc": [0, 0.06, 0.22], "rot": [22, 0, 0]}, "foot_L": {"loc": [0, -0.20, 0.20], "rot": [4, 0, 0]}})
RUN_REACH = merge(RUN_EXTEND, {"hips": {"loc": [0, 0, 0.03], "rot": [6, 0, 0]}, "chest": [-2, 0, 0],
                               "upper_arm_R": [-26, 4, -18], "forearm_R": [-38, 0, 0], "upper_arm_L": [-16, -4, 18], "forearm_L": [-36, 0, 0],
                               "foot_R": {"loc": [0, 0.08, 0.10], "rot": [16, 0, 0]}, "foot_L": {"loc": [0, -0.24, 0.07], "rot": [-4, 0, 0]}})
RUN_LAND_READY = merge(RUN_REACH, {"foot_L": {"loc": [0, -0.25, 0.03], "rot": [-6, 0, 0]}, "foot_R": {"loc": [0, 0.08, 0.06], "rot": [18, 0, 0]}})


def _push_feet(pose, body, both=True):
    """Fill the push drawing's feet: toes still on the ground line, heels up, legs extending."""
    p = dict(pose)
    if both:
        p["foot_L"] = _loco.roll_about(body, body.ball, 58, -0.01, 0.0)
        p["foot_R"] = _loco.roll_about(body, body.ball, 62, 0.04, 0.0)
    else:
        p["foot_R"] = _loco.roll_about(body, body.ball, 64, 0.26, 0.0)
    return p


def make_air(body, stand=True):
    if stand:
        poses = [_push_feet(STAND_PUSH, body), STAND_RISE, STAND_KNEES, STAND_TUCK, STAND_OPEN, STAND_REACH, STAND_LAND_READY]
    else:
        poses = [_push_feet(RUN_PUSH, body, both=False), RUN_HITCH, RUN_FOLD, RUN_APEX, RUN_EXTEND, RUN_REACH, RUN_LAND_READY]
    times = [0.0, 1.6, 3.6, 6.0, 8.2, 10.4, 12.0]
    keys = [{"t": t, "pose": p, "ease": "smooth"} for t, p in zip(times, poses)]
    return {"length": 12, "keys": keys, "samples": AIR_SAMPLES, "holds": [1] * len(AIR_SAMPLES), "index": "air",
            "pony_lift": -10.0 if stand else 8.0, "satchel_lean": 0.0}


# ------------------------------------------------------------------------------------------------ run stop
def make_run_stop(body, idle_pose=None):
    ip = idle_pose or IDLE_BASE
    flight = merge(RUN_BODY_V2[3][1], RUN_HANDS_V2, {"foot_R": {"loc": [0, 0.20, 0.30], "rot": [60, 0, 0]},
                                                      "foot_L": {"loc": [0, -0.30, 0.07], "rot": [-8, 0, 0]}})
    brake = merge(RUN_HANDS_V2, {"hips": {"loc": [0, 0.03, -0.09], "rot": [4, 0, 4]}, "spine": [0, 0, -2], "chest": [-2, 0, -4],
                                 "neck": [-4, 0, 2], "head": [-4, 0, 2],
                                 "upper_arm_L": [-44, 30, 6], "forearm_L": [-74, 0, 0], "upper_arm_R": [-30, -30, -6], "forearm_R": [-64, 0, 0],
                                 "foot_L": _loco.roll_about(body, body.heel, -10, -0.27), "foot_R": _loco.roll_about(body, body.ball, 34, 0.20),
                                 "toe_R": [-26, 0, 0]})
    over = merge(brake, {"hips": {"loc": [0, 0.0, -0.07], "rot": [13, 0, 2]}, "spine": [4, 0, 0], "chest": [10, 0, -2],
                         "neck": [-8, 0, 0], "head": [-10, 0, 2],
                         "upper_arm_L": [-56, 32, 6], "forearm_L": [-70, 0, 0], "upper_arm_R": [-46, -32, -6], "forearm_R": [-64, 0, 0],
                         "foot_L": {"loc": [0, -0.21, 0.0], "rot": [0, 0, 0]}, "foot_R": {"loc": [0, -0.05, 0.06], "rot": [10, 0, 0]},
                         "toe_R": [0, 0, 0]})
    settle = merge(blend(over, ip, 0.55), {"foot_L": {"loc": [0.0, -0.12, 0.0], "rot": [0, 0, -6]},
                                            "foot_R": {"loc": [0.0, 0.02, 0.0], "rot": [0, 0, 4]}})
    keys = [{"t": 0, "pose": flight, "ease": "snap"}, {"t": 2, "pose": brake, "ease": "out"}, {"t": 5, "pose": over, "ease": "smooth"},
            {"t": 8, "pose": settle, "ease": "smooth"}, {"t": 12, "pose": ip}]
    return {"length": 12, "keys": keys, "exposures": [[0, 1], [1, 1], [2, 1], [3, 1], [4, 1], [5, 1], [6, 2], [8, 2], [10, 2]],
            "pony_lift": 6.0, "satchel_lean": -8.0}


# land: starts from the new reaching legs, absorbs with the knees (little squash), bounces lightly (Ishia)
LAND_V2 = merge(LAND, {"squash": [1.03, 1.03, 0.95]})
BOUNCE_V2 = merge(BOUNCE, {"squash": [1.0, 1.0, 1.01]})

ANIMS["run"] = make_run(BODY)
ANIMS["walk"] = make_walk(BODY)
ANIMS["jump_stand"] = make_air(BODY, stand=True)
ANIMS["jump_run"] = make_air(BODY, stand=False)
ANIMS["run_stop"] = make_run_stop(BODY)
ANIMS.update(make_crouch_set(BODY))
ANIMS["land"] = {"length": 10, "keys": [{"t": 0, "pose": STAND_LAND_READY, "ease": "snap"}, {"t": 1, "pose": LAND_V2, "ease": "out"},
                                        {"t": 4, "pose": BOUNCE_V2, "ease": "smooth"}, {"t": 9, "pose": IDLE_BASE}],
                 "exposures": [[0, 1], [1, 2], [3, 1], [4, 2], [6, 2], [8, 2]], "pony_lift": 0.0}
for _old in ("jump_takeoff", "jump_rise", "jump_apex", "fall", "jump_anticip", "run_start"):
    ANIMS.pop(_old, None)

# ------------------------------------------------------------------------------------------------ wall contact (WS3)
import wall as _wall  # noqa: E402
ANIMS.update(_wall.make_wall(sys.modules[__name__], BODY, "ishia", IDLE_BASE))

# ================================================================================================ v3 (26 Nov 2026)
# Owner overhaul: never run, a cool unhurried stroll, NO hand held up (the old idle hooked her right hand on the strap
# with a 118 deg elbow), relaxed hanging arms, varied idles, sibling beats with Kai, reactions to the laughing giants
# and Orom-Bael, heads that turn toward the world. Motion numbers from real capture: tools/anim/acting.py.
import acting as _act  # noqa: E402
_act.FACING = FACING

# Standing: weight on her near (right) leg, hip shifted over it; the far arm hangs; the near hand rests low on the
# satchel at her hip (elbow ~24 deg). Feet side by side under the hips, where the stopping step leaves them.
IDLE3 = {
    "hips": {"loc": [-0.016, 0, -0.012], "rot": [1.5, -2, -4]},
    "spine": [-1, 1, 2], "chest": [-2, 1, 3], "neck": [1, -1, -3], "head": [-1, -2, 5],
    "upper_arm_L": [-1, 36, 3], "forearm_L": [-12, 0, 0], "hand_L": [4, 0, 0],
    "upper_arm_R": [-9, -32, -5], "forearm_R": [-24, 0, 6], "hand_R": [-6, 0, 0],
    "fingers_L": 0.30, "thumb_L": 0.22, "fingers_R": 0.40, "thumb_R": 0.30,
    "foot_R": _act.flat(0.010, x=-0.006, toe_out=6), "foot_L": _act.flat(-0.030, x=0.014, toe_out=-8),
    "knee_L": [0.03, -0.12, 0], "knee_R": [-0.02, -0.1, 0],
}
_A = _act.add
_IN = _A(IDLE3, chest=[-1.5, 0, 0], spine=[-0.8, 0, 0], hips={"loc": [0, 0, 0.003]}, head=[-0.8, 0, 0], upper_arm_L=[-0.8, -1, 0])
_SWAY = _A(IDLE3, hips={"loc": [-0.005, 0, -0.002], "rot": [0.5, -0.8, -1]}, head=[0, -0.5, 1.5])
_PRE = _A(IDLE3, hips={"loc": [0, -0.012, 0.004], "rot": [2.5, 0, 0]}, upper_arm_L=[-8, 0, 0], upper_arm_R=[6, 0, 0], forearm_L=[-6, 0, 0])

# (27 Nov 2026, owner: "the walk of Ishia is so stupid ... how normally people walk"): measured human walking keeps the
# step at ~0.8-0.9 of the leg (Bandai walk_normal: 0.805); at the owner's 1.5 m/s her 0.76 s cycle made 0.57 m steps on
# 0.55 m legs (1.04), a lunge the IK could only reach by crouching. A brisk child's cadence instead: 180 steps a minute,
# 0.50 m steps (0.9 of her leg), the heel landing ahead of a straight leg.
G3 = _act.gait(BODY, "ishia", 0.667, -0.19)
ANIMS["idle"] = _act.loop_idle(IDLE3, _IN, _SWAY)
ANIMS["stand"] = {"length": 1, "keys": [{"t": 0, "pose": IDLE3}], "exposures": [[0, 1]]}
ANIMS["walk"] = _act.stroll(BODY, "ishia", G3, 24)
ANIMS["walk_up"] = _act.stroll(BODY, "ishia", G3, 16, "up")
ANIMS["walk_up_h"] = _act.stroll(BODY, "ishia", G3, 8, "up", 0.5)
ANIMS["walk_look"] = _act.stroll(BODY, "ishia", G3, 16, "look")
ANIMS["walk_look_h"] = _act.stroll(BODY, "ishia", G3, 8, "look", 0.5)
ANIMS["climb_up"] = _act.climb(BODY, "ishia", 16)   # the dye-makers' stair, three-quarters away (DepthClimbPath)
ANIMS["climb_down"] = _act.climb_down(BODY, "ishia", 16)   # and back down, facing the street
ANIMS["walk_start"] = _act.start_clip(BODY, "ishia", G3, IDLE3)
ANIMS["walk_stop_r"] = _act.stop_clip(BODY, "ishia", G3, IDLE3, _PRE, "R")
ANIMS["walk_stop_l"] = _act.stop_clip(BODY, "ishia", G3, IDLE3, _PRE, "L")
ANIMS["settle"] = _act.settle_clip(IDLE3, _PRE)
ANIMS["turn"] = _act.turn_clip(IDLE3)
ANIMS["turn_away"] = _act.turn_away(IDLE3, "ishia")   # the High Parapet: side-on -> her back to us
ANIMS["back_idle"] = _act.back_idle(IDLE3, _IN, _SWAY, "ishia")   # and at rest, looking out over the basin

# ---- her own idles (2.5-3.5 s, on twos; each starts and ends on IDLE3)
_UP = lambda k=1.0: {b: [v * k for v in d] for b, d in _act.GAZE["up"].items()}
ANIMS["i_hip"] = _act.gesture(IDLE3, [
    (16, dict(hips={"loc": [0.022, 0, 0.002], "rot": [0, 2.5, 4]}, chest=[0, -1, -3], head=[0, 1, -4]), "smooth"),
    (28, dict(hips={"loc": [0.034, 0, 0.004], "rot": [-0.5, 3.5, 6]}, chest=[0, -1.5, -5], head=[1, 1.5, -9],
              upper_arm_R=[8, -2, 0], forearm_R=[10, 0, -4]), "out"),
    (52, dict(hips={"loc": [0.034, 0, 0.004], "rot": [-0.5, 3.5, 6]}, chest=[0, -1.5, -4], head=[2, 1.5, -5],
              upper_arm_R=[8, -2, 0], forearm_R=[10, 0, -4]), "smooth"),
], 72)
ANIMS["i_sky"] = _act.gesture(IDLE3, [
    (12, dict(**{b: [v * 0.5 for v in d] for b, d in _act.GAZE["look"].items()}, hips={"rot": [-0.5, 0, 0]}), "smooth"),
    (26, dict(chest=[-1.5, 0, 4], neck=[-5, 0, 10], head=[-11, 6, 14]), "out"),
    (42, dict(chest=[-1.5, 0, 6], neck=[-5, 0, 14], head=[-10, 7, 24]), "smooth"),
    (54, dict(chest=[-1, 0, 3], neck=[-3, 0, 6], head=[-5, 3, 8]), "smooth"),
], 66)
ANIMS["i_satchel"] = _act.gesture(IDLE3, [
    (12, dict(neck=[8, 0, -4], head=[10, 0, -6], chest=[3, 0, -2], upper_arm_R=[3, 2, 0], forearm_R=[-4, 0, 0], hand_R=[-10, 0, 0]), "smooth"),
    (24, dict(neck=[10, 0, -5], head=[13, 0, -8], chest=[4, 0, -3], upper_arm_R=[5, 3, 0], forearm_R=[-8, 0, 0], hand_R=[-22, 0, 0], fingers_R=0.2), "out"),
    (44, dict(neck=[10, 0, -6], head=[14, 1, -9], chest=[4, 0, -3], upper_arm_R=[4, 3, 0], forearm_R=[-10, 0, 0], hand_R=[-26, 0, 0], fingers_R=0.6), "smooth"),
    (58, dict(neck=[4, 0, -2], head=[5, 0, -3], chest=[2, 0, -1], upper_arm_R=[1, 1, 0], forearm_R=[-2, 0, 0], hand_R=[-4, 0, 0]), "smooth"),
], 72)
ANIMS["i_hair"] = _act.gesture(IDLE3, [
    (10, dict(upper_arm_R=[-40, 14, 0], forearm_R=[-96, 0, 10], hand_R=[-10, 0, 0], head=[0, -4, -2]), "smooth"),
    (18, dict(upper_arm_R=[-44, 44, -22], forearm_R=[-142, 0, 20], hand_R=[-24, 0, -14], head=[1, -8, -6], fingers_R=0.15), "out"),
    (26, dict(upper_arm_R=[-40, 46, -26], forearm_R=[-146, 0, 22], hand_R=[-30, 0, -20], head=[1, -7, -3], fingers_R=0.2), "smooth"),
    (36, dict(upper_arm_R=[-18, 6, 0], forearm_R=[-50, 0, 6], head=[0, -2, 0]), "smooth"),
], 48)

# ---- sibling beats (her half; Kai's half is in kai_moves; SiblingDirector starts them together)
_TURN_BACK = dict(hips={"rot": [0, 0, -10]}, spine=[0, 0, -8], chest=[0, 0, -14], neck=[0, 0, -16], head=[-2, 0, -24])
ANIMS["p_talk"] = _act.gesture(IDLE3, [
    (10, dict(_TURN_BACK), "smooth"),
    (22, dict(_TURN_BACK, upper_arm_R=[-126, 18, 1], forearm_R=[34, 0, -6], hand_R=[10, 0, 0], grip_R="point", head=[-12, 0, -8]), "out"),
    (36, dict(_TURN_BACK, upper_arm_R=[-126, 18, 1], forearm_R=[34, 0, -6], hand_R=[10, 0, 0], grip_R="point", head=[-13, 0, -6]), "smooth"),
    (48, dict(_TURN_BACK, upper_arm_R=[-30, -2, -6], forearm_R=[-58, 0, 30], hand_R=[-6, 0, 20], grip_R="open",
              upper_arm_L=[-24, -4, 0], forearm_L=[-50, 0, -20], grip_L="open", head=[2, 4, -26]), "smooth"),
    (60, dict(_TURN_BACK, upper_arm_R=[-26, -2, -6], forearm_R=[-52, 0, 30], grip_R="open", upper_arm_L=[-20, -4, 0], forearm_L=[-44, 0, -20],
              grip_L="open", head=[6, 4, -26]), "smooth"),
    (72, dict(hips={"rot": [0, 0, -4]}, chest=[0, 0, -6], head=[0, 0, -10]), "smooth"),
], 84)
ANIMS["p_tapped"] = _act.gesture(IDLE3, [
    (4, dict(chest=[-2, 0, 0], neck=[0, 0, 6], head=[-2, 0, 10]), "out"),
    (10, dict(chest=[-1, 0, 8], neck=[0, 0, 22], head=[-2, 2, 32]), "out"),
    (18, dict(chest=[-1, 0, 8], neck=[0, 0, 22], head=[-2, 3, 34]), "smooth"),
    (28, dict(_TURN_BACK, head=[2, -8, -30]), "out"),
    (34, dict(_TURN_BACK, head=[2, -8, -30], upper_arm_R=[30, 0, 0], forearm_R=[-50, 0, 0], grip_R="loose_fist"), "out"),
    (40, dict(_TURN_BACK, head=[1, -6, -28], upper_arm_R=[14, 0, 0], forearm_R=[-30, 0, 0]), "smooth"),
    (50, dict(hips={"rot": [0, 0, -3]}, chest=[0, 0, -4], head=[0, -2, -8]), "smooth"),
], 60)
ANIMS["p_point"] = _act.gesture(IDLE3, [
    (12, dict(**_UP(0.5), upper_arm_R=[-60, 10, 0], forearm_R=[40, 0, -40], grip_R="point"), "smooth"),
    (22, dict(**_UP(1.0), upper_arm_R=[-109, 14, 1], forearm_R=[64, 0, -66], hand_R=[10, 0, 0], grip_R="point"), "out"),
    (44, dict(_UP(1.0), upper_arm_R=[-109, 14, 1], forearm_R=[64, 0, -66], hand_R=[10, 0, 0], grip_R="point", head=[-15, 0, -6]), "smooth"),
    (56, dict(**_UP(0.4), upper_arm_R=[-24, 2, 0], forearm_R=[-34, 0, 0]), "smooth"),
], 66)
ANIMS["p_follow"] = _act.gesture(IDLE3, [
    (12, dict(hips={"loc": [0, -0.02, 0], "rot": [3, 0, 0]}, **_UP(0.5)), "smooth"),
    (24, dict(hips={"loc": [0, -0.03, 0], "rot": [4, 0, 0]}, chest=[0, 0, 3], neck=[-9, 0, 4], head=[-15, 3, 8]), "out"),
    (42, dict(hips={"loc": [0, -0.03, 0], "rot": [4, 0, 0]}, chest=[0, 0, 3], neck=[-9, 0, 4], head=[-14, 4, 6]), "smooth"),
], 60)
ANIMS["p_go"] = _act.gesture(IDLE3, [
    (12, dict(_TURN_BACK, head=[4, 8, -26]), "smooth"),
    (22, dict(_TURN_BACK, head=[6, 10, -28], upper_arm_R=[-14, 2, 0], forearm_R=[-48, 0, 10], hand_R=[-20, 0, 0], grip_R="open"), "out"),
    (28, dict(_TURN_BACK, head=[4, 10, -26], upper_arm_R=[-10, 2, 0], forearm_R=[-20, 0, 10], hand_R=[10, 0, 0], grip_R="relaxed"), "out"),
    (44, dict(hips={"rot": [0, 0, -4]}, chest=[0, 0, -6], head=[2, 4, -10]), "smooth"),
], 60)

# ---- reactions
ANIMS["r_royal"] = _act.gesture(IDLE3, [
    (10, dict(chest=[-1, 0, 3], neck=[-6, 0, 8], head=[-9, 0, 12]), "smooth"),
    (20, dict(chest=[-2, 0, 4], neck=[-7, 0, 9], head=[-10, -4, 13], hips={"rot": [-1, 0, 0]},
              upper_arm_R=[-21, 6, -65], forearm_R=[-76, 0, -6], hand_R=[6, 0, 0], upper_arm_L=[-29, -6, 67], forearm_L=[-88, 0, 0]), "out"),
    (34, dict(chest=[-2, 0, 4], neck=[-7, 0, 9], head=[-10, -5, 21], upper_arm_R=[-21, 6, -65], forearm_R=[-76, 0, -6], hand_R=[6, 0, 0], upper_arm_L=[-29, -6, 67], forearm_L=[-88, 0, 0]), "smooth"),
    (46, dict(chest=[-2, 0, 4], neck=[-7, 0, 9], head=[-10, -5, 6], upper_arm_R=[-21, 6, -65], forearm_R=[-76, 0, -6], hand_R=[6, 0, 0], upper_arm_L=[-29, -6, 67], forearm_L=[-88, 0, 0]), "smooth"),
    (58, dict(chest=[-2, 0, 4], neck=[-7, 0, 9], head=[-9, -4, 14], upper_arm_R=[-21, 6, -65], forearm_R=[-76, 0, -6], hand_R=[6, 0, 0], upper_arm_L=[-29, -6, 67], forearm_L=[-88, 0, 0]), "smooth"),
    (72, dict(chest=[-1, 0, 2], neck=[-3, 0, 4], head=[-4, -2, 6]), "smooth"),
], 84)
ANIMS["r_titan"] = _act.gesture(IDLE3, [
    (10, dict(chest=[-2, 0, 3], neck=[-8, 0, 6], head=[-12, 0, 10], hips={"rot": [-1, 0, 0]}), "smooth"),
    (22, dict(chest=[-2, 0, 5], neck=[-7, 0, 9], head=[-12, 8, 14], hips={"loc": [0, 0.004, 0]}), "out"),
    (50, dict(chest=[-2, 0, 6], neck=[-7, 0, 10], head=[-11, 10, 16], hips={"loc": [0, 0.004, 0]}), "smooth"),
    (68, dict(chest=[-1.5, 0, 2], neck=[-5, 0, 4], head=[-6, 4, 6]), "smooth"),
], 84)

# the kept clips settle into the new stance (they ended on the old raised-hand idle)
ANIMS["land"] = {"length": 10, "keys": [{"t": 0, "pose": STAND_LAND_READY, "ease": "snap"}, {"t": 1, "pose": LAND_V2, "ease": "out"},
                                        {"t": 4, "pose": BOUNCE_V2, "ease": "smooth"}, {"t": 9, "pose": IDLE3}],
                 "exposures": [[0, 1], [1, 2], [3, 1], [4, 2], [6, 2], [8, 2]], "pony_lift": 0.0}
ANIMS.update(_wall.make_wall(sys.modules[__name__], BODY, "ishia", IDLE3))
# ---- a look behind (owner, 26 Nov ~05:40: "glancing behind over their shoulder"): the turn is shared by hips, spine,
# chest, neck and head (~100 deg in all, no joint past 34), the face rigid on the head bone, the hands where they rest
ANIMS["i_back"] = _act.gesture(IDLE3, [
    (12, dict(hips={"rot": [0, 0, -5]}, spine=[0, 0, -4], chest=[0, 0, -8], neck=[0, 0, -10], head=[-2, 0, -15]), "smooth"),
    (24, dict(hips={"rot": [0, 0, -12]}, spine=[0, 0, -10], chest=[-1, 0, -18], neck=[-3, 0, -22], head=[-6, 2, -34]), "out"),
    (46, dict(hips={"rot": [0, 0, -12]}, spine=[0, 0, -10], chest=[-1, 0, -18], neck=[-4, 0, -22], head=[-8, 3, -32]), "smooth"),
    (60, dict(hips={"rot": [0, 0, -3]}, chest=[0, 0, -4], neck=[0, 0, -4], head=[-1, 0, -6]), "smooth"),
], 72)
# a human jump (owner, 26 Nov ~05:40: apex ~0.85-1.15 m, "not a 2.4 m superhero jump"; "keep jump poses compact and
# tear-free"): the old tuck and landing squash were sized for 2.35 m and tore the garment at 640 px (the tunic at the hip,
# Kai's coat over the knees). The air poses now go 40 % of the way back to the stance, the landing 50 %: a compact tuck
# and a light give at the knees.
def _soften(clip, stance, k):
    for _k in clip["keys"]:
        if _k["pose"] is not stance:
            _st = dict(stance, squash=[1.0, 1.0, 1.0]) if "squash" in _k["pose"] else stance   # scale blends toward 1, not 0
            _k["pose"] = blend(_k["pose"], _st, k)
_soften(ANIMS["jump_stand"], IDLE3, 0.40)
_soften(ANIMS["land"], IDLE3, 0.50)
# no running and no ducking (owner, 26 Nov ~05:40: "walk only - no running, no sprinting, no ducking")
for _gone in ("run", "run_stop", "skid", "jump_run", "run_start", "crouch", "crouch_idle", "crouch_walk"):
    ANIMS.pop(_gone, None)
