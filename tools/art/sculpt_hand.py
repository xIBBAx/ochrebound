"""Sculpt a stylized, rig-ready hand as a signed-distance solid and mesh it.

    ~/.venvs/ochrebound/bin/python tools/art/sculpt_hand.py CHAR

Reads "hand" from art/spec/characters/CHAR_maquette.json and writes art/build/CHAR/maquette/hand.npz:
verts/faces of ONE hand in its canonical frame plus the joint chain of every digit.

Canonical frame (metres, origin = wrist joint): +x along the hand toward the fingertips, +y toward the thumb
(radial side), +z out of the palm (palmar). x cross y = z. The left hand uses this frame directly; the
right hand is its mirror image (the rig script flips one axis and the winding).

Design rules, all as fractions of the hand length L (wrist joint to middle fingertip):
  - knuckles sit on an arc (middle highest), so a relaxed hand reads as a fan, never a rake;
  - every finger has three phalanges in the ratio 0.46 : 0.30 : 0.24 with a slight bulge at each joint
    and a taper toward the tip, so bent fingers read as fingers at 30 px;
  - the palm is a tapered slab, wider at the knuckles than at the wrist, with a thenar (thumb) and
    hypothenar pad on the palmar side;
  - the thumb leaves the palm from the wrist, rotated out of the palm plane so it can oppose the fingers;
  - the rest pose is a relaxed hand (light natural curl), which is what a hanging arm shows most often.
"""
import json
import math
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/art"))
import sdf as S  # noqa: E402


def unit(v):
    v = np.asarray(v, dtype=np.float64)
    return v / np.linalg.norm(v)


def rot_about(v, axis, deg):
    a = unit(axis)
    t = math.radians(deg)
    return v * math.cos(t) + np.cross(a, v) * math.sin(t) + a * np.dot(a, v) * (1 - math.cos(t))


