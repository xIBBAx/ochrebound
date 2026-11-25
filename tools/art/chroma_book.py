"""Background townsfolk in real motion, keyed on chroma (owner, 25 Nov 2026: "the background characters, objects ... should
be in motion using video, making sure nothing gets torn"; "the video generated should be background pink, green or blue
so that cropping gets much easier ... the full video should be seen").

A painted cut-out of the hero frame (S_<name>.png, e.g. the couple on the balcony, the scribe and the woman at the
market stall) was set on flat magenta (flow_chroma/<name>_first.png, placements.json), repainted crisp and complete by
ChatGPT on the same magenta (<name>_chatgpt1.png), and animated by Flow from that image (first = last frame). Here every
frame of every clip is keyed whole on its own magenta (no box, no gate: nothing is ever cut), despilled, colour-matched
to the shipped cut-out (Lab mean and spread on the figures) and laid exactly where the cut-out stood (feet on the same
line, the same height), then written as an in-place flipbook (version 2: a transparent still, each frame a tight crop
with its offset) that FlipbookActor plays continuously, loop after loop in a varied order. The plane behind the cut-out
was already painted clean (tools/art/sprite_holes.py), so nothing is left behind the moving figures.

    ~/.venvs/ochrebound/bin/python -I tools/art/chroma_book.py NAME CLIP.mp4 [CLIP.mp4 ...]
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import orom_titan as ot                     # key_alpha / matte / despill (the same keyer as the Titan's)

ROOT = Path("/mnt/d/ochrebound")
FC = ROOT / "ArtDirection/flow_chroma"
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
SCALE = 1.0                                 # book px per plate px (the cut-outs were drawn at canvas resolution)
# the couple on the balcony stand BEHIND its parapet (the red rug over the stone): the painting shows them from the head
# down to the parapet, so the repaint (whole figures, feet and all) is matched by the head and the parapet cuts them at
# the shins as painted; the market's scribe and woman stand on the terrace, matched by their feet
CONFIG = {"balcony": {"behind_parapet": True, "visible_frac": 0.84}, "market": {}}


def bbox(a, t=0.5):
    ys, xs = np.nonzero(a > t)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def frames_of(p):
    cap = cv2.VideoCapture(str(p)); out = []
    while True:
        ok, f = cap.read()
        if not ok:
            break
        out.append(cv2.cvtColor(f, cv2.COLOR_BGR2RGB))
    cap.release()
    if len(out) > 2 and np.abs(out[-1].astype(np.int16) - out[0].astype(np.int16)).mean() < 2.0:
        out = out[:-1]                      # the last frame repeats the first: the loop never stalls on it
    return out


def build(name, clips):
    hf = json.loads((ART / "hero_frame.json").read_text())
    rect = hf["sprites"][name]["rect_px"]                       # canvas px
    S = np.asarray(Image.open(ROOT / f"ArtDirection/hero_frame/S_{name}.png").convert("RGBA")).astype(np.float32) / 255
    pl = json.loads((FC / "placements.json").read_text())[name]
    s, (ox, oy) = pl["frame_px_per_canvas_px"], pl["offset_px"]
    first = np.asarray(Image.open(FC / f"{name}_first.png").convert("RGB"))
    FH, FW = first.shape[:2]
    # the first frame's figure (the old cut-out, set on magenta) and ChatGPT's repaint: matched by their silhouettes'
    # feet line and height (the repaint redraws every stroke, SIFT has little to hold on to)
    af = ot.matte(first)
    fx0, fy0, fx1, fy1 = bbox(af)
    chat = np.asarray(Image.open(FC / f"{name}_chatgpt1.png").convert("RGB"))
    chat = cv2.resize(chat, (FW, FH), interpolation=cv2.INTER_AREA)
    ac = ot.matte(chat)
    cx0, cy0, cx1, cy1 = bbox(ac)
    cfg = CONFIG.get(name, {})
    if cfg.get("behind_parapet"):
        # head on head; the old visible height is the repaint's head-to-shin (visible_frac of its full height)
        k = (fy1 - fy0) / max(1, cfg["visible_frac"] * (cy1 - cy0))
        tx = (fx0 + fx1) / 2 - k * (cx0 + cx1) / 2
        ty = fy0 - k * cy0
    else:
        k = (fy1 - fy0) / max(1, cy1 - cy0)
        # chat px -> first px: scale k about the repaint's feet centre onto the old feet centre
        tx = (fx0 + fx1) / 2 - k * (cx0 + cx1) / 2
        ty = fy1 - k * cy1
    # first px -> canvas px: (p - offset) / s + rect origin
    A = np.float32([[k / s, 0, (tx - ox) / s + rect[0]], [0, k / s, (ty - oy) / s + rect[1]]])
    # the output box (canvas px): the cut-out's rect with room for every gesture (a third of its size each side)
    w0, h0 = rect[2] - rect[0], rect[3] - rect[1]
    bx0, by0 = int(rect[0] - w0 * 0.35), int(rect[1] - h0 * 0.35)
    bx1, by1 = int(rect[2] + w0 * 0.35), int(rect[3] + 2)                  # nothing below the feet
    BW, BH = bx1 - bx0, by1 - by0
    Ab = A.copy(); Ab[0, 2] -= bx0; Ab[1, 2] -= by0
    # colour: the repaint's palette matched to the shipped cut-out's (Lab, on the figures)
    Sc = (S[..., :3] * 255).astype(np.uint8); Sm = S[..., 3] > 0.9
    labS = cv2.cvtColor(Sc, cv2.COLOR_RGB2LAB).astype(np.float32)
    ref_frame = None
    loops = []
    out_dir = ART / "flipbooks" / name
    if out_dir.exists():
        for p in out_dir.rglob("*.png"):
            p.unlink()
    out_dir.mkdir(parents=True, exist_ok=True)
    T = None
    edge = []
    for li, clip in enumerate(clips):
        key = chr(ord("a") + li)
        (out_dir / key).mkdir(exist_ok=True)
        files, offs, sizes = [], [], []
        fr = frames_of(clip)
        for i, f in enumerate(fr):
            f = cv2.resize(f, (FW, FH), interpolation=cv2.INTER_AREA)
            a = ot.matte(f)
            col = ot.despill(f, a)                                            # 0..1 float
            if T is None:
                # fit on the first frame of the first clip, warped onto the cut-out
                cw = cv2.warpAffine(col, A - np.float32([[0, 0, rect[0]], [0, 0, rect[1]]]), (S.shape[1], S.shape[0]), flags=cv2.INTER_AREA)
                aw = cv2.warpAffine(a, A - np.float32([[0, 0, rect[0]], [0, 0, rect[1]]]), (S.shape[1], S.shape[0]), flags=cv2.INTER_AREA)
                on = (aw > 0.9) & Sm
                labC = cv2.cvtColor((np.clip(cw, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
                T = []
                for c in range(3):
                    m1, s1 = labC[..., c][on].mean(), labC[..., c][on].std(); m2, s2 = labS[..., c][on].mean(), labS[..., c][on].std()
                    kk = float(np.clip(s2 / max(s1, 1e-3), 0.6, 1.5)); T.append([kk, float(m2 - kk * m1)])
            lab = cv2.cvtColor((np.clip(col, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
            for c, (kk, bb) in enumerate(T):
                lab[..., c] = lab[..., c] * kk + bb
            col = cv2.cvtColor(np.clip(lab, 0, 255).astype(np.uint8), cv2.COLOR_LAB2RGB).astype(np.float32) / 255
            # premultiplied downscale onto the box (canvas px): coverage-weighted colour, no halo
            cw = cv2.warpAffine(col * a[..., None], Ab, (BW, BH), flags=cv2.INTER_AREA)
            aw = np.clip(cv2.warpAffine(a, Ab, (BW, BH), flags=cv2.INTER_AREA), 0, 1)
            if cfg.get("behind_parapet"):            # the parapet's top (the cut-out's own lowest painted row) hides the rest
                cut = rect[1] + int(np.nonzero((S[..., 3] > 0.5).any(1))[0].max()) - by0
                aw[cut:] = 0
                cw[cut:] = 0
            straight = cw / np.maximum(aw[..., None], 1e-4)
            edge.append(float(max(aw[0].max(), aw[:, 0].max(), aw[:, -1].max(), 0 if cfg.get("behind_parapet") else aw[-1].max())))
            ys, xs = np.nonzero(aw > 0.004)
            x0, y0, x1, y1 = max(0, xs.min() - 2), max(0, ys.min() - 2), min(BW, xs.max() + 3), min(BH, ys.max() + 3)
            c_, a_ = straight[y0:y1, x0:x1], aw[y0:y1, x0:x1]
            h_, w_ = a_.shape
            Hp, Wp = -(-h_ // 4) * 4, -(-w_ // 4) * 4
            img = np.zeros((Hp, Wp, 4), np.uint8)
            img[Hp - h_:, :w_] = np.dstack([np.clip(c_ * 255, 0, 255), np.clip(a_ * 255, 0, 255)]).astype(np.uint8)
            fn = f"{key}/f_{i:03d}.png"
            Image.fromarray(img).save(out_dir / fn)
            ot_hg_premul(out_dir / fn)
            files.append(fn); offs += [int(x0), int(y0)]; sizes += [int(Wp), int(Hp), int(w_), int(h_)]
        loops.append({"key": key, "files": files, "offsets": offs, "sizes": sizes})
        print(f"{name} {key}: {len(files)} frames from {Path(clip).name}", flush=True)
    Image.fromarray(np.zeros((4, 4, 4), np.uint8)).save(out_dir / "base.png")
    meta = {"version": 2, "fps": 24, "kind": "in_place_v2", "keyed": "chroma (magenta)",
            "plate_box_px": [bx0 - 200, by0 - 200, bx1 - 200, by1 - 200], "scale": SCALE, "size_px": [BW, BH],
            "base": {"file": "base.png", "size": [4, 4]}, "base_file": "base.png", "loops": loops,
            "colour_lab": T, "placement": A.tolist(), "max_border_cover": round(max(edge), 4)}
    (out_dir / f"{name}.json").write_text(json.dumps(meta, indent=1))
    print(f"{name}: box canvas {[bx0, by0, bx1, by1]}, border coverage max {max(edge):.4f} (must be ~0: nothing cut)")


def ot_hg_premul(p):
    import hero_frame_grade as hg
    hg.edge_premultiply(p)


if __name__ == "__main__":
    build(sys.argv[1], sys.argv[2:])
