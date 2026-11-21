"""Whole-level preview of the world blend, one image per depth layer plus a stack (Cycles, few samples).

    blender -b art/source/world/margin_stage0.blend -P tools/qa/world_preview.py -- OUT_DIR [PPM]
Judges composition and variety before committing GPU time to the full tile render.
"""
import math
import sys
from pathlib import Path

import bpy

a = sys.argv[sys.argv.index("--") + 1:]
out = Path(a[0]); out.mkdir(parents=True, exist_ok=True)
ppm = float(a[1]) if len(a) > 1 else 22.0
X0, X1, Z0, Z1 = -7.0, 109.0, -7.5, 16.5
sc = bpy.context.scene
sc.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences
prefs.compute_device_type = "CUDA"; prefs.get_devices()
for d in prefs.devices:
    d.use = d.type == "CUDA"
sc.cycles.device = "GPU"; sc.cycles.samples = 12; sc.cycles.use_denoising = False
sc.render.film_transparent = True
sc.render.resolution_x = int((X1 - X0) * ppm); sc.render.resolution_y = int((Z1 - Z0) * ppm)
sc.view_settings.view_transform = "Standard"
sc.world = sc.world or bpy.data.worlds.new("world"); sc.world.use_nodes = True
bg = sc.world.node_tree.nodes.get("Background"); bg.inputs[0].default_value = (0.62, 0.66, 0.74, 1); bg.inputs[1].default_value = 0.55
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sc.collection.objects.link(sun)
sun.data.energy = 3.2; sun.data.angle = math.radians(7); sun.rotation_euler = (math.radians(32), 0, math.radians(-26))
cam = bpy.data.objects.new("pcam", bpy.data.cameras.new("pcam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"; cam.data.ortho_scale = X1 - X0
cam.location = ((X0 + X1) / 2, -30, (Z0 + Z1) / 2); cam.rotation_euler = (math.radians(90), 0, 0)
cam.data.clip_end = 100
layers = [c.name for c in bpy.data.collections if c.name in ("far", "mid", "near", "play", "fore")]
for L in layers + ["stack"]:
    for c in bpy.data.collections:
        c.hide_render = (c.name != L) if L != "stack" else (c.name == "props")
    sc.render.filepath = str(out / f"{L}.png")
    bpy.ops.render.render(write_still=True)
    print("PREVIEW", L, flush=True)
# optional close-up: WORLD_PREVIEW_REGION="x0,x1,z0,z1,ppm" renders the play+near+fore stack of that window
import os
reg = os.environ.get("WORLD_PREVIEW_REGION")
if reg:
    x0, x1, z0, z1, p2 = [float(v) for v in reg.split(",")]
    sc.render.resolution_x = int((x1 - x0) * p2); sc.render.resolution_y = int((z1 - z0) * p2)
    cam.data.ortho_scale = max(x1 - x0, z1 - z0)
    cam.location = ((x0 + x1) / 2, -30, (z0 + z1) / 2)
    for c in bpy.data.collections:
        c.hide_render = c.name == "props"
    sc.render.filepath = str(out / f"region_{int(x0)}_{int(x1)}.png")
    bpy.ops.render.render(write_still=True)
    print("PREVIEW region", flush=True)
