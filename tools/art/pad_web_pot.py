#!/usr/bin/env python3
"""Pad a painted sprite to power-of-two sides so the web build can block-compress it (BC7) WITH its mipmaps.

WebGL only takes a block-compressed texture when every mip level's sides are multiples of 4, so an NPOT painting with mips
ships raw RGBA32 (OchreboundBuild.WebTextures logs these). Padding never resamples or moves a pixel: the painting stays at the
bottom-left (Unity's sprite origin), new columns go to the right and new rows to the top.

  --mode transparent : new texels are fully transparent (for paintings whose right and top borders are already alpha 0;
                       refused otherwise). The sprite keeps Single mode and its (0,0) pivot: the content stays where it was
                       and the extra quad area shades nothing (WorldLit discards alpha 0).
  --mode edge        : new texels repeat the last column/row (what texture clamp already samples at the border), for
                       paintings that are opaque to their edges. The sprite must then be imported with a sub-rect equal to
                       the original size (OchreboundBuild / WorldPainterly contentRect), so its geometry is unchanged.

Writes the padded PNG in place (keeps a .unpadded.png copy unless --no-backup) and prints the original size, which is the
sprite rect to use. Refuses files that are already a power of two.

  python3 -I tools/art/pad_web_pot.py --mode edge unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/vista/parapet.png
"""
import argparse, shutil, sys
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None


def pot(n):
    p = 1
    while p < n:
        p *= 2
    return p


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--mode', choices=['transparent', 'edge'], required=True)
    ap.add_argument('--no-backup', action='store_true')
    ap.add_argument('png', nargs='+')
    a = ap.parse_args()
    for path in a.png:
        im = Image.open(path).convert('RGBA')
        w, h = im.size
        W, H = pot(w), pot(h)
        if (W, H) == (w, h):
            print(f'{path}: already {w}x{h}, power of two: skipped')
            continue
        px = np.asarray(im)
        if a.mode == 'transparent' and (px[0, :, 3].max() > 0 or px[:, -1, 3].max() > 0):
            sys.exit(f'{path}: top row or right column is not fully transparent: use --mode edge')
        out = np.zeros((H, W, 4), dtype=np.uint8)
        top = H - h                       # PNG rows run top-down; Unity's origin is bottom-left: content goes to the bottom rows
        out[top:, :w] = px
        if a.mode == 'edge':
            out[top:, w:] = px[:, -1:, :]               # repeat the right column
            out[:top, :] = out[top:top + 1, :]          # repeat the (new) top row, corner included
        if not a.no_backup:
            shutil.copy2(path, path[:-4] + '.unpadded.png')
        Image.fromarray(out, 'RGBA').save(path, optimize=True)
        print(f'{path}: {w}x{h} -> {W}x{H} ({a.mode}); sprite rect = (0, 0, {w}, {h})')


if __name__ == '__main__':
    main()
