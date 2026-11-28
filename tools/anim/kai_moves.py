"""Kai's animations: the same clips, timing and ground contact as Ishia's (gameplay parity is absolute),
performed by a different person.

Acting brief (docs/STORY.md): weight settles before he acts; he looks before he turns; on landings he absorbs
and stays low a moment, reading the ground. Idles are observations, not fidgets. His coat swings slower than
he does (coat panels are driven in tools/anim/retarget.py from the legs plus spring lag).

How this file differs from ishia_moves, concretely:
  * carriage: chest a few degrees more upright, head and neck keep half of her head-lead, so he looks
    where he goes instead of leading with his face;
  * arms: swing amplitude 78% of hers, hands loosely closed (never splayed), elbows a touch tighter;
  * idle: his own loop: weight even, right hand resting on the satchel strap, slow breath (2 s), a glance
    back over the shoulder at the end of the loop;
  * land: deeper absorption held longer (the clip is 40% longer after impact); the body never waits on it.
Locomotion clip lengths, travel and planted-foot positions are untouched, so feet never skate and the
controller is identical.
"""
import copy
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ishia_moves as base  # noqa: E402

FPS = base.FPS
FACING = base.FACING
merge = base.merge


def compose(spec, k_head=0.5, k_arm=0.86, upright=-3.0):
    s = dict(spec)
    for b in ("neck", "head"):
        if b in s and isinstance(s[b], list):
            s[b] = [v * k_head for v in s[b]]
    if "chest" in s and isinstance(s["chest"], list):
        c = s["chest"]; s["chest"] = [c[0] + upright, c[1] * 0.7, c[2] * 0.7]
    for b in ("upper_arm_L", "upper_arm_R"):
        if b in s and isinstance(s[b], list):
            x, y, z = s[b]; s[b] = [x * k_arm, y, z * k_arm]
    for b in ("forearm_L", "forearm_R"):
        if b in s and isinstance(s[b], list):
            x, y, z = s[b]; s[b] = [x * 0.92, y, z]
    for t in ("L", "R"):
        f = s.pop(f"fingers_{t}", None)
        s.pop(f"thumb_{t}", None)
        if f is not None:
            s[f"grip_{t}"] = "loose_fist" if f > 0.55 else "relaxed"
    return s


KAI_IDLE = {
    "hips": {"loc": [0.0, 0.0, -0.008], "rot": [1, 0, 0]}, "spine": [-1, 0, 0], "chest": [-3, 0, 0],
    "neck": [1, 0, 0], "head": [-1, 0, 0],
    "upper_arm_R": [-26, -24, -14], "forearm_R": [-72, 0, 10], "hand_R": [-8, 0, 0], "grip_R": "grip",
    "upper_arm_L": [-3, 34, 4], "forearm_L": [-12, 0, 0], "hand_L": [2, 0, 0], "grip_L": "relaxed",
    "foot_L": {"loc": [0.0, -0.025, 0.0], "rot": [0, 0, -4]}, "foot_R": {"loc": [0.0, 0.02, 0.0], "rot": [0, 0, 4]},
    "knee_L": [0.0, -0.1, 0], "knee_R": [0.0, -0.1, 0],
}


def idle_keys():
    inhale = merge(KAI_IDLE, {"chest": [-4.5, 0, 0], "spine": [-1.5, 0, 0], "hips": {"loc": [0, 0, -0.005], "rot": [1, 0, 0]}})
    exhale = merge(KAI_IDLE, {"chest": [-2.5, 0, 0], "hips": {"loc": [0, 0, -0.010], "rot": [1.5, 0, 0]}})
    glance = merge(exhale, {"neck": [1, 0, 6], "head": [-2, 0, 14], "chest": [-2.5, 0, 3]})
    return [{"t": 0, "pose": exhale}, {"t": 12, "pose": inhale}, {"t": 24, "pose": exhale},
            {"t": 32, "pose": glance, "ease": "smooth"}, {"t": 40, "pose": glance}, {"t": 46, "pose": exhale}]


