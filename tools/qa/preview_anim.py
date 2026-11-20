"""Play painted frames the way the game will, so motion can be judged honestly.

    ~/.venvs/ochrebound/bin/python tools/qa/preview_anim.py art/build/ishia/frames/run [--cycles 4] [--out DIR]

Writes <anim>_strip.png (every drawing on one ground line, numbered), <anim>_world.mp4 (the character
travelling over ground with 0.5 m ticks at the animation's own speed, camera following, 24 fps
exposures) and prints a foot-slide report: during planted frames a foot must move backward on screen
exactly as fast as the ground does, otherwise it skates.
"""
import argparse
import json
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

PAPER = (238, 228, 205, 255)
INK = (42, 28, 23, 255)


def font(size):
    for f in ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("frames")
    ap.add_argument("--cycles", type=int, default=4)
    ap.add_argument("--out", default="")
    ap.add_argument("--scale", type=float, default=1.0)
    a = ap.parse_args()
    src = Path(a.frames)
    meta = json.loads((src / "meta.json").read_text())
    out = Path(a.out) if a.out else src.parent.parent / "qa"
    out.mkdir(parents=True, exist_ok=True)
    name = meta["name"]
    imgs = {d["frame"]: Image.open(src / d["file"]).convert("RGBA") for d in meta["drawings"] if (src / d["file"]).exists()}
    res = meta["res"]
    gy = meta["ground_px"]
    ppm = meta["px_per_m"]
    # strip
    crop_l, crop_r = int(res * 0.18), int(res * 0.82)
    cw = crop_r - crop_l
    n = len(meta["drawings"])
    strip = Image.new("RGBA", (cw * n, res + 40), PAPER)
    d = ImageDraw.Draw(strip)
    for i, dr in enumerate(meta["drawings"]):
        im = imgs.get(dr["frame"])
        if im is None:
            continue
        strip.alpha_composite(im.crop((crop_l, 0, crop_r, res)), (i * cw, 0))
        d.text((i * cw + 8, res + 8), f"{dr['frame']}  x{dr['hold']}", fill=INK, font=font(22))
    d.line([(0, gy), (cw * n, gy)], fill=(150, 120, 90, 255), width=2)
    strip.save(out / f"{name}_strip.png")
    # foot slide
    speed = meta.get("speed_mps", 0.0)
    expect = -speed * ppm / 24.0  # screen px per 24 fps frame (ground moves left as she runs right)
    report = []
    for side in ("L", "R"):
        planted = [dr for dr in meta["drawings"] if side in dr.get("planted", [])]
        for p0, p1 in zip(planted, planted[1:]):
            if p1["frame"] - p0["frame"] != p0["hold"]:
                continue
            dx = (p1[f"ankle_{side}"][0] - p0[f"ankle_{side}"][0]) / p0["hold"]
            report.append((side, p0["frame"], round(dx, 2), round(expect, 2), round(dx - expect, 2)))
    for r in report:
        print(f"foot {r[0]} frame {r[1]}: moves {r[2]} px/frame, ground {r[3]} -> slide {r[4]} px/frame")
    # world playback
    W, H = 1280, 720
    frames_dir = out / f"_{name}_world"
    frames_dir.mkdir(exist_ok=True)
    for f in frames_dir.glob("*.png"):
        f.unlink()
    seq = []
    for dr in meta["drawings"]:
        seq += [dr["frame"]] * dr["hold"]
    total = len(seq) * (a.cycles if meta.get("loop") else 1)
    sc = a.scale
    for t in range(total):
        fr = seq[t % len(seq)]
        canvas = Image.new("RGBA", (W, H), PAPER)
        dd = ImageDraw.Draw(canvas)
        ground_y = int(H * 0.82)
        dd.rectangle([0, ground_y, W, H], fill=(214, 196, 160, 255))
        dd.line([(0, ground_y), (W, ground_y)], fill=(120, 90, 66, 255), width=3)
        travelled = speed * t / 24.0 * ppm * sc
        tick = 0.5 * ppm * sc
        off = -(travelled % tick)
        x = off
        while x < W:
            dd.line([(x, ground_y), (x, ground_y + 18)], fill=(120, 90, 66, 255), width=3)
            x += tick
        im = imgs[fr]
        if sc != 1.0:
            im = im.resize((int(res * sc), int(res * sc)), Image.LANCZOS)
        px = int(W / 2 - meta["pivot_px"][0] * sc)
        py = int(ground_y - meta["pivot_px"][1] * sc)
        canvas.alpha_composite(im, (px, py))
        dd.text((16, 12), f"{name}  frame {fr}  {speed} m/s", fill=INK, font=font(24))
        canvas.convert("RGB").save(frames_dir / f"{t:05d}.png")
    mp4 = out / f"{name}_world.mp4"
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", "24", "-i", str(frames_dir / "%05d.png"),
                    "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "16", str(mp4)], check=True)
    print("wrote", out / f"{name}_strip.png", mp4)


if __name__ == "__main__":
    main()
