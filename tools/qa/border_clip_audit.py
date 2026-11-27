"""Every animated (and every cut-out) drawing of the live street, every frame, all four edges (owner, 27 Nov 2026: "no
video, flipbook or sprite in Ochrebound can EVER clip a limb"): a drawing whose alpha reaches the edge of its own
rectangle is cut by that rectangle in game (a flat line where a hand, a crown, a wing or a plume ends).

    ~/.venvs/ochrebound/bin/python -I tools/qa/border_clip_audit.py [--only SUBSTR] [--json OUT]

What it reads (the Hero Frame street only; the dropped Sunlit Margin's World/ and Prologue/ art is never touched):
  giant videos   StreamingAssets/giants/*.mp4 through flipbooks/giant_*/giant_*_video.json (colour over alpha, alpha
                 stored as sRGB grey): the alpha half's content box, every frame
  giant rests    flipbooks/giant_*/rest.png (the still they show between loops), content box
  flipbooks      flipbooks/<book>/<clip>/*.png: artisans, market, balcony, porter, pigeons (every frame of every clip)
  sprites        HeroFrame/*.png, Panel*/S_*.png and O_*.png, living/{flags,far,clouds,fx}: ships, smoke, banners,
                 laundry, lanterns, birds, walkers, petals, occluders; and the World/ textures the street loads (kid
                 shadows, motes, dust, flecks, blades, shafts, cloud wisps, Kiln-Swifts, Chalk-Moths)
  kids           Characters/{Kai,Ishia}: every drawing's rect on its atlas page

A pixel counts when its alpha is above 15/255. An edge is EXPOSED unless border_manifest.json tags it (an edge that
is meant to meet something: a flag's hoist on its pole, a patch of plate that continues the plate); a tagged edge
must say why. Exposed edges must be 0 on every frame, or the asset FAILS. The report also gives, per asset, the
closest any frame comes to each edge (px), so a near miss is visible before it becomes a cut.
"""
from __future__ import annotations

import argparse
import fnmatch
import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "unity/Ochrebound/Assets"
ART = ASSETS / "Ochrebound/Art"
HF = ART / "HeroFrame"
MANIFEST = Path(__file__).with_name("border_manifest.json")
THR = 15
GIANT_MARGIN = 20
EDGES = ("top", "bottom", "left", "right")
SKIP_SPRITES = {"glow.png", "grade_lut.png", "mask_r.png", "paper_grain.png", "white.png", "cloud_noise.png", "bokeh.png"}


def lin(g):
    g = g.astype(np.float32) / 255.0
    return np.where(g <= 0.04045, g / 12.92, ((g + 0.055) / 1.055) ** 2.4)


def edge_stats(a):
    """a: alpha (H, W) uint8-scale floats. Returns per edge: count of pixels > THR on that edge row/column, and the
    nearest distance (px) of any such pixel to that edge."""
    m = a > THR
    if not m.any():
        return {e: 0 for e in EDGES}, {e: None for e in EDGES}
    ys, xs = np.nonzero(m)
    H, W = a.shape
    cnt = {"top": int(m[0].sum()), "bottom": int(m[-1].sum()), "left": int(m[:, 0].sum()), "right": int(m[:, -1].sum())}
    near = {"top": int(ys.min()), "bottom": int(H - 1 - ys.max()), "left": int(xs.min()), "right": int(W - 1 - xs.max())}
    return cnt, near


class Asset:
    def __init__(self, key, kind):
        self.key, self.kind = key, kind
        self.frames = 0
        self.hit_frames = {e: 0 for e in EDGES}
        self.hit_max = {e: 0 for e in EDGES}
        self.first_hit = {e: None for e in EDGES}
        self.near = {e: None for e in EDGES}
        self.unreadable = None

    def add(self, a, label):
        cnt, near = edge_stats(a)
        self.frames += 1
        for e in EDGES:
            if cnt[e]:
                self.hit_frames[e] += 1
                if self.first_hit[e] is None:
                    self.first_hit[e] = label
                self.hit_max[e] = max(self.hit_max[e], cnt[e])
            if near[e] is not None:
                self.near[e] = near[e] if self.near[e] is None else min(self.near[e], near[e])


def manifest():
    if not MANIFEST.exists():
        return []
    return json.loads(MANIFEST.read_text())["tags"]


