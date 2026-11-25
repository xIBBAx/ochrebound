"""The King's and the Queen's robes below the aqueduct's deck, made as solid as the rest of them (25 Nov 2026, the live
audit D-02/D-03: "~65 % translucent"; the drawings' coverage there is solid, >92 % of pixels fully opaque, but the robe
seen through the arches was painted as if through fog: half the contrast of the same robe above the parapet (King L std
3.7 -> 2.7 going down vs 6.8 above, Queen 4.0 -> 2.0 vs 7.8) and a cold haze cast, so it read as a see-through ghost
behind crisp stone at the same depth).

Below the deck, row by row: the lightness and the chroma are spread back out around the row's own mean (a gain fitted
on the rest drawing: the robe above the deck's contrast over a straight-line fit of the contrast below it, capped), and
the cold cast is taken back toward the robe above. The gain ramps in over the first 30 rows under the deck line, which
the deck's own stone hides, so no line can show. The same transform for the rest drawing and every frame of every
video; nothing else changes (coverage, timing, size, the encode settings of tools/art/giants.py).

    ~/.venvs/ochrebound/bin/python -I tools/art/giant_dehaze.py test            (before/after sheet, writes nothing)
    ~/.venvs/ochrebound/bin/python -I tools/art/giant_dehaze.py apply BACKUPDIR [G1,G2] (rest.png + videos, backed up;
        rerun-safe: always from the backed-up originals)
"""
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
BOOKS = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
SA = ROOT / "unity/Ochrebound/Assets/StreamingAssets/giants"
GAIN_CAP = 2.2
RAMP = 30
# leftovers of the hem extension that are not robe (content px of the packed drawing: x0, y0, x1, y1): the King's lower
# right piece carried a pale slice of a white building with dark windows beside his robe (it slid with his layer, not
# the city's): coverage 0 there, 2 px soft
CUTS = {"G1": [(507, 452, 10 ** 4, 10 ** 4)]}


def cut_alpha(key, a):
    a = a.copy()
    for x0, y0, x1, y1 in CUTS.get(key, []):
        h, w = a.shape
        m = np.zeros((h, w), np.float32); m[y0:min(h, y1), x0:min(w, x1)] = 1.0
        m = cv2.GaussianBlur(m, (0, 0), 1.0)
        a = a * (1.0 - np.clip(m * 1.5, 0, 1))
    return a


def meta(key):
    j = json.loads((BOOKS / f"giant_{key}" / f"giant_{key}_video.json").read_text())
    wp, hp, w_, h_ = j["tex"]
    dy = int(round(j["deck_y_px"] - j["box"][1]))
    return j, wp, hp, w_, h_, dy


def gain_curve(rgb, a, dy, h_):
    """Per content row: the gain that brings the robe's lightness spread below the deck up to the robe's above it."""
    lab = cv2.cvtColor(rgb.astype(np.float32), cv2.COLOR_RGB2LAB)
    L = lab[..., 0]
    solid = a > 0.95
    ab = solid[dy - 140:dy - 10]
    target = float(L[dy - 140:dy - 10][ab].std())
    ys, ss = [], []
    for y in range(dy + 10, h_ - 10, 8):
        m = solid[y:y + 16]
        if m.sum() > 400:
            ys.append(y + 8); ss.append(float(L[y:y + 16][m].std()))
    k, b = np.polyfit(np.array(ys, float), np.array(ss, float), 1)
    rows = np.arange(h_, dtype=np.float32)
    fit = np.maximum(k * rows + b, 1.0)
    g = np.clip(target / fit, 1.0, GAIN_CAP)
    ramp = np.clip((rows - dy) / RAMP, 0, 1); ramp = ramp * ramp * (3 - 2 * ramp)
    g = 1.0 + (g - 1.0) * ramp
    g[rows < dy] = 1.0
    a_ref = float(lab[..., 1][dy - 140:dy - 10][ab].mean()); b_ref = float(lab[..., 2][dy - 140:dy - 10][ab].mean())
    return g.astype(np.float32), target, (a_ref, b_ref), (k, b)


def transform(rgb, a, g, ref):
    """rgb float 0..1 (content rows), a coverage; g per row. Returns the restored rgb (only where covered)."""
    lab = cv2.cvtColor(rgb.astype(np.float32), cv2.COLOR_RGB2LAB)
    w = (a > 0.3).astype(np.float32)
    out = lab.copy()
    # each row's own means (over covered px), smoothed down the rows so one row never jumps against its neighbours
    for c in range(3):
        s = (lab[..., c] * w).sum(1); n = w.sum(1)
        m = np.where(n > 20, s / np.maximum(n, 1), np.nan)
        idx = np.arange(len(m)); ok = ~np.isnan(m)
        if ok.sum() < 2:
            return rgb
        m = np.interp(idx, idx[ok], m[ok]).astype(np.float32)
        m = cv2.GaussianBlur(m[:, None], (1, 0), 12).ravel()
        gg = g if c == 0 else 1.0 + (g - 1.0) * 0.8
        out[..., c] = m[:, None] + (lab[..., c] - m[:, None]) * gg[:, None]
        if c > 0:   # the cold cast back toward the robe above, as much as the haze took the contrast
            out[..., c] += (ref[c - 1] - m[:, None]) * (1.0 - 1.0 / g[:, None]) * 0.5
    res = cv2.cvtColor(out, cv2.COLOR_LAB2RGB)
    k = np.clip((a - 0.02) / 0.3, 0, 1)[..., None]
    return np.clip(res * k + rgb * (1 - k), 0, 1)


