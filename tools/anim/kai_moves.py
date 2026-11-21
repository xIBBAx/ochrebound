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
