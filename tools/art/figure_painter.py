"""Paint the Sunlit Margin's background inhabitants as 2D cutout rigs (owner's Painterly 2D Environment Revamp).

    ~/.venvs/ochrebound/bin/python -I tools/art/figure_painter.py

The brief keeps 3D for Ishia, Kai and the doors only; the town's people are pure 2D skeletal figures. Every figure
here shares one skeleton (hips, torso, head, two arms of two bones, two legs of two bones; Runtime/Game/World/
CutoutRig.cs), so townsfolk swap skins, not animation. Parts are painted without outlines, lit from above (so a
figure may face either way under the one sun) with soft form shading, folds and a warm crown light; the colossus is
painted pale and flat, because its haze and backlit rim come from Shaders/GiantHaze.

Output: unity/.../Art/World/actors/<skin>/<part>.png and actors.json (per skin: pixels per metre, each part's bone,
draw order and pivot). Rig space: metres, the figure facing +x, feet at y = 0.
"""
from __future__ import annotations

import json
import math
import sys
import zlib
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import plane_painter as pp  # noqa: E402

DST = pp.DST / "actors"

# the shared skeleton: bone -> (parent, pivot in rig space)
BONES = {
    "hips": (None, (0.0, 0.95)),
    "torso": ("hips", (0.0, 0.97)),
    "head": ("torso", (0.025, 1.43)),
    "arm_far_up": ("torso", (-0.02, 1.37)), "arm_far_lo": ("arm_far_up", (-0.02, 1.08)),
    "arm_near_up": ("torso", (0.02, 1.37)), "arm_near_lo": ("arm_near_up", (0.02, 1.08)),
    "leg_far_up": ("hips", (-0.03, 0.93)), "leg_far_lo": ("leg_far_up", (-0.03, 0.49)),
    "leg_near_up": ("hips", (0.03, 0.93)), "leg_near_lo": ("leg_near_up", (0.03, 0.49)),
}


def capsule(a, b, r0, r1, n=14):
    """A tapered limb from a to b (radius r0 at a, r1 at b) as a polygon."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = b - a; u = d / max(1e-9, np.hypot(*d)); v = np.array([-u[1], u[0]])
    pts = [a + r0 * (u * math.cos(f) + v * math.sin(f)) for f in np.linspace(math.pi / 2, 3 * math.pi / 2, n)]
    pts += [b + r1 * (u * math.cos(f) + v * math.sin(f)) for f in np.linspace(-math.pi / 2, math.pi / 2, n)]
    return np.array(pts)


def ell(cx, cy, rx, ry, n=36, a0=0.0, a1=2 * math.pi):
    t = np.linspace(a0, a1, n)
    return np.c_[cx + rx * np.cos(t), cy + ry * np.sin(t)]


def paint_part(polys, colors, ppm, pad=0.04, top_light=0.2, edge=0.3, folds=0.0, seed=1, flat=False):
    """Rasterise one part: polys = [(poly, colour), ...] drawn in order, then soft top-lit form shading, an inner edge
    darkening (no outline), optional vertical folds and a little pigment grain. Returns (rgba uint8, x0, y0) with the
    part's bottom-left corner in rig metres."""
    allp = np.vstack([p for p, _ in polys])
    x0, y0 = allp[:, 0].min() - pad, allp[:, 1].min() - pad
    x1, y1 = allp[:, 0].max() + pad, allp[:, 1].max() + pad
    W, H = int(math.ceil((x1 - x0) * ppm)), int(math.ceil((y1 - y0) * ppm))
    col = np.zeros((H, W, 3), np.float32); a = np.zeros((H, W), np.float32)
    for poly, c in polys:
        px = np.c_[(poly[:, 0] - x0) * ppm, (y1 - poly[:, 1]) * ppm]
        img = np.zeros((H, W), np.uint8)
        cv2.fillPoly(img, [np.round(px * 8).astype(np.int32)], 255, lineType=cv2.LINE_AA, shift=3)
        m = img.astype(np.float32) / 255
        cl = pp.hexc(c) if isinstance(c, str) else pp.lin(c)
        col = col * (1 - m[..., None]) + cl[None, None, :] * m[..., None]
        a = a + m * (1 - a)
    ys = np.linspace(y1, y0, H)[:, None]; xs = np.linspace(x0, x1, W)[None, :]
    if not flat:
        t = np.clip((ys - y0) / max(1e-3, y1 - y0), 0, 1)
        col *= (1 - top_light + 2 * top_light * t)[..., None].astype(np.float32)
        col *= (1 - 0.1 * np.clip(1 - t / 0.3, 0, 1))[..., None].astype(np.float32)      # the underside turns away
        dist = cv2.distanceTransform((a > 0.5).astype(np.uint8), cv2.DIST_L2, 5) / ppm
        col *= (1 - edge * np.exp(-dist / 0.025))[..., None].astype(np.float32)
        crown = np.exp(-dist / 0.012) * np.clip((ys - (y0 + 0.6 * (y1 - y0))) / (0.4 * (y1 - y0) + 1e-3), 0, 1)
        col = col * (1 - 0.25 * crown[..., None]) + pp.lin([1.0, 0.86, 0.62])[None, None, :] * 0.25 * crown[..., None]
        if folds:
            f = pp.fbm(xs * 9.0 + 0 * ys, ys * 0.8, seed, 3)
            col *= (1 - folds * np.clip(f, 0, 1))[..., None].astype(np.float32)
        g = pp.fbm(xs * 40, ys * 40, seed + 3, 2)
        col *= (1 + 0.035 * g)[..., None].astype(np.float32)
    rgba = np.dstack([pp.srgb(col), np.clip(a, 0, 1)])
    return (rgba * 255 + 0.5).astype(np.uint8), x0, y0


