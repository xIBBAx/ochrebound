"""Composite ChatGPT's repaint of the Panel 4 reader's-wall notch back into the L4 plate.

The plate had a removed lantern's leftovers behind the swinging lantern sprite: a V notch cut into the wall's top, the
coping missing over it, a flat smear with no plaster texture below, and a faint see-through ghost of the lantern in
the sky. Only that patch is replaced (a soft rounded region, feathered into the untouched wall); the iron bracket's
own opaque pixels are kept; the ghost goes clear wherever the repaint is sky.
Usage: python3 composite.py notch_chatgpt_1.png   (aligned at scale 1.0, shift 0,0 on the untouched wall; input notch_input.png)"""
import sys, numpy as np
from PIL import Image
P = '/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/Panel4/L4.png'
N = P.replace('L4.png', 'L4_n.png')
D = '/mnt/d/ochrebound/ArtDirection/panel4_notch/'
x0, y0, W, H = 2236, 359, 1024, 768
g = np.asarray(Image.open(sys.argv[1]).convert('RGB').resize((W, H), Image.LANCZOS)).astype(np.float32) / 255
plate = np.asarray(Image.open(P)).astype(np.float32) / 255
c = plate[y0:y0 + H, x0:x0 + W].copy()
a = c[..., 3]
sky = np.array([0.68, 0.80, 0.92], np.float32)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)


def box(xa, xb, ya, yb, r, feather):
    """1 inside a rounded box, falling to 0 over `feather` px outside it."""
    dx = np.maximum(np.maximum(xa + r - xx, xx - (xb - r)), 0)
    dy = np.maximum(np.maximum(ya + r - yy, yy - (yb - r)), 0)
    d = np.sqrt(dx * dx + dy * dy) - r
    return np.clip(1 - d / feather, 0, 1)


# the damaged wall (smear, notch, missing coping), and the sky above it where the lantern's ghost hangs
wallpatch = box(450, 680, 362, 600, 40, 36)
skypatch = box(400, 720, 80, 400, 30, 16)
# the repaint's wall: wherever it is not the flat sky (its coping sets the wall's top)
dist = np.sqrt(((g - sky) ** 2).sum(-1))
gwall = np.clip((dist - 0.06) / 0.08, 0, 1)
# the bracket's own opaque iron stays as painted (from its bar's end at x 600; left of it the old lantern's top was
# painted opaque too, a pale-blue fragment, and goes)
keep = ((a > 0.98) & (yy < 345) & (xx >= 600)).astype(np.float32)
w = np.maximum(wallpatch, skypatch) * (1 - keep)
na = a * (1 - w) + gwall * w
nrgb = (c[..., :3] * (a * (1 - w))[..., None] + g * (gwall * w)[..., None]) / np.maximum(na, 1e-4)[..., None]
out = c.copy()
out[..., :3] = np.where(na[..., None] > 1e-4, nrgb, c[..., :3])
out[..., 3] = na
plate[y0:y0 + H, x0:x0 + W] = out
Image.fromarray((np.clip(plate, 0, 1) * 255 + 0.5).astype(np.uint8)).save(P)
# normals: the mended wall faces the camera as the wall beside it does (the plate's own normal on the left wall)
n = np.asarray(Image.open(N)).copy()
cn = n[y0:y0 + H, x0:x0 + W]
face = n[y0 + 480:y0 + 560, x0 + 250:x0 + 380].reshape(-1, n.shape[2]).astype(np.float32).mean(0)
k = (w * gwall)
m = k > 0.02
cn[m] = (cn[m] * (1 - k[m, None]) + face * k[m, None]).astype(n.dtype)
n[y0:y0 + H, x0:x0 + W] = cn
Image.fromarray(n).save(N)
prev = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8))
bg = Image.new('RGBA', prev.size, (255, 0, 255, 255)); bg.alpha_composite(prev); bg.convert('RGB').save(D + 'after_magenta.png')
print('patched px', int((w > 0.5).sum()), 'wall px', int(((w * gwall) > 0.5).sum()), 'face normal', face)
