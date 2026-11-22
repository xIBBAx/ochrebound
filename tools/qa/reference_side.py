"""Side-view study of a downloaded reference clip (KinemIQ / Quaternius / 100STYLE GLB): put the clip on the viewer's
character, render every frame from an orthographic side camera at the clip's own frame rate (Workbench, plain), and
measure per frame: hands relative to the pelvis (forward/back, height), each foot's height and horizontal speed
(contact = foot low and still), pelvis height, trunk lean. Study only; nothing here is shipped.
    blender -b -P tools/qa/reference_side.py -- CHARACTER.glb CLIP.glb OUT_DIR [--every N]"""
import bpy, sys, json, math, os
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
char_glb, clip_glb, out = a[0], a[1], a[2]
every = int(a[a.index("--every") + 1]) if "--every" in a else 1
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=char_glb)
char_arm = next(o for o in sc.objects if o.type == "ARMATURE")
before = set(bpy.data.actions)
bpy.ops.import_scene.gltf(filepath=clip_glb)
clip_objs = [o for o in sc.objects if o.type == "ARMATURE" and o is not char_arm]
acts = [x for x in bpy.data.actions if x not in before]
act = acts[0] if acts else (clip_objs[0].animation_data.action if clip_objs and clip_objs[0].animation_data else None)
for o in list(sc.objects):
    if o.type == "ARMATURE" and o is not char_arm:
        for c in o.children_recursive: bpy.data.objects.remove(c, do_unlink=True)
        bpy.data.objects.remove(o, do_unlink=True)
char_arm.animation_data_create()
char_arm.animation_data.action = act
try:
    slot = act.slots[0] if hasattr(act, "slots") and len(act.slots) else None
    if slot is not None: char_arm.animation_data.action_slot = slot
except Exception:
    pass
f0, f1 = [int(x) for x in act.frame_range]
fps = sc.render.fps
bones = {b.name.lower(): b.name for b in char_arm.pose.bones}
def find(*keys):
    for k in keys:
        for low, real in bones.items():
            if all(p in low for p in k.split("&")): return real
    return None
B = {"hips": find("pelvis", "hips"), "head": find("head"), "hand_l": find("hand&l", "hand_l"), "hand_r": find("hand&r", "hand_r"),
     "foot_l": find("foot&l", "foot_l"), "foot_r": find("foot&r", "foot_r"), "ball_l": find("ball&l", "toe&l"), "ball_r": find("ball&r", "toe&r"),
     "neck": find("neck")}
# camera: orthographic, looking along +X so the character's forward (Y in glTF-imported scenes, -Y after import) is horizontal
cam_d = bpy.data.cameras.new("side"); cam_d.type = "ORTHO"; cam_d.ortho_scale = 2.6
cam = bpy.data.objects.new("side", cam_d); sc.collection.objects.link(cam); sc.camera = cam
sc.render.engine = "BLENDER_WORKBENCH"; sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "SINGLE"
sc.display.shading.single_color = (0.55, 0.5, 0.45); sc.display.shading.show_object_outline = True
sc.render.resolution_x = 520; sc.render.resolution_y = 600; sc.render.film_transparent = False
world = bpy.data.worlds.new("w"); sc.world = world; world.color = (0.93, 0.9, 0.84)
rows = []
def W(name): return char_arm.matrix_world @ char_arm.pose.bones[name].head
# forward = the clip's own travel or, for clips in place, the direction the head is in front of the neck/pelvis,
# so the camera is truly side-on (on the character's right: forward runs to the right of the frame)
sc.frame_set(f0); h0 = W(B["hips"]); sc.frame_set(f1); h1 = W(B["hips"])
fwd = Vector((h1.x - h0.x, h1.y - h0.y, 0))
if fwd.length < 0.2:
    sc.frame_set(f0)
    lh, rh = W(B["foot_l"]), W(B["foot_r"])
    lat = Vector((lh.x - rh.x, lh.y - rh.y, 0))           # left foot minus right foot: the body's left
    fwd = Vector((-lat.y, lat.x, 0)) if lat.length > 1e-3 else Vector((0, -1, 0))   # forward = left rotated -90 deg
fwd.normalize()
right = Vector((fwd.y, -fwd.x, 0))
view = -right                                                # camera on the right side looks toward the body's left
yaw = math.atan2(-view.x, view.y)                     # camera rot (90,0,yaw) looks along (-sin yaw, cos yaw, 0)
for f in range(f0, f1 + 1, every):
    sc.frame_set(f)
    hips = W(B["hips"])
    cam.location = (hips.x + right.x * 6.0, hips.y + right.y * 6.0, 0.95)
    cam.rotation_euler = (math.radians(90), 0, yaw)
    along = lambda p: round((p - hips).dot(fwd), 4)
    r = {"f": f, "t": round((f - f0) / fps, 4), "hips": [round(hips.dot(fwd), 4), round(hips.z, 4)]}
    for k in ("hand_l", "hand_r", "foot_l", "foot_r", "ball_l", "ball_r", "head", "neck"):
        if B.get(k): p = W(B[k]); r[k] = [along(p), round(p.z, 4), round(p.dot(fwd), 4)]
    rows.append(r)
    sc.render.filepath = f"{out}/{f:04d}.png"; bpy.ops.render.render(write_still=True)
json.dump({"forward": [round(fwd.x, 3), round(fwd.y, 3)], "clip": os.path.basename(clip_glb), "fps": fps, "frames": [f0, f1], "bones": B, "rows": rows}, open(f"{out}/measure.json", "w"), indent=1)
print("REFERENCE_DONE", clip_glb, f0, f1, fps)
