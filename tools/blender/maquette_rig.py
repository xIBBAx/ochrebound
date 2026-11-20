"""Stage B/C of the maquette pipeline: prepared maquette -> rigged, render-ready character source.

    blender -b --factory-startup -P tools/blender/maquette_rig.py -- CHAR

Input : art/build/CHAR/maquette/prep.blend (maquette_prep.py) and hand.npz (tools/art/sculpt_hand.py)
Output: art/source/characters/CHAR/CHAR_rig.blend (Git LFS; the editable source every frame renders from)
        art/build/CHAR/maquette/rig_dims.json (joint positions for the move definitions)

What it does, in order:
  1. measures the limbs from the mesh itself (cross-section centroids; the bracelet ring marks the wrist);
  2. removes the generated hands (fused mittens) distal to the wrist and caps the openings;
  3. removes the long scarf tail (the engine simulates it against the WindField) above a stub;
  4. mounts sculpted hands at each wrist, palm toward the thigh, thumb forward (right hand mirrored);
  5. builds the skeleton the renderer and poser expect, with three-bone fingers and thumbs and leg IK;
  6. weights the body by bone heat on a watertight voxel proxy, transferred back by nearest-face
     interpolation, then applies material-aware rules; weights the hands analytically per phalanx;
  7. records the compositor bookkeeping (parts, materials, anchors, per-bone finger axes) on the rig.
"""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
CID = sys.argv[sys.argv.index("--") + 1]
SPEC = json.loads((ROOT / f"art/spec/characters/{CID}_maquette.json").read_text())
R = SPEC["rig"]
BUILD = ROOT / f"art/build/{CID}/maquette"
OUT = ROOT / f"art/source/characters/{CID}/{CID}_rig.blend"
FINGERS = ("index", "middle", "ring", "pinky")


def V(a):
    return Vector([float(x) for x in a])


def unit(v):
    v = np.asarray(v, dtype=np.float64)
    return v / np.linalg.norm(v)


# ------------------------------------------------------------------------------------------- data
def mesh_arrays(ob):
    me = ob.data
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    fc = np.empty(len(me.polygons) * 3); me.polygons.foreach_get("center", fc); fc = fc.reshape(-1, 3)
    mi = np.empty(len(me.polygons), dtype=np.int64); me.polygons.foreach_get("material_index", mi)
    return co, fc, mi


