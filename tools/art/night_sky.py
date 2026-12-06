"""Night of the Basin: the textures of the night sky, made from numbers so they can be remade exactly.

    ~/.venvs/ochrebound/bin/python -I tools/art/night_sky.py

Writes into unity/Ochrebound/Assets/Ochrebound/Art/Night/:
  night_wash.png    the sky's night colour, deep Prussian blue at the top to a warm charcoal umber at the horizon,
                    with a gouache grain (never a flat digital gradient)
  stars_a.png       the steady stars (most of them), magnitudes from faint dust to a few bright ones
  stars_b.png       a second, sparser set that breathes in and out against the first (the twinkle)
  moon.png          a waxing crescent with its halo, the light that rims the town
  streak.png        a shooting star: a bright head and a tail that thins and cools
  glow.png          a soft round light (windows, lanterns, embers), tinted where it is used
  window.png        a lit window pane: a soft-edged rectangle, warmest and brightest low down where the lamp stands
  shade_v.png       a vertical fade (clear at the top, full at the bottom): the bridge face falling into the night
Every star field fades out toward the horizon, where the haze and the town's own light take over.
"""
import os
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'unity', 'Ochrebound', 'Assets', 'Ochrebound', 'Art', 'Night')
rng = np.random.default_rng(20261205)


def save(name, arr):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(arr * 255 + 0.5, 0, 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name), optimize=True)


