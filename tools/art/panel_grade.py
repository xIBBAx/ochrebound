"""Grade Panel 2's planes and sprites exactly as Hero Frame 1's (PhotoCraft, the same colour script per plane) and hand
them to Unity (Assets/Ochrebound/Art/HeroFrame/Panel2); then make Panel 1 continue into it.

    ~/.venvs/ochrebound/bin/python -I tools/art/panel_grade.py [--panel N]      (N = 2, 3, ...)

Panel 1's Unity planes stop just past the seam (Panel 2 is drawn over them across the feather and owns everything
right of it), and Panel 1's bottom-right framing leaf, which the first painting cut at its border, dissolves before
that border instead of ending in a straight edge. Run after tools/art/hero_frame_grade.py (it rewrites Panel 1's files).
"""
import hashlib
import json
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hero_frame_grade as hg  # noqa: E402

ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
KEEP = None                                                # the previous panel's files as their grade left them


def sha(p):
    return hashlib.sha1(Path(p).read_bytes()).hexdigest()


def original(f):
    """Panel 1's file as graded, so running this again never compounds an edit: if the file is still what this script
    wrote last time, start from the copy kept aside; otherwise it is fresh from hero_frame_grade.py, keep it aside."""
    KEEP.mkdir(parents=True, exist_ok=True)
    k, mark = KEEP / f.name, KEEP / (f.name + ".written")
    if not (k.exists() and mark.exists() and mark.read_text() == sha(f)):
        shutil.copy(f, k)
    return rgba(k)


def save_p1(f, a):
    save(f, a)
    (KEEP / (f.name + ".written")).write_text(sha(f))


def rgba(p):
    return np.asarray(Image.open(p).convert("RGBA")).astype(np.float32)


def save(p, a):
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8), "RGBA").save(p, optimize=True)


def main():
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent)); import pad4; pad4.undo()   # planes at their painted size
    import argparse
    ap = argparse.ArgumentParser(); ap.add_argument("--panel", type=int, default=2); n = ap.parse_args().panel
    global KEEP
    SRC, DST = ROOT / f"ArtDirection/panel{n}", ART / f"Panel{n}"
    KEEP = ROOT / f"ArtDirection/work/p{n}/prev_as_graded"
    DST.mkdir(parents=True, exist_ok=True)
    meta = json.loads((SRC / f"panel{n}.json").read_text())
    for k, L in meta["layers"].items():
        hg.pc(SRC / L["file"], DST / L["file"], hg.GRADES[hg.PLANE_GRADE[k]])
        shutil.copy(SRC / L["normal"], DST / L["normal"])
        print("graded", k, flush=True)
    for name, sp in meta["sprites"].items():
        g = hg.PLANE_GRADE[sp["host"]]
        hg.pc(SRC / sp["file"], DST / sp["file"], hg.GRADES[g])
        if g == "fore":
            hg.bleed_edges(DST / sp["file"]); hg.lens_blur(DST / sp["file"])
        hg.edge_premultiply(DST / sp["file"])
        print("graded sprite", name, flush=True)
    (DST / f"panel{n}.json").write_text(json.dumps(meta, indent=1))

    # the previous panel hands over at the seam: its planes end a few px past the feather (this panel covers that band),
    # and its foreground leaf that the painting cut at its border dissolves before that border
    if n == 2:
        prev, pj = ART, json.loads((ART / "hero_frame.json").read_text()); ox, leaf = 0, "leaves_br"
    else:
        prev = ART / f"Panel{n - 1}"; pj = json.loads((prev / f"panel{n - 1}.json").read_text()); ox, leaf = pj["origin_px"][0], "leaves_fr"
    pad = pj["pad_px"]
    seam = np.load(ROOT / f"ArtDirection/work/p{n}/seam.npy")
    ch = (pj["canvas_px"][1])
    edge = np.full(ch, float(seam.mean()), np.float32); edge[pad:pad + len(seam)] = seam
    edge = edge + pad - ox + 10 + 4                                           # previous panel's canvas px, per row
    for k in ["L0", "L1", "L2", "L3", "L4"]:
        f = prev / f"{k}.png"
        if not f.exists():
            continue
        a = original(f)
        x = np.arange(a.shape[1], dtype=np.float32)[None, :]
        a[..., 3] *= np.clip((edge[:, None] + 2 - x) / 4, 0, 1)
        save_p1(f, a)
        print(f"panel {n - 1}", k, "ends at the seam", flush=True)
    if leaf in pj["sprites"]:
        f = prev / pj["sprites"][leaf]["file"]
        a = original(f)
        w = a.shape[1]; ramp = np.clip((w - 6 - np.arange(w, dtype=np.float32)) / 150, 0, 1)
        k = (ramp * ramp * (3 - 2 * ramp))[None, :]
        a[..., 3] *= k                                                         # premultiplied: colour fades with coverage,
        a[..., :3] = hg.linear_to_srgb(hg.srgb_to_linear(a[..., :3] / 255) * k[..., None]) * 255      # in linear light
        save_p1(f, a)
    print("exported to", DST)


if __name__ == "__main__":
    main()
