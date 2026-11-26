"""Paint-and-ink compositor: turns render passes into Ochrebound's gouache frames.

    ~/.venvs/ochrebound/bin/python tools/art/paint.py art/build/ishia/passes/run [--out art/build/ishia/frames/run]

For each drawing listed in meta.json it writes NNN.png (straight-alpha RGBA colour) and NNN_n.png
(normal map for URP 2D lights), at half the pass resolution. The look comes from art/spec/style.json and
is identical for every drawing, so frames cannot drift in palette, line weight or texture.
"""
from __future__ import annotations

import argparse
import json
import sys
import zlib
from pathlib import Path

import cv2
import numpy as np
import OpenEXR
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/art"))
import sdf  # noqa: E402

STYLE = json.loads((ROOT / "art/spec/style.json").read_text())


def hex_lin(h):
    h = h.lstrip("#")
    c = np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


def read_exr(path):
    f = OpenEXR.File(str(path))
    out = {}
    for part in f.parts:
        for name, ch in part.channels.items():
            key = name.replace("ViewLayer.", "")
            out[key] = np.asarray(ch.pixels, dtype=np.float32)
    return out


def passes(path):
    raw = read_exr(path)

    def get(prefix):
        if prefix in raw:
            return raw[prefix]
        keys = sorted(k for k in raw if k.startswith(prefix + "."))
        return np.stack([raw[k] for k in keys], -1) if keys else None
    comb = get("Combined")
    P = {
        "alpha": comb[..., 3],
        "albedo": get("Diffuse Color")[..., :3],
        "direct": get("Diffuse Direct")[..., :3],
        "indirect": get("Diffuse Indirect")[..., :3],
        "ao": get("Ambient Occlusion")[..., 0],
        "normal": np.stack([raw["Normal.X"], raw["Normal.Y"], raw["Normal.Z"]], -1),
        "z": raw["Depth.Z"],
        "mat": np.rint(raw["Material Index.X"]).astype(np.int32),
        "obj": np.rint(raw["Object Index.X"]).astype(np.int32),
        "rest": get("rest")[..., :3],
    }
    return P


def lum(c):
    return c[..., 0] * 0.2126 + c[..., 1] * 0.7152 + c[..., 2] * 0.0722


def class_overrides(character):
    """sRGB 0..1 colour overrides for this character's paint classes (style.json class_color)."""
    tab = STYLE.get("class_color", {}).get(character or "", {})
    return {k: [int(v[i:i + 2], 16) / 255 for i in (1, 3, 5)] for k, v in tab.items() if isinstance(v, str) and v.startswith("#")}


def hex_srgb(h):
    return [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]


