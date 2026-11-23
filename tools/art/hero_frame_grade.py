"""Grade Hero Frame 1's planes with PhotoCraft and hand them to Unity (Assets/Ochrebound/Art/HeroFrame).

    ~/.venvs/ochrebound/bin/python -I tools/art/hero_frame_grade.py

The story is told by the grade: the prosperous Upper City (L0-L2) cool and luminous in blue-gold haze, the mid town
neutral, Ishia and Kai's Old Quarter (L4) warm, dusty and weathered, the foreground (L5) dark and lens-soft. Every
adjustment is a PhotoCraft engine command (photocraft-cli run); the colour script is exported by PhotoCraft as a .cube
and converted here to the strip URP's Color Lookup reads. Also writes the paper grain (CC0 ambientCG Paper001), the
mask that keeps the heroes' rim off the plate, and a white quad for the paper overlay.
"""
import json
import shutil
import subprocess
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
SRC = ROOT / "ArtDirection/hero_frame"
DST = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
PC = ROOT / "tools/photocraft/photocraft-0.23.1-linux-x86_64/bin/photocraft-cli"
PPM = 233.0

GRADES = {
    "upper": [("image.adjustments.colorBalance", {"midtones": [-7, 0, 9], "highlights": [5, 0, -4], "shadows": [-4, 0, 6]}),
              ("image.adjustments.levels", {"outBlack": 16}),
              ("image.adjustments.hueSaturation", {"saturation": -8})],
    "mid": [("image.adjustments.colorBalance", {"midtones": [-2, 0, 3]}),
            ("image.adjustments.levels", {"outBlack": 7})],
    "old": [("image.adjustments.photoFilter", {"filter": "warming85", "density": 11}),
            ("image.adjustments.curves", {"points": [[0, 0], [64, 57], [192, 201], [255, 255]]}),
            ("image.adjustments.hueSaturation", {"saturation": 5})],
    "fore": [("image.adjustments.levels", {"outWhite": 150}),
             ("image.adjustments.hueSaturation", {"saturation": -4})],
}
PLANE_GRADE = {"L0": "upper", "L1": "upper", "L2": "upper", "L3": "mid", "L4": "old", "L5": "fore"}


def lens_blur(path, sigma=5.0):
    """Depth-of-field softness for the foreground, premultiplied so dark leaves never pick up a light halo from the
    colour of their transparent surroundings (the fallback the owner allows when an editor's blur has an alpha bug)."""
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
    a = im[..., 3:4]
    pm = cv2.GaussianBlur(np.dstack([im[..., :3] * a, a]), (0, 0), sigma)
    rgb = pm[..., :3] / np.maximum(pm[..., 3:4], 1e-4)
    Image.fromarray((np.dstack([np.clip(rgb, 0, 1), np.clip(pm[..., 3:4], 0, 1)]) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)


def bleed_edges(path):
    """Bleed the leaves' own dark colour outward into their transparent surroundings before any blur, so the soft edge
    can only ever darken toward leaf, never lighten toward whatever colour the empty pixels held."""
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)
    a = im[..., 3] / 255
    solid = (a > 0.6).astype(np.float32)
    rgb = im[..., :3] * solid[..., None]; w = solid.copy()
    for r in (3, 9, 27, 81):
        num = cv2.blur(rgb, (r, r)); den = cv2.blur(w, (r, r))[..., None]
        fill = num / np.maximum(den, 1e-4)
        hole = (w < 0.5)[..., None]
        rgb = np.where(hole & (den > 1e-3), fill * 1.0, rgb); w = np.maximum(w, (den[..., 0] > 1e-3).astype(np.float32))
    im[..., :3] = np.where((a > 0.6)[..., None], im[..., :3], rgb)
    Image.fromarray(np.clip(im, 0, 255).astype(np.uint8), "RGBA").save(path, optimize=True)


def srgb_to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def linear_to_srgb(c):
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 0), 1 / 2.4) - 0.055)


def bleed(rgb, a, solid_at=0.6):
    """Flood the colour of a cut-out's solid interior outward over its rim and into the empty pixels (multi-scale), so a
    semi-transparent edge carries the object's own colour, never the plate's background caught under the soft alpha."""
    solid = (a > solid_at).astype(np.float32)
    out = rgb * solid[..., None]; w = solid.copy()
    for r in (3, 9, 27, 81, 243):
        num = cv2.blur(out, (r, r)); den = cv2.blur(w, (r, r))[..., None]
        hole = (w < 0.5)[..., None] & (den > 1e-3)
        out = np.where(hole, num / np.maximum(den, 1e-4), out); w = np.maximum(w, (den[..., 0] > 1e-3).astype(np.float32))
    return np.where((a > solid_at)[..., None], rgb, out)