def smooth_noise(h, w, scale, octaves=4):
    out = np.zeros((h, w), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        gh, gw = max(2, int(h / scale) + 2), max(2, int(w / scale) + 2)
        g = rng.random((gh, gw)).astype(np.float32)
        img = Image.fromarray((g * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        out += amp * (np.asarray(img, np.float32) / 255.0)
        total += amp
        amp *= 0.5
        scale /= 2.0
    return out / total


# 1. The night wash: 1024 x 512, stretched across the sky's width (tiles horizontally: the grain wraps)
# Deep midnight Prussian zenith into stormy indigo horizon so the whole night reads as midnight (not dusk/evening)
# while keeping mountain silhouettes and distant giants legible (NightAir.hlsl samples these exact stops).
WASH_GAIN = 1.0
H, W = 512, 1024
y = np.linspace(0, 1, H)[:, None]                                  # 0 top .. 1 horizon
top = np.array([0.020, 0.032, 0.088])                              # obsidian midnight Prussian
mid = np.array([0.048, 0.072, 0.165])                              # deep nocturnal indigo
low = np.array([0.095, 0.112, 0.205])                              # stormy slate-indigo
hor = np.array([0.148, 0.140, 0.215])                              # faint basin mist on the horizon
t1 = np.clip(y / 0.55, 0, 1)[..., None]
t2 = np.clip((y - 0.55) / 0.30, 0, 1)[..., None]
t3 = np.clip((y - 0.85) / 0.15, 0, 1)[..., None]
col = top * (1 - t1) + mid * t1
col = col * (1 - t2) + low * t2
col = col * (1 - t3) + hor * t3
col = np.broadcast_to(col, (H, W, 3)).copy()
# Tileable horizontal gouache cloud grain (seamless wrap across Plane L0)
grain = smooth_noise(H, W, 64) - 0.5
fine = smooth_noise(H, W, 6, 2) - 0.5
col *= (1 + 0.12 * grain[..., None] + 0.04 * fine[..., None])
col *= WASH_GAIN
wash = np.dstack([col, np.ones((H, W), np.float32)])
save('night_wash.png', wash)


# 2. Stars: 2048 x 1024, transparent, soft discs; the horizon third fades them out
def star_field(n, bright_share, seed_shift):
    Hs, Ws = 1024, 2048
    a = np.zeros((Hs, Ws), np.float32)
    c = np.zeros((Hs, Ws, 3), np.float32)
    yy, xx = np.mgrid[-4:5, -4:5]
    for i in range(n):
        x = rng.integers(4, Ws - 5)
        yv = rng.random() ** 1.35                                  # more stars high up
        ys = int(4 + yv * (Hs - 9))
        mag = rng.random()
        if mag > 1 - bright_share:
            r, peak = rng.uniform(1.2, 1.8), 1.0
        else:
            r, peak = rng.uniform(0.6, 1.1), rng.uniform(0.45, 1.0)
        k = peak * np.exp(-(xx ** 2 + yy ** 2) / (2 * r * r))
        warm = rng.random()
        tint = np.array([1.0, 0.95, 0.86]) if warm > 0.7 else np.array([0.86, 0.92, 1.0]) if warm < 0.3 else np.array([1.0, 1.0, 1.0])
        sl = (slice(ys - 4, ys + 5), slice(x - 4, x + 5))
        a[sl] = np.maximum(a[sl], k)
        c[sl] = np.where((k > 0.02)[..., None], tint, c[sl])
    fade = np.clip(1 - (np.linspace(0, 1, Hs) - 0.62) / 0.33, 0, 1)[:, None]
    a *= fade
    c[a < 0.004] = 1.0
    return np.dstack([c, a])


save('stars_a.png', star_field(1700, 0.06, 0))
save('stars_b.png', star_field(460, 0.14, 1))


# 3. The moon: a waxing crescent with a wide soft halo, 256 x 256
S = 256
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
cx = cy = S / 2
d = np.hypot(xx - cx, yy - cy)
R = 30.0
disc = np.clip(R - d + 0.8, 0, 1)
shadow = np.clip(R * 0.96 - np.hypot(xx - (cx - 11), yy - (cy - 4)) + 0.8, 0, 1)   # the dark limb, offset to the left
crescent = disc * (1 - shadow)
window = np.clip(1 - d / (S / 2), 0, 1) ** 1.5                     # every glow reaches zero inside the square
halo = (0.50 * np.exp(-((d / 50.0) ** 2)) + 0.20 * np.exp(-((d / 105.0) ** 2))) * window
ma = np.clip(crescent + halo * (1 - crescent), 0, 1)               # the halo runs on behind the dark limb (earthshine)
mc = np.where((crescent > 0.05)[..., None], np.array([1.0, 0.98, 0.92]), np.array([0.80, 0.86, 1.0]))
save('moon.png', np.dstack([mc, ma]))


# 4. The shooting star: 512 x 32, head on the right
L, T = 512, 32
xs = np.linspace(0, 1, L)[None, :]
ys = np.linspace(-1, 1, T)[:, None]
width = 0.10 + 0.55 * xs ** 1.6
core = np.exp(-(ys / width) ** 2 * 3.0) * (xs ** 2.2)
head = np.exp(-(((xs - 0.985) / 0.018) ** 2) - (ys / 0.35) ** 2 * 2.0)
sa = np.clip(core * 0.85 + head, 0, 1)
sc = np.dstack([np.ones((T, L)), 0.94 + 0.06 * xs + 0 * ys, 0.82 + 0.18 * xs + 0 * ys])
save('streak.png', np.dstack([sc, sa]))


# 5. A soft round light, 128 x 128, white (tinted where used)
# Smooth radial taper ensures alpha reaches exact 0 before the quad border (eliminating box-edge bands under halation).
S = 128
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
d = np.hypot(xx - S / 2 + 0.5, yy - S / 2 + 0.5) / (S / 2)
taper = np.clip((1.0 - d) / 0.22, 0.0, 1.0)
taper = taper * taper * (3.0 - 2.0 * taper)
ga = np.clip(np.exp(-(d / 0.42) ** 2) * 0.9 + np.exp(-(d / 0.85) ** 2) * 0.25, 0, 1) * taper
save('glow.png', np.dstack([np.ones((S, S)), np.ones((S, S)), np.ones((S, S)), ga]))

# 6. A vertical fade, 16 x 256, white (tinted where used): alpha 0 at the top to 1 at the bottom, eased
Hv = 256
t = np.linspace(0, 1, Hv)[:, None]
av = np.broadcast_to(t * t * (3 - 2 * t), (Hv, 16))
save('shade_v.png', np.dstack([np.ones((Hv, 16)), np.ones((Hv, 16)), np.ones((Hv, 16)), av]))

# 7. A lit window pane, 64 x 96, white (tinted where used): soft-edged, brighter toward the sill
Wp, Hp = 64, 96
xx = np.abs(np.linspace(-1, 1, Wp))[None, :]
yy = np.linspace(-1, 1, Hp)[:, None]                                # -1 top .. +1 sill
edge = np.clip((1 - xx) / 0.22, 0, 1) * np.clip((1 - np.abs(yy)) / 0.16, 0, 1)
edge = edge * edge * (3 - 2 * edge)
fall = 0.62 + 0.38 * (yy + 1) / 2                                   # the lamp is low in the room
pa = np.clip(edge * fall, 0, 1)
save('window.png', np.dstack([np.ones((Hp, Wp)), np.ones((Hp, Wp)), np.ones((Hp, Wp)), pa]))

print('night textures written to', os.path.normpath(OUT))