def townsfolk_parts(skin):
    """Polygons per part for one townsfolk skin (robe, headwear, build)."""
    c = skin
    w = c.get("build", 1.0)
    parts = {}
    sk = c["skin"]
    # skirt of the robe: waist to hem, flared, a darker hem band and a sash at the waist
    hem = c.get("hem", 0.2)
    skirt = np.array([[-0.17 * w, 0.99], [0.16 * w, 0.99], [0.25 * w, hem + 0.02], [0.21 * w, hem], [-0.24 * w, hem], [-0.26 * w, hem + 0.03]])
    band = np.array([[-0.25 * w, hem], [0.22 * w, hem], [0.235 * w, hem + 0.07], [-0.255 * w, hem + 0.075]])
    parts["skirt"] = ("hips", 0, [(skirt, c["robe"]), (band, c.get("trim", c["robe2"]))], dict(folds=0.1))
    torso = np.array([[-0.16 * w, 0.97], [0.15 * w, 0.97], [0.17 * w, 1.2], [0.15 * w, 1.37], [0.06, 1.44], [-0.06, 1.44], [-0.17 * w, 1.36], [-0.18 * w, 1.15]])
    sash = np.array([[-0.175 * w, 0.95], [0.165 * w, 0.95], [0.17 * w, 1.04], [-0.18 * w, 1.04]])
    parts["torso"] = ("torso", 1, [(torso, c["robe"]), (sash, c["sash"])], dict(folds=0.06))
    # head and headwear
    neck = (capsule((0.02, 1.42), (0.03, 1.5), 0.045, 0.045), sk)
    face = (ell(0.04, 1.56, 0.092, 0.11), sk)
    hair = c.get("hair", "#2b2120")
    hw = c["head"]
    if hw == "hijab":       # the drape frames the face and falls to the shoulders; the face oval sits on top of it
        drape = np.r_[ell(0.02, 1.57, 0.13, 0.14, 30, -0.3, math.pi + 1.1), [[-0.15, 1.38], [0.1, 1.37], [0.13, 1.45]]]
        head = [neck, (drape, c["wrap"]), (ell(0.06, 1.55, 0.066, 0.088), sk)]
    elif hw == "turban":
        head = [neck, face, (ell(0.03, 1.625, 0.115, 0.075), c["wrap"]),
                (np.array([[-0.08, 1.6], [0.13, 1.61], [0.12, 1.66], [-0.07, 1.67]]), c["wrap"])]
    elif hw == "cap":
        head = [neck, face, (ell(-0.03, 1.575, 0.07, 0.085, 24, math.pi * 0.35, math.pi * 1.45), hair),
                (ell(0.03, 1.635, 0.1, 0.05, 20, 0, math.pi), c["wrap"])]
    else:
        head = [neck, face, (ell(-0.01, 1.6, 0.1, 0.075, 24, 0.2, math.pi + 0.6), hair)]
    if c.get("beard"):
        head.append((np.r_[ell(0.07, 1.5, 0.06, 0.055, 18, math.pi * 1.05, math.pi * 2.05)], hair))
    fx = 0.13 if hw != "hijab" else 0.125                 # a profile: the nose, an eye, a brow, the mouth
    head.append((np.array([[fx - 0.005, 1.585], [fx + 0.03, 1.545], [fx - 0.004, 1.535]]), sk))
    head.append((ell(fx - 0.035, 1.578, 0.011, 0.008, 12), "#2a1e1c"))
    head.append((np.array([[fx - 0.055, 1.6], [fx - 0.012, 1.603], [fx - 0.012, 1.596], [fx - 0.055, 1.593]]), hair if hw != "hijab" else "#3a2a26"))
    head.append((np.array([[fx - 0.03, 1.512], [fx - 0.004, 1.512], [fx - 0.004, 1.506], [fx - 0.03, 1.506]]), "#6a3e34"))
    parts["head"] = ("head", 2, head, dict(top_light=0.08, edge=0.15))
    # arms: sleeve upper, sleeve + hand lower; legs: trouser shin + foot (only below the hem shows)
    for side, order in (("far", -3), ("near", 3)):
        dark = 0.82 if side == "far" else 1.0
        rc = tuple(np.clip(np.array(hexrgb(c["robe"])) * dark, 0, 1))
        sc = tuple(np.clip(np.array(hexrgb(sk)) * dark, 0, 1))
        parts[f"arm_{side}_up"] = (f"arm_{side}_up", order, [(capsule((0, 1.38), (0, 1.09), 0.055 * w, 0.048 * w), rc)], {})
        lo = [(capsule((0, 1.09), (0, 0.85), 0.048 * w, 0.04 * w), rc), (ell(0.005, 0.81, 0.032, 0.042), sc)]
        parts[f"arm_{side}_lo"] = (f"arm_{side}_lo", order, lo, {})
        tc = tuple(np.clip(np.array(hexrgb(c.get("trousers", "#6a5a4c"))) * dark, 0, 1))
        shin = [(capsule((0, 0.5), (0, 0.06), 0.045, 0.035), tc),
                (np.array([[-0.04, 0.0], [0.13, 0.0], [0.12, 0.04], [0.03, 0.075], [-0.04, 0.07]]), tuple(np.array(hexrgb(c.get("shoe", "#4a3628"))) * dark))]
        parts[f"leg_{side}_lo"] = (f"leg_{side}_lo", -2 if side == "far" else -1, shin, {})
    # carried things (on their own bone so the behaviour can show or hide them)
    if c.get("prop") == "basket":
        parts["prop"] = ("arm_near_lo", 4, [(np.array([[-0.16, 0.8], [0.16, 0.8], [0.12, 0.62], [-0.12, 0.62]]), "#b08a4e"),
                                            (np.array([[-0.17, 0.8], [0.17, 0.8], [0.17, 0.83], [-0.17, 0.83]]), "#8f6c3a")], dict(folds=0.15))
    elif c.get("prop") == "sheaf":
        parts["prop"] = ("arm_near_lo", 4, [(np.array([[-0.05, 0.98], [0.2, 0.92], [0.17, 0.84], [-0.08, 0.9]]), "#f1e6cc")], dict(top_light=0.05))
    elif c.get("prop") == "jug":
        parts["prop"] = ("arm_near_lo", 4, [(np.r_[ell(0.0, 0.7, 0.09, 0.1, 24), [[0.03, 0.82], [-0.03, 0.82]]], "#b4663f")], {})
    return parts


