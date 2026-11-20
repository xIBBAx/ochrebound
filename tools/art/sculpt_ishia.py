"""Sculpt Ishia's maquette from art/spec/characters/ishia.json.

Writes art/build/ishia/parts/<part>.npz (verts, faces, material) and art/build/ishia/rig.json (bones and
attachment anchors). tools/blender/build_character.py turns those into the editable, rigged
art/source/characters/ishia/ishia.blend.

    ~/.venvs/ochrebound/bin/python tools/art/sculpt_ishia.py [--only part,part] [--voxel-scale 1.0]
"""
from __future__ import annotations

import argparse
import json
import math
import sys
import time
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sdf as S  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
SPEC = json.loads((ROOT / "art/spec/characters/ishia.json").read_text())
OUT = ROOT / "art/build/ishia"
J = {k: np.array(v, float) for k, v in SPEC["joints"].items()}
for k in list(J):
    if k.endswith("_L"):
        J[k[:-2] + "_R"] = J[k] * np.array([-1, 1, 1])


def side(name, s):
    return J[f"{name}_{'L' if s > 0 else 'R'}"]


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def frame_from(u, hint):
    """Orthonormal basis (u, v, w) with u along the bone and w as close as possible to hint."""
    u = unit(u)
    w = np.asarray(hint, float) - u * (np.dot(hint, u))
    w = unit(w)
    v = np.cross(w, u)
    return u, v, w


def _align_z(axis):
    """Rotation matrix whose local z is `axis` (for tori)."""
    z = unit(axis)
    x = unit(np.cross([0.0, 1.0, 0.0], z)) if abs(z[1]) < 0.95 else unit(np.cross([1.0, 0, 0], z))
    y = np.cross(z, x)
    return np.stack([x, y, z], axis=1)


def to_world(R, origin):
    """Wrap an SDF written in a local (u, v, w) frame so it can be sampled in world space."""
    M = np.stack(R)  # rows u, v, w

    def wrap(fn):
        def g(P):
            q = P - origin.reshape(3, *([1] * (P.ndim - 1)))
            return fn(np.tensordot(M, q, axes=1))
        return g
    return wrap


# ---------------------------------------------------------------------------------------------- head
# The head group (skull, face, hair, goggles, ribbon) is designed in its own coordinates and scaled up
# about the chin, so Ishia reads as a young teen at sprite size without remodelling the body.
HEAD_SCALE = 1.12
HEAD_PIVOT = np.array([0.0, 0.010, 1.215])


def hs(p):
    """Head-design coordinates -> world coordinates."""
    return HEAD_PIVOT + (np.asarray(p, float) - HEAD_PIVOT) * HEAD_SCALE


def headspace(fn):
    def g(P):
        piv = HEAD_PIVOT.reshape(3, *([1] * (P.ndim - 1)))
        return fn(piv + (P - piv) / HEAD_SCALE) * HEAD_SCALE
    return g


def _head_raw(P):
    cranium = S.ellipsoid(P, (0, 0.016, 1.352), (0.098, 0.103, 0.110))
    face = S.ellipsoid(P, (0, -0.014, 1.298), (0.078, 0.076, 0.070))
    chin = S.ellipsoid(P, (0, -0.048, 1.243), (0.030, 0.026, 0.025))
    cheeks = S.union(S.ellipsoid(P, (0.046, -0.046, 1.287), (0.035, 0.032, 0.029)),
                     S.ellipsoid(P, (-0.046, -0.046, 1.287), (0.035, 0.032, 0.029)))
    nose = S.ellipsoid(P, (0, -0.091, 1.313), (0.0082, 0.0095, 0.0112), R=S.rot(-0.5, 0, 0))
    ears = S.union(S.ellipsoid(P, (0.096, 0.012, 1.318), (0.011, 0.021, 0.028)),
                   S.ellipsoid(P, (-0.096, 0.012, 1.318), (0.011, 0.021, 0.028)))
    neck = S.capsule(P, (0, 0.016, 1.100), (0, 0.012, 1.270), 0.040, 0.037)
    d = S.smin(cranium, face, 0.045)
    d = S.smin(d, chin, 0.034)
    d = S.smin(d, cheeks, 0.028)
    d = S.smin(d, nose, 0.010)
    d = S.smin(d, ears, 0.010)
    d = S.smin(d, neck, 0.030)
    return d


head_fn = headspace(_head_raw)


# ---------------------------------------------------------------------------------------------- hair

def _lock(start, flow, curl_axis, length, r0, r1, curl=1.0, n=6):
    """A curly lock: leaves the scalp along flow, then rolls around curl_axis toward its tip."""
    pts = [np.asarray(start, float)]
    d = unit(flow)
    ax = unit(curl_axis)
    seg = length / n
    for i in range(n):
        t = (i + 1) / n
        ang = curl * 1.9 * t ** 2.0
        c, s = math.cos(ang), math.sin(ang)
        dd = d * c + np.cross(ax, d) * s + ax * np.dot(ax, d) * (1 - c)
        pts.append(pts[-1] + dd * seg)
    return pts, r0, r1


HAIR_C = np.array([0.0, 0.030, 1.370])
HAIR_R = (0.120, 0.126, 0.112)


