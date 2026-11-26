"""Quick contact sheet of posed drawings (Workbench, flat colours, outlines): for checking acting before a paint run.

    blender -b art/source/characters/ishia/ishia_rig.blend -P tools/blender/pose_sheet.py -- \
        --moves ishia_moves --clips walk:0,3,6,9 idle:0 i_hip:0,30 --out sheet.png [--res 360]

Each drawing is posed exactly as render_frames.py poses it (timeline sample, feet, retarget, reach fix, coat drive,
spring-free), from the same orthographic camera, so what this shows is what the painter will receive."""
import argparse, importlib, json, math, sys
from pathlib import Path
import bpy
ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/blender")); sys.path.insert(0, str(ROOT / "tools/anim"))
from poser import Poser  # noqa
from timeline import Timeline  # noqa
import retarget  # noqa
a = argparse.ArgumentParser(); a.add_argument("--moves"); a.add_argument("--clips", nargs="+"); a.add_argument("--out"); a.add_argument("--res", type=int, default=360)
args = a.parse_args(sys.argv[sys.argv.index("--") + 1:])
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "MATERIAL"; sh.show_object_outline = True
sc.render.film_transparent = False
sh.background_type = "VIEWPORT"; sh.background_color = (0.86, 0.83, 0.76)
sh.color_type = "OBJECT" if False else "MATERIAL"; sh.show_cavity = True; sh.cavity_type = "BOTH"
sc.render.resolution_x = sc.render.resolution_y = args.res
cam = bpy.data.objects.new("pcam", bpy.data.cameras.new("pcam")); sc.collection.objects.link(cam)
cam.data.type = "ORTHO"; cam.data.ortho_scale = 2.25
cam.location = (0.0, -12.0, 2.25 / 2 - (2.25 - 2.0)); cam.rotation_euler = (math.radians(90), 0, 0); sc.camera = cam
rig = next(o for o in sc.objects if o.type == "ARMATURE")
moves = importlib.import_module(args.moves)
facing = math.degrees(getattr(moves, "FACING"))
poser = Poser(rig); prof = retarget.profile(rig)
tiles = []
out = Path(args.out); tmp = out.parent / (out.stem + "_tiles"); tmp.mkdir(parents=True, exist_ok=True)
for spec_s in args.clips:
    name, ts = spec_s.split(":")
    anim = moves.ANIMS[name]
    tl = Timeline(anim["keys"], anim["length"], loop=anim.get("loop", False))
    for t in [float(x) for x in ts.split(",")]:
        spec = tl.sample(t)
        if anim.get("foot_fn"):
            feet, _ = anim["foot_fn"](t); spec.update(feet)
        spec = retarget.adapt(spec, prof)
        yaw = spec.pop("yaw", 0.0)
        rig.rotation_euler = (0, 0, math.radians(facing + yaw))
        poser.apply(spec); retarget.fix_reach(poser, rig, spec); retarget.drive_coat(poser, rig, 0.0)
        f = tmp / f"{name}_{t:05.1f}.png"
        sc.render.filepath = str(f); bpy.ops.render.render(write_still=True)
        tiles.append((f"{name} {t:g}", str(f)))
json.dump(tiles, open(tmp / "tiles.json", "w"))
print("SHEET_TILES", len(tiles))
