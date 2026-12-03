"""Shadow Ishia's cutout parts for the loader's acrobat (3 Dec 2026, owner: "the character in the spinner is the actual
Ishia generated shadow image; that should be used, not a stickman").

Input: the rig reference (ArtDirection/acrobat/rig_reference.png, ChatGPT drawing the approved ready-crouch Ishia in an
open side-on pose so every limb is clear of her body) and its joints (ArtDirection/acrobat/rig_joints.json, marked by
hand on the full-resolution image). Every ink pixel goes to the nearest bone; each part is closed with a disc at its
joints (the same ink on both sides of a joint, so bends never open a gap), traced and smoothed, and written in its
bone's own frame: origin at the joint it hangs from, +x toward the next joint, CSS y down. Limbs are scaled so their joints
meet the motion capture's; the head, torso, fists and boots keep her drawn proportions. The ponytail, scarf tail and
sash tails become width profiles: tools/art/acrobat.py hangs them as simulated chains.

    ~/.venvs/ochrebound/bin/python -I tools/art/acrobat_parts.py [--debug OUT.png]
"""
import argparse
import json
import math
from pathlib import Path

import cv2
import numpy as np

HERE = Path(__file__).resolve().parents[2]
DIR = HERE / "ArtDirection/acrobat"

# part -> (proximal joint, distal joint)
PARTS = {
    "pelvis": ("hips", "waist"), "chest": ("waist", "neck"), "head": ("neck", "crown"),
    "arm": ("shoulder", "elbow"), "fore": ("elbow", "wrist"), "hand": ("wrist", "knuckle"),
    "thigh": ("hip", "knee"), "shin": ("knee", "ankle"), "foot": ("ankle", "toe"),
}
LIMB = {"arm", "fore", "hand"}               # cut from the near arm's own piece (a white gap parts it from her torso)
CHAINS = {"pony": "head", "scarf": "chest", "sashA": "pelvis", "sashB": "pelvis"}   # chain -> the part it hangs from


def masks(img):
    b, g, r = [img[..., i].astype(int) for i in range(3)]
    red = (r > 110) & (r - g > 55) & (r - b > 55)
    lum = 0.3 * r + 0.59 * g + 0.11 * b
    ink = (lum < 120) & ~red
    return ink.astype(np.uint8), red.astype(np.uint8)


