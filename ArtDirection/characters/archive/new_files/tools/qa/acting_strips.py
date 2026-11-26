"""Motion strips and sheets from the Play-mode acting proof's stills (um/live/acting_proof.cs).

    python tools/qa/acting_strips.py DIR [--crop W H] [--yfrac F]

The camera follows Ishia, so the children are near the middle of every still: each still is cropped to a window around
the frame's centre (W x H px, its bottom at yfrac of the height) and laid out with its file name:
  strip_walk.jpg (the stride, in order), strip_stop.jpg (stopping step and settle), sheet_beats.jpg (the sibling beats),
  sheet_reactions.jpg (reactions to the giants' laughs), sheet_gaze.jpg (heads turning while walking), sheet_fx.jpg
  (footstep motes on stone, the stair and the grass), sheet_interrupt.jpg.
"""
import argparse
from pathlib import Path

from PIL import Image, ImageDraw


def sheet(files, out, cw, ch, yfrac, cols=8, scale=1.0, label=True):
    if not files:
        return 0
    ims = []
    for f in files:
        im = Image.open(f).convert("RGB")
        W, H = im.size
        y1 = int(H * yfrac)
        box = (W // 2 - cw // 2, max(0, y1 - ch), W // 2 + cw // 2, y1)
        t = im.crop(box)
        if scale != 1.0:
            t = t.resize((int(t.size[0] * scale), int(t.size[1] * scale)), Image.LANCZOS)
        if label:
            ImageDraw.Draw(t).text((4, 4), f.stem, fill=(255, 40, 40))
        ims.append(t)
    w, h = ims[0].size
    cols = min(cols, len(ims))
    rows = (len(ims) + cols - 1) // cols
    sh = Image.new("RGB", (w * cols, h * rows), (20, 20, 20))
    for i, t in enumerate(ims):
        sh.paste(t, ((i % cols) * w, (i // cols) * h))
    sh.save(out, quality=88)
    return len(ims)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("dir")
    a.add_argument("--crop", nargs=2, type=int, default=[900, 560])
    a.add_argument("--yfrac", type=float, default=0.86)
    g = a.parse_args()
    d = Path(g.dir)
    cw, ch = g.crop
    n = {}
    n["walk"] = sheet(sorted(d.glob("walk_*.png")), d / "strip_walk.jpg", 360, ch, g.yfrac, cols=12, scale=0.8, label=False)
    n["stop"] = sheet(sorted(d.glob("stop_*.png")), d / "strip_stop.jpg", 420, ch, g.yfrac, cols=12, scale=0.8, label=False)
    n["beats"] = sheet(sorted(d.glob("beat_*.png")), d / "sheet_beats.jpg", cw, ch, g.yfrac, cols=4, scale=0.7)
    n["reactions"] = sheet(sorted(d.glob("react_*.png")), d / "sheet_reactions.jpg", cw, ch, g.yfrac, cols=4, scale=0.7)
    n["gaze"] = sheet(sorted(d.glob("gaze_*.png")), d / "sheet_gaze.jpg", cw, ch, g.yfrac, cols=4, scale=0.7)
    n["fx"] = sheet(sorted(d.glob("fx_*.png")), d / "sheet_fx.jpg", cw, ch, g.yfrac, cols=3, scale=0.8)
    n["interrupt"] = sheet(sorted(d.glob("interrupt_*.png")), d / "sheet_interrupt.jpg", cw, ch, g.yfrac, cols=6, scale=0.6)
    print(n)


if __name__ == "__main__":
    main()
