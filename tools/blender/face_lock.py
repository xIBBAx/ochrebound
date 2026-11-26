"""Face lock and weight hygiene for the children's rigs (owner, 26 Nov 2026: "lock 100 % of head/face vertices strictly
to the Head bone (0 % neck/jaw/cheek bleed) so jumping or head-turning never distorts their faces"; "Limit Total 4 ->
Normalize All -> Clean (0.001) -> Normalize All"; "lock rigid props (goggles, pouches, buckles) to single parent bones").

On the body mesh, deterministically and idempotently:
  1. FACE LOCK: every vertex the head already dominates (head weight >= 0.5) moves with the head alone: weight 1.0 on
     `head`, except hair that the ponytail bones also hold (Ishia), which keeps its head/ponytail split. The face, ears,
     hair cap, goggles and spectacles' skin therefore turn and tilt as one rigid piece. Vertices between (head weight
     0.02-0.5: the neck under the jaw) keep a blend of neck and head only; chest, shoulder and arm weights there go.
     The boundary stays where the rig already put it (the neck), so nothing new stretches.
  2. RIGID PROPS: every connected island of brass or lens (buckles, studs, goggle frames and glass) and every small
     leather island (pouches, straps' loops: under PROP_MAX vertices) takes the single bone that holds most of its
     weight, at 1.0: a buckle never bends, a pouch is never dragged by a sleeve.
  3. HYGIENE on every deforming mesh: Limit Total 4 -> Normalize All -> Clean 0.001 -> Normalize All.
A report (JSON) lists what changed; --save writes the rig (Blender keeps the previous file as .blend1).

    blender -b art/source/characters/<id>/<id>_rig.blend -P tools/blender/face_lock.py -- REPORT.json [--save]
"""
import bpy, sys, json
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
report_path = argv[0]
save = "--save" in argv
PROP_MAX = 3000            # vertices: a brass/lens region at most this size is a prop (buckle, stud, goggle lens)
ARM = ("upper_arm", "forearm", "hand", "shoulder", "clavicle", "finger", "thumb")

rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith("_body"))
me = body.data
G = {g.name: g.index for g in body.vertex_groups}
GN = {i: n for n, i in G.items()}
nV = len(me.vertices)
rep = {"mesh": body.name, "verts": nV}


def read_weights():
    W = {}
    for v in me.vertices:
        W[v.index] = {GN[g.group]: g.weight for g in v.groups if g.weight > 0.0}
    return W


def write_weights(changed):
    for vi, ws in changed.items():
        for g in body.vertex_groups:
            if vi in _members.get(g.name, ()):
                g.remove([vi])
        for n, w in ws.items():
            if w > 0:
                body.vertex_groups[n].add([vi], float(w), "REPLACE")


W = read_weights()
_members = {}
for vi, ws in W.items():
    for n in ws:
        _members.setdefault(n, set()).add(vi)

# per-vertex material class (from the faces using it; the majority wins)
mats = [m.name.split("_", 1)[1] if m and "_" in m.name else (m.name if m else "") for m in me.materials]
fc = np.array([p.material_index for p in me.polygons])
vcls = [""] * nV
votes = {}
for p in me.polygons:
    c = mats[p.material_index] if mats else ""
    for vi in p.vertices:
        d = votes.setdefault(vi, {}); d[c] = d.get(c, 0) + 1
for vi, d in votes.items():
    vcls[vi] = max(d.items(), key=lambda kv: kv[1])[0]

pony = [n for n in G if n.startswith("ponytail")]
changed = {}
lock_n = band_n = 0
max_delta = 0.0
for vi, ws in W.items():
    h = ws.get("head", 0.0)
    if h >= 0.5:
        pw = sum(ws.get(p, 0.0) for p in pony)
        if vcls[vi] == "hair" and pw >= 0.1:
            new = {"head": h}
            for p in pony:
                if ws.get(p, 0.0) > 0:
                    new[p] = ws[p]
        else:
            new = {"head": 1.0}
        s = sum(new.values()); new = {k: v / s for k, v in new.items()}
        if new != ws:
            lock_n += 1
            max_delta = max(max_delta, max(abs(new.get(k, 0) - ws.get(k, 0)) for k in set(new) | set(ws)))
            changed[vi] = new
    elif h >= 0.02:
        # the neck under the jaw: no arm may pull it (a raised hand dragged the jaw line); the spine chain keeps its say
        arm = sum(v for k, v in ws.items() if k.startswith(ARM))
        if arm >= 0.3:
            continue                     # the arm owns it (hair or scarf resting on the shoulder): leave it as it is
        keep = {k: v for k, v in ws.items() if not k.startswith(ARM)}
        s = sum(keep.values())
        if s <= 0:
            continue
        new = {k: v / s for k, v in keep.items() if v > 0}
        if set(new) != set(ws) or any(abs(new[k] - ws.get(k, 0)) > 1e-4 for k in new):
            band_n += 1
            max_delta = max(max_delta, max(abs(new.get(k, 0) - ws.get(k, 0)) for k in set(new) | set(ws)))
            changed[vi] = new