ANIMS = copy.deepcopy(base.ANIMS)
# v2 (21 Nov): Kai's own gait from his own legs (0.63 m vs her 0.55 m). Physics are shared; cadence is acting:
# he takes longer, measured strides (0.44 s cycle, 1.5 m steps) where she scampers (0.40 s, 1.36 m).
_KDIMS = Path(__file__).resolve().parents[2] / "art/build/kai/maquette/rig_dims.json"
import json as _json  # noqa: E402
import locomotion as _loco  # noqa: E402
BODY = _loco.Body(_json.loads(_KDIMS.read_text())) if _KDIMS.exists() else base.BODY
KAI_RUN_SWING = [(3.6, 0.38, 0.17, 60), (4.6, 0.26, 0.30, 66), (5.8, 0.05, 0.34, 48), (7.2, -0.18, 0.28, 20),
                 (8.6, -0.32, 0.16, 0), (10.0, -0.36, 0.07, -8), (11.2, -0.31, 0.025, -9)]
ANIMS["run"] = base.make_run(BODY, cycle_s=0.44, contact_y=-0.27, t_off=2.6, swing=KAI_RUN_SWING, drawings=26, toe_off=44.0)
ANIMS["walk"] = base.make_walk(BODY, cycle_s=0.70, contact_y=-0.22)
ANIMS["jump_stand"] = base.make_air(BODY, stand=True)
ANIMS["jump_run"] = base.make_air(BODY, stand=False)
ANIMS["run_stop"] = base.make_run_stop(BODY, idle_pose=KAI_IDLE)
ANIMS.update(base.make_crouch_set(BODY, depth=0.42, walk_cycle_s=0.70, contact_y=-0.26, idle_pose=KAI_IDLE, lean=44.0))
for name, a in ANIMS.items():
    if name == "idle":
        continue
    for k in a["keys"]:
        k["pose"] = compose(k["pose"])
ANIMS["stand"]["keys"] = [{"t": 0, "pose": KAI_IDLE}]
ANIMS["idle"] = dict(ANIMS["idle"], keys=idle_keys(), pony_lift=0.0, satchel_lean=0.0)
# land: absorb deeper and hold; everything after impact plays 40% slower
land = ANIMS["land"]
new_keys = []
for k in land["keys"]:
    t = k["t"]
    t2 = t if t <= 1 else 1 + round((t - 1) * 1.4)
    pose = k["pose"]
    if t in (1, 2, 3) and "hips" in pose and "loc" in pose["hips"]:
        h = dict(pose["hips"]); loc = list(h["loc"]); loc[2] *= 1.15; h["loc"] = loc
        pose = dict(pose, hips=h)
    new_keys.append(dict(k, t=t2, pose=pose))
land["keys"] = new_keys
land["length"] = 1 + round((land["length"] - 1) * 1.4)
if isinstance(land.get("exposures"), list):
    land["exposures"] = "twos"

# wall contact (WS3): composed (upright, half the head lead) and slower to settle; arms solved for his own reach
import wall as _wall  # noqa: E402
ANIMS.update(_wall.make_wall(base, BODY, "kai", KAI_IDLE, upright=-3.0, head_k=0.5, settle=1.4))

