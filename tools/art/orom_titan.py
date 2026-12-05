"""Orom-Bael, the Colossal Titan, lying along the northern ridge (owner, 25 Nov 2026: "the titan should be placed somewhere
properly and not just anywhere ... recreate the background image or find some solutions strategically, nothing should
be forcefully fitted"; docs/lore/OCHREBOUND_Master_Narrative.txt: "a Colossal Titan sprawled along the mountain ridge",
"upper diversion channels run directly over Orom-Bael's basalt spine"). And: "the video generated should be background
pink, green or blue so that cropping gets much easier ... the full video should be seen".

Art (ArtDirection/titan/orom):
  T2_input_full.png   L0 + L1 at the reference camera (where every plane's canvas meets the screen), canvas box
                      1100-2800 x 200-1156 (T2_input.json), loose scraps removed, valley mist below the range
  T2_chatgpt1.png     ChatGPT (GPT-6.2, High): the Titan painted into it, lying on its belly along the ridge, head on
                      crossed forearms right of the palace, the Giants' aqueduct along its spine
  T2_magenta1.png     ChatGPT: the same Titan alone on flat #FF00FF, complete where the palace and mist covered it
  flow/T_<loop>.mp4   Flow (Omni 1.2 Flash, 8 s, first = last frame = T2_magenta1) on the same magenta, 1080p

Steps:
  register   key (magenta) -> painting -> game canvas (SIFT), colour maps (key -> painting on the Titan, painting ->
             game on the land round it) -> orom.json
  palace     the palace in front of the Titan's forearm (it is on L1, where the Titan is drawn over it): a front
             cut-out of L1's own palace, drawn above the Titan on its layer -> flipbooks/giant_T/palace_front.png
  pack K=CLIP ...   every clip keyed on its magenta (no gate, no box: the whole figure, every frame), despilled,
             colour-mapped, placed in canvas px, the belly and the feet melting into the range's mist; packed
             colour-over-alpha H.264 into StreamingAssets/giants/T_<key>.mp4, rest.png, giant_T_video.json

    ~/.venvs/ochrebound/bin/python -I tools/art/orom_titan.py register|palace|pack help_hum=PATH ...
"""
from __future__ import annotations

import json
import subprocess
import sys
import tempfile
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
D = ROOT / "ArtDirection/titan/orom"
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
OUT = ART / "flipbooks/giant_T"
SA = ROOT / "unity/Ochrebound/Assets/StreamingAssets/giants"
PPM, PAD, PLATE_H = 233.0, 200, 1774
FACTOR = 0.88                                    # L1's parallax: the Titan lies on the range, at the range's depth
MAG = np.float32([1.0, 0.0, 1.0])
TOPX, PADX, MARGIN = 120, 64, 48                 # the pack's canvas: rows above the screen's top, columns past each side


def rgb(p):
    return np.asarray(Image.open(p).convert("RGB"))


def sift_affine(src, dst, mask_src=None, mask_dst=None, partial=True, ratio=0.72):
    s = cv2.SIFT_create(12000)
    k1, d1 = s.detectAndCompute(cv2.cvtColor(src, cv2.COLOR_RGB2GRAY), mask_src)
    k0, d0 = s.detectAndCompute(cv2.cvtColor(dst, cv2.COLOR_RGB2GRAY), mask_dst)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < ratio * n.distance]
    f = cv2.estimateAffinePartial2D if partial else cv2.estimateAffine2D
    M, inl = f(np.float32([k1[m.queryIdx].pt for m in good]), np.float32([k0[m.trainIdx].pt for m in good]),
               method=cv2.RANSAC, ransacReprojThreshold=2.5)
    return M, int(inl.sum()), len(good)


def h3(M):
    return np.vstack([M, [0, 0, 1]])