def hexrgb(h):
    h = pp.PAL.get(h, h).lstrip("#")
    return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]


SKINS = {
    "merchant_a": dict(robe="#b8674a", robe2="#8e4b35", sash="#d9ab6c", skin="#a9714c", head="turban", wrap="#e8dcc0", beard=True, hair="#3a2a22", trousers="#5e4c3e"),
    "merchant_b": dict(robe="#4f5a90", robe2="#3a4372", sash="#c9963f", skin="#c48a62", head="hijab", wrap="#c98b7a", build=0.92, hem=0.08),
    "shopper_a": dict(robe="#e3d6b8", robe2="#b9a582", sash="#7d8550", skin="#8a5a3c", head="hijab", wrap="#b8674a", build=0.9, hem=0.07, prop="basket"),
    "shopper_b": dict(robe="#c9963f", robe2="#9c7230", sash="#4f5a90", skin="#e0b08a", head="cap", wrap="#7b5638", hair="#2b2120", prop="sheaf"),
    "talker_a": dict(robe="#8a9563", robe2="#646d45", sash="#e3d6b8", skin="#c48a62", head="turban", wrap="#c9963f", beard=True, hair="#5a4a40"),
    "talker_b": dict(robe="#c98b7a", robe2="#9a6a5c", sash="#e8dcc0", skin="#a9714c", head="hijab", wrap="#e3d6b8", build=0.9, hem=0.07, prop="jug"),
    "worker_a": dict(robe="#7b6a58", robe2="#5c4f42", sash="#b8674a", skin="#8a5a3c", head="cap", wrap="#d9ab6c", hair="#2b2120", prop="sheaf", hem=0.32),
}


