"""Night of the Basin, round 3: the daylight sky cut out of the King's and the Queen's night clips.

    ~/.venvs/ochrebound/bin/python -I tools/art/giant_night_edge.py [KEY ...] [--check DIR]

Owner, 5 Dec 2026: at night "kings queens titans are looking ugly and some kind of borderline is being seen ... they should
not look someone forcefully fitted in this world but should look as part of the world in night". A night clip's matte
(giants.py: what differs from the clean twin) still holds pieces of the clip's own daylight sky round the silhouette (a
light-blue blob beside the King's plume, a band round his hat and shoulders, a halo round the Queen's crown). By day they
sit on a day sky and vanish; on the night sky they are a pale outline. Here, frame by frame, in the packed clip itself
(straight colour on top, sRGB-encoded coverage below: giants.py's own format, so the json, the box and the frame count
never change):
  - the giant's upper body is the matte's component that reaches highest; its deck line (where the aqueduct is in front of
    him) and every piece below it (the robe in the arches) are left exactly as they are
  - sky is told by colour, per clip: light and blue (the King's robe is a deeper blue, his plume and ermine cream-white,
    the Queen is warm), and only sky that touches the outline counts: a flood from the outside through sky-coloured
    pixels, up to 40 px deep
  - what the flood reaches goes from the matte (with the faint rim beside it), the new edge is softened by under a pixel,
    and every partly covered edge pixel takes the colour of the solid interior (giants._bleed, as the packer does)
  - re-encoded with giants.py's exact settings (x264 high, crf 12, tune animation, bt709 tv)
--check DIR writes a before/after still of frames 0, 95 and 189 of each clip on a night-blue ground into DIR.
The originals are kept in D:/ochrebound-handoff/night_mode/backup_giants/r3.
"""
import shutil
import subprocess
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from giants import _bleed  # noqa: E402

SA = HERE.parents[1] / "unity" / "Ochrebound" / "Assets" / "StreamingAssets" / "giants"
BACKUP = Path("/mnt/d/ochrebound-handoff/night_mode/backup_giants/r3")

# sky by colour (CIE L*, b*), measured on each clip's outline band against its interior (5 Dec 2026):
#   King: band L* 61-84, b* -12..+6, his sky pale and greyish; his robe L* 60-67 b* -9..-13 (deeper), plume and
#   ermine b* > 0 (cream)
#   Queen: band b* -7..+10 where the sky is the blue part; she is warm (b* +2..+14)
CLIPS = {
    "G1_night_vigil": {"mode": "royal", "L": 66.0, "B": -1.5, "deck_margin": 52},
    "G2_night_watch": {"mode": "royal", "L": 60.5, "B": -2.0, "deck_margin": 42},
    "T_night_breath": {"mode": "orom"},
    "TA_night_watch": {"mode": "ashkar"},
}
DEPTH = 40          # px: how far in from the outline a piece of sky may reach and still be cut
DECK_MARGIN = 10    # px above the upper body's lowest row: the deck line itself is never touched


def srgb(x):
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, 1), 1 / 2.4) - 0.055)


def lin(x):
    return np.where(x <= 0.04045, x / 12.92, np.power((x + 0.055) / 1.055, 2.4))


def probe(path):
    out = subprocess.check_output(["ffprobe", "-v", "error", "-select_streams", "v:0", "-count_frames",
                                   "-show_entries", "stream=width,height,nb_read_frames", "-of", "csv=p=0", str(path)]).decode()
    w, h, n = [int(v) for v in out.strip().split(",")]
    return w, h, n


def frames(path, w, h):
    p = subprocess.Popen(["ffmpeg", "-v", "error", "-i", str(path), "-vf", "scale=in_color_matrix=bt709:in_range=tv,format=rgb24",
                          "-f", "rawvideo", "-"], stdout=subprocess.PIPE)
    size = w * h * 3
    while True:
        buf = p.stdout.read(size)
        if len(buf) < size:
            break
        yield np.frombuffer(buf, np.uint8).reshape(h, w, 3)
    p.wait()


