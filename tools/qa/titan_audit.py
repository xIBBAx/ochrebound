"""Depth audit for a Titan Flow take (25 Nov 2026): every 2nd frame vs the first (the key); changed pixels in his column
(his key matte's reach) must stay inside his own envelope (the key matte grown 40 px) and above his ridge line. A hand,
a cloud or a rock coming in front of the aqueduct, the roofs or the tree scores thousands of px; a clean take scores ~0.
    ~/.venvs/ochrebound/bin/python -I tools/qa/titan_audit.py CLIP.mp4 [...]
"""
import sys, json
import numpy as np, cv2
from PIL import Image
K = np.load('/mnt/d/ochrebound/ArtDirection/titan/T_key_matte.npy').astype(np.uint8)   # painting coords
H, W = K.shape
for clip in sys.argv[1:]:
    cap = cv2.VideoCapture(clip); fr = []
    while True:
        ok, f = cap.read()
        if not ok: break
        fr.append(cv2.resize(cv2.cvtColor(f, cv2.COLOR_BGR2RGB), (W, H), interpolation=cv2.INTER_AREA))
    lab = [cv2.cvtColor(f, cv2.COLOR_RGB2LAB).astype(np.float32) for f in fr]
    env = cv2.dilate(K, np.ones((81, 81), np.uint8)) > 0
    kyb = np.nonzero(K.any(1))[0].max()
    env[kyb + 15:] = False
    zone = cv2.dilate(K, np.ones((241, 241), np.uint8)) > 0      # the pipeline's own reach round him
    xs = np.nonzero(zone.any(0))[0]
    zone[:, :] = False; zone[:kyb + 160, xs.min():xs.max() + 1] = True   # his whole column, down past the aqueduct's deck
    worst = (0, 0); outs = []
    for i in range(0, len(fr), 2):
        d = np.linalg.norm(cv2.GaussianBlur(lab[i], (0, 0), 2) - cv2.GaussianBlur(lab[0], (0, 0), 2), axis=2)
        ch = cv2.morphologyEx((d > 14).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)) > 0
        o = (ch & ~env & zone).sum(); outs.append(o)
        if o > worst[0]: worst = (o, i)
    seam = np.abs(lab[-1] - lab[0]).mean()
    print(f"{clip.split('/')[-1]:22s} frames {len(fr)}  out-of-envelope px: max {worst[0]} (frame {worst[1]}), mean {np.mean(outs):.0f}; "
          f"frames with >300 px out: {sum(o > 300 for o in outs)}/{len(outs)}; last-vs-first Lab {seam:.2f}")
