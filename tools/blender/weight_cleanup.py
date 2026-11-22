"""Weight cleanup after the voxel-geodesic weights (repair of the "hands stick to the clothes" defect, audit OB-03/OB-04).

Measured cause (tools/qa/arm_isolation.py, 22 Nov): the Tripo maquettes stand with their arms hanging and the hands
resting on the hips, so the geodesic voxel weights bridge arm and garment where they touched. Swinging only Ishia's right
arm dragged 4,273 tunic/satchel/hip vertices by up to 22 cm; Kai's sleeves were partly weighted to the chest and satchel
(they lagged behind the arm and pulled the cuff toward the bag), and 2,400 of his trouser vertices followed the coat
panels (the knees pushed through the coat as pale patches).

What this does, on the body mesh only (hands, spectacles untouched), deterministically and idempotently:
  * arms, by geometry: a vertex is ARM if it lies within the limb's own radius of the upper-arm or forearm bone segment
    (radius = the 80th percentile distance of the vertices that bone already dominates, x 1.25) and its normal faces
    away from the bone axis. Outside the shoulder zone (first 30 % of the upper arm), ARM vertices keep only that arm's
    weights and every other vertex loses that arm's weights; weights are renormalised per vertex.
  * legs and coat, by material: trouser (cream) and boot faces below the hips lose coat-panel weights; coat faces lose
    shin and foot weights (a coat drapes from the hips, it does not walk).
Reports what it changed; --save writes the rig .blend (the previous file is kept by Blender as .blend1).
    blender -b art/source/characters/<id>/<id>_rig.blend -P tools/blender/weight_cleanup.py -- REPORT.json [--save]
"""
import bpy, sys, json, math
from mathutils import Vector
from mathutils.geometry import intersect_point_line

argv = sys.argv[sys.argv.index("--") + 1:]
report_path = argv[0]
save = "--save" in argv
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("_body"))
me = body.data
mw = body.matrix_world; nm = mw.to_3x3()
rmw = rig.matrix_world
G = {g.name: g.index for g in body.vertex_groups}
GN = {i: n for n, i in G.items()}
mats = [m.name.split("_", 1)[1] if m and "_" in m.name else (m.name if m else "") for m in me.materials]

def seg(bone):
    b = rig.data.bones[bone]
    return rmw @ b.head_local, rmw @ b.tail_local

def closest(p, a, b):
    q, t = intersect_point_line(p, a, b)
    t = max(0.0, min(1.0, t)); q = a + (b - a) * t
    return q, t, (p - q).length

# vertex -> materials of its faces
vmat = [set() for _ in me.vertices]
for poly in me.polygons:
    m = mats[poly.material_index] if poly.material_index < len(mats) else ""
    for vi in poly.vertices: vmat[vi].add(m)

def weights(v): return {GN[g.group]: g.weight for g in v.groups if g.group in GN}

def dominant(v):
    w = weights(v); return max(w, key=w.get) if w else None

rep = {"mesh": body.name, "verts": len(me.vertices), "arms": {}, "legs": {}}
coords = [mw @ v.co for v in me.vertices]
normals = [(nm @ v.normal).normalized() for v in me.vertices]

