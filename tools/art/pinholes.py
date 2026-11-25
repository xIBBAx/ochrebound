"""Close small see-through holes enclosed by solid paint (25 Nov 2026: the sky showed through a 33 x 7 px hole in the
forge's ceiling on Panel 2's street plane at cam 22.5-24). Each hole is filled with the plane's OWN brushwork: the
neighbouring patch (shifted up, down, left or right, clear of the hole) whose ring of paint best matches the ring
round the hole is copied in, solid, with a 2 px melt at the rim. Nothing is blurred or invented.
    fix(rgba uint8) -> (rgba, n_holes, px)
"""
import numpy as np
import cv2


def fix(a, max_area=6000):
    a = a.copy()
    al = a[..., 3].astype(np.float32) / 255
    clear = (al < 0.5).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(clear, 4)
    H, W = al.shape
    done = 0; px = 0
    for i in range(1, n):
        x, y, w, h, area = st[i]
        if area > max_area or x == 0 or y == 0 or x + w >= W or y + h >= H:
            continue
        m = (lab[y:y + h, x:x + w] == i)
        pad = 6
        X0, Y0, X1, Y1 = x - pad, y - pad, x + w + pad, y + h + pad
        if X0 < 0 or Y0 < 0 or X1 > W or Y1 > H:
            continue
        hm = np.zeros((Y1 - Y0, X1 - X0), np.uint8); hm[pad:pad + h, pad:pad + w] = m
        hole = cv2.dilate(hm, np.ones((3, 3), np.uint8)).astype(bool)          # the hole and its soft rim
        ring = cv2.dilate(hm, np.ones((11, 11), np.uint8)).astype(bool) & ~hole
        if (al[Y0:Y1, X0:X1][ring] > 0.9).mean() < 0.97:
            continue                                                            # not enclosed: open air, kept
        tgt = a[Y0:Y1, X0:X1].astype(np.float32)
        best = None
        for dx, dy in [(0, -(h + pad + 2)), (0, h + pad + 2), (-(w + pad + 2), 0), (w + pad + 2, 0),
                       (-(w + pad + 2), -(h + pad + 2)), (w + pad + 2, -(h + pad + 2))]:
            sx0, sy0 = X0 + dx, Y0 + dy
            if sx0 < 0 or sy0 < 0 or sx0 + (X1 - X0) > W or sy0 + (Y1 - Y0) > H:
                continue
            src = a[sy0:sy0 + (Y1 - Y0), sx0:sx0 + (X1 - X0)].astype(np.float32)
            if (src[..., 3][hole] < 242).any():
                continue
            e = np.abs(src[..., :3][ring] - tgt[..., :3][ring]).mean()
            if best is None or e < best[0]:
                best = (e, src)
        if best is None:
            continue
        src = best[1]
        # tone: the source's ring mean moved to the target ring's (the brushwork stays, the light matches)
        src[..., :3] += (tgt[..., :3][ring].mean(0) - src[..., :3][ring].mean(0))
        wgt = np.clip(cv2.distanceTransform(hole.astype(np.uint8), cv2.DIST_L2, 3) / 2.0, 0, 1)
        wgt = np.where(hole & (tgt[..., 3] < 242), 1.0, wgt)[..., None]               # its see-through rim: all new paint
        out = tgt.copy()
        out[..., :3] = tgt[..., :3] * (1 - wgt) + src[..., :3] * wgt
        out[..., 3] = np.where(hole, 255, tgt[..., 3])                                 # the closed hole is solid
        a[Y0:Y1, X0:X1] = np.clip(out + 0.5, 0, 255).astype(np.uint8)
        done += 1; px += int(m.sum())
    return a, done, px
