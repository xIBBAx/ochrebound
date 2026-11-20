"""Stage A of the maquette pipeline: owner-supplied Tripo GLB -> clean, oriented, animation-density mesh.

    blender -b --factory-startup -P tools/blender/maquette_prep.py -- CHAR

Reads art/spec/characters/CHAR_maquette.json and art/incoming/CHAR/tripo_CHAR.glb (never modified).
Writes art/build/CHAR/maquette/prep.blend plus review renders (grid_front.png, grid_side.png, classes.png).

Steps: face -Y, scale to the character's height with the feet on z=0, weld the exporter's UV-seam splits,
collapse-decimate to a working density (UVs kept), classify every face into a paint material from the
texture colour (nearest palette anchor in CIELAB, then a majority filter over neighbours), and assign one
material slot per class so Cycles' material-index pass tells the paint compositor what each pixel is.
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
OUT = ROOT / f"art/build/{CID}/maquette"
OUT.mkdir(parents=True, exist_ok=True)


def srgb_to_lab(rgb):
    rgb = np.asarray(rgb, dtype=np.float64)
    lin = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    M = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = lin @ M.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 216 / 24389, np.cbrt(xyz), (24389 / 27 * xyz + 16) / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def hex_rgb(h):
    h = h.lstrip("#")
    return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(ROOT / f"art/incoming/{CID}/tripo_{CID}.glb"))
    ob = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    ob.name = f"{CID}_body"
    me = ob.data
    # orientation: the maquette faces spec["source_facing"]; we want -Y (Blender front)
    rz = {"+X": -90, "-X": 90, "+Y": 180, "-Y": 0}[SPEC["source_facing"]]
    me.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    me.transform(Matrix.Rotation(math.radians(rz), 4, "Z"))
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    zmin, zmax = co[:, 2].min(), co[:, 2].max()
    s = SPEC["height_m"] / (zmax - zmin)
    feet = co[co[:, 2] < zmin + 0.08 * (zmax - zmin)]
    cx, cy = (feet[:, 0].min() + feet[:, 0].max()) / 2, (feet[:, 1].min() + feet[:, 1].max()) / 2
    me.transform(Matrix.Translation((-cx * s, -cy * s, -zmin * s)) @ Matrix.Scale(s, 4))
    me.update()

    bm = bmesh.new(); bm.from_mesh(me)
    n0 = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    print(f"weld: {n0} -> {len(bm.verts)} verts", flush=True)
    bm.to_mesh(me); bm.free()

    dec = ob.modifiers.new("dec", "DECIMATE")
    dec.decimate_type = "COLLAPSE"
    dec.ratio = SPEC["work_tris"] / len(me.polygons) if len(me.polygons) > SPEC["work_tris"] else 1.0
    dec.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="dec")
    print(f"decimate: {len(me.polygons)} faces", flush=True)

    # ---- classify faces from the base-colour texture ---------------------------------------------
    src_mat = me.materials[0]
    img = next(n.image for n in src_mat.node_tree.nodes if n.type == "TEX_IMAGE" and "Color" in n.image.name)
    W, H = img.size
    px = np.empty(W * H * 4, dtype=np.float32); img.pixels.foreach_get(px); px = px.reshape(H, W, 4)[..., :3]
    uv = np.empty(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    nf = len(me.polygons)
    ls = np.empty(nf, dtype=np.int64); me.polygons.foreach_get("loop_start", ls)
    lt = np.empty(nf, dtype=np.int64); me.polygons.foreach_get("loop_total", lt)
    # sample the centroid and the three corner-to-centroid midpoints of each face, average in Lab
    cols = np.zeros((nf, 3))
    tri_uv = np.stack([uv[ls], uv[ls + 1], uv[ls + 2]], 1)  # all faces are triangles after decimation
    cen = tri_uv.mean(1)
    samples = [cen] + [(tri_uv[:, k] + cen) / 2 for k in range(3)]
    for p in samples:
        x = np.clip((p[:, 0] % 1.0) * (W - 1), 0, W - 1).astype(int)
        y = np.clip((p[:, 1] % 1.0) * (H - 1), 0, H - 1).astype(int)
        cols += px[y, x]
    cols /= len(samples)
    lab = srgb_to_lab(np.clip(cols, 0, 1))
    anchors = SPEC["class_anchors"]          # name -> [hex, ...] (several shades per class)
    names = list(anchors)
    A, owner = [], []
    for i, n in enumerate(names):
        for hx in anchors[n]:
            A.append(srgb_to_lab(hex_rgb(hx))); owner.append(i)
    A = np.array(A); owner = np.array(owner)
    wL = SPEC.get("class_lightness_weight", 0.6)
    d = ((lab[:, None, 0] - A[None, :, 0]) * wL) ** 2 + ((lab[:, None, 1:] - A[None, :, 1:]) ** 2).sum(-1)
    cls = owner[d.argmin(1)]
    # height gates: some classes only exist in a band of the body (e.g. no 'hair' below the neck)
    fz = np.empty(nf * 3); me.polygons.foreach_get("center", fz); fz = fz.reshape(-1, 3)
    for n, (lo, hi, alt) in SPEC.get("class_z_gates", {}).items():
        k = names.index(n)
        bad = (cls == k) & ((fz[:, 2] < lo) | (fz[:, 2] > hi))
        cls[bad] = names.index(alt)
    # majority filter over edge neighbours (removes speckle at texture seams and in embroidery)
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    nbr = [[f2.index for e in f.edges for f2 in e.link_faces if f2.index != f.index] for f in bm.faces]
    bm.free()
    keep = set(names.index(n) for n in SPEC.get("class_keep_small", []))
    for _ in range(SPEC.get("class_smooth_iters", 3)):
        new = cls.copy()
        for i, nb in enumerate(nbr):
            if not nb or cls[i] in keep:
                continue
            c = np.bincount(cls[nb], minlength=len(names))
            if c.max() * 2 > len(nb) and c.argmax() != cls[i]:
                new[i] = c.argmax()
        cls = new
    counts = {n: int((cls == i).sum()) for i, n in enumerate(names)}
    print("classes", json.dumps(counts), flush=True)

    # one slot per class, each the source material copied, with pass_index = class id (1-based)
    me.materials.clear()
    for i, n in enumerate(names):
        m = src_mat.copy(); m.name = f"{CID}_{n}"; m.pass_index = i + 1
        me.materials.append(m)
    me.polygons.foreach_set("material_index", cls.astype(np.int32))
    me.update()
    ob.pass_index = 1
    ob["ochre_classes"] = json.dumps({n: i + 1 for i, n in enumerate(names)})
    med = {n: np.median(np.clip(cols[cls == i], 0, 1), axis=0).round(4).tolist() for i, n in enumerate(names) if (cls == i).any()}
    ob["ochre_class_rgb"] = json.dumps(med)   # sRGB medians: the flat colour of each paint class
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / "prep.blend"), compress=True)
    print("saved prep", flush=True)

    # ---- review renders --------------------------------------------------------------------------
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light = "FLAT"; sh.color_type = "TEXTURE"
    sc.world = bpy.data.worlds.new("w")
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"
    Hm = SPEC["height_m"]
    cam.data.ortho_scale = Hm * 1.1
    sc.render.resolution_x = sc.render.resolution_y = 1400
    # grid: 5 cm lines, labelled every 10 cm, drawn as thin boxes in front of the model
    gm = bpy.data.materials.new("grid"); gm.diffuse_color = (0.1, 0.4, 1.0, 1)
    def bar(name, loc, dims):
        bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
        b = bpy.context.object; b.name = name; b.scale = dims; b.data.materials.append(gm)
        return b
    grid = []
    for k in range(0, int(Hm * 20) + 2):
        z = k * 0.05
        grid.append(bar(f"gz{k}", (0, -0.6, z), (1.6, 0.001, 0.0012 if k % 2 else 0.0028)))
    for k in range(-8, 9):
        grid.append(bar(f"gx{k}", (k * 0.05, -0.6, Hm / 2), (0.0012 if k % 2 else 0.0028, 0.001, Hm * 1.1)))
    for view, rot, loc in (("front", (90, 0, 0), (0, -5, Hm / 2)), ("side", (90, 0, 90), (5, 0, Hm / 2))):
        for g in grid:  # put the grid between camera and model for each view
            if view == "side":
                g.location.x, g.location.y = 0.6, (g.location.x if g.name.startswith("gx") else 0)
                if g.name.startswith("gx"):
                    g.scale = (0.001, g.scale.x, g.scale.z)
                else:
                    g.scale = (0.001, 1.6, g.scale.z)
        cam.location = loc; cam.rotation_euler = [math.radians(a) for a in rot]
        sc.render.filepath = str(OUT / f"grid_{view}.png")
        bpy.ops.render.render(write_still=True)
    for g in grid:
        bpy.data.objects.remove(g)
    # class map: flat colour per class
    palette = {n: hex_rgb(anchors[n][0]) for n in names}
    for i, n in enumerate(names):
        m = me.materials[i]
        m.diffuse_color = (*palette[n], 1)
    sh.color_type = "MATERIAL"
    sc.render.resolution_x, sc.render.resolution_y = 2000, 1000
    cam.data.ortho_scale = Hm * 2.3
    for view, rot, loc in (("classes_front", (90, 0, 0), (0, -5, Hm / 2)), ("classes_back", (90, 0, 180), (0, 5, Hm / 2))):
        cam.location = loc; cam.rotation_euler = [math.radians(a) for a in rot]
        sc.render.filepath = str(OUT / f"{view}.png")
        bpy.ops.render.render(write_still=True)
    print("DONE", flush=True)


main()
