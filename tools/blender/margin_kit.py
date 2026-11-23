"""Architecture, terrain and planting kit for the Sunlit Margin (used by build_world.py).

The first blockout repeated one European half-timbered gable house and Dutch windmills across every layer
(owner review, 21 Nov: generic, wrong register). This kit builds the town the canon describes: a terraced
paper-making town on ochre cliffs whose craft traditions are Arabic, Persian and Mediterranean:
  * dar(): flat-roofed rubble-and-plaster houses with parapets (plain, rounded or stepped merlons),
    protruding roof beams, pointed or horseshoe-arched doors, small deep windows, timber lattice oriels
    (mashrabiya), wind-catchers (Persian badgir), small domes, setback upper storeys, vellum awnings and
    paper hung to dry on rooftop lines. Every house is drawn from its own seed: no two are alike.
  * cliff(): an organic stratified rock curtain (value-noise relief, ledges, colour bands).
  * olive(), cypress(), palm(), fern(), shrub(): the town's planting.
  * asbad(): Persian vertical-axis windmills (as at Nashtifan, Iran): wind walls with reed/vellum rotors.
  * glasshouse(): a barrel-vaulted hanji (mulberry-paper) conservatory.
  * copyhouse(): the sealed, unlit copying house: austere, symmetrical, chained, one dark upper window.
Axes as build_world.py: X = world x, Z = up, Y = depth away from the camera (front faces at low y).
"""
import math
import random

from mathutils import Vector

WALLS = [("limewash", 5), ("plaster", 4), ("ochre_plaster", 3), ("stone", 2), ("rose_plaster", 1)]


def pick(R, weighted):
    tot = sum(w for _, w in weighted)
    r = R.uniform(0, tot)
    for v, w in weighted:
        r -= w
        if r <= 0:
            return v
    return weighted[-1][0]