# --- arms -----------------------------------------------------------------------------------------------------------
changes = {}   # vi -> new weight dict
for S in ("L", "R"):
    ua, fa = f"upper_arm_{S}", f"forearm_{S}"
    arm_groups = {g for g in (ua, fa, f"hand_{S}") if g in G}
    segs = {ua: seg(ua), fa: seg(fa)}
    radius = {}
    for bone, (a, b) in segs.items():
        ds = sorted(closest(coords[i], a, b)[2] for i, v in enumerate(me.vertices) if dominant(v) == bone)
        radius[bone] = ds[int(0.8 * (len(ds) - 1))] * 1.25 if ds else 0.06
    n_arm = n_freed = n_claimed = 0; moved_groups = {}
    for i, v in enumerate(me.vertices):
        p = coords[i]
        q1, t1, d1 = closest(p, *segs[ua]); q2, t2, d2 = closest(p, *segs[fa])
        bone, q, t, d = (ua, q1, t1, d1) if d1 <= d2 else (fa, q2, t2, d2)
        if bone == ua and t < 0.30:
            continue                                     # the shoulder blends into the chest: leave it
        r = (p - q)
        outward = r.length > 1e-6 and normals[i].dot(r.normalized()) > 0.15
        is_arm = d <= radius[bone] and outward
        w = changes.get(i) or weights(v)
        arm_w = sum(w.get(g, 0.0) for g in arm_groups)
        if is_arm:
            n_arm += 1
            other = {g: x for g, x in w.items() if g not in arm_groups and x > 0}
            if other or arm_w <= 0:
                nw = {g: x for g, x in w.items() if g in arm_groups and x > 0}
                if not nw:
                    nw = {bone: 1.0}
                s = sum(nw.values()); nw = {g: x / s for g, x in nw.items()}
                changes[i] = nw; n_claimed += 1
                for g in other: moved_groups[g] = moved_groups.get(g, 0) + 1
        elif arm_w > 0:
            nw = {g: x for g, x in w.items() if g not in arm_groups and x > 0}
            if not nw:
                # all of it was the arm: hand it to the torso bone nearest along the body
                cand = [b for b in ("spine", "chest", "hips", "satchel") if b in G]
                best = min(cand, key=lambda b: closest(p, *seg(b))[2])
                nw = {best: 1.0}
            s = sum(nw.values()); nw = {g: x / s for g, x in nw.items()}
            changes[i] = nw; n_freed += 1
    rep["arms"][S] = {"radius_m": {k: round(x, 4) for k, x in radius.items()}, "arm_verts": n_arm,
                      "sleeve_verts_given_back_to_the_arm": n_claimed, "garment_verts_freed_from_the_arm": n_freed,
                      "torso_groups_removed_from_sleeve": moved_groups}

# --- legs and coat (by material) ---------------------------------------------------------------------------------------
coat_groups = {g for g in ("coat_L", "coat_R", "coat_B") if g in G}
walk_groups = {g for g in G if g.startswith(("shin_", "foot_", "toe_"))}
hip_z = (rmw @ rig.data.bones["hips"].head_local).z
n_trousers = n_coat = 0
if coat_groups and "--legs" in argv:      # off by default: the coat's lining shares the trouser material (test 22 Nov)
    legsegs = [seg(b) for b in ("thigh_L", "shin_L", "thigh_R", "shin_R") if b in rig.data.bones]
    lr = sorted(min(closest(coords[i], *sg)[2] for sg in legsegs) for i, v in enumerate(me.vertices) if dominant(v) in ("thigh_L", "thigh_R", "shin_L", "shin_R"))
    leg_r = lr[int(0.8 * (len(lr) - 1))] if lr else 0.09
    rep["leg_radius_m"] = round(leg_r, 4)
    for i, v in enumerate(me.vertices):
        ms = vmat[i]
        w = changes.get(i) or weights(v)
        # only the trouser cloth itself (every face around it is trouser cloth, inside the leg's own radius): straps, belts,
        # pouches and the coat's lining stay with whatever they hang from
        if ms == {"cream"} and coords[i].z < hip_z and any(w.get(g, 0) > 0 for g in coat_groups) \
                and min(closest(coords[i], *sg)[2] for sg in legsegs) <= leg_r:
            nw = {g: x for g, x in w.items() if g not in coat_groups and x > 0}
            if nw:
                s_ = sum(nw.values()); changes[i] = {g: x / s_ for g, x in nw.items()}; n_trousers += 1
        elif ms == {"coat"} and any(w.get(g, 0) > 0 for g in walk_groups):
            nw = {g: x for g, x in w.items() if g not in walk_groups and x > 0}
            if nw:
                s_ = sum(nw.values()); changes[i] = {g: x / s_ for g, x in nw.items()}; n_coat += 1
rep["legs"] = {"trouser_verts_freed_from_coat_panels": n_trousers, "coat_verts_freed_from_shins_and_feet": n_coat}

# --- bridges: edges joining an arm vertex to a garment vertex outside the shoulder (fused geometry) -------------------
# (reported, not cut: cutting would open holes in the shell; with clean weights these edges only stretch at extremes)
rep["changed_verts"] = len(changes)

for i, nw in changes.items():
    v = me.vertices[i]
    for g in list(v.groups):
        body.vertex_groups[g.group].remove([i])
    for gname, x in nw.items():
        if x > 1e-4: body.vertex_groups[gname].add([i], x, "REPLACE")
me.update()