PAINT_EDGES = None


def tagged(key, tags):
    global PAINT_EDGES
    out = {}
    for t in tags:
        if fnmatch.fnmatch(key, t["glob"]):
            for e in t["edges"]:
                out[e] = t["why"]
    if key.startswith("sprite "):
        if PAINT_EDGES is None:
            PAINT_EDGES = painting_edges()
        for e in PAINT_EDGES.get(key.split(" ", 1)[1], []):
            out.setdefault(e, "on the painting's own border (the world ends there; opening_check.py: never on screen)")
    return out


def giant_videos(assets, only):
    for jp in sorted((HF / "flipbooks").glob("giant_*/giant_*_video.json")):
        j = json.loads(jp.read_text())
        wp, hp, w_, h_ = j["tex"]
        for lp in j["loops"]:
            key = f"giant video {lp['file']}"
            if only and only not in key:
                continue
            mp4 = ASSETS / "StreamingAssets" / lp["file"]
            A = Asset(key, "giant video")
            r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(mp4), "-vf", "scale=in_range=tv:out_range=pc,format=gray",
                                "-f", "rawvideo", "-pix_fmt", "gray", "-"], capture_output=True)
            if r.returncode or len(r.stdout) % (2 * hp * wp):
                A.unreadable = r.stderr.decode(errors="replace")[-200:] or "size mismatch"
                assets.append(A)
                continue
            F = np.frombuffer(r.stdout, np.uint8).reshape(-1, 2 * hp, wp)
            for i, f in enumerate(F):
                a = lin(f[2 * hp - h_:2 * hp, :w_]) * 255.0
                A.add(a, f"frame {i}")
            assets.append(A)
        rp = jp.parent / "rest.png"
        key = f"giant rest {jp.parent.name}/rest.png"
        if rp.exists() and (not only or only in key):
            a = np.asarray(Image.open(rp).convert("RGBA"))[..., 3].astype(np.float32)
            A = Asset(key, "giant rest"); A.add(a[hp - h_:, :w_], "rest"); assets.append(A)


def _book_frames(book):
    """(clip, file, content box (x0, y0, x1, y1) in the PNG, placement (ox, oy) of the content in the book's base px or
    None) for every frame the book's json lists; frames of folders the json does not list come back whole."""
    jp = book / f"{book.name}.json"
    j = json.loads(jp.read_text()) if jp.exists() else {}
    sc = j.get("scale", 1.0) or 1.0
    out, listed = [], set()
    seqs = list(j.get("loops", [])) + list(j.get("flights", []))
    for lp in seqs:
        if not isinstance(lp, dict) or "files" not in lp or "sizes" not in lp:
            continue
        sz = lp["sizes"]; off = lp.get("offsets")
        for i, fn in enumerate(lp["files"]):
            if len(sz) >= 4 * (i + 1):
                wp, hp, w, h = sz[4 * i:4 * i + 4]
                box = (0, hp - h, w, hp)                      # content at the padded image's bottom-left
            else:
                box = None
            place = (int(round(off[2 * i] * sc)), int(round(off[2 * i + 1] * sc))) if off and len(off) >= 2 * (i + 1) else None
            out.append((fn.split("/")[0], fn, box, place)); listed.add(fn)
    for c in sorted(p for p in book.iterdir() if p.is_dir()):
        for f in sorted(c.glob("*.png")):
            rel = f"{c.name}/{f.name}"
            if rel not in listed:
                out.append((c.name, rel, None, None))
    return j, out


