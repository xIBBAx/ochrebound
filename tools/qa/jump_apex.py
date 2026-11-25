"""The kids' jump, seen on the live page (winnode/web_proof.js ... jump): for each stop, the frame where they are
highest, next to the standing frame before the jump, cropped round them, so the shadows can be judged where they lie
(owner, 25 Nov 2026: a shadow stays on the stones under them, never in the air at their feet).

The camera holds still in height and the kids jump straight up, so what changes from the standing frame round the
middle of the picture is them: the apex is the frame whose changed pixels reach highest. Writes OUTDIR/jump_K.jpg
(standing | apex) and prints the apex height in pixels.

    ~/.venvs/ochrebound/bin/python -I tools/qa/jump_apex.py OUTDIR
"""
import sys
from pathlib import Path

import cv2
import numpy as np


def main(out):
    out = Path(out)
    for d in sorted(p for p in out.glob("stop*") if p.is_dir()):
        fs = sorted(d.glob("f*.jpg"))
        if len(fs) < 5:
            continue
        ims = [cv2.imread(str(f)) for f in fs]
        H, W = ims[0].shape[:2]
        ref = ims[0].astype(np.int16)
        x0, x1, y0, y1 = int(W * 0.18), int(W * 0.72), int(H * 0.25), int(H * 0.98)
        best, bi, top_ref = 10 ** 9, 0, None
        tops = []
        for i, im in enumerate(ims):
            dif = np.abs(im.astype(np.int16) - ref).max(2)[y0:y1, x0:x1] > 40
            dif = cv2.morphologyEx(dif.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
            rows = np.nonzero(dif.any(1))[0]
            top = rows.min() + y0 if len(rows) and dif.sum() > 150 else 10 ** 9
            tops.append(top)
            if top < best:
                best, bi = top, i
        # where the kids stand: the lowest changed rows of the apex frame's columns, on the standing frame
        dif = np.abs(ims[bi].astype(np.int16) - ref).max(2) > 40
        cols = np.nonzero(dif[y0:y1, x0:x1].any(0))[0]
        cx0 = max(0, x0 + (cols.min() if len(cols) else 0) - 60); cx1 = min(W, x0 + (cols.max() if len(cols) else W) + 60)
        cy0 = max(0, best - 40); cy1 = min(H, int(H * 0.98))
        pair = np.concatenate([ims[0][cy0:cy1, cx0:cx1], np.full((cy1 - cy0, 8, 3), 255, np.uint8), ims[bi][cy0:cy1, cx0:cx1]], 1)
        sc = min(2.0, 900 / max(1, pair.shape[1]))
        pair = cv2.resize(pair, None, fx=sc, fy=sc, interpolation=cv2.INTER_CUBIC)
        cv2.imwrite(str(out / f"jump_{d.name}.jpg"), pair, [cv2.IMWRITE_JPEG_QUALITY, 92])
        cv2.imwrite(str(out / f"apex_{d.name}.png"), ims[bi])
        print(f"{d.name}: {len(fs)} frames, apex frame {bi} (changed top row {best}px), crop x {cx0}-{cx1} y {cy0}-{cy1}")


if __name__ == "__main__":
    main(sys.argv[1])
