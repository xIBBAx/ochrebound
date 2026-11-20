"""Assemble a character maquette into an editable, rigged .blend.

    blender -b --factory-startup -P tools/blender/build_character.py -- ishia

Reads art/build/<id>/parts/*.npz, parts.json and rig.json (from tools/art/sculpt_<id>.py) and
art/spec/characters/<id>.json, then writes art/source/characters/<id>/<id>.blend with:
  * one mesh object per costume part, each with its own palette material, pass indices for the
    line/paint compositor and a `rest_co` attribute so paint texture sticks to the cloth while it moves;
  * an armature generated from rig.json, with analytic skin weights (distance to bone segments,
    restricted per part) and leg IK with pole targets so feet can be pinned to the ground.
"""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector

CID = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "ishia"
ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "art/build" / CID
SPEC = json.loads((ROOT / f"art/spec/characters/{CID}.json").read_text())
RIG = json.loads((BUILD / "rig.json").read_text())
PARTS = json.loads((BUILD / "parts.json").read_text())
OUT = ROOT / f"art/source/characters/{CID}/{CID}.blend"

# Which bones may move each part. Order of keys matters only for readability.
BIND = {
    "head": ["neck", "head"],
    "hair": ["head", "ponytail_1", "ponytail_2"],
    "ribbon": ["ponytail_1"],
    "goggle_rims": ["head"], "goggle_lenses": ["head"], "goggle_strap": ["head"],
    "scarf_wrap": ["chest", "neck"],
    "tunic": ["hips", "spine", "chest", "clavicle_L", "clavicle_R", "upper_arm_L", "upper_arm_R",
              "thigh_L", "thigh_R"],
    "tunic_trim": ["hips", "thigh_L", "thigh_R"],
    "embroidery": ["chest"],
    "belt": ["hips"], "buckle": ["hips"], "pouches": ["hips"],
    "strap": ["chest", "spine", "hips"],
    "satchel": ["satchel"],
    "bloomer_seat": ["hips"],
}
for t in ("L", "R"):
    BIND[f"undershirt_{t}"] = [f"upper_arm_{t}", f"forearm_{t}"]
    BIND[f"forearm_{t}"] = [f"forearm_{t}", f"hand_{t}"]
    BIND[f"bracer_{t}"] = [f"forearm_{t}"]
    BIND[f"hand_{t}"] = [f"hand_{t}"] + [f"{f}_{i}_{t}" for f in ("index", "middle", "ring", "pinky", "thumb")
                                          for i in (1, 2)]
    BIND[f"boot_{t}"] = [f"shin_{t}", f"foot_{t}", f"toe_{t}"]
    BIND[f"cuff_{t}"] = [f"shin_{t}"]
    BIND[f"bloomers_{t}"] = ["hips", f"thigh_{t}", f"shin_{t}"]
    BIND[f"sole_{t}"] = [f"foot_{t}", f"toe_{t}"]

DECIMATE = {"head": 0.30, "hair": 0.32, "tunic": 0.20, "bloomers_L": 0.3, "bloomers_R": 0.3, "scarf_wrap": 0.30,
            "tunic_trim": 0.35, "strap": 0.35, "belt": 0.35}
SHARPNESS = 7.0  # exponent on 1/distance: higher = tighter joints


def srgb_to_linear(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name, idx):
    m = bpy.data.materials.new(f"{CID}_{name}")
    m.use_nodes = True
    m.pass_index = idx
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    col = srgb_to_linear(SPEC["palette"][name])
    diff.inputs["Color"].default_value = (*col, 1.0)
    nt.links.new(diff.outputs[0], out.inputs["Surface"])
    attr = nt.nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "rest_co"
    aov = nt.nodes.new("ShaderNodeOutputAOV")
    aov.aov_name = "rest"
    nt.links.new(attr.outputs["Vector"], aov.inputs["Color"])
    m.diffuse_color = (*col, 1.0)
    return m


