"""Character-centred montage from a capture: crops follow the sprite using telemetry, labelled with mode/drawing.

    ~/.venvs/ochrebound/bin/python tools/qa/montage.py captures/camtest OUT.png --modes run,skid,air,land,crouch_walk [--per 6]
"""
import argparse
import csv
from pathlib import Path

from PIL import Image, ImageDraw


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("capture"); ap.add_argument("out")
    ap.add_argument("--modes", default="idle,run,skid,run_stop,air,land,crouch,crouch_idle,crouch_walk,crouch_exit")
    ap.add_argument("--per", type=int, default=6, help="frames sampled per contiguous mode run")
    ap.add_argument("--cols", type=int, default=12)
    a = ap.parse_args()
    d = Path(a.capture)
    rows = list(csv.DictReader(open(d / "telemetry.csv")))
    want = a.modes.split(",")
    runs, i = [], 0
    while i < len(rows):
        j = i
        while j < len(rows) and rows[j]["mode"] == rows[i]["mode"]:
            j += 1
        if rows[i]["mode"] in want and j - i >= 3:
            n = min(a.per, j - i)
            runs += [i + round(k * (j - i - 1) / max(1, n - 1)) for k in range(n)]
        i = j
    tiles = []
    for f in runs:
        r = rows[f]
        im = Image.open(d / f"f{f:05d}.png").convert("RGB")
        ppm = 1080 / (2 * float(r["ortho"]))
        cx = 960 + (float(r["visx"]) - float(r["camx"])) * ppm
        gy = 540 - (float(r["y"]) - float(r["camy"])) * ppm
        c = im.crop((int(cx - 190), int(gy - 400), int(cx + 190), int(gy + 30)))
        ImageDraw.Draw(c).text((4, 4), f"{f} {r['mode']} {r['drawing'].split('_', 1)[1]}", fill=(20, 20, 20))
        tiles.append(c)
    W, H = 380, 430
    cols = a.cols
    sh = Image.new("RGB", (W * cols, H * ((len(tiles) + cols - 1) // cols)), "white")
    for k, t in enumerate(tiles):
        sh.paste(t, ((k % cols) * W, (k // cols) * H))
    sh.save(a.out)
    print(a.out, sh.size, len(tiles))


if __name__ == "__main__":
    main()
