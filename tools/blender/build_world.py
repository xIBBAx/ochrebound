"""Build the Sunlit Margin (Stage 0) as a layered 3D blockout for the gouache-and-ink compositor.

    blender -b --factory-startup -P tools/blender/build_world.py -- margin_stage0

Reads art/spec/world/<id>.json (the same layout Unity builds its colliders from) and writes
art/source/world/<id>.blend with one collection per depth layer (fore, play, near, mid, far) and a
"props" collection of pieces that move in the engine (bridge deck, lanterns, banners, water wheel).

Axes: Blender X = world x (metres, right), Blender Z = world y (up), Blender Y = depth away from the camera.
Every material is a flat gouache colour with a little noise, carries its paint class in pass_index, and
writes the surface position to the "rest" AOV so pigment texture sticks to surfaces like it does on the
characters. Deterministic: one seed per district.
"""
import json
import math
import random
import sys
import zlib
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import margin_kit as K  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
WID = sys.argv[sys.argv.index("--") + 1]
W = json.loads((ROOT / f"art/spec/world/{WID}.json").read_text())
OUT = ROOT / f"art/source/world/{WID}.blend"

PALETTE = {   # class: (sRGB hex, noise)
    "stone": ("#cfa77c", 0.10), "stone_dark": ("#a37b56", 0.10), "ochre": ("#c97a3c", 0.12), "ochre_light": ("#dfa262", 0.10),
    "plaster": ("#ead9b8", 0.06), "timber": ("#7d5333", 0.10), "timber_dark": ("#573822", 0.08), "terracotta": ("#b65a3a", 0.08),
    "vellum": ("#f1e3c0", 0.05), "vellum_red": ("#c2462e", 0.06), "foliage": ("#6e8a3a", 0.14), "foliage_dark": ("#4e6a2c", 0.12),
    "brass": ("#c58d42", 0.06), "iron": ("#4c4b50", 0.06), "slate": ("#5d6670", 0.08), "teal_tile": ("#2f7a76", 0.08),
    "water": ("#6fa6a5", 0.05), "glass": ("#b6d2c6", 0.04), "rope": ("#a88a58", 0.06), "paper": ("#f3ead4", 0.03),
    "smooth": ("#fbfbf8", 0.0), "chalk": ("#f4f1e6", 0.0), "ink": ("#2a1c17", 0.0), "cat": ("#e9dcc6", 0.05),
    "cat_dark": ("#5a4636", 0.05), "warm_glow": ("#ffcf87", 0.0), "copyhouse": ("#dfe1df", 0.0), "copper": ("#b9733f", 0.08),
    # 21 Nov kit (tools/blender/margin_kit.py): limewashed and ochre-plastered walls, indigo shutters, olive and cypress
    "limewash": ("#efe6d2", 0.05), "ochre_plaster": ("#d9a46a", 0.09), "rose_plaster": ("#dcb39a", 0.07),
    "indigo_shutter": ("#46546f", 0.06), "linen_ochre": ("#d8b170", 0.05), "olive_leaf": ("#7d8656", 0.12),
    "cypress": ("#3f5636", 0.10), "palm_leaf": ("#6b7f3e", 0.10), "hanji": ("#ece0c4", 0.04), "copyhouse_shade": ("#b9bdbc", 0.0),
    "shadow_figure": ("#5a4134", 0.04), "shadow_cloth": ("#6e4b3a", 0.05),
    "rock": ("#d29a62", 0.0),          # cliff strata: one class, banded in the shader (no face-grid staircase)
    # townspeople in the town's story colours (Meadow Light: warm colour only where the story is)
    "town_skin": ("#a06c4d", 0.04), "tunic_red": ("#b9462f", 0.05), "tunic_ochre": ("#c98b3a", 0.05),
    "tunic_teal": ("#2e7f87", 0.05), "tunic_indigo": ("#3d4f8e", 0.05), "linen": ("#eee5d0", 0.04),
}
ROCK_BANDS = ["#e2b47e", "#cf9459", "#dcaa72", "#b8875f", "#d9a06a"]   # warm ochre beds and a cooler sandstone
CLASSES = list(PALETTE)
MATS = {}


def srgb_lin(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c]


