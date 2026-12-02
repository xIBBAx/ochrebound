"""The land behind the far aqueduct: one panorama from the east valley (strip_east) + ChatGPT's leftward outpaints.
P coords: x = valley_src x + 1872 (two 936-px rounds), y = canvas row. Seams: min-error vertical paths in each overlap,
feathered; each new piece tone-matched to its right neighbour on the overlap (per-channel quantile map)."""
import numpy as np, cv2, json, sys
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
Y0, Y1 = 250, 1270              # canvas rows kept
OFF = 1872
src = np.asarray(Image.open('chatgpt/valley_src.png').convert('RGB')).astype(np.float32)   # rows 210.., cols 0..1367

def sift_M(img, ref):
    s = cv2.SIFT_create(8000)
    ka, da = s.detectAndCompute(cv2.cvtColor(ref.astype(np.uint8), cv2.COLOR_RGB2GRAY), None)
    kb, db = s.detectAndCompute(cv2.cvtColor(img.astype(np.uint8), cv2.COLOR_RGB2GRAY), None)
    mm = [m for m, n in cv2.BFMatcher().knnMatch(db, da, k=2) if m.distance < 0.75 * n.distance]
    pb = np.float32([kb[m.queryIdx].pt for m in mm]); pa = np.float32([ka[m.trainIdx].pt for m in mm])
    M, inl = cv2.estimateAffinePartial2D(pb, pa, method=cv2.RANSAC, ransacReprojThreshold=3.0)
    return M, int(inl.sum()), len(mm)

W = OFF + src.shape[1]; H = Y1 - Y0
P = np.zeros((H, W, 3), np.float32); A = np.zeros((H, W), np.float32)
P[:, OFF:] = src[Y0 - 210:Y1 - 210]; A[:, OFF:] = 1

def lay(piece, M_to_P, x_lo, x_hi, name):
    """warp piece into P, tone-match on the overlap with what is there, min-error seam inside [x_lo, x_hi)."""
    global P, A
    Wp = cv2.warpAffine(piece, M_to_P, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_CONSTANT, borderValue=-1)
    valid = (Wp.min(2) >= 0)
    valid = cv2.erode(valid.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    ov = valid & (A > 0.5)
    ov[:, :x_lo] = False; ov[:, x_hi:] = False
    qs = np.linspace(0, 100, 101)
    for c in range(3):
        xq = np.percentile(Wp[..., c][ov], qs); yq = np.percentile(P[..., c][ov], qs)
        xq = np.maximum.accumulate(xq + np.arange(101) * 1e-4)
        Wp[..., c] = np.where(valid, np.interp(Wp[..., c], xq, yq), Wp[..., c])
    print(name, 'tone residual on overlap %.2f' % np.abs(Wp[ov] - P[ov]).mean())
    # min-error vertical seam over columns [x_lo, x_hi)
    d = np.abs(cv2.GaussianBlur(Wp, (0, 0), 1.5) - cv2.GaussianBlur(P, (0, 0), 1.5)).sum(2)[:, x_lo:x_hi]
    d[~ov[:, x_lo:x_hi]] = 1e4
    acc = d.copy(); back = np.zeros(d.shape, np.int8)
    for r in range(1, H):
        prev = np.stack([np.r_[1e9, acc[r - 1, :-1]], acc[r - 1], np.r_[acc[r - 1, 1:], 1e9]])
        k = prev.argmin(0); back[r] = k - 1; acc[r] += prev.min(0)
    path = np.zeros(H, int); j = int(acc[-1].argmin())
    for r in range(H - 1, -1, -1):
        path[r] = j; j = j + int(back[r, j])
    seam = path + x_lo
    xs = np.arange(W)[None, :]
    wnew = np.clip((seam[:, None] + 10 - xs) / 20.0, 0, 1)      # 1 left of the seam (new piece), 0 right of it
    wnew = np.where(valid, wnew, 0); wnew = np.where(A > 0.5, wnew, valid.astype(np.float32))
    P = P * (1 - wnew[..., None]) + Wp * wnew[..., None]
    A = np.maximum(A, valid.astype(np.float32))
    print(name, 'seam x range', seam.min(), seam.max(), 'mean err on seam %.1f' % d[np.arange(H), path].mean())

# round 1: out_v1 px -> anchor (valley_src x, in_v1 row) ; in_v1 row 0 = canvas 250 = P row 0
o1 = np.asarray(Image.open('chatgpt/out_v1.png').convert('RGB')).astype(np.float32)
inp1 = np.asarray(Image.open('chatgpt/in_v1.png').convert('RGB')).astype(np.float32)
M1, n1, m1 = sift_M(o1, inp1[:, 936:]); print('v1 SIFT', n1, '/', m1, M1.round(4))
M1p = M1.copy(); M1p[0, 2] += OFF          # -> P x ; rows: in_v1 row = P row
lay(o1, M1p, OFF + 40, OFF + 560, 'v1')
import os
if os.path.exists('chatgpt/out_v2.png'):
    o2 = np.asarray(Image.open('chatgpt/out_v2.png').convert('RGB')).astype(np.float32)
    inp2 = np.asarray(Image.open('chatgpt/in_v2.png').convert('RGB')).astype(np.float32)
    # in_v2's right 600 px = out_v1[:, :600]; register out_v2 -> that anchor (out_v1 px), then out_v1 px -> P
    M2, n2, m2 = sift_M(o2, inp2[:, 936:]); print('v2 SIFT', n2, '/', m2, M2.round(4))
    A2 = np.vstack([M2, [0, 0, 1]]); A1 = np.vstack([M1p, [0, 0, 1]])
    M2p = (A1 @ A2)[:2]
    x_l = int(M1p[0, 2]) + 40
    lay(o2, M2p, x_l, x_l + 520, 'v2')
cols = np.nonzero(A.min(0) > 0.5)[0]
print('P solid columns', cols.min(), cols.max(), 'width', W)
Image.fromarray(np.clip(P, 0, 255).astype(np.uint8)).save('view_P.png')
np.save('view_A.npy', A)
Image.fromarray(np.clip(P, 0, 255).astype(np.uint8)).resize((W // 3, H // 3)).save('/tmp/view_P_s.jpg')
