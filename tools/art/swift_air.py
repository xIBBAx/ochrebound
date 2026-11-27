"""The Kiln-Swifts' wings whole (27 Nov 2026, the border audit: fx_swift_0, the wings-up frame of the swifts that leave
Old Kiln Square's flues, had both wingtips running flat into the sprite's top edge at alpha 146; the owner: "no video,
flipbook or sprite can ever clip a limb").

Each wing is a tapered stroke. In the rows nearest the cut its centre line and width are fitted (least squares) and
the stroke is carried on past the edge along that line, its width tapering to nothing at the rate the wing narrows
there (never slower than over 10 rows), with its own cross-section and colour; then every swift frame gets the same
12 px of clear air above and below, so the three frames keep one size and the body stays on its pivot (0.5, 0.5).

    ~/.venvs/ochrebound/bin/python -I tools/art/swift_air.py [--check]
"""
from __future__ import annotations

import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
W_ = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/World"
BACK = ROOT / "ArtDirection/fx_pre_air"
AIR = 12
FIT = 8


def extend_up(im):
    """im: RGBA float (H, W, 4), wings cut at row 0. Returns (AIR + H, W, 4) with the tips carried on above."""
    H, W = im.shape[:2]
    out = np.zeros((H + AIR, W, 4), np.float32); out[AIR:] = im
    a = im[..., 3]
    for xs in (slice(0, W // 2), slice(W // 2, W)):
        x0 = xs.start
        rows = []
        for r in range(FIT):
            cols = np.nonzero(a[r, xs] > 0.3)[0]
            if len(cols):
                rows.append((r, x0 + cols.min(), x0 + cols.max()))
        if len(rows) < 3 or rows[0][0] != 0:
            continue
        r_ = np.array([q[0] for q in rows], np.float32)
        c_ = np.array([(q[1] + q[2]) / 2 for q in rows], np.float32)
        w_ = np.array([q[2] - q[1] + 1 for q in rows], np.float32)
        kc = np.polyfit(r_, c_, 1); kw = np.polyfit(r_, w_, 1)
        w0 = np.polyval(kw, 0.0)
        rate = max(kw[0], w0 / 10.0)                     # width lost per row going up (>= over 10 rows)
        # the cross-section of row 0 round its centre, resampled to each new width
        c0 = float(np.polyval(kc, 0.0)); half0 = max(1.0, w0 / 2 + 2)
        xx = np.arange(W, dtype=np.float32)
        prof_a = np.interp((xx - c0) / half0, np.linspace(-1.5, 1.5, 61),
                           np.interp(c0 + np.linspace(-1.5, 1.5, 61) * half0, xx, a[0]))
        col0 = im[0, int(np.clip(round(c0), 0, W - 1)), :3]
        for k in range(1, AIR + 1):
            r = -k
            wk = w0 - rate * k
            if wk <= 0.4:
                break
            ck = float(np.polyval(kc, r)); hk = max(0.5, wk / 2 + 2)
            ak = np.interp((xx - ck) / hk, np.linspace(-1.5, 1.5, 61), np.interp(c0 + np.linspace(-1.5, 1.5, 61) * half0, xx, a[0]))
            ak = np.where(np.abs(xx - ck) <= hk * 1.5, ak, 0) * (xs.start <= xx) * (xx < xs.stop)
            row = AIR - k
            sel = ak > out[row, :, 3]
            out[row, sel, 3] = ak[sel]
            out[row, sel, :3] = col0
    return out


def main(check):
    files = [W_ / f"fx_swift_{i}.png" for i in range(3)]
    for p in files:
        im = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255
        top = int((im[0, :, 3] > 15 / 255).sum())
        new = extend_up(im) if top else np.pad(im, ((AIR, 0), (0, 0), (0, 0)))
        new = np.pad(new, ((0, AIR), (0, 0), (0, 0)))        # the same air below: the body stays centred
        a = new[..., 3]
        edge = max(int((a[0] > 15 / 255).sum()), int((a[-1] > 15 / 255).sum()), int((a[:, 0] > 15 / 255).sum()), int((a[:, -1] > 15 / 255).sum()))
        ys = np.nonzero((a > 15 / 255).any(1))[0]
        print(f"{p.name}: {im.shape[1]}x{im.shape[0]} -> {new.shape[1]}x{new.shape[0]}; top px before {top}; edge px after {edge}; "
              f"nearest to top {ys.min()} px")
        if check:
            continue
        BACK.mkdir(parents=True, exist_ok=True)
        if not (BACK / p.name).exists():
            shutil.copy(p, BACK / p.name)
        Image.fromarray((np.clip(new, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(p)


if __name__ == "__main__":
    main("--check" in sys.argv)
