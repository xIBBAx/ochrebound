"""Dump every joint of every drawing, through the exact production pose path, for the motion QA gate.

    cd tools/anim && blender -b ../../art/source/characters/CHAR/CHAR_rig.blend -P ../qa/dump_curves.py -- \
        --moves CHAR_moves [--anims run,walk,...] [--out art/build/CHAR/qa/curves.json]

Methodology adapted from squall01337/mixamo-llm-mocap (MIT): pipeline/qa_clip.py dumps per-frame bone curves
and checks them numerically (foot skate on the support, hip pops, grounded "airborne" frames), and
compare_reference.py measures proportion-robust quantities an eye actually reads (hand height against the head,
limb inside the torso). Here the same idea runs on our pose specs, sampled exactly as render_frames.py samples
them (dense cycles, velocity-indexed air clips, analytic ground-locked feet), so the numbers describe the
drawings that ship. Positions are written in rig space (metres) and projected to the game camera (screen x,y
metres, the canvas render_frames uses).
"""
import argparse
import importlib
import json
import math
import sys
from pathlib import Path

import bpy
from bpy_extras.object_utils import world_to_camera_view

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/blender"))
sys.path.insert(0, str(ROOT / "tools/anim"))
from poser import Poser  # noqa: E402
from timeline import Timeline, exposures  # noqa: E402
import retarget  # noqa: E402

CANVAS_M, GROUND_FROM_TOP = 2.25, 2.0
JOINTS = {
    "hips": ("hips", False), "chest": ("chest", False), "neck": ("neck", False), "head": ("head", False),
    "crown": ("head", True),
    "shoulder_L": ("upper_arm_L", False), "shoulder_R": ("upper_arm_R", False),
    "elbow_L": ("forearm_L", False), "elbow_R": ("forearm_R", False),
    "hand_L": ("hand_L", False), "hand_R": ("hand_R", False),
    "handtip_L": ("hand_L", True), "handtip_R": ("hand_R", True),
    "knee_L": ("shin_L", False), "knee_R": ("shin_R", False),
    "ankle_L": ("foot_L", False), "ankle_R": ("foot_R", False),
}


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--moves", required=True)
    a.add_argument("--anims", default="")
    a.add_argument("--out", default="")
    args = a.parse_args(sys.argv[sys.argv.index("--") + 1:])
    sc = bpy.context.scene
    cam = bpy.data.objects.new("qa_cam", bpy.data.cameras.new("qa_cam"))
    sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"; cam.data.ortho_scale = CANVAS_M
    cam.location = (0.0, -12.0, CANVAS_M / 2 - (CANVAS_M - GROUND_FROM_TOP)); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.camera = cam
    sc.render.resolution_x = sc.render.resolution_y = 1000
    rig = next(o for o in sc.objects if o.type == "ARMATURE")
    moves = importlib.import_module(args.moves)
    facing = math.degrees(getattr(moves, "FACING", math.radians(70)))
    poser, prof = Poser(rig), retarget.profile(rig)
    anchors = json.loads(rig.get("ochre_anchors", "{}"))
    cid = rig.name.split("_")[0]
    dims = {}
    pb = rig.pose.bones
    dims["leg_m"] = pb["thigh_L"].bone.length + pb["shin_L"].bone.length
    dims["arm_m"] = pb["upper_arm_L"].bone.length + pb["forearm_L"].bone.length
    out = {"character": cid, "facing_deg": facing, "dims": dims, "clips": {}}
    names = [n for n in args.anims.split(",") if n] or list(moves.ANIMS)
    for name in names:
        anim = moves.ANIMS[name]
        L = anim["length"]
        tl = Timeline(anim["keys"], L, loop=anim.get("loop", False))
        if anim.get("samples"):
            times = [float(t) for t in anim["samples"]]
        elif anim.get("drawings"):
            times = [i * L / anim["drawings"] for i in range(anim["drawings"])]
        else:
            times = [float(f) for f, _h in exposures(anim.get("exposures", "twos"), L)]
        rows = []
        for t in times:
            spec = tl.sample(t)
            planted = []
            if anim.get("foot_fn"):
                feet, planted = anim["foot_fn"](t)
                spec.update(feet)
            spec = retarget.adapt(spec, prof)
            yaw = spec.pop("yaw", 0.0)
            rig.rotation_euler = (0, 0, math.radians(facing + yaw))
            poser.apply(spec)
            retarget.fix_reach(poser, rig, spec)
            try:
                retarget.drive_coat(poser, rig)
            except Exception:
                pass
            bpy.context.view_layer.update()
            row = {"t": t, "planted": planted, "w": {}, "s": {}}
            pts = {k: poser.world(b, tail=tail) for k, (b, tail) in JOINTS.items()}
            for an in ("ball_L", "ball_R", "heel_L", "heel_R"):
                if an in anchors:
                    pts[an] = poser.world(anchors[an]["bone"], anchors[an]["co"])
            for k, v in pts.items():
                row["w"][k] = [round(v.x, 5), round(v.y, 5), round(v.z, 5)]
                c = world_to_camera_view(sc, cam, v)
                row["s"][k] = [round(c.x * CANVAS_M - CANVAS_M / 2, 5), round(c.y * CANVAS_M - (CANVAS_M - GROUND_FROM_TOP), 5)]
            rows.append(row)
        out["clips"][name] = {"loop": bool(anim.get("loop")), "index": anim.get("index", "time"),
                              "stride_m": float(anim.get("stride_m", 0.0)), "speed": float(anim.get("speed", 0.0)),
                              "drawings": rows}
    dst = Path(args.out) if args.out else ROOT / "art/build" / cid / "qa" / "curves.json"
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_text(json.dumps(out))
    print("DUMPED", dst, len(out["clips"]))


main()
