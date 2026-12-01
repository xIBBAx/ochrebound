"""The Eastern Scar's ridge (owner, 28 Nov 2026): Ashkar-Dun (giant_TA, the ugly, weathered first Titan) floated in open
sky above the far aqueduct. This paints the stone he rises from, out of the basin's own paint:

  * the crest is the real painted silhouette of the far range (Art/HeroFrame/L1.png, the gouache mountains), bent into a
    saddle under his chin with a rock shoulder either side, so his two stone hands grip the crest and his mist waist sits
    behind it;
  * the paint inside is that same range's brushwork, regraded (per channel, in Lab) to his own lower body, so the ridge
    and the Titan are one mass of rock in one air;
  * the foot of the ridge dissolves into the valley haze and both ends taper into it, so no edge of the sprite is ever
    seen (0 border clips), and a darker cleft under him is the Scar.

Output (beside his packs): flipbooks/giant_TA/ridge.png + ridge.json (local placement in his own metres: the builder
parents it to him, so it shares his plane, his parallax and his culling, drawn just in front of his base).

    ~/.venvs/ochrebound/bin/python -I tools/art/east_ridge.py
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path("/mnt/d/ochrebound")
HF = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
TA = HF / "flipbooks/giant_TA"
SRC = HF / "L1.png"
SRC_BOX = (490, 190, 1150, 640)       # one continuous stretch of the range: peaks and slopes, no buildings or left edge streak (measured)
ROCK_ROWS = 120                        # only the rock just under the crest (no trees, no towns)

# the ridge in Ashkar-Dun's local metres (pivot = his drawing's top-left, y down negative); his drawing is 4.96 x 1.42 m
X0, X1 = -2.6, 7.6                     # 10.2 m wide: a range, not a mound
TOP, BOTTOM = -0.50, -3.30             # down past the far aqueduct's arches (world ~4.2 m)
SADDLE_Y, SADDLE_X = -0.98, (1.05, 3.75)   # broken basalt saddle under his chin (above TA video bottom edge); his hands grip its rises
SHOULDER_Y, SHOULDER_X = -0.62, (0.15, 4.75)
END_Y = -1.95


def lab(rgb):
    from skimage import color
    return color.rgb2lab(np.clip(rgb, 0, 1))


def rgb_from(labimg):
    from skimage import color
    return np.clip(color.lab2rgb(labimg), 0, 1)


def main():
    meta = json.loads((TA / "giant_TA_video.json").read_text())
    ppm = meta["ppm_tex"]
    rest = np.asarray(Image.open(TA / "rest.png").convert("RGBA")).astype(np.float32) / 255
    H0, W0 = rest.shape[:2]
    # his lower body's colour (the band just above the mist waist, where he is solid)
    band = rest[int(H0 * 0.62):int(H0 * 0.84)]
    m = band[..., 3] > 0.9
    tgt = lab(band[..., :3][m].reshape(-1, 1, 3)).reshape(-1, 3)
    t_mean, t_std = tgt.mean(0), tgt.std(0)

    src = np.asarray(Image.open(SRC).convert("RGBA").crop(SRC_BOX)).astype(np.float32) / 255
    sh, sw = src.shape[:2]
    W, H = int(round((X1 - X0) * ppm)), int(round((TOP - BOTTOM) * ppm))
    # the source's own crest (first painted row per column), smoothed a touch: the painterly irregularity we keep
    crest_src = np.array([np.argmax(src[:, x, 3] > 0.5) if (src[:, x, 3] > 0.5).any() else sh for x in range(sw)], np.float32)
    crest_src = np.convolve(np.pad(crest_src, 12, mode="edge"), np.ones(25) / 25, mode="same")[12:-12]   # no cliffs
    jag = (crest_src - crest_src.mean()) / max(1.0, crest_src.std())          # unitless roughness

    xs_m = X0 + (np.arange(W) + 0.5) / ppm
    def base_profile(x):
        # 1 Dec 2026: sculpted broken basalt saddle instead of a flat straight bar between (1.05,-1.09) and (3.75,-1.09):
        # two rocky knolls where his hands grip (1.15 and 3.30), dipping into an uneven scar cleft beneath his jaw (2.35),
        # so no ruler-straight horizontal line ever cuts across his chin or wrists
        pts = [(X0, END_Y), (SHOULDER_X[0] - 1.6, -1.12), (SHOULDER_X[0], SHOULDER_Y),
               (0.75, -0.82), (1.22, -0.92), (1.78, -1.01), (2.35, -1.04), (2.92, -0.99), (3.42, -0.91), (4.05, -0.80),
               (SHOULDER_X[1], SHOULDER_Y), (SHOULDER_X[1] + 1.7, -1.15), (X1, END_Y)]
        px, py = zip(*pts)
        # Smooth cubic-like pass over the control profile before adding real mountain rock crags
        raw = np.interp(x, px, py)
        k = max(5, int(round(0.28 * ppm)))
        return np.convolve(np.pad(raw, k, mode="edge"), np.ones(2 * k + 1) / (2 * k + 1), mode="same")[k:-k]
    prof = base_profile(xs_m)
    # natural craggy rock roughness from the painted range across the entire crest (never flattened to a straight line)
    jx = np.interp(np.linspace(0, sw - 1, W), np.arange(sw), jag)
    crag = 0.045 * np.sin(xs_m * 3.1 + 0.7) + 0.025 * np.sin(xs_m * 7.4 + 2.1)
    calm = np.clip((np.abs(xs_m - 2.35) - 0.95) / 0.75, 0, 1)
    crest_m = prof + 0.13 * jx * (0.48 + 0.52 * calm) + crag * (1.0 - 0.4 * calm)
    crest_px = (TOP - crest_m) * ppm                                          # rows from the canvas top

    # paint: the range's brushwork, tiled across (mirrored so it never repeats visibly), sampled with the crest as its own
    # crest so the slopes run down from the ridge line as they do in the plate
    out = np.zeros((H, W, 4), np.float32)
    for x in range(W):
        sx = min(sw - 1, int(x * sw / W))                                    # one continuous stretch: never mirrored or tiled
        c0 = crest_src[sx]
        ys = np.arange(H) - crest_px[x]                                       # rows below this column's crest
        u = np.maximum(ys, 0) * (ROCK_ROWS / (H * 0.62))
        u = np.abs(((u / ROCK_ROWS) + 1) % 2 - 1) * ROCK_ROWS                   # ping-pong through the rock band: no stretched rows
        sy = np.clip(c0 + 4 + u, 0, sh - 1).astype(int)
        out[:, x, :3] = src[sy, sx, :3]
        out[:, x, 3] = (ys >= 0).astype(np.float32)
    # regrade to his stone (Lab mean/std per channel), the whole ridge one material with him
    L = lab(out[..., :3])
    msk = out[..., 3] > 0.5
    s_mean, s_std = L[msk].mean(0), L[msk].std(0) + 1e-6
    # his values and calmer hues; then the air: in the frame (WorldLit lighting, measured on editor stills 28 Nov 2026)
    # the graded ridge read ~160 luminance against his body ~197 and the far aqueduct ~179, i.e. nearer than both. The
    # ridge stands at his depth behind the aqueduct, so it is lifted to sit between them (+L*) and warmed toward his stone
    AIR_L, AIR_B = 13.0, 2.0
    L = (L - s_mean) / s_std * (t_std * np.array([0.82, 0.42, 0.42])) + t_mean + np.array([AIR_L, 0.0, AIR_B])
    rgb = rgb_from(L)
    rgb = np.stack([np.asarray(Image.fromarray((rgb[..., c] * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(3))) for c in range(3)], -1).astype(np.float32) / 255   # no stray specks
    # the Scar: a cool shadowed cleft under him, deepening with depth below the saddle
    yy, xx = np.mgrid[0:H, 0:W]
    xm = X0 + (xx + 0.5) / ppm; ym = TOP - (yy + 0.5) / ppm
    cleft = np.exp(-((xm - 2.45) / 0.55) ** 2) * np.clip((SADDLE_Y - ym) / 1.2, 0, 1)
    rgb = rgb * (1 - 0.22 * cleft[..., None]) + np.array([0.33, 0.37, 0.46]) * 0.22 * cleft[..., None]
    # aerial haze toward the foot (the valley's air, sampled from the plate's lowest painted haze) and alpha out
    haze = src[int(sh * 0.92):, :, :3][src[int(sh * 0.92):, :, 3] > 0.9].mean(0)
    depth = np.clip((crest_m[None, :] - ym) / (crest_m[None, :] - BOTTOM), 0, 1)
    rgb = rgb * (1 - 0.5 * depth[..., None] ** 1.6) + haze * 0.5 * depth[..., None] ** 1.6
    alpha = out[..., 3] * np.clip((1.0 - depth) / 0.35, 0, 1) ** 0.8              # dissolves into the haze at the foot
    ends = np.clip(np.minimum(xm - X0, X1 - xm) / 1.4, 0, 1)
    alpha *= ends ** 1.3                                                        # tapers into the air at both ends
    a_img = Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1))   # the plate's soft paint edge
    alpha = np.asarray(a_img).astype(np.float32) / 255
    # any texel far darker than the rock around it (a speck carried over from the plate: a bird, a flag) is painted out
    lum = rgb @ np.array([0.299, 0.587, 0.114])
    solid = alpha > 0.04
    floor = np.percentile(lum[solid], 1) - 0.12
    bad = (solid & (lum < floor)).astype(np.uint8)
    if bad.any():
        import cv2
        bad = cv2.dilate(bad, np.ones((5, 5), np.uint8))
        rgb = cv2.inpaint((rgb * 255).astype(np.uint8), bad * 255, 6, cv2.INPAINT_TELEA).astype(np.float32) / 255
        print("painted out", int(bad.sum()), "dark specks")
    # colour bleed under the soft edge: texels below half cover take the colour of the rock beside them, so filtering
    # and mipmaps never pull a dark or sky-coloured fringe into the silhouette
    import cv2
    thin = (alpha < 0.5).astype(np.uint8)
    rgb = cv2.inpaint((np.clip(rgb, 0, 1) * 255).astype(np.uint8), thin * 255, 4, cv2.INPAINT_TELEA).astype(np.float32) / 255
    rgba = np.dstack([rgb, alpha])
    rgba[0, :, 3] = 0; rgba[-1, :, 3] = 0; rgba[:, 0, 3] = 0; rgba[:, -1, 3] = 0   # never a painted border texel
    img = Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA")
    img.save(TA / "ridge.png")
    (TA / "ridge.json").write_text(json.dumps({
        "version": 1, "file": "ridge.png", "ppm": ppm, "local_top_left_m": [X0, TOP], "size_m": [X1 - X0, TOP - BOTTOM],
        "order_offset": 1, "source": "Art/HeroFrame/L1.png box " + str(SRC_BOX) + ", regraded to giant_TA rest.png (tools/art/east_ridge.py)",
        "saddle_m": [SADDLE_X[0], SADDLE_X[1], SADDLE_Y]}, indent=1))
    print("ridge.png", img.size, "border alpha max", float(max(rgba[0, :, 3].max(), rgba[-1, :, 3].max(), rgba[:, 0, 3].max(), rgba[:, -1, 3].max())))


if __name__ == "__main__":
    main()
