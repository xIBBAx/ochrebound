"""Solve each character's wall-contact arm angles so the palms land on the wall plane (run inside Blender).

    cd tools/anim && blender -b ../../art/source/characters/CHAR/CHAR_rig.blend -P wall_fit.py -- CHAR
For every wall key and each arm, grid-search shoulder swing, elbow bend and wrist so the palm centre (midway along the
hand bone) sits at screen x = wall.WALL_X and the key's height, with fingertips never past wall.TIP_MAX; then refine.
Writes art/build/<id>/qa/wall_arms.json.
"""
import importlib
import json
import math
import sys
from pathlib import Path

import bpy
from bpy_extras.object_utils import world_to_camera_view

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/blender")); sys.path.insert(0, str(ROOT / "tools/anim"))
from poser import Poser  # noqa: E402
import retarget  # noqa: E402
import wall  # noqa: E402

cid = sys.argv[sys.argv.index("--") + 1]
moves = importlib.import_module(f"{cid}_moves")
sc = bpy.context.scene
CANVAS, GROUND = 2.25, 2.0
cam = bpy.data.objects.new("fit_cam", bpy.data.cameras.new("fit_cam")); sc.collection.objects.link(cam)
cam.data.type = "ORTHO"; cam.data.ortho_scale = CANVAS
cam.location = (0.0, -12.0, CANVAS / 2 - (CANVAS - GROUND)); cam.rotation_euler = (math.radians(90), 0, 0); sc.camera = cam
sc.render.resolution_x = sc.render.resolution_y = 1000
rig = next(o for o in sc.objects if o.type == "ARMATURE")
rig.rotation_euler = (0, 0, moves.FACING)
poser, prof = Poser(rig), retarget.profile(rig)
shoulder_z = poser.world("upper_arm_L").z


def scr(v):
    c = world_to_camera_view(sc, cam, v)
    return c.x * CANVAS - CANVAS / 2, c.y * CANVAS - (CANVAS - GROUND)


upright, head_k = (-3.0, 0.5) if cid == "kai" else (0.0, 1.0)
out = {}
for key, tgt in wall.TARGETS.items():
    base = wall.body(key, upright, head_k)
    base.update(wall.feet(moves, moves.BODY, moves.KAI_IDLE if cid == "kai" else moves.IDLE_BASE))
    res = {}
    for side, sign in (("L", 1), ("R", -1)):
        tz = shoulder_z * tgt[side]
        tx_target = tgt.get("x", wall.WALL_X)
        best = None

        def score(sw, fa, hd, low=28):
            spec = dict(base); spec.update(res)
            spec[f"upper_arm_{side}"] = [sw, sign * low, 0]; spec[f"forearm_{side}"] = [fa, 0, 0]; spec[f"hand_{side}"] = [hd, 0, 0]
            poser.apply(retarget.adapt(spec, prof))
            h0, h1 = poser.world(f"hand_{side}"), poser.world(f"hand_{side}", tail=True)
            px, pz = scr((h0 + h1) / 2)
            tx, _ = scr(h1)
            wx, _ = scr(h0)
            # palm centre on target; hand flat on the wall (wrist and fingertips at the same depth); nothing past it
            err = (math.hypot(px - tx_target, pz - tz) + (2.0 * abs(wx - tx) if "x" not in tgt else 0.0)
                   + 40 * max(0.0, max(tx, wx) - wall.TIP_MAX))
            return err
        for sw in range(-150, -9, 6):
            for fa in range(-130, 1, 6):
                for hd in (-80, -60, -35, -10):
                    e = score(sw, fa, hd)
                    if best is None or e < best[0]:
                        best = (e, sw, fa, hd)
        e, sw, fa, hd = best
        for d_sw in range(-5, 6, 1):          # refine
            for d_fa in range(-5, 6, 1):
                for hd2 in (hd - 10, hd, hd + 10):
                    e2 = score(sw + d_sw, fa + d_fa, hd2)
                    if e2 < best[0]:
                        best = (e2, sw + d_sw, fa + d_fa, hd2)
        e, sw, fa, hd = best
        res[f"upper_arm_{side}"] = [sw, sign * 28, 0]; res[f"forearm_{side}"] = [fa, 0, 0]; res[f"hand_{side}"] = [hd, 0, 0]
        print(f"FIT {cid} {key} {side}: swing {sw} forearm {fa} hand {hd} err {e:.4f} m", flush=True)
    out[key] = res
dst = ROOT / f"art/build/{cid}/qa/wall_arms.json"
dst.parent.mkdir(parents=True, exist_ok=True)
dst.write_text(json.dumps(out, indent=1))
print("WROTE", dst)

# ---- per-drawing solve for the push loop and the release (see wall.palm_track)
from timeline import Timeline  # noqa: E402
anims = moves.ANIMS
frames_out = {}
for clip in ("wall_push", "wall_release"):
    a = anims[clip]
    tl = Timeline(a["keys"], a["length"], loop=a.get("loop", False))
    frames_out[clip] = {}
    drawn = range(0, a["length"], 4) if clip == "wall_push" else range(0, a["length"] + 1)
    for f in drawn:
        tr = wall.palm_track(clip, f, a["length"])
        if tr is None:
            continue
        base = tl.sample(float(f))
        for k in [k for k in base if k.startswith(("upper_arm", "forearm", "hand_"))]:
            base.pop(k)
        res = {}
        for side, sign in (("L", 1), ("R", -1)):
            txg, zf = tr[side]
            tz = shoulder_z * zf
            best = None

            def sc2(sw, fa, hd):
                spec = dict(base); spec.update(res)
                spec[f"upper_arm_{side}"] = [sw, sign * 28, 0]; spec[f"forearm_{side}"] = [fa, 0, 0]; spec[f"hand_{side}"] = [hd, 0, 0]
                poser.apply(retarget.adapt(spec, prof))
                h0, h1 = poser.world(f"hand_{side}"), poser.world(f"hand_{side}", tail=True)
                px, pz = scr((h0 + h1) / 2); tx, _ = scr(h1); wx, _ = scr(h0)
                flat = 2.0 * abs(wx - tx) if txg >= wall.WALL_X - 1e-6 else 0.0
                return math.hypot(px - txg, pz - tz) + flat + 40 * max(0.0, max(tx, wx) - wall.TIP_MAX)
            for sw in range(-150, -9, 6):
                for fa in range(-135, 1, 6):
                    for hd in (-80, -55, -30, -5):
                        e = sc2(sw, fa, hd)
                        if best is None or e < best[0]:
                            best = (e, sw, fa, hd)
            e, sw, fa, hd = best
            for d1 in range(-5, 6):
                for d2 in range(-5, 6):
                    for d3 in (-10, 0, 10):
                        e2 = sc2(sw + d1, fa + d2, hd + d3)
                        if e2 < best[0]:
                            best = (e2, sw + d1, fa + d2, hd + d3)
            e, sw, fa, hd = best
            res[f"upper_arm_{side}"] = [sw, sign * 28, 0]; res[f"forearm_{side}"] = [fa, 0, 0]; res[f"hand_{side}"] = [hd, 0, 0]
        frames_out[clip][str(f)] = res
        print(f"FRAME {cid} {clip} {f}", flush=True)
fdst = ROOT / f"art/build/{cid}/qa/wall_frames.json"
fdst.write_text(json.dumps(frames_out, indent=1))
print("WROTE", fdst)

