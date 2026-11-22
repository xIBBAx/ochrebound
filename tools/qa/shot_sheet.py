"""Tile timed canvas stills from a web_play.js run into one labelled sheet (diagnosis of specific frames only;
normal-speed review uses the run's screencast video).
    python3 tools/qa/shot_sheet.py RUN_DIR OUT.png [--match REGEX] [--crop x0,y0,x1,y1] [--cols N] [--scale S]"""
import argparse, re
from pathlib import Path
from PIL import Image, ImageDraw

ap = argparse.ArgumentParser()
ap.add_argument("run"); ap.add_argument("out")
ap.add_argument("--match", default="."); ap.add_argument("--crop", default=None)
ap.add_argument("--cols", type=int, default=6); ap.add_argument("--scale", type=float, default=1.0)
a = ap.parse_args()
files = sorted(p for p in (Path(a.run) / "shots").glob("*.png") if re.search(a.match, p.name))
crop = tuple(int(v) for v in a.crop.split(",")) if a.crop else None
tiles = []
for f in files:
    im = Image.open(f).convert("RGB")
    if crop: im = im.crop(crop)
    if a.scale != 1: im = im.resize((int(im.width * a.scale), int(im.height * a.scale)), Image.LANCZOS)
    d = ImageDraw.Draw(im); d.rectangle((0, 0, im.width, 16), fill=(0, 0, 0)); d.text((4, 2), f.stem[4:], fill=(255, 255, 255))
    tiles.append(im)
if not tiles: raise SystemExit("no shots match")
w, h = tiles[0].size; cols = min(a.cols, len(tiles)); rows = (len(tiles) + cols - 1) // cols
sheet = Image.new("RGB", (cols * w, rows * h), (30, 30, 30))
for i, t in enumerate(tiles): sheet.paste(t, ((i % cols) * w, (i // cols) * h))
sheet.save(a.out); print(a.out, len(tiles), sheet.size)
