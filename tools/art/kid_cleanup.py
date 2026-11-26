"""2D clean-up of a child's painted drawings before packing (26 Nov 2026, AGY T6 sweep, verified at 1:1):
  1. detached fragments: ink curls left floating beside Kai's waist in the front-facing turn drawings (a piece of
     paint not joined to the body at alpha >= 0.5, under 4 % of the body, more than 2 px from it) are removed, with the
     faint pixels round them;
  2. holes in the hair: small see-through slits that open in Kai's crown by the goggles when his head tips up (k_pin,
     k_scan, k_back, r_royal, r_titan) - transparent pockets the head's paint encloses, under 250 px, in the top fifth
     of the figure - are filled from the hair round them (colour and normal inpainted, class = the ring's class);
  3. trousers through the coat: thin runs (<= 5 px) of cream paint with coat on both sides of the run, where the
     thigh pushes through the coat panel at the stride's extremes, take the coat round them.
Edits art/build/<id>/frames/<clip>/NNN.png, NNN_n.png, NNN_m.png in place (back them up first), packed clips only.

    ~/.venvs/ochrebound/bin/python -I tools/art/kid_cleanup.py kai [--check] [--sheet OUT.png]
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
CREAM, HAIR, COAT = 2, 3, 4


def fragments(a8):
    solid = (a8 >= 128).astype(np.uint8)
    n, lb, st, _ = cv2.connectedComponentsWithStats(solid, 8)
    if n < 3:
        return np.zeros(a8.shape, bool)
    main = 1 + int(np.argmax(st[1:, 4]))
    mm = cv2.dilate((lb == main).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    rm = np.zeros(a8.shape, bool)
    for i in range(1, n):
        if i == main or st[i][4] >= 0.04 * st[main][4]:
            continue
        c = lb == i
        if (c & mm).any():
            continue                                  # touching the body: part of it
        rm |= cv2.dilate(c.astype(np.uint8), np.ones((7, 7), np.uint8)).astype(bool) & ~mm & (a8 > 0)
    return rm


def hair_holes(a8, mat):
    ys, xs = np.nonzero(a8 >= 128)
    if ys.size == 0:
        return np.zeros(a8.shape, bool)
    top, bot = ys.min(), ys.max()
    head = np.zeros(a8.shape, bool); head[top:top + int(0.2 * (bot - top))] = True
    holes = (a8 < 250).astype(np.uint8)                   # with its soft rim (a fill to alpha 128 left an outline)
    n, lb, st, _ = cv2.connectedComponentsWithStats(holes, 4)
    H, W = a8.shape
    out = np.zeros(a8.shape, bool)
    for i in range(1, n):
        x, y, w, h, ar = st[i]
        if x == 0 or y == 0 or x + w >= W or y + h >= H or ar > 250:
            continue                                  # open to the outside, or too big to be a slit
        c = lb == i
        if not (c & head).any():
            continue
        ring = cv2.dilate(c.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool) & ~c
        if (mat[ring] == HAIR).mean() < 0.5 or (a8[c] < 128).sum() == 0:
            continue                                  # a see-through hole in the hair only
        out |= c
    return out


def coat_pokes(mat):
    cr = mat == CREAM
    out = np.zeros(mat.shape, bool)
    H, W = mat.shape
    for y in range(H):
        row = cr[y]
        if not row.any():
            continue
        d = np.diff(np.concatenate([[0], row.astype(np.int8), [0]]))
        for s, e in zip(np.nonzero(d == 1)[0], np.nonzero(d == -1)[0]):
            if e - s <= 5 and s >= 2 and e + 2 <= W and (mat[y, s - 2:s] == COAT).any() and (mat[y, e:e + 2] == COAT).any():
                out[y, s:e] = True
    # a run on its own row is a line of the painting; a poke stands several rows tall
    n, lb, st, _ = cv2.connectedComponentsWithStats(out.astype(np.uint8), 8)
    for i in range(1, n):
        if st[i][3] < 4:
            out[lb == i] = False
    return out


def run(kid, check=False, sheet=None):
    K = kid.capitalize()
    atlas = json.loads((ROOT / f"unity/Ochrebound/Assets/Ochrebound/Art/Characters/{K}/{kid}_atlas.json").read_text())
    clips = [c["name"] for c in atlas["clips"]]
    tot = {"frag": 0, "hole": 0, "poke": 0}; shown = []
    for clip in clips:
        d = ROOT / f"art/build/{kid}/frames/{clip}"
        for f in sorted(d.glob("[0-9][0-9][0-9].png")):
            rgba = np.asarray(Image.open(f).convert("RGBA")).copy()
            fn, fm = f.with_name(f.stem + "_n.png"), f.with_name(f.stem + "_m.png")
            nrm = np.asarray(Image.open(fn).convert("RGBA")).copy()
            mk = np.asarray(Image.open(fm).convert("RGB")).copy()
            a8, mat = rgba[..., 3], mk[..., 0]
            fr = fragments(a8); ho = hair_holes(a8, mat); po = coat_pokes(mat) & (a8 >= 128)
            if not (fr.any() or ho.any() or po.any()):
                continue
            tot["frag"] += int(fr.sum()); tot["hole"] += int(ho.sum()); tot["poke"] += int(po.sum())
            before = rgba.copy()
            if fr.any():
                rgba[fr, 3] = 0; nrm[fr, 3] = 0; mk[fr] = 0
            if ho.any():
                m8 = ho.astype(np.uint8)
                rgba[..., :3] = cv2.inpaint(rgba[..., :3], m8, 3, cv2.INPAINT_TELEA)
                nrm[..., :3] = cv2.inpaint(nrm[..., :3], m8, 3, cv2.INPAINT_TELEA)
                rgba[ho, 3] = 255; nrm[ho, 3] = 255
                mk[ho, 0] = HAIR; mk[ho, 1] = 0
            if po.any():
                m8 = cv2.dilate(po.astype(np.uint8), np.ones((3, 1), np.uint8))
                rgba[..., :3] = np.where(m8[..., None] > 0, cv2.inpaint(rgba[..., :3], m8, 3, cv2.INPAINT_TELEA), rgba[..., :3])
                mk[po, 0] = COAT
            if len(shown) < 12 and sheet:
                shown.append((f"{clip}/{f.stem}", before, rgba.copy(), fr | ho | po))
            if not check:
                Image.fromarray(rgba, "RGBA").save(f, optimize=True)
                Image.fromarray(nrm, "RGBA").save(fn, optimize=True)
                Image.fromarray(mk, "RGB").save(fm, optimize=True)
    print(f"{kid}: fragments {tot['frag']} px, hair holes {tot['hole']} px, coat pokes {tot['poke']} px")
    if sheet and shown:
        tiles = []
        for name, b, a, m in shown:
            ys, xs = np.nonzero(m); y0, y1 = max(0, ys.min() - 40), ys.max() + 40; x0, x1 = max(0, xs.min() - 40), xs.max() + 40
            def over(x):
                im = Image.fromarray(x[y0:y1, x0:x1]); bg = Image.new("RGBA", im.size, (255, 0, 255, 255)); bg.alpha_composite(im); return bg.convert("RGB")
            p, q = over(b), over(a)
            t = Image.new("RGB", (p.size[0] * 2 + 4, p.size[1])); t.paste(p, (0, 0)); t.paste(q, (p.size[0] + 4, 0))
            tiles.append(t.resize((t.size[0] * 2, t.size[1] * 2), Image.NEAREST))
        W = max(t.size[0] for t in tiles); Hh = sum(t.size[1] + 4 for t in tiles)
        sh = Image.new("RGB", (W, Hh), (20, 20, 20)); y = 0
        for t in tiles:
            sh.paste(t, (0, y)); y += t.size[1] + 4
        sh.save(sheet)


if __name__ == "__main__":
    sh = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    run(sys.argv[1], "--check" in sys.argv, sh)