def build(spec):
    L = spec["length_m"]
    Z = np.array([0.0, 0.0, 1.0])
    # name: knuckle (x, y), length, base radius, splay (deg toward thumb), rest curl per joint (deg)
    fingers = {
        "index":  ((0.490, 0.150), 0.440, 0.076, 4.0, (10, 20, 12)),
        "middle": ((0.512, 0.051), 0.485, 0.079, 0.5, (12, 24, 14)),
        "ring":   ((0.494, -0.048), 0.458, 0.074, -3.0, (14, 27, 15)),
        "pinky":  ((0.456, -0.140), 0.360, 0.066, -7.5, (16, 30, 16)),
    }
    phal = (0.46, 0.30, 0.24)
    s = spec.get("finger_scale", 1.0)
    chains = {}
    tubes = []
    for name, ((kx, ky), ln, r0, splay, curl) in fingers.items():
        p = np.array([kx * L, ky * L, 0.0])
        d = rot_about(np.array([1.0, 0.0, 0.0]), Z, splay)
        pts = [p.copy()]
        for seg, c in zip(phal, curl):
            axis = np.cross(d, Z)          # flexion axis: rotating d about it moves it toward +z (palmar)
            d = unit(rot_about(d, axis, c))
            p = p + d * ln * seg * L * s
            pts.append(p.copy())
        chains[name] = pts
        rb, rt = r0 * L, r0 * L * 0.78
        for i in range(3):
            a, b = pts[i], pts[i + 1]
            ra = rb + (rt - rb) * (i / 3)
            rb_ = rb + (rt - rb) * ((i + 1) / 3)
            tubes.append((a, b, ra * (1.04 if i else 1.0), rb_ * 0.97))
    # thumb: carpometacarpal joint near the wrist, metacarpal swung out of the palm plane
    cmc = np.array([0.085 * L, 0.105 * L, 0.040 * L])
    d = unit([0.74, 0.48, 0.40])
    tpts = [cmc.copy()]
    for seg_len, bend in ((0.225, 0.0), (0.190, 16.0), (0.160, 20.0)):
        # bend toward the palm centre / index finger (flexion + opposition)
        toward = unit(np.array([0.55 * L, 0.02 * L, 0.10 * L]) - tpts[-1])
        axis = np.cross(d, toward)
        if np.linalg.norm(axis) > 1e-6:
            d = unit(rot_about(d, axis, bend))
        tpts.append(tpts[-1] + d * seg_len * L)
    chains["thumb"] = tpts
    tr = (0.098 * L, 0.088 * L, 0.078 * L, 0.066 * L)
    for i in range(3):
        tubes.append((tpts[i], tpts[i + 1], tr[i], tr[i + 1]))

    knuck = [np.array([*fingers[n][0], 0.0]) * L for n in ("index", "middle", "ring", "pinky")]

    def fn(P):
        # palm slab: tapered rounded box (narrow at the wrist), slightly cupped
        q = P
        x, y, z = q[0], q[1], q[2]
        t = np.clip(x / (0.5 * L), 0.0, 1.0)
        half_w = (0.150 + 0.050 * t) * L
        half_t = (0.085 - 0.012 * t) * L
        cx = 0.255 * L
        dx = np.abs(x - cx) - 0.235 * L
        dy = np.abs(y - 0.004 * L) - half_w
        dz = np.abs(z + 0.004 * L) - half_t
        r = 0.075 * L
        qd = np.stack([np.maximum(dx + r, 0), np.maximum(dy + r, 0), np.maximum(dz + r, 0)])
        palm = np.linalg.norm(qd, axis=0) + np.minimum(np.maximum(np.maximum(dx, dy), dz) + r, 0) - r
        # soft palm mass so the back of the hand is gently domed, never a flat plate
        d = S.smin(palm, S.ellipsoid(P, (0.27 * L, 0.0, -0.012 * L), (0.25 * L, 0.185 * L, 0.080 * L)), 0.06 * L)
        for k in knuck:   # rounded knuckle line, low relief
            d = S.smin(d, S.sphere(P, k - np.array([0.02 * L, 0, 0.006 * L]), 0.074 * L), 0.04 * L)
        # wrist: elliptical, wider across than deep, flowing back into the forearm/bracelet (no knob)
        d = S.smin(d, S.capsule(P, (-0.14 * L, 0.0, -0.004 * L), (0.02 * L, 0.0, -0.004 * L), 0.118 * L, 0.125 * L),
                   0.08 * L)
        # thenar mass + web: ties the thumb into the palm so it reads as part of the hand
        d = S.smin(d, S.capsule(P, (0.10 * L, 0.06 * L, 0.035 * L), tpts[1] - (tpts[1] - tpts[0]) * 0.15,
                                0.100 * L, 0.090 * L), 0.05 * L)
        d = S.smin(d, S.capsule(P, tpts[1], knuck[0] + np.array([-0.08 * L, 0, 0.01 * L]), 0.040 * L), 0.035 * L)
        # palmar pads
        d = S.smin(d, S.ellipsoid(P, (0.24 * L, -0.135 * L, 0.040 * L), (0.170 * L, 0.060 * L, 0.055 * L)), 0.03 * L)
        for a, b, ra, rb in tubes:
            d = S.smin(d, S.capsule(P, a, b, ra, rb), 0.018 * L)
        return d

    lo = np.array([-0.30 * L, -0.30 * L, -0.25 * L])
    hi = np.array([1.12 * L, 0.62 * L, 0.45 * L])
    verts, faces = S.mesh(fn, lo, hi, spec.get("voxel_m", 0.0006))
    return verts, faces, chains


def main():
    cid = sys.argv[1]
    spec = json.loads((ROOT / f"art/spec/characters/{cid}_maquette.json").read_text())["hand"]
    verts, faces, chains = build(spec)
    out = ROOT / f"art/build/{cid}/maquette"
    out.mkdir(parents=True, exist_ok=True)
    np.savez(out / "hand.npz", verts=verts, faces=faces,
             **{f"chain_{k}": np.array(v) for k, v in chains.items()})
    print(f"hand: {len(verts)} verts, {len(faces)} faces, extent {verts.min(0).round(3)} .. {verts.max(0).round(3)}")


if __name__ == "__main__":
    main()
