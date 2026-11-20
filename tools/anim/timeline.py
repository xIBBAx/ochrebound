"""Key poses in, in-between poses out. Pure Python, no Blender, so it can be unit-tested.

An animation is a list of keys {"t": frame, "pose": spec, "ease": "smooth"|"in"|"out"|"linear"|"hold"}
on a 24 fps timeline, plus an exposure sheet: which frames become drawings and how long each one holds
(ones, twos, holds). Leaves of the pose specs are interpolated channel by channel; loops use a periodic
Catmull-Rom spline (smooth arcs through every key), one-shots use per-segment easing so a key can snap.
"""
from __future__ import annotations

import math

DEFAULTS = {"squash": 1.0, "stretch": 1.0}


def flatten(spec, prefix=()):
    out = {}
    for k, v in spec.items():
        if isinstance(v, dict):
            out.update(flatten(v, prefix + (k,)))
        elif isinstance(v, (list, tuple)):
            for i, x in enumerate(v):
                out[prefix + (k, i)] = float(x)
        else:
            out[prefix + (k,)] = float(v)
    return out


def unflatten(flat):
    out = {}
    for path, val in flat.items():
        d = out
        for p in path[:-1]:
            if isinstance(p, int):
                continue
            d = d.setdefault(p, {})
        last = path[-1]
        if isinstance(last, int):
            parent_key = path[-2]
            # rebuild lists: path (..., key, index)
            container = out
            for p in path[:-2]:
                container = container.setdefault(p, {})
            lst = container.setdefault(parent_key, [])
            if isinstance(lst, dict):
                lst = container[parent_key] = []
            while len(lst) <= last:
                lst.append(0.0)
            lst[last] = val
        else:
            d[last] = val
    return out


def default_for(path):
    for p in path:
        if p in DEFAULTS:
            return DEFAULTS[p]
    return 0.0


def ease(u, kind):
    if kind == "linear":
        return u
    if kind == "in":
        return u * u
    if kind == "out":
        return 1 - (1 - u) * (1 - u)
    if kind == "hold":
        return 0.0
    if kind == "snap":  # most of the change in the first third
        return 1 - (1 - u) ** 3
    return u * u * (3 - 2 * u)  # smooth


def catmull(p0, p1, p2, p3, u):
    u2, u3 = u * u, u * u * u
    return 0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u2 + (-p0 + 3 * p1 - 3 * p2 + p3) * u3)


class Timeline:
    def __init__(self, keys, length, loop=False):
        self.keys = sorted(keys, key=lambda k: k["t"])
        self.length = length
        self.loop = loop
        # named (string) values such as a hand shape hold from their key until the next key sets them
        self.held = [{k: v for k, v in key["pose"].items() if isinstance(v, str)} for key in self.keys]
        flats = [flatten({k: v for k, v in key["pose"].items() if not isinstance(v, str)}) for key in self.keys]
        paths = set()
        for f in flats:
            paths |= set(f)
        self.paths = sorted(paths, key=str)
        self.vals = [[f.get(p, default_for(p)) for p in self.paths] for f in flats]

    def sample(self, t):
        out = self._sample(t)
        ks, n = self.keys, len(self.keys)
        tt = t % self.length if self.loop else t
        i = max([j for j in range(n) if ks[j]["t"] <= tt], default=(n - 1 if self.loop else 0))
        held = {}
        for j in list(range(i + 1)) if not self.loop else list(range(i + 1, n)) + list(range(i + 1)):
            held.update(self.held[j])
        out.update(held)
        return out

    def _sample(self, t):
        ks, n = self.keys, len(self.keys)
        if self.loop:
            t = t % self.length
            times = [k["t"] for k in ks]
            i = max(j for j in range(n) if times[j] <= t) if t >= times[0] else n - 1
            t0 = times[i]
            t1 = times[(i + 1) % n] + (self.length if i + 1 >= n else 0)
            if t < t0:
                t += self.length
            u = (t - t0) / (t1 - t0)
            u = ease(u, ks[i].get("ease", "linear_spline")) if ks[i].get("ease") in ("in", "out", "hold", "snap") else u
            out = []
            for c in range(len(self.paths)):
                p0, p1 = self.vals[(i - 1) % n][c], self.vals[i][c]
                p2, p3 = self.vals[(i + 1) % n][c], self.vals[(i + 2) % n][c]
                out.append(catmull(p0, p1, p2, p3, u))
        else:
            if t <= ks[0]["t"]:
                return unflatten(dict(zip(self.paths, self.vals[0])))
            if t >= ks[-1]["t"]:
                return unflatten(dict(zip(self.paths, self.vals[-1])))
            i = max(j for j in range(n) if ks[j]["t"] <= t)
            u = (t - ks[i]["t"]) / (ks[i + 1]["t"] - ks[i]["t"])
            kind = ks[i].get("ease", "smooth")
            out = []
            for c in range(len(self.paths)):
                a, b = self.vals[i][c], self.vals[i + 1][c]
                if kind == "spline":
                    p0 = self.vals[max(i - 1, 0)][c]
                    p3 = self.vals[min(i + 2, n - 1)][c]
                    out.append(catmull(p0, a, b, p3, u))
                else:
                    out.append(a + (b - a) * ease(u, kind))
        return unflatten(dict(zip(self.paths, out)))


def exposures(spec, length):
    """Exposure sheet -> list of (frame, hold). spec: "ones", "twos", or explicit [[frame, hold], ...]."""
    if spec == "ones":
        return [(f, 1) for f in range(length)]
    if spec == "twos":
        return [(f, 2) for f in range(0, length, 2)]
    out = [(int(f), int(h)) for f, h in spec]
    assert sum(h for _f, h in out) == length, f"exposures cover {sum(h for _f, h in out)} of {length} frames"
    return out


def spring_chain(drive, fps=24.0, stiffness=180.0, damping=14.0, gain=1.0, warmup_cycles=3, loop=True):
    """Follow-through for a hanging part: a damped angular spring driven by the angular acceleration
    `drive` (radians per frame) of whatever carries it. Returns the lag angle per frame (radians).
    For loops it runs a few cycles first so the result closes seamlessly."""
    n = len(drive)
    dt = 1.0 / fps
    theta, omega = 0.0, 0.0
    cycles = warmup_cycles + 1 if loop else 1
    out = []
    for c in range(cycles):
        out = []
        for i in range(n):
            accel = -stiffness * theta - damping * omega - gain * drive[i] / dt / dt
            omega += accel * dt
            theta += omega * dt
            out.append(theta)
    return out


def deg(x):
    return x * 180.0 / math.pi
