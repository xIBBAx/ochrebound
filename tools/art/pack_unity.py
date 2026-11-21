"""Pack a character's painted drawings into atlas pages for Unity, with registration data.

    ~/.venvs/ochrebound/bin/python tools/art/pack_unity.py ishia

Reads art/build/<id>/frames/<anim>/ (paint.py output) and writes into
unity/Ochrebound/Assets/Ochrebound/Art/Characters/<Id>/:
  <id>_<page>.png      colour page (straight alpha)
  <id>_<page>_n.png    normal page, same layout (alpha 255; imported as a normal map)
  <id>_atlas.json      clips, drawings, rects, pivots (ground point between the feet) and anchors in metres
The editor importer (Assets/Ochrebound/Editor/CharacterArtImporter.cs) turns these into sprites with
their normal maps attached and a CharacterArt asset.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
PAGE = 4096
PAD = 4
SKIP = {"stand", "jump_anticip", "jump_takeoff", "jump_rise", "jump_apex", "fall", "run_start"}   # v1 clips replaced on 21 Nov


def main():
    cid = sys.argv[1]
    src = ROOT / "art/build" / cid / "frames"
    dst = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Characters" / cid.capitalize()
    dst.mkdir(parents=True, exist_ok=True)
    items = []
    clips = []
    for d in sorted(p for p in src.iterdir() if (p / "meta.json").exists() and p.name not in SKIP):
        meta = json.loads((d / "meta.json").read_text())
        clip = {"name": meta["name"], "loop": bool(meta.get("loop")), "speed": float(meta.get("speed_mps", 0.0)),
                "stride_m": float(meta.get("stride_m", 0.0)), "index": meta.get("index", "time"), "drawings": []}
        for dr in meta["drawings"]:
            col = np.array(Image.open(d / dr["file"]).convert("RGBA"))
            nrm = np.array(Image.open(d / dr["file"].replace(".png", "_n.png")).convert("RGBA"))
            mp = d / dr["file"].replace(".png", "_m.png")
            msk = np.array(Image.open(mp)) if mp.exists() else np.zeros(col.shape[:2], np.uint8)
            if msk.ndim == 2:                       # class only (no ink channel): treat as uncovered
                msk = np.dstack([msk, np.zeros_like(msk), np.zeros_like(msk)])
            msk = msk[..., :3]
            a = col[..., 3] > 0
            ys, xs = np.nonzero(a)
            x0, x1 = max(xs.min() - PAD, 0), min(xs.max() + PAD + 1, col.shape[1])
            y0, y1 = max(ys.min() - PAD, 0), min(ys.max() + PAD + 1, col.shape[0])
            name = f"{cid}_{meta['name']}_{dr['frame']:03d}"
            px, py = meta["pivot_px"]
            ppm = meta["px_per_m"]
            item = {"name": name, "col": col[y0:y1, x0:x1], "nrm": nrm[y0:y1, x0:x1], "msk": msk[y0:y1, x0:x1], "w": x1 - x0, "h": y1 - y0,
                    "pivot_canvas": (px - x0, py - y0)}
            items.append(item)
            k = dr.get("scarf_knot", [px, py])
            # ground contacts (metres from the pivot) and which feet are planted: lets captures measure foot drift
            feet = [round((dr[n][0] - px) / ppm, 4) if n in dr else 0.0 for n in ("heel_L", "ball_L", "heel_R", "ball_R")]
            pl = dr.get("planted", [])
            planted = (1 if any(p.startswith("L") for p in pl) else 0) | (2 if any(p.startswith("R") for p in pl) else 0)
            clip["drawings"].append({"name": name, "hold": round(float(dr["hold"]), 4), "frame": dr["frame"], "yaw": dr.get("yaw", 0.0),
                                     "t": float(dr.get("t", dr["frame"])), "feet": feet, "planted": planted,
                                     "scarf": [round((k[0] - px) / ppm, 4), round((py - k[1]) / ppm, 4)]})
        clips.append(clip)
    # shelf packing, tallest first
    order = sorted(items, key=lambda it: -it["h"])
    pages = []
    cur = None
    for it in order:
        w, h = it["w"] + PAD * 2, it["h"] + PAD * 2
        if cur is None or cur["x"] + w > PAGE:
            if cur is not None and cur["y"] + cur["shelf"] + h <= PAGE:
                cur["y"] += cur["shelf"]
                cur["x"], cur["shelf"] = 0, 0
            else:
                cur = {"x": 0, "y": 0, "shelf": 0, "items": []}
                pages.append(cur)
        it["page"] = len(pages) - 1
        it["x"], it["y"] = cur["x"] + PAD, cur["y"] + PAD
        cur["x"] += w
        cur["shelf"] = max(cur["shelf"], h)
        cur["items"].append(it)
    used_h = []
    for pi, pg in enumerate(pages):
        H = max(it["y"] + it["h"] + PAD for it in pg["items"])
        H = 1 << int(np.ceil(np.log2(max(H, 256))))
        used_h.append(H)
        col = np.zeros((H, PAGE, 4), np.uint8)
        nrm = np.zeros((H, PAGE, 4), np.uint8)
        nrm[..., :] = (128, 128, 255, 255)
        msk = np.zeros((H, PAGE, 3), np.uint8)       # R class id, G ink coverage (imported as RG16)
        for it in pg["items"]:
            col[it["y"]:it["y"] + it["h"], it["x"]:it["x"] + it["w"]] = it["col"]
            n = it["nrm"].copy()
            n[..., 3] = 255
            nrm[it["y"]:it["y"] + it["h"], it["x"]:it["x"] + it["w"]] = n
            msk[it["y"]:it["y"] + it["h"], it["x"]:it["x"] + it["w"]] = it["msk"]
        Image.fromarray(col, "RGBA").save(dst / f"{cid}_{pi}.png", optimize=True)
        Image.fromarray(nrm, "RGBA").save(dst / f"{cid}_{pi}_n.png", optimize=True)
        Image.fromarray(msk, "RGB").save(dst / f"{cid}_{pi}_m.png", optimize=True)
    by_name = {it["name"]: it for it in items}
    for clip in clips:
        for dr in clip["drawings"]:
            it = by_name[dr["name"]]
            H = used_h[it["page"]]
            dr["page"] = it["page"]
            dr["rect"] = [int(it["x"]), int(H - it["y"] - it["h"]), int(it["w"]), int(it["h"])]  # Unity: origin bottom-left
            pxc, pyc = it["pivot_canvas"]
            dr["pivot"] = [round(float(pxc / it["w"]), 5), round(float(1 - pyc / it["h"]), 5)]
    out = {"character": cid, "ppm": 256, "pages": [{"color": f"{cid}_{i}.png", "normal": f"{cid}_{i}_n.png",
                                                     "width": PAGE, "height": int(used_h[i])} for i in range(len(pages))],
           "clips": clips}
    m0 = json.loads(next(p for p in sorted(src.iterdir()) if (p / "meta.json").exists()).joinpath("meta.json").read_text())
    cls, rgb = m0.get("materials", {}), m0.get("class_rgb", {})
    out["classes"] = [{"name": n, "id": int(i), "rgb": [float(v) for v in rgb.get(n, [1, 1, 1])]} for n, i in sorted(cls.items(), key=lambda kv: kv[1])]
    out["ink"] = json.loads((ROOT / "art/spec/style.json").read_text())["ink"]["color"]
    (dst / f"{cid}_atlas.json").write_text(json.dumps(out, indent=1))
    fill = sum(it["w"] * it["h"] for it in items) / sum(PAGE * h for h in used_h)
    print(f"{len(items)} drawings, {len(pages)} pages {used_h}, fill {fill:.0%} -> {dst}")


if __name__ == "__main__":
    main()
