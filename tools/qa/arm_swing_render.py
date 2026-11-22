"""Render the isolated arm swing (rest, near arm forward, near arm back, far arm forward) from the game's side camera with
plain material colours (Workbench), so a garment patch that travels with the arm, or a sleeve left behind, is visible.
    blender -b <rig.blend> -P tools/qa/arm_swing_render.py -- OUT_PREFIX"""
import bpy, sys, math
from mathutils import Euler, Vector
out = sys.argv[sys.argv.index("--") + 1]
sc = bpy.context.scene
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "MATERIAL"
sc.display.shading.show_object_outline = True
sc.render.resolution_x = 480; sc.render.resolution_y = 720; sc.render.film_transparent = False
cam_data = bpy.data.cameras.new("probe"); cam_data.type = "ORTHO"; cam_data.ortho_scale = 1.7
cam = bpy.data.objects.new("probe", cam_data); sc.collection.objects.link(cam); sc.camera = cam
FLIP = "--flip" in sys.argv
rig.rotation_euler = (0, 0, math.radians(90 if FLIP else -90))   # side view; --flip shows the other side
cam.location = (0, -6, 0.78); cam.rotation_euler = (math.radians(90), 0, 0)
def reset():
    for pb in rig.pose.bones: pb.rotation_mode = "XYZ"; pb.rotation_euler = Euler((0, 0, 0)); pb.location = (0, 0, 0)
cases = [("rest", None, 0, 0), ("R_fwd", "R", -65, -90), ("R_back", "R", 60, -40), ("L_fwd", "L", -65, -90), ("L_back", "L", 60, -40)]
for name, S, sw, el in cases:
    reset()
    if S:
        rig.pose.bones[f"upper_arm_{S}"].rotation_euler = Euler((math.radians(sw), 0, 0))
        rig.pose.bones[f"forearm_{S}"].rotation_euler = Euler((math.radians(el), 0, 0))
    bpy.context.view_layer.update()
    sc.render.filepath = f"{out}_{name}.png"; bpy.ops.render.render(write_still=True)
print("rendered", out)
