#!/usr/bin/env python3
"""Prints the soundtrack's jackets: OCHRE-00, the bound folio, and one for every piece.

    ~/.venvs/ochrebound/bin/python -I tools/audio/build_soundtrack_covers.py [--only 03 ...] [--proof DIR] [--no-depth]

Each starts from its key art (art/soundtrack/key/key_NN.png: Ishia, Kai, the giants and the titan as they are in the game
and its film; art/soundtrack/README.md says how each was made). This script grades it, letters it in struck metal from the
game's own typeface and engraved wordmark, presses the Proof-Seal's wax into it, and writes:

  Resources/Soundtrack/Covers/ochre_NN.png             the printed jacket, 1024 x 1024 (the shelf, and before the rest lands)
  StreamingAssets/soundtrack/jackets/ochre_NN_art.jpg   the picture alone         } what OchreLivingJacket brings to life,
                                   /ochre_NN_type.png  the lettering alone       } fetched only when the folio is opened
                                   /ochre_NN_depth.png depth (R), lights (G), cloth (B) }
                                   /ochre_NN_wall.jpg  the same colours far out of focus, for the room's wall

The depth is read from the picture by Depth Anything V2 (small, Apache 2.0; --depth-model, or OCHRE_DEPTH_MODEL). Without
the model the depth already on disk is kept. Deterministic.
"""
import argparse
import hashlib
import os
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, features
from scipy.ndimage import distance_transform_edt, gaussian_filter, sobel

ROOT = Path(__file__).resolve().parents[2]
A = ROOT / "unity/Ochrebound/Assets/Ochrebound"
KEY, OUT, LIVE = ROOT / "art/soundtrack/key", A / "Resources/Soundtrack/Covers", ROOT / "unity/Ochrebound/Assets/StreamingAssets/soundtrack/jackets"
ROMAN, ITALIC = A / "Fonts/CormorantGaramond-SemiBold.otf", A / "Fonts/CormorantGaramond-SemiBoldItalic.otf"
S, ART = 2048, 1254                                   # composed at 2048; the living layers keep the key art's own size
GOLD = [(0.0, (0xFF, 0xF1, 0xC8)), (0.36, (0xE8, 0xBC, 0x6C)), (0.56, (0xB8, 0x7C, 0x30)), (0.74, (0xE4, 0xB4, 0x62)), (1.0, (0x7C, 0x48, 0x18))]
MOON = [(0.0, (0xF6, 0xFA, 0xFF)), (0.38, (0xB8, 0xC8, 0xE4)), (0.58, (0x6E, 0x84, 0xB4)), (0.76, (0xA8, 0xBA, 0xDC)), (1.0, (0x38, 0x4A, 0x78))]
BONE = [(0.0, (0xFF, 0xF8, 0xE8)), (0.5, (0xEC, 0xDC, 0xBC)), (0.64, (0xD6, 0xBC, 0x90)), (1.0, (0xA0, 0x78, 0x48))]
ROSE = [(0.0, (0xFF, 0xF6, 0xEC)), (0.4, (0xF2, 0xCF, 0xB4)), (0.6, (0xC2, 0x86, 0x66)), (0.78, (0xEC, 0xC2, 0xA2)), (1.0, (0x7A, 0x48, 0x3A))]
OXBLOOD = (0x9E, 0x2A, 0x1A)


def rng(s): return np.random.default_rng(int(hashlib.sha256(s.encode()).hexdigest()[:8], 16))
def arr(i): return np.asarray(i, np.float32) / 255.0
def img(a): return Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))


