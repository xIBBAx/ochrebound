"""Ashkar-Dun's crest (9 Dec 2026): the far mend over the Scar (Art/HeroFrame/vista/mend_ashkar_ridge.png, made by
tools/art/vista_far_mend.py) was cut from a repaint where his body hid that slope, so between the two painted peaks its
crest came out ruler-flat (rows 312..328 for 900 px, a pale strip on top) and crossed his knuckles as one straight
line: the "mist shelf" under the Eastern Titan.

This pass only lowers that crest (never raises it, so no new paint is needed) along the valley the repaint already
holds: a broken saddle that his two hands grip (cols ~1235..1430 and ~1795..2005) and a shallow dip under his beard,
kept above his mist waist (GiantLit fades his lowest 17 %, ridge row ~384 and below). The edge gets the same soft ramp
as the painted peaks beside it and a little rock roughness, so no straight run is left.

It reads the committed mend from git (HEAD, through the LFS filter), so it can be run again without compounding. Run it after
vista_far_mend.py whenever that is re-run.

    ~/.venvs/ochrebound/bin/python -I tools/art/ashkar_crest.py
"""
import io
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
REL = "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/vista/mend_ashkar_ridge.png"
SPAN = (1090, 2045)                # the flat run between the peaks' slopes (measured: top rows 312..328)
# (column, crest row) in the mend's own pixels; 320 px per metre, row 0 = 7.42 m on his plane
CREST = [(1090, 300), (1150, 333), (1260, 346), (1350, 343), (1440, 356), (1530, 371), (1620, 375),
         (1700, 367), (1790, 352), (1880, 345), (1960, 334), (2045, 300)]
RAMP = 9.0                          # rows from clear to solid, like the painted peaks' edge (19 -> 241 over ~11 rows)


def octave_noise(n, seed, waves):
    rng = np.random.default_rng(seed)
    x = np.arange(n, dtype=np.float64)
    out = np.zeros(n)
    for wl, amp in waves:
        k = max(2, int(n / wl) + 2)
        pts = rng.uniform(-1, 1, k)
        out += amp * np.interp(x / wl, np.arange(k), pts)
    return out


def main():
    raw = subprocess.run(["git", "-C", str(ROOT), "cat-file", "--filters", f"HEAD:{REL}"], capture_output=True, check=True).stdout
    im = np.asarray(Image.open(io.BytesIO(raw)).convert("RGBA")).astype(np.float32)
    H, W = im.shape[:2]
    a = im[..., 3] / 255.0
    c0, c1 = SPAN
    cols = np.arange(c0, c1)
    px, py = zip(*CREST)
    crest = np.interp(cols, px, py)
    crest += octave_noise(len(cols), 9, [(70, 4.0), (26, 2.5), (9, 1.2)])
    # fade the change in at both joins so the painted slopes continue untouched
    w = np.clip(np.minimum(cols - c0, c1 - 1 - cols) / 40.0, 0, 1)
    rows = np.arange(H, dtype=np.float32)[:, None]
    old_top = np.array([np.argmax(a[:, c] > 0.5) for c in cols], np.float32)
    new_top = np.maximum(old_top, old_top + (crest - old_top) * w)    # only ever lowers
    t = np.clip((rows - new_top[None, :]) / RAMP + 0.5, 0, 1)
    mask = t * t * (3 - 2 * t)
    a[:, c0:c1] = np.minimum(a[:, c0:c1], mask)
    im[..., 3] = a * 255.0
    out = Image.fromarray(np.clip(im + 0.5, 0, 255).astype(np.uint8), "RGBA")
    out.save(ROOT / REL)
    run = np.diff(np.round(new_top)).astype(int)
    longest, cur = 0, 0
    for d in run:
        cur = cur + 1 if d == 0 else 0
        longest = max(longest, cur)
    print(f"crest lowered over cols {c0}..{c1}: rows {new_top.min():.0f}..{new_top.max():.0f}, longest level run {longest + 1} px")


if __name__ == "__main__":
    main()