# ------------------------------------------------------------------------------------------ noise
def _hash(ix, iz, seed):
    h = (ix * 374761393 + iz * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = (h ^ (h >> 13)) * 1274126177 & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def vnoise(x, z, seed, octaves=4):
    tot, amp, norm, f = 0.0, 1.0, 0.0, 1.0
    for o in range(octaves):
        xx, zz = x * f, z * f
        ix, iz = math.floor(xx), math.floor(zz)
        fx, fz = xx - ix, zz - iz
        ux, uz = fx * fx * (3 - 2 * fx), fz * fz * (3 - 2 * fz)
        a, b = _hash(ix, iz, seed + o), _hash(ix + 1, iz, seed + o)
        c, d = _hash(ix, iz + 1, seed + o), _hash(ix + 1, iz + 1, seed + o)
        tot += amp * ((a * (1 - ux) + b * ux) * (1 - uz) + (c * (1 - ux) + d * ux) * uz)
        norm += amp; amp *= 0.5; f *= 2.0
    return tot / norm


# ------------------------------------------------------------------------------------------ shapes
def arch_poly(cx, z0, w, spring, pointed=True, n=7):
    """Outline (convex, x/z) of an arched opening: straight jambs up to `spring`, then a pointed
    (two-centred) or round head. Bottom at z0."""
    r = w / 2
    pts = [(cx - r, z0), (cx + r, z0), (cx + r, z0 + spring)]
    head = []
    if pointed:
        # two-centred arch: centres at +-0.25w, radius 0.75w, meeting above the springing line
        for k in range(1, n + 1):
            a = math.pi * k / (2 * n)
            ox = cx - 0.25 * w
            px = ox + 0.75 * w * math.cos(a)
            pz = z0 + spring + 0.75 * w * math.sin(a) * 0.62
            if px < cx:
                break
            head.append((px, pz))
        apex = (cx, z0 + spring + 0.75 * w * 0.62 * math.sin(math.acos(0.25 / 0.75)))
        head.append(apex)
        right = head
        left = [(2 * cx - x, z) for (x, z) in reversed(right[:-1])]
        pts += right + left
    else:
        for k in range(1, n):
            a = math.pi * k / n
            pts.append((cx + r * math.cos(a), z0 + spring + r * math.sin(a)))
    pts.append((cx - r, z0 + spring))
    return pts


def lattice(B, col, obj, x0, x1, z0, z1, y, mat="timber_dark", step=0.11, bar=0.022):
    """Timber grille (mashrabiya) over an opening, a hair in front of y."""
    x = x0
    while x <= x1 + 1e-6:
        B.box(col, obj, mat, x - bar / 2, x + bar / 2, y - 0.03, y, z0, z1)
        x += step
    z = z0
    while z <= z1 + 1e-6:
        B.box(col, obj, mat, x0, x1, y - 0.03, y, z - bar / 2, z + bar / 2)
        z += step


# ------------------------------------------------------------------------------------------ houses
def dar(B, col, obj, x, y, w, h, R, base=0.0, depth=2.2, wall=None, door=True, windows=None, detail=2,
        street=False, dome=None, windcatcher=None):
    """One Margin house. detail: 2 = play/near (full), 1 = mid (massing + openings), 0 = far (massing only)."""
    wall = wall or pick(R, WALLS)
    top = base + h
    B.box(col, obj, wall, x, x + w, y, y + depth, base, top)
    if detail >= 1:
        B.box(col, obj, "stone_dark", x - 0.02, x + w + 0.02, y - 0.03, y + depth, base, base + min(0.42, h * 0.12))  # plinth
    # parapet: plain, rounded or stepped merlons
    ptype = R.choice(("plain", "plain", "round", "stepped"))
    pz = 0.32 if detail else 0.2
    if ptype == "stepped" and detail >= 1:
        n = max(3, int(w / 0.5))
        for k in range(n):
            mx = x + k * w / n
            B.box(col, obj, wall, mx + 0.03, mx + w / n - 0.03, y, y + 0.25, top, top + pz * 0.6)
            B.box(col, obj, wall, mx + 0.09, mx + w / n - 0.09, y, y + 0.25, top + pz * 0.6, top + pz * 1.15)
    else:
        B.box(col, obj, wall, x - 0.04, x + w + 0.04, y - 0.02, y + depth + 0.02, top, top + pz)
        if ptype == "round" and detail >= 1:
            B.cyl(col, obj, wall, (x - 0.04, y + 0.1, top + pz), (x + w + 0.04, y + 0.1, top + pz), 0.09, seg=8)
    if detail >= 1:   # protruding roof beams (the timber under a flat earth roof)
        k = 0
        bx = x + 0.25
        while bx < x + w - 0.2:
            B.box(col, obj, "timber_dark", bx, bx + 0.11, y - 0.22, y + 0.1, top - 0.24, top - 0.12)
            bx += R.choice((0.42, 0.48, 0.55)); k += 1
    # setback upper storey
    if h > 2.6 and w > 2.4 and R.random() < (0.55 if detail else 0.4):
        uw = w * R.uniform(0.45, 0.7)
        ux = x + (w - uw) * R.choice((0.0, 0.5, 1.0))
        uh = R.uniform(1.4, 2.2)
        B.box(col, obj, wall, ux, ux + uw, y + 0.5, y + depth, top + pz, top + pz + uh)
        B.box(col, obj, wall, ux - 0.03, ux + uw + 0.03, y + 0.48, y + depth, top + pz + uh, top + pz + uh + 0.22)
        if detail >= 1:
            o = arch_poly(ux + uw / 2, top + pz + 0.35, 0.5, 0.55, pointed=R.random() < 0.6)
            B.prism(col, obj, "ink", o, y + 0.47, y + 0.53)
    if detail == 0:
        for k in range(R.randint(1, 3)):
            wx = x + R.uniform(0.25, w - 0.45)
            wz = base + R.uniform(0.6, max(0.7, h - 0.7))
            B.box(col, obj, "ink", wx, wx + 0.22, y - 0.01, y + 0.01, wz, wz + 0.32)
        return
    # windows: small, deep, some arched, some latticed
    nwin = windows if windows is not None else max(0, int(w / 1.3) - (1 if door else 0))
    floors = 2 if h > 3.2 else 1
    for fl in range(floors):
        zz = base + (1.0 if floors == 1 else (0.9 if fl == 0 else h * 0.6))
        for i in range(nwin if fl == 0 or not door else nwin + 1):
            wx = x + (i + 1) * w / ((nwin if fl == 0 or not door else nwin + 1) + 1)
            if door and fl == 0 and abs(wx - (x + w / 2)) < 0.7:
                continue
            ww, wh = R.choice(((0.38, 0.55), (0.32, 0.5), (0.44, 0.6)))
            arched = R.random() < 0.45
            o = arch_poly(wx, zz, ww, wh * (0.65 if arched else 1.0), pointed=R.random() < 0.6) if arched else \
                [(wx - ww / 2, zz), (wx + ww / 2, zz), (wx + ww / 2, zz + wh), (wx - ww / 2, zz + wh)]
            B.prism(col, obj, "ink", o, y - 0.01, y + 0.02)
            B.box(col, obj, "stone", wx - ww / 2 - 0.05, wx + ww / 2 + 0.05, y - 0.07, y + 0.02, zz - 0.06, zz)   # sill
            if R.random() < 0.35:
                lattice(B, col, obj, wx - ww / 2 + 0.03, wx + ww / 2 - 0.03, zz + 0.03, zz + wh * 0.9 - 0.03, y - 0.01)
            elif R.random() < 0.4:   # one shutter open
                B.box(col, obj, R.choice(("timber", "indigo_shutter", "timber")), wx - ww / 2 - 0.2, wx - ww / 2, y - 0.08, y - 0.03, zz, zz + wh)
    # mashrabiya oriel on corbels
    if detail >= 2 and h > 3.0 and R.random() < 0.35:
        ox = x + R.uniform(0.3, max(0.31, w - 1.5))
        oz = base + h * 0.55
        B.box(col, obj, "timber_dark", ox, ox + 1.1, y - 0.42, y, oz, oz + 1.0)
        lattice(B, col, obj, ox + 0.06, ox + 1.04, oz + 0.08, oz + 0.92, y - 0.42, mat="timber")
        B.box(col, obj, "timber_dark", ox - 0.05, ox + 1.15, y - 0.5, y, oz + 1.0, oz + 1.1)
        for cx_ in (ox + 0.12, ox + 0.9):
            B.slab(col, obj, "timber_dark", (cx_, oz - 0.32), (cx_, oz), y - 0.38, y, 0.08)
    # door: arched recess, timber leaf, stone surround
    if door:
        dw = R.choice((0.8, 0.9, 1.0))
        dx = x + w / 2 + R.uniform(-0.2, 0.2) * (w - 1.2)
        horseshoe = R.random() < 0.3
        o = arch_poly(dx, base, dw, 1.45, pointed=not horseshoe)
        B.prism(col, obj, "stone_dark", [(px + (0.12 if px > dx else -0.12), pz + (0.1 if pz > base + 1.4 else 0)) for px, pz in o], y - 0.05, y + 0.0)
        B.prism(col, obj, R.choice(("timber", "timber", "indigo_shutter")), o, y - 0.07, y - 0.04)
        B.box(col, obj, "brass", dx + dw * 0.28, dx + dw * 0.32, y - 0.09, y - 0.07, base + 0.9, base + 1.0)
        B.box(col, obj, "stone", dx - dw / 2 - 0.15, dx + dw / 2 + 0.15, y - 0.25, y + 0.0, base, base + 0.12)   # step
    # wind-catcher (badgir)
    if windcatcher if windcatcher is not None else (h > 3.0 and R.random() < 0.25):
        tx = x + R.uniform(0.3, w - 0.9)
        th = R.uniform(1.6, 2.4)
        B.box(col, obj, wall, tx, tx + 0.7, y + 0.6, y + 1.3, top, top + th)
        for k in range(3):
            sx = tx + 0.08 + k * 0.2
            B.box(col, obj, "ink", sx, sx + 0.1, y + 0.58, y + 0.6, top + th - 0.9, top + th - 0.2)
        B.box(col, obj, wall, tx - 0.05, tx + 0.75, y + 0.55, y + 1.35, top + th, top + th + 0.12)
    # small dome
    if dome if dome is not None else (R.random() < 0.12 and w > 2.5):
        cx_ = x + w * R.uniform(0.3, 0.7)
        B.cyl(col, obj, wall, (cx_, y + depth / 2, top + pz), (cx_, y + depth / 2, top + pz + 0.35), 0.75, seg=16)
        B.sphere(col, obj, "limewash", (cx_, y + depth / 2, top + pz + 0.35), 0.75, 1, 1, 0.85, seg=16)
    # rooftop paper drying line (a paper town)
    if R.random() < 0.3 and w > 2.2:
        zr = top + pz + 0.9
        B.cyl(col, obj, "timber_dark", (x + 0.15, y + 0.3, top), (x + 0.15, y + 0.3, zr + 0.05), 0.03, seg=5)
        B.cyl(col, obj, "timber_dark", (x + w - 0.15, y + 0.3, top), (x + w - 0.15, y + 0.3, zr + 0.05), 0.03, seg=5)
        B.cyl(col, obj, "rope", (x + 0.15, y + 0.3, zr), (x + w - 0.15, y + 0.3, zr), 0.008, seg=4)
        sx = x + 0.3
        while sx < x + w - 0.6:
            B.box(col, obj, R.choice(("paper", "paper", "vellum")), sx, sx + 0.34, y + 0.29, y + 0.31, zr - 0.46, zr, rot=R.uniform(-0.04, 0.04))
            sx += R.uniform(0.42, 0.55)
    # street awning
    if street and R.random() < 0.6:
        ax0, ax1 = x + 0.2, x + w - 0.2
        B.box(col, obj, R.choice(("vellum", "vellum", "linen_ochre")), ax0, ax1, y - 1.2, y, base + 2.15, base + 2.2, rot=0.14)
        for px in (ax0 + 0.05, ax1 - 0.1):
            B.box(col, obj, "timber", px, px + 0.07, y - 1.15, y - 1.08, base, base + 2.05)
    # a pot or two on the parapet
    if R.random() < 0.4:
        for k in range(R.randint(1, 2)):
            px = x + R.uniform(0.3, w - 0.3)
            B.cyl(col, obj, "terracotta", (px, y + 0.12, top + pz), (px, y + 0.12, top + pz + 0.22), 0.11, 0.14, seg=8)
            B.sphere(col, obj, R.choice(("foliage", "olive_leaf")), (px, y + 0.12, top + pz + 0.36), 0.18, 1.1, 1, 0.9, seg=8)


# ------------------------------------------------------------------------------------------ terrain
def cliff(B, col, obj, x0, x1, y0, z0, top_fn, seed, nx=None, nz=None, relief=0.9, strata=1.3,
          mats=("ochre_light", "ochre", "ochre_light", "stone")):
    """Rock curtain from z0 up to top_fn(x): faces bulge toward the camera by value noise, step back in
    ledges every `strata` metres, and take colour bands with a noisy boundary."""
    nx = nx or max(8, int((x1 - x0) / 0.45))
    nz = nz or 64
    bm, _ = B.bm(col, obj, mats[0])
    idx = {}
    for m in mats:
        B.bm(col, obj, m)
    _, mi_list = B.bms[(col, obj)]
    grid = []
    for i in range(nx + 1):
        x = x0 + (x1 - x0) * i / nx
        zt = top_fn(x)
        row = []
        for j in range(nz + 1):
            z = z0 + (zt - z0) * j / nz
            zw = z + 0.9 * vnoise(x * 0.09, z * 0.12, seed + 5)          # strata warp: beds thicken, thin and dip
            u = zw / (strata * (0.75 + 0.5 * vnoise(x * 0.05, 3, seed + 7)))
            ledge = (u - math.floor(u)) ** 1.6                             # each bed leans back toward its top
            n = 0.65 * vnoise(x * 0.22, z * 0.3, seed) + 0.35 * vnoise(x * 0.9, z * 1.1, seed + 1)
            yy = y0 + relief * (0.82 * n + 0.18 * ledge) + (0.25 if j == nz else 0.0)
            row.append(bm.verts.new((x, yy, z)))
        grid.append(row)
    for i in range(nx):
        for j in range(nz):
            f = bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
            f.smooth = True
            zc = (grid[i][j].co.z + grid[i][j + 1].co.z) / 2
            band = int((zc + 0.9 * vnoise(grid[i][j].co.x * 0.09, zc * 0.12, seed + 5) - z0) / strata
                       + vnoise(grid[i][j].co.x * 0.3, zc * 0.3, seed + 3) * 0.8)
            f.material_index = mi_list.index(mats[band % len(mats)])


# ------------------------------------------------------------------------------------------ planting
def olive(B, col, obj, x, y, base, R, s=1.0):
    pts = [Vector((x, y, base))]
    for k in range(3):
        p = pts[-1] + Vector((R.uniform(-0.25, 0.25) * s, R.uniform(-0.1, 0.1), R.uniform(0.45, 0.65) * s))
        pts.append(p)
    for a, b in zip(pts, pts[1:]):
        B.cyl(col, obj, "timber_dark", a, b, 0.11 * s, 0.08 * s, seg=7)
    top = pts[-1]
    for k in range(R.randint(9, 14)):
        c = top + Vector((R.uniform(-1.0, 1.0) * s, R.uniform(-0.35, 0.35), R.uniform(-0.25, 0.6) * s))
        B.sphere(col, obj, R.choice(("olive_leaf", "olive_leaf", "foliage_dark")), c, R.uniform(0.32, 0.5) * s, 1.3, 1.0, 0.7, seg=8)


def cypress(B, col, obj, x, y, base, R, h=None):
    """A Mediterranean cypress: a dense flame of small leaf clumps inside a tapered profile (widest a third of the way
    up, a soft point), darker in its core, so it reads as foliage, not a stack of beads."""
    h = h or R.uniform(3.2, 5.0)
    B.cyl(col, obj, "timber_dark", (x, y, base), (x, y, base + 0.45), 0.08, seg=6)
    w = 0.42 * h / 4.2
    core = int(10 + h * 3)
    for k in range(core):                                   # the dark core first
        t = R.uniform(0.05, 0.92)
        prof = w * (1.0 - abs(t - 0.32) / 0.68) ** 0.8 * (1.0 if t > 0.32 else 0.75 + 0.78 * t)
        B.sphere(col, obj, "foliage_dark", (x + R.uniform(-0.3, 0.3) * prof, y + 0.05, base + 0.35 + t * (h - 0.4)),
                 R.uniform(0.16, 0.24) * h / 4.2, 1.0, 1.0, 1.25, seg=7)
    for k in range(int(core * 1.8)):                        # the sunlit clumps on the surface
        t = R.uniform(0.0, 1.0) ** 0.9
        prof = w * max(0.12, (1.0 - abs(t - 0.32) / 0.68)) ** 0.8 * (1.0 if t > 0.32 else 0.75 + 0.78 * t)
        side = R.uniform(-1.0, 1.0)
        B.sphere(col, obj, "cypress" if R.random() < 0.7 else "foliage_dark",
                 (x + side * prof, y - 0.05 + R.uniform(-0.05, 0.05), base + 0.35 + t * (h - 0.35)),
                 R.uniform(0.09, 0.16) * h / 4.2 * (1.2 - 0.6 * t), 1.1, 1.0, 1.3, seg=6)


def palm(B, col, obj, x, y, base, R, h=None):
    h = h or R.uniform(3.5, 5.0)
    lean = R.uniform(-0.6, 0.6)
    pts = [Vector((x + lean * (k / 6) ** 1.5, y, base + h * k / 6)) for k in range(7)]
    for a, b in zip(pts, pts[1:]):
        B.cyl(col, obj, "timber", a, b, 0.13, 0.11, seg=7)
    top = pts[-1]
    for k in range(11):
        a = 2 * math.pi * k / 11 + R.uniform(-0.15, 0.15)
        L = R.uniform(1.3, 1.8)
        mid = top + Vector((math.cos(a) * L * 0.55, math.sin(a) * 0.4, 0.3))
        end = top + Vector((math.cos(a) * L, math.sin(a) * 0.6, -0.55))
        for p, q in ((top, mid), (mid, end)):
            B.cyl(col, obj, "palm_leaf", p, q, 0.12, 0.05, seg=4)


def fern(B, col, obj, x, y, base, R, s=1.0):
    for k in range(R.randint(6, 9)):
        a = math.pi * (0.12 + 0.76 * k / 8) + R.uniform(-0.08, 0.08)
        L = R.uniform(0.5, 0.85) * s
        p0 = Vector((x, y + R.uniform(-0.1, 0.1), base))
        p1 = p0 + Vector((math.cos(a) * L * 0.5, 0, math.sin(a) * L * 0.75))
        p2 = p0 + Vector((math.cos(a) * L, 0, math.sin(a) * L * 0.55))
        for p, q in ((p0, p1), (p1, p2)):
            B.cyl(col, obj, R.choice(("foliage", "foliage_dark")), p, q, 0.06 * s, 0.025 * s, seg=4)


def shrub(B, col, obj, x, y, base, R, s=1.0):
    """A low shrub grounded on its bed: many small clumps, flat-bottomed, darker underneath."""
    for k in range(R.randint(14, 22)):
        u = R.uniform(-1, 1); v = R.random()
        mat = "foliage_dark" if v < 0.3 else R.choice(("foliage", "foliage", "olive_leaf"))
        B.sphere(col, obj, mat, (x + u * 0.5 * s, y + R.uniform(-0.15, 0.15), base + (0.08 + 0.42 * v * (1 - 0.5 * abs(u))) * s),
                 R.uniform(0.12, 0.2) * s, 1.25, 1.0, 0.85, seg=7)


# ------------------------------------------------------------------------------------------ landmarks
def asbad(B, col, obj, x, y, base, R):
    """Persian vertical-axis windmill: a mud-brick wind wall with a reed/vellum rotor in its open bay."""
    w, h = 1.9, R.uniform(4.6, 5.6)
    B.box(col, obj, "ochre_plaster", x, x + 0.35, y + 0.2, y + 1.6, base, base + h)          # side walls
    B.box(col, obj, "ochre_plaster", x + w - 0.35, x + w, y + 0.2, y + 1.6, base, base + h)
    B.box(col, obj, "ochre_plaster", x, x + w, y + 0.2, y + 1.6, base, base + 1.2)             # mill room
    B.box(col, obj, "timber_dark", x - 0.05, x + w + 0.05, y + 0.15, y + 1.65, base + h, base + h + 0.18)
    cx = x + w / 2
    B.cyl(col, obj, "timber_dark", (cx, y + 0.9, base + 1.2), (cx, y + 0.9, base + h), 0.06, seg=6)
    for k in range(6):
        a = 2 * math.pi * k / 6 + R.uniform(0, 0.5)
        px, py = cx + math.cos(a) * 0.55, y + 0.9 + math.sin(a) * 0.55
        B.box(col, obj, "vellum" if k % 2 else "rope", px - 0.18, px + 0.18, py - 0.02, py + 0.02, base + 1.35, base + h - 0.15)


def glasshouse(B, col, obj, x, y, base, w, R):
    """Hanji glasshouse: low walls, timber ribs, a barrel vault of mulberry-paper panes."""
    B.box(col, obj, "stone", x, x + w, y, y + 2.2, base, base + 0.7)
    r = 1.1
    n = max(4, int(w / 0.6))
    for k in range(n + 1):
        rx = x + w * k / n
        for s_ in range(8):
            a0, a1 = math.pi * s_ / 8, math.pi * (s_ + 1) / 8
            B.cyl(col, obj, "timber_dark", (rx, y + 1.1 - r * math.cos(a0), base + 0.7 + r * math.sin(a0)),
                  (rx, y + 1.1 - r * math.cos(a1), base + 0.7 + r * math.sin(a1)), 0.025, seg=4)
    for s_ in range(8):
        a0, a1 = math.pi * s_ / 8, math.pi * (s_ + 1) / 8
        z0_, z1_ = base + 0.7 + r * math.sin(a0), base + 0.7 + r * math.sin(a1)
        y0_, y1_ = y + 1.1 - r * math.cos(a0), y + 1.1 - r * math.cos(a1)
        bm, mi = B.bm(col, obj, "hanji" if s_ % 3 else "glass")
        vs = [bm.verts.new((xx, yy, zz)) for (xx, yy, zz) in ((x, y0_, z0_), (x + w, y0_, z0_), (x + w, y1_, z1_), (x, y1_, z1_))]
        bm.faces.new(vs).material_index = mi
    for k in range(R.randint(3, 5)):   # plants inside the panes
        shrub(B, col, obj, x + R.uniform(0.4, w - 0.4), y + 1.4, base + 0.7, R, 0.7)


def copyhouse(B, col, obj, cx, y, base, R):
    """Dar an-Naskh: built to copy everything, now sealed. Austere, symmetrical, pale and cold. A tall
    copying hall under a steep lead roof, buttressed like a scriptorium, two brass flues for the machine,
    blind pointed arcades (every bay identical: it was a machine for sameness), one dark open shutter high
    up where the smooth pages come from, and a chained gate. Nothing grows on it; no lamp is lit."""
    W_, H_ = 5.6, 5.2
    B.box(col, obj, "copyhouse_shade", cx - W_ / 2 - 0.3, cx + W_ / 2 + 0.3, y - 0.1, y + 4.2, base - 0.4, base + 0.35)  # plinth
    B.box(col, obj, "copyhouse", cx - W_ / 2, cx + W_ / 2, y, y + 4.0, base + 0.35, base + H_)
    for k in range(5):            # buttresses, stepped
        bx = cx - W_ / 2 + k * W_ / 4
        B.box(col, obj, "copyhouse_shade", bx - 0.18, bx + 0.18, y - 0.45, y + 0.1, base + 0.35, base + H_ - 0.9)
        B.box(col, obj, "copyhouse_shade", bx - 0.14, bx + 0.14, y - 0.25, y + 0.1, base + H_ - 0.9, base + H_ - 0.2)
    for k in range(4):            # blind pointed arcades between the buttresses, all alike
        ax = cx - W_ / 2 + (k + 0.5) * W_ / 4
        for zrow in (base + 1.1, base + 3.0):
            o = arch_poly(ax, zrow, 0.62, 0.95, pointed=True)
            B.prism(col, obj, "copyhouse_shade", o, y - 0.04, y + 0.0)
    hw = 1.9                      # the copying hall: tall, narrow, under a steep roof
    B.box(col, obj, "copyhouse", cx - hw, cx + hw, y + 0.5, y + 3.5, base + H_, base + H_ + 2.6)
    for k in range(3):
        ax = cx - hw + (k + 0.5) * 2 * hw / 3
        if k == 1:
            continue
        B.prism(col, obj, "copyhouse_shade", arch_poly(ax, base + H_ + 0.8, 0.55, 0.9, pointed=True), y + 0.46, y + 0.5)
    for side in (-1, 1):
        B.slab(col, obj, "slate", (cx, base + H_ + 4.4), (cx + side * (hw + 0.35), base + H_ + 2.4), y + 0.3, y + 3.7, 0.14)
    B.prism(col, obj, "copyhouse", [(cx - hw, base + H_ + 2.6), (cx + hw, base + H_ + 2.6), (cx, base + H_ + 4.3)], y + 0.55, y + 3.45)
    for fx in (cx - 1.2, cx + 1.3):   # brass flues of the copying machine, cold now
        B.cyl(col, obj, "copper", (fx, y + 2.6, base + H_ + 2.6), (fx, y + 2.6, base + H_ + 5.2), 0.2, 0.17, seg=10)
        B.cyl(col, obj, "slate", (fx, y + 2.6, base + H_ + 5.2), (fx, y + 2.6, base + H_ + 5.4), 0.26, 0.26, seg=10)
    # the one open shutter, dark inside: where the smooth pages leave from
    B.prism(col, obj, "ink", arch_poly(cx, base + H_ + 0.8, 0.6, 0.9, pointed=True), y + 0.44, y + 0.47)
    B.box(col, obj, "slate", cx + 0.31, cx + 0.56, y + 0.3, y + 0.36, base + H_ + 0.8, base + H_ + 1.85, rot=-0.55, pivot=(cx + 0.31, 0, base + H_ + 1.3))
    # sealed gate, chained across
    B.prism(col, obj, "iron", arch_poly(cx, base + 0.35, 1.3, 1.5, pointed=True), y - 0.06, y + 0.0)
    for k in range(16):
        a = k / 15
        px = cx - 1.0 + 2.0 * a
        pz = base + 1.5 - 0.3 * math.sin(math.pi * a)
        B.sphere(col, obj, "iron", (px, y - 0.12, pz), 0.06, 1.4, 0.6, 1.0, seg=6)


def figure(B, col, obj, x, y, z, R, kneel=False, lean=0.0, mat="shadow_figure"):
    """A townsperson staged in shade (inside a window, under a bridge): a clothed silhouette (long tunic or
    robe, head wrap), never a stick figure and never in full light next to the protagonists. z = feet (knees
    when kneeling)."""
    if kneel:
        B.prism(col, obj, mat, [(x - 0.34, z), (x + 0.22, z), (x + 0.16, z + 0.42), (x - 0.12, z + 0.5)], y - 0.12, y + 0.12)   # folded robe
        hip = Vector((x - 0.02, y, z + 0.45))
    else:
        B.prism(col, obj, mat, [(x - 0.26, z), (x + 0.26, z), (x + 0.17, z + 0.9), (x - 0.17, z + 0.9)], y - 0.12, y + 0.12)    # long tunic
        hip = Vector((x, y, z + 0.82))
    sh = hip + Vector((math.sin(lean) * 0.52, 0, math.cos(lean) * 0.52))
    B.cyl(col, obj, mat, hip, sh, 0.2, 0.17, seg=12)                                                   # torso
    head = sh + Vector((math.sin(lean) * 0.2, 0, 0.19))
    B.sphere(col, obj, mat, head, 0.12, 1, 1, 1.1, seg=14)
    B.sphere(col, obj, "shadow_cloth", head + Vector((-0.03, 0, 0.03)), 0.135, 1.05, 1.05, 1.0, seg=14)  # head wrap
    B.cyl(col, obj, "shadow_cloth", head + Vector((-0.08, 0, -0.02)), head + Vector((-0.2, 0, -0.32)), 0.06, 0.03, seg=8)   # its tail
    return sh


def props_life(B, W):
    """Moving pieces of the town's life, rendered alone (pivot = world origin of each prop)."""
    # Orrin's press: the screw-press lever he pulls (pivot at its hub), and Orrin behind it
    B.cyl("props", "prop_press_lever", "timber_dark", (0, 0, 0), (0.95, 0, 0.0), 0.04, 0.035, seg=8)
    B.sphere("props", "prop_press_lever", "brass", (0.95, 0, 0), 0.06, seg=10)
    B.cyl("props", "prop_press_lever", "iron", (0, -0.08, 0), (0, 0.08, 0), 0.1, seg=12)
    figure(B, "props", "prop_orrin", 0.0, 0.0, 0.0, random.Random(1), lean=0.18)
    # Hesper kneeling on the trestle beam, and her arm + mallet (pivot at the shoulder)
    figure(B, "props", "prop_hesper", 0.0, 0.0, 0.0, random.Random(2), kneel=True, lean=0.35)
    B.cyl("props", "prop_hesper_arm", "shadow_figure", (0, 0, 0), (0.42, 0, -0.12), 0.075, 0.06, seg=10)
    B.cyl("props", "prop_hesper_arm", "timber", (0.42, 0, -0.12), (0.52, 0, 0.12), 0.02, seg=6)
    B.box("props", "prop_hesper_arm", "timber_dark", 0.46, 0.6, -0.05, 0.05, 0.1, 0.2)
    # Comma's tail (pivot at its root): flicks when the sunbeam crosses the table
    pts = [Vector((0, 0, 0)), Vector((0.12, 0, 0.02)), Vector((0.24, 0, 0.07)), Vector((0.32, 0, 0.15))]
    for a, b in zip(pts, pts[1:]):
        B.cyl("props", "prop_comma_tail", "cat_dark", a, b, 0.035, 0.03, seg=8)
    # Codex: two iron lancet leaves with slats, shut tight (they shudder when someone comes near)
    o = "prop_codex_shutter"
    outline = arch_poly(0, 0, 1.08, 1.18, pointed=True)
    apex_i = max(range(len(outline)), key=lambda k: outline[k][1])
    right = [(0.0, 0.0)] + outline[1:apex_i + 1]            # bottom centre, bottom right, up the jamb, the head, apex
    for side in (1, -1):
        leaf = right if side == 1 else [(-px, pz) for px, pz in reversed(right)]
        B.prism("props", o, "iron", leaf, -0.03, 0.03)
    for k in range(7):
        B.box("props", o, "slate", -0.5, 0.5, -0.05, -0.03, 0.18 + k * 0.24, 0.22 + k * 0.24)
    B.box("props", o, "brass", -0.04, 0.04, -0.06, -0.03, 0.95, 1.1)
    # OpenCode: a sliding timber grille across the door, barred with a beam and a brass lock plate
    o = "prop_opencode_grille"
    lattice(B, "props", o, -0.52, 0.52, 0.04, 1.96, 0.0, mat="timber", step=0.17, bar=0.035)
    B.box("props", o, "timber_dark", -0.56, 0.56, -0.06, 0.0, 0.0, 0.08)
    B.box("props", o, "timber_dark", -0.56, 0.56, -0.06, 0.0, 1.94, 2.02)
    B.box("props", o, "timber_dark", -0.7, 0.7, -0.12, -0.06, 0.9, 1.06, rot=0.12)
    B.box("props", o, "brass", -0.1, 0.1, -0.14, -0.11, 0.86, 1.1)
    stage1_props(B)


def stage1_props(B):
    """Stage 1 art for the four world slots (docs/WORLD_DESIGN.md: Stage 0 to Stage 4), rendered alone like every prop,
    pivot = world origin. Shown only by the dev hook in Milestone 1; the lantern line also gives the opening its
    foreground (a blurred copy crosses the lens as the view comes down)."""
    import math
    # market.lamps -> lantern_line: a rope strung across the market, six vellum lanterns (two red) on short drops
    o = "prop_lantern_line"
    span, sag, n = 4.4, 0.42, 26
    cosh = math.cosh
    zc = lambda x: -sag * (1.0 - (cosh(x / 1.9) - 1.0) / (cosh(span / 2 / 1.9) - 1.0))   # catenary: 0 at the ends, -sag mid-span
    pts = [Vector((-span / 2 + span * k / n, 0, zc(-span / 2 + span * k / n))) for k in range(n + 1)]
    for a, b in zip(pts, pts[1:]):
        B.cyl("props", o, "rope", a, b, 0.012, seg=6)
    for k, lx in enumerate((-1.75, -1.05, -0.35, 0.35, 1.05, 1.75)):
        z = zc(lx)
        B.cyl("props", o, "rope", (lx, 0, z), (lx, 0, z - 0.12), 0.006, seg=5)
        mat = "vellum_red" if k in (1, 4) else "vellum"
        B.sphere("props", o, mat, (lx, 0, z - 0.27), 0.11, sz=1.35, seg=12)
        B.cyl("props", o, "iron", (lx, 0, z - 0.12), (lx, 0, z - 0.14), 0.05, seg=8)
        B.cyl("props", o, "iron", (lx, 0, z - 0.41), (lx, 0, z - 0.43), 0.045, seg=8)
    # market.board -> checked_board: the notice board after the town learns to check: pages with a thumbprint each
    o = "prop_checked_board"
    B.box("props", o, "timber_dark", -0.66, 0.66, -0.05, 0.05, 0.0, 0.08)
    for x in (-0.6, 0.6):
        B.box("props", o, "timber_dark", x - 0.05, x + 0.05, -0.05, 0.05, -0.9, 1.0)
    B.box("props", o, "timber", -0.6, 0.6, -0.03, 0.03, 0.08, 0.95)
    for k, (px, pz, w, h) in enumerate(((-0.45, 0.62, 0.32, 0.26), (-0.05, 0.6, 0.3, 0.3), (0.32, 0.64, 0.26, 0.24),
                                         (-0.36, 0.2, 0.3, 0.3), (0.06, 0.22, 0.28, 0.26), (0.38, 0.18, 0.24, 0.3))):
        B.box("props", o, "paper", px - w / 2, px + w / 2, -0.05, -0.035, pz - h / 2, pz + h / 2, rot=(k % 3 - 1) * 0.05)
        B.sphere("props", o, "ochre", (px + w / 2 - 0.06, -0.056, pz - h / 2 + 0.06), 0.022, sy=0.25, seg=8)   # the thumbprint
        B.box("props", o, "chalk", px - w / 2 + 0.04, px - w / 2 + 0.1, -0.058, -0.052, pz + h / 2 - 0.08, pz + h / 2 - 0.06, rot=0.6)
    # bridge.rails -> braced_rails: a 4 m handrail section with posts and cross braces (four along the bridge)
    o = "prop_braced_rails"
    for x in (0.0, 1.0, 2.0, 3.0, 4.0):
        B.box("props", o, "timber_dark", x - 0.04, x + 0.04, -0.04, 0.04, 0.0, 1.05)
    B.box("props", o, "timber", -0.05, 4.05, -0.05, 0.05, 1.0, 1.09)
    B.box("props", o, "timber", -0.02, 4.02, -0.03, 0.03, 0.5, 0.56)
    for x in (0.0, 1.0, 2.0, 3.0):
        B.cyl("props", o, "timber", (x + 0.05, 0.0, 0.08), (x + 0.95, 0.0, 0.95), 0.022, seg=6)
        B.cyl("props", o, "rope", (x + 0.05, -0.01, 0.95), (x + 0.95, -0.01, 0.08), 0.01, seg=5)
    # bridge.lift -> rope_lift: a timber gantry with a pulley, a rope and a basket platform
    o = "prop_rope_lift"
    for x in (-0.55, 0.55):
        B.box("props", o, "timber_dark", x - 0.06, x + 0.06, -0.06, 0.06, 0.0, 2.6)
    B.box("props", o, "timber_dark", -0.68, 0.68, -0.07, 0.07, 2.5, 2.64)
    B.cyl("props", o, "iron", (0.0, -0.12, 2.38), (0.0, 0.12, 2.38), 0.16, seg=16)
    B.cyl("props", o, "brass", (0.0, -0.14, 2.38), (0.0, 0.14, 2.38), 0.04, seg=8)
    for x in (-0.16, 0.16):
        B.cyl("props", o, "rope", (x, 0, 2.38), (x * 1.6, 0, 0.62), 0.012, seg=5)
    B.box("props", o, "timber", -0.42, 0.42, -0.3, 0.3, 0.42, 0.5)
    B.box("props", o, "rope", -0.42, 0.42, -0.31, -0.29, 0.5, 0.66)
    B.box("props", o, "rope", -0.42, 0.42, 0.29, 0.31, 0.5, 0.66)