def measure(body, classes):
    co, fc, mi = mesh_arrays(body)
    cname = {v - 1: k for k, v in classes.items()}
    fcls = np.array([cname[i] for i in mi])
    J = {}
    for t, s in (("L", 1.0), ("R", -1.0)):
        # wrist = centre of the bracelet ring (brass/leather faces out at the hand's x, at wrist height)
        z0, z1 = R["wrist_band_z"]
        sel = np.isin(fcls, ["brass", "leather"]) & (s * fc[:, 0] > R["wrist_min_abs_x"]) & (fc[:, 2] > z0) & (fc[:, 2] < z1)
        if sel.sum() < 30:
            raise RuntimeError(f"bracelet {t}: only {sel.sum()} faces; adjust rig.wrist_band_z / wrist_min_abs_x")
        w = fc[sel].mean(0)
        sh = np.array([s * R["shoulder"][0], R["shoulder"][1], R["shoulder"][2]])
        ez = w[2] + R["elbow_frac"] * (sh[2] - w[2])
        def arm_slice(z, tol):
            m = ((s * co[:, 0] > R["arm_min_abs_x"]) & (np.abs(co[:, 2] - z) < tol)
                 & (np.abs(co[:, 0] - w[0]) < 0.055) & (np.abs(co[:, 1] - w[1]) < 0.06))
            return co[m]
        arm = arm_slice(ez, 0.008)
        e = (arm.min(0) + arm.max(0)) / 2; e[2] = ez; e[1] += R.get("elbow_back", 0.006)
        up = arm_slice(sh[2] - 0.07, 0.01)
        if len(up):
            sh[1] = (up[:, 1].min() + up[:, 1].max()) / 2
        J[f"shoulder_{t}"], J[f"elbow_{t}"], J[f"wrist_{t}"] = sh, e, w
        # legs: knee at the given height, ankle in the boot shaft; centroids of that side's cross-section
        for name, z, key in (("knee", R["knee_z"], "knee"), ("ankle", R["ankle_z"], "ankle")):
            cl = R.get(f"{name}_classes", R.get("leg_classes"))
            legm = np.isin(fcls, cl) if cl else np.ones(len(fc), bool)
            zz = z + (0.035 if name == "ankle" else 0.0)
            sl = fc[legm & (s * fc[:, 0] > 0.01) & (np.abs(fc[:, 0]) < R.get("leg_max_abs_x", 0.26)) & (np.abs(fc[:, 2] - zz) < 0.008)]
            c = (sl.min(0) + sl.max(0)) / 2; c[2] = z
            J[f"{name}_{t}"] = c
        boot = co[(s * co[:, 0] > 0.01) & (co[:, 2] < 0.035)]
        toe_y = boot[:, 1].min()
        J[f"toe_{t}"] = np.array([J[f"ankle_{t}"][0], toe_y + 0.004, 0.022])
        J[f"ball_{t}"] = np.array([J[f"ankle_{t}"][0], toe_y + R["ball_from_toe"], 0.024])
        J[f"heel_{t}"] = np.array([J[f"ankle_{t}"][0], boot[:, 1].max() - 0.01, 0.0])
        J[f"hip_{t}"] = np.array([s * R["hip"][0], R["hip"][1], R["hip"][2]])
    for k in ("pelvis", "spine", "chest", "neck", "head", "crown"):
        J[k] = np.array(R[k], dtype=np.float64)
    if "spine_auto" in R:   # spine centre per height: middle of the torso core's depth (cloth/skin/hair only)
        sa = R["spine_auto"]
        m = np.isin(fcls, sa["classes"]) & (np.abs(fc[:, 0]) < sa["half_width"])
        for k in ("pelvis", "spine", "chest", "neck", "head", "crown"):
            sl = fc[m & (np.abs(fc[:, 2] - J[k][2]) < 0.012)]
            if len(sl) > 20:
                J[k][1] = (sl[:, 1].min() + sl[:, 1].max()) / 2
        for t in ("L", "R"):
            J[f"hip_{t}"][1] = J["pelvis"][1]
    for k, v in J.items():
        print(f"  joint {k:12s} {np.round(v, 3)}", flush=True)
    return J, fcls