def edge_premultiply(path):
    """The cut-out edge rule (owner, 23 Nov; the AASpriteStacker edge math only): RGB edge dilation from the solid
    interior, then alpha premultiplied in linear light (stored = sRGB(linear(rgb) x a)). The GPU decodes to linear
    before filtering, so mips, bilinear taps, blur and rotation all average coverage-weighted colour: no white or dark
    halo round a moving cut-out, no shimmer on thin sepia ink. The materials blend One / OneMinusSrcAlpha (_Premul)."""
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
    a = im[..., 3]
    rgb = bleed(im[..., :3], a)
    pm = linear_to_srgb(srgb_to_linear(np.clip(rgb, 0, 1)) * a[..., None])
    Image.fromarray((np.dstack([np.clip(pm, 0, 1), a]) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)


def pc(src, dst, steps):
    cmd = [str(PC), "run", str(src)]
    for cid, params in steps:
        cmd += ["--cmd", cid, "--params", json.dumps(params)]
    cmd += ["--out", str(dst)]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        raise SystemExit(f"photocraft failed on {src}: {r.stderr[-400:]}")


def lut():
    """PhotoCraft: a document with the colour script as adjustment layers, exported as a .cube; then the URP strip."""
    cube = SRC / "grade.cube"
    cmd = [str(PC), "run", "--new", json.dumps({"width": 64, "height": 64}),
           "--cmd", "layer.newAdjustmentLayer.colorBalance", "--params", json.dumps({"shadows": [-6, 0, 9], "midtones": [2, 0, -2], "highlights": [6, 1, -8]}),
           "--cmd", "layer.newAdjustmentLayer.curves", "--params", json.dumps({"points": [[0, 6], [70, 64], [186, 194], [255, 252]]}),
           "--cmd", "file.export.colorLookupTables", "--params", json.dumps({"path": str(cube), "size": 32, "title": "Ochrebound hero frame"})]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0 or not cube.exists():
        raise SystemExit("LUT export failed: " + (r.stderr or r.stdout)[-600:])
    vals, n = [], 0
    for line in cube.read_text().splitlines():
        t = line.strip().split()
        if not t or t[0].startswith("#"):
            continue
        if t[0] == "LUT_3D_SIZE":
            n = int(t[1]); continue
        try:
            vals.append([float(v) for v in t[:3]])
        except ValueError:
            continue
    lut3 = np.array(vals).reshape(n, n, n, 3)            # .cube order: red fastest, then green, then blue
    strip = np.zeros((n, n * n, 3))
    for b in range(n):
        strip[:, b * n:(b + 1) * n] = lut3[b][::-1]      # rows = green (texture v goes up), columns = red
    Image.fromarray((np.clip(strip, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(DST / "grade_lut.png")
    print("lut", n)


def extras():
    pap = np.asarray(Image.open(ROOT / "ArtDirection/incoming/paper/Paper001/Paper001_1K-JPG_Color.jpg").convert("L")).astype(np.float32) / 255
    hp = pap - cv2.GaussianBlur(pap, (0, 0), 24) + 0.5                       # the tooth only: its average does nothing
    hp = np.clip((hp - 0.5) * 3.2 + 0.5, 0, 1)
    Image.fromarray((hp * 255).astype(np.uint8), "L").save(DST / "paper_grain.png")
    Image.fromarray(np.full((8, 8), 255, np.uint8), "L").save(DST / "mask_r.png")
    Image.fromarray(np.full((64, 64, 4), 255, np.uint8), "RGBA").save(DST / "white.png")
    yy, xx = np.mgrid[-1:1:256j, -1:1:256j]                                     # the Door's warm breath of light
    g = np.clip(1 - np.sqrt(xx ** 2 + yy ** 2), 0, 1) ** 2.2
    glow = np.zeros((256, 256, 4), np.uint8); glow[..., 0] = 255; glow[..., 1] = 214; glow[..., 2] = 150; glow[..., 3] = (g * 255).astype(np.uint8)
    Image.fromarray(glow, "RGBA").save(DST / "glow.png")


def main():
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent)); import pad4; pad4.undo()   # planes at their painted size
    DST.mkdir(parents=True, exist_ok=True)
    meta = json.loads((SRC / "hero_frame.json").read_text())
    meta["ppm"] = PPM
    for k, L in meta["layers"].items():
        pc(SRC / L["file"], DST / L["file"], GRADES[PLANE_GRADE[k]])
        if PLANE_GRADE[k] == "fore":
            lens_blur(DST / L["file"])
        shutil.copy(SRC / L["normal"], DST / L["normal"])
        print("graded", k, PLANE_GRADE[k], flush=True)
    for name, sp in meta["sprites"].items():
        pc(SRC / sp["file"], DST / sp["file"], GRADES[PLANE_GRADE[sp["host"]]])
        if PLANE_GRADE[sp["host"]] == "fore":
            bleed_edges(DST / sp["file"]); lens_blur(DST / sp["file"])
        edge_premultiply(DST / sp["file"])
        print("graded sprite", name, flush=True)
    for b in meta.get("birds", []):                    # the painting's own ink birds, as they are (edge rule applied)
        shutil.copy(SRC / b["file"], DST / b["file"])
        edge_premultiply(DST / b["file"])
    lut(); extras()
    (DST / "hero_frame.json").write_text(json.dumps(meta, indent=1))
    print("exported to", DST)


if __name__ == "__main__":
    main()
