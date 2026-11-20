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
    fa, fb = flatten(a), flatten(b)
    keys = set(fa) | set(fb)
    return unflatten({k: fa.get(k, 0.0) * (1 - t) + fb.get(k, 0.0) * t for k in keys})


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