# ------------------------------------------------------------------------------------ mesh edits
def delete_faces(ob, mask, fill_near=None, fill_radius=0.0, cls_fill=None):
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    doomed = [bm.faces[i] for i in np.nonzero(mask)[0]]
    bmesh.ops.delete(bm, geom=doomed, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    if fill_near is not None:
        bound = [e for e in bm.edges if e.is_boundary and any(
            min(np.linalg.norm(np.array(v.co) - p) for p in fill_near) < fill_radius for v in e.verts)]
        res = bmesh.ops.holes_fill(bm, edges=bound, sides=0)
        new = res["faces"]
        bmesh.ops.triangulate(bm, faces=new)
        uvl = bm.loops.layers.uv.active
        # give capped faces the UV and material of the nearest original loop so they take a sane colour
        for f in set(new) | {f for e in bound if e.is_valid for f in e.link_faces}:
            if not f.is_valid:
                continue
            for l in f.loops:
                for e in l.vert.link_edges:
                    o = e.other_vert(l.vert)
                    for l2 in o.link_loops:
                        if l2.face not in new:
                            l[uvl].uv = l2[uvl].uv
                            f.material_index = l2.face.material_index
                            break
                    else:
                        continue
                    break
        print(f"  capped {len(new)} faces around {len(fill_near)} openings", flush=True)
    bm.to_mesh(me); bm.free(); me.update()


def remove_hand_islands(ob, J):
    """Small loose pieces distal to a wrist are fragments of the generated fingers: remove them.
    (The bracelet is its own island too, but it sits on the wrist, not beyond it.)"""
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
    seen = set(); doomed = []
    for f0 in bm.faces:
        if f0.index in seen:
            continue
        comp, stack = [], [f0]
        seen.add(f0.index)
        while stack:
            f = stack.pop(); comp.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index); stack.append(g)
        if len(comp) > 900:
            continue
        c = np.mean([np.array(f.calc_center_median()) for f in comp], axis=0)
        for t in ("L", "R"):
            wr, el = J[f"wrist_{t}"], J[f"elbow_{t}"]
            u = unit(wr - el)
            if (c - wr) @ u > 0.015 and np.linalg.norm(c - wr) < 0.17:
                doomed += comp
                break
    bmesh.ops.delete(bm, geom=doomed, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(ob.data); bm.free(); ob.data.update()
    print(f"  removed {len(doomed)} faces of loose finger fragments", flush=True)


def build_spectacles(sp, classes, body):
    """Round wire-rim spectacles (Kai's canon): two rims, a keyhole bridge, temples back to the ears."""
    parts = []
    ex, ez, y = sp["eye_x"], sp["eye_z"], sp["lens_y"]
    r, t = sp["rim_r"], sp["rim_t"]
    for s in (1, -1):
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=t, major_segments=40, minor_segments=8,
                                         location=(s * ex, y, ez), rotation=(math.radians(90), 0, 0))
        parts.append(bpy.context.object)
        a = Vector((s * (ex + r * 0.98), y, ez + r * 0.15)); b = Vector((s * sp["ear_x"], sp["ear_y"], sp["ear_z"]))
        d = b - a
        bpy.ops.mesh.primitive_cylinder_add(radius=t * 0.8, depth=d.length, vertices=8, location=(a + b) / 2,
                                            rotation=d.to_track_quat("Z", "Y").to_euler())
        parts.append(bpy.context.object)
    # bridge: a shallow arc between the rims
    bpy.ops.mesh.primitive_torus_add(major_radius=ex - r * 0.95, minor_radius=t * 0.9, major_segments=24, minor_segments=6,
                                     location=(0, y, ez - 0.002), rotation=(math.radians(90), 0, 0))
    br = bpy.context.object
    bm = bmesh.new(); bm.from_mesh(br.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.002], context="VERTS")
    bm.to_mesh(br.data); bm.free()
    parts.append(br)
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = f"{CID}_spectacles"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    mat = bpy.data.materials.new(f"{CID}_spectacles_brass")
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    rgb = json.loads(body.get("ochre_class_rgb", "{}")).get("brass", [0.69, 0.54, 0.29])
    bsdf.inputs["Base Color"].default_value = (*[c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb], 1)
    bsdf.inputs["Roughness"].default_value = 0.5
    mat.pass_index = classes["brass"]
    ob.data.materials.clear()
    for _ in range(classes["brass"] - 1):
        ob.data.materials.append(None)
    ob.data.materials.append(mat)
    ob.data.polygons.foreach_set("material_index", np.full(len(ob.data.polygons), classes["brass"] - 1, dtype=np.int32))
    for p in ob.data.polygons:
        p.use_smooth = True
    print(f"  spectacles: {len(ob.data.vertices)} verts", flush=True)
    return ob