def _shell(theta, phi, grow=0.0):
    """Point on the hair mass; theta = azimuth from the front (-y) toward +x, phi = elevation."""
    x = math.sin(theta) * math.cos(phi) * (HAIR_R[0] + grow)
    y = -math.cos(theta) * math.cos(phi) * (HAIR_R[1] + grow)
    z = math.sin(phi) * (HAIR_R[2] + grow)
    return HAIR_C + np.array([x, y, z])


def _outward_curl(p, flow):
    out = unit(p - HAIR_C)
    return unit(np.cross(flow, out))


def hair_locks():
    """Big illustrated clumps with pointed, C-curled tips: reads as curly hair, not as beads."""
    rng = np.random.default_rng(14)
    locks = []
    down = np.array([0.0, 0.0, -1.0])
    for i in range(6):  # over the top, swept back
        th = math.radians(-70 + i * 28 + rng.uniform(-5, 5))
        p = _shell(th, math.radians(60 + rng.uniform(-4, 4)), -0.008)
        out = unit(p - HAIR_C)
        flow = unit(out * 0.2 + np.array([0, 0.8, 0]) + down * 0.3)
        locks.append(_lock(p, flow, _outward_curl(p, flow), 0.095 + rng.uniform(0, 0.015), 0.034, 0.005,
                           curl=0.55 + rng.uniform(0, 0.2)))
    for i in range(10):  # upper ring, falling and turning out
        th = math.radians(55 + i * 27.5 + rng.uniform(-5, 5))
        p = _shell(th, math.radians(32 + rng.uniform(-5, 5)), -0.008)
        out = unit(p - HAIR_C)
        flow = unit(out * 0.40 + down * 0.9)
        locks.append(_lock(p, flow, _outward_curl(p, flow), 0.092 + rng.uniform(0, 0.02), 0.032, 0.005,
                           curl=1.0 + rng.uniform(0, 0.3)))
    for i in range(10):  # lower ring: the curling bottom edge at the jaw and nape
        th = math.radians(64 + i * 25.5 + rng.uniform(-4, 4))
        p = _shell(th, math.radians(2 + rng.uniform(-5, 5)), -0.010)
        out = unit(p - HAIR_C)
        flow = unit(out * 0.25 + down)
        locks.append(_lock(p, flow, _outward_curl(p, flow), 0.080 + rng.uniform(0, 0.02), 0.028, 0.004,
                           curl=1.45 + rng.uniform(0, 0.3)))
    for th_d, ln in [(-46, 0.066), (-27, 0.072), (-8, 0.068), (11, 0.074), (30, 0.070), (48, 0.062)]:
        th = math.radians(th_d)  # bangs
        p = _shell(th, math.radians(50), -0.008)
        flow = unit(np.array([math.sin(th) * 0.55, -0.62, -0.78]))
        side_dir = np.array([1.0 if th_d >= 0 else -1.0, 0, 0])
        locks.append(_lock(p, flow, unit(np.cross(flow, side_dir)), ln, 0.025, 0.004, curl=0.95))
    for th_d, ph_d, fl in [(-150, 66, (0.25, 0.55, 0.8)), (120, 58, (0.7, 0.5, 0.5))]:
        p = _shell(math.radians(th_d), math.radians(ph_d), -0.006)  # two flyaways
        flow = unit(fl)
        locks.append(_lock(p, flow, _outward_curl(p, flow), 0.045, 0.010, 0.003, curl=1.8, n=8))
    return locks


TUFT_BASE = np.array([0.0, 0.158, 1.420])
TUFT_DIR = unit((0.0, 1.0, -0.35))


def tuft_locks():
    locks = []
    for k, (dx, dz) in enumerate([(0, 0), (0.013, -0.005), (-0.013, -0.005), (0.006, 0.009), (-0.006, 0.009)]):
        p = TUFT_BASE + np.array([dx, 0.004, dz])
        flow = unit(TUFT_DIR + np.array([dx * 10, 0, dz * 6]))
        axis = unit(np.cross(flow, np.array([0, 0, 1.0])))
        locks.append(_lock(p, flow, axis, 0.072 + 0.010 * (k % 2), 0.021, 0.005, curl=1.1 + 0.12 * k))
    return locks


def _hair_raw_factory():
    locks = hair_locks() + tuft_locks()
    boxes = []
    for pts, r0, r1 in locks:
        a = np.array(pts)
        boxes.append((a.min(0) - r0 - 0.02, a.max(0) + r0 + 0.02))

    def fn(P):
        base = S.ellipsoid(P, HAIR_C, HAIR_R)
        drape = S.ellipsoid(P, (0, 0.045, 1.305), (0.116, 0.110, 0.072))
        d = S.smin(base, drape, 0.03)
        d = S.cut(d, S.ellipsoid(P, (0, -0.112, 1.300), (0.086, 0.086, 0.100)), 0.012)
        d = S.cut(d, S.halfspace(P, (0, 0, 1), 1.238), 0.015)
        for (pts, r0, r1), (lo, hi) in zip(locks, boxes):
            d = S.bounded_smin(d, P, lambda Q, pts=pts, r0=r0, r1=r1: S.tube(Q, pts, r0, r1, k=0.004),
                               lo, hi, 0.010)
        return d
    return fn


def hair_fn_factory():
    return headspace(_hair_raw_factory())


