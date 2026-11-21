"""Render a character's animations as registered pass frames for the paint compositor.

    blender -b art/source/characters/ishia/ishia.blend -P tools/blender/render_frames.py -- \
        --moves ishia_moves --anims run,idle [--res 1152] [--samples 48] [--out art/build/ishia/passes]

Every drawing of every animation is rendered by the same orthographic camera at the same scale with the
character's root on the same pixel, so frames register by construction: ground row, world-unit scale,
camera angle and pivot never drift. Per animation it writes <anim>/NNN.exr (multilayer passes) and
<anim>/meta.json (exposure sheet, anchors in pixels, foot positions for slide checks).
"""
import argparse
import importlib
import json
import math
import sys
from pathlib import Path

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/blender"))
sys.path.insert(0, str(ROOT / "tools/anim"))
from poser import Poser  # noqa: E402
from timeline import Timeline, exposures, spring_chain  # noqa: E402
import retarget  # noqa: E402

CANVAS_M = 2.25          # metres covered by the square frame
GROUND_FROM_TOP = 2.0    # ground line, metres below the top edge
FACING_DEG = 70.0        # character turned from the camera: facing screen-right, 20 degrees toward us


def parse():
    a = argparse.ArgumentParser()
    a.add_argument("--moves", required=True)
    a.add_argument("--anims", default="")
    a.add_argument("--res", type=int, default=1152)
    a.add_argument("--samples", type=int, default=48)
    a.add_argument("--out", default="")
    a.add_argument("--frames", default="", help="only these drawing frames, e.g. 0,6")
    a.add_argument("--dry", action="store_true", help="write meta.json only (no renders)")
    return a.parse_args(sys.argv[sys.argv.index("--") + 1:])


