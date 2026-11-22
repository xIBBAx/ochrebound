"""The illustrated prologue's sets ("Before the choice"), built with the world kit so they paint like the town.

Three tableaux, each split into clean depth planes (Wang and Adelson's layered representation: every plane painted
complete behind whatever covers it, so a camera move or a parallax slide exposes painted art, never a hole). Each set
stands far from the level (x 300 / 400 / 500) in its own collections: pro_<t>_<plane>. Canon (docs/STORY.md): Noor and
Idris are never shown; they are present through the plans, the print, the scarf and the coat.

  t1 "the print":    a drafting table at first light: a checked bridge plan, its ochre thumbprint, the oath on the lintel
                     beam above (lamp light will move over the print in the engine)
  t2 "the copyhouse": the Copyhouse behind its chains, one window open; on the sill below, two copies of the same plan,
                     line for line, one with the print and one without
  t3 "the two":      the Sahars' terrace at dawn; the characters themselves are their own rigs, rendered and painted
                     separately (tools/anim/*_prologue.py) and set onto the mid plane in the engine
"""
import math

from mathutils import Vector

SETS = {"t1": 300.0, "t2": 400.0, "t3": 500.0}


def plan_lines(B, col, obj, x0, z0, w, h, y, mat="ink"):
    """A bridge drawn on a sheet: deck, posts, trestles, an arc, dimension ticks (thin boxes on the paper's face)."""
    t = 0.006
    B.box(col, obj, mat, x0 + 0.08 * w, x0 + 0.92 * w, y - 0.002, y, z0 + 0.55 * h, z0 + 0.55 * h + t)              # deck
    for k in range(5):
        px = x0 + (0.12 + 0.19 * k) * w
        B.box(col, obj, mat, px, px + t, y - 0.002, y, z0 + 0.25 * h, z0 + 0.55 * h)                                # posts
    for k in range(4):
        a = x0 + (0.12 + 0.19 * k) * w; b = a + 0.19 * w
        for i in range(8):
            u0, u1 = i / 8, (i + 1) / 8
            z_a = z0 + 0.55 * h - 0.18 * h * math.sin(math.pi * u0); z_b = z0 + 0.55 * h - 0.18 * h * math.sin(math.pi * u1)
            xa, xb = a + (b - a) * u0, a + (b - a) * u1
            B.box(col, obj, mat, min(xa, xb), max(xa, xb), y - 0.002, y, min(z_a, z_b), max(z_a, z_b) + t * 0.7)     # arcs
    for k in range(9):                                                                                                # ticks
        px = x0 + (0.1 + 0.1 * k) * w
        B.box(col, obj, mat, px, px + t * 0.6, y - 0.002, y, z0 + 0.12 * h, z0 + 0.16 * h)
    B.box(col, obj, mat, x0 + 0.1 * w, x0 + 0.9 * w, y - 0.002, y, z0 + 0.14 * h, z0 + 0.14 * h + t * 0.6)


def thumbprint(B, col, obj, cx, cz, y, s=0.06, mat="ochre"):
    """An ochre thumbprint: a filled oval with darker whorl rings."""
    B.sphere(col, obj, mat, (cx, y - 0.004, cz), s, 0.82, 0.08, 1.0, seg=20)
    for k in range(4):
        r = s * (0.25 + 0.2 * k)
        for i in range(16):
            a0, a1 = 2 * math.pi * i / 16, 2 * math.pi * (i + 1) / 16
            p0 = (cx + math.cos(a0) * r * 0.8, cz + math.sin(a0) * r); p1 = (cx + math.cos(a1) * r * 0.8, cz + math.sin(a1) * r)
            B.box(col, obj, "terracotta", min(p0[0], p1[0]), max(p0[0], p1[0]) + 0.002, y - 0.009, y - 0.006, min(p0[1], p1[1]), max(p0[1], p1[1]) + 0.002)


