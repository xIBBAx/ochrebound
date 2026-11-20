"""Quick look at a character: an orthographic turnaround in flat palette colours with outlines.

    blender -b art/source/characters/ishia/ishia.blend -P tools/blender/preview.py -- OUT.png [yaws] [pose.json]

yaws are degrees (0 = facing the camera). Used for checking the maquette, not for game frames.
"""
import json
import math
import sys

import bpy
from mathutils import Euler, Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]
yaws = [float(a) for a in (args[1] if len(args) > 1 else "0,70,90,180").split(",")]
pose = json.loads(open(args[2]).read()) if len(args) > 2 else {}

sc = bpy.context.scene
rig = next(o for o in sc.objects if o.type == "ARMATURE")
for name, rot in pose.items():
    pb = rig.pose.bones[name]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = Euler([math.radians(a) for a in rot])

sc.render.engine = "BLENDER_WORKBENCH"
sh = sc.display.shading
sh.light = "STUDIO"
sh.color_type = "MATERIAL"
sh.show_object_outline = True
sh.object_outline_color = (0.16, 0.11, 0.09)
sh.show_cavity = True
sh.cavity_type = "BOTH"
sh.show_specular_highlight = False
sc.render.film_transparent = False
sc.world = bpy.data.worlds.new("w") if sc.world is None else sc.world
sc.display.render_aa = "16"
sc.view_settings.view_transform = "Standard"

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
cam.data.type = "ORTHO"
cam.data.ortho_scale = 1.7
cam.location = (0, -6, 0.80)
cam.rotation_euler = (math.radians(90), 0, 0)
sc.camera = cam
sc.render.resolution_x = 900
sc.render.resolution_y = 1000

import os
import tempfile
tmp = tempfile.mkdtemp()
files = []
for i, y in enumerate(yaws):
    rig.rotation_euler = (0, 0, math.radians(y))
    sc.render.filepath = os.path.join(tmp, f"v{i}.png")
    bpy.ops.render.render(write_still=True)
    files.append(sc.render.filepath)

# stitch side by side
imgs = [bpy.data.images.load(f) for f in files]
W, H = imgs[0].size
sheet = bpy.data.images.new("sheet", W * len(imgs), H)
import numpy as np
buf = np.zeros((H, W * len(imgs), 4), np.float32)
for i, im in enumerate(imgs):
    px = np.array(im.pixels[:], np.float32).reshape(H, W, 4)
    buf[:, i * W:(i + 1) * W] = px
sheet.pixels = buf.ravel()
sheet.filepath_raw = out
sheet.file_format = "PNG"
sheet.save()
print("wrote", out)