# ================================================================================================ v3 (26 Nov 2026)
# Owner overhaul (see acting.py): never run; his old idle held his right hand out at the chest on the strap (72 deg
# elbow, palm up) - gone. He stands squared, weight settled, near hand in his coat pocket where Nadia's brass pin is;
# the far arm hangs. He strolls with that hand in the pocket: longer, calmer strides than his sister.
import acting as _act  # noqa: E402
_act.FACING = FACING
_A = _act.add
POCKET = {"upper_arm_R": [4, -44, -6], "forearm_R": [-30, 0, 10], "hand_R": [-10, 0, -4], "fingers_R": 0.55, "thumb_R": 0.4}
KAI3 = {
    "hips": {"loc": [-0.006, 0, -0.010], "rot": [1, -1, -2]}, "spine": [-1, 0, 1], "chest": [-3, 0, 1],
    "neck": [1, 0, -1], "head": [-1, 0, 2],
    **POCKET,
    "upper_arm_L": [-2, 35, 3], "forearm_L": [-10, 0, 0], "hand_L": [3, 0, 0], "fingers_L": 0.32, "thumb_L": 0.25,
    "foot_R": _act.flat(0.012, x=-0.010, toe_out=5), "foot_L": _act.flat(-0.020, x=0.016, toe_out=-6),
    "knee_L": [0.02, -0.1, 0], "knee_R": [-0.02, -0.1, 0],
}
_IN = _A(KAI3, chest=[-1.5, 0, 0], spine=[-0.5, 0, 0], hips={"loc": [0, 0, 0.003]})
_SWAY = _A(KAI3, hips={"loc": [0.003, 0, -0.002], "rot": [0.5, 0.4, 0.8]}, head=[0, 0.5, -1.5])
_PRE = _A(KAI3, hips={"loc": [0, -0.012, 0.004], "rot": [2.5, 0, 0]}, upper_arm_L=[-7, 0, 0], forearm_L=[-5, 0, 0])
# (27 Nov 2026) the natural gait, as Ishia's: his 0.82 s cycle made 0.615 m steps on 0.63 m legs (0.98 of the leg);
# people keep 0.8-0.9. 168 steps a minute at the same 1.5 m/s: 0.535 m steps (0.85 of his leg), heel first.
G3 = _act.gait(BODY, "kai", 0.713, -0.22)
ANIMS["idle"] = _act.loop_idle(KAI3, _IN, _SWAY, length=56)
ANIMS["stand"] = {"length": 1, "keys": [{"t": 0, "pose": KAI3}], "exposures": [[0, 1]]}
ANIMS["walk"] = _act.stroll(BODY, "kai", G3, 24)
ANIMS["climb_up"] = _act.climb(BODY, "kai", 16)   # the dye-makers' stair, three-quarters away (DepthClimbPath)
ANIMS["climb_down"] = _act.climb_down(BODY, "kai", 16)   # and back down, facing the street
ANIMS["walk_up"] = _act.stroll(BODY, "kai", G3, 16, "up")
ANIMS["walk_up_h"] = _act.stroll(BODY, "kai", G3, 8, "up", 0.5)
ANIMS["walk_look"] = _act.stroll(BODY, "kai", G3, 16, "look")
ANIMS["walk_look_h"] = _act.stroll(BODY, "kai", G3, 8, "look", 0.5)
ANIMS["walk_start"] = _act.start_clip(BODY, "kai", G3, KAI3)
ANIMS["walk_stop_r"] = _act.stop_clip(BODY, "kai", G3, KAI3, _PRE, "R")
ANIMS["walk_stop_l"] = _act.stop_clip(BODY, "kai", G3, KAI3, _PRE, "L")
ANIMS["settle"] = _act.settle_clip(KAI3, _PRE)
ANIMS["turn"] = _act.turn_clip(KAI3)
ANIMS["turn_away"] = _act.turn_away(KAI3, "kai")   # the High Parapet: side-on -> his back to us
ANIMS["back_idle"] = _act.back_idle(KAI3, _IN, _SWAY, "kai", length=56)   # and at rest, looking out over the basin

_OUT_HAND = dict(upper_arm_R=[-6, 9, 3], forearm_R=[16, 0, -10], hand_R=[12, 0, 4], fingers_R=-0.2)   # pocket -> hanging free
_POINT = dict(upper_arm_R=[-122, 30, 2], forearm_R=[70, 0, -70], hand_R=[20, 0, 4], grip_R="point")
_UP = lambda k=1.0: {b: [v * k for v in d] for b, d in _act.GAZE["up"].items()}