def runner_parts():
    """A hooded rooftop runner: close-fitting dark garb, a hood and a scarf tail; read as a silhouette on the mid plane."""
    c = "#3a3142"
    parts = {}
    torso = np.array([[-0.13, 0.95], [0.12, 0.95], [0.15, 1.2], [0.12, 1.38], [-0.12, 1.38], [-0.15, 1.15]])
    parts["torso"] = ("torso", 1, [(torso, c), (np.array([[-0.13, 1.33], [-0.42, 1.25], [-0.44, 1.21], [-0.12, 1.27]]), "#4a3b46")], dict(flat=True))
    parts["skirt"] = ("hips", 0, [(np.array([[-0.14, 0.99], [0.13, 0.99], [0.16, 0.78], [-0.17, 0.76]]), c)], dict(flat=True))
    parts["head"] = ("head", 2, [(np.r_[ell(0.03, 1.55, 0.115, 0.13, 30, -0.6, math.pi + 0.3), [[-0.1, 1.42]]], c)], dict(flat=True))
    for side, order in (("far", -3), ("near", 3)):
        parts[f"arm_{side}_up"] = (f"arm_{side}_up", order, [(capsule((0, 1.38), (0, 1.1), 0.045, 0.04), c)], dict(flat=True))
        parts[f"arm_{side}_lo"] = (f"arm_{side}_lo", order, [(capsule((0, 1.1), (0, 0.84), 0.04, 0.035), c)], dict(flat=True))
        parts[f"leg_{side}_up"] = (f"leg_{side}_up", -2 if side == "far" else -1, [(capsule((0, 0.93), (0, 0.5), 0.06, 0.05), c)], dict(flat=True))
        parts[f"leg_{side}_lo"] = (f"leg_{side}_lo", -2 if side == "far" else -1,
                                   [(capsule((0, 0.5), (0, 0.06), 0.05, 0.035), c), (np.array([[-0.04, 0], [0.12, 0], [0.11, 0.05], [-0.04, 0.07]]), c)], dict(flat=True))
    return parts


def giant_parts():
    """The colossus: a hooded, cloaked hauler, painted pale and plain (its haze and rim are the shader's)."""
    c, c2 = "#7a6d62", "#6b5f55"
    parts = {}
    cloak = np.array([[-0.2, 0.98], [0.18, 0.98], [0.24, 0.4], [0.2, 0.2], [-0.27, 0.2], [-0.3, 0.5]])
    parts["skirt"] = ("hips", 0, [(cloak, c2)], dict(top_light=0.06, edge=0.1, folds=0.12))
    torso = np.array([[-0.19, 0.95], [0.17, 0.95], [0.2, 1.22], [0.16, 1.39], [0.05, 1.45], [-0.08, 1.45], [-0.2, 1.38], [-0.22, 1.15]])
    parts["torso"] = ("torso", 1, [(torso, c), (np.array([[-0.2, 1.36], [-0.32, 0.9], [-0.25, 0.88], [-0.14, 1.3]]), c2)], dict(top_light=0.06, edge=0.1, folds=0.08))
    hood = np.r_[ell(0.02, 1.57, 0.14, 0.16, 36, -0.75, math.pi + 0.4), [[-0.12, 1.41], [0.1, 1.42]]]
    parts["head"] = ("head", 2, [(hood, c), (ell(0.07, 1.55, 0.06, 0.08), "#6f6560")], dict(top_light=0.05, edge=0.1))
    for side, order in (("far", -3), ("near", 3)):
        parts[f"arm_{side}_up"] = (f"arm_{side}_up", order, [(capsule((0, 1.38), (0, 1.08), 0.07, 0.06), c)], dict(edge=0.1))
        parts[f"arm_{side}_lo"] = (f"arm_{side}_lo", order, [(capsule((0, 1.08), (0, 0.82), 0.06, 0.05), c), (ell(0.0, 0.79, 0.045, 0.05), "#8d8076")], dict(edge=0.1))
        parts[f"leg_{side}_lo"] = (f"leg_{side}_lo", -2 if side == "far" else -1,
                                   [(capsule((0, 0.5), (0, 0.06), 0.06, 0.05), c2), (np.array([[-0.06, 0], [0.14, 0], [0.13, 0.06], [-0.06, 0.08]]), "#8d8076")], dict(edge=0.1))
    return parts