def key_alpha(f):
    """Coverage of a frame on its magenta: how far a pixel is from the background's own colour (sampled from the frame's
    border, so a Flow frame whose magenta drifts is still keyed exactly), in the magenta direction (min(R,B) - G)."""
    x = f.astype(np.float32) / 255
    bd = np.concatenate([x[:6].reshape(-1, 3), x[-6:].reshape(-1, 3), x[:, :6].reshape(-1, 3), x[:, -6:].reshape(-1, 3)])
    mg = np.minimum(bd[:, 0], bd[:, 2]) - bd[:, 1]
    bg = np.median(bd[mg > 0.4], 0) if (mg > 0.4).sum() > 50 else MAG
    m_bg = min(bg[0], bg[2]) - bg[1]
    m = np.minimum(x[..., 0], x[..., 2]) - x[..., 1]
    d = np.linalg.norm(x - bg, axis=2)
    a_m = np.clip((m_bg - m) / max(m_bg - 0.12, 1e-3), 0, 1)          # 1 where nothing magenta is left
    a_d = np.clip((d - 0.10) / 0.35, 0, 1)
    return np.maximum(a_m, a_d) * (m < m_bg + 0.2), bg


def despill(f, a):
    x = f.astype(np.float32) / 255
    s = np.maximum(0, np.minimum(x[..., 0], x[..., 2]) - x[..., 1])     # magenta cast
    k = np.clip(1.0 - a, 0, 1) * 0.6 + 0.4                              # strongest on the soft edge
    # 25 Nov 2026: H.264's 4:2:0 chroma carries the key's magenta 2-3 px INSIDE the figure, where the matte is already
    # solid, so a 40 % removal there left a pink rim along his back and inside the aqueduct's arches on his spine (a
    # compositing tell). Within ~3 px of any edge of the figure (its silhouette and every opening) the cast goes
    # entirely, easing back to the gentle core value by 7 px
    inside = (np.asarray(a) > 0.5).astype(np.uint8)
    dist = cv2.distanceTransform(inside, cv2.DIST_L2, 3)
    k = np.maximum(k, np.clip((7.0 - dist) / 4.0, 0, 1))
    # and wherever the colour itself leans to the key (a shaded opening the matte kept): all of it, to neutral shadow
    ratio = s / np.maximum(x.max(2), 1e-3)
    k = np.maximum(k, np.clip((ratio - 0.10) / 0.06, 0, 1))
    x[..., 0] -= s * k; x[..., 2] -= s * k
    return np.clip(x, 0, 1)


