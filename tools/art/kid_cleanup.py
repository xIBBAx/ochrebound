"""2D clean-up of a child's painted drawings before packing (26 Nov 2026, AGY T6 sweep, verified at 1:1):
  1. detached fragments: ink curls left floating beside Kai's waist in the front-facing turn drawings (a piece of
     paint not joined to the body at alpha >= 0.5, under 4 % of the body, more than 2 px from it) are removed, with the
     faint pixels round them;
  2. holes in the hair: small see-through slits that open in Kai's crown by the goggles when his head tips up (k_pin,
     k_scan, k_back, r_royal, r_titan) - transparent pockets the head's paint encloses, under 250 px, in the top fifth
     of the figure - are filled from the hair round them (colour and normal inpainted, class = the ring's class);
  2b. crown pockets (27 Nov): the same slits walled in at half alpha but joined to the sky by their soft rim
      (crown_notches), which 2. could not see;
  3. trousers through the coat: thin runs (<= 5 px) of cream paint with coat on both sides of the run, where the
     thigh pushes through the coat panel at the stride's extremes, take the coat round them.
Edits art/build/<id>/frames/<clip>/NNN.png, NNN_n.png, NNN_m.png in place (back them up first), packed clips only.

    ~/.venvs/ochrebound/bin/python -I tools/art/kid_cleanup.py kai [--check] [--sheet OUT.png] [--clips a,b] [--fix frag,hole,notch,poke]
  --fix limits what is EDITED (the check still counts and reports every kind). 29 Nov 2026, Ishia: her hair "holes" are
  the open curl loops drawn at her crown and her coat "pokes" are the cream panel her open coat shows down the front
  (both her design, inspected at 1:1); only her stray fragments are defects: kid_cleanup.py ishia --fix frag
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


def crown_notches(a8, mat):
    """27 Nov 2026 (T6 re-check on the shipped atlas): the slits under Kai's goggle strap on his upward looks (k_pin,
    k_scan, k_back, r_royal, r_titan) were still there. They are walled in by paint at the half-alpha line, but
    hair_holes measures holes at alpha < 250, where the soft rim joins them to the sky, so it skipped them. A pocket
    here = a see-through region (alpha < 128) that does not reach the outside, under 400 px, in the top quarter of the
    figure, in the hair (>= 40 % hair round it, under 10 % skin, cream or eye white), with its soft rim. The outline is
    never touched."""
    solid = a8 >= 128
    ys, xs = np.nonzero(solid)
    if ys.size == 0:
        return np.zeros(a8.shape, bool)
    top, bot = ys.min(), ys.max()
    head = np.zeros(a8.shape, bool); head[top:top + int(0.25 * (bot - top))] = True
    n, lb, st, _ = cv2.connectedComponentsWithStats((~solid).astype(np.uint8), 4)
    H, W = a8.shape
    out = np.zeros(a8.shape, bool)
    for i in range(1, n):
        x, y, w, h, ar = st[i]
        if x == 0 or y == 0 or x + w >= W or y + h >= H or ar > 400:
            continue                                  # the sky round the figure, or too big to be a slit
        c = lb == i
        if not (c & head).any():
            continue
        r7 = cv2.dilate(c.astype(np.uint8), np.ones((7, 7), np.uint8)).astype(bool) & ~c & solid
        cl = mat[r7]
        if cl.size == 0 or (cl == HAIR).mean() < 0.4 or np.isin(cl, (1, CREAM, 9)).mean() > 0.1:
            continue                                  # in the hair (with its ink and strap), never by the face
        out |= c
    if out.any():
        # with the pocket's own soft rim (alpha 128-250 round it, or a pale ring stays where it was), never the outline
        outside = np.zeros(a8.shape, bool)
        for i in range(1, n):
            x, y, w, h, ar = st[i]
            if x == 0 or y == 0 or x + w >= W or y + h >= H:
                outside |= lb == i
        near_out = cv2.dilate(outside.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        rim = cv2.dilate(out.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool) & (a8 < 250) & ~near_out
        out |= rim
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


def run(kid, check=False, sheet=None, only=None, fix=("frag", "hole", "notch", "poke")):
    K = kid.capitalize()
    atlas = json.loads((ROOT / f"unity/Ochrebound/Assets/Ochrebound/Art/Characters/{K}/{kid}_atlas.json").read_text())
    clips = [c["name"] for c in atlas["clips"]]
    if only:
        clips = [c for c in clips if c in only]                 # --clips a,b: just these (a newly packed clip)
    tot = {"frag": 0, "hole": 0, "notch": 0, "poke": 0}; shown = []
    for clip in clips:
        d = ROOT / f"art/build/{kid}/frames/{clip}"
        for f in sorted(d.glob("[0-9][0-9][0-9].png")):
            rgba = np.asarray(Image.open(f).convert("RGBA")).copy()
            fn, fm = f.with_name(f.stem + "_n.png"), f.with_name(f.stem + "_m.png")
            nrm = np.asarray(Image.open(fn).convert("RGBA")).copy()
            mk = np.asarray(Image.open(fm).convert("RGB")).copy()
            a8, mat = rgba[..., 3], mk[..., 0]
            fr = fragments(a8); ho = hair_holes(a8, mat); po = coat_pokes(mat) & (a8 >= 128)
            # Kai only: Ishia's see-through pockets up there are the open curl loops drawn above her goggles (27 Nov)
            no = crown_notches(a8, mat) & ~ho if kid == "kai" else np.zeros(a8.shape, bool)
            if not (fr.any() or ho.any() or no.any() or po.any()):
                continue
            tot["frag"] += int(fr.sum()); tot["hole"] += int(ho.sum()); tot["notch"] += int(no.sum()); tot["poke"] += int(po.sum())
            before = rgba.copy()
            if "frag" not in fix: fr = np.zeros_like(fr)
            if "hole" not in fix: ho = np.zeros_like(ho)
            if "notch" not in fix: no = np.zeros_like(no)
            if "poke" not in fix: po = np.zeros_like(po)
            if fr.any():
                rgba[fr, 3] = 0; nrm[fr, 3] = 0; mk[fr] = 0
            if ho.any():
                m8 = ho.astype(np.uint8)
                rgba[..., :3] = cv2.inpaint(rgba[..., :3], m8, 3, cv2.INPAINT_TELEA)
                nrm[..., :3] = cv2.inpaint(nrm[..., :3], m8, 3, cv2.INPAINT_TELEA)
                rgba[ho, 3] = 255; nrm[ho, 3] = 255
                mk[ho, 0] = HAIR; mk[ho, 1] = 0
            if no.any():
                # colour from the paint round the notch only (the sky beyond its mouth joins the mask, so it is never sampled)
                m8 = (no | ((a8 < 128) & cv2.dilate(no.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool))).astype(np.uint8)
                rgba[no, :3] = cv2.inpaint(rgba[..., :3], m8, 4, cv2.INPAINT_TELEA)[no]
                nrm[no, :3] = cv2.inpaint(nrm[..., :3], m8, 4, cv2.INPAINT_TELEA)[no]
                rgba[no, 3] = 255; nrm[no, 3] = 255
                mk[no, 0] = HAIR; mk[no, 1] = 0
            if po.any():
                m8 = cv2.dilate(po.astype(np.uint8), np.ones((3, 1), np.uint8))
                rgba[..., :3] = np.where(m8[..., None] > 0, cv2.inpaint(rgba[..., :3], m8, 3, cv2.INPAINT_TELEA), rgba[..., :3])
                mk[po, 0] = COAT
            if len(shown) < 30 and sheet:
                shown.append((f"{clip}/{f.stem}", before, rgba.copy(), fr | ho | no | po))
            if not check:
                Image.fromarray(rgba, "RGBA").save(f, optimize=True)
                Image.fromarray(nrm, "RGBA").save(fn, optimize=True)
                Image.fromarray(mk, "RGB").save(fm, optimize=True)
    print(f"{kid}: fragments {tot['frag']} px, hair holes {tot['hole']} px, crown notches {tot['notch']} px, coat pokes {tot['poke']} px")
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
    only = set(sys.argv[sys.argv.index("--clips") + 1].split(",")) if "--clips" in sys.argv else None
    fix = tuple(sys.argv[sys.argv.index("--fix") + 1].split(",")) if "--fix" in sys.argv else ("frag", "hole", "notch", "poke")
    run(sys.argv[1], "--check" in sys.argv, sh, only, fix)
