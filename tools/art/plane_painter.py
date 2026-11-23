"""Pure-2D painterly planes for the Sunlit Margin (owner's Painterly 2D Environment Revamp, 22 Nov).

    ~/.venvs/ochrebound/bin/python -I tools/art/plane_painter.py [far mid fore sky] [--preview X,...]

The brief draws a hard line: only Ishia, Kai and the interactive doors may come out of 3D; the world behind them is
painted. This tool paints the planes that carry the town's depth (sky, the far citadel cliffs with the Copyhouse,
the mid aqueduct city, the dark foreground framing) as 2D shapes in world metres, lit by the one-sentence lighting
bible in art/spec/world/lighting_bible.json:

* no outlines: forms read by value, colour temperature and edges broken by noise (loose far, firmer near);
* every face has an analytic sun term (front, side return, dome, cylinder, cliff strata), banded like gouache, and
  every proud shape throws a crisp cast shadow down and to the right at the bible's 35 degrees onto what stands
  behind it (a depth buffer decides what receives it);
* brushwork and mottling are sampled in world coordinates, so tiles never seam;
* sun-facing silhouettes take a warm rim.

Output per tile (1024 px): <layer>_NNN.png (neutral albedo, straight alpha) and <layer>_NNN_m.png (R = the sun term,
for the URP 2D "Multiply with Mask" sun light), in unity/.../Art/World/<layer>/, and the plane's entry in
world_art.json (parallax factor, pixels per metre, tiles). Runtime light = albedo x (ambient + sun x mask).
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
DST = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/World"
LB = json.loads((ROOT / "art/spec/world/lighting_bible.json").read_text())
SPEC = json.loads((ROOT / "art/spec/world/margin_stage0.json").read_text())
PAL = LB["palette"]
SUN = np.array(LB["sun_dir"], np.float64); SUN /= np.linalg.norm(SUN)
SHADOW = np.array([-SUN[0] / SUN[2], -SUN[1] / SUN[2]])     # where a point 1 m proud of a wall throws its shadow (m)
TILE = 1024
MARGIN = 24


# ---------------------------------------------------------------------------------------------------------- colour

def lin(c):
    c = np.asarray(c, np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def hexc(h):
    h = PAL.get(h, h).lstrip("#")
    return lin([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def mix(a, b, t):
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


HAZE = lin(LB["haze_color"])


# ----------------------------------------------------------------------------------------------------------- noise

def _hash(ix, iy, seed):
    h = (ix.astype(np.int64) * 374761393 + iy.astype(np.int64) * 668265263 + seed * 982451653) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h = h ^ (h >> 16)
    return (h & 0xFFFFFF).astype(np.float64) / float(0xFFFFFF)


def vnoise(x, y, seed=0):
    """Smooth value noise in [-1, 1], defined everywhere in world space (so tiles never seam)."""
    x = np.asarray(x, np.float64); y = np.asarray(y, np.float64)
    ix, iy = np.floor(x), np.floor(y)
    fx, fy = x - ix, y - iy
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    a = _hash(ix, iy, seed); b = _hash(ix + 1, iy, seed); c = _hash(ix, iy + 1, seed); d = _hash(ix + 1, iy + 1, seed)
    return (a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy) * 2 - 1


def fbm(x, y, seed=0, octaves=4):
    out, amp, tot = 0.0, 1.0, 0.0
    for o in range(octaves):
        out = out + amp * vnoise(x * (2 ** o), y * (2 ** o), seed + 17 * o)
        tot += amp; amp *= 0.5
    return out / tot


def line(x, seed, scale, octaves=4):
    x = np.asarray(x, np.float64)
    return fbm(x / scale, np.full_like(x, 0.5 + seed * 3.17), seed, octaves)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------------------------------------------------- shapes

def rect(x0, y0, x1, y1):
    return np.array([[x0, y0], [x1, y0], [x1, y1], [x0, y1]], np.float64)


def arch(cx, y0, w, spring, kind="pointed", n=18):
    """Doorway/window/arcade opening: jambs from y0 to the springing line, then a pointed, round or horseshoe head."""
    r = w / 2
    pts = [[cx - r, y0]]
    if kind == "round":
        for k in range(n + 1):
            t = math.pi - math.pi * k / n
            pts.append([cx + r * math.cos(t), spring + r * math.sin(t)])
    elif kind == "horseshoe":                           # the circle runs past its diameter, narrowing at the springing
        rr = r * 1.12
        b = math.acos(r / rr)
        yc = spring + rr * math.sin(b)
        for k in range(n + 1):
            a = math.pi + b - (math.pi + 2 * b) * k / n
            pts.append([cx + rr * math.cos(a), yc + rr * math.sin(a)])
    else:                                               # two-centred pointed arch
        R = w * 0.82
        cl, cr = cx - r + R, cx + r - R
        ta = math.acos((r - R) / R)
        for k in range(n + 1):
            a = math.pi + (ta - math.pi) * k / n
            pts.append([cl + R * math.cos(a), spring + R * math.sin(a)])
        tb = math.acos((R - r) / R)
        for k in range(1, n + 1):
            a = tb * (1 - k / n)
            pts.append([cr + R * math.cos(a), spring + R * math.sin(a)])
    pts.append([cx + r, y0])
    return np.array(pts, np.float64)


def half_ellipse(cx, y, rx, ry, n=32):
    t = np.linspace(math.pi, 0, n)
    return np.c_[cx + rx * np.cos(t), y + ry * np.sin(t)]


def ridge(x0, x1, base, top_fn, step=0.25):
    xs = np.arange(x0, x1 + step, step)
    return np.r_[[[x0, base]], np.c_[xs, top_fn(xs)], [[x1, base]]]


def rough(poly, amp, seed, step=0.18):
    """Break a straight edge: subdivide every side and push the points along its normal by world-space noise."""
    if amp <= 0:
        return poly
    out = []
    n = len(poly)
    for i in range(n):
        p, q = poly[i], poly[(i + 1) % n]
        d = q - p; L = float(np.hypot(*d))
        k = max(1, int(L / step))
        for j in range(k):
            out.append(p + d * (j / k))
    out = np.array(out)
    nxt = np.roll(out, -1, 0) - np.roll(out, 1, 0)
    nrm = np.c_[nxt[:, 1], -nxt[:, 0]]
    nrm /= np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-9)
    off = fbm(out[:, 0] * 1.7, out[:, 1] * 1.7, seed, 3) * amp
    return out + nrm * off[:, None]


class El:
    """One painted shape: polygon(s) in metres, how its surface takes the sun, and how far it stands proud of what is
    behind it (its cast shadow)."""

    def __init__(self, polys, kind="flat", z=0.0, cast=0.0, color="limewash", haze=0.0, **p):
        self.polys = [np.asarray(q, np.float64) for q in (polys if isinstance(polys, list) else [polys])]
        self.kind, self.z, self.cast, self.color, self.haze, self.p = kind, z, cast, color, haze, p
        allp = np.vstack(self.polys)
        self.bb = (allp[:, 0].min(), allp[:, 1].min(), allp[:, 0].max(), allp[:, 1].max())


# --------------------------------------------------------------------------------------------------------- shading

def ndl_of(n):
    return n[..., 0] * SUN[0] + n[..., 1] * SUN[1] + n[..., 2] * SUN[2]


def shade(el, X, Y):
    """Albedo (linear) and n.L for the element's pixels."""
    p, k = el.p, el.kind
    base = hexc(el.color) if isinstance(el.color, str) else lin(el.color)
    var = p.get("var", 0.05)
    sx, sy = p.get("stroke", (1.0, 5.0))           # brush direction: strokes run along the longer scale
    seed = p.get("seed", 3)
    v = 1 + var * fbm(X * sx * 2.2, Y * sy * 2.2, seed, 3) + 0.5 * var * fbm(X * 0.35, Y * 0.35, seed + 5, 2)
    alb = base[None, None, :] * v[..., None]
    H, W = X.shape
    n = np.zeros((H, W, 3)); n[..., 2] = 1
    if k == "flat":
        nn = np.asarray(p.get("n", (0, 0, 1)), np.float64); n[:] = nn / np.linalg.norm(nn)
    elif k == "side":                                   # the return of a block, facing right (away from the sun)
        n[:] = (0.92, 0.05, 0.38)
        alb *= 0.96
    elif k == "top":
        n[:] = (0.0, 0.9, 0.43)
    elif k in ("dome", "cyl"):
        cx, cy, rx, ry = p["cx"], p.get("cy", 0.0), p["rx"], p.get("ry", 1.0)
        nx = np.clip((X - cx) / rx, -1, 1)
        ny = np.clip((Y - cy) / ry, 0, 1) if k == "dome" else np.zeros_like(X)
        nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0.0, 1))
        n = np.stack([nx, ny, nz + 0.15], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        if p.get("courses"):                            # tile or brick courses on a dome or tower
            c = np.abs(((Y - cy) / p["courses"]) % 1 - 0.5) * 2
            alb *= (0.94 + 0.06 * smooth(0.0, 0.25, c))[..., None]
    elif k == "cliff":
        s = p.get("strata", 0.55)
        warp = 0.35 * fbm(X * 0.22, Y * 0.5, seed + 9, 3)
        u = Y / s + warp
        band = np.floor(u)
        frac = u - band
        cols = [hexc(PAL["cliff_a"]), hexc(PAL["cliff_b"]), hexc(PAL["cliff_c"])]
        pick = (_hash(band, np.zeros_like(band), seed) * 3).astype(int)
        alb = np.array(cols)[np.clip(pick, 0, 2)] * v[..., None]
        alb = alb * (0.92 + 0.08 * frac)[..., None]       # each stratum darker under its ledge
        fr = fbm(X * 1.3, Y * 0.25, seed + 2, 3)            # vertical fractures
        nx = np.clip(fr * 0.9, -0.9, 0.9)
        ledge = smooth(0.82, 0.97, frac)                    # the top of each stratum faces up into the sun
        n = np.stack([nx * (1 - ledge), 0.05 + 0.85 * ledge, np.full_like(X, 0.75)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
    elif k == "foliage":
        g = 1.0 / p.get("leaf", 0.35)
        hx = fbm(X * g, Y * g, seed, 3); hy = fbm(X * g + 7.1, Y * g - 3.3, seed + 1, 3)
        cx, cy, r = p.get("cx", 0.0), p.get("cy", 0.0), p.get("r", 1.0)
        bx = np.clip((X - cx) / r, -1, 1); by = np.clip((Y - cy) / r, -1, 1)
        n = np.stack([bx * 0.8 + hx * 0.7, by * 0.8 + hy * 0.7, np.full_like(X, 0.8)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        alb *= (0.9 + 0.2 * (0.5 + 0.5 * hx))[..., None]
    elif k == "opening":                                # a deep opening: dark, a little bounce light at its foot
        y0, y1 = el.bb[1], el.bb[3]
        t = np.clip((Y - y0) / max(1e-3, y1 - y0), 0, 1)
        alb = base[None, None, :] * (1.0 + 0.35 * (1 - t))[..., None] * v[..., None]
        n[:] = (0.0, -1.0, 0.1)
    elif k == "roof":
        c = np.abs(((Y - el.bb[1]) / p.get("courses", 0.16)) % 1 - 0.5) * 2
        alb *= (0.9 + 0.1 * smooth(0.0, 0.3, c))[..., None]
        n[:] = p.get("n", (0.0, 0.62, 0.78))
    elif k == "glow":                                   # paper panes lit through: no shading, a soft warm gradient
        n[:] = (0, 0, 1)
    gy = p.get("grime")                                 # weathering: darker and warmer toward the foot of a wall
    if gy:
        y0 = el.bb[1]
        t = np.clip((Y - y0) / gy, 0, 1)
        streak = 0.5 + 0.5 * fbm(X * 6.0, Y * 0.6, seed + 11, 2)
        alb *= (0.84 + 0.16 * t + 0.05 * streak * (1 - t))[..., None]
    if el.haze:
        alb = mix(alb, HAZE[None, None, :], el.haze)
    return alb, ndl_of(n)


def sun_band(ndl, X, Y, haze=0.0):
    s = smooth(0.08, 0.22, ndl + 0.05 * fbm(X * 3.0, Y * 3.0, 41, 2))
    return s * (1 - 0.55 * haze) + 0.55 * haze * 0.8


# ---------------------------------------------------------------------------------------------------------- canvas

class Canvas:
    def __init__(self, x0, y0, w, h, ppm):
        self.x0, self.y0, self.ppm = x0, y0, ppm
        self.W, self.H = int(round(w * ppm)), int(round(h * ppm))
        self.h = self.H / ppm
        self.col = np.zeros((self.H, self.W, 3), np.float32)
        self.a = np.zeros((self.H, self.W), np.float32)
        self.sun = np.ones((self.H, self.W), np.float32)
        self.z = np.full((self.H, self.W), -1e9, np.float32)

    def to_px(self, pts):
        return np.c_[(pts[:, 0] - self.x0) * self.ppm, (self.y0 + self.h - pts[:, 1]) * self.ppm]

    def crop(self, bb, pad=2):
        u0 = int(math.floor((bb[0] - self.x0) * self.ppm)) - pad
        u1 = int(math.ceil((bb[2] - self.x0) * self.ppm)) + pad
        v0 = int(math.floor((self.y0 + self.h - bb[3]) * self.ppm)) - pad
        v1 = int(math.ceil((self.y0 + self.h - bb[1]) * self.ppm)) + pad
        u0, v0 = max(0, u0), max(0, v0); u1, v1 = min(self.W, u1), min(self.H, v1)
        return (u0, u1, v0, v1) if u1 > u0 and v1 > v0 else None

    def fill(self, polys, c):
        u0, u1, v0, v1 = c
        img = np.zeros((v1 - v0, u1 - u0), np.uint8)
        pl = []
        for q in polys:
            px = self.to_px(q) - (u0, v0)
            pl.append(np.round(px * 8).astype(np.int32))
        cv2.fillPoly(img, pl, 255, lineType=cv2.LINE_AA, shift=3)
        return img.astype(np.float32) / 255

    def grids(self, c):
        u0, u1, v0, v1 = c
        xs = self.x0 + (np.arange(u0, u1) + 0.5) / self.ppm
        ys = self.y0 + self.h - (np.arange(v0, v1) + 0.5) / self.ppm
        return np.meshgrid(xs, ys)

    def draw(self, el):
        bb = el.bb
        if bb[2] < self.x0 - 1 or bb[0] > self.x0 + self.W / self.ppm + 1 or bb[3] < self.y0 - 1 or bb[1] > self.y0 + self.h + 1:
            return
        if el.cast > 0:                                 # the shadow first, onto whatever stands behind
            off = SHADOW * el.cast
            sp = [q + off for q in el.polys]
            sbb = (bb[0] + off[0], bb[1] + off[1], bb[2] + off[0], bb[3] + off[1])
            c = self.crop(sbb, pad=4)
            if c is not None:
                m = self.fill(sp, c)
                pen = max(0.6, el.p.get("penumbra", 0.03) * self.ppm)
                m = cv2.GaussianBlur(m, (0, 0), pen)
                u0, u1, v0, v1 = c
                behind = (self.z[v0:v1, u0:u1] < el.z - 1e-4).astype(np.float32)
                k = el.p.get("shadow", 1.0) * (1 - 0.6 * el.haze)
                self.sun[v0:v1, u0:u1] *= 1 - m * behind * k
        c = self.crop(bb)
        if c is None:
            return
        m = self.fill(el.polys, c)
        if not m.any():
            return
        u0, u1, v0, v1 = c
        if el.kind == "cut":                            # a hole: whatever is behind this plane shows through
            self.a[v0:v1, u0:u1] *= 1 - m
            return
        X, Y = self.grids(c)
        alb, ndl = shade(el, X, Y)
        s = sun_band(ndl, X, Y, el.haze)
        if el.kind == "glow":
            s = np.ones_like(s)
        if el.p.get("depth"):                           # a recess: lit only where the sun, traced back by its depth, enters
            s = s * self.fill([q + SHADOW * el.p["depth"] for q in el.polys], c)
        a = m * el.p.get("alpha", 1.0)
        A = a[..., None]
        self.col[v0:v1, u0:u1] = self.col[v0:v1, u0:u1] * (1 - A) + alb * A
        self.sun[v0:v1, u0:u1] = self.sun[v0:v1, u0:u1] * (1 - a) + s * a
        self.a[v0:v1, u0:u1] = self.a[v0:v1, u0:u1] + a * (1 - self.a[v0:v1, u0:u1])
        self.z[v0:v1, u0:u1] = np.where(a > 0.5, el.z, self.z[v0:v1, u0:u1])

    def finish(self, soften=0.5, rim=0.22):
        X, Y = self.grids((0, self.W, 0, self.H))
        # brushwork: soft vertical and horizontal strokes, warm/cool temperature drift (all in world space)
        st = fbm(X * 2.6, Y * 9.0, 71, 3) * 0.6 + fbm(X * 9.0, Y * 2.6, 72, 3) * 0.4
        temp = fbm(X * 0.18, Y * 0.18, 73, 2)
        self.col *= (1 + 0.045 * st)[..., None].astype(np.float32)
        self.col *= np.stack([1 + 0.025 * temp, np.ones_like(temp), 1 - 0.03 * temp], -1).astype(np.float32)
        # warm rim on silhouettes that face the sun (up and to the left)
        if rim:
            d = max(1, int(round(0.05 * self.ppm)))
            sh = np.zeros_like(self.a); sh[d:, d:] = self.a[:-d, :-d]
            r = np.clip(self.a - sh, 0, 1)
            r = cv2.GaussianBlur(r, (0, 0), 0.8)
            self.col = self.col * (1 - rim * r[..., None]) + (lin(LB["rim_color"]) * 0.95)[None, None, :] * rim * r[..., None]
            self.sun = np.maximum(self.sun, r * 0.9)
        if soften:
            self.a = cv2.GaussianBlur(self.a, (0, 0), soften)

    def images(self, crop_px=0):
        a = np.clip(self.a, 0, 1)
        rgb = srgb(self.col)
        rgba = np.dstack([rgb, a])
        sun = np.clip(self.sun, 0, 1)
        if crop_px:
            rgba = rgba[crop_px:-crop_px, crop_px:-crop_px]; sun = sun[crop_px:-crop_px, crop_px:-crop_px]
        return (rgba * 255 + 0.5).astype(np.uint8), (sun * 255 + 0.5).astype(np.uint8)


# ----------------------------------------------------------------------------------------------------- the planes

def ground_at(x):
    """The walkable height at x (margin_stage0.json): where the foreground and the town sit."""
    g = -7.0
    for s in SPEC["solids"]:
        if s["kind"] in ("terrace", "stair") and s["x0"] <= x < s["x1"]:
            g = max(g, s["top"])
    if SPEC["bridge"]["x0"] <= x < SPEC["bridge"]["x1"]:
        g = max(g, SPEC["bridge"]["deck"])
    return g


def house(els, x, y, w, storeys, rng, z, haze=0.0, depth=0.9, colors=None, cast=0.6, sh=2.0):
    """One house in the town's language (docs/WORLD_DESIGN.md): its own width, storeys, setback, parapet, openings,
    wind-catcher, dome and roof line from its seed, in the narrow mineral range; a shaded return on its right."""
    colors = colors or ["limewash", "limewash", "ochre_plaster", "raw_stone", "rose_plaster", "limewash"]
    col = colors[rng.integers(len(colors))]
    h = storeys * sh + rng.uniform(-0.15, 0.25)
    taper = rng.uniform(0.0, 0.06) * w
    dx, dy = 0.42 * depth, 0.26 * depth
    sd = int(rng.integers(1 << 30))
    front = rough(np.array([[x, y], [x + w, y], [x + w - taper, y + h], [x + taper, y + h]]), 0.03, sd)
    els.append(El(rough(np.array([[x + w, y], [x + w + dx, y + dy], [x + w + dx - taper, y + h + dy], [x + w - taper, y + h]]), 0.025, sd + 1),
                  "side", z - 0.01, 0.0, col, haze, seed=sd, grime=1.2))
    els.append(El(front, "flat", z, cast, col, haze, seed=sd, grime=1.4, var=0.06))
    # parapet top (seen from a little above) and a coping
    top = rough(np.array([[x + taper, y + h], [x + w - taper, y + h], [x + w - taper + dx, y + h + dy], [x + taper + dx, y + h + dy]]), 0.02, sd + 2)
    els.append(El(top, "top", z - 0.005, 0.0, col, haze, seed=sd))
    els.append(El(rect(x + taper - 0.06, y + h - 0.12, x + w - taper + 0.06, y + h + 0.02), "flat", z + 0.01, 0.12, col, haze, seed=sd, n=(0, 0.3, 0.95)))
    # openings, a few per storey, never a grid
    for s in range(storeys):
        yy = y + s * sh
        n = int(rng.integers(1, 3 + (w > 3.2)))
        slots = np.sort(rng.uniform(x + 0.45, x + w - 0.75, n))
        for sx in slots:
            if s == 0 and rng.random() < 0.55:          # a door at the foot
                ww = rng.uniform(0.62, 0.85)
                els.append(El(arch(sx + ww / 2, yy, ww, yy + rng.uniform(1.05, 1.3), rng.choice(["pointed", "horseshoe", "round"])),
                              "opening", z + 0.02, 0.0, "opening", haze, seed=sd + 7))
                els.append(El(rect(sx - 0.06, yy, sx + ww + 0.06, yy + 0.08), "top", z + 0.025, 0.04, "raw_stone", haze))
                continue
            ww = rng.uniform(0.32, 0.5); hh = rng.uniform(0.5, 0.8)
            wy = yy + rng.uniform(0.75, 1.0)
            if rng.random() < 0.55:
                els.append(El(arch(sx + ww / 2, wy, ww, wy + hh - ww * 0.5, "pointed" if rng.random() < 0.6 else "round"),
                              "opening", z + 0.02, 0.0, "opening", haze, seed=sd + 8))
            else:
                els.append(El(rect(sx, wy, sx + ww, wy + hh), "opening", z + 0.02, 0.0, "opening", haze, seed=sd + 8))
            if rng.random() < 0.4:                      # indigo shutters, one swung open
                els.append(El(rect(sx - ww * 0.55, wy, sx - 0.03, wy + hh), "flat", z + 0.03, 0.05, "indigo", haze, seed=sd + 9))
            els.append(El(rect(sx - 0.05, wy - 0.07, sx + ww + 0.05, wy), "top", z + 0.03, 0.06, col, haze, seed=sd))   # sill
    # roof furniture
    r = rng.random()
    cx = x + w * rng.uniform(0.3, 0.7)
    if r < 0.22 and w > 2.2:                            # a dome on a drum
        rx = min(w * 0.32, 1.3)
        els.append(El(rect(cx - rx * 0.92, y + h, cx + rx * 0.92, y + h + 0.35), "cyl", z + 0.02, 0.2, col, haze, cx=cx, rx=rx))
        els.append(El(half_ellipse(cx, y + h + 0.35, rx, rx * rng.uniform(0.85, 1.15)), "dome", z + 0.02, 0.3,
                      rng.choice(["limewash", "limewash", "ochre_plaster", "terracotta"]), haze, cx=cx, cy=y + h + 0.35, rx=rx, ry=rx, courses=0.0))
    elif r < 0.42:                                      # a wind-catcher (badgir) with slots
        bw = rng.uniform(0.5, 0.8); bh = rng.uniform(1.0, 1.8)
        bx = x + w - bw - rng.uniform(0.2, 0.6)
        els.append(El(rect(bx, y + h, bx + bw, y + h + bh), "flat", z + 0.02, 0.35, col, haze, seed=sd + 3))
        els.append(El(rect(bx + bw, y + h, bx + bw + dx * 0.5, y + h + bh + dy * 0.5), "side", z + 0.015, 0.0, col, haze))
        for k in range(2):
            sx = bx + bw * (0.2 + 0.4 * k)
            els.append(El(rect(sx, y + h + bh * 0.55, sx + bw * 0.18, y + h + bh * 0.9), "opening", z + 0.03, 0.0, "opening", haze))
    elif r < 0.6:                                       # a rooftop line of drying paper
        x0, x1 = x + 0.2, x + w - 0.2
        for k in range(int((x1 - x0) / 0.45)):
            px = x0 + 0.1 + k * 0.45
            els.append(El(rect(px, y + h + 0.55, px + 0.3, y + h + 0.98), "flat", z + 0.05, 0.25, "paper", haze, seed=sd + k))
    return h


def cypress(els, x, y, h, z, haze=0.0, cast=0.5):
    w = h * 0.2
    pts = [[x, y]]
    for k in range(17):
        t = k / 16
        r = w * 0.5 * (math.sin(min(1, t * 1.15) * math.pi) ** 0.8)
        pts.append([x + r, y + t * h])
    for k in range(16, -1, -1):
        t = k / 16
        r = w * 0.5 * (math.sin(min(1, t * 1.15) * math.pi) ** 0.8)
        pts.append([x - r * 0.95, y + t * h])
    poly = rough(np.array(pts), w * 0.08, int(x * 13), step=0.08)
    els.append(El(poly, "foliage", z, cast, "cypress", haze, cx=x, cy=y + h * 0.5, r=w, leaf=0.12))


def olive(els, x, y, s, z, haze=0.0, cast=0.5, seed=5):
    rng = np.random.default_rng(seed)
    els.append(El(rough(np.array([[x - 0.08 * s, y], [x + 0.1 * s, y], [x + 0.05 * s, y + 0.9 * s], [x - 0.04 * s, y + 0.9 * s]]), 0.03 * s, seed),
                  "flat", z, cast * 0.5, "timber", haze))
    for k in range(5):
        cx = x + rng.uniform(-0.7, 0.7) * s; cy = y + rng.uniform(1.0, 1.5) * s; r = rng.uniform(0.45, 0.7) * s
        t = np.linspace(0, 2 * math.pi, 28, endpoint=False)
        poly = np.c_[cx + r * np.cos(t), cy + r * 0.72 * np.sin(t)]
        els.append(El(rough(poly, r * 0.18, seed + k, step=0.06 * s), "foliage", z + 0.01 * k, cast, "olive", haze, cx=cx, cy=cy, r=r, leaf=0.1 * s))


def copyhouse(els, cx, base, z, haze):
    """Dar an-Naskh (docs/WORLD_DESIGN.md): the one building that breaks the town's language on purpose: symmetrical,
    buttressed like a scriptorium, identical blind arcades, pale and cold under a steep slate roof with two brass flues;
    nothing grows on it, no lamp, the gate chained, one high shutter open and dark. Returns the shutter's centre."""
    W, Hw = 8.6, 4.6
    x0, x1 = cx - W / 2, cx + W / 2
    col = "copyhouse"
    els.append(El(np.array([[x1, base], [x1 + 0.7, base + 0.45], [x1 + 0.7, base + Hw + 0.45], [x1, base + Hw]]), "side", z - 0.02, 0, col, haze, var=0.02))
    els.append(El(rect(x0, base, x1, base + Hw), "flat", z, 1.6, col, haze, var=0.025, grime=0.8, stroke=(0.5, 6.0)))
    # identical blind arcades: shallow recesses, so only their heads hold a sliver of shadow
    n = 7
    bay = W / n
    for i in range(n):
        ax = x0 + bay * (i + 0.5)
        els.append(El(arch(ax, base + 0.9, bay * 0.56, base + 3.3, "pointed"), "flat", z + 0.01, 0.0, "#c4c7cf", haze,
                      depth=0.22, var=0.02))
    # buttresses, proud of the wall, each throwing the same shadow
    for i in range(n + 1):
        bx = x0 + bay * i
        els.append(El(np.array([[bx - 0.2, base], [bx + 0.2, base], [bx + 0.16, base + Hw - 0.4], [bx - 0.12, base + Hw - 0.1]]),
                      "flat", z + 0.05, 0.38, col, haze, var=0.02, penumbra=0.02))
        els.append(El(np.array([[bx + 0.2, base], [bx + 0.34, base + 0.1], [bx + 0.3, base + Hw - 0.3], [bx + 0.16, base + Hw - 0.4]]),
                      "side", z + 0.045, 0.0, col, haze, var=0.02))
    # the chained gate
    els.append(El(arch(cx, base, 1.5, base + 1.7, "pointed"), "opening", z + 0.06, 0, "#2c2633", haze))
    for k in range(7):
        t = k / 6
        yy = base + 1.25 - 0.28 * math.sin(t * math.pi)
        xx = cx - 0.62 + 1.24 * t
        els.append(El(rect(xx - 0.06, yy - 0.04, xx + 0.06, yy + 0.04), "flat", z + 0.07, 0.05, "brass", haze))
    # steep slate roof, its gable, and the high shutter
    top = base + Hw
    roof = np.array([[x0 - 0.35, top], [x1 + 0.35, top], [x1 - 1.2, top + 3.0], [x0 + 1.2, top + 3.0]])
    els.append(El(roof, "roof", z + 0.02, 0.6, "slate", haze, courses=0.22, n=(0.0, 0.55, 0.83)))
    els.append(El(np.array([[x1 + 0.35, top], [x1 + 1.0, top + 0.45], [x1 - 0.6, top + 3.2], [x1 - 1.2, top + 3.0]]), "side", z + 0.015, 0, "slate", haze))
    gx = cx
    gable = np.array([[gx - 1.15, top + 0.2], [gx + 1.15, top + 0.2], [gx + 1.15, top + 2.1], [gx, top + 3.05], [gx - 1.15, top + 2.1]])
    els.append(El(gable, "flat", z + 0.08, 0.5, col, haze, var=0.02))
    sh_w, sh_h = 0.82, 1.15
    sy = top + 0.85
    els.append(El(rect(gx - sh_w / 2, sy, gx + sh_w / 2, sy + sh_h), "opening", z + 0.09, 0, "#1d1824", haze))
    els.append(El(np.array([[gx + sh_w / 2, sy], [gx + sh_w / 2 + 0.36, sy + 0.12], [gx + sh_w / 2 + 0.36, sy + sh_h + 0.1], [gx + sh_w / 2, sy + sh_h]]),
                  "flat", z + 0.1, 0.12, "slate", haze, n=(0.6, 0, 0.8)))     # the one open shutter leaf
    for fx in (x0 + 1.9, x1 - 1.9):                     # two brass flues
        els.append(El(rect(fx - 0.2, top + 1.0, fx + 0.2, top + 3.9), "cyl", z + 0.03, 0.4, "brass", haze, cx=fx, rx=0.2))
        els.append(El(rect(fx - 0.3, top + 3.9, fx + 0.3, top + 4.12), "cyl", z + 0.035, 0.2, "brass", haze, cx=fx, rx=0.3))
    return (gx, sy + sh_h / 2)


def cliff(els, x0, x1, base, top_fn, z, haze, seed, cast=0.0, scrub=True):
    poly = rough(ridge(x0, x1, base, top_fn, 0.2), 0.12, seed, step=0.25)
    els.append(El(poly, "cliff", z, cast, "cliff_a", haze, seed=seed, strata=0.6, var=0.07, stroke=(0.6, 6.0)))
    if scrub:
        rng = np.random.default_rng(seed)
        for xx in np.arange(x0 + 0.5, x1 - 0.5, 0.9):
            if rng.random() < 0.45:
                yy = float(top_fn(np.array([xx]))[0])
                r = rng.uniform(0.18, 0.4)
                t = np.linspace(0, 2 * math.pi, 18, endpoint=False)
                els.append(El(rough(np.c_[xx + r * 1.4 * np.cos(t), yy + r * 0.55 * np.sin(t)], r * 0.25, seed + int(xx * 7), 0.05),
                              "foliage", z + 0.01, 0.15, "scrub", haze, cx=xx, cy=yy, r=r, leaf=0.08))


def scene_far():
    """Plane 2: the citadel cliffs. Far ridges dissolving in dusty amber haze, ochre cliffs in strata, a hill town on
    their plateau, and the Copyhouse alone on its crag (12-18 % scroll, heavy haze, loose edges)."""
    els = []
    X0, X1 = -9.0, 62.0
    # far ranges, hazier the farther
    els.append(El(rough(ridge(X0, X1, 4.0, lambda x: 18.9 + 1.7 * line(x, 1, 11.0) + 0.6 * line(x, 2, 3.0)), 0.06, 1), "flat", -9, 0, "#a9a3b8", 0.62,
                  n=(0.0, 0.3, 0.95), var=0.03))
    els.append(El(rough(ridge(X0, X1, 4.0, lambda x: 17.0 + 1.3 * line(x, 3, 8.0) + 0.5 * line(x, 4, 2.2)), 0.08, 3), "cliff", -8, 0.0, "cliff_c", 0.5,
                  seed=3, strata=0.9, var=0.04))
    # the plateau hill town, west and east of the Copyhouse crag
    plateau = lambda x: 15.0 + 0.6 * line(x, 5, 6.0) + 0.25 * line(x, 6, 1.5)
    cliff(els, X0, X1, 4.0, plateau, -6, 0.36, 7)
    rng = np.random.default_rng(11)
    xx = X0 + 0.5
    while xx < X1 - 1:
        if 11.5 < xx < 31.5:
            xx = 31.5; continue
        w = rng.uniform(1.2, 2.6)
        house(els, xx, float(plateau(np.array([xx + w / 2]))[0]) - 0.2, w, int(rng.integers(1, 3)), rng, -5.5 + rng.uniform(0, 0.4), 0.32,
              depth=0.6, cast=0.35, sh=1.5)
        if rng.random() < 0.2:
            cypress(els, xx + w + 0.2, float(plateau(np.array([xx + w]))[0]) - 0.1, rng.uniform(1.4, 2.3), -5.0, 0.32, cast=0.3)
        xx += w + rng.uniform(0.0, 0.9)
    # the Copyhouse crag: higher, nearer, nothing growing on its top
    crag = lambda x: np.where((x > 15.8) & (x < 27.3), 15.45 + 0.04 * line(x, 9, 2.0),
                              15.45 - 2.6 * smooth(0, 1, np.minimum(np.abs(x - 21.56) - 5.7, 4.5) / 4.5) + 0.5 * line(x, 10, 2.0))
    cliff(els, 11.0, 32.5, 4.0, crag, -3.0, 0.14, 13, scrub=False)
    window = copyhouse(els, 21.56, 15.4, -2.5, 0.12)
    # nearer rim of the plateau: ochre strata, scrub and a few cypresses, the haze thinner
    rim = lambda x: 11.3 + 0.9 * line(x, 15, 5.0) + 0.35 * line(x, 16, 1.2)
    cliff(els, X0, X1, 4.0, rim, -1.0, 0.1, 17)
    for xx in rng.uniform(X0 + 1, X1 - 1, 9):
        cypress(els, float(xx), float(rim(np.array([xx]))[0]) - 0.15, rng.uniform(1.2, 2.2), -0.8, 0.08, cast=0.3)
    return els, (X0, X1, 6.0, 27.5), window


def aqueduct(els, x0, x1, top, foot, z, haze, span=2.4, seed=21):
    """The aqueduct (mid plane): two tiers of arches over the valley; the arches are holes, so the far cliffs show
    through them; a water channel on top where the rooftop runners go."""
    rng = np.random.default_rng(seed)
    deck_h = 0.55
    mid = foot + (top - foot) * 0.48
    body = rough(rect(x0, foot, x1, top), 0.04, seed)
    els.append(El(body, "flat", z, 1.2, "raw_stone", haze, seed=seed, grime=2.5, var=0.07, stroke=(1.0, 4.0)))
    els.append(El(rough(rect(x0 - 0.15, top - deck_h, x1 + 0.15, top), 0.03, seed + 1), "flat", z + 0.02, 0.25, "raw_stone", haze, n=(0, 0.25, 0.96)))
    els.append(El(rect(x0 - 0.15, top - deck_h - 0.08, x1 + 0.15, top - deck_h), "flat", z + 0.03, 0.12, "ochre_plaster", haze, n=(0, -0.5, 0.86)))
    n = max(1, int((x1 - x0) / span))
    s = (x1 - x0) / n
    for i in range(n):
        ax = x0 + s * (i + 0.5)
        w1 = s * 0.62
        els.append(El(arch(ax, foot - 0.1, w1, mid - w1 * 0.55, "round"), "cut", z + 0.01))
        # the upper tier: two small arches per span
        for j in (-1, 1):
            bx = ax + j * s * 0.25
            w2 = s * 0.3
            els.append(El(arch(bx, mid + 0.25, w2, top - deck_h - 0.25 - w2 * 0.55, "round"), "cut", z + 0.01))
        # soffit shadows inside the big arch: the sun-side jamb lit, the other in shade
        els.append(El(rect(ax - w1 / 2, foot, ax - w1 / 2 + 0.12, mid - w1 * 0.55), "side", z + 0.012, 0, "raw_stone", haze))
    for i in range(n + 1):                              # pier buttresses with their shadows
        px = x0 + s * i
        els.append(El(rect(px - 0.16, foot, px + 0.16, mid + 0.1), "flat", z + 0.03, 0.3, "raw_stone", haze, seed=seed + i, grime=2.0))
    for k in range(int((x1 - x0) / 1.2)):              # tufts on the channel
        if rng.random() < 0.35:
            tx = x0 + 0.4 + k * 1.2 + rng.uniform(0, 0.5)
            t = np.linspace(0, 2 * math.pi, 14, endpoint=False)
            els.append(El(rough(np.c_[tx + 0.35 * np.cos(t), top + 0.08 + 0.18 * np.sin(t)], 0.06, k, 0.05), "foliage", z + 0.04, 0.2, "olive", haze,
                          cx=tx, cy=top, r=0.3, leaf=0.06))
    return top


def glasshouse(els, x, y, w, z, haze):
    """A hanji glasshouse: a barrel vault of mulberry paper and glass panes, Saba's dye plants inside, lit through."""
    h = w * 0.42
    els.append(El(rect(x, y, x + w, y + 0.5), "flat", z, 0.4, "raw_stone", haze))
    vault = half_ellipse(x + w / 2, y + 0.5, w / 2, h, 40)
    els.append(El(vault, "glow", z + 0.01, 0.5, "paper", haze))
    for k in range(1, 8):
        px = x + w * k / 8
        dy = h * math.sqrt(max(0.0, 1 - ((px - x - w / 2) / (w / 2)) ** 2))
        els.append(El(rect(px - 0.025, y + 0.5, px + 0.025, y + 0.5 + dy), "flat", z + 0.02, 0, "timber", haze))
    for k in range(1, 3):
        yy = y + 0.5 + h * k / 3
        hw = (w / 2) * math.sqrt(max(0.0, 1 - (k / 3) ** 2))
        els.append(El(rect(x + w / 2 - hw, yy - 0.02, x + w / 2 + hw, yy + 0.02), "flat", z + 0.02, 0, "timber", haze))
    for k in range(5):                                  # dye plants seen through the paper
        px = x + 0.4 + k * (w - 0.8) / 4
        els.append(El(half_ellipse(px, y + 0.5, 0.28, 0.35 + 0.1 * (k % 2)), "flat", z + 0.015, 0, "olive", haze, alpha=0.35))


def asbad(els, x, y, n, z, haze, seed=31):
    """The Asbad: a row of Persian vertical-axis windmills, tall clay walls with the vanes standing in their slots."""
    rng = np.random.default_rng(seed)
    for i in range(n):
        bx = x + i * 1.55
        h = rng.uniform(3.6, 4.4)
        els.append(El(rough(rect(bx, y, bx + 0.38, y + h), 0.03, seed + i), "flat", z, 0.6, "raw_stone", haze, grime=2.0, seed=seed + i))
        els.append(El(rect(bx + 0.38, y + h * 0.18, bx + 1.5, y + h * 0.92), "opening", z - 0.05, 0, "#4a3a3c", haze))
        for k in range(5):                              # vanes, a slat each, caught at different angles
            vx = bx + 0.48 + k * 0.21
            ww = 0.05 + 0.07 * abs(math.sin(k * 1.3 + i))
            els.append(El(rect(vx, y + h * 0.2, vx + ww, y + h * 0.9), "flat", z - 0.03, 0, "timber", haze, n=(math.sin(k + i), 0, 0.9)))
        els.append(El(rect(bx - 0.05, y + h * 0.92, bx + 1.6, y + h * 0.98), "flat", z + 0.01, 0.3, "timber", haze, n=(0, 0.4, 0.9)))
    els.append(El(rect(x + n * 1.55 - 0.05, y, x + n * 1.55 + 0.35, y + 4.2), "flat", z, 0.6, "raw_stone", haze))


def scene_mid():
    """Plane 3: the upper town on its cliff (35-45 % scroll): the aqueduct striding across the valley, domes, wind-
    catchers, hanji glasshouses, the Asbad's windmills, drying lines, cypresses and olives; lavender shade, misty base."""
    els = []
    X0, X1 = -9.0, 110.0
    rng = np.random.default_rng(41)
    # the cliff the upper town stands on, with a valley gap where the gorge is (the play plane's bridge at 30-46 m
    # sits in front of mid x ~ 55-85 for most of its crossing, see the parallax maths in scene notes)
    def top(x):
        t = 2.0 + 0.5 * line(x, 43, 7.0) + 0.2 * line(x, 44, 1.6)
        return t
    cliff(els, X0, X1, -4.0, top, -4.0, 0.0, 45)
    # back row of the town (lower, hazier), then the aqueduct, then the front row
    xx = X0
    while xx < X1:
        w = rng.uniform(1.6, 3.4)
        g = float(top(np.array([xx + w / 2]))[0])
        house(els, xx, g + 1.4, w, int(rng.integers(1, 3)), rng, -3.6, 0.22, depth=0.7, cast=0.5)
        xx += w + rng.uniform(-0.3, 0.6)
    aqueduct(els, 6.0, 41.0, 8.4, 2.0, -3.0, 0.08)
    aqueduct(els, 52.0, 78.0, 8.0, 2.0, -3.0, 0.08, seed=23)
    ledges = [(6.2, 40.8, 8.4), (52.2, 77.8, 8.0)]     # where the rooftop runners go (aqueduct channels, then roofs)
    asbad(els, 84.0, 3.2, 7, -2.9, 0.06)
    for gx in (44.0, 99.0):
        glasshouse(els, gx, 2.6, 5.0, -2.7, 0.04)
    xx = X0 + 0.3
    while xx < X1 - 1:
        if 43.5 < xx < 49.5 or 98.5 < xx < 104.5:       # room for the glasshouses
            xx += 6.0; continue
        w = rng.uniform(1.8, 3.8)
        g = float(top(np.array([xx + w / 2]))[0])
        h = house(els, xx, g - 0.1, w, int(rng.choice([1, 1, 2, 2, 3])), rng, -2.0 + rng.uniform(0, 0.3), 0.0, depth=0.9, cast=0.7, sh=1.9)
        if w > 2.2 and not any(a <= xx + w / 2 <= b for a, b, _ in ledges[:2]):
            ledges.append((xx + 0.25, xx + w - 0.35, g - 0.1 + h))
        if rng.random() < 0.18:
            cypress(els, xx + w + 0.25, g - 0.1, rng.uniform(2.6, 4.2), -1.8, 0.0, cast=0.5)
        elif rng.random() < 0.12:
            olive(els, xx + w + 0.6, g - 0.1, rng.uniform(0.9, 1.3), -1.7, 0.0, seed=int(xx * 10))
        xx += w + rng.uniform(0.0, 0.7)
    return els, (X0, X1, -4.0, 17.5), sorted(ledges)


def bough(els, x, ytop, ybot, lean, seed, z=0.0):
    """An olive bough hanging into the top of the frame: a tapered branch from far above the frame down to a spray of
    leaf clusters, so no camera height ever shows where it starts."""
    rng = np.random.default_rng(seed)
    n = 24
    t = np.linspace(0, 1, n)
    xs = x + lean * t ** 1.6; ys = ytop + (ybot - ytop) * t
    w = 0.16 * (1 - t) + 0.03
    left = np.c_[xs - w, ys]; right = np.c_[xs + w, ys]
    els.append(El(rough(np.r_[left, right[::-1]], 0.02, seed, 0.1), "flat", z, 0.0, "timber", 0.0, n=(0, 0.2, 0.98)))
    for k in range(9):                                  # leaf clusters along the lower half
        u = rng.uniform(0.45, 1.0)
        cx = x + lean * u ** 1.6 + rng.uniform(-0.6, 0.6); cy = ytop + (ybot - ytop) * u + rng.uniform(-0.2, 0.25)
        r = rng.uniform(0.28, 0.55)
        tt = np.linspace(0, 2 * math.pi, 26, endpoint=False)
        els.append(El(rough(np.c_[cx + r * 1.3 * np.cos(tt), cy + r * 0.7 * np.sin(tt)], r * 0.25, seed + k, 0.05), "foliage", z + 0.01 * k, 0.0,
                      "olive", 0.0, cx=cx, cy=cy, r=r, leaf=0.08))


def scene_fore():
    """Plane 6: dark, pre-blurred framing at the screen's edges (118 % scroll), never over play: olive boughs and the
    corners of stone arches hanging into the top of the frame from far above it, rounded rubble and plant clumps along
    the bottom, below the walking line. Placed per district at x = 1.18 * (where the camera stands), at heights from
    the walkway there."""
    els = []
    rng = np.random.default_rng(61)
    k = 1.18
    for cx in [2.0, 9.0, 15.5, 21.0, 27.0, 34.0, 41.0, 49.5, 56.0, 62.0, 69.0, 75.0, 82.0, 89.0, 95.5, 101.0]:
        g = ground_at(cx)
        fx = cx * k + rng.uniform(-2.0, 2.0)
        kind = rng.choice([0, 0, 1, 2, 2])
        if kind == 0:
            bough(els, fx, g + 15.0, g + 6.9 + rng.uniform(0, 0.5), rng.uniform(-1.5, 1.5), int(cx * 3))
        elif kind == 1:   # an arch corner: the spandrel above its curve, reaching far above the frame
            x0 = fx - 1.4
            corner = np.array([[x0, g + 6.5], [x0 + 0.7, g + 6.5], [x0 + 0.7, g + 6.1], [x0 + 3.2, g + 6.1], [x0 + 3.2, g + 15.0], [x0, g + 15.0]])
            els.append(El(rough(corner, 0.06, int(cx)), "flat", 0.0, 0.0, "raw_stone", 0.0))
            els.append(El(arch(x0 + 2.1, g + 4.2, 2.8, g + 6.2, "pointed"), "cut", 0.01))   # only the curve shows at the top
        # the bottom edge: rounded rubble and plant clumps, never above the walkway's lip
        for j in range(int(rng.integers(2, 5))):
            tx = fx + rng.uniform(-3.0, 3.0); r = rng.uniform(0.35, 0.7)
            tt = np.linspace(0, 2 * math.pi, 22, endpoint=False)
            top = g - 0.35 - rng.uniform(0.0, 0.4)
            if rng.random() < 0.35:
                els.append(El(rough(np.c_[tx + r * 1.2 * np.cos(tt), top - r * 0.6 + r * 0.6 * np.sin(tt)], r * 0.12, j + int(cx), 0.06),
                              "flat", 0.0, 0.0, "raw_stone", 0.0, n=(0, 0.5, 0.86)))
            else:
                els.append(El(rough(np.c_[tx + r * np.cos(tt), top - r * 0.75 + r * 0.75 * np.sin(tt)], r * 0.3, j + int(cx), 0.05), "foliage", 0.02, 0.0,
                              "olive", 0.0, cx=tx, cy=top - r * 0.5, r=r, leaf=0.08))
    return els, (-2.0, 128.0, -9.0, 19.5)


# ------------------------------------------------------------------------------------------------------- the sky

def paint_sky(W=2048, H=1152):
    """Plane 1: cerulean overhead into warm apricot at the horizon, soft cloud strata, the sun's glow in the upper
    left (85-95 % lightness, never busier than the cliffs)."""
    y = np.linspace(0, 1, H)[:, None, None]; x = np.linspace(0, 1, W)[None, :, None]
    top, midc, low = hexc(LB["sky"]["top"]), hexc(LB["sky"]["mid"]), hexc(LB["sky"]["low"])
    col = np.where(y < 0.55, mix(top, midc, smooth(0, 1, y / 0.55)), mix(midc, low, smooth(0, 1, (y - 0.55) / 0.45)))
    col = np.broadcast_to(col, (H, W, 3)).copy()
    glow = np.exp(-(((x - 0.12) / 0.45) ** 2 + ((y - 0.05) / 0.5) ** 2))[..., 0]
    col = mix(col, hexc(LB["sky"]["glow"]), (0.55 * glow)[..., None])
    X, Y = np.meshgrid(np.linspace(0, 40, W), np.linspace(0, 22, H))
    strata = fbm(X * 0.25, Y * 1.4, 81, 5)
    band = np.exp(-(((Y / 22) - 0.62) / 0.16) ** 2) + 0.6 * np.exp(-(((Y / 22) - 0.32) / 0.1) ** 2)
    cloud = np.clip((strata * 0.5 + 0.5 - 0.48) * 4.0, 0, 1) * band
    cloud = cv2.GaussianBlur(cloud.astype(np.float32), (0, 0), 6)
    under = np.clip(cloud - np.roll(cloud, -18, 0), 0, 1)
    col = mix(col, lin([1.0, 0.95, 0.86]), (0.75 * cloud)[..., None])
    col = mix(col, lin([0.80, 0.74, 0.84]), (0.45 * under)[..., None])
    col *= (1 + 0.012 * fbm(X * 3, Y * 3, 82, 3))[..., None]
    Image.fromarray((srgb(col) * 255 + 0.5).astype(np.uint8), "RGB").save(DST / "sky.png", optimize=True)
    print("sky", W, H)


def paint_lut(N=32):
    """The colour script as a URP Color Lookup strip (N*N x N: red within a slice, blue across slices, green up):
    shadows lean indigo-violet, highlights golden ochre, a soft S through the mids (lighting bible)."""
    r = np.linspace(0, 1, N)
    R, G, B = np.meshgrid(r, r, r, indexing="xy")      # R varies along x, G along y, B per slice
    c = np.stack([R, G, B], -1)
    l = (c * [0.2126, 0.7152, 0.0722]).sum(-1, keepdims=True)
    shadow, high = (1 - l) ** 2, l ** 2
    c = c + shadow * (np.array([0.42, 0.40, 0.62]) - 0.47) * 0.16 + high * (np.array([1.0, 0.86, 0.64]) - 0.83) * 0.14
    c = c + 0.05 * (c - 0.5) * (1 - np.abs(2 * c - 1))
    c = np.clip(c, 0, 1)
    strip = np.zeros((N, N * N, 3))
    for b in range(N):
        strip[:, b * N:(b + 1) * N] = c[:, :, b][::-1]   # PNG rows run top-down; texture v runs bottom-up
    (DST / "fx").mkdir(parents=True, exist_ok=True)
    Image.fromarray((strip * 255 + 0.5).astype(np.uint8), "RGB").save(DST / "fx/grade_lut.png")
    print("lut", N)


# -------------------------------------------------------------------------------------------------------- output

PLANES = {
    "far": dict(scene=scene_far, factor=1 - LB["planes"]["far"]["scroll"], soften=0.9, rim=0.18),
    "mid": dict(scene=scene_mid, factor=1 - LB["planes"]["mid"]["scroll"], soften=0.5, rim=0.24),
    "fore": dict(scene=scene_fore, factor=1 - LB["planes"]["fore"]["scroll"], soften=0.0, rim=0.0),
}


def paint_plane(name, only=None):
    cfg = PLANES[name]
    res = cfg["scene"]()
    els, (X0, X1, Y0, Y1) = res[0], res[1]
    ppm = LB["planes"][name]["ppm"]
    size = TILE / ppm
    out = DST / name
    out.mkdir(parents=True, exist_ok=True)
    tiles = []
    nx, ny = math.ceil((X1 - X0) / size), math.ceil((Y1 - Y0) / size)
    for j in range(ny):
        for i in range(nx):
            idx = j * nx + i
            tx, ty = X0 + i * size, Y0 + j * size
            if only is not None and idx not in only:
                continue
            m = MARGIN / ppm
            cv = Canvas(tx - m, ty - m, size + 2 * m, size + 2 * m, ppm)
            for el in els:
                cv.draw(el)
            if cv.a.max() < 0.02:
                continue
            cv.finish(cfg["soften"], cfg["rim"])
            if name == "fore":                           # the lens: pre-blurred (premultiplied, before the crop: no seams)
                sg = 0.05 * ppm
                pm = cv2.GaussianBlur((cv.col * cv.a[..., None]).astype(np.float32), (0, 0), sg)
                cv.a = cv2.GaussianBlur(cv.a.astype(np.float32), (0, 0), sg)
                cv.col = pm / np.maximum(cv.a[..., None], 1e-4)
            rgba, sun = cv.images(MARGIN)
            if rgba[..., 3].max() < 8:
                continue
            fn = f"{name}_{idx:03d}"
            Image.fromarray(rgba, "RGBA").save(out / f"{fn}.png", optimize=True)
            Image.fromarray(sun, "L").save(out / f"{fn}_m.png", optimize=True)
            tiles.append({"file": f"{name}/{fn}.png", "mask": f"{name}/{fn}_m.png", "x": tx, "y": ty, "size_m": size})
            print(name, idx, f"({tx:.1f},{ty:.1f})", flush=True)
    entry = {"parallax": cfg["factor"], "ppm": ppm, "painted2d": True, "bounds": [X0, X1, Y0, Y1], "tiles": tiles}
    if name == "far":
        entry["copyhouse_window"] = list(res[2])
    if name == "mid":
        entry["ledges"] = [list(v) for v in res[2]]
    return entry


def write_art_json(entries):
    p = DST / "world_art.json"
    art = json.loads(p.read_text()) if p.exists() else {"ppm": 192, "layers": {}, "props": []}
    for name, e in entries.items():
        old = art["layers"].get(name)
        if old and e.get("partial"):
            continue
        art["layers"][name] = e
    p.write_text(json.dumps(art, indent=1))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("planes", nargs="*", default=["sky", "far", "mid", "fore"])
    ap.add_argument("--only", default="", help="tile indices (one plane)")
    a = ap.parse_args()
    only = {int(v) for v in a.only.split(",") if v} or None
    entries = {}
    for name in a.planes:
        if name == "sky":
            paint_sky(); continue
        if name == "lut":
            paint_lut(); continue
        before = {f.name for f in (DST / name).glob(f"{name}_*.png")}
        entries[name] = paint_plane(name, only)
        if only is None:                                 # this tool's own stale tiles (same-named ones keep their GUID)
            keep = {Path(t["file"]).name for t in entries[name]["tiles"]} | {Path(t["mask"]).name for t in entries[name]["tiles"]}
            for fn in before - keep:
                for f in ((DST / name / fn), (DST / name / (fn + ".meta"))):
                    if f.exists():
                        f.unlink()
    if only is None:
        write_art_json(entries)


if __name__ == "__main__":
    main()
