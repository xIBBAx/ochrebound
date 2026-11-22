"""Inspect a character rig: objects, bones, vertex groups, mesh islands (connected parts) near the wrists and hips.
    blender -b art/source/characters/<id>/<id>_rig.blend -P tools/qa/rig_probe.py -- OUT.json"""
import bpy, json, sys, bmesh
from collections import defaultdict
out = sys.argv[sys.argv.index("--") + 1]
rep = {"objects": []}
arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
rep["armature"] = arm.name if arm else None
rep["bones"] = [b.name for b in arm.data.bones] if arm else []
for o in bpy.data.objects:
    e = {"name": o.name, "type": o.type, "parent": o.parent.name if o.parent else None, "hide_render": o.hide_render}
    if o.type == "MESH":
        me = o.data
        e["verts"] = len(me.vertices); e["faces"] = len(me.polygons)
        e["groups"] = [g.name for g in o.vertex_groups]
        e["modifiers"] = [(m.type, m.name) for m in o.modifiers]
        e["materials"] = [m.name for m in me.materials if m]
        # islands
        bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
        seen = set(); islands = []
        for v in bm.verts:
            if v.index in seen: continue
            stack = [v]; comp = []
            seen.add(v.index)
            while stack:
                x = stack.pop(); comp.append(x.index)
                for ed in x.link_edges:
                    w = ed.other_vert(x)
                    if w.index not in seen: seen.add(w.index); stack.append(w)
            islands.append(comp)
        e["islands"] = len(islands)
        e["island_sizes"] = sorted((len(c) for c in islands), reverse=True)[:12]
        # dominant group per vertex, counts
        gi = {g.index: g.name for g in o.vertex_groups}
        dom = defaultdict(int); multi = defaultdict(int)
        for v in me.vertices:
            ws = sorted(((g.weight, gi.get(g.group, "?")) for g in v.groups), reverse=True)
            if ws: dom[ws[0][1]] += 1
            for w, n in ws[1:]:
                if w > 0.05: multi[(ws[0][1], n)] += 1
        e["dominant"] = dict(sorted(dom.items(), key=lambda x: -x[1])[:40])
        e["secondary_pairs"] = {f"{a}<-{b}": c for (a, b), c in sorted(multi.items(), key=lambda x: -x[1])[:40]}
        bm.free()
    rep["objects"].append(e)
json.dump(rep, open(out, "w"), indent=1)
print("rig probe written", out)