def build_armature():
    arm = bpy.data.armatures.new(f"{CID}_rig")
    ob = bpy.data.objects.new(f"{CID}_rig", arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.edit_bones
    root = eb.new("root")
    root.head, root.tail = (0, 0, 0), (0, 0.25, 0)
    bones = RIG["bones"]
    for name, b in bones.items():
        e = eb.new(name)
        e.head, e.tail = Vector(b["head"]), Vector(b["tail"])
    for name, b in bones.items():
        e = eb[name]
        e.parent = eb[b["parent"]] if b["parent"] else root
        e.use_connect = False
        d = (e.tail - e.head).normalized()
        e.align_roll(Vector((0, 0, 1)) if abs(d.y) > 0.7 else Vector((0, -1, 0)))
    for t, s in (("L", 1), ("R", -1)):
        ik = eb.new(f"foot_ik_{t}")
        ik.head = eb[f"foot_{t}"].head
        ik.tail = eb[f"foot_{t}"].tail
        ik.parent = root
        ik.align_roll(Vector((0, 0, 1)))
        pole = eb.new(f"knee_pole_{t}")
        k = eb[f"shin_{t}"].head
        pole.head = (k.x, k.y - 0.45, k.z)
        pole.tail = (k.x, k.y - 0.55, k.z)
        pole.parent = root
        for name in (f"foot_ik_{t}", f"knee_pole_{t}"):
            eb[name].use_deform = False
    eb["root"].use_deform = False
    bpy.ops.object.mode_set(mode="POSE")
    for t in ("L", "R"):
        c = ob.pose.bones[f"shin_{t}"].constraints.new("IK")
        c.target, c.subtarget = ob, f"foot_ik_{t}"
        c.pole_target, c.pole_subtarget = ob, f"knee_pole_{t}"
        c.pole_angle = math.radians(-90)
        c.chain_count = 2
        c.use_tail = True
        # the foot follows the IK control's rotation, so ankles can roll heel-to-toe
        cr = ob.pose.bones[f"foot_{t}"].constraints.new("COPY_ROTATION")
        cr.target, cr.subtarget = ob, f"foot_ik_{t}"
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.data.display_type = "STICK"
    fix_pole_angles(ob)
    return ob


def fix_pole_angles(ob):
    """Pick the IK pole angle that leaves the rest pose exactly as modelled (no thigh/shin twist)."""
    for t in ("L", "R"):
        c = ob.pose.bones[f"shin_{t}"].constraints["IK"]
        best = None
        for deg in range(-180, 181, 1):
            c.pole_angle = math.radians(deg)
            bpy.context.view_layer.update()
            err = 0.0
            for name in (f"thigh_{t}", f"shin_{t}"):
                pb = ob.pose.bones[name]
                rest = pb.bone.matrix_local
                err += sum(abs(pb.matrix[i][j] - rest[i][j]) for i in range(3) for j in range(3))
            if best is None or err < best[0]:
                best = (err, deg)
        c.pole_angle = math.radians(best[1])
        print(f"pole angle {t}: {best[1]} deg (residual {best[0]:.5f})")


def seg_dist(P, a, b):
    a, b = np.asarray(a), np.asarray(b)
    ba = b - a
    t = np.clip(((P - a) @ ba) / (ba @ ba + 1e-12), 0.0, 1.0)
    return np.linalg.norm(P - (a + t[:, None] * ba), axis=1)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def part_mask(part, bone, P):
    """Extra shaping on top of distance weights, where cloth needs it."""
    z = P[:, 2]
    if part in ("tunic", "tunic_trim") and bone.startswith("thigh"):
        # only the skirt panels follow the legs, fading in below the hips
        side_ok = (P[:, 0] > -0.004) if bone.endswith("_L") else (P[:, 0] < 0.004)
        return 0.02 * smooth(0.79, 0.64, z) * (0.12 + 0.88 * side_ok)
    if part == "tunic" and bone.startswith("upper_arm"):
        return np.where(np.abs(P[:, 0]) > 0.12, 1.0, 0.15)
    if part == "head" and bone == "neck":
        return smooth(1.28, 1.20, z) * 4.0 + 1e-3
    if part == "hair" and bone.startswith("ponytail"):
        return ((P[:, 1] > 0.165) & (z > 1.36) & (z < 1.50)).astype(float)
    if part.startswith("bloomers_") and bone == "hips":
        return 0.6 * smooth(0.70, 0.80, z) + 1e-4
    return 1.0


def skin_weights(ob, part):
    names = BIND.get(part)
    if not names:
        names = ["head"] if part.startswith("face_") else ["hips"]
    P = np.array([v.co[:] for v in ob.data.vertices])
    W = []
    for n in names:
        b = RIG["bones"][n]
        d = seg_dist(P, b["head"], b["tail"]) + 0.004
        W.append(part_mask(part, n, P) / d ** SHARPNESS)
    W = np.stack(W, 1)
    W /= W.sum(1, keepdims=True) + 1e-12
    W[W < 0.01] = 0
    W /= W.sum(1, keepdims=True) + 1e-12
    for j, n in enumerate(names):
        g = ob.vertex_groups.new(name=n)
        nz = np.nonzero(W[:, j])[0]
        for i in nz:
            g.add([int(i)], float(W[i, j]), "REPLACE")


def import_part(name, info, mats, pass_index):
    data = np.load(BUILD / "parts" / f"{name}.npz")
    V, F = data["verts"], data["faces"]
    me = bpy.data.meshes.new(f"{CID}_{name}")
    me.from_pydata(V.tolist(), [], F.tolist())
    me.validate()
    ob = bpy.data.objects.new(f"{CID}_{name}", me)
    bpy.context.scene.collection.objects.link(ob)
    ratio = DECIMATE.get(name, 0.40 if len(V) > 15000 else 1.0)
    if ratio < 1.0:
        bpy.context.view_layer.objects.active = ob
        mod = ob.modifiers.new("dec", "DECIMATE")
        mod.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bm.to_mesh(ob.data)
    bm.free()
    for p in ob.data.polygons:
        p.use_smooth = True
    attr = ob.data.attributes.new("rest_co", "FLOAT_VECTOR", "POINT")
    attr.data.foreach_set("vector", np.array([v.co[:] for v in ob.data.vertices], np.float32).ravel())
    ob.data.materials.append(mats[info["material"]])
    ob.pass_index = pass_index
    return ob


def main():
    reset()
    order = SPEC["materials"]
    mats = {m: make_material(m, i + 1) for i, m in enumerate(order)}
    rig = build_armature()
    names = sorted(PARTS)
    for i, name in enumerate(names):
        ob = import_part(name, PARTS[name], mats, i + 1)
        skin_weights(ob, name)
        ob.parent = rig
        mod = ob.modifiers.new("rig", "ARMATURE")
        mod.object = rig
        print(f"{name:16s} {len(ob.data.vertices):7d} verts  pass {i + 1}", flush=True)
    # bookkeeping for the compositor: which object index is which part, which material index is which paint
    rig["ochre_parts"] = json.dumps({n: i + 1 for i, n in enumerate(names)})
    rig["ochre_materials"] = json.dumps({m: i + 1 for i, m in enumerate(order)})
    rig["ochre_anchors"] = json.dumps(RIG["anchors"])
    rig["ochre_hand_axes"] = json.dumps(RIG["hands"])
    OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT), compress=True)
    print("saved", OUT)


main()