def _ribbon_raw(P):
    c = TUFT_BASE + np.array([0, 0.008, 0.0])
    Rz = _align_z(TUFT_DIR)
    wrap = S.torus(P, c, 0.017, 0.0058, R=Rz)
    loop_l = S.torus(P, c + np.array([0.022, 0.004, 0.010]), 0.013, 0.0042, R=S.rot(0.2, 1.2, 0.4))
    loop_r = S.torus(P, c + np.array([-0.022, 0.004, 0.010]), 0.013, 0.0042, R=S.rot(0.2, -1.2, -0.4))
    knot = S.ellipsoid(P, c + np.array([0, -0.002, 0.012]), (0.008, 0.007, 0.008))
    tail_a = S.tube(P, [c + [0.004, 0.0, 0.006], c + [0.014, 0.014, -0.024], c + [0.010, 0.022, -0.052]],
                    0.0045, 0.0028)
    tail_b = S.tube(P, [c + [-0.004, 0.0, 0.006], c + [-0.016, 0.010, -0.022], c + [-0.024, 0.016, -0.046]],
                    0.0045, 0.0028)
    return S.union(wrap, loop_l, loop_r, knot, tail_a, tail_b, k=0.003)


ribbon_fn = headspace(_ribbon_raw)


def goggles_parts():
    n = unit((0, -0.55, 0.83))
    R = S.rot(-math.acos(0.83), 0, 0)
    centres = [np.array([0.039, -0.108, 1.430]), np.array([-0.039, -0.108, 1.430])]

    def rims(P):
        d = S.union(*[S.torus(P, cc, 0.0255, 0.0072, R=R) for cc in centres])
        bridge = S.capsule(P, centres[0] + [-0.020, 0, 0.004], centres[1] + [0.020, 0, 0.004], 0.0050)
        return S.smin(d, bridge, 0.004)

    def lenses(P):
        return S.union(*[S.ellipsoid(P, cc + n * 0.0015, (0.0230, 0.0230, 0.0042), R=R) for cc in centres])

    def strap(P):
        return S.torus(P, (0, 0.030, 1.405), 0.1300, 0.0062, R=S.rot(-0.30, 0, 0))
    return headspace(rims), headspace(lenses), headspace(strap)


# ---------------------------------------------------------------------------------------------- torso

def torso_solid(P):
    upper = S.ellipsoid(P, (0, 0.016, 1.080), (0.132, 0.074, 0.065))
    chest = S.ellipsoid(P, (0, 0.012, 1.012), (0.117, 0.081, 0.112))
    waist = S.ellipsoid(P, (0, 0.012, 0.880), (0.104, 0.074, 0.088))
    hips = S.ellipsoid(P, (0, 0.016, 0.782), (0.126, 0.088, 0.088))
    d = S.smin(upper, chest, 0.04)
    d = S.smin(d, waist, 0.05)
    d = S.smin(d, hips, 0.05)
    for s in (1, -1):
        sh = side("shoulder", s)
        el = side("elbow", s)
        cap = S.ellipsoid(P, sh + np.array([-0.012 * s, 0, 0.004]), (0.056, 0.056, 0.050))
        d = S.smin(d, cap, 0.035)
        sleeve_end = sh + (el - sh) * 0.40
        sleeve = S.capsule(P, sh, sleeve_end, 0.057, 0.053)
        hem = S.halfspace(P, unit(el - sh), float(np.dot(unit(el - sh), sleeve_end)))
        d = S.smin(d, S.inter(sleeve, hem, 0.004), 0.03)
    return d


def skirt_outer(P):
    z = P[2]
    t = np.clip((0.86 - z) / (0.86 - 0.582), 0, 1) ** 0.8
    a = 0.115 + 0.065 * t
    b = 0.084 + 0.050 * t
    yc = 0.014 + 0.004 * t
    x, y = P[0], P[1] - yc
    k = np.sqrt((x / a) ** 2 + (y / b) ** 2)
    d = (k - 1.0) * np.minimum(a, b)
    return S.inter(d, S.slab(P, 2, 0.582, 0.86), 0.003)


def tunic_fn(P):
    upper = S.inter(torso_solid(P), S.halfspace(P, (0, 0, -1), -0.80), 0.0)
    skirt = S.shell(skirt_outer(P), 0.0042)
    d = S.smin(upper, skirt, 0.02)
    # neck opening (the scarf covers the rest)
    d = S.cut(d, S.capsule(P, (0, 0.012, 1.10), (0, 0.012, 1.30), 0.046), 0.006)
    # riding slits: front, back and both sides, up to just under the belt
    front = S.inter(S.inter(S.slab(P, 0, -0.0045, 0.0045), S.slab(P, 2, 0.5, 0.735), 0),
                    S.halfspace(P, (0, 1, 0), 0.0), 0)
    back = S.inter(S.inter(S.slab(P, 0, -0.0045, 0.0045), S.slab(P, 2, 0.5, 0.72), 0),
                   S.halfspace(P, (0, -1, 0), -0.03), 0)
    sides = S.inter(S.inter(S.slab(P, 1, 0.012, 0.022), S.slab(P, 2, 0.5, 0.70), 0),
                    -S.slab(P, 0, -0.09, 0.09), 0)
    d = S.cut(d, S.union(front, back, sides), 0.0)
    return d


def tunic_trim_fn(P):
    """Gold embroidered band along the skirt hem."""
    band = S.inter(S.shell(skirt_outer(P) - 0.0018, 0.0026), S.slab(P, 2, 0.586, 0.604), 0.0)
    return band