def build_hand(side, J, classes, skin_rgb):
    d = np.load(BUILD / "hand.npz")
    v, f = d["verts"].astype(np.float64), d["faces"]
    s = 1.0 if side == "L" else -1.0
    wr, el = J[f"wrist_{side}"], J[f"elbow_{side}"]
    u = unit(wr - el)
    u = unit(u + np.array([0, 0, -1.0]) * R.get("hand_droop", 0.0))
    w = unit(np.array([-s, 0.0, 0.0]) - u * np.dot(np.array([-s, 0.0, 0.0]), u))   # palm toward the thigh
    w = unit(w + np.array([0, -1.0, 0]) * R.get("palm_back_turn", 0.0) * -1)
    v_ax = unit(np.cross(w, u)) if side == "L" else unit(-np.cross(w, u))         # thumb forward on both
    M = np.stack([u, v_ax, w], 1)                                                   # canonical -> world
    origin = wr + u * R.get("hand_offset", 0.0)
    verts = v @ M.T + origin
    if side == "R":
        f = f[:, ::-1]
    me = bpy.data.meshes.new(f"{CID}_hand_{side}")
    me.from_pydata(verts.tolist(), [], f.tolist()); me.update()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(f"{CID}_hand_{side}", me)
    bpy.context.scene.collection.objects.link(ob)
    dec = ob.modifiers.new("dec", "DECIMATE"); dec.ratio = R.get("hand_tris", 24000) / len(me.polygons)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="dec")
    mat = bpy.data.materials.get(f"{CID}_hand_skin") or bpy.data.materials.new(f"{CID}_hand_skin")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in skin_rgb]
    bsdf.inputs["Base Color"].default_value = (*lin, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.65
    mat.pass_index = classes["skin"]
    # the body's material slots are ordered by class id; the hand must index the same slot numbering
    for _ in range(classes["skin"] - 1):
        me.materials.append(None)
    me.materials.append(mat)
    me.polygons.foreach_set("material_index", np.full(len(me.polygons), classes["skin"] - 1, dtype=np.int32))
    me.update()
    chains = {k[6:]: np.asarray(d[k]) @ M.T + origin for k in d.files if k.startswith("chain_")}
    return ob, chains, (u, v_ax, w)


# --------------------------------------------------------------------------------------- skeleton
def bone_table(J, hands):
    B = {}
    def add(n, h, t, p):
        B[n] = (np.asarray(h, float), np.asarray(t, float), p)
    add("hips", J["pelvis"], J["spine"], None)
    add("spine", J["spine"], J["chest"], "hips")
    add("chest", J["chest"], J["neck"], "spine")
    add("neck", J["neck"], J["head"], "chest")
    add("head", J["head"], J["crown"], "neck")
    p1, p2, p3 = (np.array(x) for x in R["ponytail"])
    add("ponytail_1", p1, p2, "head"); add("ponytail_2", p2, p3, "ponytail_1")
    add("satchel", R["satchel"][0], R["satchel"][1], "hips")
    if "coat_bones" in R:   # panels of a long coat: heads at the waist, tails at the hem
        cb = R["coat_bones"]
        for n, (h, t) in cb["bones"].items():
            add(n, h, t, "hips")
    for t, s in (("L", 1), ("R", -1)):
        clav = np.array([s * R["clavicle_x"], J[f"shoulder_{t}"][1], R["clavicle_z"]])
        add(f"clavicle_{t}", clav, J[f"shoulder_{t}"], "chest")
        add(f"upper_arm_{t}", J[f"shoulder_{t}"], J[f"elbow_{t}"], f"clavicle_{t}")
        add(f"forearm_{t}", J[f"elbow_{t}"], J[f"wrist_{t}"], f"upper_arm_{t}")
        ch = hands[t][0]
        add(f"hand_{t}", J[f"wrist_{t}"], ch["middle"][0], f"forearm_{t}")
        for fn in FINGERS + ("thumb",):
            pts = ch[fn]
            for i in range(3):
                add(f"{fn}_{i + 1}_{t}", pts[i], pts[i + 1], f"hand_{t}" if i == 0 else f"{fn}_{i}_{t}")
        add(f"thigh_{t}", J[f"hip_{t}"], J[f"knee_{t}"], "hips")
        add(f"shin_{t}", J[f"knee_{t}"], J[f"ankle_{t}"], f"thigh_{t}")
        add(f"foot_{t}", J[f"ankle_{t}"], J[f"ball_{t}"], f"shin_{t}")
        add(f"toe_{t}", J[f"ball_{t}"], J[f"toe_{t}"], f"foot_{t}")
    return B


def build_armature(B):
    arm = bpy.data.armatures.new(f"{CID}_rig")
    ob = bpy.data.objects.new(f"{CID}_rig", arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.edit_bones
    root = eb.new("root"); root.head, root.tail = (0, 0, 0), (0, 0.25, 0)
    for n, (h, t, p) in B.items():
        e = eb.new(n); e.head, e.tail = V(h), V(t)
    for n, (h, t, p) in B.items():
        e = eb[n]
        e.parent = eb[p] if p else root
        e.use_connect = False
        d = (e.tail - e.head).normalized()
        e.align_roll(Vector((0, 0, 1)) if abs(d.y) > 0.7 else Vector((0, -1, 0)))
    for t in ("L", "R"):
        ik = eb.new(f"foot_ik_{t}"); ik.head, ik.tail = eb[f"foot_{t}"].head, eb[f"foot_{t}"].tail
        ik.parent = root; ik.align_roll(Vector((0, 0, 1)))
        pole = eb.new(f"knee_pole_{t}")
        k = eb[f"shin_{t}"].head
        pole.head, pole.tail = (k.x, k.y - 0.45, k.z), (k.x, k.y - 0.55, k.z)
        pole.parent = root
        for n in (f"foot_ik_{t}", f"knee_pole_{t}"):
            eb[n].use_deform = False
    eb["root"].use_deform = False
    bpy.ops.object.mode_set(mode="POSE")
    for t in ("L", "R"):
        c = ob.pose.bones[f"shin_{t}"].constraints.new("IK")
        c.target, c.subtarget = ob, f"foot_ik_{t}"
        c.pole_target, c.pole_subtarget = ob, f"knee_pole_{t}"
        c.chain_count = 2; c.use_tail = True
        cr = ob.pose.bones[f"foot_{t}"].constraints.new("COPY_ROTATION")
        cr.target, cr.subtarget = ob, f"foot_ik_{t}"
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.data.display_type = "STICK"
    for t in ("L", "R"):   # pole angle that leaves the rest pose exactly as modelled
        c = ob.pose.bones[f"shin_{t}"].constraints["IK"]
        best = None
        for deg in range(-180, 181):
            c.pole_angle = math.radians(deg)
            bpy.context.view_layer.update()
            err = sum(abs(ob.pose.bones[n].matrix[i][j] - ob.pose.bones[n].bone.matrix_local[i][j])
                      for n in (f"thigh_{t}", f"shin_{t}") for i in range(3) for j in range(3))
            if best is None or err < best[0]:
                best = (err, deg)
        c.pole_angle = math.radians(best[1])
        print(f"  pole {t}: {best[1]} deg (residual {best[0]:.5f})", flush=True)
    return ob


# ---------------------------------------------------------------------------------------- weights
HAND_BONES = lambda t: [f"hand_{t}"] + [f"{f}_{i}_{t}" for f in FINGERS + ("thumb",) for i in (1, 2, 3)]


def weight_body(body, rig, fcls_vert):
    """Geodesic voxel weights (tools/art/voxel_weights.py, run in the project venv), then a light surface
    smoothing and material-aware rules (rigid headwear, skirts released from the legs, forced regions)."""
    import subprocess
    no_deform = set(HAND_BONES("L") + HAND_BONES("R"))
    bones = [b for b in rig.data.bones if b.use_deform and b.name not in no_deform]
    names = [b.name for b in bones]
    co, _fc, _mi = mesh_arrays(body)
    me = body.data
    tri = np.empty(len(me.polygons) * 3, dtype=np.int64); me.polygons.foreach_get("vertices", tri)
    tmp_in, tmp_out = BUILD / "weights_in.npz", BUILD / "weights_out.npz"
    np.savez(tmp_in, verts=co, faces=tri.reshape(-1, 3),
             bone_a=np.array([np.array(b.head_local) for b in bones]),
             bone_b=np.array([np.array(b.tail_local) for b in bones]))
    py = str(Path.home() / ".venvs/ochrebound/bin/python")
    r = subprocess.run([py, str(ROOT / "tools/art/voxel_weights.py"), str(tmp_in), str(tmp_out),
                        "--voxel", str(R.get("weight_voxel", 0.004))], capture_output=True, text=True)
    print(r.stdout[-600:], r.stderr[-1500:], flush=True)
    W = np.load(tmp_out)["weights"].astype(np.float64)
    nv = len(co)
    ed = np.empty(len(me.edges) * 2, dtype=np.int64); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
    deg = np.bincount(ed.ravel(), minlength=nv).astype(np.float64)[:, None]
    for _ in range(R.get("weight_smooth_iters", 3)):
        S_ = np.zeros_like(W)
        np.add.at(S_, ed[:, 0], W[ed[:, 1]]); np.add.at(S_, ed[:, 1], W[ed[:, 0]])
        W = 0.5 * W + 0.5 * np.where(deg > 0, S_ / np.maximum(deg, 1), W)
    gi = {n: i for i, n in enumerate(names)}
    def move(mask, src, dst, frac=1.0):
        if src in gi and dst in gi:
            m = W[mask, gi[src]] * frac
            W[mask, gi[src]] -= m; W[mask, gi[dst]] += m
    headish = np.isin(fcls_vert, ["hair", "lens", "iris", "sclera"]) | ((fcls_vert == "brass") & (co[:, 2] > R["neck"][2]))
    for b in ("neck", "chest", "clavicle_L", "clavicle_R", "upper_arm_L", "upper_arm_R"):
        move(headish & (co[:, 2] > J_NECK_TOP), b, "head")
    move(fcls_vert == "scarf", "head", "neck")
    skirt = np.isin(fcls_vert, R.get("skirt_classes", [])) & (co[:, 2] < R["hip"][2] + 0.02)
    for t in ("L", "R"):
        move(skirt, f"thigh_{t}", "hips", R.get("skirt_leg_release", 0.4))
        move(skirt, f"shin_{t}", "hips", 0.8)
    # below the knee nothing follows the thigh or the pelvis (lace ends, bloomer ties, boot cuffs)
    for t, sx in (("L", 1.0), ("R", -1.0)):
        hem_z = R["coat_bones"]["hem_z"] - 0.06 if "coat_bones" in R else 9.0
        skirt_v = np.isin(fcls_vert, R.get("skirt_classes", [])) & (co[:, 2] > hem_z)
        low = (co[:, 2] < R["knee_z"] - 0.025) & (sx * co[:, 0] > 0) & ~skirt_v
        for src in (f"thigh_{t}", "hips", "satchel", "spine"):
            move(low, src, f"shin_{t}")
    if "coat_bones" in R:
        cb = R["coat_bones"]
        top, hem = cb["top_z"], cb["hem_z"]
        m = np.isin(fcls_vert, R.get("skirt_classes", [])) & (co[:, 2] < top) & (co[:, 2] > hem - 0.06)
        tt = np.clip((top - co[m, 2]) / (top - hem), 0, 1)
        sm = tt * tt * (3 - 2 * tt)
        py = J_PELVIS_Y
        ang = np.degrees(np.arctan2(co[m, 0], -(co[m, 1] - py)))      # 0 = front centre, +-180 = back
        wb = np.clip((np.abs(ang) - 70) / 40, 0, 1)                   # back panel past ~90 degrees
        side = np.where(co[m, 0] >= 0, "coat_L", "coat_R")
        Wm = np.zeros((m.sum(), W.shape[1]))
        Wm[:, gi["hips"]] = 1 - sm
        Wm[:, gi["coat_B"]] += sm * wb
        for t in ("coat_L", "coat_R"):
            k = side == t
            Wm[k, gi[t]] += sm[k] * (1 - wb[k])
        W[m] = Wm
        print(f"  coat panels: {int(m.sum())} vertices", flush=True)
    # Arm bones own only the arm: vertices outside a capsule around each arm bone, or past the wrist
    # (the hands are separate meshes), go to the torso. Pouches, straps and coat fronts the arm touched at
    # rest can never be dragged along when it moves.
    rad = R.get("arm_capsule", 0.0)
    if rad:
        spine_z = R["spine"][2]
        for t in ("L", "R"):
            wr = np.array(rig.data.bones[f"forearm_{t}"].tail_local)
            u = unit(wr - np.array(rig.data.bones[f"forearm_{t}"].head_local))
            for bn in (f"upper_arm_{t}", f"forearm_{t}"):
                a_ = np.array(rig.data.bones[bn].head_local); b_ = np.array(rig.data.bones[bn].tail_local)
                ab = b_ - a_; tt = np.clip(((co - a_) @ ab) / (ab @ ab), 0, 1)
                out = np.linalg.norm(co - (a_ + tt[:, None] * ab), axis=1) > rad
                if bn.startswith("forearm"):
                    out |= ((co - wr) @ u) > 0.015
                move(out & (co[:, 2] < spine_z), bn, "hips")
                move(out & (co[:, 2] >= spine_z), bn, "chest")
    for rule in R.get("move", []):   # e.g. a long coat below the cuffs never follows the forearms beside it
        m = np.isin(fcls_vert, rule["classes"]) & (co[:, 2] < rule.get("below_z", 9)) & (co[:, 2] > rule.get("above_z", -9))
        for src in rule["from"]:
            move(m, src, rule["to"])
    for rule in R.get("force", []):     # e.g. belt pouches ride the hips, never the forearm beside them
        lo_, hi_ = np.array(rule["box"][0]), np.array(rule["box"][1])
        m = np.all((co >= lo_) & (co <= hi_), axis=1)
        if "classes" in rule:
            m &= np.isin(fcls_vert, rule["classes"])
        W[m] = 0.0; W[m, gi[rule["bone"]]] = 1.0
        print(f"  force {rule['bone']}: {int(m.sum())} vertices", flush=True)
    thr = -np.sort(-W, axis=1)[:, 3:4]
    W[W < thr] = 0
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    for g in list(body.vertex_groups):
        body.vertex_groups.remove(g)
    for j, n in enumerate(names):
        g = body.vertex_groups.new(name=n)
        idx = np.nonzero(W[:, j] > 1e-3)[0]
        for w_, ids in _group_by_weight(idx, W[idx, j]):
            g.add(ids, w_, "REPLACE")


def _group_by_weight(idx, w):
    """Batch vertex_group.add calls: quantise weights to 1/512 and add each bucket in one call."""
    q = np.round(w * 512).astype(int)
    for k in np.unique(q):
        yield float(k / 512), idx[q == k].tolist()


def weight_hand(ob, side, rig, hand_frame):
    co = np.array([v.co for v in ob.data.vertices])
    u = hand_frame[0]
    bones = HAND_BONES(side) + [f"forearm_{side}"]
    segs = []
    for n in bones:
        b = rig.data.bones[n]
        segs.append((n, np.array(b.head_local), np.array(b.tail_local)))
    D = np.zeros((len(co), len(segs)))
    for j, (n, a, b) in enumerate(segs):
        ab = b - a; t_ = np.clip(((co - a) @ ab) / (ab @ ab), 0, 1)
        D[:, j] = np.linalg.norm(co - (a + t_[:, None] * ab), axis=1)
    # the hand bone covers the palm: measure it to the palm plane instead of its centre line
    wr = np.array(rig.data.bones[f"hand_{side}"].head_local)
    along = (co - wr) @ u
    jf = len(segs) - 1
    D[:, jf] = np.where(along < 0, np.maximum(-along, 0.0) * 0.6 + 0.004, 0.05)   # forearm only behind the wrist
    W = 1.0 / np.maximum(D, 1e-4) ** 5
    top2 = np.argsort(-W, axis=1)[:, :2]
    mask = np.zeros_like(W, dtype=bool); np.put_along_axis(mask, top2, True, axis=1)
    W = np.where(mask, W, 0.0); W /= W.sum(1, keepdims=True)
    for j, (n, a, b) in enumerate(segs):
        g = ob.vertex_groups.new(name=n)
        for i in np.nonzero(W[:, j] > 1e-3)[0]:
            g.add([int(i)], float(W[i, j]), "REPLACE")


# ------------------------------------------------------------------------------------------- main
def main():
    global J_NECK_TOP, J_PELVIS_Y
    bpy.ops.wm.open_mainfile(filepath=str(BUILD / "prep.blend"))
    body = bpy.data.objects[f"{CID}_body"]
    classes = json.loads(body["ochre_classes"])
    J, fcls = measure(body, classes)
    J_NECK_TOP = R["head"][2] - 0.02
    global J_PELVIS_Y
    J_PELVIS_Y = float(J["pelvis"][1])

    co, fc, mi = mesh_arrays(body)
    # hands distal to the wrist (skin only, so belts and pouches they touch stay), scarf tail below the stub
    kill = np.zeros(len(fc), bool)
    near = []
    for t, s in (("L", 1.0), ("R", -1.0)):
        wr, el = J[f"wrist_{t}"], J[f"elbow_{t}"]
        u = unit(wr - el)
        along = (fc - wr) @ u
        tip = wr + u * 0.15
        ab = tip - wr; tt = np.clip(((fc - wr) @ ab) / (ab @ ab), 0, 1)
        rad = np.linalg.norm(fc - (wr + tt[:, None] * ab), axis=1)
        kill |= (along > R.get("hand_cut", 0.012)) & (s * fc[:, 0] > 0.12) & (
            (rad < R.get("hand_capsule", 0.030)) | ((fcls == "skin") & (rad < 0.055)))
        near.append(wr + u * 0.06)
    sc = R.get("scarf_cut")
    tail = np.zeros(len(fc), bool)
    if sc:
        tail = (fcls == "scarf") & (fc[:, 2] < sc["below_z"]) & ((fc[:, 0] * sc["side"] > sc["min_side_x"]) | (fc[:, 1] > sc["min_back_y"]))
    for rm in R.get("remove", []):   # e.g. generated goggles where canon has spectacles
        m = np.isin(fcls, rm["classes"]) & (fc[:, 2] > rm.get("above_z", -9)) & (fc[:, 2] < rm.get("below_z", 9))
        print(f"  remove {rm.get('why', '')}: {int(m.sum())} faces", flush=True)
        tail |= m
    print(f"  removing {int(kill.sum())} hand faces, {int(tail.sum())} scarf-tail faces", flush=True)
    delete_faces(body, kill | tail, fill_near=near, fill_radius=0.09)
    remove_hand_islands(body, J)

    # sculpted hands
    skin = json.loads(body.get("ochre_class_rgb", "{}")).get("skin", SPEC.get("hand_skin_rgb", [0.78, 0.55, 0.42]))
    hands = {t: build_hand(t, J, classes, skin) for t in ("L", "R")}
    hands = {t: (h[1], h[0], h[2]) for t, h in hands.items()}   # (chains, object, frame)
    B = bone_table(J, hands)
    rig = build_armature(B)
    extras = [build_spectacles(R["spectacles"], classes, body)] if "spectacles" in R else []

    # materials: no metal (it would empty the diffuse pass), softer normal detail (no tone shimmer)
    for m in body.data.materials:
        if not m or not m.use_nodes:
            continue
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                for l in list(n.inputs["Metallic"].links):
                    m.node_tree.links.remove(l)
                n.inputs["Metallic"].default_value = 0.0
            if n.type == "NORMAL_MAP":
                n.inputs["Strength"].default_value = R.get("normal_strength", 0.45)

    # vertex classes for the weight rules (a vertex takes the class of any face using it)
    _co, _fc, mi = mesh_arrays(body)
    cname = {v - 1: k for k, v in classes.items()}
    vcls = np.array(["skin"] * len(body.data.vertices), dtype=object)
    for p in body.data.polygons:
        for vi in p.vertices:
            vcls[vi] = cname[p.material_index]
    weight_body(body, rig, vcls)
    for t in ("L", "R"):
        weight_hand(hands[t][1], t, rig, hands[t][2])
    for ob in extras:
        g = ob.vertex_groups.new(name="head"); g.add(list(range(len(ob.data.vertices))), 1.0, "REPLACE")

    parts = {}
    for i, ob in enumerate([body, hands["L"][1], hands["R"][1]] + extras):
        ob.parent = rig
        mod = ob.modifiers.new("rig", "ARMATURE"); mod.object = rig
        ob.pass_index = i + 1
        parts[ob.name.replace(f"{CID}_", "")] = i + 1
    # per-bone finger axes in armature space: curl toward the palm, spread in the palm plane
    axes = {"bones": {}}
    for t in ("L", "R"):
        u, v_ax, w = hands[t][2]
        palm_c = np.array(rig.data.bones[f"hand_{t}"].head_local) + u * 0.06 + w * 0.02
        for fn in FINGERS + ("thumb",):
            for i in (1, 2, 3):
                b = rig.data.bones[f"{fn}_{i}_{t}"]
                d = unit(np.array(b.tail_local) - np.array(b.head_local))
                if fn == "thumb":
                    tgt = unit(palm_c - np.array(b.head_local))
                    curl = unit(np.cross(d, tgt))
                else:
                    curl = unit(np.cross(d, w))
                axes["bones"][b.name] = {"curl": curl.tolist(), "spread": w.tolist()}
    rig["ochre_hand_axes"] = json.dumps(axes)
    rig["ochre_retarget"] = json.dumps(R.get("retarget", {}))
    rig["ochre_parts"] = json.dumps(parts)
    rig["ochre_materials"] = json.dumps(classes)
    rig["ochre_class_rgb"] = body.get("ochre_class_rgb", "{}")
    sk = R["scarf_knot"]
    rig["ochre_anchors"] = json.dumps({
        "scarf_knot": {"bone": "chest", "co": sk},
        **{f"ball_{t}": {"bone": f"toe_{t}", "co": J[f"ball_{t}"].tolist()} for t in ("L", "R")},
        **{f"heel_{t}": {"bone": f"foot_{t}", "co": J[f"heel_{t}"].tolist()} for t in ("L", "R")},
        **{f"hand_{t}": {"bone": f"hand_{t}", "co": B[f"middle_1_{t}"][0].tolist()} for t in ("L", "R")},
    })
    dims = {k: np.round(v, 4).tolist() for k, v in J.items()}
    (BUILD / "rig_dims.json").write_text(json.dumps(dims, indent=1))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT), compress=True)
    print("saved", OUT, flush=True)


J_NECK_TOP = 1.2
J_PELVIS_Y = 0.0
main()