def make_mat(name):
    hx, noise = PALETTE[name]
    m = bpy.data.materials.new(f"w_{name}")
    m.pass_index = CLASSES.index(name) + 1
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.85
    base = srgb_lin(hx)
    if noise > 0:
        tex = nt.nodes.new("ShaderNodeTexNoise"); tex.inputs["Scale"].default_value = 3.5; tex.inputs["Detail"].default_value = 3.0
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        nt.links.new(geo.outputs["Position"], tex.inputs["Vector"])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].color = (*[c * (1 - noise) for c in base], 1)
        ramp.color_ramp.elements[1].color = (*[min(1, c * (1 + noise)) for c in base], 1)
        nt.links.new(tex.outputs["Fac"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (*base, 1)
    if name == "rock":
        # strata: height warped by low-frequency noise, divided into beds, mapped through soft colour stops
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Position"], sep.inputs[0])
        warp = nt.nodes.new("ShaderNodeTexNoise"); warp.inputs["Scale"].default_value = 0.11; warp.inputs["Detail"].default_value = 2.0
        nt.links.new(geo.outputs["Position"], warp.inputs["Vector"])
        mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = 2.4
        nt.links.new(warp.outputs["Fac"], mul.inputs[0])
        add = nt.nodes.new("ShaderNodeMath"); add.operation = "ADD"
        nt.links.new(sep.outputs["Z"], add.inputs[0]); nt.links.new(mul.outputs[0], add.inputs[1])
        div = nt.nodes.new("ShaderNodeMath"); div.operation = "DIVIDE"; div.inputs[1].default_value = 5.5
        nt.links.new(add.outputs[0], div.inputs[0])
        fr = nt.nodes.new("ShaderNodeMath"); fr.operation = "FRACT"; nt.links.new(div.outputs[0], fr.inputs[0])
        ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.interpolation = "EASE"
        cr = ramp.color_ramp
        n = len(ROCK_BANDS)
        while len(cr.elements) < n:
            cr.elements.new(0.5)
        for i, hx2 in enumerate(ROCK_BANDS):
            cr.elements[i].position = i / n
            cr.elements[i].color = (*srgb_lin(hx2), 1)
        nt.links.new(fr.outputs[0], ramp.inputs["Fac"])
        grain = nt.nodes.new("ShaderNodeTexNoise"); grain.inputs["Scale"].default_value = 2.2; grain.inputs["Detail"].default_value = 4.0
        nt.links.new(geo.outputs["Position"], grain.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"; mix.inputs["Factor"].default_value = 0.18
        nt.links.new(ramp.outputs["Color"], mix.inputs["A"]); nt.links.new(grain.outputs["Color"], mix.inputs["B"])
        nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    if name in ("warm_glow",):
        bsdf.inputs["Emission Color"].default_value = (*base, 1); bsdf.inputs["Emission Strength"].default_value = 1.2
    aov = nt.nodes.new("ShaderNodeOutputAOV"); aov.aov_name = "rest"
    geo2 = nt.nodes.new("ShaderNodeNewGeometry")
    nt.links.new(geo2.outputs["Position"], aov.inputs["Color"])
    return m


def M(name):
    if name not in MATS:
        MATS[name] = make_mat(name)
    return MATS[name]


# --------------------------------------------------------------------------------------- mesh kit
class Builder:
    """Accumulates geometry per (collection, material, object-name) so a district is a few objects."""
    def __init__(self):
        self.bms = {}
        self.part = 0

    def bm(self, col, obj, mat):
        key = (col, obj)
        if key not in self.bms:
            self.bms[key] = (bmesh.new(), [])
        bm, mats = self.bms[key]
        if mat not in mats:
            mats.append(mat)
        return bm, mats.index(mat)

    def box(self, col, obj, mat, x0, x1, y0, y1, z0, z1, rot=0.0, pivot=None):
        bm, mi = self.bm(col, obj, mat)
        vs = [bm.verts.new((x, y, z)) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        if rot:
            c = Vector(pivot) if pivot else Vector(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
            for v in vs:
                d = v.co - c
                v.co = c + Vector((d.x * math.cos(rot) - d.z * math.sin(rot), d.y, d.x * math.sin(rot) + d.z * math.cos(rot)))
        idx = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        for f in idx:
            face = bm.faces.new([vs[i] for i in f]); face.material_index = mi

    def cyl(self, col, obj, mat, p0, p1, r0, r1=None, seg=12):
        bm, mi = self.bm(col, obj, mat)
        r1 = r0 if r1 is None else r1
        a, b = Vector(p0), Vector(p1)
        ax = (b - a).normalized()
        u = ax.orthogonal().normalized(); v = ax.cross(u)
        ring0, ring1 = [], []
        for i in range(seg):
            t = 2 * math.pi * i / seg
            d = u * math.cos(t) + v * math.sin(t)
            ring0.append(bm.verts.new(a + d * r0)); ring1.append(bm.verts.new(b + d * r1))
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i])); f.material_index = mi
        f = bm.faces.new(list(reversed(ring0))); f.material_index = mi
        if r1 > 1e-4:
            f = bm.faces.new(ring1); f.material_index = mi

    def sphere(self, col, obj, mat, c, r, sx=1, sy=1, sz=1, seg=12):
        bm, mi = self.bm(col, obj, mat)
        seg = max(seg, 12)
        res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2 + 2, radius=r)
        for v in res["verts"]:
            v.co = Vector((c[0] + v.co.x * sx, c[1] + v.co.y * sy, c[2] + v.co.z * sz))
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = mi
            f.smooth = True

    def slab(self, col, obj, mat, a, b, y0, y1, t):
        """A plank of thickness t from point a to point b in the XZ plane (rafters, roofs, braces)."""
        bm, mi = self.bm(col, obj, mat)
        A, Bv = Vector((a[0], 0, a[1])), Vector((b[0], 0, b[1]))
        d = (Bv - A).normalized(); n = Vector((-d.z, 0, d.x)) * (t / 2)
        pts = [A + n, Bv + n, Bv - n, A - n]
        vs = [bm.verts.new((p.x, y, p.z)) for y in (y0, y1) for p in pts]
        for f in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
            face = bm.faces.new([vs[k] for k in f]); face.material_index = mi

    def prism(self, col, obj, mat, poly, y0, y1):
        """Extrude a convex XZ polygon through depth y0..y1 (gable ends, pediments)."""
        bm, mi = self.bm(col, obj, mat)
        f0 = [bm.verts.new((px, y0, pz)) for px, pz in poly]
        f1 = [bm.verts.new((px, y1, pz)) for px, pz in poly]
        n = len(poly)
        face = bm.faces.new(list(reversed(f0))); face.material_index = mi
        face = bm.faces.new(f1); face.material_index = mi
        for i in range(n):
            j = (i + 1) % n
            face = bm.faces.new((f0[i], f0[j], f1[j], f1[i])); face.material_index = mi

    def arch(self, col, obj, mat, cx, y0, y1, zspring, r, thick, seg=14):
        """Semicircular arch ring (voussoirs) in the XZ plane, depth y0..y1."""
        bm, mi = self.bm(col, obj, mat)
        for i in range(seg):
            a0, a1 = math.pi * i / seg, math.pi * (i + 1) / seg
            pts = []
            for a, rr in ((a0, r), (a1, r), (a1, r + thick), (a0, r + thick)):
                pts.append((cx + math.cos(a) * rr, zspring + math.sin(a) * rr))
            vs = [bm.verts.new((x, y, z)) for y in (y0, y1) for (x, z) in pts]
            for f in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
                face = bm.faces.new([vs[k] for k in f]); face.material_index = mi

    def finish(self):
        for (col, obj), (bm, mats) in self.bms.items():
            me = bpy.data.meshes.new(obj)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(me); bm.free()
            ob = bpy.data.objects.new(obj, me)
            for m in mats:
                me.materials.append(M(m))
            bpy.data.collections[col].objects.link(ob)
            self.part += 1
            ob.pass_index = self.part
            bev = ob.modifiers.new("bevel", "BEVEL"); bev.width = 0.012; bev.segments = 1; bev.limit_method = "ANGLE"


B = Builder()
R = random.Random(7)


# ------------------------------------------------------------------------------------- districts
def terrace(s):
    """Coursed stone retaining wall from bottom to top, cap stones, moss tufts. Front face at y = 0."""
    x0, x1, top, bot = s["x0"], s["x1"], s["top"], max(s["bottom"], -6.6)
    obj = f"wall_{s['id']}"
    B.box("play", obj, "stone", x0, x1, 0.06, 2.5, bot, top - 0.14)   # lime mortar bed, close to the stone
    # random ashlar (Painterly revamp: no uniform brick grid): courses of uneven height, stones of uneven length,
    # through-stones spanning two courses, each set at its own depth so the sun picks out their faces
    z = top - 0.16
    course = 0
    while z > bot:
        h = R.uniform(0.24, 0.46)
        zb = max(bot, z - h)
        x = x0 - R.uniform(0.0, 0.5)
        while x < x1:
            w = R.uniform(0.42, 1.25) * (0.75 + h)
            xa, xb = max(x0, x), min(x1, x + w - R.uniform(0.02, 0.04))
            tall = R.random() < 0.12 and zb - bot > 0.5
            zlo = max(bot, zb - R.uniform(0.22, 0.4)) if tall else zb
            if xb - xa > 0.08:
                inset = R.uniform(0.0, 0.055)
                B.box("play", obj, "stone" if R.random() > 0.22 else "stone_dark", xa, xb, inset, 2.5, zlo + R.uniform(0.01, 0.025), z - R.uniform(0.01, 0.025))
            x += w
        z = zb; course += 1
    # cap stones: a projecting coping course
    x = x0
    while x < x1:
        w = R.uniform(0.7, 1.1)
        B.box("play", obj, "stone_dark", x, min(x1, x + w - 0.02), -0.06, 2.6, top - 0.16, top)
        x += w
    Rt = random.Random(zlib.crc32(obj.encode()))
    px = x0 + Rt.uniform(2.5, 4.5)
    while px < x1 - 1.0 and top - bot > 1.6:          # buttress piers break the long courses
        B.box("play", obj, "stone", px, px + 0.55, -0.22, 2.5, bot, top - 0.2)
        B.box("play", obj, "stone_dark", px - 0.04, px + 0.59, -0.28, 2.5, top - 0.36, top - 0.2)
        nxt = px + Rt.uniform(5.0, 7.5)
        mid = (px + 0.55 + min(nxt, x1)) / 2
        if Rt.random() < 0.45 and min(nxt, x1) - px > 3.0 and top - bot > 2.4:   # an arched cellar niche in the bay
            o = K.arch_poly(mid, max(bot, top - 2.6), 1.1, 0.9, pointed=Rt.random() < 0.5)
            B.prism("play", obj, "ink", o, -0.01, 0.02)
            if Rt.random() < 0.5:                     # half of them closed with a timber cellar door
                B.prism("play", obj, "timber", o, -0.03, -0.005)
        elif Rt.random() < 0.5:                       # a stone drain spout with a stain below it
            B.box("play", obj, "stone_dark", mid - 0.09, mid + 0.09, -0.35, 0.1, top - 0.75, top - 0.62)
            B.box("play", obj, "stone_dark", mid - 0.12, mid + 0.12, -0.005, 0.01, max(bot, top - 2.4), top - 0.78)
        px = nxt
    grass_edge(s["id"], x0, x1, top)


def grass_edge(sid, x0, x1, top):
    """Sunlit meadow along the walkway's front edge (owner's clip: lush grass against white stone): tufts of tapered
    blades with a few wildflowers, each tuft its own prop so the engine's wind shader moves it. Never over a step."""
    Rg = random.Random(zlib.crc32(f"grass_{sid}".encode()))
    x = x0 + Rg.uniform(0.1, 0.5); k = 0
    while x < x1 - 0.35:
        w = Rg.uniform(0.5, 1.1)
        o = f"prop_wind_grass_{sid}_{k}"
        for b in range(int(w * Rg.uniform(34, 52))):
            bx = x + Rg.uniform(0, w); h = Rg.uniform(0.12, 0.34) * (1.0 - 0.5 * abs((bx - x) / w - 0.5))
            lean = Rg.uniform(-0.05, 0.09)
            B.cyl("props", o, "foliage" if Rg.random() < 0.62 else "foliage_dark", (bx, Rg.uniform(-0.12, 0.05), top - 0.03),
                  (bx + lean, Rg.uniform(-0.12, 0.05), top + h), Rg.uniform(0.010, 0.016), 0.0, seg=3)
        for f in range(Rg.randint(0, 3)):           # wildflowers: cream, a few poppies
            fx = x + Rg.uniform(0.1, w - 0.1); fh = Rg.uniform(0.16, 0.3)
            B.cyl("props", o, "foliage_dark", (fx, -0.08, top - 0.02), (fx + 0.02, -0.08, top + fh), 0.007, 0.004, seg=3)
            B.sphere("props", o, "vellum" if Rg.random() < 0.7 else "vellum_red", (fx + 0.02, -0.09, top + fh + 0.02), 0.03, 1.2, 1.0, 0.8, seg=6)
        x += w + Rg.uniform(0.05, 0.6); k += 1


def house(col, obj, x, y, w, h, roof_h=1.0, wall=None, roof=None, windows=None, door=True, depth=2.0, base=0.0, **kw):
    """A Margin house from the kit (each object name seeds its own variation). roof/roof_h are kept for callers."""
    K.dar(B, col, obj, x, y, w, h, random.Random(zlib.crc32(obj.encode())), base=base, depth=depth,
          wall=wall if wall not in (None, "plaster") else None,
          door=door, windows=windows, detail=2 if col in ("play", "near") else 1, **kw)


def market():
    for i, x in enumerate((1.5, 5.0, 20.0)):   # stalls under vellum awnings (the press window stays clear)
        o = f"stall_{i}"
        for px in (x, x + 2.6):
            B.box("play", o, "timber", px, px + 0.1, 1.2, 1.3, 0, 2.3)
        aw = f"prop_wind_cloth_stall_{i}"
        B.box("props", aw, "vellum" if i % 2 else "vellum_red", x - 0.25, x + 2.95, 0.6, 1.5, 2.25, 2.31, rot=0.10, pivot=(x + 1.35, 1.0, 2.28))
        for k in range(9):   # striped valance facing the street: even slats, one line, scalloped by alternate drop
            vx = x - 0.25 + k * 3.2 / 9
            B.box("props", aw, ("vellum_red" if k % 2 else "vellum") if i % 2 else ("vellum" if k % 2 else "vellum_red"),
                  vx + 0.004, vx + 3.2 / 9 - 0.004, 0.52, 0.56, 1.99 + (0.05 if k % 2 else 0.0), 2.33)
        B.box("play", o, "timber", x, x + 2.7, 1.0, 1.6, 0.85, 0.95)
        for k in range(4):
            B.box("play", o, "paper", x + 0.15 + k * 0.6, x + 0.6 + k * 0.6, 1.05, 1.5, 0.95, 0.95 + R.uniform(0.08, 0.35))
        for k in range(2):
            B.cyl("play", o, "rope", (x + 0.3 + k * 1.8, 0.9, 0), (x + 0.3 + k * 1.8, 0.9, 0.45), 0.22, 0.26)
    # notice board (inspectable): frame, notices, the smooth page with its stamp
    nx = 9.0
    B.box("play", "notice_board", "timber_dark", nx - 1.0, nx - 0.88, 0.4, 0.5, 0, 2.1)
    B.box("play", "notice_board", "timber_dark", nx + 0.88, nx + 1.0, 0.4, 0.5, 0, 2.1)
    B.box("play", "notice_board", "timber", nx - 1.0, nx + 1.0, 0.45, 0.55, 0.85, 2.0)
    B.box("play", "notice_board", "timber_dark", nx - 1.1, nx + 1.1, 0.35, 0.6, 2.0, 2.12)
    for k, (px, pz, pw, ph, rot) in enumerate(((-0.82, 1.15, 0.42, 0.55, 0.05), (-0.3, 1.25, 0.5, 0.6, -0.04), (0.3, 1.05, 0.4, 0.5, 0.06), (0.25, 1.55, 0.45, 0.35, -0.03))):
        B.box("play", "notice_board", "paper", nx + px, nx + px + pw, 0.41, 0.44, pz, pz + ph, rot=rot)
    B.box("play", "smooth_page", "smooth", nx - 0.72, nx - 0.3, 0.40, 0.42, 1.48, 1.9)
    B.box("play", "smooth_page", "vellum_red", nx - 0.7, nx - 0.32, 0.39, 0.40, 1.62, 1.70, rot=0.18)


def presshouse():
    house("play", "presshouse", 11.5, 2.2, 7.0, 3.6, roof_h=1.6, windows=0, door=False, depth=3.0)
    # the big press window (Orrin works inside)
    B.box("play", "presshouse", "timber_dark", 13.2, 16.8, 2.16, 2.22, 1.0, 3.0)
    B.box("play", "presshouse", "ink", 13.35, 16.65, 2.12, 2.17, 1.12, 2.88)
    B.box("play", "presshouse", "timber_dark", 14.95, 15.05, 2.1, 2.16, 1.12, 2.88)
    B.box("play", "presshouse", "warm_glow", 13.5, 14.8, 2.4, 2.45, 1.2, 2.2)
    for k in range(6):   # notices pegged to dry on a line (paper: they lift in the wind)
        B.box("props", f"prop_wind_paper_press_{k}", "paper", 12.0 + k * 0.9, 12.45 + k * 0.9, 1.6, 1.62, 3.0, 3.45)
    B.cyl("play", "presshouse", "rope", (11.8, 1.6, 3.48), (17.6, 1.6, 3.48), 0.012)
    o = "presshouse_masonry"
    for px in (11.45, 12.55, 17.35, 18.2):        # pilasters on a plinth: the facade steps forward and back
        B.box("play", o, "plaster", px, px + 0.32, 1.98, 2.2, 0.42, 3.3)
        B.box("play", o, "stone", px - 0.05, px + 0.37, 1.92, 2.2, 0.0, 0.46)
    B.box("play", o, "stone", 11.25, 18.75, 1.72, 2.25, 3.3, 3.52)           # projecting cornice
    for k in range(25):                                                     # dentils under it
        dx = 11.4 + k * 0.29
        B.box("play", o, "stone", dx, dx + 0.13, 1.92, 2.2, 3.18, 3.3)
    B.box("play", o, "plaster", 12.95, 13.22, 1.8, 2.2, 0.95, 3.08)         # deep reveal round the workshop opening
    B.box("play", o, "plaster", 16.78, 17.05, 1.8, 2.2, 0.95, 3.08)
    B.box("play", o, "plaster", 12.95, 17.05, 1.8, 2.2, 3.0, 3.16)
    B.box("play", o, "timber_dark", 13.0, 17.0, 2.3, 4.6, 0.0, 1.02)       # the workshop floor inside, at the counter
    B.box("play", o, "iron", 18.05, 18.1, 1.3, 1.9, 2.72, 2.77)             # the press's hanging sign (story colour)
    B.box("play", o, "vellum_red", 17.78, 18.38, 1.5, 1.54, 2.2, 2.68)
    B.box("play", o, "ink", 17.95, 18.2, 1.49, 1.5, 2.36, 2.52)
    # the counter Orrin works behind: its own prop, drawn in front of him (his feet are behind it, never in the air)
    B.box("props", "prop_press_counter", "timber", 13.05, 16.95, 1.75, 1.95, 0.0, 1.32)
    B.box("props", "prop_press_counter", "timber_dark", 12.98, 17.02, 1.7, 1.97, 1.28, 1.38)
    for k in range(5):
        B.box("props", "prop_press_counter", "timber_dark", 13.2 + k * 0.92, 13.26 + k * 0.92, 1.73, 1.74, 0.08, 1.24)


def bridge_frame():
    br = W["bridge"]
    for px in br["posts"]:
        B.box("play", "bridge_posts", "timber_dark", px - 0.13, px + 0.13, -0.1, 0.16, br["deck"] - 0.6, br["deck"] + 1.15)
        B.box("play", "bridge_posts", "timber_dark", px - 0.13, px + 0.13, 1.5, 1.76, br["deck"] - 0.6, br["deck"] + 1.15)
        B.sphere("play", "bridge_posts", "brass", (px, -0.1, br["deck"] + 1.17), 0.07)
    # trestles down into the gorge
    for px in (34.0, 42.0):
        # a battered stone pier from the stream bed, coursed, with a timber cap
        z = -6.2; c = 0
        while z < br["deck"] - 1.1:
            hw = 0.62 - 0.12 * (z + 6.2) / 6.0
            B.box("play", "bridge_piers", "stone" if c % 3 else "stone_dark", px - hw, px + hw, 0.5, 1.4, z, z + 0.42)
            z += 0.44; c += 1
        B.box("play", "bridge_piers", "timber_dark", px - 0.75, px + 0.75, 0.42, 1.5, br["deck"] - 1.12, br["deck"] - 0.9)
        # king-post truss: two raking struts from the cap to the deck beam, a post, iron straps
        for sgn in (-1, 1):   # raking struts rise from the pier cap out to the deck beam, mirrored
            xa, xb = (px, px + 1.45) if sgn > 0 else (px - 1.45, px)
            B.box("play", "bridge_truss", "timber", xa, xb, 0.55, 0.72, br["deck"] - 1.0, br["deck"] - 0.88,
                  rot=sgn * 0.42, pivot=(px, 0.6, br["deck"] - 0.94))
        B.box("play", "bridge_truss", "timber_dark", px - 0.09, px + 0.09, 0.5, 0.75, br["deck"] - 1.0, br["deck"] - 0.2)
        B.box("play", "bridge_truss", "iron", px - 0.12, px + 0.12, 0.48, 0.5, br["deck"] - 0.62, br["deck"] - 0.52)
    B.box("play", "bridge_truss", "timber_dark", 30.0, 46.0, 0.45, 0.62, br["deck"] - 0.42, br["deck"] - 0.18)   # deck beam
    # rope rails with sag, both sides
    for y in (-0.05, 1.6):
        for a, b in ((30.0, 38.0), (38.0, 46.0)):
            n = 10
            pts = [(a + (b - a) * i / n, y, br["deck"] + 1.0 - 0.22 * math.sin(math.pi * i / n)) for i in range(n + 1)]
            for p, q in zip(pts, pts[1:]):
                B.cyl("play", "bridge_rope", "rope", p, q, 0.022, seg=6)
    # gorge: rock faces and the stream
    for gx0, gx1 in ((29.2, 30.3), (45.7, 46.8)):   # coursed abutments where the deck lands
        z = -6.6; c = 0
        while z < 1.0:
            xa = gx0 - (0.12 if c % 2 else 0.0)
            while xa < gx1:
                wa = R.uniform(0.38, 0.62)
                B.box("play", "gorge", "stone" if R.random() > 0.2 else "stone_dark", max(gx0, xa), min(gx1, xa + wa - 0.025), 0.0, 4.0, z + 0.01, min(1.0, z + 0.33) - 0.01)
                xa += wa
            z += 0.34; c += 1
    B.box("play", "gorge", "water", 30.0, 46.0, -0.5, 3.5, -6.6, -6.25)
    for k in range(14):
        B.sphere("play", "gorge", "stone_dark" if k % 2 else "stone", (R.uniform(30.5, 45.5), R.uniform(0.0, 2.5), -6.2), R.uniform(0.2, 0.5), 1.4, 1.0, 0.6)
    for gx, s_ in ((30.3, 1), (45.7, -1)):   # broken rock ledges down the gorge walls (no backdrop: the town shows through)
        for k in range(7):
            z = -6.0 + k * 0.95
            B.box("play", "gorge", "rock" if k % 2 else "stone_dark", gx - (0.9 if s_ > 0 else 0) + s_ * R.uniform(0, 0.35),
                  gx + (0.9 if s_ < 0 else 0) + s_ * R.uniform(0, 0.35), 0.2, 3.5, z, z + 0.95)


def kargah_row():
    house("play", "workshop_a", 47.0, 2.0, 4.6, 3.0, roof_h=1.2, windows=2, base=1.6)
    house("play", "workshop_b", 52.6, 2.4, 3.6, 2.6, roof_h=1.0, wall="stone", windows=1, base=1.6)
    # half-built scaffold and a chalked foundation (room to grow)
    sx = 50.2
    for px in (sx, sx + 1.6, sx + 3.2):
        B.box("play", "scaffold", "timber", px, px + 0.09, 0.9, 0.99, 1.6, 5.2)
    for zz in (2.9, 4.2):
        B.box("play", "scaffold", "timber", sx - 0.1, sx + 3.4, 0.86, 0.95, zz, zz + 0.07)
        B.box("play", "scaffold", "timber_dark", sx, sx + 3.2, 0.95, 1.05, zz + 0.07, zz + 0.12)
    B.box("play", "scaffold", "timber", sx, sx + 1.7, 0.92, 0.97, 1.7, 1.78, rot=0.68, pivot=(sx, 0, 1.7))
    B.box("play", "foundation", "stone_dark", 47.5, 51.0, 0.55, 1.2, 1.6, 1.85)
    for k in range(5):
        B.box("play", "foundation", "chalk", 47.7 + k * 0.7, 47.72 + k * 0.7 + 0.5, 0.53, 0.54, 1.72, 1.735)
    for k in range(3):   # empty brackets waiting for lamps
        B.box("play", "brackets", "iron", 47.6 + k * 1.5, 47.66 + k * 1.5, 1.94, 2.0, 4.0, 4.35)
        B.box("play", "brackets", "iron", 47.6 + k * 1.5, 47.95 + k * 1.5, 1.9, 1.96, 4.29, 4.35)


def drafting_tower():
    x0, x1 = 56.4, 64.0
    B.box("play", "drafting_tower", "plaster", x0 + 0.6, x1 - 0.4, 1.4, 4.4, 1.6, 9.2)
    for z in (3.0, 5.6, 7.8):
        B.box("play", "drafting_tower", "timber_dark", x0 + 0.5, x1 - 0.3, 1.35, 1.42, z - 0.1, z)
    o = "tower_masonry"
    for cx_ in (x0 + 0.6, x1 - 0.85):                       # quoins up both corners, alternating long and short
        z = 1.6; c = 0
        while z < 9.1:
            w_ = 0.42 if c % 2 else 0.26
            B.box("play", o, "stone", cx_ - (0 if cx_ < (x0 + x1) / 2 else w_ - 0.25), cx_ + (w_ if cx_ < (x0 + x1) / 2 else 0.25), 1.3, 1.45, z + 0.01, z + 0.3)
            z += 0.32; c += 1
    B.box("play", o, "stone_dark", x0 + 0.5, x1 - 0.3, 1.25, 1.45, 1.6, 2.2)        # coursed base
    for wx, wz in ((58.2, 3.6), (58.2, 6.3), (63.0, 3.6)):  # windows in deep reveals with open shutters
        B.box("play", o, "ink", wx - 0.42, wx + 0.42, 1.38, 1.4, wz, wz + 1.25)
        for sx_ in (wx - 0.42 - 0.08, wx + 0.42):
            B.box("play", o, "plaster", sx_, sx_ + 0.08, 1.12, 1.4, wz - 0.05, wz + 1.3)
        B.box("play", o, "plaster", wx - 0.5, wx + 0.5, 1.12, 1.4, wz + 1.25, wz + 1.36)
        B.box("play", o, "stone", wx - 0.55, wx + 0.55, 1.05, 1.4, wz - 0.12, wz)
        for sgn in (-1, 1):
            B.box("play", o, "teal_tile", wx + sgn * 0.5 - (0.36 if sgn < 0 else 0), wx + sgn * 0.5 + (0.36 if sgn > 0 else 0), 1.28, 1.32, wz, wz + 1.25)
    # the drafter's window: a real casement, sill and reveal round the interior where the drafter works
    B.box("play", "drafting_tower", "ink", 60.6, 62.4, 1.36, 1.4, 5.8, 7.2)
    B.box("play", o, "plaster", 60.45, 60.62, 1.1, 1.4, 5.7, 7.3)
    B.box("play", o, "plaster", 62.38, 62.55, 1.1, 1.4, 5.7, 7.3)
    B.box("play", o, "plaster", 60.45, 62.55, 1.1, 1.4, 7.2, 7.36)
    B.box("play", o, "stone", 60.35, 62.65, 0.95, 1.4, 5.62, 5.8)
    B.box("play", o, "timber_dark", 60.6, 62.4, 1.42, 1.9, 5.8, 5.84)          # the interior floor he stands on
    B.box("play", "drafting_tower", "terracotta", x0 + 0.1, x1 + 0.1, 1.0, 4.8, 9.2, 9.45)
    B.cyl("play", "drafting_tower", "terracotta", ((x0 + x1) / 2, 2.9, 9.4), ((x0 + x1) / 2, 2.9, 11.4), 2.4, 0.0, seg=4)
    for s in W["solids"]:
        if s["kind"] == "ledge":   # timber balconies on brackets
            B.box("play", "tower_ledges", "timber", s["x0"], s["x1"], -0.2, 1.4, s["bottom"], s["top"])
            for bx in (s["x0"] + 0.2, s["x1"] - 0.3):       # carved corbels and raking braces into the wall
                B.box("play", "tower_ledges", "timber_dark", bx, bx + 0.12, 0.9, 1.45, s["bottom"] - 0.7, s["bottom"])
                B.box("play", "tower_ledges", "timber_dark", bx, bx + 0.12, -0.05, 1.3, s["bottom"] - 0.1, s["bottom"])
                B.box("play", "tower_ledges", "timber", bx, bx + 0.1, 0.1, 0.22, s["bottom"] - 0.75, s["bottom"] - 0.05, rot=0.0)
            B.box("play", "tower_ledges", "timber_dark", s["x0"], s["x1"], -0.22, -0.16, s["top"], s["top"] + 0.06)
            for rx in [s["x0"] + 0.05 + 0.25 * q for q in range(int((s["x1"] - s["x0"]) / 0.25))]:   # balcony balusters
                B.box("play", "tower_ledges", "timber", rx, rx + 0.04, -0.21, -0.17, s["top"] - 0.02, s["top"] + 0.0)
    # drafting table and Comma asleep on the plans
    tx, tz = 62.2, 4.4
    B.box("play", "drafting_table", "timber", tx - 0.55, tx + 0.55, 0.3, 1.0, tz + 0.72, tz + 0.78, rot=-0.12)
    for lx in (tx - 0.45, tx + 0.4):
        B.box("play", "drafting_table", "timber_dark", lx, lx + 0.05, 0.4, 0.9, tz, tz + 0.74)
    B.box("play", "drafting_table", "paper", tx - 0.45, tx + 0.45, 0.28, 0.32, tz + 0.79, tz + 0.82, rot=-0.12)
    B.sphere("play", "comma", "cat", (tx + 0.05, 0.62, tz + 0.93), 0.17, 1.35, 0.85, 0.62)
    B.sphere("play", "comma", "cat", (tx - 0.2, 0.55, tz + 0.98), 0.095)
    for ex in (-0.26, -0.15):
        B.cyl("play", "comma", "cat_dark", (tx + ex, 0.55, tz + 1.04), (tx + ex, 0.56, tz + 1.12), 0.03, 0.0, seg=5)
    # her tail is a prop (prop_comma_tail): it flicks when the sunbeam crosses the table


def pillar_stair():
    x0, x1 = 63.8, 68.0
    for px in (x0, x1 - 0.55):
        B.box("play", "pillar_stair", "stone", px, px + 0.55, 0.9, 1.6, 1.6, 5.0)
    B.arch("play", "pillar_stair", "stone_dark", (x0 + x1) / 2, 0.85, 1.6, 4.1, 1.55, 0.35, seg=12)
    B.box("play", "pillar_stair", "stone", x0 - 0.2, x1 + 0.2, 0.8, 1.65, 5.3, 6.0)
    for k in range(9):   # voussoirs and a keystone: the arch is built, not drawn
        a = math.pi * (k + 0.5) / 9; r = 1.75
        cxv = (x0 + x1) / 2 + math.cos(a) * r; czv = 4.1 + math.sin(a) * r
        B.box("play", "pillar_stair", "stone" if k != 4 else "stone_dark", cxv - 0.16, cxv + 0.16, 0.78, 1.6, czv - 0.24, czv + 0.24,
              rot=a - math.pi / 2, pivot=(cxv, 0.8, czv))
    B.box("play", "pillar_stair", "stone_dark", x0 - 0.3, x1 + 0.3, 0.7, 1.65, 5.24, 5.32)        # lintel mouldings
    B.box("play", "pillar_stair", "stone_dark", x0 - 0.3, x1 + 0.3, 0.7, 1.65, 5.98, 6.08)
    # the letters sit just proud of the lintel's face (0.70), in darker stone: in the bake they read as cut into it
    bpy.ops.object.text_add(location=((x0 + x1) / 2, 0.694, 5.62), rotation=(math.radians(90), 0, 0))
    t = bpy.context.object
    t.data.body = "TO THE WORLD, FOR THE WORLD"
    serif = ROOT / "unity/Ochrebound/Assets/Ochrebound/Fonts/CormorantGaramond-SemiBold.otf"
    if not serif.exists():
        cands = sorted((ROOT / "unity/Ochrebound/Assets/Ochrebound").rglob("Cormorant*.otf"))
        serif = cands[0] if cands else None
    if serif:
        t.data.font = bpy.data.fonts.load(str(serif))
    t.data.align_x = "CENTER"; t.data.align_y = "CENTER"; t.data.size = 0.24; t.data.space_character = 1.12
    t.data.extrude = 0.004
    t.data.materials.append(M("stone_dark"))
    for c in t.users_collection:
        c.objects.unlink(t)
    bpy.data.collections["play"].objects.link(t)
    t.name = "lintel_text"; t.pass_index = 999


def pillar_claude(x):
    """Claude Code Pillar: a modest reading-room rotunda, warm door ajar to the light."""
    o = "pillar_claude"
    B.box("play", o, "stone_dark", x - 2.8, x + 2.8, 0.4, 4.6, 3.2, 3.55)
    B.cyl("play", o, "plaster", (x, 2.6, 3.55), (x, 2.6, 7.4), 2.3, seg=28)
    for k in range(9):
        a = math.pi * (0.1 + 0.8 * k / 8)
        B.box("play", o, "stone", x - math.cos(a) * 2.32 - 0.09, x - math.cos(a) * 2.32 + 0.09, 2.6 - math.sin(a) * 2.32 - 0.05,
              2.6 - math.sin(a) * 2.32 + 0.05, 3.55, 7.4)
    B.sphere("play", o, "copper", (x, 2.6, 7.4), 2.45, 1, 1, 0.75, seg=24)
    B.cyl("play", o, "plaster", (x, 2.6, 9.1), (x, 2.6, 9.8), 0.45, seg=12)
    B.cyl("play", o, "copper", (x, 2.6, 9.8), (x, 2.6, 10.5), 0.55, 0.0, seg=12)
    B.box("play", o, "timber", x - 0.75, x + 0.75, 0.25, 0.32, 3.55, 5.6)
    B.box("play", o, "warm_glow", x - 0.62, x + 0.62, 0.3, 0.34, 3.55, 5.5)
    B.arch("play", o, "stone_dark", x, 0.2, 0.35, 5.6, 0.75, 0.16, seg=10)
    B.box("play", o, "paper", x - 0.9, x + 0.9, 0.18, 0.22, 6.2, 6.9)   # plaque (logo set in the engine)
    for k in range(3):
        B.box("play", o, "stone", x - 1.2 + k * 0.1, x + 1.2 - k * 0.1, 0.0 - k * 0.25, 0.4, 3.2 + k * 0.0, 3.55 - k * 0.1)
    for px in (x - 2.0, x + 2.0):
        B.cyl("play", o, "terracotta", (px, 0.0, 3.55), (px, 0.0, 4.0), 0.25, 0.3)
        B.sphere("play", o, "foliage", (px, 0.0, 4.25), 0.38, 1, 1, 0.8)


def pillar_codex(x):
    """Codex Pillar: a tall, narrow tiled spire, its lancet door shuttered in iron."""
    o = "pillar_codex"
    B.box("play", o, "stone_dark", x - 2.2, x + 2.2, 0.4, 4.4, 3.2, 3.55)
    tiers = [(1.7, 3.55, 6.6), (1.35, 6.6, 9.3), (1.0, 9.3, 11.6)]
    for i, (r, z0, z1) in enumerate(tiers):
        B.cyl("play", o, "stone", (x, 2.4, z0), (x, 2.4, z1), r, r * 0.92, seg=8)
        B.cyl("play", o, "teal_tile", (x, 2.4, z1 - 0.35), (x, 2.4, z1), r * 0.95, r * 0.9, seg=8)
    B.cyl("play", o, "teal_tile", (x, 2.4, 11.6), (x, 2.4, 14.2), 0.9, 0.0, seg=8)
    B.cyl("play", o, "brass", (x, 2.4, 14.2), (x, 2.4, 14.9), 0.04)
    # lancet doorway: a dark recess in a stone surround; its iron shutter leaves are a prop (prop_codex_shutter)
    B.prism("play", o, "stone_dark", K.arch_poly(x, 3.55, 1.4, 1.35, pointed=True), 0.6, 0.66)
    B.prism("play", o, "ink", K.arch_poly(x, 3.55, 1.1, 1.2, pointed=True), 0.57, 0.62)
    for z in (7.5, 10.0):
        B.box("play", o, "ink", x - 0.1, x + 0.1, 0.9, 1.0, z, z + 0.9)


def pillar_opencode(x):
    """OpenCode Pillar: an open frame. A square timber-framed tower on a stepped stone plinth, its bays filled
    with paper panels and lattice screens, an open belvedere under a pyramid roof. Its door is barred behind a
    sliding timber grille (a prop: prop_opencode_grille). Square where Claude's is round, low and open-framed
    where Codex's is a tall closed spire."""
    o = "pillar_opencode"
    for k, (hw, z0) in enumerate(((2.9, 3.2), (2.55, 3.45), (2.25, 3.7))):          # stepped plinth
        B.box("play", o, "stone_dark" if k == 0 else "stone", x - hw, x + hw, 0.35 + k * 0.12, 4.6, z0, z0 + 0.25)
    z0, z1, hw = 3.95, 8.4, 1.95
    B.box("play", o, "limewash", x - hw + 0.1, x + hw - 0.1, 1.05, 3.9, z0, z1)           # the core behind the frame
    for px in (x - hw, x - hw / 3, x + hw / 3, x + hw - 0.24):                         # posts
        B.box("play", o, "timber_dark", px, px + 0.24, 0.62, 0.9, z0, z1 + 0.15)
    for zr in (z0, z0 + 1.45, z0 + 2.95, z1):                                          # rails
        B.box("play", o, "timber_dark", x - hw - 0.08, x + hw + 0.08, 0.58, 0.9, zr - 0.08, zr + 0.08)
    for bay in range(3):                                                               # paper panels, lattice low
        bx0 = x - hw + 0.24 + bay * (2 * hw - 0.24) / 3
        bx1 = bx0 + (2 * hw - 0.24) / 3 - 0.24
        for zr0, zr1, kind in ((z0 + 0.08, z0 + 1.37, "lattice"), (z0 + 1.53, z0 + 2.87, "paper"), (z0 + 3.03, z1 - 0.08, "paper")):
            if bay == 1 and kind == "lattice":
                continue                                                               # the door bay
            if kind == "paper":
                B.box("play", o, "hanji", bx0, bx1, 0.74, 0.8, zr0, zr1)
            else:
                K.lattice(B, "play", o, bx0, bx1, zr0, zr1, 0.72, mat="timber")
    B.prism("play", o, "ink", [(x - 0.55, z0), (x + 0.55, z0), (x + 0.55, z0 + 2.0), (x - 0.55, z0 + 2.0)], 0.66, 0.72)   # doorway
    B.box("play", o, "timber_dark", x - hw - 0.25, x + hw + 0.25, 0.4, 4.1, z1 + 0.15, z1 + 0.35)                   # eaves
    bz0, bz1, bw = z1 + 0.35, z1 + 2.0, 1.15                                           # open belvedere
    for px in (x - bw, x + bw - 0.18):
        B.box("play", o, "timber_dark", px, px + 0.18, 1.6, 3.4, bz0, bz1)
    B.box("play", o, "timber_dark", x - bw - 0.05, x + bw + 0.05, 1.55, 3.45, bz1, bz1 + 0.14)
    for side in (-1, 1):                                                               # pyramid roof
        B.slab("play", o, "slate", (x, bz1 + 1.25), (x + side * (bw + 0.45), bz1 + 0.1), 1.3, 3.7, 0.12)
    B.cyl("play", o, "brass", (x, 2.5, bz1 + 1.25), (x, 2.5, bz1 + 1.75), 0.05, 0.02, seg=8)


def lamps_and_banners():
    for x, z in ((4.0, 0.0), (22.0, 0.0), (48.5, 1.6), (70.5, 3.2), (81.5, 3.2), (92.5, 3.2), (103.0, 3.2)):
        B.cyl("play", "lamp_posts", "iron", (x, -0.3, z), (x, -0.3, z + 2.4), 0.05, seg=8)
        B.box("play", "lamp_posts", "iron", x - 0.02, x + 0.45, -0.33, -0.27, z + 2.35, z + 2.4)
    for x, z in ((26.0, 1.6), (72.0, 3.2), (100.0, 3.2)):
        B.cyl("play", "banner_poles", "timber_dark", (x, 0.5, z), (x, 0.5, z + 4.2), 0.05, seg=8)


def spire(col, obj, x, y, base, h, r):
    """A white round tower with a crenellated ring and a tall pointed roof (the citadel's skyline)."""
    B.cyl(col, obj, "plaster", (x, y, base), (x, y, base + h), r, seg=16)
    for k in range(8):
        a = 2 * math.pi * k / 8
        B.box(col, obj, "plaster", x + math.cos(a) * r * 0.9 - 0.06, x + math.cos(a) * r * 0.9 + 0.06, y + math.sin(a) * r * 0.9 - 0.06,
              y + math.sin(a) * r * 0.9 + 0.06, base + h, base + h + 0.16)
    B.cyl(col, obj, "stone", (x, y, base + h - 0.05), (x, y, base + h + 0.06), r * 1.12, seg=16)
    B.cyl(col, obj, "plaster", (x, y, base + h + 0.1), (x, y, base + h + 0.1 + h * 0.55), r * 0.95, 0.0, seg=16)
    for k in range(3):
        zz = base + h * (0.35 + 0.22 * k)
        B.box(col, obj, "ink", x - 0.05, x + 0.05, y - r - 0.01, y - r + 0.02, zz, zz + 0.22)


def citadel(name, cx, g, crown, halves, crown_gap=0.0):
    """Owner's clip: a white citadel stepping up its rock in tiers. Each tier is a retaining wall cut by a deep
    arcade (the raking sun fills the arches with blue), a coping, a row of houses with domes, and spired towers at
    its ends. The tiers rise from below the cliff top (lost in the haze) to `crown`; the top tier leaves a gap for
    the crowning building."""
    Rc = random.Random(zlib.crc32(name.encode()))
    n = len(halves)
    z = g - 1.2
    step = (crown - z) / n
    for k, half in enumerate(halves):
        x0, x1 = cx - half, cx + half
        yb = -0.9 + k * 0.45
        top = z + step
        B.box("far", f"{name}_walls", "plaster", x0, x1, yb, yb + 3.0, z - (4.0 if k == 0 else 0.1), top - 0.18)
        na = max(2, int((x1 - x0) / 1.25))
        for a in range(na):                       # the arcade
            ax = x0 + 0.65 + a * (x1 - x0 - 1.3) / max(1, na - 1)
            o = K.arch_poly(ax, z + 0.12, 0.62, (top - z) * 0.5, pointed=False)
            B.prism("far", f"{name}_walls", "ink", o, yb - 0.02, yb + 0.35)
        B.box("far", f"{name}_walls", "stone", x0 - 0.12, x1 + 0.12, yb - 0.14, yb + 3.0, top - 0.18, top)
        for bx in (x0 + 0.05, x1 - 0.35):        # buttresses at the tier corners
            B.box("far", f"{name}_walls", "plaster", bx, bx + 0.3, yb - 0.3, yb + 0.5, z - (4.0 if k == 0 else 0.1), top - 0.3)
        hx = x0 + 0.35; i = 0
        while hx < x1 - 0.9:                      # houses on the tier
            w = Rc.uniform(0.9, 1.8); hh = Rc.uniform(0.9, 2.0)
            if crown_gap and k == n - 1 and abs(hx + w / 2 - cx) < crown_gap:
                hx += w; continue
            K.dar(B, "far", f"{name}_{k}_{i}", hx, yb + 0.35, w, hh, random.Random(7000 + 97 * k + i + len(name)), base=top,
                  depth=1.1, detail=1, door=False, dome=Rc.random() < 0.28)
            hx += w + Rc.uniform(0.04, 0.35); i += 1
        for tx in (x0 + 0.45, x1 - 0.45):
            spire("far", f"{name}_spires", tx, yb + 0.25, top, 1.6 + 0.5 * k + Rc.uniform(0, 0.6), 0.36 + 0.03 * k)
        z = top
    # the great arch through the lowest tier: the citadel's gate
    o = K.arch_poly(cx, g - 1.2, 2.0, step * 0.7, pointed=True)
    B.prism("far", f"{name}_walls", "ink", o, -0.95, -0.4)


def back_layers():
    """Far cliffs and the Copyhouse, the upper town, the lower town on its rock, and low foreground planting."""
    Rn = random.Random(21)
    # near (0.25): the lower town stepping along its rock shelf behind the play terraces
    K.cliff(B, "near", "near_rock", -7, 108, 2.0, -7.5, lambda x: -0.3 + 0.5 * K.vnoise(x * 0.2, 0, 5), seed=11,
            relief=0.7, strata=1.2, mats=("rock",))
    x = -6.5; i = 0
    while x < 106:
        # low enough that the upper town, the cliffs and the sky show above them in the 5.6 m gameplay frame
        w = Rn.uniform(2.6, 5.2); h = Rn.uniform(1.9, 3.3)
        base = -0.9 + Rn.uniform(-0.3, 0.5) + (1.2 if 46 < x < 66 else 0) + (2.4 if x > 68 else 0)
        K.dar(B, "near", f"near_dar_{i}", x, Rn.uniform(0.3, 1.2), w, h, random.Random(1000 + i), base=base, depth=2.4, detail=2,
              street=Rn.random() < 0.3)
        if Rn.random() < 0.35:
            tx = x + w + 0.4
            kind = Rn.random()
            if kind < 0.45:
                K.olive(B, "near", f"near_tree_{i}", tx, 0.2, base, random.Random(2000 + i), Rn.uniform(0.9, 1.2))
            elif kind < 0.85:
                K.cypress(B, "near", f"near_tree_{i}", tx, 0.2, base, random.Random(2000 + i))
            else:
                K.palm(B, "near", f"near_tree_{i}", tx, 0.2, base, random.Random(2000 + i))
            x += 1.2
        x += w + Rn.uniform(0.1, 1.1); i += 1
    # mid (0.55): the upper town climbing the cliff terraces, hanji glasshouses, the aqueduct, the asbad on the ridge
    K.cliff(B, "mid", "mid_cliff", -7, 108, 1.7, -7.5, lambda x: 2.6 + 1.6 * K.vnoise(x * 0.07, 1, 7) + (1.2 if x > 60 else 0), seed=23,
            relief=0.9, strata=1.4, mats=("rock",))
    x = -6.0; i = 0
    while x < 104:
        w = Rn.uniform(1.8, 3.4); h = Rn.uniform(1.8, 3.4)
        ground = 2.6 + 1.6 * K.vnoise(x * 0.07, 1, 7) + (1.2 if x > 60 else 0)
        if i % 7 == 3:
            K.glasshouse(B, "mid", f"glasshouse_{i}", x, 0.4, ground - 0.1, w + 1.0, random.Random(3000 + i))
            x += w + 1.0 + Rn.uniform(0.4, 1.0)
        else:
            K.dar(B, "mid", f"mid_dar_{i}", x, Rn.uniform(0.2, 1.4), w, h, random.Random(3000 + i), base=ground - 0.2, depth=1.6, detail=1,
                  door=Rn.random() < 0.5)
            x += w + Rn.uniform(-0.2, 0.7)
        i += 1
    for k in range(10):   # aqueduct carrying the glasshouses' water
        ax = 6 + k * 3.0
        B.box("mid", "aqueduct", "stone", ax, ax + 0.6, 3.9, 4.5, 1.0, 7.2)
        B.arch("mid", "aqueduct", "stone", ax + 1.8, 3.9, 4.5, 5.9, 1.2, 0.45, seg=10)
    B.box("mid", "aqueduct", "stone", 6, 36.6, 3.9, 4.5, 7.2, 7.75)
    for k, ax in enumerate((49.0, 51.3, 53.6, 56.0)):   # a row of asbad windmills on the ridge, facing the wind
        K.asbad(B, "mid", f"asbad_{k}", ax, 2.2, 4.0 + 1.6 * K.vnoise(ax * 0.07, 1, 7) + 0.4, random.Random(4000 + k))
    # far (0.80): ochre cliffs in strata, a few far terraces of houses, the Copyhouse on its own cliff
    cx = 0.62 * 38 - 6 + 4
    K.cliff(B, "far", "far_cliffs", -7, 112, 0.0, -7.5,
            lambda x: 6.0 + 3.2 * K.vnoise(x * 0.05, 2, 13), seed=31,
            relief=1.4, strata=1.5, mats=("rock",))
    g_cx = 6.0 + 3.2 * K.vnoise(cx * 0.05, 2, 13)
    citadel("cit_west", cx, g_cx, g_cx + 2.8, (17.0, 13.0, 9.0, 5.5), crown_gap=2.4)     # the Copyhouse keeps its height
    ex = 84.0
    g_ex = 6.0 + 3.2 * K.vnoise(ex * 0.05, 2, 13)
    citadel("cit_east", ex, g_ex, g_ex + 3.6, (9.0, 6.5, 4.2), crown_gap=0.0)
    # the town along the far rock: dense white houses with openings, domes and the odd spired tower (no blank boxes)
    fx = -6.0; i = 0
    while fx < 110:
        if abs(fx - cx) < 18.5 or abs(fx - ex) < 10:
            fx += 1.4; continue
        ground = 6.0 + 3.2 * K.vnoise(fx * 0.05, 2, 13)
        w = Rn.uniform(1.2, 2.4)
        K.dar(B, "far", f"far_dar_{i}", fx, -0.2 + Rn.uniform(0, 0.8), w, Rn.uniform(1.3, 2.8), random.Random(5000 + i),
              base=ground - 0.3, depth=1.2, detail=1, door=False, dome=Rn.random() < 0.2)
        if Rn.random() < 0.18:
            spire("far", f"far_spire_{i}", fx + w / 2, -0.1, ground - 0.3, Rn.uniform(3.2, 4.6), 0.34)
        fx += w + Rn.uniform(0.0, 0.5); i += 1
    K.copyhouse(B, "far", "copyhouse", cx, -0.4, g_cx + 2.8, Rn)
    # fore (-0.15): ferns and low shrubs below the walking line only (never over a jump or a landing)
    tops = sorted(((s["x0"], s["x1"], s["top"]) for s in W["solids"] if s["kind"] in ("terrace", "stair")), key=lambda t: t[0])
    def ground_at(x):
        for a, b_, t in tops:
            if a <= x < b_:
                return t
        return None
    for i, fx in enumerate((1.5, 7.0, 12.5, 19.5, 25.0, 48.5, 55.0, 61.5, 70.5, 80.5, 91.5, 102.5)):
        g = ground_at(fx)
        if g is None:
            continue
        Rf = random.Random(6000 + i)
        for k in range(Rf.randint(1, 3)):
            (K.fern if Rf.random() < 0.6 else K.shrub)(B, "fore", f"fore_{i}", fx + Rf.uniform(-0.6, 0.6), -1.0, g - 1.25, Rf, Rf.uniform(0.9, 1.2))
    # foreground framing (Ori/Rayman depth, owner's order): a broken stone balustrade with planting along the bottom of
    # the frame, and olive boughs hanging into its top; both pass faster than the street and are toned to silhouettes
    for i, fx in enumerate((4.2, 17.5, 27.5, 52.5, 73.0, 88.5)):
        g = ground_at(fx)
        if g is None:
            continue
        Rb = random.Random(6500 + i)
        z0 = g - 1.35
        B.box("fore", f"fore_balustrade_{i}", "stone", fx - 1.1, fx + 1.1, -1.4, -1.0, z0, z0 + 0.18)
        for k in range(6):
            bx = fx - 0.95 + k * 0.38
            B.cyl("fore", f"fore_balustrade_{i}", "stone", (bx, -1.2, z0 + 0.18), (bx, -1.2, z0 + 0.62), 0.07, 0.05, seg=8)
            B.sphere("fore", f"fore_balustrade_{i}", "stone", (bx, -1.2, z0 + 0.4), 0.09, 1.0, 1.0, 1.2, seg=8)
        B.box("fore", f"fore_balustrade_{i}", "stone", fx - 1.15, fx + 1.15 - Rb.uniform(0.0, 0.8), -1.42, -0.98, z0 + 0.62, z0 + 0.78)
        K.shrub(B, "fore", f"fore_balustrade_{i}", fx + 0.9, -1.5, z0, Rb, 1.1)
    for i, fx in enumerate((10.5, 36.0, 58.5, 82.0, 99.0)):
        g = ground_at(fx) if ground_at(fx) is not None else 3.2
        Rb = random.Random(6800 + i)
        top = g + 7.9
        pts = [Vector((fx - 1.6, -1.3, top + 0.4))]
        for k in range(4):
            pts.append(pts[-1] + Vector((Rb.uniform(0.5, 0.8), Rb.uniform(-0.1, 0.1), -Rb.uniform(0.15, 0.4))))
        for a_, b_ in zip(pts, pts[1:]):
            B.cyl("fore", f"fore_bough_{i}", "timber_dark", a_, b_, 0.07, 0.05, seg=7)
        for k in range(22):
            c = pts[Rb.randint(1, len(pts) - 1)] + Vector((Rb.uniform(-0.5, 0.5), Rb.uniform(-0.2, 0.2), Rb.uniform(-0.55, 0.1)))
            B.sphere("fore", f"fore_bough_{i}", Rb.choice(("olive_leaf", "foliage_dark")), c, Rb.uniform(0.12, 0.22), 1.6, 1.0, 0.7, seg=7)


def props():
    """Pieces the engine moves: rendered alone, each to its own sprite with a pivot."""
    br = W["bridge"]
    n = 8
    seg = (br["x1"] - br["x0"]) / n
    for i in range(n):   # deck segments (they flex under the player)
        x0 = br["x0"] + i * seg
        o = f"prop_deck_{i}"
        k = 0
        x = x0
        while x < x0 + seg - 0.05:
            pw = min(0.32, x0 + seg - x)
            B.box("props", o, "timber" if k % 3 else "timber_dark", x, x + pw - 0.03, -0.3, 1.9, br["deck"] - 0.14, br["deck"])
            x += 0.33; k += 1
        B.box("props", o, "timber_dark", x0, x0 + seg, -0.32, -0.22, br["deck"] - 0.3, br["deck"] - 0.14)
        for tx in (x0 + 0.6, x0 + 1.4):   # Hesper's chalk ticks
            B.box("props", o, "chalk", tx, tx + 0.05, -0.33, -0.32, br["deck"] - 0.12, br["deck"] - 0.03)
    B.box("props", "prop_lantern", "iron", -0.03, 0.03, -0.03, 0.03, -0.15, 0.0)
    B.box("props", "prop_lantern", "vellum", -0.13, 0.13, -0.13, 0.13, -0.5, -0.15)
    B.box("props", "prop_lantern", "iron", -0.15, 0.15, -0.15, 0.15, -0.53, -0.49)
    B.box("props", "prop_lantern", "iron", -0.15, 0.15, -0.15, 0.15, -0.16, -0.12)
    for c, name in (("vellum_red", "prop_banner_red"), ("teal_tile", "prop_banner_teal")):
        # hanging cloth with folds: vertical panels stepping in and out (the raking sun shades every other fold),
        # a swallowtail hem and a fringe, so it reads as fabric, not a painted rectangle
        n = 9
        for k in range(n):
            xa = 0.9 * k / n; xb = 0.9 * (k + 1) / n
            yd = 0.035 * math.sin(k * 1.9)
            hem = -2.2 + (0.22 * abs((k + 0.5) / n - 0.5) * 2 if True else 0)
            B.box("props", name, c, xa, xb + 0.004, -0.02 + yd, 0.02 + yd, hem, 0.0, rot=0.03 * math.sin(k * 2.7), pivot=((xa + xb) / 2, 0, 0))
        for k in range(14):
            fx = 0.03 + k * 0.064
            B.box("props", name, "brass", fx, fx + 0.025, -0.03, 0.03, -2.2 + 0.22 * abs((fx / 0.9) - 0.5) * 2 - 0.12, -2.2 + 0.22 * abs((fx / 0.9) - 0.5) * 2)
        B.box("props", name, "brass", -0.05, 0.95, -0.03, 0.03, -0.06, 0.0)
        B.box("props", name, "brass", 0.25, 0.65, -0.03, 0.03, -1.2, -1.0)
    # the water wheel (Sāqiya): rim, spokes, paddles; turns in the engine
    o = "prop_wheel"
    for k in range(20):
        a0 = 2 * math.pi * k / 20; a1 = 2 * math.pi * (k + 1) / 20
        B.box("props", o, "timber_dark", math.cos(a0) * 1.4 - 0.06, math.cos(a0) * 1.4 + 0.06, -0.2, 0.2,
              math.sin(a0) * 1.4 - 0.25, math.sin(a0) * 1.4 + 0.25, rot=a0, pivot=(math.cos(a0) * 1.4, 0, math.sin(a0) * 1.4))
    for k in range(8):
        a = 2 * math.pi * k / 8
        B.box("props", o, "timber", -0.05, 1.4, -0.06, 0.06, -0.05, 0.05, rot=a, pivot=(0, 0, 0))
    B.cyl("props", o, "iron", (0, -0.3, 0), (0, 0.3, 0), 0.14)
    K.props_life(B, W)
    import workers                      # the town at work, drawing by drawing, and the route's two ends (repair 22 Nov)
    workers.build(B)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import prologue_kit as PK                                   # the illustrated prologue's sets (repair 22 Nov)
    pro = [f"pro_{t}_{p}" for t in PK.SETS for p in ("bg", "mid", "near")]
    for c in ("fore", "play", "near", "mid", "far", "props", *pro):
        bpy.context.scene.collection.children.link(bpy.data.collections.new(c))
    for s in W["solids"]:
        if s["kind"] in ("terrace", "stair"):
            terrace(s)
    market(); presshouse(); bridge_frame(); kargah_row(); drafting_tower(); pillar_stair()
    for p in W["pillars"]:
        {"claude": pillar_claude, "openai": pillar_codex, "opencode": pillar_opencode}[p["brand"]](p["x"])
    lamps_and_banners(); back_layers(); props()
    PK.build(B, K, random.Random(303))
    B.finish()
    sc = bpy.context.scene
    sc["ochre_classes"] = json.dumps({n: i + 1 for i, n in enumerate(CLASSES)})
    sc["ochre_class_rgb"] = json.dumps({n: [int(PALETTE[n][0][i:i + 2], 16) / 255 for i in (1, 3, 5)] for n in CLASSES})
    OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT), compress=True)
    counts = {c.name: len(c.objects) for c in bpy.data.collections}
    print("saved", OUT, counts, flush=True)


main()
