"""Workbench preview of named props from the world blend (pose checks before the Cycles render).
    blender -b art/source/world/margin_stage0.blend -P tools/qa/props_preview.py -- OUT_DIR PREFIX [PREFIX...]"""
import bpy, sys, math, os
a = sys.argv[sys.argv.index("--") + 1:]
out, prefixes = a[0], a[1:]
os.makedirs(out, exist_ok=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "MATERIAL"
sc.display.shading.show_object_outline = True
sc.render.resolution_x = 360; sc.render.resolution_y = 420; sc.render.film_transparent = False
cd = bpy.data.cameras.new("pv"); cd.type = "ORTHO"; cd.ortho_scale = 2.3
cam = bpy.data.objects.new("pv", cd); sc.collection.objects.link(cam); sc.camera = cam
objs = [o for o in bpy.data.objects if o.type == "MESH"]
for o in objs: o.hide_render = True
for o in sorted(objs, key=lambda o: o.name):
    if not any(o.name.startswith(p) for p in prefixes): continue
    o.hide_render = False
    bb = [o.matrix_world @ __import__("mathutils").Vector(c) for c in o.bound_box]
    cx = (min(v.x for v in bb) + max(v.x for v in bb)) / 2; cz = (min(v.z for v in bb) + max(v.z for v in bb)) / 2
    h = max(max(v.z for v in bb) - min(v.z for v in bb), max(v.x for v in bb) - min(v.x for v in bb))
    cd.ortho_scale = max(2.0, h * 1.15)
    cam.location = (cx, -8, cz); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.render.filepath = f"{out}/{o.name}.png"; bpy.ops.render.render(write_still=True)
    o.hide_render = True
print("previewed", out)
