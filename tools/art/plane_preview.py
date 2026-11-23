"""Preview the Sunlit Margin's plane stack at gameplay framing, without Unity.

    ~/.venvs/ochrebound/bin/python -I tools/art/plane_preview.py OUT.png X[,X...] [--y CAMY] [--grey]

Mirrors Editor/WorldBuilder.cs: the same parallax factors and fits (far fitted with FarScale, mid with
ParallaxLayer.Fit), the camera at the wide shot (orthographic size 4.2, 16:9), and the runtime light model of the
URP 2D renderer: colour = albedo x (ambient + sun x mask R), then each plane's value band (WorldLit: saturation,
contrast, brightness, haze, base mist). --grey writes the frame in greyscale with each plane's lightness range, the
brief's test that the planes separate with colour taken away.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/World"
LB = json.loads((ROOT / "art/spec/world/lighting_bible.json").read_text())
SPEC = json.loads((ROOT / "art/spec/world/margin_stage0.json").read_text())
BASE_ORTHO, CAM_Y_REF, FAR_SCALE, FAR_TARGET_Y = 4.2, 3.2, 0.5, 3.4
W, H = 1600, 900


def lin(c):
    c = np.asarray(c, np.float32)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def fit(f, ax0, ax1, cx0, cx1, hv, ay, ty, cyref):
    s = min(1.0, ((1 - f) * (cx1 - cx0) + 2 * hv) / (ax1 - ax0))
    return s, ((1 - f) * cx0 - hv - s * ax0, ty - f * cyref - s * ay)


def look(name):
    """The plane's WorldLit material (keep in step with WorldBuilder.PlaneLook)."""
    return json.loads((ROOT / "art/spec/world/plane_looks.json").read_text()).get(name, {})


def transforms(art):
    hv = BASE_ORTHO * 2.0
    cx0, cx1 = SPEC["bounds"]["x0"] + hv, SPEC["bounds"]["x1"] - hv
    out = {}
    for name, L in art["layers"].items():
        f = L["parallax"]; vf = L.get("vertical", f); s, off = 1.0, (0.0, 0.0)
        if name == "far":
            s, off = fit(f, -7, 112, cx0, cx1, hv, 17.0, 4.0, CAM_Y_REF)
            s = max(s, FAR_SCALE)
            off = ((1 - f) * cx0 - hv - s * -7, FAR_TARGET_Y - f * CAM_Y_REF - s * 17.0)
        elif name == "mid":
            s, off = fit(f, -7, 108, cx0, cx1, hv, 3.4, 1.9, CAM_Y_REF)
        elif name == "fore":
            vf = 0.0
        out[name] = (f, vf, s, off)
    return out