def flipbooks(assets, only):
    for book in sorted(p for p in (HF / "flipbooks").iterdir() if p.is_dir() and not p.name.startswith("giant_")):
        j, frames = _book_frames(book)
        inplace = j.get("kind") == "in_place_v2" and (book / "base.png").exists()
        base = np.asarray(Image.open(book / "base.png").convert("RGBA")).astype(np.int16) if inplace else None
        by = {}
        for clip, fn, box, place in frames:
            by.setdefault(clip, []).append((fn, box, place))
        for clip, items in sorted(by.items()):
            key = f"flipbook {book.name}/{clip}"
            if only and only not in key:
                continue
            A = Asset(key, "flipbook (in place)" if inplace else "flipbook")
            for fn, box, place in items:
                im = np.asarray(Image.open(book / fn).convert("RGBA")).astype(np.int16)
                x0, y0, x1, y1 = box if box else (0, 0, im.shape[1], im.shape[0])
                c = im[y0:y1, x0:x1]
                a = c[..., 3].astype(np.float32)
                if inplace and place is not None:
                    # an edge pixel identical to the still base under it continues the base: it cannot show a cut
                    ox, oy = place
                    H, W = c.shape[:2]
                    bx0, by0 = max(0, ox), max(0, oy)
                    bx1, by1 = min(base.shape[1], ox + W), min(base.shape[0], oy + H)
                    if bx1 > bx0 and by1 > by0:
                        sub = base[by0:by1, bx0:bx1]
                        cc = c[by0 - oy:by1 - oy, bx0 - ox:bx1 - ox]
                        same = (np.abs(cc[..., :3] - sub[..., :3]).max(2) <= 10) & (sub[..., 3] >= 200) & (cc[..., 3] >= 200)
                        a = a.copy()
                        a[by0 - oy:by1 - oy, bx0 - ox:bx1 - ox][same] = 0
                A.add(a, fn.split("/")[-1])
            assets.append(A)
        bp = book / "base.png"
        key = f"flipbook {book.name}/base.png"
        if bp.exists() and (not only or only in key):
            A = Asset(key, "flipbook base"); A.add(np.asarray(Image.open(bp).convert("RGBA"))[..., 3].astype(np.float32), "base"); assets.append(A)


# cut-outs the builder replaces with their flipbooks (HeroFrameBuilder: press, balcony, market, the panel workers and
# the porter's job): never drawn, so never audited
REPLACED = {"S_platen.png": "press", "S_pressman.png": "press", "S_woman.png": "press", "S_balcony.png": "balcony",
            "S_market.png": "market", "S_baker.png": "baker", "S_blacksmith.png": "smith", "S_carpenter.png": "carpenter",
            "S_scribe.png": "scribe", "S_potter.png": "potter", "S_binder.png": "binder", "S_reader.png": "reader",
            "S_porter.png": "porter_job"}


def painting_edges():
    """{sprite path relative to HeroFrame: [edges]} where the sprite's rect lies on the painting's own border (its top,
    its bottom, the first panel's left, the last panel's right): the world ends there, and tools/qa/opening_check.py
    proves no camera ever shows past it."""
    out = {}
    hf = json.loads((HF / "hero_frame.json").read_text())
    pad = 200
    plate_h = hf["plate_px"][1]
    jsons = [("", hf)] + [(f"Panel{n}/", json.loads((HF / f"Panel{n}" / f"panel{n}.json").read_text()))
                           for n in (2, 3, 4, 5) if (HF / f"Panel{n}" / f"panel{n}.json").exists()]
    right = max(jj.get("plate_px", hf["plate_px"])[0] for _, jj in jsons) + pad
    for pre, jj in jsons:
        for nm, sp in jj.get("sprites", {}).items():
            r = sp.get("rect_px")
            if not r:
                continue
            e = []
            if r[1] <= pad: e.append("top")
            if r[3] >= pad + plate_h: e.append("bottom")
            if r[0] <= pad: e.append("left")
            if r[2] >= right: e.append("right")
            if e:
                out[pre + sp["file"]] = e
    return out


def sprites(assets, only):
    files = [p for p in HF.glob("*.png") if not p.name.startswith("L") and p.name not in SKIP_SPRITES]
    for pdir in sorted(HF.glob("Panel*")):
        files += [p for p in pdir.glob("*.png") if p.name.startswith(("S_", "O_")) and not p.name.endswith("_n.png")]
    for sub in ("flags", "far", "clouds", "fx"):
        files += [p for p in (HF / "living" / sub).glob("*.png") if p.name not in SKIP_SPRITES]
    # the few World/ textures the Hero Frame street itself loads (HeroFrameBuilder / HeroFrameLiving): kid shadows,
    # motes, dust, flecks, blades, light shafts, cloud wisps, Kiln-Swifts, Chalk-Moths; the rest of World/ is the
    # dropped Sunlit Margin and never read
    W_ = ART / "World"
    for rel in ("actors/kid_shadow.png", "actors/contact_shadow.png", "fx/mote.png", "dust.png", "fx_fleck.png", "fx_blade.png",
                "fx/shaft.png", "fx_swift_0.png", "fx_swift_1.png", "fx_swift_2.png", "fx_moth_0.png", "fx_moth_1.png"):
        if (W_ / rel).exists():
            files.append(W_ / rel)
    files += sorted((W_ / "fx/clouds").glob("*.png"))
    for p in sorted(files):
        if p.name in REPLACED and (HF / "flipbooks" / REPLACED[p.name]).exists():
            continue
        key = f"sprite {p.relative_to(HF)}" if HF in p.parents else f"sprite World/{p.relative_to(ART / 'World')}"
        if only and only not in key:
            continue
        im = Image.open(p)
        if im.mode not in ("RGBA", "LA", "P"):
            continue
        a = np.asarray(im.convert("RGBA"))[..., 3].astype(np.float32)
        if a.min() >= 250:            # an opaque plate, not a cut-out
            continue
        A = Asset(key, "sprite"); A.add(a, p.name); assets.append(A)


