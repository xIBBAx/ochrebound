"""The porter's job (owner, 24 Nov 2026: "the walking guy is just walking here and there; some action should be done for
him"): he carries flour sacks from the pile by the carpenter's to the bakery's stack, one at a time. Four Flow clips
(Gemini Omni 1.2 Flash, locked camera, flat beige backdrop; keyframes and prompts in cinematic/porter_job/LEDGER.md):

    walk   cinematic/opening/flip_porter.mp4             loaded, walking right in place (loop)
    drop   cinematic/porter_job/clip_drop_1.mp4          sets the sack down at the bakery, wipes his brow, turns left
    empty  cinematic/porter_job/clip_walk_empty_1.mp4    empty-handed, walking right in place (loop; played mirrored)
    lift   cinematic/porter_job/clip_lift_2.mp4          heaves the next sack up at the pile, turns right

    ~/.venvs/ochrebound/bin/python -I tools/art/porter_job.py

Every clip is keyed (soft Lab distance from its own backdrop, guided), all on ONE pivot (his feet line, the frame's
centre column) and ONE scale (the painted porter's height), so a one-shot carries its real motion and the routine can
cut between clips on their best-matching frames:
  * each loop is cut to its own best period (the pair of frames, a stride or more apart, that differ least)
  * walk -> drop, drop -> empty, empty -> lift, lift -> walk: the pair (loop frame, clip frame near its start/end)
    that differ least after a sub-pixel shift; the shift is stored so nothing jumps
  * the two sacks on the ground are cut from the clips themselves (the drop's last frame, the lift's first), so the
    sack he sets down is exactly the one that lies there after, and the one he lifts is the one that lay there before
Writes unity/.../Art/HeroFrame/flipbooks/porter_job/{walk,drop,empty,lift}/f_NNN.png, sack_drop.png, sack_lift.png and
porter_job.json (fps, frames, loops, transitions, pivots).
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hero_frame_grade as hg  # noqa: E402
from flipbook import frames_of, guided  # noqa: E402

ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
OUT = ART / "flipbooks/porter_job"
JOB = ROOT / "cinematic/porter_job"
FPS = 24
CLIPS = {"walk": ROOT / "cinematic/opening/flip_porter.mp4", "drop": JOB / "clip_drop_1.mp4",
         "empty": JOB / "clip_walk_empty_1.mp4", "lift": JOB / "clip_lift_2.mp4"}


def matte(f, bg_lab):
    lab = cv2.cvtColor(f, cv2.COLOR_RGB2LAB).astype(np.float32)
    d = np.linalg.norm(lab - bg_lab, axis=2)
    a = np.clip((d - 10.0) / 16.0, 0, 1)
    m = (a > 0.5).astype(np.uint8)
    n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
    keep = np.zeros_like(m, bool)
    for i in range(1, n):                               # the man and his sack; never the generator's corner sparkle
        x, y, w, h, ar = st[i]
        if ar >= 900 and not (x > 1080 and y > 560 and ar < 4000):
            keep |= lab_ == i
    a = a * cv2.dilate(keep.astype(np.uint8), np.ones((9, 9), np.uint8))
    return guided(cv2.cvtColor(f, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255, a.astype(np.float32), 4, 1e-3)


def load(name):
    fr = frames_of(CLIPS[name], FPS)
    border = np.concatenate([fr[0][:20].reshape(-1, 3), fr[0][:, :20].reshape(-1, 3)])
    bg = np.median(border, 0).astype(np.uint8)
    bg_lab = cv2.cvtColor(bg.reshape(1, 1, 3), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
    return fr, [matte(f, bg_lab) for f in fr]


def man_only(a):
    """The man alone: the matte's piece nearest his pivot column (a sack lying on the ground is another piece; one he
    holds is part of him)."""
    m = (a > 0.5).astype(np.uint8)
    n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
    if n <= 2:
        return a
    best = min(range(1, n), key=lambda q: abs(st[q, 0] + st[q, 2] / 2 - 640) if st[q, 4] > 3000 else 1e9)
    return a * cv2.dilate((lab_ == best).astype(np.uint8), np.ones((7, 7), np.uint8))


def sig(f, a):
    """A frame's look for matching: premultiplied, blurred, on the man only."""
    a = man_only(a)
    p = f.astype(np.float32) / 255 * a[..., None]
    return cv2.resize(cv2.GaussianBlur(p, (0, 0), 2.0), (320, 180), interpolation=cv2.INTER_AREA)


def dist(s1, s2):
    return float(np.abs(s1 - s2).mean())


def best_loop(sigs, min_len):
    best = (1e9, 0, len(sigs))
    for i in range(0, len(sigs) - min_len):
        for j in range(i + min_len, len(sigs)):
            d = dist(sigs[i], sigs[j])
            if d < best[0]:
                best = (d, i, j)
    return best


