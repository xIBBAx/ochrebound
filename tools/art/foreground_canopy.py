"""The near canopy's pieces (9 Dec 2026): sunlit vines that hang into the top of the street frame on the foreground plane
(Runtime/Game/World/ForegroundCanopy.cs).

Source: painted on a real transparent background, style-locked to the street (its own frame and its own painted vine were
the references), kept in D:/ochrebound-handoff/nb3. This pass makes the game texture:

  * cropped to the painted part (the source's empty lower half is dropped) and sized to 2048 px wide, height padded to a
    multiple of 64 (block compression and mips stay clean);
  * colour bled under every transparent texel from the paint beside it, so the defocus mips (Balanced, Painterly High)
    never pull a dark or black fringe into the leaves: the near-black halo is exactly what retired the old framing leaves;
  * a one-texel clear border, so clamped sampling never smears an edge.

    ~/.venvs/ochrebound/bin/python -I tools/art/foreground_canopy.py
"""
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

SRC = Path("/mnt/d/ochrebound-handoff/nb3")
OUT = Path("/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Resources/Foreground")
PIECES = {"fg_vine_a": "fg_vine_a_v2.png"}   # v1 (dense, cut by its left border) was rejected
WIDTH = 2048


def bleed(rgb, alpha, rounds=24):
    """Pushes the paint outward into the clear texels (repeated 3x3 averaging of the covered ones)."""
    have = (alpha > 0.5).astype(np.float32)
    col = rgb * have[..., None]
    for _ in range(rounds):
        s = cv2.blur(col, (3, 3)) * 9
        n = cv2.blur(have, (3, 3)) * 9
        grow = (have == 0) & (n > 0)
        col[grow] = s[grow] / n[grow][..., None]
        have = np.maximum(have, grow.astype(np.float32))
    # whatever is still unreached takes the mean paint (never black)
    mean = (rgb * (alpha > 0.5)[..., None]).sum((0, 1)) / max(1, (alpha > 0.5).sum())
    col[have == 0] = mean
    return col


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for name, src in PIECES.items():
        im = np.asarray(Image.open(SRC / src).convert("RGBA")).astype(np.float32) / 255
        a = im[..., 3]
        rows = np.nonzero(a.max(1) > 0.03)[0]
        im = im[: rows.max() + 8]
        h = int(round(im.shape[0] * WIDTH / im.shape[1]))
        im = cv2.resize(im, (WIDTH, h), interpolation=cv2.INTER_AREA)
        H = (h + 63) // 64 * 64
        canvas = np.zeros((H, WIDTH, 4), np.float32)
        canvas[:h] = im
        a = canvas[..., 3]
        rgb = bleed(canvas[..., :3], a)
        a[0, :] = 0; a[-1, :] = 0; a[:, 0] = 0; a[:, -1] = 0
        out = np.dstack([rgb, a])
        Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / f"{name}.png")
        lum = (rgb @ np.array([0.299, 0.587, 0.114]))[a > 0.5]
        print(f"{name}.png {WIDTH}x{H}, painted rows {h}, covered {float((a > 0.5).mean()):.3f}, "
              f"paint luminance p5 {np.percentile(lum, 5):.2f} median {np.median(lum):.2f}")


if __name__ == "__main__":
    main()