def clean(col, cov, prm):
    """col: straight colour (0..1, display), cov: linear coverage. Returns (new_col, new_cov, removed_mask)."""
    mode = prm.get("mode", "royal")
    H, W = cov.shape
    u8 = (np.clip(col, 0, 1) * 255 + 0.5).astype(np.uint8)
    lab = cv2.cvtColor(u8, cv2.COLOR_RGB2LAB).astype(np.float32)
    L = lab[..., 0] * 100.0 / 255.0
    B = lab[..., 2] - 128.0
    out_col = col.copy()

    if mode == "orom":
        # Preserve Orom-Bael's exact alpha matte (keeping both his iconic ridge viaduct arches and silky mist waist
        # 100% intact) while gently taming bright daylight-sun highlights along his upper crest for night cohesion.
        m = (cov > 0.5).astype(np.uint8)
        din = cv2.distanceTransform(m, cv2.DIST_L2, 5)
        rows = np.arange(H)[:, None]
        upper = rows < int(H * 0.68)
        w_rim = np.clip((5.0 - din) / 5.0, 0.0, 1.0) * np.clip((L - 56.0) / 26.0, 0.0, 1.0) * upper * (cov > 0.05)
        if (w_rim > 0.01).any():
            lab2 = lab.copy()
            lab2[..., 0] = np.clip(lab2[..., 0] - w_rim * 22.0, 0, 255)
            out_col = cv2.cvtColor(lab2.astype(np.uint8), cv2.COLOR_LAB2RGB).astype(np.float32) / 255.0
        return out_col, cov, np.zeros_like(m, bool)

    if mode == "ashkar":
        # Preserve Ashkar-Dun's exact silky mist waist & matte while neutralizing the bright golden afternoon sun
        # baked onto his left ridge and brow into cool moonlit nocturnal basalt.
        m = (cov > 0.5).astype(np.uint8)
        din = cv2.distanceTransform(m, cv2.DIST_L2, 5)
        rows = np.arange(H)[:, None]
        upper = rows < int(H * 0.72)
        sun_l = np.clip((L - 42.0) / 34.0, 0.0, 1.0)
        sun_b = np.clip((B + 2.0) / 14.0, 0.0, 1.0)
        warm_w = sun_l * (0.45 + 0.55 * sun_b) * (cov > 0.02)
        lab2 = lab.copy()
        lab2[..., 0] = np.clip(lab2[..., 0] - warm_w * (L - 36.0) * (255.0 / 100.0) * 0.48, 0, 255)
        lab2[..., 2] = np.clip(128.0 + B * (1.0 - 0.72 * warm_w) - 3.5 * warm_w, 0, 255)
        w_edge = np.clip((4.0 - din) / 4.0, 0.0, 1.0) * np.clip((L - 46.0) / 28.0, 0.0, 1.0) * upper * (cov > 0.02)
        lab2[..., 0] = np.clip(lab2[..., 0] - w_edge * 22.0, 0, 255)
        out_col = cv2.cvtColor(lab2.astype(np.uint8), cv2.COLOR_LAB2RGB).astype(np.float32) / 255.0
        return out_col, cov, np.zeros_like(m, bool)

    # Royal mode (King & Queen)
    deck_m = prm.get("deck_margin", DECK_MARGIN)
    m = (cov > 0.5).astype(np.uint8)
    n, lab_, stats, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n <= 1:
        return out_col, cov, np.zeros_like(m, bool)
    top = 1 + int(np.argmin(stats[1:, cv2.CC_STAT_TOP]))
    yb = stats[top, cv2.CC_STAT_TOP] + stats[top, cv2.CC_STAT_HEIGHT] - 1
    comp = cv2.dilate((lab_ == top).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    din = cv2.distanceTransform(m, cv2.DIST_L2, 5)
    rows = np.arange(H)[:, None]
    roi = (cov > 0.02) & comp & (din <= DEPTH) & (rows < yb - deck_m)
    cand = roi & (L > prm["L"]) & (B < prm["B"])
    outside = cv2.dilate((cov <= 0.5).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    seeds = cand & outside
    nc, cl = cv2.connectedComponents(cand.astype(np.uint8), connectivity=8)
    ids = np.unique(cl[seeds])
    ids = ids[ids > 0]
    removed = np.isin(cl, ids)
    rim = cv2.dilate(removed.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    removed |= rim & (cov < 0.6) & (rows < yb - deck_m)
    near_cut = (cv2.dilate(removed.astype(np.uint8), np.ones((13, 13), np.uint8)) > 0) & (rows < yb - deck_m)
    kept = ((cov * (~removed)) > 0.3).astype(np.uint8)
    opened = cv2.dilate(cv2.erode(kept, np.ones((5, 5), np.uint8)), np.ones((5, 5), np.uint8)) > 0
    removed |= near_cut & (kept > 0) & ~opened
    new = cov * (~removed)
    new = np.minimum(cov, cv2.GaussianBlur(new.astype(np.float32), (0, 0), 0.7))
    # Gently tame any bright outermost 3 px outline rim on the upper body so H.264 never blooms a pale borderline at night
    m2 = (new > 0.5).astype(np.uint8)
    din2 = cv2.distanceTransform(m2, cv2.DIST_L2, 5)
    w_rim = np.clip((3.5 - din2) / 3.5, 0.0, 1.0) * np.clip((L - 56.0) / 28.0, 0.0, 1.0) * comp * (rows < yb - deck_m) * (new > 0.02)
    if (w_rim > 0.01).any():
        lab2 = lab.copy()
        lab2[..., 0] = np.clip(lab2[..., 0] - w_rim * 24.0, 0, 255)
        out_col = cv2.cvtColor(lab2.astype(np.uint8), cv2.COLOR_LAB2RGB).astype(np.float32) / 255.0
    return out_col, new, removed


def run(key, check_dir=None):
    src = SA / f"{key}.mp4"
    BACKUP.mkdir(parents=True, exist_ok=True)
    keep = BACKUP / src.name
    if not keep.exists():
        shutil.copy2(src, keep)
    w, h, n = probe(keep)
    hh = h // 2
    out = SA / f"{key}.tmp.mp4"
    enc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-framerate", "24", "-i", "-",
                            "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
                            "-c:v", "libx264", "-preset", "slow", "-crf", "12", "-tune", "animation", "-profile:v", "high",
                            "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv",
                            "-movflags", "+faststart", "-an", str(out)], stdin=subprocess.PIPE)
    cut_max, cut_sum, k = 0, 0, 0
    sheet = []
    for k, fr in enumerate(frames(keep, w, h)):
        col = fr[:hh].astype(np.float32) / 255.0
        cov = lin(fr[hh:, :, 1].astype(np.float32) / 255.0)
        new_col, new, removed = clean(col, cov, CLIPS[key])
        colb = _bleed(new_col, new, 0.92)
        packed = np.concatenate([colb, np.repeat(srgb(new)[..., None], 3, 2)], 0)
        enc.stdin.write((np.clip(packed, 0, 1) * 255 + 0.5).astype(np.uint8).tobytes())
        c = int(removed.sum()); cut_max = max(cut_max, c); cut_sum += c
        if check_dir is not None and k in (0, n // 2, n - 1):
            bg = np.float32([0.08, 0.10, 0.18])
            a = col * cov[..., None] + bg * (1 - cov[..., None])
            b = colb * new[..., None] + bg * (1 - new[..., None])
            sheet.append(np.concatenate([a, b], 1))
    enc.stdin.close()
    enc.wait()
    w2, h2, n2 = probe(out)
    if (w2, h2, n2) != (w, h, n):
        out.unlink()
        raise SystemExit(f"{key}: re-encode changed the clip ({w2}x{h2} x{n2} vs {w}x{h} x{n})")
    out.replace(src)
    if check_dir is not None and sheet:
        Path(check_dir).mkdir(parents=True, exist_ok=True)
        img = np.concatenate(sheet, 0)
        Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(Path(check_dir) / f"{key}_edge.jpg", quality=90)
    print(f"{key}: {n} frames {w}x{h}; sky px cut per frame mean {cut_sum / max(1, k + 1):.0f}, max {cut_max}; {src.stat().st_size // 1024} KB")


if __name__ == "__main__":
    args = sys.argv[1:]
    check = None
    if "--check" in args:
        i = args.index("--check"); check = args[i + 1]; del args[i:i + 2]
    for key in (args or list(CLIPS)):
        run(key, check)
