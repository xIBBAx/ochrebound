"""The footstep motes GroundFX lifts off the street (26 Nov 2026): a gouache dab (fx_fleck: near white, tinted per
surface at run time to pale limestone mortar or golden pollen) and a cut grass blade (fx_blade: drawn untinted, olive
with a sunlit edge and a thin ink line). Deterministic (seeded); painted like the rest of the street: ragged edges, a
little value drift inside, no hard digital outline.

    ~/.venvs/ochrebound/bin/python -I tools/art/fx_motes.py
"""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

OUT = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Art/World"
rng = np.random.default_rng(2611)


def noise(h, w, scale, octaves=3):
    out = np.zeros((h, w), np.float32); amp = 1.0; tot = 0.0
    for o in range(octaves):
        s = max(1, int(scale / (2 ** o)))
        g = rng.standard_normal((h // s + 2, w // s + 2)).astype(np.float32)
        g = ndimage.zoom(g, (h / g.shape[0] + 1e-3, w / g.shape[1] + 1e-3), order=3)[:h, :w]
        out += g * amp; tot += amp; amp *= 0.5
    return out / tot


def fleck():
    n = 48
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) - (n - 1) / 2
    ang = np.arctan2(y, x)
    r = np.hypot(x * 1.15, y)                                    # a dab, a touch wider than tall
    edge = 13.0 + 2.6 * np.sin(3 * ang + 0.7) + 1.6 * np.sin(5 * ang + 2.1) + 1.4 * noise(n, n, 6)
    a = np.clip((edge - r) / 1.6, 0, 1)                           # soft but definite gouache edge
    a *= np.clip(0.86 + 0.14 * noise(n, n, 4), 0, 1)              # dry-brush thinning inside
    v = 0.93 + 0.05 * noise(n, n, 5) - 0.06 * np.clip((x + y) / (n * 0.6), 0, 1)   # a shade toward lower right
    rgb = np.stack([v, v * 0.985, v * 0.955], -1)
    return np.dstack([np.clip(rgb, 0, 1), a])


def blade():
    w, h = 32, 96
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    t = 1 - y / (h - 1)                                           # 0 at the cut (bottom), 1 at the tip
    centre = w / 2 + 5.0 * t ** 2                                 # leans and curls a little toward the tip
    half = 4.6 * (1 - t) ** 0.65 + 0.4                            # tapers to a point
    d = x - centre
    a = np.clip((half - np.abs(d)) / 1.1, 0, 1) * np.clip(t * 40, 0, 1) ** 0.2
    # olive body, a sunlit edge on the left, a darker vein, a dry tip
    base = np.array([0.36, 0.43, 0.17], np.float32)
    lit = np.array([0.62, 0.66, 0.30], np.float32)
    tip = np.array([0.70, 0.62, 0.34], np.float32)
    k_lit = np.clip((-d / np.maximum(half, 0.5) + 0.2), 0, 1)[..., None]
    col = base * (1 - k_lit) + lit * k_lit
    col = col * (1 - np.clip((t - 0.78) / 0.22, 0, 1)[..., None]) + tip * np.clip((t - 0.78) / 0.22, 0, 1)[..., None]
    vein = np.exp(-(d / 0.7) ** 2)[..., None] * 0.18
    col = col * (1 - vein)
    col *= (1 + 0.06 * noise(h, w, 6))[..., None]
    ink = np.clip(1 - np.abs(np.abs(d) - half + 0.6) / 0.6, 0, 1)[..., None] * (d > 0)[..., None] * 0.35   # lost-and-found line
    col = col * (1 - ink) + np.array([0.16, 0.17, 0.08]) * ink
    return np.dstack([np.clip(col, 0, 1), a])


def save(arr, name):
    im = Image.fromarray((arr * 255 + 0.5).astype(np.uint8), "RGBA")
    im.save(OUT / name)
    print(name, im.size)


if __name__ == "__main__":
    save(fleck(), "fx_fleck.png")
    save(blade(), "fx_blade.png")
