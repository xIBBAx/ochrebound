"""Painted textures the engine draws at runtime, made with the same gouache rules as the characters.

    ~/.venvs/ochrebound/bin/python tools/art/gen_textures.py

scarf_tail.png  Ishia's knitted wool scarf tail as a ribbon strip (u along the tail, v across), with ink
                edges, a gold embroidered border and a fringe at the end.
paper.png       tileable cotton-rag paper grain for the world-space paper layer.
stone.png       tileable ochre stone for test-room ground and ledges.
"""
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Textures"
SPEC = json.loads((ROOT / "art/spec/characters/ishia.json").read_text())
STYLE = json.loads((ROOT / "art/spec/style.json").read_text())


def hexrgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255.0


def tile_noise(h, w, cell, seed, octaves=3):
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        gh, gw = max(2, h // cell), max(2, w // cell)
        g = rng.standard_normal((gh, gw)).astype(np.float32)
        g = np.tile(g, (3, 3))
        up = cv2.resize(g, (w * 3, h * 3), interpolation=cv2.INTER_CUBIC)[h:2 * h, w:2 * w]
        out += amp * up
        total += amp
        amp *= 0.5
        cell = max(2, cell // 2)
    return out / total


def scarf():
    W, H = 512, 64
    base = hexrgb(SPEC["palette"]["scarf"])
    gold = hexrgb(SPEC["palette"]["embroidery"])
    # match the rigged maquette's painted wool (its measured class medians), not the old palette
    meta = ROOT / "art/build/ishia/passes/stand/meta.json"
    if meta.exists():
        cr = json.loads(meta.read_text()).get("class_rgb", {})
        if "scarf" in cr:
            base = np.clip(np.array(cr["scarf"]) * 1.12, 0, 1)
        if "embroidery" in cr:
            gold = np.clip(np.array(cr["embroidery"]) * 1.25, 0, 1)
    ink = hexrgb(STYLE["ink"]["color"])
    u = np.linspace(0, 1, W)[None, :].repeat(H, 0)
    v = np.linspace(0, 1, H)[:, None].repeat(W, 1)
    knit = 0.5 + 0.5 * np.sin(u * W * 0.55 + np.sin(v * 9) * 0.6)
    n = tile_noise(H, W, 16, 3)
    col = base[None, None, :] * (0.9 + 0.08 * knit[..., None] + 0.05 * n[..., None])
    # light falls on the upper edge of the strip, shadow on the lower: gouache bands, not gradients
    shade = np.where(v < 0.35, 1.03, np.where(v > 0.72, 0.78, 0.92))
    col *= shade[..., None]
    border = ((np.abs(v - 0.16) < 0.035) | (np.abs(v - 0.84) < 0.035)) & (u < 0.9)
    stitch = (np.sin(u * W * 0.9) > -0.2)
    col[border & stitch] = gold * 0.95
    # ornamental band before the fringe: a stitched lozenge chain, as on the owner's character sheet
    band = (u > 0.76) & (u < 0.87)
    ub = (u - 0.76) / 0.11
    loz = np.abs((ub * 4) % 1 - 0.5) * 2 + np.abs(v - 0.5) * 2.2
    col[band & (np.abs(loz - 0.9) < 0.16)] = gold
    col[band & ((np.abs(ub - 0.03) < 0.03) | (np.abs(ub - 0.97) < 0.03))] = gold * 0.9
    edge = np.minimum(v, 1 - v) * H
    line = np.clip(1.6 - edge, 0, 1)
    col = col * (1 - line[..., None]) + ink * line[..., None]
    alpha = np.ones((H, W), np.float32)
    # fringe: separate strands after u = 0.9
    fr = u > 0.9
    strands = (np.sin(v * 40 * np.pi) > -0.1).astype(np.float32)
    ragged = 0.9 + 0.1 * np.clip((tile_noise(H, W, 4, 9) + 0.5), 0, 1)
    alpha = np.where(fr, strands * (u < ragged), 1.0)
    col = np.where(fr[..., None], base * 0.85, col)
    rgba = np.dstack([np.clip(col, 0, 1), alpha])
    Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / "scarf_tail.png")


def paper():
    S = 1024
    n1 = tile_noise(S, S, 64, 11)
    n2 = tile_noise(S, S, 8, 12, octaves=2)
    fibre = tile_noise(S, S, 3, 13, octaves=1)
    base = hexrgb("#efe5cf")
    v = 1 + 0.025 * n1 + 0.018 * n2 + 0.012 * fibre
    col = base[None, None, :] * v[..., None]
    Image.fromarray((np.clip(col, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(OUT / "paper.png")


def stone():
    S = 512
    base = hexrgb("#c98f55")
    n = tile_noise(S, S, 48, 21)
    m = tile_noise(S, S, 12, 22)
    blocks = ((np.arange(S)[:, None] % 128) < 3) | (((np.arange(S)[None, :] + (np.arange(S)[:, None] // 128) * 64) % 192) < 3)
    col = base[None, None, :] * (0.92 + 0.07 * n[..., None] + 0.04 * m[..., None])
    col[blocks] = col[blocks] * 0.72
    Image.fromarray((np.clip(col, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(OUT / "stone.png")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    scarf()
    paper()
    stone()
    print("textures ->", OUT)
