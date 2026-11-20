"""Deformation check for a rigged character: key poses at the game camera angle plus hand close-ups.

    blender -b art/source/characters/CHAR/CHAR_rig.blend -P tools/qa/pose_test.py -- OUT_DIR [FACING_DEG]

Workbench, texture colour, studio light: this judges anatomy, weights and silhouettes, not the paint.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/blender"))
from poser import Poser  # noqa: E402
sys.path.insert(0, str(ROOT / "tools/anim"))
import retarget  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
out = Path(argv[0]); out.mkdir(parents=True, exist_ok=True)
facing = float(argv[1]) if len(argv) > 1 else 60.0

POSES = {
    "rest": {},
    "run_contact": {"hips": {"loc": [0, 0, -0.035], "rot": [6, 0, 0]}, "chest": [8, 0, -4], "head": [-6, 0, 4],
                    "upper_arm_L": [-48, 0, 6], "forearm_L": [-62, 0, 0], "upper_arm_R": [38, 0, -4], "forearm_R": [-28, 0, 0],
                    "foot_L": {"loc": [0, -0.20, 0.0], "rot": [-12, 0, 0]}, "foot_R": {"loc": [0, 0.17, 0.09], "rot": [38, 0, 0]},
                    "grip_L": "loose_fist", "grip_R": "loose_fist"},
    "jump_reach": {"hips": {"loc": [0, 0, 0.0]}, "chest": [-10, 0, 0], "head": [-14, 0, 0],
                   "upper_arm_L": [-150, 0, 10], "forearm_L": [-18, 0, 0], "upper_arm_R": [-120, 0, -10], "forearm_R": [-30, 0, 0],
                   "foot_L": {"loc": [0, -0.03, 0.18], "rot": [20, 0, 0]}, "foot_R": {"loc": [0, 0.06, 0.10], "rot": [40, 0, 0]},
                   "grip_L": "reach", "grip_R": "open"},
    "land_crouch": {"hips": {"loc": [0, 0.02, -0.15], "rot": [16, 0, 0]}, "spine": [10, 0, 0], "chest": [12, 0, 0], "head": [-22, 0, 0],
                    "upper_arm_L": [-30, 0, 18], "forearm_L": [-40, 0, 0], "upper_arm_R": [-20, 0, -18], "forearm_R": [-50, 0, 0],
                    "knee_L": [0, -0.2, 0], "knee_R": [0, -0.2, 0], "grip_L": "open", "grip_R": "relaxed"},
}
HANDS = {"fist_point": {"upper_arm_L": [-70, 0, 0], "forearm_L": [-60, 0, 0], "upper_arm_R": [-70, 0, 0], "forearm_R": [-60, 0, 0],
                        "grip_L": "fist", "grip_R": "point"},
         "open_pinch": {"upper_arm_L": [-70, 0, 0], "forearm_L": [-60, 0, 0], "upper_arm_R": [-70, 0, 0], "forearm_R": [-60, 0, 0],
                        "grip_L": "open", "grip_R": "pinch"}}

sc = bpy.context.scene
rig = next(o for o in sc.objects if o.type == "ARMATURE")
poser = Poser(rig)
sc.render.engine = "BLENDER_WORKBENCH"
sh = sc.display.shading
sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_cavity = True
sc.world = sc.world or bpy.data.worlds.new("w")
cam = bpy.data.objects.new("qa_cam", bpy.data.cameras.new("qa_cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"


def shoot(path, target, scale, res, yaw=0.0):
    sc.render.resolution_x, sc.render.resolution_y = res
    cam.data.ortho_scale = scale
    a = math.radians(yaw)
    cam.location = Vector(target) + Vector((math.sin(a), -math.cos(a), 0)) * 6
    cam.rotation_euler = (math.radians(90), 0, a)
    sc.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


rig.rotation_euler = (0, 0, 0)
poser.apply({})
shoot(out / "rest_front.png", (0, 0, 0.78), 1.75, (700, 800))
rig.rotation_euler = (0, 0, math.radians(facing))
for name, spec in POSES.items():
    poser.apply(spec)
    retarget.fix_reach(poser, rig, spec)
    retarget.drive_coat(poser, rig)
    shoot(out / f"{name}.png", (0, 0, 0.78), 1.75, (700, 800))
for name, spec in HANDS.items():
    rig.rotation_euler = (0, 0, math.radians(facing))
    poser.apply(spec)
    for t in ("L", "R"):
        p = poser.world(f"hand_{t}")
        shoot(out / f"{name}_{t}.png", p + Vector((0, 0, -0.02)), 0.26, (500, 500))
print("DONE")
