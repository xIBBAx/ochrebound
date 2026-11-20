"""One image per animation set: each row is an animation, each cell a drawing, all on one ground line.

    ~/.venvs/ochrebound/bin/python tools/qa/contact_sheet.py art/build/ishia/frames OUT.png anim1,anim2,... [--cell 150]
"""
import argparse
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ap = argparse.ArgumentParser()
ap.add_argument("frames")
ap.add_argument("out")
ap.add_argument("anims")
ap.add_argument("--cell", type=int, default=170)
ap.add_argument("--max", type=int, default=14)
a = ap.parse_args()
root = Path(a.frames)
rows = []
for name in a.anims.split(","):
    meta = json.loads((root / name / "meta.json").read_text())
    ds = meta["drawings"]
    if len(ds) > a.max:
        step = len(ds) / a.max
        ds = [ds[int(i * step)] for i in range(a.max)]
    rows.append((name, meta, ds))
res = rows[0][1]["res"]
crop = (int(res * 0.12), int(res * 0.02), int(res * 0.88), int(res * 0.94))
cw = crop[2] - crop[0]
ch = crop[3] - crop[1]
scale = a.cell / cw
W = int(a.cell * max(len(r[2]) for r in rows)) + 140
H = int(ch * scale * len(rows))
sheet = Image.new("RGB", (W, H), (238, 228, 205))
d = ImageDraw.Draw(sheet)
f = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 15)
for r, (name, meta, ds) in enumerate(rows):
    y0 = int(r * ch * scale)
    d.text((6, y0 + 6), name, fill=(42, 28, 23), font=f)
    gy = y0 + int((meta["ground_px"] - crop[1]) * scale)
    d.line([(140, gy), (W, gy)], fill=(170, 140, 110), width=1)
    for i, dr in enumerate(ds):
        im = Image.open(root / name / dr["file"]).convert("RGBA").crop(crop)
        im = im.resize((a.cell, int(ch * scale)), Image.LANCZOS)
        sheet.paste(im, (140 + i * a.cell, y0), im)
        d.text((140 + i * a.cell + 4, y0 + 4), f"{dr['frame']}", fill=(120, 90, 66), font=f)
sheet.save(a.out)
print(a.out, sheet.size)