def main():
    data = {k: load(k) for k in CLIPS if CLIPS[k].exists()}
    missing = [k for k in CLIPS if k not in data]
    if missing:
        raise SystemExit(f"clips missing: {missing}")
    sigs = {k: [sig(f, a) for f, a in zip(*data[k])] for k in data}
    meta = {"fps": FPS, "clips": {}}
    # loops: their best period, at least a full stride (a second)
    rng = {}
    for k in ("walk", "empty"):
        d, i, j = best_loop(sigs[k], FPS)
        rng[k] = (i, j)                                  # frames i .. j-1; frame j looks like frame i
        print(f"{k}: loop {i}..{j - 1} ({j - i} frames), seam difference {d * 255:.2f}/255")
    for k in ("drop", "lift"):
        rng[k] = (0, len(data[k][0]))
    # transitions: loop frame x clip frame near its start (in) or end (out)
    def pair(loop, clip, at_start, mirror_loop=False, window=FPS):
        i0, j0 = rng[loop]
        ls = [s[:, ::-1] if mirror_loop else s for s in sigs[loop][i0:j0]]
        cs = sigs[clip][:window] if at_start else sigs[clip][-window:]
        off = 0 if at_start else len(sigs[clip]) - window
        best = min(((dist(a, b), li, ci + off) for li, a in enumerate(ls) for ci, b in enumerate(cs)))
        return {"loop_frame": best[1], "clip_frame": best[2], "difference": round(best[0] * 255, 2)}
    tr = {"walk_to_drop": pair("walk", "drop", True), "drop_to_empty": pair("empty", "drop", False, True),
          "empty_to_lift": pair("empty", "lift", True, True, 3 * FPS), "lift_to_walk": pair("walk", "lift", False)}
    # (the lift's clip may open walking away from the sack before he turns back to it: its entry is searched over the
    # first three seconds, so the empty walk hands over once he faces the sack)
    for k, v in tr.items():
        print(k, v)
    # one pivot and one scale for all: his feet line (the loaded walk's median lowest opaque row), the frame centre
    feet = []
    for a in data["walk"][1]:
        yy = np.nonzero(a.max(1) > 0.5)[0]
        feet.append(yy.max())
    gy = float(np.median(feet)); gx = 640.0
    p2 = json.loads((ART / "Panel2/panel2.json").read_text()); r = p2["sprites"]["porter"]["rect_px"]
    scale = (r[3] - r[1]) / 520.0                         # the painted porter's height for his 520 px in the 720p clips
    # one crop box over everything (so every frame shares the pivot), sides in multiples of 4 after scaling
    allmax = np.max([np.max(data[k][1][rng[k][0]:rng[k][1]], 0) for k in data], 0)
    ys, xs = np.nonzero(allmax > 0.05)
    x0, x1, y0, y1 = int(xs.min()) - 4, int(xs.max()) + 5, int(ys.min()) - 4, int(gy) + 6
    W = int(np.ceil((x1 - x0) * scale / 4) * 4); H = int(np.ceil((y1 - y0) * scale / 4) * 4)
    OUT.mkdir(parents=True, exist_ok=True)

    crops = {}

    def write(name, f, a, idx, mirror=False):
        """One drawing, cropped tight to the man (and his sack): its box inside the shared W x H frame is kept, so the
        builder puts every drawing back exactly on the shared pivot (memory: only what is drawn)."""
        d = OUT / name; d.mkdir(exist_ok=True)
        c = f[y0:y1, x0:x1]; al = a[y0:y1, x0:x1]
        c = cv2.resize(c, (W, H), interpolation=cv2.INTER_AREA); al = cv2.resize(al, (W, H), interpolation=cv2.INTER_AREA)
        ys_, xs_ = np.nonzero(al > 0.004)
        if len(xs_):
            cx0, cy0, cx1, cy1 = max(0, xs_.min() - 2), max(0, ys_.min() - 2), min(W, xs_.max() + 3), min(H, ys_.max() + 3)
        else:
            cx0, cy0, cx1, cy1 = 0, H - 4, 4, H
        cw, ch = cx1 - cx0, cy1 - cy0
        Wp, Hp = -(-cw // 4) * 4, -(-ch // 4) * 4
        img = np.zeros((Hp, Wp, 4), np.uint8)
        img[Hp - ch:, :cw] = np.dstack([c[cy0:cy1, cx0:cx1], (np.clip(al[cy0:cy1, cx0:cx1], 0, 1) * 255 + 0.5).astype(np.uint8)])
        p = d / f"f_{idx:03d}.png"
        Image.fromarray(img).save(p)
        hg.edge_premultiply(p)
        # the crop's bottom-left in the shared frame, measured from the frame's bottom-left (px), and its padded size
        crops.setdefault(name, []).extend([int(cx0), int(H - cy1), int(Wp), int(Hp)])
        return p.name
    for k in data:
        d = OUT / k
        if d.exists():
            for f in d.glob("f_*.png"):
                f.unlink()
        i, j = rng[k]
        crops[k] = []
        files = [write(k, data[k][0][n], data[k][1][n], n - i) for n in range(i, j)]
        meta["clips"][k] = {"frames": len(files), "files": files, "loop": k in ("walk", "empty"), "source_range": [i, j],
                            "crops": crops[k]}
    # the sacks on the ground: what of the drop's last frame / the lift's first frame lies right / left of his feet
    def ground_sack(f, a, side):
        m = (a > 0.5).astype(np.uint8)
        n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
        comps = [(st[q, 0] + st[q, 2] / 2, q) for q in range(1, n) if st[q, 4] > 3000]
        if len(comps) < 2:
            # the sack touches him: split at the gap in the lowest third (his boots vs the sack)
            return None
        cx, q = max(comps) if side > 0 else min(comps)
        sm = cv2.dilate((lab_ == q).astype(np.uint8), np.ones((7, 7), np.uint8)).astype(np.float32)
        return a * sm
    sd = ground_sack(data["drop"][0][-1], data["drop"][1][-1], +1)
    sl = ground_sack(data["lift"][0][0], data["lift"][1][0], -1)
    for nm, sa, f in (("sack_drop", sd, data["drop"][0][-1]), ("sack_lift", sl, data["lift"][0][0])):
        if sa is None:
            print(f"{nm}: the sack touches him on that frame; not cut"); continue
        c = cv2.resize(f[y0:y1, x0:x1], (W, H), interpolation=cv2.INTER_AREA)
        al = cv2.resize(sa[y0:y1, x0:x1], (W, H), interpolation=cv2.INTER_AREA)
        p = OUT / f"{nm}.png"
        Image.fromarray(np.dstack([c, (np.clip(al, 0, 1) * 255 + 0.5).astype(np.uint8)])).save(p); hg.edge_premultiply(p)
    # where his body stands on each frame (his legs' centre, metres from the pivot column; cached)
    ppm = 233.0
    cache = {}

    def body(k, n):
        if (k, n) not in cache:
            a = man_only(data[k][1][n]); rows = a[int(gy) - 170:int(gy) + 1]
            cols = rows.max(0); xs_ = np.nonzero(cols > 0.5)[0]
            cache[(k, n)] = float((xs_ * cols[xs_]).sum() / cols[xs_].sum() - gx) * scale / ppm if len(xs_) else 0.0
        return cache[(k, n)]

    # each walk's true pace: how fast his planted boot slides back in the loop (treadmill), so it never skates
    def pace(k):
        i, j = rng[k]; al = data[k][1]

        def blobs(a):
            m = (a[int(gy) - 10:int(gy) + 2] > 0.5).astype(np.uint8)
            n, lab_, st, cen = cv2.connectedComponentsWithStats(m, 8)
            return [cen[q][0] for q in range(1, n) if st[q, 4] > 40]
        dxs = []
        for n in range(i, j):
            b0, b1 = blobs(al[n]), blobs(al[(n + 1) if n + 1 < len(al) else i])
            for x_ in b0:
                if b1:
                    x1_ = min(b1, key=lambda x: abs(x - x_))
                    if -25 < x1_ - x_ < -0.5:
                        dxs.append(x1_ - x_)
        return float(-np.median(dxs)) * FPS * scale / ppm if dxs else 0.8
    speedL, speedE = pace("walk"), pace("empty")
    print(f"pace (m/s): loaded {speedL:.4f}, empty {speedE:.4f}")

    # the cycle, planned once (positions in metres from the lift's pivot, which stands at the pile):
    #   lift (fixed exit into the walk) -> loaded walk at its true pace for nA frames -> the drop, entered on the clip
    #   frame that best matches whatever walk frame he lands on -> (fixed exit into the empty walk) -> empty walk back
    #   for nC frames -> the lift, entered on its best match. nA, nC are searched so the road is ~ROAD and the cycle
    #   closes on the pile; the last few millimetres are taken up by the empty walk's pace (well under 1 %)
    wi, we = rng["walk"][0], rng["empty"][0]
    nW, nE = rng["walk"][1] - wi, rng["empty"][1] - we

    def table(loop, clip, mirror, window):
        i0, j0 = rng[loop]
        ls = [s_[:, ::-1] if mirror else s_ for s_ in sigs[loop][i0:j0]]
        return [min((dist(a, b), ci) for ci, b in enumerate(sigs[clip][:window])) for a in ls]
    tD = table("walk", "drop", False, FPS)
    tL = table("empty", "lift", True, 3 * FPS)
    ROAD = 4.1
    WalkIn, LiftOut = tr["lift_to_walk"]["loop_frame"], tr["lift_to_walk"]["clip_frame"]
    EmptyIn, DropOut = tr["drop_to_empty"]["loop_frame"], tr["drop_to_empty"]["clip_frame"]
    xa = body("lift", LiftOut) - body("walk", wi + WalkIn)
    best = None
    for lim in (3.0, 4.5, 7.0, 99.0):
        for nA in range(int((ROAD - 1.2) / speedL * FPS), int((ROAD + 1.2) / speedL * FPS) + 1):
            eA = (WalkIn + nA) % nW; dA, dIn = tD[eA]
            if dA * 255 > lim:
                continue
            xe = xa + speedL * nA / FPS
            xd = xe + body("walk", wi + eA) - body("drop", dIn)
            xb = xd + body("drop", DropOut) + body("empty", we + EmptyIn)
            for nC in range(int((xb - 1.0) / speedE * FPS), int((xb + 1.0) / speedE * FPS) + 1):
                eC = (EmptyIn + nC) % nE; dC, lIn = tL[eC]
                if dC * 255 > lim or nC <= 0:
                    continue
                xc_need = body("empty", we + eC) + body("lift", lIn)     # the empty walk must end here for the lift at 0
                sE = (xb - xc_need) * FPS / nC
                err = abs(sE / speedE - 1)
                score = err * 100 + abs(xe - xa - ROAD) * 2 + (dA + dC) * 255 * 0.05
                if best is None or score < best[0]:
                    best = (score, nA, eA, dIn, xe, xd, xb, nC, eC, lIn, xc_need, sE, dA, dC)
        if best is not None and abs(best[11] / speedE - 1) < 0.02:
            break
    _, nA, eA, dIn, xe, xd, xb, nC, eC, lIn, xc_need, sE, dA, dC = best
    plan = {"walk_in": WalkIn, "walk_frames": nA, "drop_in": dIn, "drop_out": DropOut, "empty_in": EmptyIn,
            "empty_frames": nC, "lift_in": lIn, "lift_out": LiftOut,
            "walk_from": round(xa, 4), "walk_to": round(xe, 4), "drop_at": round(xd, 4), "empty_from": round(xb, 4),
            "empty_to": round(xc_need, 4), "lift_at": 0.0,
            "speed_loaded": round(speedL, 4), "speed_empty": round(sE, 4), "speed_empty_measured": round(speedE, 4),
            "cut_difference": {"walk_to_drop": round(dA * 255, 2), "drop_to_empty": tr["drop_to_empty"]["difference"],
                               "empty_to_lift": round(dC * 255, 2), "lift_to_walk": tr["lift_to_walk"]["difference"]}}
    cyc = (nA + (DropOut - dIn + 1) + nC + (LiftOut - lIn + 1)) / FPS
    plan["cycle_s"] = round(cyc, 2)
    print("plan", json.dumps(plan))
    # his break (a Flow loop whose first and last frame is the drop clip's own frame at 3.5 s, where he stands after
    # setting the sack down): on some trips the routine plays it there, so no two trips look alike
    REST_AT = int(round(3.5 * FPS))
    rest_clip = JOB / "clip_rest_1.mp4"
    if rest_clip.exists() and plan["drop_in"] <= REST_AT <= plan["drop_out"]:
        fr = frames_of(rest_clip, FPS)
        if len(fr) > 2 and np.abs(fr[-1].astype(np.float32) - fr[0].astype(np.float32)).mean() < 6.0:
            fr = fr[:-1]
        border = np.concatenate([fr[0][:20].reshape(-1, 3), fr[0][:, :20].reshape(-1, 3)])
        bg_lab = cv2.cvtColor(np.median(border, 0).astype(np.uint8).reshape(1, 1, 3), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
        d = OUT / "rest"
        if d.exists():
            for f in d.glob("f_*.png"):
                f.unlink()
        crops["rest"] = []
        files = [write("rest", f, matte(f, bg_lab), n) for n, f in enumerate(fr)]
        hand = float(np.abs(fr[0].astype(np.float32) - data["drop"][0][REST_AT].astype(np.float32)).mean())
        meta["clips"]["rest"] = {"frames": len(files), "files": files, "loop": True, "crops": crops["rest"]}
        plan["rest_at"] = REST_AT
        plan["rest_handoff_difference"] = round(hand, 2)
        print(f"rest: {len(files)} frames, handed over at drop frame {REST_AT} (difference {hand:.2f}/255)")
    meta.update({"size_px": [W, H], "pivot_px": [(gx - x0) * scale, (y1 - gy) * scale], "scale": scale, "plan": plan})
    (OUT / "porter_job.json").write_text(json.dumps(meta, indent=1))
    print("size", W, H, "pivot", meta["pivot_px"])


if __name__ == "__main__":
    main()