def t1(B, K):
    X = SETS["t1"]
    # background: the workshop's back wall, shelves of the Unfinished Atlas, a small window with first light, the lintel
    B.box("pro_t1_bg", "wall", "plaster", X - 4.0, X + 4.0, 3.0, 3.2, -0.5, 4.2)
    for z in (1.6, 2.4):
        B.box("pro_t1_bg", "shelf", "timber_dark", X - 3.4, X - 0.8, 2.6, 3.0, z, z + 0.05)
        for k in range(14):
            bx = X - 3.35 + k * 0.18
            B.box("pro_t1_bg", "books", ["timber", "vellum_red", "teal_tile", "linen_ochre", "indigo_shutter"][k % 5], bx, bx + 0.15, 2.65, 2.95, z + 0.05, z + 0.05 + 0.3 + 0.08 * ((k * 7) % 3))
    B.box("pro_t1_bg", "window", "timber_dark", X + 1.2, X + 2.6, 2.95, 3.0, 1.4, 3.0)
    B.box("pro_t1_bg", "window", "warm_glow", X + 1.3, X + 2.5, 2.93, 2.96, 1.5, 2.9)
    B.box("pro_t1_bg", "lintel", "timber", X - 3.8, X + 3.8, 2.85, 3.0, 3.35, 3.6)
    # middle: the drafting table, the checked plan with its print, ink pot, compasses, a second sheet
    B.box("pro_t1_mid", "table", "timber", X - 2.2, X + 2.2, -0.2, 1.4, 0.95, 1.02)
    for lx in (X - 2.0, X + 1.9):
        B.box("pro_t1_mid", "table", "timber_dark", lx, lx + 0.1, 0.0, 1.2, -0.5, 0.95)
    B.box("pro_t1_mid", "plan", "paper", X - 1.4, X + 1.2, -0.1, 1.1, 1.02, 1.025)                    # the sheet, flat
    # seen from the camera's height the sheet is foreshortened; draw it standing up a little on a board instead
    B.box("pro_t1_mid", "board", "timber_dark", X - 1.5, X + 1.3, 0.55, 0.6, 1.0, 2.55, rot=0.0)
    B.box("pro_t1_mid", "plan_up", "paper", X - 1.42, X + 1.22, 0.52, 0.55, 1.06, 2.48)
    plan_lines(B, "pro_t1_mid", "plan_ink", X - 1.42, 1.06, 2.64, 1.42, 0.52)
    thumbprint(B, "pro_t1_mid", "print", X + 0.78, 1.36, 0.52, s=0.13)
    B.cyl("pro_t1_mid", "inkpot", "ink", (X - 1.7, 0.4, 1.02), (X - 1.7, 0.4, 1.16), 0.07, 0.06, seg=14)
    B.cyl("pro_t1_mid", "compass", "brass", (X + 1.55, 0.2, 1.03), (X + 1.75, 0.2, 1.3), 0.008, seg=6)
    B.cyl("pro_t1_mid", "compass", "brass", (X + 1.95, 0.2, 1.03), (X + 1.75, 0.2, 1.3), 0.008, seg=6)
    # near: the lamp's brass shade and a stack of books, out at the left edge (they cross the lens on the push)
    B.cyl("pro_t1_near", "lamp", "brass", (X - 2.9, -1.2, 1.2), (X - 2.9, -1.2, 2.6), 0.03, seg=8)
    B.cyl("pro_t1_near", "lamp", "brass", (X - 2.9, -1.2, 2.55), (X - 2.6, -1.2, 2.35), 0.22, 0.05, seg=16)
    B.sphere("pro_t1_near", "lamp", "warm_glow", (X - 2.7, -1.2, 2.32), 0.07, seg=12)
    for k in range(4):
        B.box("pro_t1_near", "books_near", ["vellum_red", "timber", "teal_tile", "linen_ochre"][k], X + 2.3 - k * 0.03, X + 3.3 + k * 0.04, -1.3, -0.8, 0.95 + k * 0.12, 1.06 + k * 0.12)