def belt_fn(P):
    surf = torso_solid(P)
    return S.inter(S.shell(surf - 0.0055, 0.0042), S.slab(P, 2, 0.838, 0.872), 0.002)


def buckle_fn(P):
    c = np.array([0.0, -0.088, 0.855])
    outer = S.rbox(P, c, (0.017, 0.006, 0.015), r=0.003)
    hole = S.rbox(P, c, (0.010, 0.02, 0.008), r=0.002)
    pin = S.capsule(P, c + [-0.010, -0.003, 0], c + [0.010, -0.003, 0], 0.0018)
    return S.union(S.cut(outer, hole, 0.001), pin, k=0.001)


def strap_fn(P):
    # from the left shoulder across the chest to the right hip (satchel hangs on the right)
    A = np.array([0.105, 0.0, 1.135])
    B = np.array([-0.140, 0.0, 0.775])
    dvec = unit(B - A)
    n = unit(np.array([dvec[2], 0.0, -dvec[0]]))
    plane = np.tensordot(n, P - A.reshape(3, *([1] * (P.ndim - 1))), axes=1)
    band = np.abs(plane) - 0.0115
    surf = torso_solid(P)
    shellv = S.shell(surf - 0.0075, 0.0036)
    return S.inter(S.inter(shellv, band, 0.0015), S.slab(P, 2, 0.74, 1.17), 0.0)


def satchel_fn(P):
    c = np.array([-0.168, -0.004, 0.735])
    R = S.rot(0, 0, -0.32)
    body = S.rbox(P, c, (0.030, 0.068, 0.056), r=0.014, R=R)
    flap = S.rbox(P, c + np.array([-0.022, 0.0, 0.02]), (0.012, 0.070, 0.042), r=0.010, R=R)
    tab = S.rbox(P, c + np.array([-0.036, -0.0, -0.004]), (0.005, 0.012, 0.022), r=0.004, R=R)
    return S.union(body, flap, tab, k=0.004)


def pouch_fn(P):
    d = None
    for c, rz in [((0.108, -0.058, 0.838), 0.55), ((0.122, 0.020, 0.836), 1.35)]:
        R = S.rot(0, 0, rz)
        b = S.rbox(P, c, (0.020, 0.013, 0.024), r=0.007, R=R)
        f = S.rbox(P, np.array(c) + [0, 0, 0.014], (0.022, 0.015, 0.010), r=0.005, R=R)
        e = S.smin(b, f, 0.003)
        d = e if d is None else S.union(d, e)
    return d


def embroidery_fn(P):
    """Crescent moon and star stitched on the chest (character's right, toward the camera)."""
    c = np.array([-0.050, -0.085, 1.020])
    surf = torso_solid(P)
    skin = S.shell(surf - 0.0012, 0.0013)
    x, z = P[0] - c[0], P[2] - c[2]
    outer = np.sqrt(x ** 2 + z ** 2) - 0.016
    inner = np.sqrt((x - 0.007) ** 2 + (z - 0.004) ** 2) - 0.013
    crescent = np.maximum(outer, -inner)
    sx, sz = P[0] - (c[0] + 0.020), P[2] - (c[2] + 0.012)
    ang = np.arctan2(sz, sx)
    rad = 0.0055 + 0.0035 * np.cos(4 * ang)
    star = np.sqrt(sx ** 2 + sz ** 2) - rad
    pattern = np.minimum(crescent, star)
    front = S.halfspace(P, (0, 1, 0), -0.03)
    return S.inter(S.inter(skin, pattern, 0.0), front, 0.0)


# ---------------------------------------------------------------------------------------------- arms

def arm_parts(s):
    sh, el, wr = side("shoulder", s), side("elbow", s), side("wrist", s)
    ua, fa = unit(el - sh), unit(wr - el)

    def upper_skin(P):
        return S.capsule(P, sh, el, 0.033, 0.029)

    def undershirt(P):
        a = sh + (el - sh) * 0.22
        b = el + ua * 0.004
        sleeve = S.capsule(P, a, b, 0.0445, 0.0415)
        roll = S.torus(P, el - ua * 0.006, 0.0395, 0.0125, R=_align_z(ua))
        along = np.tensordot(ua, P - a.reshape(3, *([1] * (P.ndim - 1))), axes=1)
        return S.smin(sleeve, roll, 0.008) + 0.0012 * np.sin(along * 95.0)

    def forearm(P):
        return S.capsule(P, el, wr, 0.0305, 0.0235)

    def bracer(P):
        a = el + (wr - el) * 0.42
        b = wr - fa * 0.012
        d = S.capsule(P, a, b, 0.0318, 0.0268)
        return S.inter(d, S.inter(S.halfspace(P, -fa, -float(np.dot(fa, a))),
                                  S.halfspace(P, fa, float(np.dot(fa, b))), 0), 0.002)
    return upper_skin, undershirt, forearm, bracer




FINGERS = [  # name, knuckle v-offset (toward thumb +), length, radius, curl (rad per segment)
    ("index", 0.0175, 0.044, 0.0071, 0.30),
    ("middle", 0.0058, 0.049, 0.0073, 0.36),
    ("ring", -0.0058, 0.045, 0.0069, 0.42),
    ("pinky", -0.0168, 0.035, 0.0062, 0.48),
]


