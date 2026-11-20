"""Inspect an incoming maquette GLB: orientation, scale, and a turnaround plus face/hand close-ups.

    blender -b --factory-startup -P tools/blender/inspect_maquette.py -- IN.glb OUT_DIR

Renders with Workbench (texture colour, flat studio light) so the review shows the model's real albedo and form,
not our paint pipeline. Writes turnaround.png, closeups.png and stats.json.
"""
import json
import math
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = Path(argv[0]), Path(argv[1])
out.mkdir(parents=True, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(src))
ob = next(o for o in bpy.context.scene.objects if o.type == "MESH")
me = ob.data
mw = ob.matrix_world
vs = [mw @ v.co for v in me.vertices]
lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
size = hi - lo
bm = bmesh.new(); bm.from_mesh(me)
loose = sum(1 for v in bm.verts if not v.link_edges)
nonman = sum(1 for e in bm.edges if not e.is_manifold)
bm.free()
stats = {"verts": len(me.vertices), "faces": len(me.polygons), "min": list(lo), "max": list(hi), "size": list(size),
         "nonmanifold_edges": nonman, "loose_verts": loose,
         "images": [(i.name, list(i.size)) for i in bpy.data.images]}
(out / "stats.json").write_text(json.dumps(stats, indent=2))
print("STATS", json.dumps(stats))

sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sh = sc.display.shading
sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_cavity = True; sh.cavity_type = "BOTH"
sh.show_specular_highlight = False
sc.render.film_transparent = False
sc.world = bpy.data.worlds.new("w"); sc.world.color = (1, 1, 1)
sc.render.resolution_x, sc.render.resolution_y = 768, 1024

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = "ORTHO"
center = (lo + hi) / 2
H = size.z


def shoot(path, yaw_deg, target, ortho, res=(768, 1024)):
    sc.render.resolution_x, sc.render.resolution_y = res
    cam.data.ortho_scale = ortho
    a = math.radians(yaw_deg)
    d = Vector((math.sin(a), -math.cos(a), 0.0))  # yaw 0 = camera at -Y looking +Y (Blender front)
    cam.location = target + d * 5.0
    cam.rotation_euler = (math.radians(90), 0, a)
    sc.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


views = [0, 45, 90, 180, 270]
for y in views:
    shoot(out / f"turn_{y:03d}.png", y, center, H * 1.08)
# close-ups: face, and both hands from front and from 45 deg
head = Vector((center.x, center.y, hi.z - H * 0.10))
shoot(out / "face_000.png", 0, head, H * 0.24, (768, 768))
shoot(out / "face_045.png", 45, head, H * 0.24, (768, 768))
hand_z = lo.z + H * 0.47
for side, sx in (("R", lo.x + size.x * 0.12), ("L", hi.x - size.x * 0.12)):
    p = Vector((sx, center.y, hand_z))
    shoot(out / f"hand_{side}_000.png", 0, p, H * 0.20, (768, 768))
    shoot(out / f"hand_{side}_090.png", 90 if side == "L" else 270, p, H * 0.20, (768, 768))
print("DONE")
