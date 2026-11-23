"""The painted planes, sized so the GPU can compress them (block formats need sides in multiples of 4; a plane is
3948 x 2174 or the like, which Unity then silently keeps as raw RGBA32: 44 MB each, ~1 GB for the Old Quarter, far
too much for a browser). Each plane and its normal map is padded with empty pixels to 4096 x 2176, on the right and at
the top only, so the sprite's bottom-left anchor (where the builder places it) and every painted pixel stay exactly
where they were; the normal maps' half-size import (2048 x 1088) is a multiple of 4 too.

    ~/.venvs/ochrebound/bin/python -I tools/art/pad4.py apply     (last step, after living_extras.py)
    ~/.venvs/ochrebound/bin/python -I tools/art/pad4.py undo      (the grades and living_extras call this first)

The original sizes are kept in Art/HeroFrame/pad4.json; living_extras' change marks are rewritten with each file, so its
"is this plane still mine?" check keeps working across a pad.
"""
from __future__ import annotations

import hashlib
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
MARKS = ROOT / "ArtDirection/work/living"
SIDE = ART / "pad4.json"
TW, TH = 4096, 2176


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def planes():
    out = []
    for d in [ART] + sorted(p for p in ART.glob("Panel*") if p.is_dir()):
        for k in ("L0", "L1", "L2", "L3", "L4"):
            for suf in ("", "_n"):
                f = d / f"{k}{suf}.png"
                if f.exists():
                    out.append(f)
    return out


def _remark(p, before):
    """A living_extras mark that named the file as it was now names it as it is."""
    key = MARKS / f"{p.parent.name}_{p.name}.written"
    if key.exists() and key.read_text() == before:
        key.write_text(sha(p))


def apply():
    side = json.loads(SIDE.read_text()) if SIDE.exists() else {}
    n = 0
    for p in planes():
        rel = str(p.relative_to(ART))
        im = Image.open(p)
        if im.size == (TW, TH) and rel in side:
            continue
        w, h = im.size
        if w > TW or h > TH:
            raise SystemExit(f"{rel} is {w}x{h}, larger than {TW}x{TH}")
        before = sha(p)
        normal = p.stem.endswith("_n")
        mode = "RGBA" if not normal else im.mode
        a = np.asarray(im.convert(mode))
        fill = (0, 0, 0, 0) if mode == "RGBA" else (128, 128, 255)[: a.shape[2]] if a.ndim == 3 else 128
        out = np.empty((TH, TW) + a.shape[2:], a.dtype); out[...] = fill
        out[TH - h:, :w] = a                                   # empty rows on top, empty columns on the right
        Image.fromarray(out, mode).save(p, optimize=False, compress_level=6)
        side[rel] = [w, h]; n += 1
        _remark(p, before)
    SIDE.write_text(json.dumps(side, indent=1))
    print(f"pad4: {n} planes padded to {TW}x{TH}")


def undo():
    if not SIDE.exists():
        return
    side = json.loads(SIDE.read_text()); n = 0
    for rel, (w, h) in list(side.items()):
        p = ART / rel
        if p.exists():
            im = Image.open(p)
            if im.size == (TW, TH):
                before = sha(p)
                a = np.asarray(im)
                Image.fromarray(np.ascontiguousarray(a[TH - h:, :w]), im.mode).save(p, optimize=False, compress_level=6)
                _remark(p, before); n += 1
        del side[rel]
    SIDE.unlink()
    print(f"pad4: {n} planes back to their painted size")


if __name__ == "__main__":
    {"apply": apply, "undo": undo}[sys.argv[1] if len(sys.argv) > 1 else "apply"]()
