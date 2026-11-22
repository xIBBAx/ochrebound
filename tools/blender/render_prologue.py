"""Render the illustrated prologue's planes ("Before the choice") for the paint compositor.

    blender -b art/source/world/margin_stage0.blend -P tools/blender/render_prologue.py -- [--res 2400x1350] [--samples 12] [--preview]

One perspective camera per tableau; each plane (pro_<t>_bg / mid / near, tools/blender/prologue_kit.py) is rendered
ALONE from that same camera, so the planes register exactly and each is complete behind what covers it (the layered
representation of Wang and Adelson): the engine slides them at their own parallax and no hole can open. Output:
art/build/prologue/passes/<t>_<plane>/000.exr + meta.json, the same passes the world uses, so tools/art/paint.py paints
them in the town's gouache. --preview renders Workbench PNGs instead (the animatic's blocking frames).
"""
import json
import math
import sys
from pathlib import Path

import bpy

ROOT = Path(__file__).resolve().parents[2]
a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
res = tuple(int(v) for v in (a[a.index("--res") + 1] if "--res" in a else "2400x1350").split("x"))
samples = int(a[a.index("--samples") + 1]) if "--samples" in a else 12
preview = "--preview" in a
OUT = ROOT / "art/build/prologue" / ("preview" if preview else "passes")
SETS = {"t1": 300.0, "t2": 400.0, "t3": 500.0}
# camera per tableau: location offset from the set's x, rotation (deg), focal length (mm)
CAMS = {
    "t1": ((-0.45, -4.3, 1.8), (85.0, 0.0, 0.0), 32.0),     # close on the plan; the lamp at the left edge
    "t2": ((0.0, -7.0, 1.2), (96.0, 0.0, 0.0), 32.0),      # the copies large on the sill, the Copyhouse on its cliff behind
    "t3": ((0.0, -8.4, 1.7), (87.5, 0.0, 0.0), 35.0),      # over the parapet to the roofs, the Copyhouse small and pale
}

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
    sun.data.energy = 3.2; sun.data.angle = math.radians(7); sun.rotation_euler = (math.radians(32), 0, math.radians(-26))

cam = bpy.data.objects.new("pro_cam", bpy.data.cameras.new("pro_cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.clip_start, cam.data.clip_end = 0.1, 200
classes = json.loads(sc.get("ochre_classes", "{}"))
for t, X in SETS.items():
    (ox, oy, oz), (rx, ry, rz), focal = CAMS[t]
    cam.location = (X + ox, oy, oz); cam.rotation_euler = tuple(math.radians(v) for v in (rx, ry, rz)); cam.data.lens = focal
    for plane in ("bg", "mid", "near"):
        name = f"pro_{t}_{plane}"
        for c in bpy.data.collections:
            c.hide_render = c.name != name
        out = OUT / f"{t}_{plane}"
        out.mkdir(parents=True, exist_ok=True)
        sc.render.filepath = str(out / ("000.png" if preview else "000.exr"))
        bpy.ops.render.render(write_still=True)
        meta = {"name": f"prologue_{t}_{plane}", "fps": 24, "length": 1, "loop": False, "res": res[0], "px_per_m": 0,
                "ground_px": 0, "pivot_px": [0, 0], "materials": classes, "parts": {"world": 1},
                "class_rgb": json.loads(sc.get("ochre_class_rgb", "{}")), "drawings": [{"frame": 0, "file": "000.exr"}], "despeck": False,
                "camera": {"location": list(cam.location), "rotation_deg": [rx, ry, rz], "focal_mm": focal, "res": list(res)}}
        (out / "meta.json").write_text(json.dumps(meta, indent=1))
        print("PLANE", name, flush=True)
print("PROLOGUE_DONE", OUT, flush=True)