# ---- his own idles
ANIMS["k_pin"] = _act.gesture(KAI3, [
    (10, dict(chest=[1.5, 0, -2], neck=[6, 0, -6], head=[8, 0, -10], upper_arm_R=[-3, 2, 0], fingers_R=0.95), "smooth"),
    (22, dict(chest=[2, 0, -3], neck=[9, 0, -8], head=[12, 0, -14], upper_arm_R=[-4, 2, 0], forearm_R=[-4, 0, 0], fingers_R=1.0), "out"),
    (38, dict(chest=[2.5, 0, -3], neck=[9, 0, -8], head=[13, 0, -13], upper_arm_R=[-4, 2, 0], forearm_R=[-4, 0, 0], fingers_R=1.0,
              hips={"loc": [0, 0, -0.003]}), "smooth"),
    (52, dict(chest=[-1, 0, 3], neck=[-3, 0, 8], head=[-5, 0, 16], fingers_R=0.7), "smooth"),
], 72)
ANIMS["k_scan"] = _act.gesture(KAI3, [
    (12, dict(chest=[-1, 0, -1], neck=[-4, 0, -2], head=[-7, 0, -5]), "smooth"),
    (26, dict(chest=[-2, 0, -2], neck=[-7, 0, -4], head=[-11, 0, -10]), "out"),
    (50, dict(chest=[-2, 0, 4], neck=[-7, 0, 10], head=[-11, 2, 18]), "smooth"),
    (66, dict(chest=[-2, 0, 5], neck=[-6, 0, 13], head=[-9, 2, 22]), "smooth"),
    (76, dict(chest=[-1, 0, 2], neck=[-2, 0, 5], head=[-3, 0, 8]), "smooth"),
], 84)
ANIMS["k_roll"] = _act.gesture(KAI3, [
    (10, dict(chest=[-4, 0, 0], neck=[0, 9, 0], head=[0, 6, 0], upper_arm_L=[5, -2, 0]), "smooth"),
    (22, dict(chest=[-3, 0, 0], neck=[0, -9, 0], head=[0, -6, 0], upper_arm_L=[2, -1, 0]), "smooth"),
    (34, dict(chest=[2, 0, 0], neck=[5, 0, 0], head=[3, 0, 0], hips={"loc": [0, 0, -0.004]}), "smooth"),
    (46, dict(chest=[-1, 0, 0], neck=[-1, 0, 0]), "smooth"),
], 60)
_FR = KAI3["foot_R"]
ANIMS["k_nudge"] = _act.gesture(KAI3, [
    (10, dict(neck=[7, 0, -4], head=[10, 0, -6], foot_R={"loc": [_FR["loc"][0], -0.07, 0.03], "rot": [10, 0, 5]}), "smooth"),
    (18, dict(neck=[9, 0, -5], head=[12, 0, -8], foot_R={"loc": [_FR["loc"][0], -0.13, 0.012], "rot": [26, 0, 5]}, hips={"loc": [0, -0.008, 0]}), "out"),
    (26, dict(neck=[9, 0, -5], head=[12, 0, -8], foot_R={"loc": [_FR["loc"][0], -0.09, 0.03], "rot": [14, 0, 5]}), "smooth"),
    (33, dict(neck=[9, 0, -5], head=[12, 0, -8], foot_R={"loc": [_FR["loc"][0], -0.14, 0.012], "rot": [28, 0, 5]}, hips={"loc": [0, -0.008, 0]}), "out"),
    (46, dict(neck=[3, 0, -2], head=[4, 0, -3], foot_R={"loc": [_FR["loc"][0], -0.01, 0.02], "rot": [4, 0, 5]}), "smooth"),
], 60)

