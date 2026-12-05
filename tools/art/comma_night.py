"""Night of the Basin: Comma by the warm kiln. Her own drawings, cut free of the press's stack of sheets.

    ~/.venvs/ochrebound/bin/python -I tools/art/comma_night.py [--check DIR]

By day Comma sleeps on the press's stack of fresh sheets (tools/art/comma.py, an in-place book: base.png holds the cabinet,
the stack and her at rest, each frame an actor layer over it). At night (the owner's Night mandate: "Comma by the warm
kiln") she sleeps on the warm threshold of the Door of the Kiln instead. Every drawing of both her loops (a: asleep, b:
waking to look and settling) is composited exactly as the game composites it (premultiplied in linear light, the patch at
its offset), and the cat is cut from it by what differs from the street as it was painted before she was (the press's
stack without her: flipbook.l4_crop of the same box): a clear change near her resting silhouette (S_comma.png), the
largest piece, holes closed, softened by a pixel. Each drawing is saved whole (no base under it), cropped to the box every
drawing fits, bottom-centre on the step, premultiplied in linear light like every cut-out (hero_frame_grade).

Writes unity/Ochrebound/Assets/Ochrebound/Art/Night/comma/{a,b}/f_NNN.png and comma_night.json (size, the frames).
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import flipbook as fb  # noqa: E402
import hero_frame_grade as hg  # noqa: E402

ROOT = HERE.parents[1]
BOOK = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks/comma"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Night/comma"


def s2l(x):
    return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)


def l2s(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - 0.055)


def load(path):
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255


def main(check=None):
    j = json.loads((BOOK / "comma.json").read_text())
    sc = j["scale"]
    base = load(BOOK / "base.png")
    H, W = base.shape[:2]
    bw, bh = j["size_px"]
    bwS, bhS = int(round(bw * sc)), int(round(bh * sc))
    top = H - bhS                                              # the base's content sits at the bottom of its padded image
    # premultiplied linear: what the GPU blends
    Bl = s2l(base[..., :3]); Ba = base[..., 3]
    # the street before she was painted onto it, at the base's size
    ref = fb.l4_crop(j["plate_box_px"])
    refS = cv2.resize(np.clip(ref, 0, 1), (bwS, bhS), interpolation=cv2.INTER_AREA)
    refI = np.zeros((H, W, 4), np.float32); refI[top:top + bhS, :bwS] = refS
    refLab = cv2.cvtColor((np.clip(refI[..., :3], 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    sil = np.asarray(Image.open(ROOT / "ArtDirection/hero_frame/S_comma.png").convert("RGBA"))[..., 3].astype(np.float32) / 255
    silS = cv2.resize(sil, (bwS, bhS), interpolation=cv2.INTER_AREA)
    silI = np.zeros((H, W), np.float32); silI[top:top + bhS, :bwS] = silS
    near = cv2.dilate((silI > 0.3).astype(np.uint8), np.ones((31, 31), np.uint8)) > 0

    frames = []                                                # (loop key, index, straight rgb, coverage)
    for lp in j["loops"]:
        key = lp["key"]; offs = lp["offsets"]; sizes = lp["sizes"]
        for i, f in enumerate(lp["files"]):
            pl, pa = Bl.copy(), Ba.copy()
            p = load(BOOK / f)
            ox, oy = offs[2 * i], offs[2 * i + 1]
            wp, hp, w_, h_ = sizes[4 * i:4 * i + 4]
            if w_ > 4 or h_ > 4:
                patch = p[hp - h_:, :w_]
                x0 = int(round(ox * sc)); y0 = top + int(round(oy * sc))
                x1 = min(W, x0 + w_); y1 = min(H, y0 + h_)
                patch = patch[:y1 - y0, :x1 - x0]
                a = patch[..., 3]
                pl[y0:y1, x0:x1] = s2l(patch[..., :3]) + pl[y0:y1, x0:x1] * (1 - a[..., None])
                pa[y0:y1, x0:x1] = a + pa[y0:y1, x0:x1] * (1 - a)
            straight = l2s(pl / np.maximum(pa[..., None], 1e-4))
            lab = cv2.cvtColor((np.clip(straight, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
            d = cv2.GaussianBlur(np.linalg.norm(lab - refLab, axis=2), (0, 0), 1.0)
            m = ((d > 14.0) & near & (pa > 0.5)) | (silI > 0.5)
            m = cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
            n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
            if n > 1:
                big = 1 + int(np.argmax(st[1:, cv2.CC_STAT_AREA]))
                m = (lab_ == big).astype(np.uint8)
            m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
            ff = m.copy(); mk = np.zeros((H + 2, W + 2), np.uint8); cv2.floodFill(ff, mk, (0, 0), 1); m = m | (1 - ff)
            frames.append((key, i, straight, m, lab))
    # the sheet she sleeps on comes with her (she likes warm paper); what lies below it does not, unless it is her
    # (a tail slipping over the edge is ginger or brown, the stack's lower sheets are pale); and a pixel's rim of the
    # wall or the stack round her back goes (one pixel in, everywhere but along the sheet)
    m0 = frames[0][3]
    sheetRow = int(np.nonzero(m0.max(1) > 0)[0].max())
    rows = np.arange(H)[:, None]
    out = []
    for key, i, straight, m, lab in frames:
        Lc = lab[..., 0] * 100.0 / 255.0; chroma = np.hypot(lab[..., 1] - 128.0, lab[..., 2] - 128.0)
        below = rows > sheetRow
        pale = (Lc > 66.0) & (chroma < 30.0)
        m = (m > 0) & ~(below & pale)
        n2, l2, st2, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), 8)
        if n2 > 1:
            m = l2 == 1 + int(np.argmax(st2[1:, cv2.CC_STAT_AREA]))      # her, not a speck left of the stack
        er = cv2.erode(m.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        m = np.where(rows >= sheetRow - 2, m, er)
        cov = np.clip(cv2.GaussianBlur(m.astype(np.float32), (0, 0), 0.8), 0, 1)
        out.append((key, i, straight, cov))
    frames = out

    # one box every drawing fits, bottom-centred on where her body rests
    ys, xs = np.nonzero(np.max([c for *_, c in frames], 0) > 0.02)
    x0, x1, y0, y1 = xs.min() - 2, xs.max() + 3, ys.min() - 2, ys.max() + 3
    restY = sheetRow                                                       # the sheet's lowest row: it lies on the step
    OUT.mkdir(parents=True, exist_ok=True)
    for sub in ("a", "b"):
        (OUT / sub).mkdir(exist_ok=True)
        for f in (OUT / sub).glob("*.png"):
            f.unlink()
    files = {"a": [], "b": []}
    sheet = []
    cw, ch = int(x1 - x0), int(y1 - y0)
    Wp, Hp = -(-cw // 4) * 4, -(-ch // 4) * 4                              # sides in 4s (block compression), content bottom-left
    for key, i, rgb, cov in frames:
        crop = np.zeros((Hp, Wp, 4), np.float32)
        crop[Hp - ch:, :cw] = np.dstack([rgb[y0:y1, x0:x1], cov[y0:y1, x0:x1]])
        p = OUT / key / f"f_{i:03d}.png"
        Image.fromarray((np.clip(crop, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(p)
        hg.edge_premultiply(p)
        files[key].append(f"{key}/f_{i:03d}.png")
        if check is not None and i % 47 == 0:
            bg = np.float32([0.10, 0.12, 0.20])
            sheet.append(crop[..., :3] * crop[..., 3:4] + bg * (1 - crop[..., 3:4]))
    # the pivot (Unity's, from the bottom-left, 0..1): the middle of her, on the sheet's lowest row
    meta = {"note": "Comma's own drawings (both loops), cut from the press's stack by tools/art/comma_night.py",
            "size_px": [Wp, Hp], "pivot": [float((cw / 2.0) / Wp), float((y1 - 1 - restY) / Hp)],
            "fps": j["fps"],
            "a": files["a"], "b": files["b"], "base_px_per_box_px": sc}
    (OUT / "comma_night.json").write_text(json.dumps(meta, indent=1))
    if check is not None and sheet:
        Path(check).mkdir(parents=True, exist_ok=True)
        img = np.concatenate([np.concatenate(sheet[k:k + 4], 1) for k in range(0, len(sheet) - len(sheet) % 4, 4)], 0)
        Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).resize((img.shape[1] * 3, img.shape[0] * 3), Image.NEAREST).save(Path(check) / "comma_night.png")
    print(f"comma: {len(frames)} drawings, box {x1 - x0} x {y1 - y0} px, rest foot row {restY - y0}")


if __name__ == "__main__":
    a = sys.argv[1:]
    main(a[a.index("--check") + 1] if "--check" in a else None)