def kids(assets, only):
    for kid in ("Kai", "Ishia"):
        d = ART / "Characters" / kid
        at = json.loads((d / f"{kid.lower()}_atlas.json").read_text())
        pages = {}
        for c in at["clips"]:
            key = f"kid {kid.lower()}/{c['name']}"
            if only and only not in key:
                continue
            A = Asset(key, "kid drawing")
            for dr in c["drawings"]:
                pg = dr["page"]
                if pg not in pages:
                    pages[pg] = np.asarray(Image.open(d / at["pages"][pg]["color"]).convert("RGBA"))[..., 3]
                P = pages[pg]
                x, y, w, h = dr["rect"]
                top = P.shape[0] - y - h
                A.add(P[top:top + h, x:x + w].astype(np.float32), dr["name"])
            assets.append(A)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    ap.add_argument("--json", default=str(ROOT / "captures/qa/border_clip_report.json"))
    a = ap.parse_args()
    assets = []
    giant_videos(assets, a.only)
    flipbooks(assets, a.only)
    sprites(assets, a.only)
    kids(assets, a.only)
    tags = manifest()
    fails, rows = 0, []
    total_frames = 0
    for A in assets:
        tg = tagged(A.key, tags)
        exposed = {e: A.hit_frames[e] for e in EDGES if A.hit_frames[e] and e not in tg}
        if A.kind == "giant video":       # the owner's rule: never within 20 px of a quad edge
            for e in EDGES:
                if e not in tg and A.near[e] is not None and A.near[e] < GIANT_MARGIN and e not in exposed:
                    exposed[e] = 0; A.first_hit[e] = f"nearest {A.near[e]} px < {GIANT_MARGIN}"
        ok = not exposed and A.unreadable is None
        if A.unreadable is not None:
            print(f"FAIL {A.key:52s} unreadable: {A.unreadable}")
        fails += not ok
        total_frames += A.frames
        rows.append({"asset": A.key, "kind": A.kind, "frames": A.frames, "pass": ok,
                     "exposed_hits": {e: {"frames": A.hit_frames[e], "max_px": A.hit_max[e], "first": A.first_hit[e]} for e in exposed},
                     "tagged": {e: {"frames": A.hit_frames[e], "why": tg[e]} for e in tg if A.hit_frames[e]},
                     "nearest_px": A.near})
        if exposed:
            print(f"FAIL {A.key:52s} frames {A.frames:4d}  " + "  ".join(
                f"{e}: {A.hit_frames[e]} frames (max {A.hit_max[e]} px, first {A.first_hit[e]})" for e in exposed))
    near_miss = [r for r in rows if r["pass"] and any(v is not None and v < 2 and e not in r["tagged"] and not tagged(r["asset"], tags).get(e)
                                                     for e, v in r["nearest_px"].items())]
    for r in near_miss:
        print(f"near {r['asset']:52s} nearest px {r['nearest_px']}")
    print(f"\n{len(assets)} assets, {total_frames} frames: {len(assets) - fails} pass, {fails} FAIL; "
          f"{sum(1 for r in rows if r['tagged'])} with tagged (occluded/attached) edges; {len(near_miss)} within 1 px of an edge")
    out = Path(a.json); out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps({"threshold": THR, "assets": rows}, indent=1))
    print("report:", out)
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