def noise(seed, sigma):
    n = rng(seed).normal(size=(S // 2, S // 2)).astype(np.float32); n = gaussian_filter(n, sigma / 2, mode="wrap"); n = np.asarray(Image.fromarray(n).resize((S, S), Image.BICUBIC)); return n / n.std()


# ---------------------------------------------------------------- the type

def line(text, size, face=ROMAN, track=0.0, bold=0):
    """A line of type as a mask, trimmed to its ink. track in ems; bold in pixels of extra weight all round."""
    f = ImageFont.truetype(str(face), size); lining = {"features": ["lnum"]} if features.check("raqm") else {}; w = sum(f.getlength(c) for c in text) + abs(track) * size * len(text) + size
    m = Image.new("L", (int(w), int(size * 1.7)), 0); d = ImageDraw.Draw(m); x = size * 0.4
    for k, c in enumerate(text):
        d.text((x, size * 0.2), c, 255, font=f, stroke_width=bold, **lining)
        kern = f.getlength(text[k:k + 2]) - f.getlength(c) - f.getlength(text[k + 1:k + 2]) if k + 1 < len(text) else 0
        x += f.getlength(c) + track * size + kern
    return m.crop(m.getbbox())


def fit(text, width, track=0.0, weight=0.0, face=ROMAN):
    """The largest line that is this wide. weight is extra stroke, as a fraction of the type's size."""
    size = 400; size = max(8, int(size * width / line(text, size, face, track, int(400 * weight)).width)); return line(text, size, face, track, int(size * weight))


class Sheet:
    """The lettering's own transparent sheet."""

    def __init__(self): self.rgb = np.zeros((S, S, 3), np.float32); self.a = np.zeros((S, S), np.float32)

    def lay(self, rgb, a):
        """Colour over what is there, kept straight (a transparent edge holds the colour laid at it, not black)."""
        k = a[..., None]; top = a + self.a * (1 - a); safe = np.maximum(top, 1e-5)[..., None]
        self.rgb = (rgb * k + self.rgb * self.a[..., None] * (1 - k)) / safe; self.a = top

    @staticmethod
    def at(mask, x, y, anchor="lt"):
        m = Image.new("L", (S, S), 0); w, h = mask.size; x -= {"l": 0, "c": w / 2, "r": w}[anchor[0]]; y -= {"t": 0, "m": h / 2, "b": h}[anchor[1]]; m.paste(mask, (round(x), round(y))); return arr(m)

    def struck(self, mask, x, y, anchor, ramp, seed, depth=7.0):
        """Lettering struck in metal: bevelled edges that catch a light from the upper left, worn faces, a hard dark edge and
        a soft dark bed so it reads over any picture."""
        m = self.at(mask, x, y, anchor); ys = np.nonzero(m.max(1) > 0.5)[0]; y0, y1 = ys[0], ys[-1]
        bed = gaussian_filter(m, 26) * 1.5 + gaussian_filter(m, 8) * 0.8; self.lay(np.zeros((S, S, 3)) + np.array([0.02, 0.012, 0.01]), np.clip(bed, 0, 0.80))
        edge = np.clip(gaussian_filter(np.maximum(m, 0), 3.2) * 3.4, 0, 1); self.lay(np.zeros((S, S, 3)) + np.array([0.045, 0.022, 0.012]), edge)
        d = distance_transform_edt(m > 0.5); h = depth * (1 - np.exp(-d / depth)); h = gaussian_filter(h, 1.3) + 0.10 * noise(seed + "dent", 7) * (m > 0.5)
        gx, gy = sobel(h, 1) / 8, sobel(h, 0) / 8; nz = 1.0 / np.sqrt(gx * gx + gy * gy + 1); lam = np.clip((gx * 0.50 + gy * 0.66 + 0.56) * nz, 0, 1.4)
        t = np.clip((np.arange(S) - y0) / max(1, y1 - y0), 0, 1); c = np.stack([np.interp(t, [p for p, _ in ramp], [q[k] / 255 for _, q in ramp]) for k in range(3)], -1)[:, None, :]
        wear = noise(seed, 3.4); face = c * (0.42 + 0.86 * lam)[..., None] + (np.clip(lam - 0.80, 0, 1) ** 2 * 2.2)[..., None] * np.array([1.0, 0.95, 0.82])
        face *= (1 - 0.12 * np.clip(wear - 1.3, 0, 1) - 0.12 * np.clip(noise(seed + "s", 14), 0, 1))[..., None]
        self.lay(np.clip(face, 0, 1), m)

    def plain(self, mask, x, y, anchor, colour, seed="p", shadow=0.8):
        m = self.at(mask, x, y, anchor)
        if shadow: self.lay(np.zeros((S, S, 3)) + np.array([0.02, 0.012, 0.01]), np.clip(gaussian_filter(m, 12) * 1.8 * shadow, 0, 0.75))
        self.lay(np.zeros((S, S, 3)) + np.array(colour) / 255.0, m * (1 - 0.35 * np.clip(noise(seed, 1.6) - 1.6, 0, 1)))

    def stamp(self, x, y, size):
        """The Proof-Seal, in wax."""
        p = Image.open(ROOT / "unity/Ochrebound/Assets/StreamingAssets/soundtrack/parts/seal.png").convert("RGBA").resize((size, size), Image.LANCZOS).rotate(-11, Image.BICUBIC)
        full = Image.new("RGBA", (S, S)); full.paste(p, (round(x - size / 2), round(y - size / 2))); a = arr(full); sh = np.roll(gaussian_filter(a[..., 3], 12), (9, 6), (0, 1)); self.lay(np.zeros((S, S, 3)), np.clip(sh * 0.8, 0, 0.7)); self.lay(a[..., :3] * 0.98, a[..., 3])

    def image(self): return img(np.concatenate([np.clip(self.rgb, 0, 1), self.a[..., None]], -1))


# ---------------------------------------------------------------- the jackets

JACKETS = {
    #      small line          the line                  metal  where              what the picture needs
    "00": dict(pre=None, main="OCHREBOUND", ramp=GOLD, side="c", floor=0.62, gain=(1.03, 1.0, 0.97), contrast=1.06, title="ORIGINAL SOUNDTRACK"),
    "01": dict(pre="THE COLOSSUS", main="RESTS", ramp=ROSE, side="l", floor=0.40, gain=(1.0, 1.0, 1.0), contrast=1.05),
    "02": dict(pre="THE", main="OLD QUARTER", ramp=GOLD, side="l", floor=0.74, gain=(1.03, 1.0, 0.95), contrast=1.05),
    "03": dict(pre="OF THE BASIN", main="NIGHT", ramp=MOON, side="r", floor=0.66, gain=(1.0, 1.0, 1.04), contrast=1.06, under=True),
    "04": dict(pre="BEYOND THE", main="CLOUD CITADEL", ramp=ROSE, side="r", floor=0.60, gain=(1.0, 1.0, 1.0), contrast=1.05),
    "05": dict(pre="BENEATH THE", main="OCHRE ARCH", ramp=GOLD, side="c", floor=0.66, gain=(1.0, 0.99, 0.97), contrast=1.04),
    "06": dict(pre=None, main="OCHRE AND STONE", ramp=BONE, side="c", floor=0.72, gain=(1.02, 1.0, 0.96), contrast=1.04),
    "07": dict(pre=None, main="LOFI AGAIN", ramp=BONE, side="l", floor=0.60, gain=(1.0, 1.0, 1.0), contrast=1.04),
}


def picture(k, spec):
    """The key art, graded, its foot let down into the dark for the lettering."""
    p = KEY / f"key_{k}.png"
    if not p.is_file(): raise SystemExit(f"no key art for jacket {k}: {p}")
    a = arr(Image.open(p).convert("RGB").resize((ART, ART), Image.LANCZOS)); a = np.clip((a - 0.42) * spec["contrast"] + 0.42, 0, 1) * np.array(spec["gain"])
    y = np.linspace(0, 1, ART)[:, None]; foot = np.clip((y - 0.66) / 0.30, 0, 1); foot = foot * foot * (3 - 2 * foot) * spec["floor"]; a = a * (1 - foot[..., None]) + np.array([0.030, 0.018, 0.016]) * foot[..., None]
    g = rng("grain" + k).normal(size=(ART, ART)).astype(np.float32); g = gaussian_filter(g, 0.6); return np.clip(a * (1 + 0.020 * (g / g.std()))[..., None], 0, 1)


def lettering(k, spec):
    s = Sheet(); catalog = f"OCHRE-{k}"; edge, side = 118, spec["side"]; x = {"l": edge, "r": S - edge, "c": S // 2}[side]; ramp = spec["ramp"]
    if k == "00":
        wm = Image.open(A / "Resources/Menu/wordmark.png").convert("RGBA").getchannel("A"); w = S - 2 * 104; wm = wm.resize((w, round(wm.height * w / wm.width)), Image.LANCZOS)
        wm = wm.filter(ImageFilter.MaxFilter(5))
        s.struck(wm, S / 2, 1586, "ct", ramp, k, 6.0); s.plain(line(spec["title"], 86, ROMAN, 0.40, 1), S / 2, 1800, "ct", (0xF4, 0xE2, 0xBE), k)
    else:
        weight = 0.011; wide = {"01": 940, "02": 1812, "03": 1120, "04": 1812, "05": 1560, "06": 1812, "07": 1500}[k]; main = fit(spec["main"], wide, 0.02, weight); base = 1862
        if spec["pre"]:
            size = {"01": 150, "03": 104}.get(k, 96); pre = line(spec["pre"], size, ROMAN, 0.16 if k == "01" else 0.30, 2)
            if spec.get("under"):                                                         # the small line goes beneath, as wide as the large
                pre = fit(spec["pre"], main.width - 8, 0.30, 0.006); s.struck(pre, x, base, side + "b", ramp, k + "pre", 4.0); base -= pre.height + 46
        s.struck(main, x, base, side + "b", ramp, k)
        if spec["pre"] and not spec.get("under"):
            s.struck(pre, x + (6 if side == "l" else 0), base - main.height - 42, side + "b", ramp, k + "pre", 4.0)
    # the foot: whose it is, and its number under the Proof-Seal
    if k != "00": s.plain(line("OCHREBOUND", 50, ROMAN, 0.34, 1), edge, 1944, "lm", (0xEA, 0xD8, 0xB6), k + "o", 0.6)
    else: s.plain(line("The Sound Folio", 62, ITALIC), edge, 1944, "lm", (0xEA, 0xD8, 0xB6), k + "o", 0.6)
    s.plain(line(catalog, 50, ROMAN, 0.20, 1), S - edge - 138, 1944, "rm", (0xEA, 0xD8, 0xB6), k + "c", 0.6); s.stamp(S - edge - 34, 1940, 132)
    return s


# ---------------------------------------------------------------- depth

def depth_of(a, model):
    import onnxruntime as ort
    N = 518; x = np.asarray(img(a).resize((N, N), Image.BICUBIC), np.float32) / 255; x = (x - np.array([0.485, 0.456, 0.406])) / np.array([0.229, 0.224, 0.225])
    s = ort.InferenceSession(str(model), providers=["CPUExecutionProvider"]); d = np.squeeze(s.run(None, {s.get_inputs()[0].name: x.transpose(2, 0, 1)[None].astype(np.float32)})[0])
    lo, hi = np.percentile(d, 1.5), np.percentile(d, 98.5); d = np.clip((d - lo) / max(hi - lo, 1e-6), 0, 1); return gaussian_filter(np.asarray(Image.fromarray(d.astype(np.float32)).resize((512, 512), Image.BICUBIC)), 1.6)


def lights_of(a):
    """The picture's own lights: what is bright and warm, or simply very bright."""
    b = np.asarray(img(a).resize((512, 512), Image.LANCZOS), np.float32) / 255; l = b @ np.array([0.30, 0.59, 0.11], np.float32); warm = np.clip((b[..., 0] - b[..., 2]) * 2.2, 0, 1)
    st = lambda v, e0, e1: (lambda t: t * t * (3 - 2 * t))(np.clip((v - e0) / (e1 - e0), 0, 1)); return gaussian_filter(np.maximum(st(l, 0.50, 0.92) * warm, 0.6 * st(l, 0.86, 1.0)), 2.2)


def cloth_of(a, near):
    """What the wind can move: the red scarves, where they stand forward of the rest."""
    b = np.asarray(img(a).resize((512, 512), Image.LANCZOS), np.float32) / 255; mx, mn = b.max(-1), b.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-3)
    hue = np.where(mx == b[..., 0], (b[..., 1] - b[..., 2]) / np.maximum(mx - mn, 1e-3), 9.0)                      # red's side of the wheel, in sixths
    m = np.clip((sat - 0.42) / 0.20, 0, 1) * np.clip((0.30 - np.abs(hue - 0.06)) / 0.14, 0, 1) * np.clip((mx - 0.10) / 0.12, 0, 1) * np.clip((near - 0.22) / 0.2, 0, 1)
    m = gaussian_filter(np.clip(gaussian_filter(m, 4) * 1.5 - 0.16, 0, 1), 4); return np.clip(m, 0, 1)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--only", nargs="*"); ap.add_argument("--proof"); ap.add_argument("--no-depth", action="store_true"); ap.add_argument("--depth-model", default=os.environ.get("OCHRE_DEPTH_MODEL", "/mnt/d/ochrebound-tools/models/depth_anything_v2_small.onnx")); a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True); LIVE.mkdir(parents=True, exist_ok=True)
    for k, spec in JACKETS.items():
        if a.only and k not in a.only: continue
        pic = picture(k, spec); s = lettering(k, spec); ty = s.image()
        img(pic).save(LIVE / f"ochre_{k}_art.jpg", quality=90, subsampling=0, optimize=True, progressive=False)
        small = ty.resize((ART, ART), Image.LANCZOS); small.save(LIVE / f"ochre_{k}_type.png", optimize=True)
        dp = LIVE / f"ochre_{k}_depth.png"
        if not a.no_depth and Path(a.depth_model).is_file(): d = depth_of(pic, a.depth_model)
        elif dp.is_file(): d = arr(Image.open(dp))[..., 0]
        else: d = np.full((512, 512), 0.5, np.float32)
        img(np.stack([d, lights_of(pic), cloth_of(pic, d)], -1)).save(dp, optimize=True)
        wall = arr(img(pic).resize((192, 192), Image.BOX)); wall = np.stack([gaussian_filter(wall[..., c], 13, mode="nearest") for c in range(3)], -1); img(wall).save(LIVE / f"ochre_{k}_wall.jpg", quality=92)
        flat = img(pic).resize((S, S), Image.LANCZOS).convert("RGBA"); flat = Image.alpha_composite(flat, ty).convert("RGB")
        flat.resize((1024, 1024), Image.LANCZOS).save(OUT / f"ochre_{k}.png", optimize=True)
        if a.proof: Path(a.proof).mkdir(parents=True, exist_ok=True); flat.save(Path(a.proof) / f"ochre_{k}.jpg", quality=92)
        n = sum((LIVE / f"ochre_{k}_{e}").stat().st_size for e in ("art.jpg", "type.png", "depth.png", "wall.jpg")); print(f"OCHRE-{k}: jacket {(OUT / f'ochre_{k}.png').stat().st_size / 1e6:.2f} MB, living layers {n / 1e6:.2f} MB", flush=True)


if __name__ == "__main__":
    main()
