"""Signed-distance sculpting kit for Ochrebound's character maquettes.

Every form is a blended solid sampled on a voxel grid and turned into a mesh with marching cubes, so
silhouettes stay organic (no hard joins between primitives) and one numeric spec defines a character
exactly. Coordinates match Blender: x = character's left, -y = facing direction (front), z = up, metres.
All functions take P as a (3, ...) array and return distances of shape P.shape[1:].
"""
from __future__ import annotations

import numpy as np
from skimage.measure import marching_cubes


def _v(a):
    return np.asarray(a, dtype=np.float64)


def rot(rx=0.0, ry=0.0, rz=0.0):
    cx, sx, cy, sy, cz, sz = np.cos(rx), np.sin(rx), np.cos(ry), np.sin(ry), np.cos(rz), np.sin(rz)
    Rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return Rz @ Ry @ Rx


def local(P, c, R=None):
    q = P - _v(c).reshape(3, *([1] * (P.ndim - 1)))
    if R is not None:
        q = np.tensordot(R.T, q, axes=1)
    return q


def ellipsoid(P, c, r, R=None):
    """Bounded-error ellipsoid distance (Inigo Quilez's k0*(k0-1)/k1 form)."""
    x, y, z = local(P, c, R)
    r = _v(r)
    k0 = np.sqrt((x / r[0]) ** 2 + (y / r[1]) ** 2 + (z / r[2]) ** 2)
    k1 = np.sqrt((x / r[0] ** 2) ** 2 + (y / r[1] ** 2) ** 2 + (z / r[2] ** 2) ** 2) + 1e-9
    return k0 * (k0 - 1.0) / k1


def sphere(P, c, r):
    return np.sqrt(((P - _v(c).reshape(3, *([1] * (P.ndim - 1)))) ** 2).sum(0)) - r


def capsule(P, a, b, ra, rb=None):
    """Tapered capsule (round cone approximation) from a (radius ra) to b (radius rb)."""
    rb = ra if rb is None else rb
    a, b = _v(a), _v(b)
    ba = b - a
    pa = P - a.reshape(3, *([1] * (P.ndim - 1)))
    t = np.clip(np.tensordot(ba, pa, axes=1) / (ba @ ba + 1e-12), 0.0, 1.0)
    d = np.sqrt(((pa - ba.reshape(3, *([1] * (P.ndim - 1))) * t) ** 2).sum(0))
    return d - (ra + (rb - ra) * t)


def tube(P, pts, r0, r1=None, k=0.004):
    """Smooth tube through a polyline, radius tapering r0 -> r1."""
    r1 = r0 if r1 is None else r1
    n = len(pts) - 1
    d = None
    for i in range(n):
        ra = r0 + (r1 - r0) * i / n
        rb = r0 + (r1 - r0) * (i + 1) / n
        di = capsule(P, pts[i], pts[i + 1], ra, rb)
        d = di if d is None else smin(d, di, k)
    return d


def rbox(P, c, half, r=0.004, R=None):
    x, y, z = local(P, c, R)
    h = _v(half)
    qx, qy, qz = np.abs(x) - h[0] + r, np.abs(y) - h[1] + r, np.abs(z) - h[2] + r
    out = np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2 + np.maximum(qz, 0) ** 2)
    return out + np.minimum(np.maximum(np.maximum(qx, qy), qz), 0) - r


def torus(P, c, R_major, r_minor, R=None):
    """Torus lying in the local xy-plane (axis = local z)."""
    x, y, z = local(P, c, R)
    return np.sqrt((np.sqrt(x ** 2 + y ** 2) - R_major) ** 2 + z ** 2) - r_minor


def slab(P, axis, lo, hi):
    """Infinite slab lo <= P[axis] <= hi."""
    v = P[axis]
    return np.maximum(lo - v, v - hi)


def halfspace(P, n, d0):
    """Points with dot(P, n) <= d0 are inside."""
    n = _v(n) / np.linalg.norm(n)
    return np.tensordot(n, P, axes=1) - d0


