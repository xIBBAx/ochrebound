"""Split an illustrated plate into parallax RGBA layers on the 2D art itself (the owner's fallback when the
Qwen-Image-Layered Space is out of reach): Depth Anything V2 for depth, SAM 2.1 for object masks from box/point
prompts, LaMa to inpaint what each layer hid. All three run as ONNX on the CPU (models in D:/ochrebound-tools/models).

    ~/.venvs/ochrebound/bin/python -I tools/art/plate_layers.py depth PLATE OUT.npy
    ~/.venvs/ochrebound/bin/python -I tools/art/plate_layers.py sam PLATE PROMPTS.json OUTDIR
    ~/.venvs/ochrebound/bin/python -I tools/art/plate_layers.py inpaint IMAGE MASK OUT

Never Blender, never a procedural repaint: every pixel of every layer comes from the plate or from LaMa's fill of it.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
import onnxruntime as ort
from PIL import Image

MODELS = Path("/mnt/d/ochrebound-tools/models")
SO = ort.SessionOptions(); SO.intra_op_num_threads = 10


def load(p):
    return np.asarray(Image.open(p).convert("RGB"))


def depth(plate, out):
    """Relative inverse depth (bigger = nearer), at the plate's size."""
    img = load(plate)
    H, W = img.shape[:2]
    h = 518; w = int(round(W / H * h / 14)) * 14
    x = cv2.resize(img, (w, h), interpolation=cv2.INTER_CUBIC).astype(np.float32) / 255
    x = (x - [0.485, 0.456, 0.406]) / [0.229, 0.224, 0.225]
    x = x.transpose(2, 0, 1)[None].astype(np.float32)
    s = ort.InferenceSession(str(MODELS / "depth_anything_v2_small.onnx"), SO, providers=["CPUExecutionProvider"])
    d = s.run(None, {s.get_inputs()[0].name: x})[0][0]
    d = cv2.resize(d, (W, H), interpolation=cv2.INTER_CUBIC)
    d = (d - d.min()) / (d.max() - d.min() + 1e-6)
    np.save(out, d.astype(np.float32))
    Image.fromarray((d * 255).astype(np.uint8)).save(str(out).replace(".npy", ".png"))
    print("depth", d.shape)


class Sam:
    """SAM 2.1 tiny (onnx-community export): encode once, then decode masks from boxes and points."""

    def __init__(self, img):
        self.enc = ort.InferenceSession(str(MODELS / "sam2/vision_encoder.onnx"), SO, providers=["CPUExecutionProvider"])
        self.dec = ort.InferenceSession(str(MODELS / "sam2/prompt_encoder_mask_decoder.onnx"), SO, providers=["CPUExecutionProvider"])
        self.H, self.W = img.shape[:2]
        x = cv2.resize(img, (1024, 1024), interpolation=cv2.INTER_LINEAR).astype(np.float32) / 255
        x = (x - [0.485, 0.456, 0.406]) / [0.229, 0.224, 0.225]
        x = x.transpose(2, 0, 1)[None].astype(np.float32)
        names = [i.name for i in self.enc.get_inputs()]
        self.feats = dict(zip([o.name for o in self.enc.get_outputs()], self.enc.run(None, {names[0]: x})))

    def mask(self, box=None, points=None, labels=None):
        """onnx-community SAM 2.1 layout: points (B,1,N,2) with labels (1 positive, 0 negative, -1 padding) and boxes
        (B,K,4), all in the 1024 x 1024 input frame."""
        sx, sy = 1024 / self.W, 1024 / self.H
        pts = [[px * sx, py * sy] for px, py in (points or [])]
        lab = list(labels or [1] * len(pts))
        if not pts:
            pts, lab = [[0.0, 0.0]], [-1]
        boxes = np.zeros((1, 0, 4), np.float32)
        if box is not None:
            x0, y0, x1, y1 = box
            boxes = np.array([[[x0 * sx, y0 * sy, x1 * sx, y1 * sy]]], np.float32)
        feed = {"input_points": np.array(pts, np.float32)[None, None], "input_labels": np.array(lab, np.int64)[None, None],
                "input_boxes": boxes}
        feed.update(self.feats)
        outs = dict(zip([o.name for o in self.dec.get_outputs()], self.dec.run(None, feed)))
        scores = next(v for k, v in outs.items() if "iou" in k or "score" in k)
        masks = next(v for k, v in outs.items() if "mask" in k)
        k = int(np.argmax(scores.reshape(-1)))
        m = masks.reshape(-1, *masks.shape[-2:])[k]
        m = cv2.resize(m.astype(np.float32), (self.W, self.H), interpolation=cv2.INTER_LINEAR)
        return (m > 0).astype(np.uint8)


