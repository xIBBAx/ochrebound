"""The pigeons of the old quarter, moving like pigeons (owner, 24 Nov 2026: "the pigeons too should fly; none of them
should have stupid motions; actual real motions only").

Every pigeon motion on screen is a real one, from Google Flow clips of the pigeon's own corner of the painting
(cinematic/actors/<group>_frame.png, Omni 1.2 Flash, locked camera):

    idle      an 8 s loop (first = last frame): head bobs, jerky head turns, pecks, preening, a step
    takeoff   from the painting's frame: the bird crouches, springs off and climbs away out of the frame

Per group the clips are stabilised onto the painting and colour-locked to the graded street plane (as flipbook.py does
for the workers), then:

  - idle frames hold the pixels round the birds (their silhouettes dilated, plus whatever the clip moves near them),
    so the cut-out pigeon sprite and the inpainted ghost under it are covered every frame;
  - takeoff frames hold the perch (the empty ledge once the bird has gone: the plane's ghost never shows) and every
    bird in the air. Each airborne bird is tracked frame to frame; a few frames before it would reach the clip's edge
    it is handed over to a flight sprite: its own last wingbeats from the clip (a window that loops on the same
    wing phase), carried on at the speed the clip measured until it leaves the screen (Runtime PigeonFlock). From the
    hand-over on, the takeoff frames no longer hold that bird.

Output (Unity): Art/HeroFrame/flipbooks/pigeons_<group>/ {idle,takeoff}/f_###.png, flight_<n>/w_###.png and
pigeons_<group>.json (24 fps, plate box, per-frame offsets, tracks: hand-over frame, start, velocity, wing frames).

    ~/.venvs/ochrebound/bin/python -I tools/art/pigeons.py GROUP idle.mp4 takeoff.mp4
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import flipbook as fb  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
P3J = "Panel3/panel3.json"
GROUPS = {
    "ab": ("cinematic/actors/pigeons_ab_frame.json", [("pigeon_a", "ArtDirection/panel3/S_pigeon_a.png"),
                                                      ("pigeon_b", "ArtDirection/panel3/S_pigeon_b.png")]),
    "c": ("cinematic/actors/pigeon_c_frame.json", [("pigeon_c", "ArtDirection/panel3/S_pigeon_c.png")]),
    "d": ("cinematic/actors/pigeon_d_frame.json", [("pigeon_d", "ArtDirection/panel3/S_pigeon_d.png")]),
}
FPS = 24
SCALE = 0.85              # as the workers' books


def lab(img):
    return cv2.cvtColor(np.ascontiguousarray(img), cv2.COLOR_RGB2LAB).astype(np.float32)


def silhouette(box, sprites):
    bw, bh = box[2] - box[0], box[3] - box[1]
    sil = np.zeros((bh, bw), np.uint8)
    for skey, spng in sprites:
        r = json.loads((ART / P3J).read_text())["sprites"][skey]["rect_px"]
        sx0, sy0 = r[0] - 200 - box[0], r[1] - 200 - box[1]
        p = ROOT / spng
        if not p.exists():
            p = ART / "Panel3" / Path(spng).name
        sp = np.asarray(Image.open(p).convert("RGBA"))[..., 3] > 40
        y0, x0 = max(0, sy0), max(0, sx0); y1, x1 = min(bh, sy0 + sp.shape[0]), min(bw, sx0 + sp.shape[1])
        if y1 > y0 and x1 > x0:
            sil[y0:y1, x0:x1] = np.maximum(sil[y0:y1, x0:x1], sp[y0 - sy0:y1 - sy0, x0 - sx0:x1 - sx0])
    return sil


def prepare(clip, box, static, ref, use, first=None):
    bw, bh = box[2] - box[0], box[3] - box[1]
    fr = [cv2.resize(f, (bw, bh), interpolation=cv2.INTER_AREA) for f in fb.frames_of(clip, FPS)]
    fr = fb.stabilise(fr, static) if first is None else fb.stabilise_to(fr, first, static)
    return fb.colour_lock(fr, ref, use)


def sky_tight(m, f, LB, solid):
    """Where the street plane is open (its own sky is not there: the game's far planes are behind, sliding with
    parallax), keep only the bird's own pixels (a pixel or two round them); over the plane's stone keep m as it is.
    Otherwise the clip's sky would ring each pigeon with a halo, or leave pale scraps where they had sat."""
    dd = cv2.GaussianBlur(np.linalg.norm(lab(f) - LB, axis=2), (0, 0), 0.8)
    bird = cv2.dilate((dd > 10).astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
    core = cv2.erode(solid.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)   # off the stone's very edge
    return (m & core) | (m & ~core & bird)


def bird_only(f, LB, keep=None):
    """The birds and nothing else (26 Nov 2026, AGY's sweep: a pale matte ringed each perched pigeon). The game draws a
    book at half size about the birds' feet (HeroFramePigeons, PigeonScale 0.5), so a matte of the clip's wall or perch
    can never line up with the stone behind it: only the bird is kept. Bird = what differs from the empty perch (LB, the
    take-off clip's median), except the pale glow Flow leaves round a bird (lighter than the stone and only mildly off
    it); whatever a bird's ink outline encloses is bird too (a pale pigeon's body); specks and perch chunks are dropped."""
    d = lab(f) - LB
    dd = cv2.GaussianBlur(np.linalg.norm(d, axis=2), (0, 0), 0.8)
    lighter = cv2.GaussianBlur(d[..., 0], (0, 0), 0.8) > 0
    hsv = cv2.cvtColor(f, cv2.COLOR_RGB2HSV)
    tile = (hsv[..., 0] >= 9) & (hsv[..., 0] <= 30) & (hsv[..., 1] > 90) & (hsv[..., 2] > 110)   # roof tile, not a red foot
    strong = (((dd > 14) & ~lighter) | (dd > 32)) & ~tile
    pale = lighter & (dd > 14) & (dd <= 32) & ~tile
    if keep is not None:
        strong &= keep.astype(bool); pale &= keep.astype(bool)
    # pale paint is the bird's only where its darker body closes round it (a pale wing, a light breast); the pale band
    # outside the ink outline is the glow
    enc = cv2.morphologyEx(strong.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    hh_, ww_ = enc.shape
    n0, lb0, st0, _ = cv2.connectedComponentsWithStats((1 - enc).astype(np.uint8), 4)
    for i in range(1, n0):
        x, y, ww, hh, ar = st0[i]
        if x > 0 and y > 0 and x + ww < ww_ and y + hh < hh_ and ar < 4000:
            enc[lb0 == i] = 1
    core = (strong | (pale & enc.astype(bool))).astype(np.uint8)
    core = cv2.morphologyEx(core, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    h, w = core.shape
    n, lb, st, _ = cv2.connectedComponentsWithStats((1 - core).astype(np.uint8), 4)
    for i in range(1, n):
        x, y, ww, hh, ar = st[i]
        if x > 0 and y > 0 and x + ww < w and y + hh < h and ar < 4000:
            core[lb == i] = 1
    # specks, and loose bits of the clip's perch (a chunk that moved under a pecking bird): a bird is at least a fifth
    # the size of the largest one in the frame
    n, lb, st, _ = cv2.connectedComponentsWithStats(core, 8)
    big = max([st[i][4] for i in range(1, n)], default=0)
    for i in range(1, n):
        if st[i][4] < max(60, 0.2 * big):
            core[lb == i] = 0
    return core.astype(bool)


def soft(m, r=1.4):
    return np.clip(cv2.GaussianBlur(m.astype(np.float32), (0, 0), r) * 1.35, 0, 1)


def track_birds(frames, B, perch, bw, bh, home=None, min_area=160):
    """Airborne pigeons per frame (components of clear change away from the perch), linked frame to frame. Blobs
    smaller than a near pigeon (Flow also animates the painting's tiny far birds and a fleck or two) are not pigeons;
    a track counts only if it starts in `home` (round the perch: the birds that took off)."""
    LB = lab(B.astype(np.uint8))
    dets = []  # noqa
    for f in frames:
        dd = cv2.GaussianBlur(np.linalg.norm(lab(f) - LB, axis=2), (0, 0), 1.0)
        m = cv2.morphologyEx((dd > 18).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
        m[perch > 0] = 0
        n, lb, st, cen = cv2.connectedComponentsWithStats(m, 8)
        dets.append([(st[i, :4].tolist(), cen[i].tolist(), lb == i) for i in range(1, n) if st[i, 4] >= min_area])
    tracks = []
    for i, dl in enumerate(dets):
        for (bb, c, mk) in dl:
            best, bd = None, 1e9
            area = float(mk.sum())
            for t in tracks:
                if t["last"] == i - 1:
                    pc = t["c"][-1]; d = np.hypot(c[0] - pc[0], c[1] - pc[1])
                    ta = float(np.median([m.sum() for m in t["m"][-6:]]))
                    if d < bd and d < 90 and 0.3 * ta <= area <= 3.3 * ta:     # the same body, not the far flock
                        best, bd = t, d
            if best is None:
                tracks.append({"f": [i], "bb": [bb], "c": [c], "m": [mk], "last": i})
            else:
                best["f"].append(i); best["bb"].append(bb); best["c"].append(c); best["m"].append(mk); best["last"] = i
    # a bird the tracker loses for a frame or a few (a banking turn, a wing over its body, passing the far flock) comes
    # back as a new track in mid-air: join it to the one it continues, before anything is judged by where it began
    tracks.sort(key=lambda t: t["f"][0])
    merged = True
    while merged:
        merged = False
        for A in tracks:
            e = A["f"][-1]
            ex, ey, ew, eh = A["bb"][-1]
            if ex <= 4 or ey <= 4 or ex + ew >= bw - 4 or ey + eh >= bh - 4:
                continue                                              # it left the frame: nothing continues it
            best = None
            for B in tracks:
                if B is A or B["f"][0] <= e or B["f"][0] > e + 6:
                    continue
                gap = B["f"][0] - e
                d = np.hypot(B["c"][0][0] - A["c"][-1][0], B["c"][0][1] - A["c"][-1][1])
                # the same body: a pigeon does not turn into the painting's far flock (a smudge of specks) in a frame
                aA = float(np.median([m.sum() for m in A["m"][-6:]])); aB = float(np.median([m.sum() for m in B["m"][:4]]))
                if not (0.35 * aA <= aB <= 2.8 * aA):
                    continue
                if d < 60 + 25 * gap and (best is None or d < best[0]):
                    best = (d, B)
            if best is not None:
                B = best[1]
                for k in ("f", "bb", "c", "m"):
                    A[k] += B[k]
                A["last"] = B["last"]; tracks.remove(B); merged = True
                break
    keep = [t for t in tracks if len(t["f"]) >= 8]
    if home is not None:
        keep = [t for t in keep if home[int(np.clip(t["c"][0][1], 0, bh - 1)), int(np.clip(t["c"][0][0], 0, bw - 1))] > 0]
    # a bird flying away shrinks below the size gate and its track breaks off in mid-air (it would vanish there): follow
    # each such track on along its own fitted path with a low gate, frame by frame, until the bird really leaves
    small = []
    for f in frames:
        dd = cv2.GaussianBlur(np.linalg.norm(lab(f) - LB, axis=2), (0, 0), 1.0)
        m = cv2.morphologyEx((dd > 16).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
        m[perch > 0] = 0
        n, lb, st, cen = cv2.connectedComponentsWithStats(m, 8)
        small.append([(st[i, :4].tolist(), cen[i].tolist(), lb == i) for i in range(1, n) if st[i, 4] >= 10])
    for t in keep:
        while t["last"] + 1 < len(frames):
            ex, ey, ew, eh = t["bb"][-1]
            if ex <= 4 or ey <= 4 or ex + ew >= bw - 4 or ey + eh >= bh - 4:
                break
            v = fit_velocity(t, 10) / FPS
            pred = np.array(t["c"][-1]) + v
            i = t["last"] + 1
            cand = [(np.hypot(c[0] - pred[0], c[1] - pred[1]), bb, c, mk) for (bb, c, mk) in small[i]]
            cand = [x for x in cand if x[0] < 18 + 0.6 * np.hypot(*v)]
            if not cand:
                break
            _, bb, c, mk = min(cand, key=lambda x: x[0])
            t["f"].append(i); t["bb"].append(bb); t["c"].append(c); t["m"].append(mk); t["last"] = i
    return keep


def fit_velocity(t, n=12, upto=None):
    """px per second along the track's last n frames (a least-squares line through the centres: a wingbeat moves the
    blob's centre up and down every few frames, a two-point difference swings with it)."""
    h = len(t["c"]) - 1 if upto is None else upto
    j0 = max(0, h - n + 1)
    if h - j0 < 2:
        return np.zeros(2)
    fs = np.array(t["f"][j0:h + 1], np.float64); cs = np.array(t["c"][j0:h + 1], np.float64)
    A = np.vstack([fs, np.ones_like(fs)]).T
    vx = np.linalg.lstsq(A, cs[:, 0], rcond=None)[0][0]; vy = np.linalg.lstsq(A, cs[:, 1], rcond=None)[0][0]
    return np.array([vx, vy]) * FPS


def build(group, idle_clip, takeoff_clip):
    fj, sprites = GROUPS[group]
    box = json.loads((ROOT / fj).read_text())["box_plate_px"]
    bw, bh = box[2] - box[0], box[3] - box[1]
    plate = np.asarray(Image.open(ROOT / "ArtDirection/plate_123_x2.png").convert("RGB"))[box[1]:box[3], box[0]:box[2]]
    sil = silhouette(box, sprites)
    perch = cv2.dilate(sil, np.ones((15, 15), np.uint8))
    near = cv2.dilate(sil, np.ones((81, 81), np.uint8))
    static = cv2.dilate(sil, np.ones((161, 161), np.uint8)) == 0
    L4 = fb.l4_crop(box)
    solid = L4[..., 3] > 0.9
    tgt = (np.clip(L4[..., :3], 0, 1) * 255).astype(np.uint8)
    use = static & solid if (static & solid).sum() > 2000 else static
    ref = tgt if (static & solid).sum() > 2000 else plate
    idle = prepare(Path(idle_clip), box, static, ref, use)
    take = prepare(Path(takeoff_clip), box, static, ref, use, first=idle[0])
    if len(idle) > 2 and np.abs(idle[-1].astype(np.int16) - idle[0].astype(np.int16)).mean() < 2.0:
        idle = idle[:-1]
    # the still surroundings: the takeoff clip's median (the flying birds never stay), the perch from the idle clip
    B = np.median(np.stack([f.astype(np.float32) for f in take[::2]]), 0)
    # idle frames: the perch region and what moves near it
    LB = lab(B.astype(np.uint8))
    out_idle = []
    for f in idle:
        dd = cv2.GaussianBlur(np.linalg.norm(lab(f) - LB, axis=2), (0, 0), 1.2)
        mv = (dd > 14) & (near > 0)
        m = cv2.dilate((mv | (perch > 0)).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        out_idle.append((f, soft(bird_only(f, LB, cv2.dilate(m.astype(np.uint8), np.ones((9, 9), np.uint8))), 0.8)))
    # takeoff: the perch every frame, each airborne bird until its hand-over
    home = cv2.dilate(sil, np.ones((161, 161), np.uint8))
    tracks = track_birds(take, B, perch, bw, bh, home=home)
    if __import__("os").environ.get("PIGEON_DEBUG"):
        for k, t in enumerate(tracks):
            print(f"  track {k}: frames {t['f'][0]}..{t['f'][-1]} ({len(t['f'])}), first c {np.round(t['c'][0])} last c {np.round(t['c'][-1])} last bb {t['bb'][-1]} box {bw}x{bh}")
    margin = 10
    hand = []
    def inside_of(t):
        return [x > margin and y > margin and x + w < bw - margin and y + hh < bh - margin for (x, y, w, hh) in t["bb"]]
    for t in tracks:
        # only a bird that really flies out of the clip is carried on by a flight sprite: a track that never reaches
        # the frame's edge (a crouch or a hop beside the perch, a moment the tracker lost) stays as the clip painted it;
        # handing it over sent phantom pigeons flying off from mid-air (pigeon c: three flights from one bird).
        # 25 Nov 2026 (owner: "the pigeons flying are getting cut"): the hand-over is the frame BEFORE the bird first
        # touches the clip's edge (it was the last frame inside, even after the bird had flown out of the clip and back:
        # the wing cycle then carried wings sliced by the clip's frame across the sky), so every wing frame is whole
        ins = inside_of(t)
        if all(ins):
            continue
        h = ins.index(False) - 1
        if h < 6:
            continue
        # the wing window: K consecutive frames ending at the hand-over whose first frame matches the one after it
        def shape(j):
            x, y, w, hh = t["bb"][j]
            m = t["m"][j][y:y + hh, x:x + w].astype(np.float32)
            return cv2.resize(m, (32, 24), interpolation=cv2.INTER_AREA)
        nxt = shape(min(h + 1, len(t["f"]) - 1)) if h + 1 < len(t["f"]) else shape(h)
        bestK, bestE = 8, 1e9
        for K in range(6, min(25, h + 1)):
            e = float(np.abs(shape(h - K + 1) - nxt).mean()) + 0.002 * K
            if e < bestE:
                bestK, bestE = K, e
        js = list(range(h - bestK + 1, h + 1))
        vel = fit_velocity(t, 12, upto=h)                                 # px/s in the plate box
        hand.append({"frame": int(t["f"][h]), "js": js, "t": t, "vel": vel.tolist(), "err": round(bestE, 4)})
    out_take = []
    for i, f in enumerate(take):
        # the perch, and what the clip moves right round it (the crouch, the spring, a wing opening)
        dd = cv2.GaussianBlur(np.linalg.norm(lab(f) - LB, axis=2), (0, 0), 1.2)
        moving = cv2.dilate((dd > 14).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        # the empty perch is held only over the street plane's own stone; against open sky the game's sky plane is
        # behind it (sliding with parallax), so the clip's sky must never be drawn there: only the bird itself
        m = ((perch > 0) & (solid | moving)) | (moving & (near > 0))
        for hd in hand:
            t = hd["t"]
            if i in t["f"] and i <= hd["frame"]:
                m = m | cv2.dilate(t["m"][t["f"].index(i)].astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        # birds in the air not (yet) tracked or never handed over (short tracks): kept too, while inside the frame
        for t in tracks:
            if any(hd["t"] is t for hd in hand):
                continue
            if i in t["f"]:
                j = t["f"].index(i)
                # never past the clip's edge (25 Nov 2026): a bird that reaches it without a hand-over is not drawn
                # sliced; it is drawn only while it is whole
                ins = inside_of(t)
                if not all(ins[:j + 1]):
                    continue
                m = m | cv2.dilate(t["m"][j].astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        out_take.append((f, soft(bird_only(f, LB, cv2.dilate(m.astype(np.uint8), np.ones((9, 9), np.uint8))), 0.8)))
    # write
    name = f"pigeons_{group}"
    d_ = ART / "flipbooks" / name
    if d_.exists():
        for p in d_.rglob("*.png"):
            p.unlink()
    d_.mkdir(parents=True, exist_ok=True)

    def save_rgba(path, rgb, a):
        h, w = a.shape
        W_, H_ = max(4, int(round(w * SCALE))), max(4, int(round(h * SCALE)))
        rgb_s = cv2.resize(rgb.astype(np.float32) * a[..., None], (W_, H_), interpolation=cv2.INTER_AREA)
        a_s = cv2.resize(a.astype(np.float32), (W_, H_), interpolation=cv2.INTER_AREA)
        col = rgb_s / np.maximum(a_s[..., None], 1e-4)
        Hp, Wp = -(-H_ // 4) * 4, -(-W_ // 4) * 4
        img = np.zeros((Hp, Wp, 4), np.uint8)
        img[Hp - H_:, :W_] = np.dstack([np.clip(col, 0, 255), np.clip(a_s * 255, 0, 255)]).astype(np.uint8)
        Image.fromarray(img).save(path)
        fb.hg.edge_premultiply(path) if hasattr(fb, "hg") else None
        return W_, H_, Wp, Hp

    def write_seq(key, seq):
        (d_ / key).mkdir(exist_ok=True)
        ent = {"key": key, "files": [], "offsets": [], "sizes": []}
        for i, (f, a) in enumerate(seq):
            ys, xs = np.nonzero(a > 0.004)
            if len(xs) == 0:
                x0, y0, x1, y1 = 0, 0, 4, 4
            else:
                x0, y0, x1, y1 = max(0, xs.min() - 2), max(0, ys.min() - 2), min(bw, xs.max() + 3), min(bh, ys.max() + 3)
            fn = f"{key}/f_{i:03d}.png"
            w_, h_, wp, hp = save_rgba(d_ / fn, f[y0:y1, x0:x1], a[y0:y1, x0:x1])
            ent["files"].append(fn); ent["offsets"] += [int(x0), int(y0)]; ent["sizes"] += [int(wp), int(hp), int(w_), int(h_)]
        return ent

    loops = [write_seq("idle", out_idle), write_seq("takeoff", out_take)]
    flights = []
    for n, hd in enumerate(hand):
        t = hd["t"]; key = f"flight_{n}"
        (d_ / key).mkdir(exist_ok=True)
        files, offs, sizes, cens = [], [], [], []
        for k, j in enumerate(hd["js"]):
            x, y, w, hh = t["bb"][j]
            # the bird's alpha is its track mask dilated 3 px and softened, so the crop clears the mask by 12 px (27 Nov
            # 2026, the border audit: at +-4 px flight_0's first wingbeat lost the end of its body on a straight line)
            x0, y0, x1, y1 = max(0, x - 12), max(0, y - 12), min(bw, x + w + 12), min(bh, y + hh + 12)
            fi = t["f"][j]
            a = soft(bird_only(take[fi], LB, cv2.dilate(t["m"][j].astype(np.uint8), np.ones((7, 7), np.uint8))), 0.8)[y0:y1, x0:x1]
            fn = f"{key}/w_{k:03d}.png"
            w_, h_, wp, hp = save_rgba(d_ / fn, take[fi][y0:y1, x0:x1], a)
            files.append(fn); offs += [int(x0), int(y0)]; sizes += [int(wp), int(hp), int(w_), int(h_)]
            cens += [round(float(t["c"][j][0]), 1), round(float(t["c"][j][1]), 1)]       # the bird's centre (box px)
        hc = t["c"][hd["js"][-1]]
        flights.append({"key": key, "handover_frame": hd["frame"], "files": files, "offsets": offs, "sizes": sizes,
                        "centers": cens, "start_c": [round(float(hc[0]), 1), round(float(hc[1]), 1)],
                        "velocity_px_s": [round(v, 2) for v in hd["vel"]], "loop_error": hd["err"]})
    meta = {"version": 1, "kind": "pigeons", "fps": FPS, "scale": SCALE, "plate_box_px": box, "size_px": [bw, bh],
            "sprites": [s for s, _ in sprites], "loops": loops, "flights": flights,
            "idle_frames": len(out_idle), "takeoff_frames": len(out_take)}
    (d_ / f"{name}.json").write_text(json.dumps(meta, indent=1))
    print(f"{name}: idle {len(out_idle)} frames, takeoff {len(out_take)} frames, {len(tracks)} airborne tracks, "
          f"{len(flights)} handed over: " + ", ".join(f"frame {f['handover_frame']} v={f['velocity_px_s']} wings {len(f['files'])} "
                                                       f"(loop error {f['loop_error']})" for f in flights), flush=True)
    return meta


if __name__ == "__main__":
    build(sys.argv[1], sys.argv[2], sys.argv[3])
