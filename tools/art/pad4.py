"""The painted planes, made GPU-compressible. A plane is 3948 x 2174 or the like; Unity block-compresses a mip-mapped
texture only when its whole mip chain stays in multiples of 4, so a plane that size silently stays raw RGBA32 (44 MB
each, ~1 GB for the Old Quarter: far too much for a browser tab). Each plane and its normal map is padded with empty
pixels to 4352 x 2176 (right and top only: the sprite's bottom-left anchor and every painted pixel keep their place)
and resampled by exactly 16/17 to 4096 x 2048, a power of two; the builder imports it at ppm * 16/17 pixels per metre,
so it covers exactly the same metres. Colour is resampled premultiplied (no dark fringes at the cut edges).

    ~/.venvs/ochrebound/bin/python -I tools/art/pad4.py apply     (last step, after living_extras.py)
    ~/.venvs/ochrebound/bin/python -I tools/art/pad4.py undo      (the grades and living_extras call this first)

Undo restores the exact originals kept in ArtDirection/work/pad4 (the resampling is not reversible). Art/HeroFrame/
pad4.json holds the scale and each file's hashes; living_extras' change marks are rewritten with each file.
"""
from __future__ import annotations

import hashlib
import json
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
MARKS = ROOT / "ArtDirection/work/living"
KEEP = ROOT / "ArtDirection/work/pad4"
SIDE = ART / "pad4.json"
PW, PH = 4352, 2176          # 17 * 256, 17 * 128
TW, TH = 4096, 2048          # x 16/17
SCALE = 16.0 / 17.0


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
    key = MARKS / f"{p.parent.name}_{p.name}.written"
    if key.exists() and key.read_text() == before:
        key.write_text(sha(p))


def _resample(a, normal, tw=None):
    TW_ = tw or TW
    if normal:
        v = a[..., :3].astype(np.float32) / 127.5 - 1.0
        im = [np.asarray(Image.fromarray(v[..., c]).resize((TW_, TH), Image.LANCZOS)) for c in range(3)]
        v = np.dstack(im); v /= np.maximum(np.linalg.norm(v, axis=2, keepdims=True), 1e-6)
        rgb = np.clip((v + 1.0) * 127.5 + 0.5, 0, 255).astype(np.uint8)
        al = np.asarray(Image.fromarray(a[..., 3]).resize((TW_, TH), Image.LANCZOS)) if a.shape[2] == 4 else None
        return np.dstack([rgb, al]) if al is not None else rgb
    f = a.astype(np.float32) / 255.0
    al = f[..., 3]
    pm = [np.asarray(Image.fromarray(f[..., c] * al).resize((TW_, TH), Image.LANCZOS)) for c in range(3)]
    al2 = np.clip(np.asarray(Image.fromarray(al).resize((TW_, TH), Image.LANCZOS)), 0, 1)
    rgb = np.dstack(pm) / np.maximum(al2[..., None], 1e-4)
    rgb = np.where(al2[..., None] > 1e-4, rgb, 0)
    return (np.clip(np.dstack([rgb, al2]), 0, 1) * 255 + 0.5).astype(np.uint8)


def apply():
    side = json.loads(SIDE.read_text()) if SIDE.exists() else {"scale": SCALE, "files": {}}
    n = 0
    for p in planes():
        rel = str(p.relative_to(ART))
        ent = side["files"].get(rel)
        if ent and sha(p) == ent["done"]:
            continue                                                  # already ours
        im = Image.open(p); w, h = im.size
        if h == TH and w in (TW, 2 * TW):
            # already resampled (no painted plane is 2048 tall: they are 2174): padding it again would shrink it by 16/17
            # a second time and overwrite the painted-size backup (25 Nov 2026: a rerun after a crash before pad4.json
            # was written did exactly that); restore the painted-size planes first
            raise SystemExit(f"pad4: {rel} is already {w}x{h}; its painted-size original is needed (pad4.json missing?)")
        if h > PH:
            raise SystemExit(f"{rel} is {w}x{h}, taller than {PW}x{PH}")
        pw, tw = PW, TW
        if w > PW:
            # a wide panel (Panel 4, 25 Nov 2026: 5088 px): a container twice as wide, resampled by the same 16/17
            # (8704 -> 8192, a power of two, so it still block-compresses; the builder imports panel planes up to 8192)
            if w > 2 * PW:
                raise SystemExit(f"{rel} is {w} px wide, wider than {2 * PW}")
            pw, tw = 2 * PW, 2 * TW
            print(f"pad4: {rel} {w} px wide: container {pw} -> {tw}")
        before = sha(p)
        bk = KEEP / rel; bk.parent.mkdir(parents=True, exist_ok=True); shutil.copy(p, bk)   # the exact original
        normal = p.stem.endswith("_n")
        a = np.asarray(im.convert("RGBA"))
        big = np.zeros((PH, pw, 4), np.uint8)
        if normal:
            big[..., 0], big[..., 1], big[..., 2] = 128, 128, 255
        big[PH - h:, :w] = a                                          # empty rows on top, empty columns on the right
        Image.fromarray(_resample(big, normal, tw), "RGBA").save(p, compress_level=6)
        side["files"][rel] = {"size": [w, h], "orig": before, "done": sha(p)}
        side["scale"] = SCALE
        SIDE.write_text(json.dumps(side, indent=1))                   # recorded at once: a crash later never strands it
        _remark(p, before); n += 1
    side["scale"] = SCALE
    SIDE.write_text(json.dumps(side, indent=1))
    print(f"pad4: {n} planes now {TW}x{TH} (padded to {PW}x{PH}, x16/17)")


def undo():
    if not SIDE.exists():
        return
    side = json.loads(SIDE.read_text()); n = 0
    if "files" not in side:                                           # the first, pad-only version: crop back
        for rel, (w, h) in side.items():
            p = ART / rel
            if p.exists():
                im = Image.open(p); a = np.asarray(im)
                before = sha(p)
                Image.fromarray(np.ascontiguousarray(a[a.shape[0] - h:, :w]), im.mode).save(p, compress_level=6)
                _remark(p, before); n += 1
    else:
        for rel, ent in side["files"].items():
            p, bk = ART / rel, KEEP / rel
            if p.exists() and bk.exists() and sha(p) == ent["done"]:
                before = sha(p); shutil.copy(bk, p); _remark(p, before); n += 1
    SIDE.unlink()
    print(f"pad4: {n} planes back to their painted size")


def scale():
    """The factor a plane was resampled by (1 when not)."""
    return json.loads(SIDE.read_text()).get("scale", 1.0) if SIDE.exists() else 1.0


if __name__ == "__main__":
    {"apply": apply, "undo": undo}[sys.argv[1] if len(sys.argv) > 1 else "apply"]()