def hand_geometry(s):
    """Hand in a frame built from the forearm: u along the hand, w = palm normal (medial), v = thumb side."""
    el, wr = side("elbow", s), side("wrist", s)
    u = unit(wr - el)
    medial = np.array([-s, 0.0, 0.0])
    u, v, w = frame_from(u, medial)
    if np.dot(v, [0, -1, 0]) < 0:  # thumb toward the front
        v = -v
    origin = wr
    bones = {}
    tubes = []
    for name, off, ln, r, curl in FINGERS:
        k0 = origin + u * 0.066 + v * off
        d = u.copy()
        pts = [k0 - u * 0.012]
        seg = ln / 2
        p = k0
        for i in range(2):
            ang = curl * (i + 1)
            d_i = unit(u * math.cos(ang) + w * math.sin(ang))
            q = p + d_i * seg
            bones[f"{name}_{i + 1}"] = (p.copy(), q.copy())
            pts.append(q)
            p = q
        tubes.append((pts, r, r * 0.82))
    tb = origin + u * 0.018 + v * 0.019 + w * 0.006
    t1 = tb + unit(u * 0.55 + v * 0.55 + w * 0.62) * 0.024
    t2 = t1 + unit(u * 0.85 + v * 0.15 + w * 0.5) * 0.020
    bones["thumb_1"] = (tb, t1)
    bones["thumb_2"] = (t1, t2)
    tubes.append(([tb, t1, t2], 0.0092, 0.0066))
    palm_c = origin + u * 0.036 + w * 0.001

    def fn(P):
        R = np.stack([u, v, w], axis=1)
        palm = S.ellipsoid(P, palm_c, (0.036, 0.031, 0.0135), R=R)
        wrist = S.capsule(P, origin - u * 0.012, origin + u * 0.02, 0.0225, 0.024)
        d = S.smin(palm, wrist, 0.012)
        for pts, r0, r1 in tubes:
            d = S.smin(d, S.tube(P, pts, r0, r1, k=0.003), 0.006)
        return d
    return fn, bones, (u, v, w)


# ---------------------------------------------------------------------------------------------- legs

def pelvis_fn(P):
    return S.ellipsoid(P, (0, 0.016, 0.745), (0.112, 0.080, 0.080))


def bloomer_leg_fn(s):
    """One leg of the bloomers. Each leg is its own piece so a wide stride can never tear a web
    between the thighs; the pelvis piece sits under the tunic."""
    hp, kn, an = side("hip", s), side("knee", s), side("ankle", s)

    def fn(P):
        top = hp + np.array([-0.012 * s, 0.0, 0.045])
        thigh = S.capsule(P, top, kn, 0.071, 0.069)
        knee = S.ellipsoid(P, kn + np.array([0, -0.004, -0.022]), (0.073, 0.076, 0.062))
        boot_top = an + np.array([0, 0, 0.215])
        shin = S.capsule(P, kn, boot_top, 0.068, 0.049)
        d = S.smin(S.smin(thigh, knee, 0.03), shin, 0.035)
        folds = 0.0017 * np.sin(P[2] * 58.0 + 2.2 * np.sin(P[0] * 31.0 + P[1] * 17.0))
        gather = 0.0022 * np.sin(np.arctan2(P[1], P[0] - an[0]) * 9.0) * np.clip((0.37 - P[2]) / 0.06, 0, 1)
        d = d + folds + gather
        return S.inter(d, S.halfspace(P, (0, 0, -1), -0.29), 0.004)
    return fn


def bloomer_seat_fn(P):
    d = pelvis_fn(P)
    return S.inter(d, S.halfspace(P, (0, 0, -1), -0.62), 0.01)


def boot_fn_factory(s, part):
    an = side("ankle", s)
    x = an[0]

    def foot(P):
        heel = S.ellipsoid(P, (x, 0.024, 0.052), (0.039, 0.047, 0.052))
        ball = S.ellipsoid(P, (x, -0.068, 0.037), (0.044, 0.062, 0.037))
        toe = S.ellipsoid(P, (x, -0.112, 0.031), (0.036, 0.034, 0.028))
        shaft = S.capsule(P, (x, 0.012, 0.05), (x, 0.010, 0.305), 0.047, 0.049)
        d = S.smin(S.smin(heel, ball, 0.03), toe, 0.03)
        return S.smin(d, shaft, 0.045)

    if part == "boot":
        def fn(P):
            return S.inter(foot(P), S.halfspace(P, (0, 0, -1), -0.016), 0.003)
        return fn
    if part == "cuff":
        def fn(P):
            band = S.capsule(P, (x, 0.010, 0.268), (x, 0.010, 0.312), 0.0535, 0.0575)
            return S.cut(band, S.capsule(P, (x, 0.010, 0.25), (x, 0.010, 0.35), 0.046), 0.002)
        return fn
    if part == "sole":
        def fn(P):
            Q = P.copy()
            Q[2] = np.full_like(P[2], 0.03)
            foot_print = foot(Q) - 0.0045
            heel_block = S.inter(foot_print, S.slab(P, 2, 0.0, 0.030), 0.002)
            heel_block = S.inter(heel_block, S.halfspace(P, (0, -1, 0), 0.0), 0.004)
            sole = S.inter(foot_print, S.slab(P, 2, 0.0, 0.0165), 0.002)
            return S.union(sole, heel_block)
        return fn
    raise KeyError(part)


