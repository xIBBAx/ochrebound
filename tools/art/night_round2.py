"""Night of the Basin, round 2: the textures of the survey lantern's beam and the cats' eyes, made from numbers.

    ~/.venvs/ochrebound/bin/python -I tools/art/night_round2.py

Writes into unity/Ochrebound/Assets/Ochrebound/Art/Night/:
  survey_beam.png  the Giant Survey Lantern's shaft in the night air: a wedge from a point (the top of the texture) that
                   widens downward, soft across, brightest in its upper part and thinning as the air scatters it, with
                   faint lengthwise dust (light through hazy air is never a clean gradient). White: tinted where used.
  eye.png          one eye catching the light in the dark: a small hard core and a soft glow round it
"""
import os
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'unity', 'Ochrebound', 'Assets', 'Ochrebound', 'Art', 'Night')
rng = np.random.default_rng(20261205 + 2)


def save(name, rgba):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(rgba * 255 + 0.5, 0, 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name), optimize=True)


def beam(w=256, h=1024, top_share=0.03):
    y = (np.arange(h, dtype=np.float32) + 0.5) / h                 # 0 at the lantern (top), 1 at the far end
    x = (np.arange(w, dtype=np.float32) + 0.5) / w * 2 - 1          # -1..1 across
    X, Y = np.meshgrid(x, y)
    half = top_share + (1 - top_share) * Y                          # the wedge's half-width at each depth (share of half the texture)
    across = np.exp(-0.5 * (X / (0.42 * half)) ** 2)                # soft edges: a Gaussian across the cone
    along = np.clip(Y / 0.05, 0, 1) ** 1.5 * (0.35 + 0.65 * np.exp(-1.6 * Y))   # fades in off the lantern, thins with distance
    # dust: lengthwise streaks that follow the cone's own rays (a function of X/half), slow along the beam
    ray = X / half
    n = np.zeros_like(X)
    for f, a in ((9.0, 0.5), (23.0, 0.3), (51.0, 0.2)):
        ph = rng.uniform(0, 2 * np.pi, 3)
        n += a * np.sin(ray * f + ph[0] + 1.3 * np.sin(Y * 3.1 + ph[1])) * (0.7 + 0.3 * np.sin(Y * 7.0 + ph[2]))
    a = across * along * (1.0 + 0.10 * n)
    a = np.clip(a / a.max(), 0, 1)
    rgba = np.dstack([np.ones_like(a), np.ones_like(a), np.ones_like(a), a])
    save('survey_beam.png', rgba)


def eye(n=32):
    c = (n - 1) / 2
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    r = np.hypot(xx - c, yy - c)
    core = np.clip(2.8 - r, 0, 1)                                    # a hard bright core, about five pixels across
    glow = 0.38 * np.exp(-0.5 * (r / 4.2) ** 2)
    a = np.clip(core + glow, 0, 1) * np.clip((c - r) / 2.0, 0, 1)
    rgba = np.dstack([np.ones_like(a), np.ones_like(a), np.ones_like(a), a])
    save('eye.png', rgba)


if __name__ == '__main__':
    beam()
    eye()
    print('survey_beam.png, eye.png ->', os.path.normpath(OUT))
