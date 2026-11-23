"""Render one depth layer of the world as registered pass tiles for the paint compositor.

    blender -b art/source/world/<id>.blend -P tools/blender/render_world.py -- LAYER [--ppm 192] [--tile 1024]

Tiles are square, rendered at 2x with a margin (painted, then cropped, so ink lines never seam). Output:
art/build/world/passes/<LAYER>/NNN.exr + meta.json (for tools/art/paint.py) + tiles.json (placement).
Lighting matches the characters' sun (warm, high, from the camera side, turned a little to the right).
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
a = sys.argv[sys.argv.index("--") + 1:]
LAYER = a[0]
PPM = float(a[a.index("--ppm") + 1]) if "--ppm" in a else 192.0
TILE = int(a[a.index("--tile") + 1]) if "--tile" in a else 1024
MARGIN = 32
out = ROOT / "art/build/world/passes" / LAYER
out.mkdir(parents=True, exist_ok=True)

sc = bpy.context.scene
sc.render.engine = "CYCLES"
prefs = bpy.context.preferences.addons["cycles"].preferences
prefs.compute_device_type = "CUDA"; prefs.get_devices()
for d in prefs.devices:
    d.use = d.type == "CUDA"
sc.cycles.device = "GPU"; sc.cycles.samples = 10; sc.cycles.use_adaptive_sampling = True; sc.cycles.use_denoising = False  # tones are quantized by the painter
sc.cycles.max_bounces = 3
sc.render.film_transparent = True
res = (TILE + 2 * MARGIN) * 2
sc.render.resolution_x = sc.render.resolution_y = res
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
# Meadow Light (owner's clip): a raking sun from the upper left, a little from the camera side, so recesses, eaves,
# arcades and right-facing planes throw crisp shadows across sunlit white walls; the open sky fills them with blue
bg.inputs[0].default_value = (0.42, 0.56, 0.92, 1.0); bg.inputs[1].default_value = 0.42
sun = bpy.data.objects.new("key_sun", bpy.data.lights.new("key_sun", "SUN")); sc.collection.objects.link(sun)
# Painterly revamp (art/spec/world/lighting_bible.json): the sun from the upper left at ~35 degrees, a little from the
# camera side: light travel (0.655, 0.6, -0.459) in Blender space = Euler (36.87, -55, 0). Only its shadows and its
# n.l are baked (paint.py writes them as the sun mask); colour and strength are the runtime lights'.
sun.data.energy = 4.6; sun.data.angle = math.radians(2); sun.rotation_euler = (math.radians(36.87), math.radians(-55.0), 0)

for c in bpy.data.collections:
    c.hide_render = c.name != LAYER
if LAYER == "props":   # each prop alone, framed to its bounds; the world origin is its pivot
    sprops = []
    allp = [o for o in bpy.data.collections["props"].all_objects if o.type == "MESH"]
    cam = bpy.data.objects.new("prop_cam", bpy.data.cameras.new("prop_cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.rotation_euler = (math.radians(90), 0, 0)
    drawings = []
    for i, o in enumerate(allp):
        for p in allp:
            p.hide_render = p is not o
        pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        bx0, bx1 = min(p.x for p in pts), max(p.x for p in pts)
        bz0, bz1 = min(p.z for p in pts), max(p.z for p in pts)
        m = 0.12
        size = max(bx1 - bx0, bz1 - bz0) + 2 * m
        r = int(math.ceil(size * PPM)) * 2
        sc.render.resolution_x = sc.render.resolution_y = r
        cam.data.ortho_scale = size
        cx, cz = (bx0 + bx1) / 2, (bz0 + bz1) / 2
        cam.location = (cx, -60, cz)
        sc.render.filepath = str(out / f"{i:03d}.exr")
        bpy.ops.render.render(write_still=True)
        sprops.append({"i": i, "name": o.name, "x": cx - size / 2, "y": cz - size / 2, "size_m": size, "px": r // 2})
        drawings.append({"frame": i, "file": f"{i:03d}.exr"})
        print("prop", o.name, flush=True)
    classes = json.loads(sc.get("ochre_classes", "{}"))
    meta = {"name": "world_props", "fps": 24, "length": len(drawings), "loop": False, "res": 0, "px_per_m": PPM * 2,
            "ground_px": 0, "pivot_px": [0, 0], "materials": classes, "parts": {"world": 1},
            "class_rgb": json.loads(sc.get("ochre_class_rgb", "{}")), "drawings": drawings, "despeck": False}
    (out / "meta.json").write_text(json.dumps(meta, indent=1))
    (out / "tiles.json").write_text(json.dumps({"layer": "props", "ppm": PPM, "margin_px": 0, "props": sprops}, indent=1))
    print("DONE props", len(sprops), flush=True)
    raise SystemExit(0)
obs = [o for o in bpy.data.collections[LAYER].all_objects if o.type in ("MESH", "FONT")]
boxes = []
for o in obs:
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    boxes.append((min(p.x for p in pts), max(p.x for p in pts), min(p.z for p in pts), max(p.z for p in pts)))
x0, x1 = min(b[0] for b in boxes), max(b[1] for b in boxes)
z0, z1 = min(b[2] for b in boxes), max(b[3] for b in boxes)
tm = TILE / PPM
span = (TILE + 2 * MARGIN) / PPM
cam = bpy.data.objects.new("tile_cam", bpy.data.cameras.new("tile_cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"; cam.data.ortho_scale = span; cam.rotation_euler = (math.radians(90), 0, 0)
cam.data.clip_start, cam.data.clip_end = 0.1, 400

tiles, drawings = [], []
nx, nz = math.ceil((x1 - x0) / tm), math.ceil((z1 - z0) / tm)
i = 0
for iz in range(nz):
    for ix in range(nx):
        tx, tz = x0 + ix * tm, z0 + iz * tm
        import os
        if os.environ.get("ONLY_AT"):
            px_, pz_ = map(float, os.environ["ONLY_AT"].split(","))
            if not (tx <= px_ < tx + tm and tz <= pz_ < tz + tm):
                continue
        if not any(b[0] < tx + tm + 0.2 and b[1] > tx - 0.2 and b[2] < tz + tm + 0.2 and b[3] > tz - 0.2 for b in boxes):
            continue
        # RERENDER_X="a,b": walk the same grid (same tile numbers, full tiles.json) but render only tiles over [a, b]
        rr = os.environ.get("RERENDER_X")
        skip = False
        if rr:
            ra, rb = map(float, rr.split(","))
            skip = not (tx < rb and tx + tm > ra)
        cam.location = (tx + tm / 2, -60, tz + tm / 2)
        sc.render.filepath = str(out / f"{i:03d}.exr")
        if not skip:
            bpy.ops.render.render(write_still=True)
            print(f"RERENDERED {i}", flush=True) if rr else None
        tiles.append({"i": i, "x": tx, "y": tz, "size_m": tm})
        drawings.append({"frame": i, "file": f"{i:03d}.exr"})
        print(f"tile {LAYER} {i} at ({tx:.2f},{tz:.2f})", flush=True)
        i += 1

classes = json.loads(sc.get("ochre_classes", "{}"))
meta = {"name": f"world_{LAYER}", "fps": 24, "length": len(drawings), "loop": False, "res": res, "px_per_m": PPM * 2,
        "ground_px": 0, "pivot_px": [0, 0], "materials": classes, "parts": {"world": 1},
        "class_rgb": json.loads(sc.get("ochre_class_rgb", "{}")), "drawings": drawings, "despeck": False}
(out / "meta.json").write_text(json.dumps(meta, indent=1))
(out / "tiles.json").write_text(json.dumps({"layer": LAYER, "ppm": PPM, "tile_px": TILE, "margin_px": MARGIN, "tiles": tiles}, indent=1))
print("DONE", LAYER, len(tiles), "tiles", flush=True)