def render(cx, cy, grey=False):
    art = json.loads((ART / "world_art.json").read_text())
    tr = transforms(art)
    ortho = BASE_ORTHO; hw = ortho * W / H
    ppm = H / (2 * ortho)
    img = np.zeros((H, W, 3), np.float32)
    amb, sun = lin(LB["ambient_color"]) * 0 + np.array(LB["ambient_color"], np.float32), np.array(LB["sun_color"], np.float32)
    # sky (unlit): layer factor 0.96, sprite 2048x1152 at 128 px/m, scale 2.4, local (0.12, 0.53)
    sky = np.asarray(Image.open(ART / "sky.png").convert("RGB"), np.float32) / 255
    sw, sh = 16 * 2.4, 9 * 2.4
    scx, scy = 0.12 + cx * 0.96, 0.53 + cy * 0.96
    xs = cx - hw + (np.arange(W) + 0.5) / ppm; ys = cy + ortho - (np.arange(H) + 0.5) / ppm
    u = np.clip(((xs - (scx - sw / 2)) / sw * sky.shape[1]).astype(int), 0, sky.shape[1] - 1)
    v = np.clip((((scy + sh / 2) - ys) / sh * sky.shape[0]).astype(int), 0, sky.shape[0] - 1)
    img[:] = lin(sky[v][:, u])
    planes = {"sky": img.copy()}
    for name in ("far", "mid", "near", "play", "fore"):
        if name not in art["layers"]:
            continue
        L = art["layers"][name]
        f, vf, s, off = tr[name]
        lx, ly = cx * f + off[0], cy * vf + off[1]
        lk = look(name)
        for t in L["tiles"]:
            x0 = t["x"] * s + lx; y0 = t["y"] * s + ly; size = t["size_m"] * s
            if x0 > cx + hw or x0 + size < cx - hw or y0 > cy + ortho or y0 + size < cy - ortho:
                continue
            im = Image.open(ART / t["file"]).convert("RGBA")
            mk = Image.open(ART / t["mask"]).convert("L") if t.get("mask") and (ART / t["mask"]).exists() else None
            px0, py0 = (x0 - (cx - hw)) * ppm, ((cy + ortho) - (y0 + size)) * ppm
            iu0, iv0 = int(np.floor(px0)), int(np.floor(py0))
            n = max(1, int(np.floor(px0 + size * ppm)) - iu0)
            im = np.asarray(im.resize((n, n), Image.BILINEAR), np.float32) / 255
            m = np.asarray(mk.resize((n, n), Image.BILINEAR), np.float32) / 255 if mk is not None else np.ones((n, n), np.float32)
            a0u, a0v = max(0, -iu0), max(0, -iv0)
            a1u, a1v = min(n, W - iu0), min(n, H - iv0)
            if a1u <= a0u or a1v <= a0v:
                continue
            crop = im[a0v:a1v, a0u:a1u]; mm = m[a0v:a1v, a0u:a1u]
            col = lin(crop[..., :3])
            if L.get("painted2d") or t.get("mask"):
                col = col * (amb[None, None] + sun[None, None] * mm[..., None])
            else:                                       # baked-lit art (old painted tiles): the sun at full
                col = col * (amb + sun)[None, None]
            col = apply_look(col, lk, y0 + size - (np.arange(a0v, a1v) + 0.5) / n * size)
            a = crop[..., 3:4]
            sl = img[iv0 + a0v:iv0 + a1v, iu0 + a0u:iu0 + a1u]
            img[iv0 + a0v:iv0 + a1v, iu0 + a0u:iu0 + a1u] = sl * (1 - a) + col * a
    out = srgb(img)
    if grey:
        g = out[..., 0] * 0.2126 + out[..., 1] * 0.7152 + out[..., 2] * 0.0722
        out = np.repeat(g[..., None], 3, -1)
    return out


def apply_look(col, lk, wy):
    """WorldLit's plane look on linear colour (see Shaders/WorldLit.shader)."""
    if not lk:
        return col
    c = srgb(col)
    lum = (c[..., 0:1] * 0.299 + c[..., 1:2] * 0.587 + c[..., 2:3] * 0.114)
    c = lum + (c - lum) * lk.get("saturation", 1.0)
    c = (c - 0.5) * lk.get("contrast", 1.0) + 0.5 + lk.get("lift", 0.0)
    c = c * lk.get("brightness", 1.0)
    hz = np.array(lk.get("haze_color", LB["haze_color"]), np.float32)
    c = c * (1 - lk.get("haze", 0.0)) + hz * lk.get("haze", 0.0)
    if lk.get("mist"):
        top, bot = lk["mist_top"], lk["mist_bottom"]
        t = np.clip((top - wy) / max(1e-3, top - bot), 0, 1)[:, None, None]
        m = lk["mist"] * t * t * (3 - 2 * t)
        c = c * (1 - m) + np.array(lk.get("mist_color", LB["haze_color"]), np.float32) * m
    return lin(np.clip(c, 0, 1))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out"); ap.add_argument("xs")
    ap.add_argument("--y", type=float, default=None)
    ap.add_argument("--grey", action="store_true")
    a = ap.parse_args()
    frames = []
    for x in [float(v) for v in a.xs.split(",")]:
        tops = [s["top"] for s in SPEC["solids"] if s["kind"] in ("terrace", "stair") and s["x0"] <= x < s["x1"]]
        if SPEC["bridge"]["x0"] <= x < SPEC["bridge"]["x1"]:
            tops.append(SPEC["bridge"]["deck"])
        g = max(tops) if tops else 0.0
        cy = a.y if a.y is not None else g + 3.23
        frames.append(render(x, cy, a.grey))
    sheet = np.concatenate(frames, 0)
    Image.fromarray((sheet * 255 + 0.5).astype(np.uint8)).save(a.out)
    print(a.out)


if __name__ == "__main__":
    main()
