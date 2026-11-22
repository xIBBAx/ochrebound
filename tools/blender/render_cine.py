"""Render a perspective view of a prologue set's planes for the cinematic plates (cinematic/seedance), through the
same passes and paint compositor as the prologue (render_prologue.py), with a camera aimed at a target.

    blender -b art/source/world/margin_stage0.blend -P tools/blender/render_cine.py -- --name copyhouse_low
        --cam 397.4,-2.2,2.4 --at 400.6,11.0,9.0 --lens 30 --planes pro_t2_bg,pro_t2_mid [--res 3840x2160] [--preview]
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
a = sys.argv[sys.argv.index("--") + 1:]
arg = lambda k, d=None: a[a.index(k) + 1] if k in a else d
name = arg("--name"); planes = arg("--planes").split(",")
cam_at = Vector([float(v) for v in arg("--cam").split(",")]); look = Vector([float(v) for v in arg("--at").split(",")])
lens = float(arg("--lens", "32")); res = tuple(int(v) for v in arg("--res", "3840x2160").split("x"))
samples = int(arg("--samples", "12")); preview = "--preview" in a
OUT = ROOT / "art/build/cinematic" / ("preview" if preview else "passes")

sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y = res
sc.render.film_transparent = True
if preview:
    sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "MATERIAL"
    sc.render.image_settings.file_format = "PNG"
else:
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "CUDA"; prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "CUDA"
    sc.cycles.device = "GPU"; sc.cycles.samples = samples; sc.cycles.use_adaptive_sampling = True; sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 3
    ims = sc.render.image_settings
    if hasattr(ims, "media_type"):
        ims.media_type = "MULTI_LAYER_IMAGE"
    ims.file_format = "OPEN_EXR_MULTILAYER"; ims.color_depth = "32"; ims.exr_codec = "ZIP"
    sc.view_settings.view_transform = "Standard"
    vl = sc.view_layers[0]
    for pss in ("diffuse_color", "diffuse_direct", "diffuse_indirect", "normal", "z", "material_index", "object_index", "ambient_occlusion"):
        setattr(vl, f"use_pass_{pss}", True)
    if "rest" not in [x.name for x in vl.aovs]:
        aov = vl.aovs.add(); aov.name = "rest"; aov.type = "COLOR"
    sc.world = sc.world or bpy.data.worlds.new("world")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.62, 0.66, 0.74, 1.0); bg.inputs[1].default_value = 0.55
    sun = bpy.data.objects.new("key_sun", bpy.data.lights.new("key_sun", "SUN")); sc.collection.objects.link(sun)
    sun.data.energy = 3.2; sun.data.angle = math.radians(7)
    sun.rotation_euler = tuple(math.radians(v) for v in [float(x) for x in arg("--sun", "32,0,-26").split(",")])

cam = bpy.data.objects.new("cine_cam", bpy.data.cameras.new("cine_cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.clip_start, cam.data.clip_end = 0.1, 300; cam.data.lens = lens
cam.location = cam_at
cam.rotation_euler = (look - cam_at).to_track_quat("-Z", "Y").to_euler()
classes = json.loads(sc.get("ochre_classes", "{}"))
for plane in planes:
    for c in bpy.data.collections:
        c.hide_render = c.name != plane
    out = OUT / f"{name}_{plane}"
    out.mkdir(parents=True, exist_ok=True)
    sc.render.filepath = str(out / ("000.png" if preview else "000.exr"))
    bpy.ops.render.render(write_still=True)
    meta = {"name": f"cine_{name}_{plane}", "fps": 24, "length": 1, "loop": False, "res": res[0], "px_per_m": 0,
            "ground_px": 0, "pivot_px": [0, 0], "materials": classes, "parts": {"world": 1},
            "class_rgb": json.loads(sc.get("ochre_class_rgb", "{}")), "drawings": [{"frame": 0, "file": "000.exr"}], "despeck": False,
            "camera": {"location": list(cam.location), "look_at": list(look), "focal_mm": lens, "res": list(res)}}
    (out / "meta.json").write_text(json.dumps(meta, indent=1))
    print("PLANE", plane, out, flush=True)
print("CINE_DONE", flush=True)
