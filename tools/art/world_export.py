"""Turn painted world tiles into Unity art, and paint the world's 2D pieces.

    ~/.venvs/ochrebound/bin/python tools/art/world_export.py

Reads art/build/world/frames/<layer>/ (paint.py output) and passes/<layer>/tiles.json; crops each tile's
margin (painted with overlap so ink never seams), adds aerial perspective per depth (far layers lift and
cool toward the morning sky), drops empty tiles, and writes unity/.../Art/World/ plus world_art.json.
Also paints the sky, the Inkmark stamp, the smooth page and the paper slip with the same palette.
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "art/build/world"
DST = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/World"
LAYERS = {"far": 0.80, "mid": 0.55, "near": 0.25, "play": 0.0, "fore": -0.15}
HAZE = {"far": (0.46, (0.86, 0.87, 0.85)), "mid": (0.26, (0.90, 0.88, 0.82)), "near": (0.09, (0.93, 0.88, 0.80)),
        "play": (0.0, (1, 1, 1)), "fore": (0.0, (1, 1, 1))}
# Meadow Light (owner's reference, 22 Nov): the air between the layers is the cobalt sky's light blue, kept thin so
# the colour stays saturated
HAZE_MEADOW = {"far": (0.24, (0.66, 0.76, 0.95)), "mid": (0.12, (0.72, 0.80, 0.96)), "near": (0.04, (0.80, 0.86, 0.97)),
               "play": (0.0, (1, 1, 1)), "fore": (0.0, (1, 1, 1))}
import argparse
_ap = argparse.ArgumentParser()
_ap.add_argument("--src", default="frames", help="painted frames folder under art/build/world")
_ap.add_argument("--keep-meta", action="store_true", help="overwrite tiles in place; never delete a .meta")
_ap.add_argument("--look", default="ochre", choices=["ochre", "meadow", "painterly"])
_ap.add_argument("--layers", default="", help="only these layers (comma list, plus 'props'); merges into world_art.json")
_ap.add_argument("--no-sky", action="store_true", help="leave sky.png alone (tools/art/plane_painter.py paints it)")
ARGS, _ = _ap.parse_known_args()
if ARGS.look == "meadow":
    HAZE = HAZE_MEADOW
if ARGS.look == "painterly":    # Painterly revamp: the value bands live in the WorldLit materials, not in the pixels
    HAZE = {k: (0.0, (1, 1, 1)) for k in HAZE}
ONLY = {v for v in ARGS.layers.split(",") if v}
FORE_SHADE = 0.78   # foreground plants sit in shadow, darker than the lit play plane


def hexrgb(h):
    h = h.lstrip("#"); return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def noise(h, w, cell, seed):
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w))
    amp, total = 1.0, 0.0
    while cell >= 4:
        g = rng.random((h // cell + 2, w // cell + 2))
        im = Image.fromarray((g * 255).astype(np.uint8)).resize((w + 2 * cell, h + 2 * cell), Image.BICUBIC)
        out += amp * np.asarray(im, dtype=np.float64)[cell:cell + h, cell:cell + w] / 255
        total += amp; amp *= 0.5; cell //= 2
    return out / total


def export_layers():
    old_meta = json.loads((DST / "world_art.json").read_text()) if (DST / "world_art.json").exists() else None
    meta = {"ppm": 192, "layers": {}, "props": []}
    if ONLY and old_meta:            # keep what this run does not touch (the 2D painted planes above all)
        meta = old_meta
    for layer, par in LAYERS.items():
        if ONLY and layer not in ONLY:
            continue
        if meta["layers"].get(layer, {}).get("painted2d"):
            print("keep", layer, "(painted in 2D)"); continue
        tj = SRC / "passes" / layer / "tiles.json"
        if not tj.exists():
            print("skip", layer); continue
        info = json.loads(tj.read_text())
        m = info["margin_px"]
        out = DST / layer
        out.mkdir(parents=True, exist_ok=True)
        if not ARGS.keep_meta:
            for old in list(out.glob("*.png")) + list(out.glob("*.png.meta")):   # this tool's own previous output
                old.unlink()
        tiles = []
        amt, col = HAZE[layer]
        for t in info["tiles"]:
            f = SRC / ARGS.src / layer / f"{t['i']:03d}.png"
            if not f.exists():
                continue
            im = np.asarray(Image.open(f).convert("RGBA"), dtype=np.float64) / 255
            if layer == "fore" and ARGS.look in ("meadow", "painterly"):
                # pre-blurred foreground (art bible: lens softness on the framing plane, zero runtime cost); blurred
                # premultiplied so silhouettes keep clean edges, before the margin crop so tiles never seam
                import cv2
                a_ = im[..., 3:4]
                pm = np.dstack([im[..., :3] * a_, a_])
                pm = cv2.GaussianBlur(pm, (0, 0), 3.0)
                im = np.dstack([pm[..., :3] / np.maximum(pm[..., 3:4], 1e-4), pm[..., 3:4]])
            im = im[m:-m, m:-m] if m else im
            if im[..., 3].max() < 0.03:
                continue
            rgb = im[..., :3]
            if amt:
                rgb = rgb * (1 - amt) + np.array(col) * amt
            if layer == "fore":
                rgb = rgb * FORE_SHADE
            im[..., :3] = rgb
            name = f"{layer}_{t['i']:03d}"
            Image.fromarray((np.clip(im, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(out / f"{name}.png", optimize=True)
            nf = SRC / ARGS.src / layer / f"{t['i']:03d}_n.png"
            if nf.exists():
                n = np.asarray(Image.open(nf).convert("RGBA"))
                n = n[m:-m, m:-m] if m else n
                Image.fromarray(n, "RGBA").save(out / f"{name}_n.png", optimize=True)
            entry = {"file": f"{layer}/{name}.png", "x": t["x"], "y": t["y"], "size_m": t["size_m"]}
            mf = SRC / ARGS.src / layer / f"{t['i']:03d}_m.png"
            if mf.exists():                              # the sun mask (R) for the runtime light
                mm = np.asarray(Image.open(mf).convert("L"))
                mm = mm[m:-m, m:-m] if m else mm
                Image.fromarray(mm, "L").save(out / f"{name}_m.png", optimize=True)
                entry["mask"] = f"{layer}/{name}_m.png"
            tiles.append(entry)
        meta["layers"][layer] = {"parallax": par, "tiles": tiles}
        print(layer, len(tiles), "tiles")
    pj = SRC / "passes/props/tiles.json"
    if pj.exists() and (not ONLY or "props" in ONLY):
        meta["props"] = []
        out = DST / "props"; out.mkdir(parents=True, exist_ok=True)
        if not ARGS.keep_meta:
            for old in list(out.glob("*.png")) + list(out.glob("*.png.meta")):
                old.unlink()
        for p in json.loads(pj.read_text())["props"]:
            f = SRC / ARGS.src / "props" / f"{p['i']:03d}.png"
            if not f.exists():
                continue
            Image.open(f).save(out / f"{p['name']}.png", optimize=True)
            nf = SRC / ARGS.src / "props" / f"{p['i']:03d}_n.png"
            if nf.exists():
                Image.open(nf).save(out / f"{p['name']}_n.png", optimize=True)
            mf = SRC / ARGS.src / "props" / f"{p['i']:03d}_m.png"
            if mf.exists():
                Image.open(mf).save(out / f"{p['name']}_m.png", optimize=True)
            meta["props"].append({"name": p["name"], "file": f"props/{p['name']}.png", "x": p["x"], "y": p["y"], "size_m": p["size_m"]})
        print("props", len(meta["props"]))
    (DST / "world_art.json").write_text(json.dumps(meta, indent=1))


def cut_claude_door():
    """The threshold's two door leaves (ThresholdEnding), cut from the play tile that holds the Claude Code Pillar's
    door at the rectangles in art/spec/world/claude_door.json, with their sun masks, so the leaves always match the
    painting behind them."""
    dj = ROOT / "art/spec/world/claude_door.json"
    tj = SRC / "passes/play/tiles.json"
    if not dj.exists() or not tj.exists():
        return
    door = json.loads(dj.read_text()); info = json.loads(tj.read_text())
    m, ppm = info["margin_px"], info["ppm"]
    for k, side in enumerate(("l", "r")):
        L = door["leaves"][k]
        cx, cy = (L["x0"] + L["x1"]) / 2, (L["y0"] + L["y1"]) / 2
        t = next((t for t in info["tiles"] if t["x"] <= cx < t["x"] + t["size_m"] and t["y"] <= cy < t["y"] + t["size_m"]), None)
        if t is None:
            continue
        f = SRC / ARGS.src / "play" / f"{t['i']:03d}.png"
        if not f.exists():
            continue
        u0 = int(round((L["x0"] - t["x"]) * ppm)) + m; u1 = int(round((L["x1"] - t["x"]) * ppm)) + m
        v0 = int(round((t["y"] + t["size_m"] - L["y1"]) * ppm)) + m; v1 = int(round((t["y"] + t["size_m"] - L["y0"]) * ppm)) + m
        Image.open(f).convert("RGBA").crop((u0, v0, u1, v1)).save(DST / "props" / f"prop_claude_door_{side}.png", optimize=True)
        mf = f.with_name(f.stem + "_m.png")
        if mf.exists():
            Image.open(mf).convert("L").crop((u0, v0, u1, v1)).save(DST / "props" / f"prop_claude_door_{side}_m.png", optimize=True)
        print("door leaf", side, "from play tile", t["i"])


def paint_sky_meadow():
    sky_meadow_image().save(DST / "sky.png", optimize=True)


def sky_meadow_image():
    """Cobalt overhead, paler toward the horizon, a few bright white cumulus with blue-violet undersides (the owner's
    reference): high sun, clean air, no warm haze."""
    W, H = 2048, 1152
    y = np.linspace(0, 1, H)[:, None]
    top, mid, low = hexrgb("#1c40c2"), hexrgb("#3b6fec"), hexrgb("#a9c8f6")
    rows = np.where(y < 0.6, top + (mid - top) * (y / 0.6), mid + (low - mid) * ((y - 0.6) / 0.4))
    sky = np.broadcast_to(rows[:, None, :] if rows.ndim == 2 else rows, (H, W, 3)).copy()
    n = noise(H, W, 256, 11)
    n2 = noise(H, W, 64, 23)
    band = np.clip(1 - np.abs(y - 0.62) / 0.26, 0, 1)
    cloud = np.clip((n + 0.25 * n2 - 0.62) * 7, 0, 1) * band
    cloud = np.asarray(Image.fromarray((cloud * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.5)), dtype=np.float64) / 255
    under = np.clip(cloud - np.roll(cloud, -22, axis=0), 0, 1)
    sky = sky * (1 - cloud[..., None]) + hexrgb("#ffffff") * cloud[..., None]
    sky = sky * (1 - 0.55 * under[..., None]) + hexrgb("#9aa6dc") * 0.55 * under[..., None]
    grain = noise(H, W, 8, 5)
    sky *= (0.975 + 0.04 * grain)[..., None]
    return Image.fromarray((np.clip(sky, 0, 1) * 255).astype(np.uint8), "RGB")


def paint_sky():
    if ARGS.look == "meadow":
        return paint_sky_meadow()
    W, H = 2048, 1152
    y = np.linspace(0, 1, H)
    top, mid, low = hexrgb("#8fb6cf"), hexrgb("#c9dbe0"), hexrgb("#f3e2c0")
    rows = np.where(y[:, None] < 0.55, top + (mid - top) * (y[:, None] / 0.55), mid + (low - mid) * ((y[:, None] - 0.55) / 0.45))
    sky = np.broadcast_to(rows[:, None, :], (H, W, 3)).copy()
    y = y[:, None]
    n = noise(H, W, 256, 11)
    band = np.clip(1 - np.abs(y - 0.38) / 0.22, 0, 1)
    cloud = np.clip((n - 0.50) * 9, 0, 1) * band
    cloud = np.asarray(Image.fromarray((cloud * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)), dtype=np.float64) / 255
    under = np.roll(cloud, -14, axis=0) * (1 - cloud)
    sky = sky * (1 - cloud[..., None]) + hexrgb("#fbf4e4") * cloud[..., None]
    sky = sky * (1 - 0.10 * under[..., None]) + hexrgb("#b9c3c8") * 0.10 * under[..., None]
    grain = noise(H, W, 8, 5)
    sky *= (0.97 + 0.05 * grain)[..., None]
    Image.fromarray((np.clip(sky, 0, 1) * 255).astype(np.uint8), "RGB").save(DST / "sky.png", optimize=True)


def paint_small():
    rng = np.random.default_rng(3)
    # Inkmark: an ochre-ink stamp with a thumbprint whorl (the town's money is ink)
    S = 160
    yy, xx = np.mgrid[0:S, 0:S] / S - 0.5
    r = np.hypot(xx, yy)
    edge = 0.40 + 0.02 * np.sin(np.arctan2(yy, xx) * 7 + 1.3)
    disc = np.clip((edge - r) * 60, 0, 1)
    whorl = 0.5 + 0.5 * np.sin((np.hypot(xx * 1.2, yy) * 70) + np.arctan2(yy, xx) * 0.6)
    ink = hexrgb("#a8582c") * (0.86 + 0.14 * whorl[..., None])
    rim = np.clip(1 - np.abs(r - edge + 0.015) * 70, 0, 1)
    ink = ink * (1 - 0.6 * rim[..., None])
    Image.fromarray((np.dstack([np.clip(ink, 0, 1), disc]) * 255).astype(np.uint8), "RGBA").save(DST / "inkmark.png")
    # the smooth page: perfectly even, no fibre, no print
    p = np.ones((128, 96, 4)); p[..., :3] = hexrgb("#fbfbf7")
    p[:2, :, :3] *= 0.9; p[-2:, :, :3] *= 0.9; p[:, :2, :3] *= 0.9; p[:, -2:, :3] *= 0.9
    Image.fromarray((p * 255).astype(np.uint8), "RGBA").save(DST / "smooth_page.png")
    # paper slip for inspection lines: cream rag paper, deckled edges, a thin ink rule
    Wd, Hd = 1200, 230
    base = np.ones((Hd, Wd, 4)); base[..., :3] = hexrgb("#f3e8cf")
    g = noise(Hd, Wd, 16, 9)
    base[..., :3] *= (0.95 + 0.07 * g)[..., None]
    yy, xx = np.mgrid[0:Hd, 0:Wd]
    deckle = 9 + 5 * noise(Hd, Wd, 32, 4)
    d = np.minimum.reduce([xx, Wd - 1 - xx, yy, Hd - 1 - yy]).astype(np.float64)
    base[..., 3] = np.clip((d - deckle * 0.6) / 3, 0, 1)
    rule = (np.abs(d - 22) < 1.2) & (d > 10)
    base[rule, :3] = hexrgb("#6b5544")
    Image.fromarray((np.clip(base, 0, 1) * 255).astype(np.uint8), "RGBA").save(DST / "slip.png")


if __name__ == "__main__":
    DST.mkdir(parents=True, exist_ok=True)
    if not ARGS.no_sky:
        paint_sky()
    paint_small(); export_layers()
    if not ONLY or "play" in ONLY:
        cut_claude_door()