# ---------------------------------------------------------------------------------------------- scarf

def scarf_fn(P):
    a = S.torus(P, (0, 0.012, 1.150), 0.056, 0.0262, R=S.rot(0.14, 0, 0))
    b = S.torus(P, (0, 0.016, 1.190), 0.052, 0.0232, R=S.rot(0.20, 0, 0.3))
    knot = S.ellipsoid(P, (-0.040, -0.062, 1.118), (0.029, 0.023, 0.027), R=S.rot(0, 0.3, 0.3))
    d = S.smin(S.smin(a, b, 0.012), knot, 0.01)
    ang = np.arctan2(P[1] - 0.012, P[0])
    rib = 0.0016 * np.sin(ang * 44.0)
    noise = S.Noise3(5, 0.01)
    return d + rib + 0.0015 * noise(P)


SCARF_ANCHOR = [-0.050, -0.074, 1.112]


# ---------------------------------------------------------------------------------------------- face

def _proj(xz, lift):
    """Project front-view points (x, z) onto the face along +y and lift them off the skin."""
    out = []
    for x, z in xz:
        x = HEAD_PIVOT[0] + (x - HEAD_PIVOT[0]) * HEAD_SCALE
        z = HEAD_PIVOT[2] + (z - HEAD_PIVOT[2]) * HEAD_SCALE
        hit = S.project(head_fn, (x, -0.30, z), (0, 1, 0), t_max=0.35, steps=700)
        n = S.gradient(head_fn, hit)
        out.append(hit + n * lift)
    return np.array(out)


def ellipse_decal(c, ru, rv, lift, ang=0.0, rings=4, n=36):
    ca, sa = math.cos(ang), math.sin(ang)
    pts2 = [c]
    for r in range(1, rings + 1):
        f = r / rings
        for i in range(n):
            t = 2 * math.pi * i / n
            u, v = ru * f * math.cos(t), rv * f * math.sin(t)
            pts2.append((c[0] + u * ca - v * sa, c[1] + u * sa + v * ca))
    V = _proj(pts2, lift)
    F = [(0, 1 + (i + 1) % n, 1 + i) for i in range(n)]
    for r in range(1, rings):
        a0, b0 = 1 + (r - 1) * n, 1 + r * n
        for i in range(n):
            j = (i + 1) % n
            F += [(a0 + i, a0 + j, b0 + j), (a0 + i, b0 + j, b0 + i)]
    return V, np.array(F)


def strip_decal(curve, w0, w1, lift, taper_mid=True):
    curve = np.asarray(curve, float)
    m = len(curve)
    L, Rr = [], []
    for i in range(m):
        a, b = curve[max(i - 1, 0)], curve[min(i + 1, m - 1)]
        t = b - a
        t = t / (np.linalg.norm(t) + 1e-12)
        nrm = np.array([-t[1], t[0]])
        f = i / (m - 1)
        w = (w0 + (w1 - w0) * f) * (math.sin(math.pi * f) ** 0.5 if taper_mid else 1.0) + 0.0004
        L.append(curve[i] + nrm * w / 2)
        Rr.append(curve[i] - nrm * w / 2)
    V = _proj(L + Rr, lift)
    F = []
    for i in range(m - 1):
        F += [(i, i + 1, m + i + 1), (i, m + i + 1, m + i)]
    return V, np.array(F)


def arc(cx, cz, ru, rv, a0, a1, n=24, ang=0.0):
    ca, sa = math.cos(ang), math.sin(ang)
    out = []
    for i in range(n):
        t = a0 + (a1 - a0) * i / (n - 1)
        u, v = ru * math.cos(t), rv * math.sin(t)
        out.append((cx + u * ca - v * sa, cz + u * sa + v * ca))
    return out