def t2(B, K, R):
    X = SETS["t2"]
    # background: dawn sky is the engine's paper wash; the far town and cliffs
    K.cliff(B, "pro_t2_bg", "far_cliff", X - 16, X + 16, 16.0, -3.0, lambda x: 2.6 + 0.9 * K.vnoise(x * 0.2, 0, 3), seed=5)
    for i in range(9):
        K.dar(B, "pro_t2_bg", f"far_house_{i}", X - 13.0 + i * 3.2, 15.0, 1.5, 1.2 + 0.3 * (i % 3), R, base=2.4, depth=1.0, detail=1)
    # middle: the Copyhouse on its rock, chained gate, one open shutter
    K.copyhouse(B, "pro_t2_mid", "copyhouse", X + 0.6, 11.0, 3.2, R)
    # near: the sill with the two copies: the same bridge, line for line; the left one carries a print
    B.box("pro_t2_near", "sill", "stone", X - 3.6, X + 3.6, -1.6, -0.6, -0.6, 0.55)
    for k, (sx, printed) in enumerate(((X - 2.4, True), (X - 0.2, False))):
        B.box("pro_t2_near", f"copy_{k}", "paper" if printed else "smooth", sx, sx + 1.8, -1.62, -1.6, 0.6, 1.85, rot=0.0)
        plan_lines(B, "pro_t2_near", f"copy_ink_{k}", sx, 0.6, 1.8, 1.25, -1.62)
        if printed:
            thumbprint(B, "pro_t2_near", "copy_print", sx + 1.4, 0.86, -1.62, s=0.11)
    B.box("pro_t2_near", "weight", "iron", X + 1.75, X + 2.0, -1.7, -1.5, 0.55, 0.68)


def t3(B, K, R):
    X = SETS["t3"]
    # background: dawn over the Margin's roofs; the Copyhouse small and pale on the far cliff
    K.cliff(B, "pro_t3_bg", "far_cliff", X - 24, X + 24, 30.0, -6.0, lambda x: 3.5 + 1.6 * K.vnoise(x * 0.12, 0, 7), seed=9)
    for i in range(14):
        K.dar(B, "pro_t3_bg", f"roof_{i}", X - 13.0 + i * 2.0, 9.0 + 2.5 * (i % 3), 1.7, 1.2 + 0.35 * (i % 4), R, base=-2.6, depth=1.4, detail=1)
    K.copyhouse(B, "pro_t3_bg", "copyhouse_far", X + 7.5, 30.0, 5.2, R)
    # middle: the terrace's parapet where they stand (the characters are set onto this plane in the engine)
    B.box("pro_t3_mid", "terrace", "stone", X - 5.0, X + 5.0, -0.5, 1.5, -0.6, 0.0)
    B.box("pro_t3_mid", "parapet", "ochre_plaster", X - 5.0, X + 5.0, 1.0, 1.3, 0.0, 0.85)
    B.box("pro_t3_mid", "parapet", "stone_dark", X - 5.05, X + 5.05, 0.95, 1.35, 0.85, 0.95)
    for px in (X - 3.2, X + 3.6):
        B.box("pro_t3_mid", "pots", "terracotta", px, px + 0.45, 1.0, 1.4, 0.95, 1.35)
        K.shrub(B, "pro_t3_mid", f"pot_plant_{px:.0f}", px + 0.22, 1.2, 1.35, R, 0.6)
    # near: a lantern string and vine leaves at the top of the frame (they move against the plane behind)
    for k in range(5):
        lx = X - 4.0 + k * 2.0
        B.cyl("pro_t3_near", "string", "rope", (lx, -1.4, 3.4), (lx + 2.0, -1.4, 3.4), 0.01, seg=5)
        B.sphere("pro_t3_near", "lanterns", "vellum" if k % 2 else "vellum_red", (lx + 1.0, -1.4, 3.1), 0.12, 1, 1, 1.35, seg=12)
    for k in range(10):
        K.fern(B, "pro_t3_near", f"vine_{k}", X - 4.8 + k * 0.4, -1.5, 3.55, R, 0.35)


def build(B, K, R):
    t1(B, K)
    t2(B, K, R)
    t3(B, K, R)