class Painter:
    def __init__(self, meta, character=None):
        self.meta = meta
        self.classes = character or ""
        self.overrides = class_overrides(character)
        # the meadow (style.json "meadow"): up-facing ground of the listed classes becomes grass, with flowers
        self.meadow = STYLE.get("meadow", {}).get(character or "")
        self.mat_names = {v: k for k, v in meta["materials"].items()}
        self.part_names = {v: k for k, v in meta["parts"].items()}
        self.noise_a = sdf.Noise3(101, STYLE["pigment"]["cell_m"])
        self.noise_b = sdf.Noise3(202, STYLE["pigment"]["grain_m"])
        self.noise_c = sdf.Noise3(303, 0.02)
        self.noise_bx = sdf.Noise3(404, 1.0)     # surface-anchored line boil (x, y) and dry brush: coherent ink
        self.noise_by = sdf.Noise3(505, 1.0)
        self.noise_dry = sdf.Noise3(606, 1.0)
        self.ink = hex_lin(STYLE["ink"]["color"])
        # Painterly revamp (owner's PDF, 22 Nov): world tiles are painted as unlit diffuse with no outlines; the sun's
        # baked n.l and cast shadows go to a mask (R) that the URP 2D sun light reads at runtime
        wp = STYLE.get("world_painterly")
        self.world = wp if (wp and (character or "").startswith("world_")) else None
        self.sun_mask = None

    def flatten(self, albedo, mat):
        """Pull each paint class toward its own median colour in log space: baked shading and grime in a
        generated texture fade, while pattern (embroidery, stitching) keeps part of its contrast."""
        ref = self.meta.get("class_rgb")
        fl = STYLE.get("albedo_flatten")
        if not ref or not fl:
            return albedo
        out = albedo.copy()
        for idx, name in self.mat_names.items():
            if name not in ref:
                continue
            m = mat == idx
            if not m.any():
                continue
            lin = lambda rgb: np.array([c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb], np.float32)
            r = lin(ref[name])
            k = fl.get(name, fl["default"])
            # an override moves the class's median to the new colour and keeps the texture's variation around it
            target = lin(self.overrides[name]) if name in self.overrides else r
            out[m] = target * np.power(np.clip(albedo[m] / np.maximum(r, 1e-4), 0.02, 50.0), k)
        return out

    def grass(self, P, albedo):
        """Up-facing surfaces of the meadow classes take the grass colour (keeping part of the texture's variation),
        so ledges and terrace tops read as meadow and the faces below stay stone."""
        fl = self.meadow
        ids = [i for i, n in self.mat_names.items() if n in fl["classes"]]
        cls = np.isin(P["mat"], ids) & (P["alpha"] > 0.5)
        up = P["normal"][..., 2] > fl.get("up", 0.45)
        m = cls & up
        if fl.get("crest_m"):
            # a grassy crest along the top edge of each rock face: pixels within a ragged depth below the first
            # rock pixel of their column run (the cliffs of the reference wear meadow on their tops)
            run = np.zeros(cls.shape, np.float32); cnt = np.zeros(cls.shape[1], np.float32)
            for r in range(cls.shape[0]):
                cnt = np.where(cls[r], cnt + 1, 0); run[r] = cnt
            depth = fl["crest_m"] * self.meta.get("px_per_m", 384) or 60
            R = np.moveaxis(P["rest"] / np.maximum(P["alpha"], 1e-4)[..., None], -1, 0)
            rag = 0.65 + 0.7 * (0.5 + 0.5 * self.noise_a(R * 0.8))
            m |= cls & (run > 0) & (run < depth * rag)
        if not m.any():
            return albedo, m
        lin = lambda rgb: np.array([c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb], np.float32)
        g = lin(hex_srgb(fl["grass"]))
        var = np.power(np.clip(albedo[m] / np.maximum(albedo[m].mean(axis=0), 1e-4), 0.2, 5.0), fl.get("keep", 0.5))
        out = albedo.copy()
        out[m] = g * var.mean(axis=-1, keepdims=True)
        return out, m

    @staticmethod
    def despeck(alpha):
        """Cleanup pass: erase detached islands smaller than STYLE['despeck_px'] (final pixels) — thin cords
        and tassels that pose into floating dots. The body is always one large island and is never touched."""
        min_px = STYLE.get("despeck_px", 0)
        if not min_px:
            return alpha
        n, lab, stats, _ = cv2.connectedComponentsWithStats((alpha > 0.35).astype(np.uint8), connectivity=8)
        if n <= 2:
            return alpha
        keep = np.zeros(n, bool)
        keep[1:] = stats[1:, cv2.CC_STAT_AREA] >= min_px
        keep[1 + np.argmax(stats[1:, cv2.CC_STAT_AREA])] = True
        grow = cv2.dilate((keep[lab] & (lab > 0)).astype(np.uint8), np.ones((5, 5), np.uint8))
        return alpha * grow

    def shadow_tints(self, mat):
        tab = STYLE["shadow_tint"]
        if getattr(self, "classes", "").startswith("world_") and "world_shadow_tint" in STYLE:
            tab = {**tab, **STYLE["world_shadow_tint"]}      # the town's shadows are sky blue, never grey (Meadow Light)
        out = np.zeros(mat.shape + (3,), np.float32)
        out[:] = tab["default"]
        for idx, name in self.mat_names.items():
            if name in tab:
                out[mat == idx] = tab[name]
        return out

    @staticmethod
    def settle_light(light, obj, inside, sigma=2.2):
        """The render's light pass, smoothed within each painted part only (normalised convolution per object id): the
        path tracer's grain sits right at the hard tone bands' thresholds, so a still surface's band edges and highlight
        specks flipped from drawing to drawing (the scarf's red folds boiled: 15.5 levels mean change between idle
        drawings against 4.5 on the tunic, 26 Nov 2026). Shapes and real shadow edges stay; only the grain goes."""
        out = light.copy()
        for i in np.unique(obj[inside]):
            m = (inside & (obj == i)).astype(np.float32)
            if m.sum() < 4:
                continue
            num = cv2.GaussianBlur(light * m, (0, 0), sigma)
            den = cv2.GaussianBlur(m, (0, 0), sigma)
            sel = m > 0
            out[sel] = (num[sel] / np.maximum(den[sel], 1e-4))
        return out

    def edges(self, P, inside):
        """Edge maps (1-pixel, at pass resolution) and per-pixel line widths."""
        st = STYLE["ink"]
        H, W = inside.shape
        obj, z, n = P["obj"], P["z"], P["normal"]
        no_line = {i for i, nme in self.part_names.items() if nme in STYLE["no_line_parts"]}
        no_crease = [i for i, nme in self.part_names.items() if nme in STYLE.get("no_crease_parts", [])]
        thin = {i: STYLE["thin_line_parts"][nme] for i, nme in self.part_names.items()
                if nme in STYLE["thin_line_parts"]}
        sil = np.zeros((H, W), bool)
        part = np.zeros((H, W), bool)
        deep = np.zeros((H, W), bool)
        crease = np.zeros((H, W), bool)
        width_scale = np.ones((H, W), np.float32)
        cos_lim = np.cos(np.radians(st["crease_deg"]))
        for dy, dx in ((0, 1), (1, 0), (1, 1), (1, -1)):
            a_in = inside
            b_in = np.roll(np.roll(inside, -dy, 0), -dx, 1)
            sil |= a_in & ~b_in
            sil |= ~a_in & b_in & False
            both = a_in & b_in
            ob = np.roll(np.roll(obj, -dy, 0), -dx, 1)
            zb = np.roll(np.roll(z, -dy, 0), -dx, 1)
            nb = np.roll(np.roll(n, -dy, 0), -dx, 1)
            decal = np.isin(obj, list(no_line)) | np.isin(ob, list(no_line))
            diff_obj = both & (obj != ob) & ~decal
            # draw the boundary on the nearer side so lines sit on the occluding shape
            nearer_a = z <= zb
            part |= diff_obj & nearer_a
            part |= np.roll(np.roll(diff_obj & ~nearer_a, dy, 0), dx, 1)
            same = both & (obj == ob) & ~decal
            dz = np.abs(z - zb)
            jump = same & (dz > st["depth_m"])
            deep |= jump & nearer_a
            deep |= np.roll(np.roll(jump & ~nearer_a, dy, 0), dx, 1)
            dot = (n * nb).sum(-1)
            crease |= same & (dot < cos_lim) & ~jump & ~np.isin(obj, no_crease)
        # silhouette from the other side too
        for dy, dx in ((0, -1), (-1, 0), (-1, -1), (-1, 1)):
            b_in = np.roll(np.roll(inside, -dy, 0), -dx, 1)
            sil |= inside & ~b_in
        for idx, s in thin.items():
            width_scale[obj == idx] = s
        return sil, part, deep, crease, width_scale

    def paint_world(self, P, seed):
        """Unlit-diffuse world paint: albedo with pigment, granulation, occlusion and a soft wash at silhouettes, no
        ink; the sun term (direct light over the full-sun reference, banded like gouache, cast shadows included) is
        kept in self.sun_mask for the runtime light."""
        wp = self.world
        alpha = P["alpha"]
        inside = alpha > 0.5
        a = np.maximum(alpha, 1e-4)[..., None]
        albedo = self.flatten(P["albedo"] / a, P["mat"])
        rest = P["rest"] / a
        R = np.moveaxis(rest, -1, 0)
        grass = None
        if self.meadow:
            albedo, grass = self.grass(P, albedo)
            if grass.any():
                cl = self.noise_a(R * self.meadow.get("clump_scale", 0.35))
                albedo[grass] *= (1 + self.meadow.get("clump", 0.22) * cl[grass])[..., None]
        brush = self.noise_c(R * 1.0)
        d = lum(P["direct"]) / np.maximum(alpha, 1e-4) / wp["direct_ref"] + wp.get("jitter", 0.05) * brush
        b0, b1 = wp["band"]
        sun = smooth(b0, b1, d) * (0.82 + 0.18 * smooth(0.3, 0.65, d))
        col = albedo.copy()
        ao = smooth(0.15, 0.95, P["ao"] / np.maximum(alpha, 1e-4))
        col *= (wp["ao_floor"] + (1 - wp["ao_floor"]) * ao)[..., None]
        up = np.clip(P["normal"][..., 2], 0, 1)             # sky light on what faces up keeps the shade from going dead
        col *= (1 + wp.get("sky_lift", 0.08) * up)[..., None]
        pg = STYLE["pigment"]
        vn = self.noise_a(R); gr = self.noise_b(R)
        col *= (1 + pg["value_noise"] * vn + pg["granulation"] * gr * (0.5 + (1 - sun)))[..., None]
        if grass is not None and grass.any():
            fl = self.meadow
            f = self.noise_b(R * fl.get("flower_scale", 1.6))
            dots = ndimage.binary_dilation(grass & (f > fl.get("flower_cut", 0.62)), iterations=fl.get("flower_px", 2)) & grass
            col = np.where(dots[..., None], hex_lin(fl.get("flower", "#f4f3ee")), col)
        obj = P["obj"]
        bd = np.zeros_like(inside)
        for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            bd |= inside & ~np.roll(np.roll(inside, dy, 0), dx, 1)
        dist = ndimage.distance_transform_edt(~bd)
        we = STYLE["wash_edge"]
        col *= (1 - wp.get("wash", 0.5) * we["darken"] * np.clip(1 - dist / (we["px"] * 2), 0, 1))[..., None]
        col = np.where(inside[..., None], col, albedo)
        self.cover = np.zeros(alpha.shape, np.float32)
        self.sun_mask = np.where(inside, sun, 1.0).astype(np.float32)
        n = P["normal"]
        ncam = np.stack([n[..., 0], n[..., 2], -n[..., 1]], -1)
        ncam[~inside] = (0, 0, 1)
        return col, alpha, ncam

    def paint(self, P, seed):
        if self.world:
            return self.paint_world(P, seed)
        st, tn = STYLE, STYLE["tones"]
        alpha = P["alpha"]
        inside = alpha > 0.5
        a = np.maximum(alpha, 1e-4)[..., None]
        albedo = P["albedo"] / a
        albedo = self.flatten(albedo, P["mat"])
        grass = None
        light = (lum(P["direct"]) + 0.65 * lum(P["indirect"])) / np.maximum(alpha, 1e-4) / st["light_ref"]
        if st["ink"].get("coherent", False):
            light = self.settle_light(light, P["obj"], inside)
        rest = P["rest"] / a
        R = np.moveaxis(rest, -1, 0)
        brush = self.noise_c(R * 1.0)
        if self.meadow:
            albedo, grass = self.grass(P, albedo)
            if grass.any():         # clumps: light and dark patches of grass, stuck to the surface
                cl = self.noise_a(R * self.meadow.get("clump_scale", 0.35))
                albedo[grass] *= (1 + self.meadow.get("clump", 0.22) * cl[grass])[..., None]
        l = light + st["tones"]["brush_jitter"] * brush
        sh_t = self.shadow_tints(P["mat"])
        lit = albedo * np.array(st["sun_tint"])
        mid = albedo * tn["mid_value"]
        shade = albedo * sh_t
        w_mid = smooth(tn["shadow_at"] - tn["softness"], tn["shadow_at"] + tn["softness"], l)[..., None]
        w_lit = smooth(tn["light_at"] - tn["softness"], tn["light_at"] + tn["softness"], l)[..., None]
        col = shade * (1 - w_mid) + mid * w_mid
        col = col * (1 - w_lit) + lit * w_lit
        hi = smooth(tn["highlight_at"] - 0.03, tn["highlight_at"] + 0.03, l)[..., None]
        col = col * (1 + tn["highlight_lift"] * hi)
        ao = smooth(0.15, 0.95, P["ao"] / np.maximum(alpha, 1e-4))
        col *= (st["ao_floor"] + (1 - st["ao_floor"]) * ao)[..., None]
        # unlit decals keep their exact paint (eyes, freckles, lid lines)
        unlit = np.isin(P["obj"], [i for i, n in self.part_names.items() if n in STYLE["unlit_parts"]])
        col[unlit] = albedo[unlit]
        # pigment: value noise and granulation, stuck to the surface through rest positions
        pg = st["pigment"]
        vn = self.noise_a(R)
        gr = self.noise_b(R)
        shadowness = 1 - w_mid[..., 0]
        col *= (1 + pg["value_noise"] * vn + pg["granulation"] * gr * (0.5 + shadowness))[..., None]
        if grass is not None and grass.any():
            # flowers in the grass: sparse dots stuck to the surface (rest positions), white and a few pale yellow
            fl = self.meadow
            f = self.noise_b(R * fl.get("flower_scale", 1.6))
            dots = ndimage.binary_dilation(grass & (f > fl.get("flower_cut", 0.62)), iterations=fl.get("flower_px", 2)) & grass
            yellow = dots & (self.noise_a(R * 3.0) > 0.45)
            wcol = np.array([c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in hex_srgb(fl.get("flower", "#f4f3ee"))], np.float32)
            ycol = np.array([c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in hex_srgb(fl.get("flower_yellow", "#f2e2a0"))], np.float32)
            lit_f = np.clip(0.55 + 0.45 * w_mid[..., 0], 0, 1)[..., None]
            col = np.where(dots[..., None], wcol * lit_f, col)
            col = np.where(yellow[..., None], ycol * lit_f, col)
        # wash edges: pigment pools at the edge of each painted part
        obj = P["obj"]
        bd = np.zeros_like(inside)
        for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            bd |= inside & (obj != np.roll(np.roll(obj, dy, 0), dx, 1))
        dist = ndimage.distance_transform_edt(~bd)
        we = st["wash_edge"]
        col *= (1 - we["darken"] * np.clip(1 - dist / (we["px"] * 2), 0, 1))[..., None]

        # ink
        ik = st["ink"]
        sil, part, deep, crease, wscale = self.edges(P, inside)
        lightness = np.clip(light, 0, 1.2)
        mod = ik["shadow_boost"] + (ik["light_thin"] - ik["shadow_boost"]) * smooth(0.2, 1.0, lightness)
        width = np.zeros(inside.shape, np.float32)
        width[crease] = ik["crease"]
        width[deep] = ik["depth"]
        width[part] = ik["part"]
        width[sil] = ik["silhouette"]
        width *= mod * wscale * 2.0  # pass resolution is 2x the final frames
        any_edge = width > 0
        d, (iy, ix) = ndimage.distance_transform_edt(~any_edge, return_indices=True)
        wn = width[iy, ix]
        cover = np.clip(wn / 2 - d + 0.5, 0, 1).astype(np.float32)
        H, W = cover.shape
        gx, gy = np.meshgrid(np.arange(W, dtype=np.float32), np.arange(H, dtype=np.float32))
        if ik.get("coherent", False):
            # boil and dry brush STUCK TO THE SURFACE (owner, 26 Nov 2026: the scarf must never jitter at rest; it may
            # only move when the body, the wind or the walk moves it). The line's wobble and its dry-brush breaks are
            # read from noise at the painted surface's REST position (as the pigment is), so a still surface draws the
            # same line in every drawing and a moving one carries its wobble with it: "coherent noise" for line
            # stylisation (Benard, Lagae et al., Coherent Noise for Non-Photorealistic Rendering, SIGGRAPH 2011).
            # Off the body (the outer half of a silhouette line) the nearest body pixel's rest position is used.
            _, (ry, rx) = ndimage.distance_transform_edt(~inside, return_indices=True)
            Rn = R[:, ry, rx]
            mpp = 1.0 / max(1e-6, self.meta.get("px_per_m", 512.0))     # metres per pass pixel
            cm = ik["boil_cell_px"] * 2 * mpp
            fx = (ik["boil_px"] * 2 * 1.6) * self.noise_bx(Rn / cm * self.noise_bx.cell).astype(np.float32)
            fy = (ik["boil_px"] * 2 * 1.6) * self.noise_by(Rn / cm * self.noise_by.cell).astype(np.float32)
            cover = cv2.remap(cover, gx + fx, gy + fy, cv2.INTER_LINEAR)
            dm = 3 * 2 * mpp
            dry = 0.5 + 0.5 * self.noise_dry(Rn / dm * self.noise_dry.cell).astype(np.float32) / 0.6
            cover *= 1 - ik["dry_brush"] * smooth(0.55, 0.85, dry)
        else:
            # boil and dry brush: a little life per drawing, never swimming
            rng = np.random.default_rng(seed)
            cell = ik["boil_cell_px"] * 2
            gh, gw = H // cell + 2, W // cell + 2
            offs = rng.normal(0, ik["boil_px"] * 2, size=(2, gh, gw)).astype(np.float32)
            fx = cv2.resize(offs[0], (W, H), interpolation=cv2.INTER_CUBIC)
            fy = cv2.resize(offs[1], (W, H), interpolation=cv2.INTER_CUBIC)
            cover = cv2.remap(cover, gx + fx, gy + fy, cv2.INTER_LINEAR)
            dry = rng.random((H // 3 + 1, W // 3 + 1)).astype(np.float32)
            dry = cv2.resize(cv2.GaussianBlur(dry, (0, 0), 1.2), (W, H), interpolation=cv2.INTER_LINEAR)
            cover *= 1 - ik["dry_brush"] * smooth(0.55, 0.85, dry)
        out_alpha = np.maximum(alpha, cover * smooth(0.0, 0.5, cover))
        col = np.where(inside[..., None], col, albedo)
        col = col * (1 - cover[..., None]) + self.ink * cover[..., None]
        self.cover = cover.astype(np.float32)   # ink share of each pixel: runtime dyes leave the line alone
        # normals for 2D lights: camera space (x right, y up, z toward camera)
        n = P["normal"]
        ncam = np.stack([n[..., 0], n[..., 2], -n[..., 1]], -1)
        ncam[~inside] = (0, 0, 1)
        return col, out_alpha, ncam

    def finish(self, col, alpha, ncam):
        """Downsample 2x with premultiplied colour; return 8-bit RGBA and normal map."""
        h, w = alpha.shape
        pm = lin_to_srgb(col) * alpha[..., None]
        pm_s = cv2.resize(pm.astype(np.float32), (w // 2, h // 2), interpolation=cv2.INTER_AREA)
        a_s = cv2.resize(alpha.astype(np.float32), (w // 2, h // 2), interpolation=cv2.INTER_AREA)
        rgb = pm_s / np.maximum(a_s, 1e-4)[..., None]
        if self.meta.get("despeck", True):
            a_s = self.despeck(a_s)
        rgba = np.dstack([np.clip(rgb, 0, 1), np.clip(a_s, 0, 1)])
        nm = cv2.resize(ncam.astype(np.float32), (w // 2, h // 2), interpolation=cv2.INTER_AREA)
        nm /= np.linalg.norm(nm, axis=-1, keepdims=True) + 1e-6
        nrgb = np.clip(nm * 0.5 + 0.5, 0, 1)
        return (rgba * 255 + 0.5).astype(np.uint8), (np.dstack([nrgb, np.clip(a_s, 0, 1)]) * 255 + 0.5).astype(np.uint8)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("passes")
    ap.add_argument("--out", default="")
    ap.add_argument("--only", default="")
    ap.add_argument("--classes", default="", help="style.json class_color / meadow key (default: the character folder)")
    a = ap.parse_args()
    src = Path(a.passes)
    meta = json.loads((src / "meta.json").read_text())
    out = Path(a.out) if a.out else src.parent.parent / "frames" / src.name
    out.mkdir(parents=True, exist_ok=True)
    character = src.parents[1].name if len(src.parents) > 1 else None     # art/build/<character>/passes/<clip>
    painter = Painter(meta, a.classes or character)
    only = {int(x) for x in a.only.split(",") if x}
    for k, d in enumerate(meta["drawings"]):
        if only and d["frame"] not in only:
            continue
        exr = src / d["file"]
        if not exr.exists():
            continue
        P = passes(exr)
        col, alpha, ncam = painter.paint(P, seed=zlib.crc32(f"{meta['name']}:{d['frame']}".encode()) & 0xFFFF)
        rgba, nrm = painter.finish(col, alpha, ncam)
        Image.fromarray(rgba, "RGBA").save(out / f"{d['frame']:03d}.png", optimize=True)
        Image.fromarray(nrm, "RGBA").save(out / f"{d['frame']:03d}_n.png", optimize=True)
        if painter.sun_mask is not None:                 # world: the sun term for the runtime light (R)
            sm = painter.sun_mask
            sm = cv2.resize(sm, (sm.shape[1] // 2, sm.shape[0] // 2), interpolation=cv2.INTER_AREA)[:rgba.shape[0], :rgba.shape[1]]
            sm = cv2.GaussianBlur(sm, (0, 0), STYLE["world_painterly"].get("mask_soften", 1.2))   # thin joints go half-tone
            Image.fromarray((np.clip(sm, 0, 1) * 255 + 0.5).astype(np.uint8), "L").save(out / f"{d['frame']:03d}_m.png", optimize=True)
        if meta.get("materials") and not meta.get("despeck") is False:   # characters: class mask for runtime dyes
            # R = paint class id (nearest: ids must stay exact), G = ink coverage (area-averaged like the colour),
            # so the shader dyes only the gouache under the line: c' = c*r + ink*k*(1-r)
            m = P["mat"][::2, ::2][:rgba.shape[0], :rgba.shape[1]]
            m = np.where(rgba[..., 3] > 0, np.clip(m, 0, 255), 0).astype(np.uint8)
            k = cv2.resize(painter.cover, (painter.cover.shape[1] // 2, painter.cover.shape[0] // 2), interpolation=cv2.INTER_AREA)
            k = (np.clip(k[:rgba.shape[0], :rgba.shape[1]], 0, 1) * 255 + 0.5).astype(np.uint8)
            k = np.where(rgba[..., 3] > 0, k, 0).astype(np.uint8)
            Image.fromarray(np.dstack([m, k, np.zeros_like(m)]), "RGB").save(out / f"{d['frame']:03d}_m.png", optimize=True)
        print("painted", meta["name"], d["frame"], flush=True)
    m2 = dict(meta)
    if meta.get("class_rgb") and painter.overrides:                 # the dyes and the QA read the class colour as painted
        m2["class_rgb"] = {**meta["class_rgb"], **painter.overrides}
    m2["res"] = meta["res"] // 2
    m2["px_per_m"] = meta["px_per_m"] / 2
    m2["ground_px"] = meta["ground_px"] / 2
    m2["pivot_px"] = [v / 2 for v in meta["pivot_px"]]
    for d in m2["drawings"]:
        for k, v in list(d.items()):
            if isinstance(v, list) and len(v) == 2 and all(isinstance(x, (int, float)) for x in v):
                d[k] = [x / 2 for x in v]
        d["file"] = f"{d['frame']:03d}.png"
    (out / "meta.json").write_text(json.dumps(m2, indent=1))


if __name__ == "__main__":
    main()