def seg_dist(P, a, b):
    a, b = np.asarray(a, float), np.asarray(b, float)
    ab = b - a
    t = np.clip(((P - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(P - (a + t[:, None] * ab), axis=1), t


def label(mask, segs):
    """Each ink pixel -> the nearest segment (a polyline counts as its nearest piece)."""
    ys, xs = np.nonzero(mask)
    P = np.stack([xs, ys], 1).astype(float)
    best = np.full(len(P), np.inf); lab = np.full(len(P), -1)
    for k, pts in enumerate(segs):
        for a, b in zip(pts[:-1], pts[1:]):
            d, _ = seg_dist(P, a, b)
            m = d < best
            best[m] = d[m]; lab[m] = k
    out = np.full(mask.shape, -1, int)
    out[ys, xs] = lab
    return out


def contour(m, up=4):
    """The outline of a binary mask, traced at 4x and simplified to a quarter pixel of the source."""
    big = cv2.resize(m.astype(np.uint8) * 255, None, fx=up, fy=up, interpolation=cv2.INTER_LINEAR)
    big = cv2.GaussianBlur(big, (0, 0), up * 0.6)
    _, th = cv2.threshold(big, 127, 255, cv2.THRESH_BINARY)
    cs, _ = cv2.findContours(th, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    c = max(cs, key=cv2.contourArea)
    c = cv2.approxPolyDP(c, up * 0.35, True)[:, 0, :].astype(float) / up
    return c


def half_width(dt, p):
    x, y = int(round(p[0])), int(round(p[1]))
    return float(dt[max(0, min(dt.shape[0] - 1, y)), max(0, min(dt.shape[1] - 1, x))])


def frame(A, B):
    ang = math.atan2(B[1] - A[1], B[0] - A[0])
    ca, sa = math.cos(-ang), math.sin(-ang)
    return lambda x, y: [(x - A[0]) * ca - (y - A[1]) * sa, (x - A[0]) * sa + (y - A[1]) * ca]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--debug")
    a = ap.parse_args()
    img = cv2.imread(str(DIR / "rig_reference.png"))
    J = json.loads((DIR / "rig_joints.json").read_text())
    ink, red = masks(img)
    n_cc, cc = cv2.connectedComponents(ink, connectivity=8)
    arm_id = cc[J["elbow"][1], J["elbow"][0]]
    body_id = cc[J["waist"][1], J["waist"][0]]
    assert arm_id and body_id and arm_id != body_id, "the near arm must be its own piece"
    arm = (cc == arm_id).astype(np.uint8)
    body = (cc == body_id).astype(np.uint8)
    # body pixels -> nearest of: torso and head bones, the near leg, the far leg (its axis only claims its pixels), chains
    segs = [[J["hips"], J["waist"]], [J["waist"], J["neck"]], [J["neck"], J["crown"]],
            [J["hip"], J["knee"]], [J["knee"], J["ankle"]], [J["ankle"], J["toe"]], J["farLegTop"], J["pony"], J["sashA"], J["sashB"]]
    names = ["pelvis", "chest", "head", "thigh", "shin", "foot", "farleg", "pony", "sashA", "sashB"]
    lab = label(body, segs)
    # the arm's piece: cut square at the elbow and the wrist
    ys, xs = np.nonzero(arm)
    P = np.stack([xs, ys], 1).astype(float)
    S, K = np.array(J["shoulder"], float), np.array(J["knuckle"], float)
    u = (K - S) / np.linalg.norm(K - S)
    t = (P - S) @ u
    te, tw = (np.array(J["elbow"]) - S) @ u, (np.array(J["wrist"]) - S) @ u
    armlab = np.full(arm.shape, -1, int)
    armlab[ys, xs] = np.where(t < te, 0, np.where(t < tw, 1, 2))
    piece = {}
    for k, n in enumerate(names):
        piece[n] = (lab == k).astype(np.uint8)
    # her head and ponytail are a piece of their own (a white gap parts them from the scarf): split it head / ponytail
    head_id = cc[(J["neck"][1] + J["crown"][1]) // 2, (J["neck"][0] + J["crown"][0]) // 2]
    if head_id and head_id != body_id:
        hp = (cc == head_id).astype(np.uint8)
        hl = label(hp, [[J["neck"], J["crown"]], J["pony"]])
        piece["head"] = piece["head"] | (hl == 0).astype(np.uint8)
        piece["pony"] = piece["pony"] | (hl == 1).astype(np.uint8)
        body = body | hp
    for k, n in enumerate(["arm", "fore", "hand"]):
        piece[n] = (armlab == k).astype(np.uint8)
    dt_body = cv2.distanceTransform(body, cv2.DIST_L2, 5)
    dt_arm = cv2.distanceTransform(arm, cv2.DIST_L2, 5)
    out = {"parts": {}, "chains": {}, "anchors": {}, "joints_px": {k: v for k, v in J.items() if not k.startswith("_")}}
    dbg = img.copy() if a.debug else None
    rng = np.random.default_rng(3)
    for n, (p, q) in PARTS.items():
        m = piece[n].copy()
        A, B = np.array(J[p], float), np.array(J[q], float)
        dt = dt_arm if n in LIMB else dt_body
        # joint discs: as wide as the limb is at the joint, so the part can turn under its neighbour without a gap
        for Pj in ((A, B) if n not in ("head", "hand", "foot") else (A,)):
            r = max(3.0, half_width(dt, Pj) * 0.97)
            cv2.circle(m, (int(round(Pj[0])), int(round(Pj[1]))), int(round(r)), 1, -1)
        c = contour(m)
        to = frame(A, B)
        out["parts"][n] = {"len_px": float(np.linalg.norm(B - A)), "outline": [[round(v, 2) for v in to(x, y)] for x, y in c]}
        if dbg is not None:
            col = tuple(int(v) for v in rng.integers(60, 230, 3))
            cv2.polylines(dbg, [c.astype(np.int32)], True, col, 2)
            cv2.line(dbg, tuple(A.astype(int)), tuple(B.astype(int)), (0, 200, 255), 2)
    # the scarf's wrap at her neck (the red near the neck), in the chest's frame
    ys, xs = np.nonzero(red)
    wrap = np.zeros_like(red)
    sel = xs > J["scarf"][0][0] - 6
    wrap[ys[sel], xs[sel]] = 1
    c = contour(wrap)
    to = frame(np.array(J["waist"], float), np.array(J["neck"], float))
    out["parts"]["wrap"] = {"outline": [[round(v, 2) for v in to(x, y)] for x, y in c], "on": "chest"}
    if dbg is not None:
        cv2.polylines(dbg, [c.astype(np.int32)], True, (0, 255, 0), 2)
    # chains: full width at stations along the centreline (from the chain's own pixels), and where each hangs from
    chain_mask = {"scarf": (red & (np.arange(red.shape[1])[None, :] < J["scarf"][0][0] - 6)).astype(np.uint8),
                  "pony": piece["pony"], "sashA": piece["sashA"], "sashB": piece["sashB"]}
    for n, host in CHAINS.items():
        pts = np.array(J[n], float)
        cm = chain_mask[n]
        ys, xs = np.nonzero(cm)
        P = np.stack([xs, ys], 1).astype(float)
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])
        st = np.linspace(0, L[-1], 24)
        widths = []
        for s_ in st:
            i = min(len(pts) - 2, int(np.searchsorted(L, s_, side="right") - 1))
            f = (s_ - L[i]) / max(1e-6, L[i + 1] - L[i])
            c0 = pts[i] + (pts[i + 1] - pts[i]) * f
            tdir = (pts[i + 1] - pts[i]) / max(1e-6, np.linalg.norm(pts[i + 1] - pts[i]))
            nrm = np.array([-tdir[1], tdir[0]])
            along = (P - c0) @ tdir
            across = (P - c0) @ nrm
            sel = np.abs(along) < 4
            widths.append(float(across[sel].max() - across[sel].min()) if sel.sum() > 3 else 0.0)
        hp, hq = PARTS[host]
        to = frame(np.array(J[hp], float), np.array(J[hq], float))
        out["chains"][n] = {"len_px": float(L[-1]), "widths_px": [round(w, 2) for w in widths], "on": host,
                            "at_px": [round(v, 2) for v in to(*pts[0])], "dir0": math.degrees(math.atan2(*(pts[1] - pts[0])[::-1]))}
        if dbg is not None:
            cv2.polylines(dbg, [pts.astype(np.int32)], False, (255, 0, 255), 2)
    (DIR / "parts.json").write_text(json.dumps(out, indent=1))
    for n, v in out["parts"].items():
        print(f"{n:7s} {v.get('len_px', 0):6.1f} px  {len(v['outline'])} points")
    for n, v in out["chains"].items():
        print(f"{n:7s} {v['len_px']:6.1f} px  at {v['at_px']} on {v['on']}  widths {v['widths_px'][:5]} .. max {max(v['widths_px']):.0f}")
    if dbg is not None:
        cv2.imwrite(a.debug, dbg)


if __name__ == "__main__":
    main()