# ---- his half of the sibling beats
ANIMS["p_listen"] = _act.gesture(KAI3, [
    (10, dict(head=[1, 6, -4], neck=[0, 2, -3]), "smooth"),
    (24, dict(head=[7, 6, -4], neck=[2, 2, -3]), "smooth"),
    (30, dict(head=[0, 6, -4], neck=[0, 2, -3]), "smooth"),
    (38, dict(head=[6, 5, -4], neck=[2, 2, -3]), "smooth"),
    (48, dict(head=[1, 4, -3]), "smooth"),
    (58, dict(chest=[-3, 0, 0], head=[0, -7, -2], neck=[0, -3, 0], upper_arm_L=[-14, -6, 40], forearm_L=[-50, 0, 0], hand_L=[-10, 0, 0], fingers_L=0.05), "out"),
    (66, dict(chest=[-3, 0, 0], head=[0, -7, -2], neck=[0, -3, 0], upper_arm_L=[-12, -6, 40], forearm_L=[-46, 0, 0], hand_L=[-10, 0, 0], fingers_L=0.05), "smooth"),
    (76, dict(head=[6, 0, 0]), "smooth"),
], 84)
ANIMS["p_tap"] = _act.gesture(KAI3, [
    (8, dict(hips={"loc": [0, -0.02, 0], "rot": [3, 0, 0]}, chest=[2, 0, -4], **_OUT_HAND), "smooth"),
    (18, dict(hips={"loc": [0, -0.05, -0.006], "rot": [7, 0, 0]}, chest=[4, 0, -6], neck=[-2, 0, 0], head=[-2, 0, -4],
              upper_arm_R=[-77, 23, 6], forearm_R=[16, 0, -10], hand_R=[4, 0, 4], fingers_R=0.1), "out"),
    (22, dict(hips={"loc": [0, -0.05, -0.006], "rot": [7, 0, 0]}, chest=[4, 0, -6], neck=[-2, 0, 0], head=[-2, 0, -4],
              upper_arm_R=[-71, 23, 6], forearm_R=[6, 0, -10], hand_R=[18, 0, 4], fingers_R=0.15), "out"),
    (30, dict(hips={"loc": [0, -0.02, 0], "rot": [3, 0, 0]}, chest=[1, 0, -2], **_OUT_HAND), "smooth"),
    (40, dict(neck=[-6, 0, 8], head=[-10, 3, 14]), "smooth"),
    (50, dict(neck=[-4, 0, 6], head=[-7, 2, 10]), "smooth"),
], 60)
ANIMS["p_follow"] = _act.gesture(KAI3, [
    (12, dict(hips={"loc": [0, -0.015, 0], "rot": [2, 0, 0]}, **_UP(0.5)), "smooth"),
    (24, dict(hips={"loc": [0, -0.025, 0], "rot": [3.5, 0, 0]}, chest=[0, 0, 2], neck=[-8, 0, 2], head=[-14, 2, 5]), "out"),
    (44, dict(hips={"loc": [0, -0.025, 0], "rot": [3.5, 0, 0]}, chest=[0, 0, 2], neck=[-8, 0, 2], head=[-13, 2, 4]), "smooth"),
], 60)
ANIMS["p_point"] = _act.gesture(KAI3, [
    (10, dict(**_UP(0.4), **_OUT_HAND), "smooth"),
    (22, dict(**_UP(1.0), **_POINT), "out"),
    (44, dict(_UP(1.0), **_POINT, head=[-15, 0, -4]), "smooth"),
    (54, dict(**_UP(0.3), **_OUT_HAND), "smooth"),
], 66)
ANIMS["p_nod"] = _act.gesture(KAI3, [
    (10, dict(head=[1, 3, -6], neck=[0, 0, -4]), "smooth"),
    (20, dict(head=[8, 3, -6], neck=[2, 0, -4], chest=[1, 0, 0]), "smooth"),
    (27, dict(head=[1, 3, -6], neck=[0, 0, -4]), "smooth"),
    (34, dict(head=[7, 2, -5], neck=[2, 0, -4], chest=[1.5, 0, 0], hips={"loc": [0, 0, -0.003]}), "smooth"),
    (46, dict(head=[1, 1, -2]), "smooth"),
], 60)

# ---- reactions
ANIMS["r_royal"] = _act.gesture(KAI3, [
    (10, dict(chest=[-2, 0, 3], **_OUT_HAND), "smooth"),
    (22, dict(chest=[-2, 0, 5], neck=[-7, 0, 10], head=[-11, 0, 16], hips={"loc": [0, -0.03, -0.004], "rot": [2, 0, 0]}, **_OUT_HAND), "out"),
    (62, dict(chest=[-2, 0, 5], neck=[-7, 0, 11], head=[-11, 0, 17], hips={"loc": [0, -0.03, -0.004], "rot": [2, 0, 0]}, **_OUT_HAND), "smooth"),
    (74, dict(chest=[-1, 0, 2], neck=[-2, 0, 4], head=[-3, 0, 6]), "smooth"),
], 84)
ANIMS["r_titan"] = _act.gesture(KAI3, [
    (12, dict(chest=[-1, 0, 2], neck=[-6, 0, 6], head=[-10, 0, 10]), "smooth"),
    (24, dict(chest=[-2, 0, 3], neck=[-9, 0, 8], head=[-14, 4, 12], upper_arm_R=[-3, 2, 0], fingers_R=1.0), "out"),
    (56, dict(chest=[-2, 0, 3], neck=[-9, 0, 8], head=[-14, 4, 13], upper_arm_R=[-3, 2, 0], fingers_R=1.0, hips={"loc": [0, 0, -0.003]}), "smooth"),
    (70, dict(chest=[-1, 0, 1], neck=[-3, 0, 3], head=[-4, 1, 4], fingers_R=0.7), "smooth"),
], 84)