def write_skin(name, parts, ppm, extra=None):
    out = DST / name
    out.mkdir(parents=True, exist_ok=True)
    entry = {"ppm": ppm, "parts": []}
    for pname, (bone, order, polys, kw) in parts.items():
        polys = [(np.asarray(p, float), c) for p, c in polys]
        rgba, x0, y0 = paint_part(polys, None, ppm, seed=zlib.crc32((name + pname).encode()) & 0xFFFF, **kw)
        Image.fromarray(rgba, "RGBA").save(out / f"{pname}.png", optimize=True)
        bx, by = BONES[bone][1]
        h, w = rgba.shape[:2]
        entry["parts"].append({"name": pname, "bone": bone, "order": order, "file": f"actors/{name}/{pname}.png",
                               "pivot": [(bx - x0) * ppm / w, (by - y0) * ppm / h]})
    if extra:
        entry.update(extra)
    print(name, len(parts), "parts")
    return entry


def monolith(ppm=64):
    """The block the colossus hauls, and the rope's texture."""
    out = DST / "giant"
    poly = np.array([[0.0, 0.0], [1.0, 0.0], [0.94, 1.35], [0.12, 1.42]])
    rgba, x0, y0 = paint_part([(poly, "#a9998a"), (np.array([[0.05, 1.2], [0.9, 1.22], [0.93, 1.3], [0.08, 1.36]]), "#bcae9e")], None, ppm, edge=0.1, folds=0.1)
    Image.fromarray(rgba, "RGBA").save(out / "monolith.png", optimize=True)
    rope = np.zeros((4, 64, 4), np.uint8); rope[..., :3] = (70, 58, 54); rope[1:3, :, 3] = 255; rope[0, :, 3] = 90; rope[3, :, 3] = 90
    Image.fromarray(rope, "RGBA").save(out / "rope.png")
    return {"monolith": {"file": "actors/giant/monolith.png", "pivot": [(-x0) * ppm / rgba.shape[1], (-y0) * ppm / rgba.shape[0]], "ppm": ppm},
            "rope": "actors/giant/rope.png"}


def contact_shadow():
    """A soft dark ellipse that grounds a figure on the stone (no figure floats)."""
    W, H = 256, 64
    y, x = np.mgrid[0:H, 0:W]
    d = ((x - W / 2) / (W / 2)) ** 2 + ((y - H / 2) / (H / 2)) ** 2
    a = np.clip(1 - d, 0, 1) ** 1.6
    img = np.zeros((H, W, 4), np.uint8); img[..., :3] = (40, 30, 48); img[..., 3] = (a * 150).astype(np.uint8)
    Image.fromarray(img, "RGBA").save(DST / "contact_shadow.png")


def kid_shadow():
    """Ishia's and Kai's own shadow (25 Nov 2026): the same violet ellipse, firmer (an even core at 78 %, soft rim; the old one peaked at 59 % in its very centre), so at a
    jump's apex, where Runtime GroundShadow shrinks it to 74 % and fades it to 60 %, it still reads clearly on the sunlit
    stones below them (measured with the old one: 24 levels on the cobbles, near nothing on the stair treads)."""
    W, H = 256, 64
    y, x = np.mgrid[0:H, 0:W]
    d = ((x - W / 2) / (W / 2)) ** 2 + ((y - H / 2) / (H / 2)) ** 2
    t = np.clip((1 - d) / 0.55, 0, 1)
    a = t * t * (3 - 2 * t)                     # an even core (to 45 % of the radius) with a soft rim: it reads as a disc
    img = np.zeros((H, W, 4), np.uint8); img[..., :3] = (40, 30, 48); img[..., 3] = (a * 200).astype(np.uint8)
    Image.fromarray(img, "RGBA").save(DST / "kid_shadow.png")


def main():
    DST.mkdir(parents=True, exist_ok=True)
    contact_shadow()
    kid_shadow()
    rigs = {"bones": {k: {"parent": v[0], "pivot": list(v[1])} for k, v in BONES.items()}, "skins": {}}
    for name, skin in SKINS.items():
        rigs["skins"][name] = write_skin(name, townsfolk_parts(skin), 256)
    rigs["skins"]["runner"] = write_skin("runner", runner_parts(), 128)
    g = write_skin("giant", giant_parts(), 160)
    g.update(monolith())
    rigs["skins"]["giant"] = g
    (DST / "actors.json").write_text(json.dumps(rigs, indent=1))


if __name__ == "__main__":
    main()