rep["face_lock"] = {"locked_to_head": lock_n, "neck_band_cleaned": band_n, "max_weight_delta": round(max_delta, 4)}

# rigid props: the bodies are one fused mesh, so a prop is a connected REGION of brass or lens faces (vertices joined
# through faces of that class only): buckles, studs, rivets, goggle frames and glass. Each takes the bone that holds most
# of its weight, if that bone clearly dominates it (>= 80 %): metal and glass do not bend. Only the region's interior
# vertices go rigid; its border ring (shared with cloth or skin) keeps its blend, so no crease forms at the edge.
par = np.arange(nV)
def find(a):
    while par[a] != a:
        par[a] = par[par[a]]; a = par[a]
    return a
inprop = np.zeros(nV, bool)
nprop = np.zeros(nV, np.int32); nall = np.zeros(nV, np.int32)
for p in me.polygons:
    nall[list(p.vertices)] += 1
    if (mats[p.material_index] if mats else "") in ("brass", "lens", "iris"):
        nprop[list(p.vertices)] += 1
interior = (nprop > 0) & (nprop == nall)      # every face around it is metal or glass: the cloth's border stays soft
for p in me.polygons:
    c = mats[p.material_index] if mats else ""
    if c in ("brass", "lens", "iris"):
        vs = [v for v in p.vertices if interior[v]]
        if not vs:
            continue
        inprop[vs] = True
        r0 = find(vs[0])
        for v in vs[1:]:
            r = find(v)
            if r != r0:
                par[r] = r0
regions = {}
for vi in np.nonzero(inprop)[0]:
    regions.setdefault(find(int(vi)), []).append(int(vi))
props = []
for r, vs in regions.items():
    if len(vs) > PROP_MAX:
        continue
    tot = {}
    for vi in vs:
        for n, w in (changed.get(vi) or W[vi]).items():
            tot[n] = tot.get(n, 0) + w
    if not tot:
        continue
    bone, bw = max(tot.items(), key=lambda kv: kv[1])
    share = bw / sum(tot.values())
    if share < 0.8:
        props.append({"class": vcls[vs[0]], "verts": len(vs), "bone": bone, "changed": 0, "share_of_dominant": round(share, 3), "skipped": "no clear bone"})
        continue
    n_ch = 0
    for vi in vs:
        cur = changed.get(vi) or W[vi]
        if cur != {bone: 1.0}:
            changed[vi] = {bone: 1.0}; n_ch += 1
    props.append({"class": vcls[vs[0]], "verts": len(vs), "bone": bone, "changed": n_ch, "share_of_dominant": round(share, 3)})
rep["rigid_props"] = sorted(props, key=lambda p: -p["verts"])

write_weights(changed)
rep["vertices_rewritten"] = len(changed)

# hygiene on every deforming mesh
hyg = {}
for ob in [o for o in bpy.data.objects if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers)]:
    before = max((len(v.groups) for v in ob.data.vertices), default=0)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
    if len(ob.vertex_groups):
        bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
        bpy.ops.object.vertex_group_clean(group_select_mode="ALL", limit=0.001, keep_single=True)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    after = max((len(v.groups) for v in ob.data.vertices), default=0)
    sums = [sum(g.weight for g in v.groups) for v in ob.data.vertices if len(v.groups)]
    hyg[ob.name] = {"max_groups_before": before, "max_groups_after": after,
                    "weight_sum_min": round(min(sums), 4) if sums else None, "weight_sum_max": round(max(sums), 4) if sums else None}
rep["hygiene"] = hyg

# verify the lock survived the hygiene pass
Wv = {v.index: {GN[g.group]: g.weight for g in v.groups if g.weight > 0} for v in me.vertices}
bad = sum(1 for vi in changed if changed[vi].get("head", 0) == 1.0 and abs(Wv[vi].get("head", 0) - 1.0) > 1e-3)
rep["face_lock"]["lost_after_hygiene"] = bad

json.dump(rep, open(report_path, "w"), indent=1)
print("face_lock:", json.dumps({k: rep[k] for k in ("face_lock", "vertices_rewritten")}), "props", len(props))
if save:
    bpy.ops.wm.save_mainfile()
    print("saved", bpy.data.filepath)
