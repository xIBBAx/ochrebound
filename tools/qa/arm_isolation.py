"""Isolated arm test (motion steer step 3.1): pose ONE arm through a forward and a back swing with elbow flex while the
torso, pelvis, legs and garments stay at rest; measure which vertices of the body mesh move, by the group that dominates
them, and draw a side-view map of the displacement. Torso/garment vertices that move with the arm are stray weights
(or bridged faces); forearm vertices that lag are held by torso weights.
    blender -b <id>_rig.blend -P tools/qa/arm_isolation.py -- OUT_DIR"""
import bpy, json, sys, math
from mathutils import Vector, Euler
out = sys.argv[sys.argv.index("--") + 1]
import os; os.makedirs(out, exist_ok=True)
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("_body"))
ch = body.name.split("_")[0]
dg = bpy.context.evaluated_depsgraph_get()
gi = {g.index: g.name for g in body.vertex_groups}
dom = []
for v in body.data.vertices:
    ws = sorted(((g.weight, gi.get(g.group, "?")) for g in v.groups), reverse=True)
    dom.append(ws[0][1] if ws else "-")
TORSO = ("spine", "chest", "hips", "satchel", "coat_L", "coat_R", "coat_B", "thigh_L", "thigh_R", "neck")

def reset():
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"; pb.rotation_euler = Euler((0, 0, 0)); pb.location = (0, 0, 0)
    bpy.context.view_layer.update()

def coords():
    dg.update(); ev = body.evaluated_get(dg); me = ev.to_mesh()
    c = [body.matrix_world @ v.co for v in me.vertices]; ev.to_mesh_clear(); return c

reset(); rest = coords()
res = {"character": ch, "cases": []}
for side in ("L", "R"):
    for name, swing in (("forward", -65.0), ("back", 60.0)):
        reset()
        ua = rig.pose.bones[f"upper_arm_{side}"]; fa = rig.pose.bones[f"forearm_{side}"]
        ua.rotation_euler = Euler((math.radians(swing), 0, 0)); fa.rotation_euler = Euler((math.radians(-90), 0, 0))
        bpy.context.view_layer.update()
        cur = coords()
        moved = {}
        pts = []
        for i, (a, b) in enumerate(zip(rest, cur)):
            d = (b - a).length
            g = dom[i]
            if g in TORSO and d > 0.01:
                moved.setdefault(g, [0, 0.0]); moved[g][0] += 1; moved[g][1] = max(moved[g][1], d)
            pts.append((a.y, a.z, d, g))
        lag = [ (rest[i] - cur[i]).length for i in range(len(rest)) if dom[i] == f"forearm_{side}" ]
        case = {"arm": side, "swing": name, "torso_verts_moved_gt_1cm": {k: {"n": v[0], "max_m": round(v[1], 3)} for k, v in moved.items()},
                "torso_moved_total": sum(v[0] for v in moved.values())}
        res["cases"].append(case)
        import numpy as np
        np.savez_compressed(f"{out}/{ch}_{side}_{name}.npz", y=np.array([p[0] for p in pts], np.float32), z=np.array([p[1] for p in pts], np.float32),
                            d=np.array([p[2] for p in pts], np.float32), g=np.array([p[3] for p in pts]))
        # side-view map (y = depth axis of the side camera: forward/back, z up): grey = still, red = torso/garment moving
        try:
            import numpy as np
            from PIL import Image, ImageDraw
            W, H = 520, 720; img = Image.new("RGB", (W, H), (236, 228, 210)); d = ImageDraw.Draw(img)
            ys = [p[0] for p in pts]; zs = [p[1] for p in pts]
            y0, y1, z0, z1 = min(ys), max(ys), min(zs), max(zs); s = min((W - 40) / (y1 - y0), (H - 40) / (z1 - z0))
            for (y, z, dd, g) in pts[::3]:
                px, py = 20 + (y - y0) * s, H - 20 - (z - z0) * s
                if g in TORSO and dd > 0.01: col = (200, 30, 30)
                elif g.startswith(("upper_arm", "forearm", "hand", "clavicle")): col = (40, 90, 200) if dd > 0.01 else (150, 170, 210)
                else: col = (120, 112, 100)
                d.point((px, py), fill=col)
            d.text((10, 8), f"{ch} {side} arm {name} {int(swing)} deg: red = garment/torso vertices that move >1 cm ({case['torso_moved_total']})", fill=(0, 0, 0))
            img.save(f"{out}/{ch}_{side}_{name}.png")
        except Exception as e:
            case["map_error"] = str(e)
reset()
json.dump(res, open(f"{out}/{ch}_arm_isolation.json", "w"), indent=1)
print(json.dumps(res))
