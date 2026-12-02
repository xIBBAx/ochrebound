"""Composite ChatGPT's repaint of the Panel 3 street-plate hole (between the scribe's building and the little tower)
back into the plate: only the hole's pixels (fill_mask.npy), aligned by the best small shift on the untouched stone,
the vines' own soft edges kept (old over new), the wall's top taken from where the repaint is not sky."""
import sys, numpy as np
from PIL import Image
P = '/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/Panel3/L4.png'
N = P.replace('L4.png', 'L4_n.png')
D = '/mnt/d/ochrebound-handoff/gap_fix/'
x0, y0, W, H = 640, 560, 768, 512
gen = Image.open(sys.argv[1]).convert('RGB').resize((W, H), Image.LANCZOS)
g = np.asarray(gen).astype(np.float32) / 255
plate = np.asarray(Image.open(P)).astype(np.float32) / 255
c = plate[y0:y0 + H, x0:x0 + W].copy()
a = c[..., 3]
fill = np.load(D + 'fill_mask.npy')
skycol = np.array([0.68, 0.80, 0.92], np.float32)
ref = c[..., :3] * a[..., None] + skycol * (1 - a[..., None])
# the best shift (+-8 px) on opaque stone around the hole, away from it
yy, xx = np.mgrid[0:H, 0:W]
near = (a > 0.98) & ~fill & (abs(xx - 240) < 220) & (abs(yy - 260) < 200)
best = None
for dy in range(-8, 9):
    for dx in range(-8, 9):
        s = np.roll(np.roll(g, dy, 0), dx, 1)
        e = ((s - ref) ** 2)[near].mean()
        if best is None or e < best[0]: best = (e, dx, dy)
print('shift', best)
g = np.roll(np.roll(g, best[2], 0), best[1], 1)
# wall where the repaint is not the flat sky (its top edge is the repaint's own coping)
dist = np.sqrt(((g - skycol) ** 2).sum(-1))
# the region: everything see-through between the scribe's tall block (crop x 60) and the tower's corner (crop x 335);
# the repaint's own coping sets the new wall's top (its sky stayed within 0.03 of the flat blue, so it stays clear)
region = (a < 0.999) & (xx >= 60) & (xx <= 352)   # every fringe pixel too, not only the holes
wall = np.clip((dist - 0.06) / 0.08, 0, 1) * region
na = np.maximum(a, wall)
nrgb = (c[..., :3] * a[..., None] + g * (wall * (1 - a))[..., None]) / np.maximum(na, 1e-4)[..., None]
out = c.copy(); out[..., :3] = np.where(na[..., None] > 0, nrgb, c[..., :3]); out[..., 3] = na
plate[y0:y0 + H, x0:x0 + W] = out
Image.fromarray((np.clip(plate, 0, 1) * 255 + 0.5).astype(np.uint8)).save(P)
# normals: the new wall faces the camera like the tower's flat face (the plate's own normal there)
n = np.asarray(Image.open(N)).copy()
cn = n[y0:y0 + H, x0:x0 + W]
face = n[y0 + 330:y0 + 420, x0 + 400:x0 + 470].reshape(-1, n.shape[2]).astype(np.float32).mean(0)
m = (wall * (1 - a)) > 0.02
cn[m] = (cn[m] * (1 - (wall * (1 - a))[m, None]) + face * (wall * (1 - a))[m, None]).astype(n.dtype)
n[y0:y0 + H, x0:x0 + W] = cn
Image.fromarray(n).save(N)
prev = Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8))
bg = Image.new('RGBA', prev.size, (255, 0, 255, 255)); bg.alpha_composite(prev); bg.convert('RGB').save(D + 'after_magenta.png')
print('wall px', int((wall > 0.5).sum()), 'region', int(region.sum()), 'face normal', face)