# --- local mesh repair: separate each forearm/upper arm from the garment it was fused to (--separate) ----------------
# A face that joins an arm vertex to a garment vertex below the shoulder zone is a bridge left by the generator where
# the arm hung against the body. Bridges are removed and each side's opening is capped (n-gon fill, triangulated),
# the caps taking the material and the UVs of their nearest neighbours, so the painted texture continues.
if "--separate" in argv:
    import bmesh
    from mathutils.kdtree import KDTree
    gi = {g.index: g.name for g in body.vertex_groups}
    def dom_name(v):
        ws = [(g.weight, gi[g.group]) for g in v.groups]
        return max(ws)[1] if ws else ""
    side_of = {}
    shoulder = set()
    for S in ("L", "R"):
        a, b = seg(f"upper_arm_{S}")
        for i, v in enumerate(me.vertices):
            if dom_name(v) in (f"upper_arm_{S}", f"forearm_{S}", f"hand_{S}"):
                side_of[i] = S
                if closest(coords[i], a, b)[1] < 0.30: shoulder.add(i)
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    uv = bm.loops.layers.uv.active
    orig = bm.verts.layers.int.new("orig_index")
    for v in bm.verts: v[orig] = v.index
    cls = lambda v: side_of.get(v[orig], "")
    bridges = []
    for f in bm.faces:
        sides = {cls(v) for v in f.verts}
        if len(sides) > 1 and not any(v[orig] in shoulder for v in f.verts):
            bridges.append(f)
    rep["bridge_faces_removed"] = len(bridges)
    vuv = {}; vmatidx = {}
    for f in bm.faces:
        if f in bridges: continue
        for l in f.loops:
            vuv.setdefault(l.vert[orig], l[uv].uv.copy() if uv else None); vmatidx.setdefault(l.vert[orig], f.material_index)
    bmesh.ops.delete(bm, geom=bridges, context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    # the garment side of each cut is a long thin slit where the arm lay along it: zip it shut by welding facing boundary
    # vertices (within 2.5 cm), so the cloth closes like cloth instead of taking a flat patch
    gb = [v for v in bm.verts if cls(v) == "" and any(e.is_boundary for e in v.link_edges)]
    if gb:
        rd = bmesh.ops.remove_doubles(bm, verts=gb, dist=0.025)
        rep["garment_slit_verts_welded"] = len(gb)
    # walk the new openings; cap each same-class run on its own (the arm's opening and the garment's opening meet at the
    # armpit, and one cap across both would tie them together again)
    bnd = {e for e in bm.edges if e.is_boundary}
    def other_bnd(v, came):
        for e in v.link_edges:
            if e in bnd and e is not came: return e
        return None
    seen = set(); caps = []
    for e0 in list(bnd):
        if e0 in seen: continue
        loop = [e0.verts[0]]; e = e0; v = e0.verts[1]; seen.add(e0); ok = True
        while v is not loop[0]:
            loop.append(v); e = other_bnd(v, e)
            if e is None or e in seen: ok = False; break
            seen.add(e); v = e.other_vert(v)
        if not ok or len(loop) < 3: continue
        # only openings this step made: at least one vertex on each side of a removed bridge
        classes = [cls(x) for x in loop]
        if len(set(classes)) == 1 and len(loop) > 400: continue      # an original open border of the shell
        k = next((i for i in range(len(loop)) if classes[i] != classes[i - 1]), 0)
        loop = loop[k:] + loop[:k]; classes = classes[k:] + classes[:k]
        runs, cur = [], [loop[0]]
        for x, c, pc in zip(loop[1:], classes[1:], classes[:-1]):
            if c == pc: cur.append(x)
            else: runs.append(cur); cur = [x]
        runs.append(cur)
        if len(runs) > 1 and classes[0] == classes[-1]: runs[0] = runs.pop() + runs[0]
        for run in runs:
            if len(run) < 3: continue
            try: f = bm.faces.new(run)
            except ValueError: continue
            f.material_index = vmatidx.get(run[0][orig], 0)
            if uv:
                for l in f.loops:
                    u = vuv.get(l.vert[orig])
                    if u is not None: l[uv].uv = u
            caps.append(f)
    tri = bmesh.ops.triangulate(bm, faces=caps, quad_method="BEAUTY", ngon_method="BEAUTY")
    capf = tri.get("faces") or caps
    bmesh.ops.recalc_face_normals(bm, faces=capf)
    rep["openings_capped"] = len(caps); rep["cap_faces_added"] = len(capf)
    bm.to_mesh(me); bm.free(); me.update()

json.dump(rep, open(report_path, "w"), indent=1)
print("WEIGHT_CLEANUP", json.dumps(rep))
if save:
    bpy.ops.wm.save_mainfile()
    print("saved", bpy.data.filepath)
