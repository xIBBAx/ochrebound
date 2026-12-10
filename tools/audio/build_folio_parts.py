#!/usr/bin/env python3
"""Cuts the Sound Folio's machine parts out of their four sheets.

    ~/.venvs/ochrebound/bin/python -I tools/audio/build_folio_parts.py --sheets DIR

DIR holds parts_1.png to parts_4.png: photographed-looking brass, oak, stone and wax on real transparency, made for the
folio to a written brief (art/soundtrack/README.md). Each object is found by its own alpha, a wheel is centred on its axle
(the middle of its weight, so it turns without a wobble), and all are saved at the size the stage draws them into
StreamingAssets/soundtrack/parts. Also measures what the machines need to mesh: teeth, and where the comb's tines stand.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, find_objects, label

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/Ochrebound/Assets/StreamingAssets/soundtrack/parts"
# sheet -> (name, top-left-ish place on the sheet as fractions, long side in pixels, a wheel that must turn true)
PARTS = {1: [("gear", .02, .02, 560, True), ("ring", .52, .02, 760, True), ("pinion", .05, .55, 340, True), ("seal", .54, .54, 360, True)],
         2: [("waterwheel", .02, .02, 700, True), ("escape", .52, .02, 400, True), ("compass", .03, .53, 640, True), ("thread", .53, .53, 720, True)],
         3: [("cylinder", .03, .12, 620, False), ("lantern", .64, .02, 640, False), ("roller", .05, .38, 560, False), ("arm", .53, .47, 620, False), ("pendulum", .15, .68, 740, False), ("metronome", .63, .69, 700, False)],
         4: [("cat", .02, .08, 760, False), ("comb", .55, .08, 640, False), ("rod", .72, .54, 560, False), ("typecase", .04, .58, 700, False)]}


def teeth(a, r0=0.97):
    """How many teeth a wheel has: the strongest beat in its outline, read round its rim."""
    h, w = a.shape; cy, cx = h / 2, w / 2; R = min(h, w) / 2; best = []
    for rr in np.linspace(r0 - 0.09, r0, 7):
        t = np.linspace(0, 2 * np.pi, 4096, endpoint=False); v = a[np.clip((cy + rr * R * np.sin(t)).astype(int), 0, h - 1), np.clip((cx + rr * R * np.cos(t)).astype(int), 0, w - 1)].astype(float)
        f = np.abs(np.fft.rfft(v - v.mean()))[:90]; best.append((f.max(), int(f.argmax())))
    return max(best)[1]


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--sheets", required=True); a = ap.parse_args(); OUT.mkdir(parents=True, exist_ok=True); info = {}; total = 0
    for k, parts in PARTS.items():
        im = Image.open(Path(a.sheets) / f"parts_{k}.png").convert("RGBA"); px = np.asarray(im); H, W = px.shape[:2]
        lab, _ = label(binary_dilation(px[..., 3] > 40, iterations=6)); objs = [o for o in find_objects(lab) if (o[0].stop - o[0].start) * (o[1].stop - o[1].start) > 20000]
        for name, fx, fy, side, wheel in parts:
            o = min(objs, key=lambda q: abs(q[1].start / W - fx) + abs(q[0].start / H - fy)); c = im.crop((o[1].start, o[0].start, o[1].stop, o[0].stop)); al = np.asarray(c)[..., 3]
            if wheel:
                yy, xx = np.nonzero(al > 128); cx, cy = (xx.mean() + (xx.min() + xx.max()) / 2) / 2, (yy.mean() + (yy.min() + yy.max()) / 2) / 2
                if name in ("waterwheel", "thread", "gear", "pinion", "ring", "compass"): cx, cy = (xx.min() + xx.max()) / 2, (yy.min() + yy.max()) / 2
                R = int(np.ceil(np.hypot(xx - cx, yy - cy).max())) + 3; sq = Image.new("RGBA", (2 * R, 2 * R)); sq.paste(c, (round(R - cx), round(R - cy))); c = sq
            else:
                c = c.crop(c.getchannel("A").point(lambda v: 255 if v > 24 else 0).getbbox())
            s = side / max(c.size); c = c.resize((round(c.width * s), round(c.height * s)), Image.LANCZOS)
            # colour bled a little past the edge, so a texture's smaller copies never pull in black
            q = np.asarray(c).copy(); clear = q[..., 3] < 8; q[clear, :3] = np.asarray(Image.fromarray(q[..., :3]).resize((max(1, c.width // 24), max(1, c.height // 24)), Image.BOX).resize(c.size, Image.BILINEAR))[clear]; q[clear, 3] = 0
            c = Image.fromarray(q); c.save(OUT / f"{name}.png", optimize=True); total += (OUT / f"{name}.png").stat().st_size
            info[name] = {"size": list(c.size), "bytes": (OUT / f"{name}.png").stat().st_size}
            if name in ("gear", "pinion", "escape"): info[name]["teeth"] = teeth(np.asarray(c)[..., 3])
            if name == "comb":
                m = np.asarray(c)[..., 3] > 100; row = m[int(c.height * 0.72)]; run = np.flatnonzero(np.diff(np.concatenate([[0], row.astype(int), [0]]))).reshape(-1, 2); full = m.mean(1); top = int(np.flatnonzero(full > 0.9)[0])
                info[name]["tines"] = [round((x0 + x1) / 2 / c.width, 4) for x0, x1 in run]; info[name]["bar_top"] = round(top / c.height, 4); info[name]["tips"] = [round(int(np.flatnonzero(m[:, (x0 + x1) // 2])[0]) / c.height, 4) for x0, x1 in run]
    print(json.dumps(info, indent=None)); print(f"{len(info)} parts, {total / 1e6:.2f} MB, fetched only when the folio is opened")


if __name__ == "__main__":
    main()