def face_decals():
    """Eyes, lids, brows, mouth, blush and freckles, each as (material, verts, faces)."""
    parts = {}
    acc = {}

    def add(mat, V, F):
        if mat not in acc:
            acc[mat] = ([], [], 0)
        vs, fs, off = acc[mat]
        vs.append(V)
        fs.append(F + off)
        acc[mat] = (vs, fs, off + len(V))

    for s in (1, -1):
        cx, cz = 0.0405 * s, 1.334
        tilt = 0.07 * s
        add("sclera", *ellipse_decal((cx, cz), 0.0165, 0.0172, 0.0006, ang=tilt))
        ix = cx - 0.0012 * s
        add("iris", *ellipse_decal((ix, cz + 0.0008), 0.0118, 0.0146, 0.0012))
        add("pupil", *ellipse_decal((ix, cz + 0.0006), 0.0055, 0.0068, 0.0018))
        add("sclera", *ellipse_decal((ix + 0.0042 * s, cz + 0.0062), 0.0034, 0.0032, 0.0024, rings=2))
        add("sclera", *ellipse_decal((ix - 0.0045 * s, cz - 0.0058), 0.0016, 0.0015, 0.0024, rings=1))
        # upper lid: from the inner corner over the top to a small flick past the outer corner
        a_in, a_out = (math.pi * 1.04, -0.06) if s > 0 else (-0.04, math.pi * 1.06)
        lid = arc(cx, cz + 0.0006, 0.0172, 0.0180, a_in, a_out, n=28, ang=tilt)
        flick_dir = np.array([0.0052 * s, 0.0026])
        lid = lid + [tuple(np.array(lid[-1]) + flick_dir)] if s > 0 else [tuple(np.array(lid[0]) + flick_dir)] + lid
        add("ink", *strip_decal(lid, 0.0036, 0.0030, 0.0028))
        low = arc(cx, cz - 0.0004, 0.0160, 0.0170, -0.2 * s if s > 0 else math.pi + 0.2, -0.95 if s > 0 else math.pi + 0.95, n=12, ang=tilt)
        add("ink", *strip_decal(low, 0.0014, 0.0010, 0.0026))
        brow = [(0.019 * s, 1.3655), (0.032 * s, 1.3715), (0.047 * s, 1.3735), (0.061 * s, 1.3700), (0.068 * s, 1.3655)]
        add("ink", *strip_decal(brow, 0.0032, 0.0018, 0.0016))
        add("skin_cheek", *ellipse_decal((0.054 * s, 1.297), 0.014, 0.0075, 0.0005, rings=2))
    mouth = [(-0.0105, 1.2645), (-0.005, 1.2618), (0.0, 1.2610), (0.005, 1.2618), (0.0105, 1.2645)]
    add("ink", *strip_decal(mouth, 0.0016, 0.0016, 0.0012))
    rng = np.random.default_rng(3)
    for s in (1, -1):
        for _ in range(7):
            fx = s * rng.uniform(0.018, 0.060)
            fz = 1.306 + rng.uniform(-0.009, 0.007)
            add("freckle", *ellipse_decal((fx, fz), 0.0011, 0.0011, 0.0009, rings=1, n=8))
    for mat, (vs, fs, _o) in acc.items():
        parts[f"face_{mat}"] = (mat, np.concatenate(vs), np.concatenate(fs))
    return parts


# ---------------------------------------------------------------------------------------------- build

def parts():
    hair = hair_fn_factory()
    rims, lenses, strap_g = goggles_parts()
    P = {}
    P["head"] = ("skin", head_fn, (-0.15, -0.15, 1.03), (0.15, 0.16, 1.53), 0.0022)
    P["hair"] = ("hair", hair, (-0.21, -0.20, 1.14), (0.21, 0.29, 1.60), 0.0025)
    P["ribbon"] = ("ribbon", ribbon_fn, (-0.07, 0.12, 1.33), (0.07, 0.25, 1.50), 0.0012)
    P["goggle_rims"] = ("brass", rims, (-0.09, -0.17, 1.41), (0.09, -0.06, 1.51), 0.0012)
    P["goggle_lenses"] = ("lens", lenses, (-0.09, -0.17, 1.41), (0.09, -0.06, 1.51), 0.0012)
    P["scarf_wrap"] = ("scarf", scarf_fn, (-0.11, -0.12, 1.07), (0.11, 0.11, 1.25), 0.0018)
    P["tunic"] = ("tunic", tunic_fn, (-0.25, -0.15, 0.55), (0.25, 0.16, 1.20), 0.0026)
    P["tunic_trim"] = ("embroidery", tunic_trim_fn, (-0.22, -0.17, 0.57), (0.22, 0.19, 0.62), 0.0016)
    P["embroidery"] = ("embroidery", embroidery_fn, (-0.09, -0.11, 0.99), (-0.01, -0.05, 1.05), 0.0008)
    P["belt"] = ("leather", belt_fn, (-0.15, -0.11, 0.82), (0.15, 0.12, 0.89), 0.0018)
    P["buckle"] = ("brass", buckle_fn, (-0.03, -0.11, 0.83), (0.03, -0.07, 0.88), 0.0009)
    P["strap"] = ("leather", strap_fn, (-0.17, -0.12, 0.72), (0.17, 0.12, 1.19), 0.0020)
    P["satchel"] = ("leather", satchel_fn, (-0.24, -0.10, 0.65), (-0.10, 0.09, 0.82), 0.0018)
    P["pouches"] = ("leather_lt", pouch_fn, (0.06, -0.10, 0.79), (0.18, 0.07, 0.88), 0.0014)
    P["bloomer_seat"] = ("cream", bloomer_seat_fn, (-0.15, -0.09, 0.60), (0.15, 0.12, 0.84), 0.0028)
    for s, tag in ((1, "L"), (-1, "R")):
        upper_skin, undershirt, forearm, bracer = arm_parts(s)
        sh, el, wr = side("shoulder", s), side("elbow", s), side("wrist", s)
        lo = np.minimum.reduce([sh, el, wr]) - 0.08
        hi = np.maximum.reduce([sh, el, wr]) + 0.08
        P[f"undershirt_{tag}"] = ("cream", undershirt, lo, hi, 0.0018)
        P[f"forearm_{tag}"] = ("skin", forearm, lo, hi, 0.0018)
        P[f"bracer_{tag}"] = ("leather", bracer, lo, hi, 0.0015)
        hfn, _b, _f = hand_geometry(s)
        P[f"hand_{tag}"] = ("skin", hfn, wr - 0.13, wr + 0.13, 0.0013)
        an = side("ankle", s)
        blo = (an[0] - 0.08, -0.18, -0.01)
        bhi = (an[0] + 0.08, 0.10, 0.38)
        P[f"bloomers_{tag}"] = ("cream", bloomer_leg_fn(s), (an[0] - 0.12, -0.12, 0.26), (an[0] + 0.12, 0.12, 0.86), 0.0026)
        P[f"boot_{tag}"] = ("leather", boot_fn_factory(s, "boot"), blo, bhi, 0.0018)
        P[f"cuff_{tag}"] = ("leather_lt", boot_fn_factory(s, "cuff"), blo, bhi, 0.0016)
        P[f"sole_{tag}"] = ("sole", boot_fn_factory(s, "sole"), blo, bhi, 0.0016)
    return P


