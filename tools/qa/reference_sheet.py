"""Contact sheet of a reference side render (reference_side.py output): every Nth frame, labelled with time, plus the
measured hand-forward/back excursion from the pelvis and foot contacts. Used to log the exact beat a change is based on.
    python tools/qa/reference_sheet.py DIR OUT.png [--every 2] [--max 24]"""
import sys, json
from PIL import Image, ImageDraw
d, out = sys.argv[1], sys.argv[2]
every = int(sys.argv[sys.argv.index("--every") + 1]) if "--every" in sys.argv else 2
mx = int(sys.argv[sys.argv.index("--max") + 1]) if "--max" in sys.argv else 24
m = json.load(open(f"{d}/measure.json"))
rows = m["rows"][::every][:mx]
tiles = []
for r in rows:
    im = Image.open(f"{d}/{r['f']:04d}.png").convert("RGB").crop((110, 30, 410, 600)).resize((150, 285))
    dr = ImageDraw.Draw(im)
    hl, hr = r.get("hand_l", [0])[0], r.get("hand_r", [0])[0]
    fl, fr_ = r.get("foot_l", [0, 0])[1], r.get("foot_r", [0, 0])[1]
    dr.text((3, 3), f"{r['t']:.2f}s", fill=(0, 0, 0))
    dr.text((3, 255), f"hands {hl:+.2f}/{hr:+.2f}", fill=(60, 0, 0))
    dr.text((3, 268), f"feet z {fl:.2f}/{fr_:.2f}", fill=(0, 0, 90))
    tiles.append(im)
cols = 12
s = Image.new("RGB", (150 * cols, 285 * ((len(tiles) + cols - 1) // cols)), (255, 255, 255))
for i, t in enumerate(tiles): s.paste(t, ((i % cols) * 150, (i // cols) * 285))
s.save(out); print(out, m["clip"], "forward", m.get("forward"))