def setup_scene(res, samples):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "CUDA"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "CUDA"
    sc.cycles.device = "GPU"
    sc.cycles.samples = samples
    sc.cycles.use_adaptive_sampling = True
    sc.cycles.adaptive_threshold = 0.02
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 3
    sc.cycles.diffuse_bounces = 2
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    ims = sc.render.image_settings
    if hasattr(ims, "media_type"):  # Blender 5: multilayer is a media type
        ims.media_type = "MULTI_LAYER_IMAGE"
        ims.file_format = "OPEN_EXR_MULTILAYER"
    else:
        ims.file_format = "OPEN_EXR_MULTILAYER"
    sc.render.image_settings.color_depth = "32"
    sc.render.image_settings.exr_codec = "ZIP"
    sc.view_settings.view_transform = "Standard"
    vl = sc.view_layers[0]
    vl.use_pass_diffuse_color = True
    vl.use_pass_diffuse_direct = True
    vl.use_pass_diffuse_indirect = True
    vl.use_pass_normal = True
    vl.use_pass_z = True
    vl.use_pass_material_index = True
    vl.use_pass_object_index = True
    vl.use_pass_ambient_occlusion = True
    if "rest" not in [a.name for a in vl.aovs]:
        aov = vl.aovs.add()
        aov.name = "rest"
        aov.type = "COLOR"
    sc.world = sc.world or bpy.data.worlds.new("world")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.62, 0.64, 0.72, 1.0)
    bg.inputs[1].default_value = 0.55
    sc.world.light_settings.distance = 0.12

    cam = bpy.data.objects.get("render_cam") or bpy.data.objects.new("render_cam", bpy.data.cameras.new("render_cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = CANVAS_M
    # the frame's centre sits CANVAS/2 above its bottom edge, which is (CANVAS - GROUND_FROM_TOP) below ground
    cam.location = (0.0, -12.0, CANVAS_M / 2 - (CANVAS_M - GROUND_FROM_TOP))
    cam.rotation_euler = (math.radians(90), 0, 0)
    cam.data.clip_start, cam.data.clip_end = 0.1, 30
    sc.camera = cam

    sun = bpy.data.objects.get("key_sun")
    if sun is None:
        sun = bpy.data.objects.new("key_sun", bpy.data.lights.new("key_sun", "SUN"))
        sc.collection.objects.link(sun)
    sun.data.energy = 3.2
    sun.data.angle = math.radians(7)
    sun.rotation_euler = (math.radians(30), 0, 0)  # from the camera side, high: symmetric so sprites can mirror
    return sc, cam


def to_px(sc, cam, co, res):
    v = world_to_camera_view(sc, cam, Vector(co))
    return [round(v.x * res, 2), round((1 - v.y) * res, 2)]


def main():
    args = parse()
    sc, cam = setup_scene(args.res, args.samples)
    rig = next(o for o in sc.objects if o.type == "ARMATURE")
    moves = importlib.import_module(args.moves)
    facing_deg = math.degrees(getattr(moves, "FACING", math.radians(FACING_DEG)))
    rig.rotation_euler = (0, 0, math.radians(facing_deg))
    poser = Poser(rig)
    prof = retarget.profile(rig)
    anchors = json.loads(rig.get("ochre_anchors", "{}"))
    cid = rig.name.split("_")[0]
    out_root = Path(args.out) if args.out else ROOT / "art/build" / cid / "passes"
    names = [n for n in args.anims.split(",") if n] or list(moves.ANIMS)
    for name in names:
        anim = moves.ANIMS[name]
        tl = Timeline(anim["keys"], anim["length"], loop=anim.get("loop", False))
        L = anim["length"]
        loop = anim.get("loop", False)
        foot_fn = anim.get("foot_fn")
        # Sample grid: travelling cycles are drawn densely (anim["drawings"] evenly over the loop) so the game
        # can pick drawings by distance travelled; velocity-indexed clips list their own sample times.
        if anim.get("samples"):
            times = [float(t) for t in anim["samples"]]
            holds = anim.get("holds") or [1] * len(times)
            sheet = list(zip(times, holds))
        elif anim.get("drawings"):
            n = int(anim["drawings"])
            sheet = [(i * L / n, L / n) for i in range(n)]
        else:
            sheet = [(float(f), h) for f, h in exposures(anim.get("exposures", "twos"), L)]
        grid = [t for t, _h in sheet] if (anim.get("drawings") or anim.get("samples")) else [float(f) for f in range(L)]
        fps_grid = (len(grid) / anim["cycle_s"]) if anim.get("cycle_s") else (24.0 * len(grid) / L if anim.get("drawings") else 24.0)
        speed = anim.get("speed", 0.0)
        per_unit = speed / 24.0 if speed else 0.0

        def pose_at(t):
            spec = tl.sample(t)
            if foot_fn is not None:
                feet, planted = foot_fn(t)
                spec.update(feet)
            else:
                planted = anim.get("planted", {}).get(str(int(t)), [])
            return retarget.adapt(spec, prof), planted

        travel = anim.get("travel")
        if travel is None or len(travel) != len(grid):
            step = (grid[1] - grid[0]) if len(grid) > 1 else 1.0
            travel = [per_unit * step] * len(grid)
        # pass 1: carrier motion for follow-through
        head_pitch, head_z, hip_fwd, hip_z = [], [], [], []
        x = 0.0
        for f in range(len(grid)):
            spec, _pl = pose_at(grid[f])
            spec.pop("yaw", None)
            poser.apply(spec)
            retarget.fix_reach(poser, rig, spec)
            h = poser.world("head", tail=True)
            p = poser.world("hips")
            head_pitch.append(spec.get("head", [0, 0, 0])[0] + spec.get("neck", [0, 0, 0])[0]
                              + spec.get("chest", [0, 0, 0])[0])
            x += travel[f]
            head_z.append(h.z)
            hip_fwd.append(x)
            hip_z.append(p.z)

        def d2(seq):
            n = len(seq)
            if anim.get("loop"):
                return [seq[(i + 1) % n] - 2 * seq[i] + seq[i - 1] for i in range(n)]
            return [0.0] + [seq[i + 1] - 2 * seq[i] + seq[i - 1] for i in range(1, n - 1)] + [0.0]
        if loop:
            # remove the steady forward travel so the loop closes; keep its wobble
            mean = sum(travel) / len(grid)
            hip_fwd = [hip_fwd[i] - mean * (i + 1) for i in range(len(grid))]
        pony_drive = [math.radians(a) * 0.9 + 1.6 * z for a, z in zip(d2(head_pitch), d2(head_z))]
        pony = spring_chain(pony_drive, fps=fps_grid, stiffness=150, damping=11, gain=1.0, loop=loop)
        sat_drive = [-(6.0 * a) + 2.0 * z for a, z in zip(d2(hip_fwd), d2(hip_z))]
        sat = spring_chain(sat_drive, fps=fps_grid, stiffness=120, damping=9, gain=1.0, loop=loop)
        lift = anim.get("pony_lift", min(28.0, speed * 3.0))
        gi = {t: i for i, t in enumerate(grid)}
        only = {int(v) for v in args.frames.split(",") if v}
        out = out_root / name
        out.mkdir(parents=True, exist_ok=True)
        meta = {"name": name, "fps": 24, "length": L, "loop": loop, "speed_mps": speed,
                "stride_m": float(anim.get("stride_m", 0.0)), "index": anim.get("index", "time"),
                "canvas_m": CANVAS_M, "res": args.res, "px_per_m": args.res / CANVAS_M,
                "ground_px": args.res * GROUND_FROM_TOP / CANVAS_M, "pivot_px": [args.res / 2, args.res * GROUND_FROM_TOP / CANVAS_M],
                "facing": "right", "drawings": [],
                "materials": json.loads(rig.get("ochre_materials", "{}")),
                "parts": json.loads(rig.get("ochre_parts", "{}")),
                "class_rgb": json.loads(rig.get("ochre_class_rgb", "{}"))}
        for i, (f, hold) in enumerate(sheet):
            spec, planted = pose_at(f)
            k = gi.get(f, min(int(f), len(grid) - 1))
            spec["ponytail"] = [lift + math.degrees(pony[k]) * -1.0, 0, 0]
            spec["satchel"] = [math.degrees(sat[k]) + anim.get("satchel_lean", 0.0), 0, 0]
            yaw = spec.pop("yaw", 0.0)
            rig.rotation_euler = (0, 0, math.radians(facing_deg + yaw))
            poser.apply(spec)
            rec_drop = retarget.fix_reach(poser, rig, spec)
            retarget.drive_coat(poser, rig, lag_deg=-1.4 * math.degrees(sat[k]))
            dense = bool(anim.get("drawings") or anim.get("samples"))
            fi = i if dense else int(f)
            rec = {"frame": fi, "t": round(f, 4), "hold": hold, "file": f"{fi:03d}.exr", "yaw": yaw, "reach_drop_m": round(rec_drop, 4)}
            for an, a in anchors.items():
                rec[an] = to_px(sc, cam, poser.world(a["bone"], a["co"]), args.res)
            for t in ("L", "R"):
                rec[f"ankle_{t}"] = to_px(sc, cam, poser.world(f"foot_{t}"), args.res)
            rec["planted"] = planted
            meta["drawings"].append(rec)
            if only and fi not in only:
                continue
            if args.dry:
                continue
            sc.render.filepath = str(out / f"{fi:03d}.exr")
            bpy.ops.render.render(write_still=True)
            print(f"rendered {name} {fi:03d} (t {f:.2f})", flush=True)
        (out / "meta.json").write_text(json.dumps(meta, indent=1))


main()
