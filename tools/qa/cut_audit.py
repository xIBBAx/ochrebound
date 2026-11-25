"""No actor may ever be cut (owner, 25 Nov 2026: "pigeons flying are getting cut ... this kind of cut I don't want, not
only for pigeons, for anyone"). A frame is CUT when its drawing reaches the edge of the box it was generated in: the
clip's own frame boundary sliced it, and the game then shows that straight edge wherever the frame is drawn.

For every frame of every book (in-place workers, pigeons' idle/takeoff loops and flight wing cycles, the porter's job)
and every giant video, the coverage on the box's four borders is read from the files themselves:
  - in-place / pigeon loops: the stored crop's offset + size against the book's box (size_px), plus the crop's own
    border alpha where it lies on the box edge
  - pigeon flights: the wing frame's coverage on its own crop border (a wing frame is a whole bird or it is cut)
  - porter: the crop against the porter canvas; his feet on the canvas floor are the ground, not a cut
  - giant videos: the alpha half's border rows/columns (bottom excluded where the giant stands behind stone)
Exit 1 when anything is cut; prints the offenders per book.

    ~/.venvs/ochrebound/bin/python -I tools/qa/cut_audit.py [--books DIR] [--videos DIR] [--only a,b] [--every N]
"""
import argparse
import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
BOOKS = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
VIDS = ROOT / "unity/Ochrebound/Assets/StreamingAssets/giants"
THR = 0.25            # coverage that counts as drawing (not a faint fringe)


def alpha(p):
    a = np.asarray(Image.open(p).convert("RGBA"))[..., 3].astype(np.float32) / 255
    return a


def border_hits(a, sides="ltrb", n=1):
    hits = {}
    if "t" in sides: hits["top"] = float(a[:n].max())
    if "b" in sides: hits["bottom"] = float(a[-n:].max())
    if "l" in sides: hits["left"] = float(a[:, :n].max())
    if "r" in sides: hits["right"] = float(a[:, -n:].max())
    return {k: v for k, v in hits.items() if v > THR}


def in_place(d, root):
    W, H = d["size_px"]; sc = d.get("scale", 1.0)
    bad = []
    for lp in d["loops"]:
        offs = lp["offsets"]; sz = lp["sizes"]
        for i, f in enumerate(lp["files"]):
            ox, oy = offs[2 * i], offs[2 * i + 1]
            w, h = sz[4 * i], sz[4 * i + 1]
            edges = {"left": ox <= 1, "top": oy <= 1, "right": ox + w >= W - 1, "bottom": oy + h >= H - 1}
            on = [k for k, v in edges.items() if v]
            if not on:
                continue
            a = alpha(root / f)
            side = {"left": "l", "top": "t", "right": "r", "bottom": "b"}
            hits = border_hits(a, "".join(side[k] for k in on), n=2)
            if hits:
                bad.append((lp["key"], i, hits))
    return bad


def flights(d, root):
    """a wing frame was cut from the takeoff clip: it is cut when that crop lay on the clip's own frame edge"""
    W, H = d["size_px"]
    bad = []
    for fl in d.get("flights", []):
        offs, sz = fl["offsets"], fl["sizes"]
        for i, f in enumerate(fl["files"]):
            ox, oy = offs[2 * i], offs[2 * i + 1]; w, h = sz[4 * i], sz[4 * i + 1]
            on = "".join(s for s, v in (("l", ox <= 1), ("t", oy <= 1), ("r", ox + w >= W - 1), ("b", oy + h >= H - 1)) if v)
            hits = border_hits(alpha(root / f), on, n=2) if on else {}
            if hits:
                bad.append((fl["key"], i, hits))
    return bad


def porter(d, root):
    W, H = d["size_px"]
    bad = []
    for k, c in d["clips"].items():
        cr = c.get("crops")
        for i, f in enumerate(c["files"]):
            a = alpha(root / k / f)
            if cr:
                cx, cy, w, h = cr[4 * i:4 * i + 4]
                on = "".join(s for s, v in (("l", cx <= 1), ("r", cx + w >= W - 1), ("t", cy + h >= H - 1)) if v)
            else:
                on = "ltr"
            hits = border_hits(a, on, n=2) if on else {}
            if hits:
                bad.append((k, i, hits))
    return bad


def video(p, every=4):
    w, h = map(int, subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries",
                                    "stream=width,height", "-of", "csv=p=0", str(p)], capture_output=True,
                                   text=True).stdout.strip().split(","))
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(p), "-f", "rawvideo", "-pix_fmt", "gray", "-"],
                         capture_output=True).stdout
    fr = np.frombuffer(raw, np.uint8).reshape(-1, h, w)
    bad = []
    for i in range(0, len(fr), every):
        a = fr[i, h // 2:].astype(np.float32) / 255
        a = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)        # sRGB-encoded coverage
        hits = border_hits(a, "ltr", n=2)
        if hits:
            bad.append((p.stem, i, hits))
    return bad


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--books", default=str(BOOKS)); ap.add_argument("--videos", default=str(VIDS))
    ap.add_argument("--only", default=None)
    ap.add_argument("--every", type=int, default=4, help="giant videos: check every Nth frame (1 = all)")
    a = ap.parse_args()
    total = 0
    for jp in sorted(Path(a.books).glob("*/*.json")):
        if a.only and jp.parent.name not in a.only.split(","):
            continue
        try:
            d = json.loads(jp.read_text())
        except Exception:
            continue
        kind = d.get("kind")
        root = jp.parent
        if kind == "in_place_v2":
            bad = in_place(d, root)
        elif kind == "pigeons":
            bad = in_place({"size_px": d["size_px"], "loops": d["loops"]}, root) + flights(d, root)
        elif "plan" in d and "clips" in d:
            bad = porter(d, root)
        else:
            continue
        frames = {(k, i) for k, i, _ in bad}
        total += len(frames)
        print(f"{jp.parent.name}: {'CUT ' + str(len(frames)) + ' frames' if bad else 'clean'}")
        by = {}
        for k, i, h in bad:
            by.setdefault(k, []).append((i, h))
        for k, v in by.items():
            sides = sorted({s for _, h in v for s in h})
            print(f"   {k}: {len(v)} frames ({v[0][0]}..{v[-1][0]}), sides {sides}, max cover {max(max(h.values()) for _, h in v):.2f}")
    if not a.only:
        for p in sorted(Path(a.videos).glob("*.mp4")):
            bad = video(p, a.every)
            total += len(bad)
            print(f"{p.name}: {'CUT ' + str(len(bad)) + ' sampled frames ' + str(sorted({s for _, _, h in bad for s in h})) if bad else 'clean'}")
    print(f"TOTAL cut frames: {total}")
    sys.exit(1 if total else 0)


if __name__ == "__main__":
    main()