def matte(f):
    a, bg = key_alpha(f)
    # the key in shade (25 Nov 2026): magenta seen through the small arches on his spine is darker than the backdrop's
    # (e.g. 120,40,120), so the distance-to-backdrop key took it for paint and filled the openings pink. A pixel whose
    # colour is dominantly magenta, at any brightness, is the key: open. (His own palette, stone, moss, gold, skin and
    # lavender shadows, stays far below this ratio: <= 0.17)
    x = f.astype(np.float32) / 255
    ratio = np.maximum(0, np.minimum(x[..., 0], x[..., 2]) - x[..., 1]) / np.maximum(x.max(2), 1e-3)
    a = a * (1 - np.clip((ratio - 0.24) / 0.12, 0, 1))
    a = cv2.morphologyEx((a > 0.5).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(np.float32) * 0 + a
    # one figure: drop specks the generator left on the magenta
    n, lab, st, _ = cv2.connectedComponentsWithStats((a > 0.3).astype(np.uint8), 8)
    if n > 1:
        big = 1 + np.argmax(st[1:, 4])
        keep = (lab == big) | np.isin(lab, [i for i in range(1, n) if st[i, 4] > 0.02 * st[big, 4]])
        keep = cv2.dilate(keep.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        a = a * keep
    # a hard figure: solid inside, a 1-2 px soft edge (H.264's 4:2:0 chroma smears the key's edge by ~2 px)
    # (the aqueduct's arches on its spine are real openings: magenta seen through them stays open)
    core = cv2.erode((a > 0.5).astype(np.uint8), np.ones((3, 3), np.uint8))
    a = np.where(core > 0, 1.0, np.clip(a, 0, 1) * cv2.dilate(core, np.ones((5, 5), np.uint8)))
    return a.astype(np.float32)


def to_game(f, a, T1, T2):
    """A keyed frame's colour (0-255 float): despilled, Lab-matched to the painting's Titan, then the painting's palette
    mapped to the game's (per channel, fitted on the land round him)."""
    x = (despill(f, a) * 255).astype(np.uint8)
    lab = cv2.cvtColor(x, cv2.COLOR_RGB2LAB).astype(np.float32)
    for c, (k, b) in enumerate(T1):
        lab[..., c] = lab[..., c] * k + b
    col = cv2.cvtColor(np.clip(lab, 0, 255).astype(np.uint8), cv2.COLOR_LAB2RGB).astype(np.float32)
    for c, (k, b) in enumerate(T2):
        col[..., c] = col[..., c] * k + b
    return np.clip(col, 0, 255)


def register():
    P = rgb(D / "T2_chatgpt1.png"); K = rgb(D / "T2_magenta1.png"); I = rgb(D / "T2_input_full.png")
    ak = matte(K)
    km = (cv2.erode((ak > 0.5).astype(np.uint8), np.ones((9, 9), np.uint8)) * 255)
    # key -> painting, on the Titan itself
    M_kp, i1, n1 = sift_affine(K, P, km, None, partial=True, ratio=0.75)
    # painting -> game crop, on the land and sky away from the Titan (the painting re-rendered the whole frame)
    tp = cv2.warpAffine((ak > 0.3).astype(np.uint8), M_kp, (P.shape[1], P.shape[0]))
    away_p = (cv2.dilate(tp, np.ones((61, 61), np.uint8)) == 0).astype(np.uint8) * 255
    away_p[int(P.shape[0] * 0.47):] = 0                                   # the mist below the range has no texture
    big = cv2.resize(P, (I.shape[1], I.shape[0]), interpolation=cv2.INTER_LANCZOS4)
    S = np.float32([[I.shape[1] / P.shape[1], 0, 0], [0, I.shape[0] / P.shape[0], 0]])
    away_b = cv2.resize(away_p, (I.shape[1], I.shape[0]), interpolation=cv2.INTER_NEAREST)
    M_bi, i2, n2 = sift_affine(big, I, away_b, None, partial=True)
    M_pi = (h3(M_bi) @ h3(S))[:2]
    M_ki = (h3(M_pi) @ h3(M_kp))[:2]                                     # key px -> crop px (= canvas - box origin)
    meta = json.loads((D / "T2_input.json").read_text())
    x0c, y0c = meta["canvas_box"][:2]
    # colour: the key (despilled) -> the painting's own Titan, matched in Lab by mean and spread on the pixels where the
    # painting shows him unobscured (above the mist line, not the palace's white): his haze and tone as painted
    Kd = (despill(K, ak) * 255).astype(np.uint8)
    Pk = cv2.warpAffine(P, np.linalg.inv(h3(M_kp))[:2], (K.shape[1], K.shape[0]), flags=cv2.INTER_LINEAR)
    on = cv2.erode((ak > 0.5).astype(np.uint8), np.ones((15, 15), np.uint8)).astype(bool)
    rows = np.arange(K.shape[0])[:, None]
    labp = cv2.cvtColor(Pk, cv2.COLOR_RGB2LAB).astype(np.float32)
    pal = (labp[..., 0] > 215) & (np.abs(labp[..., 1] - 128) < 10) & (np.abs(labp[..., 2] - 128) < 12)
    on &= (rows < 0.33 * K.shape[0]) & ~cv2.dilate(pal.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
    labk = cv2.cvtColor(Kd, cv2.COLOR_RGB2LAB).astype(np.float32)
    T1 = []
    for c in range(3):
        mk_, sk_ = labk[..., c][on].mean(), labk[..., c][on].std(); mp_, sp_ = labp[..., c][on].mean(), labp[..., c][on].std()
        k = sp_ / max(sk_, 1e-3); T1.append([float(k), float(mp_ - k * mk_)])
    Iw = cv2.warpAffine(I, np.linalg.inv(h3(M_pi))[:2], (P.shape[1], P.shape[0]), flags=cv2.INTER_LINEAR)
    use = away_p > 0
    d2 = np.abs(Iw.astype(np.float32) - P.astype(np.float32)).mean(2)
    use &= d2 < np.percentile(d2[use], 60)
    T2 = []
    for c in range(3):
        x, y = P[..., c][use].astype(np.float32), Iw[..., c][use].astype(np.float32)
        k, b = np.polyfit(x, y, 1)
        r = np.abs(x * k + b - y); ok = r < 2.5 * r.std(); k, b = np.polyfit(x[ok], y[ok], 1)
        T2.append([float(k), float(b)])
    # the painting was made FROM the game's crop and kept its palette; the fit above rests on few, sky-heavy samples
    # (10 SIFT inliers) and tinted him lavender: kept for the record, not applied
    T2_fit, T2 = T2, [[1.0, 0.0], [1.0, 0.0], [1.0, 0.0]]
    res = {"key_to_crop": M_ki.tolist(), "crop_canvas_x0": x0c, "crop_canvas_y0": y0c,
           "key_to_painting": {"M": M_kp.tolist(), "inliers": i1, "matches": n1},
           "painting_to_crop": {"M": M_pi.tolist(), "inliers": i2, "matches": n2},
           "colour_key_to_painting": T1, "colour_painting_to_game": T2, "colour_painting_to_game_fit": T2_fit,
           "key_size": [K.shape[1], K.shape[0]], "crop_size": [I.shape[1], I.shape[0]]}
    (D / "orom.json").write_text(json.dumps(res, indent=1))
    # check: the keyed Titan, colour-mapped, over the game crop
    col = to_game(K, ak, T1, T2)
    cw = cv2.warpAffine(np.clip(col, 0, 255), M_ki, (I.shape[1], I.shape[0]), flags=cv2.INTER_LANCZOS4)
    aw = np.clip(cv2.warpAffine(ak, M_ki, (I.shape[1], I.shape[0]), flags=cv2.INTER_LINEAR), 0, 1)[..., None]
    comp = cw * aw + I.astype(np.float32) * (1 - aw)
    Image.fromarray(np.clip(comp, 0, 255).astype(np.uint8)).save(D / "T2_register_check.png")
    print(f"key->painting {i1}/{n1}, painting->game {i2}/{n2}; colour key->painting {np.round(T1, 3).tolist()}, "
          f"painting->game {np.round(T2, 3).tolist()}")


def mist_line():
    """Per crop column: the row where the painting's valley mist has swallowed the Titan. Read off the painting
    (T2_chatgpt1: the bank lies at ~ crop row 340 under his feet, 362 under the palace, 372 under his hands); a texture
    detector was fooled by the palace's flat white walls and the clouds, so the bank is these control points, smooth.
    Returns (rows in crop px, the painting warped onto the crop)."""
    o = json.loads((D / "orom.json").read_text())
    P = rgb(D / "T2_chatgpt1.png")
    W_, H_ = o["crop_size"]
    Pw = cv2.warpAffine(P, np.float32(o["painting_to_crop"]["M"]), (W_, H_), flags=cv2.INTER_LINEAR)
    xs = [0, 300, 700, 1100, 1450, W_ - 1]; ys = [340, 352, 362, 366, 372, 368]
    return np.interp(np.arange(W_), xs, ys).astype(np.float32), Pw


def palace():
    """The palace in front of the Titan's forearm. It is part of the range's own plane (L1), which he is drawn over, so
    ChatGPT's palace alone on magenta (T2_palace_magenta.png, from the same painting) is keyed, registered onto the
    painting and so onto the game's crop, its base melting into the mist over its lowest 34 px as in L1; drawn above
    the Titan on his layer (the same depth), so the palace stands where it always stood."""
    o = json.loads((D / "orom.json").read_text())
    x0c, y0c = o["crop_canvas_x0"], o["crop_canvas_y0"]
    CW, CH = o["crop_size"]
    Pm = rgb(D / "T2_palace_magenta.png"); P = rgb(D / "T2_chatgpt1.png")
    a = matte(Pm)
    mk = (cv2.erode((a > 0.5).astype(np.uint8), np.ones((7, 7), np.uint8)) * 255)
    M_pp, inl, nm = sift_affine(Pm, P, mk, None, partial=True, ratio=0.75)
    M = (h3(np.float32(o["painting_to_crop"]["M"])) @ h3(M_pp))[:2]
    col = (despill(Pm, a) * 255).astype(np.float32)
    cw = cv2.warpAffine(col, M, (CW, CH), flags=cv2.INTER_LANCZOS4)
    aw = np.clip(cv2.warpAffine(a, M, (CW, CH), flags=cv2.INTER_LINEAR), 0, 1)
    ys, xs = np.nonzero(aw > 0.02)
    bx0, by0, bx1, by1 = xs.min() - 4, ys.min() - 4, xs.max() + 5, ys.max() + 5
    bottom = np.array([(np.nonzero(aw[:, x] > 0.5)[0].max() if (aw[:, x] > 0.5).any() else 0) for x in range(CW)], np.float32)
    bottom = cv2.GaussianBlur(bottom.reshape(1, -1), (0, 0), 25).ravel()
    rows = np.arange(CH)[:, None]
    aw *= np.clip((bottom[None, :] - rows) / 34.0, 0, 1)
    rgba = np.dstack([np.clip(cw / 255, 0, 1), aw])[by0:by1, bx0:bx1]
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / "palace_front.png")
    meta = {"canvas_px": [int(x0c + bx0), int(y0c + by0)], "size": [int(bx1 - bx0), int(by1 - by0)],
            "registration": {"inliers": inl, "matches": nm}}
    (OUT / "palace_front.json").write_text(json.dumps(meta, indent=1))
    # check: the front over the game's crop
    I = rgb(D / "T2_input_full.png").astype(np.float32) / 255
    al = aw[..., None]; chk = cw / 255 * al + I * (1 - al)
    Image.fromarray((np.clip(chk, 0, 1) * 255).astype(np.uint8)).save(D / "palace_check.png")
    print("palace_front", meta)


def frames_of(path):
    cap = cv2.VideoCapture(str(path)); out = []
    while True:
        ok, f = cap.read()
        if not ok:
            break
        out.append(cv2.cvtColor(f, cv2.COLOR_BGR2RGB))
    cap.release()
    return out


def srgb(x):
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, 1), 1 / 2.4) - 0.055)