# kept clips: they now end (and start) on his new stance
_land = ANIMS["land"]
if _land["keys"]:
    _land["keys"][-1] = dict(_land["keys"][-1], pose=KAI3)
ANIMS.update(_wall.make_wall(base, BODY, "kai", KAI3, upright=-3.0, head_k=0.5, settle=1.4))
# ---- a look behind over his shoulder (owner, 26 Nov ~05:40), the hand staying in the pocket; ~95 deg over five joints
ANIMS["k_back"] = _act.gesture(KAI3, [
    (12, dict(hips={"rot": [0, 0, -4]}, spine=[0, 0, -4], chest=[0, 0, -7], neck=[0, 0, -9], head=[-2, 0, -14]), "smooth"),
    (26, dict(hips={"rot": [0, 0, -10]}, spine=[0, 0, -9], chest=[-1, 0, -16], neck=[-3, 0, -20], head=[-5, 1, -32]), "out"),
    (48, dict(hips={"rot": [0, 0, -10]}, spine=[0, 0, -9], chest=[-1, 0, -16], neck=[-4, 0, -20], head=[-7, 2, -30]), "smooth"),
    (62, dict(hips={"rot": [0, 0, -3]}, chest=[0, 0, -4], neck=[0, 0, -4], head=[-1, 0, -6]), "smooth"),
], 72)
# a human jump (owner, 26 Nov ~05:40: apex ~0.85-1.15 m, "not a 2.4 m superhero jump"; "keep jump poses compact and
# tear-free"): the old tuck and landing squash were sized for 2.35 m and tore the garment at 640 px (the tunic at the hip,
# Kai's coat over the knees). The air poses now go 40 % of the way back to the stance, the landing 50 %: a compact tuck
# and a light give at the knees.
def _soften(clip, stance, k):
    for _k in clip["keys"]:
        if _k["pose"] is not stance:
            _st = dict(stance, squash=[1.0, 1.0, 1.0]) if "squash" in _k["pose"] else stance   # scale blends toward 1, not 0
            _k["pose"] = base.blend(_k["pose"], _st, k)
_soften(ANIMS["jump_stand"], KAI3, 0.40)
_soften(ANIMS["land"], KAI3, 0.50)
# no running and no ducking (owner, 26 Nov ~05:40)
for _gone in ("run", "run_stop", "skid", "jump_run", "run_start", "crouch", "crouch_idle", "crouch_walk"):
    ANIMS.pop(_gone, None)

# his look-ups stay restrained (a steady, reading gaze, never the head thrown back): 60 % of the authored pitch
def _damp_pitch(anim, k=0.6):
    for key in anim["keys"]:
        p = key["pose"]
        if p is KAI3:
            continue
        p = dict(p)
        for b in ("neck", "head", "chest"):
            if b in p and isinstance(p[b], list):
                base_v = KAI3.get(b, [0, 0, 0])
                p[b] = [base_v[0] + (p[b][0] - base_v[0]) * k if p[b][0] < base_v[0] else p[b][0], p[b][1], p[b][2]]
        key["pose"] = p
for _n in ("k_scan", "r_royal", "r_titan", "p_follow", "p_point"):
    _damp_pitch(ANIMS[_n])
for _n in [n for n in list(ANIMS) if n.startswith("i_") or n in ("p_talk", "p_tapped", "p_go")]:
    ANIMS.pop(_n)