def test():
    S = Path("/tmp/claude-1000/-mnt-d/1693e70c-ea62-5cf1-ae29-f2c35bf20a6e/scratchpad")
    tiles = []
    for key in ("G1", "G2"):
        j, wp, hp, w_, h_, dy = meta(key)
        im = np.asarray(Image.open(BOOKS / f"giant_{key}" / "rest.png").convert("RGBA")).astype(np.float32) / 255
        c = im[hp - h_:, :w_]
        g, target, ref, fit = gain_curve(c[..., :3], c[..., 3], dy, h_)
        new = transform(c[..., :3], c[..., 3], g, ref)
        print(key, "target std %.2f" % target, "gain at deck+60 %.2f, bottom %.2f" % (g[dy + 60], g[-20]), "fit", np.round(fit, 4))
        bg = np.float32([0.75, 0.82, 0.9])
        for x in (c[..., :3], new):
            comp = x * c[..., 3:4] + bg * (1 - c[..., 3:4])
            tiles.append(Image.fromarray((comp * 255).astype(np.uint8)).resize((w_ // 2, h_ // 2)))
    W = sum(t.width for t in tiles); H = max(t.height for t in tiles)
    sh = Image.new("RGB", (W, H)); x = 0
    for t in tiles:
        sh.paste(t, (x, 0)); x += t.width
    sh.save(S / "dehaze_test.jpg", quality=88)


def apply(backup, keys="G1,G2"):
    backup = Path(backup); backup.mkdir(parents=True, exist_ok=True)
    for key in keys.split(","):
        j, wp, hp, w_, h_, dy = meta(key)
        rp = BOOKS / f"giant_{key}" / "rest.png"
        if not (backup / f"{key}_rest.png").exists():
            shutil.copy(rp, backup / f"{key}_rest.png")
        im = np.asarray(Image.open(backup / f"{key}_rest.png").convert("RGBA")).astype(np.float32) / 255
        c = im[hp - h_:, :w_]
        g, target, ref, fit = gain_curve(c[..., :3], c[..., 3], dy, h_)
        out = im.copy(); out[hp - h_:, :w_, :3] = transform(c[..., :3], c[..., 3], g, ref)
        out[hp - h_:, :w_, 3] = cut_alpha(key, c[..., 3])
        Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(rp)
        print(f"{key}: rest done (gain {g[dy + 60]:.2f} .. {g[-20]:.2f})", flush=True)
        for lp in j["loops"]:
            src = SA / Path(lp["file"]).name
            bk = backup / src.name
            if not bk.exists():
                shutil.copy(src, bk)
            raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(bk), "-vf", "scale=in_color_matrix=bt709:in_range=tv",
                                  "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True, check=True).stdout
            fr = np.frombuffer(raw, np.uint8).reshape(-1, 2 * hp, wp, 3)
            tmp = Path(tempfile.mkdtemp(prefix=f"dehaze_{key}_", dir="/tmp/claude-1000"))
            for i, f in enumerate(fr):
                x = f.astype(np.float32) / 255
                col = x[:hp]; al = x[hp:, :, 1]
                al = np.where(al <= 0.04045, al / 12.92, ((al + 0.055) / 1.055) ** 2.4)
                cc = col[hp - h_:, :w_]
                col = col.copy(); col[hp - h_:, :w_] = transform(cc, al[hp - h_:, :w_], g, ref)
                low = x[hp:].copy()
                if key in CUTS:                                    # the cut, in the sRGB-encoded coverage half
                    al2 = al.copy(); al2[hp - h_:, :w_] = cut_alpha(key, al[hp - h_:, :w_])
                    enc = np.where(al2 <= 0.0031308, al2 * 12.92, 1.055 * np.power(np.clip(al2, 0, 1), 1 / 2.4) - 0.055)
                    low = np.repeat(enc[..., None], 3, 2).astype(np.float32)
                Image.fromarray((np.clip(np.concatenate([col, low], 0), 0, 1) * 255 + 0.5).astype(np.uint8)).save(tmp / f"{i:04d}.png")
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmp / "%04d.png"),
                            "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
                            "-c:v", "libx264", "-preset", "slow", "-crf", "12", "-tune", "animation", "-profile:v", "high",
                            "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv",
                            "-movflags", "+faststart", "-an", str(src)], check=True)
            shutil.rmtree(tmp)
            print(f"{key} {src.name}: {len(fr)} frames restored", flush=True)


if __name__ == "__main__":
    if sys.argv[1] == "test":
        test()
    else:
        apply(*sys.argv[2:4])
