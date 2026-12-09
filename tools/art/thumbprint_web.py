#!/usr/bin/env python3
"""The game's ochre thumbprint (MenuStyle.Thumbprint, the Field Ledger's mark) as a PNG for the web page (9 Dec 2026).

    thumbprint_web.py OUT.png [SIZE=128] [--firm]

The same maths, pixel for pixel, flipped to the PNG's top-down rows (Unity's texture rows run bottom-up). --firm presses
harder (alpha lifted to a^0.6, the pigment a shade deeper): the title folio shows it small on busy ink, where the
ledger's light press disappears.
"""
import sys

import numpy as np
from PIL import Image


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1) if b != a else (x >= b).astype(np.float64)
    return t * t * (3 - 2 * t)


def main():
    out = sys.argv[1]
    args = [a for a in sys.argv[2:] if not a.startswith("--")]
    N = int(args[0]) if args else 128
    firm = "--firm" in sys.argv
    y, x = np.mgrid[0:N, 0:N].astype(np.float64)
    u, v = (x + 0.5) / N * 2 - 1, (y + 0.5) / N * 2 - 1
    cs, sn = 0.96, -0.28
    rx, ry = (u * cs - v * sn) / 0.60, (u * sn + v * cs) / 0.84
    r = np.sqrt(rx * rx + ry * ry)
    ang = np.arctan2(ry, rx)
    edge = 0.88 + 0.04 * np.sin(ang * 3 + 0.8) + 0.03 * np.cos(ang * 5 - 1.1)
    env = 1 - smoothstep(0, 1, np.clip((r - (edge - 0.24)) / 0.24, 0, 1))
    wx, wy = rx - 0.03, ry + 0.14
    wr = np.sqrt(wx * wx * 1.9044 + wy * wy * 0.5184)
    warp = 0.045 * np.sin(wx * 4.2 + wy * 2.4) + 0.03 * wy * wy
    ridge = 0.5 + 0.5 * np.sin((wr + warp) * 34)
    ink = smoothstep(0, 1, np.clip((ridge - 0.38) / (0.72 - 0.38), 0, 1))
    xi, yi = x.astype(np.uint64), y.astype(np.uint64)
    m = np.uint64(0xFFFFFFFF)
    h = ((xi * np.uint64(374761393) + yi * np.uint64(668265263)) & m) ^ np.uint64(0x5BF03635)
    h = (((h ^ (h >> np.uint64(13))) & m) * np.uint64(1274126177)) & m
    grain = ((h ^ (h >> np.uint64(16))) & np.uint64(0xFFFF)).astype(np.float64) / 65536
    press = np.clip(0.82 + 0.18 * np.sin(wx * 3.1 - wy * 2.6) - 0.26 * grain, 0, 1)
    a = np.clip(env * (0.06 + 0.94 * ink) * press, 0, 1)
    a[r >= 0.96] = 0
    c0, c1 = np.array([0xC0, 0x62, 0x2B], np.float64), np.array([0x84, 0x33, 0x15], np.float64)
    t = (ink * 0.75)[..., None]
    rgb = c0 * (1 - t) + c1 * t
    if firm:
        a = a ** 0.6
        rgb = rgb * 0.86
    img = np.dstack([np.clip(rgb, 0, 255), np.clip(a * 255, 0, 255)]).astype(np.uint8)
    Image.fromarray(img[::-1], "RGBA").save(out, optimize=True)
    print(out, N, "px")


if __name__ == "__main__":
    main()
