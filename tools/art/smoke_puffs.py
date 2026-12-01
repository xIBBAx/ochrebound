"""Billows of chimney smoke for the Old Quarter's working chimneys (29 Nov 2026, owner: "real smoke should come from the
chimneys in this city, wherever the chimneys work; absolute perfect").

Eight billow drawings in one sheet (4 x 2 cells of 256 px), made here, no outside art: each is a cluster of soft spheres
whose rim is broken by three octaves of value noise (the cauliflower edge of real wood smoke), lit as a volume by the
afternoon sun from the upper left (a height field from the density, its slope against the sun) with a cool shadow side
and a warm lit side, straight alpha that is 0 on every cell border. The particle system (World.ChimneySmoke) tints them
from the hearth's dark breath at the mouth to pale air as they rise, grows, turns and fades them.

    ~/.venvs/ochrebound/bin/python -I tools/art/smoke_puffs.py [--preview OUT.png]
"""
from __future__ import annotations

import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Nature/smoke_billows.png"
N, COLS, ROWS = 256, 4, 2


def value_noise(rng, size, cells):
    g = rng.random((cells + 3, cells + 3)).astype(np.float32)
    big = cv2.resize(g, (size * (cells + 3) // cells, size * (cells + 3) // cells), interpolation=cv2.INTER_CUBIC)
    o = size // cells
    return big[o:o + size, o:o + size]


def billow(seed):
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    # the noise is domain-warped (it swirls rather than tiles): the torn, wispy rim of wood smoke, not a cotton ball
    wx = value_noise(rng, N, 2) - 0.5; wy = value_noise(rng, N, 2) - 0.5
    u = np.clip(xx + 0.07 * wx, 0, 0.999); v = np.clip(yy + 0.07 * wy, 0, 0.999)
    def warped(cells):
        f = value_noise(rng, N, cells)
        return cv2.remap(f, (u * N).astype(np.float32), (v * N).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    n = 0.55 * warped(3) + 0.3 * warped(6) + 0.15 * warped(13)
    dens = np.zeros((N, N), np.float32)
    lobes = [(0.5, 0.52, 0.32)] + [(0.5 + rng.uniform(-0.15, 0.15), 0.5 + rng.uniform(-0.13, 0.11), rng.uniform(0.15, 0.24)) for _ in range(rng.integers(3, 7))]
    for cx, cy, r in lobes:
        d2 = ((xx - cx) ** 2 + (yy - cy) ** 2) / (r * r)
        dens = np.maximum(dens, np.exp(-2.2 * d2))
    dens = dens * (0.55 + 0.75 * n)
    rad = np.sqrt((xx - 0.5) ** 2 + (yy - 0.5) ** 2)
    dens *= np.clip((0.49 - rad) / 0.16, 0, 1)
    a = np.clip((dens - 0.1) / 0.6, 0, 1) ** 1.1 * 0.82          # never solid: real smoke always lets light through
    a = cv2.GaussianBlur(a, (0, 0), 2.0)
    # light the volume: a height field from the density, its slope against the sun (upper left)
    h = cv2.GaussianBlur(dens, (0, 0), 7.0)
    gx = cv2.Sobel(h, cv2.CV_32F, 1, 0, ksize=5); gy = cv2.Sobel(h, cv2.CV_32F, 0, 1, ksize=5)
    sun = np.array([-0.62, -0.78])                      # light from the upper left (image y down)
    lit = -(gx * sun[0] + gy * sun[1])
    lit = lit / (np.percentile(np.abs(lit), 98) + 1e-6)
    shade = np.clip(0.84 + 0.15 * lit + 0.08 * (n - 0.5), 0.6, 1.0)
    thick = cv2.GaussianBlur(dens, (0, 0), 16.0)
    shade *= 1.0 - 0.12 * np.clip(thick * 1.5 - 0.35, 0, 1) * np.clip(0.5 + yy - xx * 0.3, 0, 1)
    warm = np.array([1.0, 0.975, 0.94]); cool = np.array([0.8, 0.82, 0.88])
    t = np.clip((shade - 0.6) / 0.4, 0, 1)[..., None]
    rgb = (cool * (1 - t) + warm * t) * shade[..., None]
    return np.dstack([np.clip(rgb, 0, 1), a])


def wisp(seed):
    """(1 Dec 2026, the live audit: the old billows - small clusters of modelled spheres, a third of their cell - read as
    cotton balls up close and as dark flecks far up a plume) one billow of wood smoke as a gouache painter lays it: a
    rounded cauliflower mass that fills most of its cell, its rim built from many small lobes and torn by fine noise,
    its body thin and thick in turn (light passes through), two broad value bands (warm lit cream toward the sun, cool
    grey-violet in the shade) rather than modelled balls, never solid, 0 on every cell border."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
    wx = value_noise(rng, N, 3) - 0.5; wy = value_noise(rng, N, 3) - 0.5
    u = np.clip(xx + 0.08 * wx, 0, 0.999); v = np.clip(yy + 0.08 * wy, 0, 0.999)
    def warped(cells):
        f = value_noise(rng, N, cells)
        return cv2.remap(f, (u * N).astype(np.float32), (v * N).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    n_lo = warped(3); n_mid = warped(7); n_hi = warped(17)
    # the mass: a core and a ring of lobes reaching toward the cell's edge (cauliflower), each lobe soft
    dens = np.exp(-((xx - 0.5) ** 2 + (yy - 0.52) ** 2) / (2 * 0.17 ** 2))
    k = int(rng.integers(7, 11))
    for i in range(k):
        th = 2 * np.pi * i / k + rng.uniform(-0.3, 0.3)
        rr = rng.uniform(0.17, 0.25); r = rng.uniform(0.09, 0.14)
        cx, cy = 0.5 + rr * np.cos(th), 0.52 + rr * np.sin(th) * 0.92
        dens = np.maximum(dens, np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)))
    dens = dens * (0.72 + 0.28 * n_lo) + 0.16 * (n_mid - 0.5) + 0.07 * (n_hi - 0.5)
    rad = np.sqrt((xx - 0.5) ** 2 + (yy - 0.5) ** 2)
    dens = (dens * np.clip((0.495 - rad) / 0.1, 0, 1)).astype(np.float32)
    edge = np.clip((dens - 0.34) / 0.3, 0, 1)
    edge = edge * edge * (3 - 2 * edge)
    a = edge * (0.42 + 0.36 * np.clip((n_mid - 0.25) / 0.6, 0, 1))            # thick and thin in turn: light comes through
    a = cv2.GaussianBlur(a.astype(np.float32), (0, 0), 1.4) * 0.92
    h = cv2.GaussianBlur(dens, (0, 0), 9.0)
    gx = cv2.Sobel(h, cv2.CV_32F, 1, 0, ksize=5); gy = cv2.Sobel(h, cv2.CV_32F, 0, 1, ksize=5)
    lit = -(gx * -0.62 + gy * -0.78); lit = lit / (np.percentile(np.abs(lit), 98) + 1e-6)
    t = np.clip(0.6 + 0.5 * lit + 0.15 * (n_mid - 0.5), 0, 1)
    t = cv2.GaussianBlur(np.round(t * 3) / 3, (0, 0), 2.5) * 0.65 + t * 0.35     # broad soft bands, a painter's planes
    warm = np.array([1.0, 0.97, 0.925]); cool = np.array([0.76, 0.765, 0.83])
    rgb = cool * (1 - t[..., None]) + warm * t[..., None]
    return np.dstack([np.clip(rgb, 0, 1), a])


def main(preview=None):
    sheet = np.zeros((ROWS * N, COLS * N, 4), np.float32)
    for i in range(COLS * ROWS):
        r, c = divmod(i, COLS)
        sheet[r * N:(r + 1) * N, c * N:(c + 1) * N] = wisp(1201 + 41 * i)
    # colour under zero coverage bled from the drawing (no dark fringe when the GPU filters the edge)
    a = sheet[..., 3:4]
    col = sheet[..., :3]
    blur = cv2.GaussianBlur(col * a, (0, 0), 6) / np.maximum(cv2.GaussianBlur(a, (0, 0), 6)[..., None], 1e-4)
    sheet[..., :3] = np.where(a > 0.02, col, blur)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(sheet, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT)
    print(f"smoke_puffs: {OUT.relative_to(ROOT)} {sheet.shape[1]}x{sheet.shape[0]}, {COLS * ROWS} billows; "
          f"border alpha max {float(max(sheet[0, :, 3].max(), sheet[:, 0, 3].max(), sheet[N - 1, :, 3].max())):.3f}")
    if preview:
        bg = np.zeros_like(sheet[..., :3]); bg[:] = (0.55, 0.68, 0.86)
        comp = sheet[..., :3] * a + bg * (1 - a)
        Image.fromarray((comp * 255).astype(np.uint8)).save(preview)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--preview") + 1] if "--preview" in sys.argv else None)