def sam(plate, prompts, outdir):
    img = load(plate)
    out = Path(outdir); out.mkdir(parents=True, exist_ok=True)
    s = Sam(img)
    print("encoder outputs", {k: v.shape for k, v in s.feats.items()}, "decoder inputs", [(i.name, i.shape) for i in s.dec.get_inputs()])
    for name, p in json.loads(Path(prompts).read_text()).items():
        m = s.mask(p.get("box"), p.get("points"), p.get("labels"))
        Image.fromarray(m * 255).save(out / f"{name}.png")
        print(name, int(m.sum()))


_LAMA = None


def lama(img, mask):
    """LaMa inpaint at 512 (Carve/LaMa-ONNX takes 512 x 512), pasted back only inside the mask."""
    global _LAMA
    if _LAMA is None:
        _LAMA = ort.InferenceSession(str(MODELS / "lama_fp32.onnx"), SO, providers=["CPUExecutionProvider"])
    s = _LAMA
    H, W = img.shape[:2]
    x = cv2.resize(img, (512, 512), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
    m = (cv2.resize(mask, (512, 512), interpolation=cv2.INTER_NEAREST) > 0).astype(np.float32)
    # the hole is NOT blanked: callers hand LaMa a push-pull colour context under it (blanked, large holes come back
    # dark and murky). Holes must therefore never carry an object's silhouette (LaMa paints the object back in).
    names = [i.name for i in s.get_inputs()]
    y = s.run(None, {names[0]: x.transpose(2, 0, 1)[None], names[1]: m[None, None]})[0][0]
    y = y.transpose(1, 2, 0)
    y = y if y.max() > 2 else y * 255
    y = cv2.resize(np.clip(y, 0, 255).astype(np.uint8), (W, H), interpolation=cv2.INTER_CUBIC)
    return y


def lama_tiled(img, mask, tile=512, scale=0.5):
    """LaMa over a masked region in overlapping windows blended with a raised-cosine weight (no tile edges), worked at
    half resolution so every window sees four times the painting around the hole; the fill is then brought back to
    full size and feathered into the original inside the mask only."""
    out = img.copy()
    if not mask.any():
        return out
    H, W = mask.shape
    sw, sh = max(1, int(W * scale)), max(1, int(H * scale))
    small = cv2.resize(img, (sw, sh), interpolation=cv2.INTER_AREA)
    sm = cv2.resize(mask.astype(np.uint8), (sw, sh), interpolation=cv2.INTER_NEAREST)
    acc = np.zeros((sh, sw, 3), np.float32); wsum = np.zeros((sh, sw), np.float32)
    win = np.outer(np.hanning(tile), np.hanning(tile)).astype(np.float32) + 1e-3
    step = tile // 2
    ys, xs = np.nonzero(sm)
    ylo, yhi = max(0, ys.min() - step), min(sh, ys.max() + step)
    xlo, xhi = max(0, xs.min() - step), min(sw, xs.max() + step)
    for y0 in range(ylo, max(ylo + 1, yhi - step), step):
        for x0 in range(xlo, max(xlo + 1, xhi - step), step):
            y1, x1 = min(sh, y0 + tile), min(sw, x0 + tile)
            ya, xa = max(0, y1 - tile), max(0, x1 - tile)
            mm = sm[ya:y1, xa:x1]
            if not mm.any():
                continue
            fill = lama(small[ya:y1, xa:x1], mm).astype(np.float32)
            ww = win[: y1 - ya, : x1 - xa]
            acc[ya:y1, xa:x1] += fill * ww[..., None]; wsum[ya:y1, xa:x1] += ww
    filled = small.astype(np.float32).copy()
    ok = wsum > 1e-3
    filled[ok] = acc[ok] / wsum[ok][..., None]
    big = cv2.resize(np.clip(filled, 0, 255).astype(np.uint8), (W, H), interpolation=cv2.INTER_CUBIC)
    feather = cv2.GaussianBlur(mask.astype(np.float32), (0, 0), 2.0)
    feather = np.maximum(feather, mask.astype(np.float32))[..., None]
    return (img.astype(np.float32) * (1 - feather) + big.astype(np.float32) * feather).astype(np.uint8)


def inpaint(image, mask, outp):
    img = load(image); m = np.asarray(Image.open(mask).convert("L"))
    Image.fromarray(lama_tiled(img, (m > 127).astype(np.uint8))).save(outp)
    print("inpainted", outp)


if __name__ == "__main__":
    cmd = sys.argv[1]
    {"depth": lambda: depth(sys.argv[2], sys.argv[3]),
     "sam": lambda: sam(sys.argv[2], sys.argv[3], sys.argv[4]),
     "inpaint": lambda: inpaint(sys.argv[2], sys.argv[3], sys.argv[4])}[cmd]()
