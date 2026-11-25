"""Lost-and-found edges (owner, 24-25 Nov 2026: "too many outlines are over-visible and look harsh; strip back heavy
dark outlines wherever they aren't genuinely needed - background architecture, distant props, foliage, atmospheric
layers, background NPCs; soft, thin, colour-tinted lost-and-found edges; let value, light and colour define forms";
"ONLY Kai and Ishia get their distinct hero style").

The plates and the Flow clips are "hand-inked": thin near-black contour lines at one weight, near and far. Here each
thin dark line (narrower than `k` px: a grey-level closing removes it, a shadow mass it does not) is re-inked in a
DARKER TINT OF ITS OWN SURROUNDING PAINT instead of near-black, and lost altogether where the paint around it is in
light, kept (tinted) where it turns into shadow. Only line pixels change; nothing is blurred, every other pixel is
exactly as painted. Strength by depth: far air loses nearly all its ink, the street keeps a readable trace.

    ink_soften.py demo IN.png OUT.png STRENGTH     # before | after, for a look
"""
from __future__ import annotations

import sys

import cv2
import numpy as np
from PIL import Image

# by plane: how much of a line's darkness goes (1 = all of it, lost into its tinted surround)
STRENGTH = {"L0": 0.0, "L1": 0.85, "L2": 0.85, "L3": 0.7, "L4": 0.5, "L5": 0.5, "npc": 0.6, "giant": 0.55}


def soften(rgba, strength, k=7, tint=0.72):
    """rgba: float32 0-1, straight colour. Returns a copy with thin dark lines re-inked (alpha untouched)."""
    if strength <= 0:
        return rgba.copy()
    rgb, a = rgba[..., :3], rgba[..., 3]
    solid = a > 0.5
    L = rgb @ np.float32([0.299, 0.587, 0.114])
    Lf = np.where(solid, L, 1.0).astype(np.float32)            # outside the paint counts as light (a rim line is a line)
    ker = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k))
    Lc = cv2.morphologyEx(Lf, cv2.MORPH_CLOSE, ker)
    depth = np.clip(Lc - Lf, 0, 1)
    line = np.clip((depth - 0.04) / 0.22, 0, 1)                 # 0: no line, 1: a strong ink line
    line *= solid
    # the paint around the line, the line's own pixels excluded (a local fill of the line only: no blur elsewhere)
    w = (1 - line) * solid
    s = 2.5
    num = cv2.GaussianBlur(rgb * w[..., None], (0, 0), s)
    den = cv2.GaussianBlur(w, (0, 0), s)[..., None]
    fill = np.where(den > 1e-3, num / np.maximum(den, 1e-3), rgb)
    # lost in light, found in shade: the tinted line fades out as its surround brightens
    Ls = np.clip(fill @ np.float32([0.299, 0.587, 0.114]), 0, 1)
    lost = np.clip((Ls - 0.45) / 0.35, 0, 1)
    target = fill * (tint + (1 - tint) * lost)[..., None]
    k_ = (line * strength)[..., None]
    out = rgb + (np.minimum(target, np.maximum(rgb, target)) - rgb) * k_
    out = np.where(out < rgb, rgb, out)                         # a line only ever gets lighter, never darker
    return np.dstack([np.clip(out, 0, 1), a]).astype(np.float32)


def _lin(x):
    return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)


def _srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(x, 1 / 2.4) - 0.055)


def premul_file(path, strength):
    """A built cut-out (hero_frame_grade.edge_premultiply convention: stored = sRGB(linear(rgb) x a)) softened in place."""
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
    a = im[..., 3]
    straight = _srgb(_lin(im[..., :3]) / np.maximum(a, 1e-4)[..., None])
    out = soften(np.dstack([straight, a]), strength)
    pm = _srgb(_lin(out[..., :3]) * a[..., None])
    pm = np.where((a > 0.02)[..., None], pm, im[..., :3])
    Image.fromarray((np.dstack([np.clip(pm, 0, 1), a]) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)


def book(d, strength, pattern="**/*.png"):
    """Every frame of a built flipbook / sprite set under `d`, once: ink.json remembers each softened file's hash, so a
    rerun skips what it already did and a rebuilt frame (new hash) is softened afresh."""
    import hashlib
    import json
    from pathlib import Path
    d = Path(d); rec_p = d / "ink.json"
    rec = json.loads(rec_p.read_text()) if rec_p.exists() else {}
    n = 0
    for f in sorted(d.glob(pattern)):
        if f.name.endswith("_n.png") or "flow" in f.name:
            continue
        k = str(f.relative_to(d))
        if rec.get(k, {}).get("sha") == hashlib.sha256(f.read_bytes()).hexdigest():
            continue
        premul_file(f, strength)
        rec[k] = {"sha": hashlib.sha256(f.read_bytes()).hexdigest(), "strength": strength}; n += 1
    rec_p.write_text(json.dumps(rec, indent=0))
    return n


def demo(src, dst, strength):
    im = np.asarray(Image.open(src).convert("RGBA")).astype(np.float32) / 255
    out = soften(im, float(strength))
    bg = np.float32([1, 0, 1])
    show = lambda x: x[..., :3] * x[..., 3:4] + bg * (1 - x[..., 3:4])
    Image.fromarray((np.clip(np.concatenate([show(im), show(out)], 1), 0, 1) * 255).astype(np.uint8)).save(dst)


if __name__ == "__main__":
    if sys.argv[1] == "demo":
        demo(sys.argv[2], sys.argv[3], sys.argv[4])
    elif sys.argv[1] == "book":                  # ink_soften.py book DIR STRENGTH
        print(sys.argv[2], book(sys.argv[2], float(sys.argv[3])), "frames softened")