def smin(a, b, k):
    if k <= 0:
        return np.minimum(a, b)
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0.0, 1.0)
    return b + (a - b) * h - k * h * (1.0 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def union(*ds, k=0.0):
    d = ds[0]
    for x in ds[1:]:
        d = smin(d, x, k)
    return d


def cut(a, b, k=0.0):
    """a minus b."""
    return smax(a, -b, k)


def inter(a, b, k=0.0):
    return smax(a, b, k)


def shell(d, t):
    """Hollow skin of thickness 2t around the surface of d."""
    return np.abs(d) - t


class Noise3:
    """Smooth, deterministic value noise on a lattice, sampled trilinearly (no external deps)."""

    def __init__(self, seed: int, cell: float, n: int = 48):
        rng = np.random.default_rng(seed)
        self.g = rng.uniform(-1, 1, size=(n, n, n))
        self.cell = cell
        self.n = n

    def __call__(self, P):
        n, s = self.n, self.cell
        u = P / s
        i0 = np.floor(u).astype(np.int64)
        f = u - i0
        f = f * f * (3 - 2 * f)
        out = 0.0
        for dx in (0, 1):
            for dy in (0, 1):
                for dz in (0, 1):
                    w = (f[0] if dx else 1 - f[0]) * (f[1] if dy else 1 - f[1]) * (f[2] if dz else 1 - f[2])
                    out = out + w * self.g[(i0[0] + dx) % n, (i0[1] + dy) % n, (i0[2] + dz) % n]
        return out


def grid(lo, hi, voxel):
    lo, hi = _v(lo), _v(hi)
    shape = np.ceil((hi - lo) / voxel).astype(int) + 1
    axes = [lo[i] + np.arange(shape[i]) * voxel for i in range(3)]
    X, Y, Z = np.meshgrid(*axes, indexing="ij")
    return np.stack([X, Y, Z]), lo


def mesh(fn, lo, hi, voxel):
    """Sample fn on a grid and return (verts, faces) in world units, outward-facing triangles."""
    P, origin = grid(lo, hi, voxel)
    d = fn(P).astype(np.float32)
    if d.min() >= 0:
        raise ValueError("shape is empty inside its bounds")
    if (d[0].min() < 0 or d[-1].min() < 0 or d[:, 0].min() < 0 or d[:, -1].min() < 0
            or d[:, :, 0].min() < 0 or d[:, :, -1].min() < 0):
        raise ValueError("shape touches its bounds; enlarge the box")
    v, f, _n, _ = marching_cubes(d, level=0.0, spacing=(voxel, voxel, voxel))
    v = v + origin
    return v, f[:, ::-1].copy()


def gradient(fn, p, h=1e-4):
    p = _v(p)
    g = np.zeros(3)
    for i in range(3):
        e = np.zeros(3)
        e[i] = h
        g[i] = (fn((p + e).reshape(3, 1))[0] - fn((p - e).reshape(3, 1))[0]) / (2 * h)
    return g / (np.linalg.norm(g) + 1e-12)


def project(fn, origin, direction, t_max=0.5, steps=400):
    """March from origin along direction to the first surface crossing; returns the hit point."""
    o, dvec = _v(origin), _v(direction) / np.linalg.norm(direction)
    ts = np.linspace(0, t_max, steps)
    pts = o[:, None] + dvec[:, None] * ts[None, :]
    vals = fn(pts)
    idx = np.nonzero(vals < 0)[0]
    if len(idx) == 0:
        raise ValueError(f"no surface hit from {origin} along {direction}")
    i = idx[0]
    lo, hi = ts[max(i - 1, 0)], ts[i]
    for _ in range(40):
        mid = 0.5 * (lo + hi)
        if fn((o + dvec * mid).reshape(3, 1))[0] < 0:
            hi = mid
        else:
            lo = mid
    return o + dvec * hi


def bounded_smin(d, P, fn, lo, hi, k):
    """smin(d, fn(P), k), evaluating fn only where P lies inside the box [lo, hi] (a big speed-up for
    many small features; fn must be far from its surface outside the box)."""
    lo, hi = _v(lo), _v(hi)
    flat = P.reshape(3, -1)
    m = np.all((flat >= lo[:, None]) & (flat <= hi[:, None]), axis=0)
    if not m.any():
        return d
    out = np.array(d, dtype=np.float64, copy=True).reshape(-1)
    out[m] = smin(out[m], fn(flat[:, m]), k)
    return out.reshape(d.shape)