def _setup(ref_name):
    o = json.loads((D / "orom.json").read_text())
    K = rgb(D / "T2_magenta1.png"); KH, KW = K.shape[:2]
    M = h3(np.float32(o["key_to_crop"]))
    R = rgb(D / ref_name)
    if ref_name != "T2_magenta1.png":                  # the padded first frame: its own placement back onto the key
        Mp = h3(np.float32(json.loads((D / (Path(ref_name).stem + ".json")).read_text())["M"]))
        M = M @ np.linalg.inv(Mp)
    ar = matte(R)
    ys, xs = np.nonzero(ar > 0.5)
    still = (ar > 0.5) & (np.arange(KW)[None, :] < xs.min() + 0.62 * (xs.max() - xs.min()))
    still = cv2.erode(still.astype(np.uint8), np.ones((15, 15), np.uint8))
    return o, R, M[:2].astype(np.float32), still


def _key_clip(job):
    """One clip, streamed: every frame stabilised onto the first frame it was made from, keyed, colour-mapped, laid in
    crop px. Pass 'union': returns the union of coverage. Pass 'write': writes packed frames (box, drop, fade given)."""
    k, path, ref_name, mode, extra = job
    o, R, M, still = _setup(ref_name)
    KH, KW = R.shape[:2]; CW, CH = o["crop_size"]
    T1, T2 = o["colour_key_to_painting"], o["colour_painting_to_game"]
    g0 = cv2.cvtColor(R, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255
    cap = cv2.VideoCapture(str(path))
    union = np.zeros((CH + 400, CW), bool); n = 0
    if mode == "write":
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        import ink_soften
        import giants as gi
        x0, y0, x1, y1 = extra["box"]; drop = extra["drop"]; fade = np.load(extra["fade"])
        wp, hp, w_, h_ = extra["tex"]; tmp = Path(extra["tmp"])
        Md = M.copy(); Md[0, 2] += PADX; Md[1, 2] += drop + TOPX
        EW, EH = CW + 2 * PADX, CH + TOPX
        border = 0
    while True:
        ok, f = cap.read()
        if not ok:
            break
        f = cv2.resize(cv2.cvtColor(f, cv2.COLOR_BGR2RGB), (KW, KH), interpolation=cv2.INTER_AREA)
        g = cv2.cvtColor(f, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255
        Ms = np.eye(2, 3, dtype=np.float32)
        try:
            _, Ms = cv2.findTransformECC(g0, g, Ms, cv2.MOTION_EUCLIDEAN, (cv2.TERM_CRITERIA_EPS | cv2.TERM_CRITERIA_COUNT, 60, 1e-5), still, 5)
        except cv2.error:
            pass
        f = cv2.warpAffine(f, Ms, (KW, KH), flags=cv2.INTER_LINEAR + cv2.WARP_INVERSE_MAP, borderMode=cv2.BORDER_REPLICATE)
        a = matte(f)
        if mode == "union":                 # on a canvas with 400 spare rows above the crop: a raised hand is measured, never clipped
            Mu = M.copy(); Mu[1, 2] += 400
            union |= cv2.warpAffine(a, Mu, (CW, CH + 400), flags=cv2.INTER_LINEAR) > 0.004
        else:
            col = to_game(f, a, T1, T2)
            cw = cv2.warpAffine(col, Md, (EW, EH), flags=cv2.INTER_LANCZOS4)
            aw = np.clip(cv2.warpAffine(a, Md, (EW, EH), flags=cv2.INTER_LINEAR), 0, 1) * fade
            cc, ac = cw[y0:y1, x0:x1] / 255, aw[y0:y1, x0:x1]
            border = max(border, int((ac[0] > 0.06).sum()), int((ac[-1] > 0.06).sum()), int((ac[:, 0] > 0.06).sum()), int((ac[:, -1] > 0.06).sum()))
            straight = ink_soften.soften(np.dstack([np.clip(cc, 0, 1), ac]).astype(np.float32), ink_soften.STRENGTH["giant"])[..., :3]
            straight = gi._bleed(np.clip(straight, 0, 1), ac, 0.92)
            pc_ = np.zeros((hp, wp, 3), np.float32); pa_ = np.zeros((hp, wp), np.float32)
            pc_[hp - h_:, :w_] = straight; pa_[hp - h_:, :w_] = ac
            pc_[:hp - h_] = pc_[hp - h_:hp - h_ + 1]; pc_[:, w_:] = pc_[:, w_ - 1:w_]
            packed = np.concatenate([pc_, np.repeat(srgb(pa_)[..., None], 3, 2)], 0)
            Image.fromarray((np.clip(packed, 0, 1) * 255 + 0.5).astype(np.uint8)).save(tmp / f"{n:04d}.png")
            if n == 0 and extra.get("rest"):
                Image.fromarray((np.clip(np.dstack([pc_, pa_]), 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(extra["rest"])
        n += 1
    cap.release()
    return k, n, (union if mode == "union" else border)


def pack(*args):
    """args: [ref=FIRST_FRAME.png] KEY=PATH ... (help_hum=..., laugh_grin=...). Every clip keyed on its own magenta
    (no gate, no box cut: the whole figure, every frame), despilled, colour-mapped, laid where the painting has him;
    he lies lower on the range (his mist bank with him) by just enough that his highest reach keeps 16 px under the
    plate's top (the screen's top); the bank and the feet's melt into the range; one box for every loop; packed."""
    from concurrent.futures import ProcessPoolExecutor
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import hero_frame_grade as hg
    kv = dict(a.split("=", 1) for a in args)
    ref_name = kv.pop("ref", "T2_magenta1.png")
    json_only = kv.pop("json_only", "0") == "1"      # the clips are packed already: only the json again (same box)
    # only=a,b (Night of the Basin, 5 Dec 2026): the box is still measured over EVERY clip given, but only these loops are
    # keyed, encoded and added; the shipped loops' videos, the rest drawing and the json's other loops stay as they are,
    # and the run refuses if the box would differ from the shipped json's (then every loop must be packed again)
    only = [x for x in kv.pop("only", "").split(",") if x]
    clips = kv
    o = json.loads((D / "orom.json").read_text())
    CW, CH = o["crop_size"]; x0c, y0c = o["crop_canvas_x0"], o["crop_canvas_y0"]
    with ProcessPoolExecutor(max_workers=min(5, len(clips))) as ex:
        res_u = list(ex.map(_key_clip, [(k, p, ref_name, "union", None) for k, p in clips.items()]))
    union = np.zeros((CH + 400, CW), bool)
    for k, n, u in res_u:
        union |= u
        print(k, n, "frames, top", int(np.nonzero(u.any(1))[0].min()) - 400, flush=True)
    top_px = int(np.nonzero(union.any(1))[0].min()) - 400
    union_full = union                     # (CH + 400) rows: full row r is crop row r - 400
    union = union[400:]
    drop = max(0, 16 - top_px)             # his highest reach (the sheltering hand) 16 px under the screen's top
    # the mist bank (in the range's own place: he sinks into it as he lies lower) and the feet's melt
    line, _ = mist_line()
    rng = np.random.default_rng(25)
    wob = sum(cv2.GaussianBlur(rng.normal(0, 1, (1, CW)).astype(np.float32), (0, 0), s).ravel() * s * 0.9 for s in (6, 18, 54))
    ml = line + np.clip(wob, -14, 14)
    rows = np.arange(CH)[:, None]
    # the bank sinks with him: his silhouette in the mist stays the painting's, only lower on the range
    bank = np.clip(((ml + drop)[None, :] - rows) / 70.0, 0, 1); bank = bank * bank * (3 - 2 * bank)
    ux = np.nonzero(union.any(0))[0]
    feet = np.clip((np.arange(CW)[None, :] - ux.min()) / 160.0, 0, 1); feet = feet * feet * (3 - 2 * feet)
    fade = (bank * feet).astype(np.float32)
    # 27 Nov 2026 (owner: "a razor-flat horizontal crop slicing off the top of his outstretched hand"): the box was taken
    # from union[400:], the reach WITHOUT the rows above the crop, and only then shifted down by `drop`; the sheltering
    # hand (crop rows -56..0 before the drop, 16..72 after) lay above the box, which started at row 66 and cut it flat in
    # every frame it was raised. Now the box is the whole measured reach after the drop, in a canvas TOPX rows taller
    # (above the screen's top) and PADX wider each side, plus MARGIN of clear air on every side: nothing he does can end
    # on a box line.
    fade = np.pad(fade, ((TOPX, 0), (PADX, PADX)), mode="edge")
    fp = Path(tempfile.mkdtemp(prefix="orom_fade_", dir="/tmp/claude-1000")) / "fade.npy"; np.save(fp, fade)
    EW, EH = CW + 2 * PADX, CH + TOPX
    shifted = np.zeros((EH, EW), bool)
    for er in range(EH):                   # ext row er = crop row er - TOPX = full row er - TOPX - drop + 400
        fr_ = er - TOPX - drop + 400
        if 0 <= fr_ < union_full.shape[0]:
            shifted[er, PADX:PADX + CW] = union_full[fr_]
    vis = shifted & (fade > 0.004)
    yy, xx = np.nonzero(vis)
    x0, y0, x1, y1 = int(max(0, xx.min() - MARGIN)), int(max(0, yy.min() - MARGIN)), int(min(EW, xx.max() + 1 + MARGIN)), int(min(EH, yy.max() + 1 + MARGIN))
    print("reach (ext canvas)", xx.min(), yy.min(), xx.max(), yy.max(), "box", x0, y0, x1, y1, flush=True)
    w_, h_ = x1 - x0, y1 - y0
    wp, hp = -(-w_ // 16) * 16, -(-h_ // 16) * 16
    OUT.mkdir(parents=True, exist_ok=True); SA.mkdir(parents=True, exist_ok=True)
    if only:
        shipped = json.loads((OUT / "giant_T_video.json").read_text())
        want = [int(x0 - PADX), int(y0 - TOPX), int(w_), int(h_)]
        sb = shipped["box"]
        d = max(abs(sb[0] - want[0]), abs(sb[1] - want[1]), abs((sb[0] + sb[2]) - (want[0] + want[2])), abs((sb[1] + sb[3]) - (want[1] + want[3])))
        if d > MARGIN // 4 or drop != shipped.get("drop_px", drop):
            raise SystemExit(f"only={only}: box {want} (drop {drop}) is {d} px from the shipped {sb} (drop {shipped.get('drop_px')}): pack every loop")
        # within a quarter of the air margin: the new loop is laid in the SHIPPED box (its border gate still refuses a
        # frame that would touch an edge), so the shipped loops, rest drawing and json stay exactly as they are
        x0, y0 = sb[0] + PADX, sb[1] + TOPX
        w_, h_ = sb[2], sb[3]
        x1, y1 = x0 + w_, y0 + h_
        wp, hp = shipped["tex"][0], shipped["tex"][1]
        print(f"only={only}: laid in the shipped box {sb} (measured {want}, {d} px away)", flush=True)
        clips = {k: p for k, p in clips.items() if k in only}
    if not json_only and not only:
        for old in list(SA.glob("T_*.mp4")) + list(SA.glob("T_*.mp4.meta")):
            old.unlink()
    jobs = []
    tmps = {}
    for i, (k, p) in enumerate(clips.items()):
        tmps[k] = Path(tempfile.mkdtemp(prefix=f"orom_{k}_", dir="/tmp/claude-1000"))
        jobs.append((k, p, ref_name, "write", {"box": (x0, y0, x1, y1), "drop": drop, "fade": str(fp), "tex": (wp, hp, w_, h_),
                                                 "tmp": str(tmps[k]), "rest": str(OUT / "rest.png") if i == 0 and not only else None}))
    if json_only:
        res_w = [(k, int(subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-count_frames", "-show_entries",
                                          "stream=nb_read_frames", "-of", "csv=p=0", str(SA / f"T_{k}.mp4")],
                                         capture_output=True, text=True).stdout.strip()), None) for k in clips]
    else:
        with ProcessPoolExecutor(max_workers=min(5, len(clips))) as ex:
            res_w = list(ex.map(_key_clip, jobs))
        if not only:
            hg.edge_premultiply(OUT / "rest.png")
    # the neck (look pivot): where the head meets the forearms, from the rest drawing
    ra = np.asarray(Image.open(OUT / "rest.png"))[..., 3][hp - h_:, :w_] > 128
    rx0 = int(0.72 * w_)
    ry, rx = np.nonzero(ra[:, rx0:])
    neck = (float(x0 - PADX + rx0 + rx.mean()), float(y0 - TOPX + ry.min() + 0.55 * (ry.max() - ry.min())))
    wp, hp, w_, h_ = int(wp), int(hp), int(w_), int(h_)
    res = {"version": 4, "kind": "titan", "fps": 24, "scale": 1.0, "plane": "titan", "name": "Orom-Bael",
           "size_px": [CW, CH], "canvas_x0": x0c, "canvas_y0": y0c, "neck_px": list(neck), "deck_y_px": float(y1 - TOPX),
           "box": [int(x0 - PADX), int(y0 - TOPX), int(w_), int(h_)], "tex": [wp, hp, w_, h_], "loops": [],
           "layer_factor": FACTOR, "ppm_tex": PPM,
           "local_m": [(x0c + x0 - PADX - PAD) / PPM, (PLATE_H - (y0c + y0 - TOPX - PAD)) / PPM],
           "keyed": "chroma (magenta), whole figure every frame; ref " + ref_name, "top_px_min": int(top_px), "drop_px": int(drop),
           "look_radius": 0.16, "look_scale": 0.5, "mist_waist": [0.0, 0.0]}
    for k, n, bd in res_w:
        if bd:
            raise SystemExit(f"T {k}: {bd} px of him on the box border: the box must clear his whole reach")
        dst = SA / f"T_{k}.mp4"
        if json_only:
            res["loops"].append({"key": k, "laugh": k.startswith("laugh"), "file": f"giants/{dst.name}", "frames": int(n),
                                 "src": [1920, 1080], "bytes": dst.stat().st_size})
            continue
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmps[k] / "%04d.png"),
                        "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
                        "-c:v", "libx264", "-preset", "slow", "-crf", "12", "-tune", "animation", "-profile:v", "high",
                        "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv",
                        "-movflags", "+faststart", "-an", str(dst)], check=True)
        for p_ in tmps[k].glob("*.png"):
            p_.unlink()
        tmps[k].rmdir()
        res["loops"].append({"key": k, "laugh": k.startswith("laugh"), "file": f"giants/{dst.name}", "frames": n,
                             "src": [1920, 1080], "bytes": dst.stat().st_size})
        print(f"T {k}: {n} frames -> {wp}x{hp} (x2 packed), {dst.stat().st_size // 1024} KB", flush=True)
    if only:      # the shipped json with these loops added (or replaced); nothing else in it changes
        done = {l["key"] for l in res["loops"]}
        res = dict(shipped, loops=[l for l in shipped["loops"] if l["key"] not in done] + res["loops"])
    res["loops"].sort(key=lambda l: l["key"])
    (OUT / "giant_T_video.json").write_text(json.dumps(res, indent=1))
    print("box", res["box"], "tex", res["tex"], "local_m", np.round(res["local_m"], 3).tolist(), "top", top_px, "drop", drop)


if __name__ == "__main__":
    {"register": register, "palace": palace, "pack": pack}[sys.argv[1]](*sys.argv[2:])
