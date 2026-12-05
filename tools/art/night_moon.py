"""Night of the Basin: the moon's face, from NASA's Lunar Reconnaissance Orbiter colour map (public domain).

    ~/.venvs/ochrebound/bin/python -I tools/art/night_moon.py SOURCE.tif

SOURCE is lroc_color_poles_2k.tif from NASA's Scientific Visualization Studio CGI Moon Kit
(https://svs.gsfc.nasa.gov/4720, public domain, credited in Art/Night/CREDITS.json). The near side is projected onto an
orthographic disk (what we see from the Earth), the map's own colour pulled toward the warm ivory grey a painter would
mix, then softened a touch so its detail matches the painted plates around it (no photographic crispness). The disk
sits in the middle half of the square (radius 0.25 of the width): the shader (NightMoon) lights it with tonight's phase
and draws the halo in the rest of the square.

Writes unity/Ochrebound/Assets/Ochrebound/Art/Night/moon_face.png (512 x 512, RGBA, alpha = the disk).
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'unity', 'Ochrebound', 'Assets', 'Ochrebound', 'Art', 'Night')
N = 512
R = 0.25 * N          # disk radius, px
SS = 4                # supersampling per axis for a clean limb


def main(src):
    m = np.asarray(Image.open(src).convert('RGB')).astype(np.float32) / 255.0       # equirectangular, lon -180..180, lat 90..-90
    H, W = m.shape[:2]
    n = N * SS
    ys, xs = np.mgrid[0:n, 0:n].astype(np.float32)
    x = ((xs + 0.5) / SS - N / 2) / R
    y = (N / 2 - (ys + 0.5) / SS) / R
    rr = x * x + y * y
    inside = rr <= 1.0
    z = np.sqrt(np.clip(1.0 - rr, 0, 1))
    lon = np.arctan2(x, z)                      # the near side faces lon 0, lat 0
    lat = np.arcsin(np.clip(y, -1, 1))
    u = (lon / (2 * np.pi) + 0.5) * W
    v = (0.5 - lat / np.pi) * H
    ui = np.clip(u.astype(np.int32), 0, W - 1)
    vi = np.clip(v.astype(np.int32), 0, H - 1)
    col = m[vi, ui]
    col[~inside] = 0
    a = inside.astype(np.float32)
    # down to the final size (box filter: the supersampled limb becomes a clean anti-aliased edge)
    col = col.reshape(N, SS, N, SS, 3).mean(axis=(1, 3))
    a = a.reshape(N, SS, N, SS).mean(axis=(1, 3))
    col = col / np.maximum(a[..., None], 1e-4)
    # the painter's moon: the map's luminance kept (maria dark, highlands pale), its colour mostly let go toward warm ivory
    lum = col @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    lum = lum / max(np.percentile(lum[a > 0.99], 99.5), 1e-4)
    lum = np.clip(0.30 + 0.70 * lum, 0, 1)                                           # the maria never go black
    ivory = np.array([1.0, 0.965, 0.89], np.float32)
    out = lum[..., None] * ivory * 0.85 + col * 0.15
    img = Image.fromarray(np.clip(np.dstack([out, a]) * 255 + 0.5, 0, 255).astype(np.uint8), 'RGBA')
    rgb = img.convert('RGB').filter(ImageFilter.GaussianBlur(0.9))                   # painted, not photographed
    img = Image.merge('RGBA', (*rgb.split(), img.split()[3]))
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, 'moon_face.png'), optimize=True)
    print('moon_face.png', img.size, 'disk radius px', R)


if __name__ == '__main__':
    main(sys.argv[1])