def rig():
    j = J
    bones = {
        "hips": (j["hips"], j["waist"], None),
        "spine": (j["waist"], j["chest"], "hips"),
        "chest": (j["chest"], j["neck"], "spine"),
        "neck": (j["neck"], j["head"], "chest"),
        "head": (j["head"], hs(j["crown"]), "neck"),
        "ponytail_1": (hs(TUFT_BASE), hs(TUFT_BASE + TUFT_DIR * 0.035), "head"),
        "ponytail_2": (hs(TUFT_BASE + TUFT_DIR * 0.035), hs(TUFT_BASE + TUFT_DIR * 0.075), "ponytail_1"),
        "satchel": (np.array([-0.150, -0.006, 0.800]), np.array([-0.170, -0.004, 0.690]), "hips"),
    }
    for s, t in ((1, "L"), (-1, "R")):
        bones[f"clavicle_{t}"] = (j[f"clavicle_{t}"], j[f"shoulder_{t}"], "chest")
        bones[f"upper_arm_{t}"] = (j[f"shoulder_{t}"], j[f"elbow_{t}"], f"clavicle_{t}")
        bones[f"forearm_{t}"] = (j[f"elbow_{t}"], j[f"wrist_{t}"], f"upper_arm_{t}")
        _fn, hb, (u, v, w) = hand_geometry(s)
        bones[f"hand_{t}"] = (j[f"wrist_{t}"], j[f"wrist_{t}"] + u * 0.062, f"forearm_{t}")
        for name, (h, tl) in hb.items():
            parent = f"hand_{t}" if name.endswith("_1") else f"{name[:-2]}_1_{t}"
            bones[f"{name}_{t}"] = (h, tl, parent)
        bones[f"thigh_{t}"] = (j[f"hip_{t}"], j[f"knee_{t}"], "hips")
        bones[f"shin_{t}"] = (j[f"knee_{t}"], j[f"ankle_{t}"], f"thigh_{t}")
        bones[f"foot_{t}"] = (j[f"ankle_{t}"], j[f"ball_{t}"], f"shin_{t}")
        bones[f"toe_{t}"] = (j[f"ball_{t}"], j[f"toe_{t}"], f"foot_{t}")
    out = {k: {"head": list(map(float, h)), "tail": list(map(float, t)), "parent": p}
           for k, (h, t, p) in bones.items()}
    hands = {}
    for s_, t in ((1, "L"), (-1, "R")):
        _fn, _hb, (u, v, w) = hand_geometry(s_)
        hands[t] = {"curl_axis": list(map(float, unit(np.cross(u, w)))), "palm_normal": list(map(float, w))}
    return {"bones": out, "hands": hands,
            "anchors": {"scarf_knot": {"bone": "chest", "co": SCARF_ANCHOR},
                        "ball_L": {"bone": "toe_L", "co": list(map(float, J["ball_L"]))},
                        "ball_R": {"bone": "toe_R", "co": list(map(float, J["ball_R"]))},
                        "heel_L": {"bone": "foot_L", "co": [0.080, 0.050, 0.0]},
                        "heel_R": {"bone": "foot_R", "co": [-0.080, 0.050, 0.0]}}}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    ap.add_argument("--voxel-scale", type=float, default=1.0)
    a = ap.parse_args()
    (OUT / "parts").mkdir(parents=True, exist_ok=True)
    only = set(filter(None, a.only.split(",")))
    manifest = {}
    for name, (mat, fn, lo, hi, vox) in parts().items():
        if only and name not in only:
            continue
        t = time.time()
        try:
            v, f = S.mesh(fn, lo, hi, vox * a.voxel_scale)
        except ValueError as e:
            raise SystemExit(f"{name}: {e}")
        np.savez_compressed(OUT / "parts" / f"{name}.npz", verts=v.astype(np.float32), faces=f.astype(np.int32))
        manifest[name] = {"material": mat, "verts": int(len(v)), "faces": int(len(f))}
        print(f"{name:16s} {mat:11s} {len(v):7d} verts {time.time() - t:5.1f}s", flush=True)
    if not only or "face" in only:
        for name, (mat, v, f) in face_decals().items():
            np.savez_compressed(OUT / "parts" / f"{name}.npz", verts=v.astype(np.float32), faces=f.astype(np.int32))
            manifest[name] = {"material": mat, "verts": int(len(v)), "faces": int(len(f))}
            print(f"{name:16s} {mat:11s} {len(v):7d} verts (decal)", flush=True)
    mpath = OUT / "parts.json"
    old = json.loads(mpath.read_text()) if mpath.exists() else {}
    for name, (mat, *_rest) in parts().items():
        old.setdefault(name, {})["material"] = mat
    for name, info in manifest.items():
        old.setdefault(name, {}).update(info)
    mpath.write_text(json.dumps(old, indent=1))
    (OUT / "rig.json").write_text(json.dumps(rig(), indent=1))


if __name__ == "__main__":
    main()
