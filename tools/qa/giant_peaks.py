"""1:1 proof crops of every giant loop at its PEAK extension (owner, 27 Nov 2026: "capture and inspect 1:1 zoomed proof
crops at PEAK motion extension (NOT just frame 0)"), from the videos that ship.

For each loop of the King (G1), the Queen (G2) and Orom-Bael (T): the frame whose drawing reaches highest is composited
over the game's own far view at the giant's place (the sky carried up above the screen's top, so a reach past it shows
as it would on a taller screen), and cut 1:1 round the top of the reach; for the King and the Queen a second 1:1 crop
shows the arch openings (painted robe, props, water) at the loop's middle frame. One sheet per giant in OUT.

    ~/.venvs/ochrebound/bin/python -I tools/qa/giant_peaks.py [OUT] [T,G1,G2]
"""
from __future__ import annotations

import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
A = ROOT / "unity/Ochrebound/Assets"
FB = A / "Ochrebound/Art/HeroFrame/flipbooks"
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "captures/qa/giant_peaks"
VIEW = {"G1": ROOT / "ArtDirection/giants/G1_view_now.png", "G2": ROOT / "ArtDirection/giants/G2_view_now.png",
        "T": ROOT / "ArtDirection/titan/orom/T2_input_full.png"}
PADT = 160


def lin(g):
    return np.where(g <= 0.04045, g / 12.92, ((g + 0.055) / 1.055) ** 2.4)


def frames(mp4, wp, hp):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(mp4), "-vf", "scale=in_range=tv:out_range=pc", "-f", "rawvideo",
                          "-pix_fmt", "rgb24", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.uint8).reshape(-1, 2 * hp, wp, 3)


def comp(view, j, f):
    wp, hp, w_, h_ = j["tex"]; bx, by, bw, bh = j["box"]
    sc = j.get("scale", 1.0) or 1.0
    c = f[hp - h_:hp, :w_].astype(np.float32) / 255
    a = lin(f[2 * hp - h_:2 * hp, :w_, 0].astype(np.float32) / 255)
    if (w_, h_) != (bw, bh):
        c = np.asarray(Image.fromarray((c * 255).astype(np.uint8)).resize((bw, bh), Image.BICUBIC)).astype(np.float32) / 255
        a = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).resize((bw, bh), Image.BICUBIC)).astype(np.float32) / 255
    v = np.pad(view, ((PADT, 0), (0, 0), (0, 0)), mode="edge").copy()
    y0, x0 = by + PADT, bx
    ys, xs = max(0, y0), max(0, x0)
    ye, xe = min(v.shape[0], y0 + bh), min(v.shape[1], x0 + bw)
    sub = v[ys:ye, xs:xe]
    aa = a[ys - y0:ye - y0, xs - x0:xe - x0, None]; cc = c[ys - y0:ye - y0, xs - x0:xe - x0]
    v[ys:ye, xs:xe] = cc * aa + sub * (1 - aa)
    return v, a, (x0, y0)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for g in (sys.argv[2].split(",") if len(sys.argv) > 2 else ("T", "G1", "G2")):
        jp = FB / f"giant_{g}" / f"giant_{g}_video.json"
        j = json.loads(jp.read_text())
        view = np.asarray(Image.open(VIEW[g]).convert("RGB")).astype(np.float32) / 255
        wp, hp, w_, h_ = j["tex"]
        tiles = []
        for lp in j["loops"]:
            F = frames(A / "StreamingAssets" / lp["file"], wp, hp)
            tops = []
            for f in F:
                al = lin(f[2 * hp - h_:2 * hp, :w_, 0].astype(np.float32) / 255) > 0.06
                tops.append(int(np.nonzero(al.any(1))[0].min()) if al.any() else 10 ** 6)
            i = int(np.argmin(tops))
            v, a, (x0, y0) = comp(view, j, F[i])
            sc = j["box"][2] / w_
            ys, xs = np.nonzero(a > 0.06)
            top = y0 + int(ys.min()); cx = x0 + int(np.median(xs[ys < ys.min() + 30]))
            crop = v[max(0, top - 70):top + 230, max(0, cx - 260):cx + 260]
            im = Image.fromarray((np.clip(crop, 0, 1) * 255).astype(np.uint8))
            d = ImageDraw.Draw(im)
            scr = PADT - max(0, top - 70)                     # the screen's top row at the reference camera
            if 0 <= scr < im.height:
                d.line([(0, scr), (im.width, scr)], fill=(255, 0, 0))
            d.text((4, 4), f"{g} {lp['key']} f{i} (peak reach)", fill=(255, 0, 0))
            tiles.append(im)
            if g != "T":
                m = len(F) // 2
                v2, a2, _ = comp(view, j, F[m])
                deck = int(j["deck_y_px"]) + PADT
                c2 = v2[deck:deck + 420, max(0, x0 + 40):x0 + 40 + 520]
                im2 = Image.fromarray((np.clip(c2, 0, 1) * 255).astype(np.uint8))
                ImageDraw.Draw(im2).text((4, 4), f"{g} {lp['key']} f{m} arches", fill=(255, 0, 0))
                tiles.append(im2)
        W = max(t.width for t in tiles); H = max(t.height for t in tiles)
        cols = 2 if g != "T" else 2
        rows = (len(tiles) + cols - 1) // cols
        sh = Image.new("RGB", (cols * (W + 6), rows * (H + 6)), (20, 20, 20))
        for k, t in enumerate(tiles):
            sh.paste(t, ((k % cols) * (W + 6), (k // cols) * (H + 6)))
        p = OUT / f"{g}_peaks.png"
        sh.save(p)
        print(g, len(j["loops"]), "loops ->", p, sh.size)


if __name__ == "__main__":
    main()
