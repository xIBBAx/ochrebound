"""Night of the Basin (5 Dec 2026): Ashkar-Dun's night loop, packed exactly like his six shipped loops.

His loops were made by the old Titan pipeline (giants.py video "T", 25 Nov 2026, kept as the 1785b4bd packs in
ArtDirection/titan/t1_revival/packs_1785b4bd) and re-placed on the eastern skyline by titan_east.py (28 Nov). "T" now
names Orom-Bael's files, so the old pipeline runs here with its outputs sent to a temporary folder (nothing in
StreamingAssets or flipbooks/giant_T is touched), its packed frames are laid into the shipped 1785b4bd box (same scale,
the box origin difference as an offset), and titan_east's own per-frame steps (air above and below, the crown's sky tab,
the border gate, the H.264 settings) make StreamingAssets/giants/TA_<key>.mp4. The loop is then added to
flipbooks/giant_TA/giant_TA_video.json; the shipped loops, rest drawing and relief are not touched.

    ~/.venvs/ochrebound/bin/python -I tools/art/ashkar_night.py KEY=CLIP.mp4   (e.g. night_watch=.../TA_night_watch.mp4)
The clip is a Flow loop made from ArtDirection/titan/titan_T_key.png (first = last frame), D:/ochrebound-handoff/night_mode/LEDGER.md.
"""
from __future__ import annotations

import inspect
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
sys.path.insert(0, str(ROOT / "tools/art"))
import giants  # noqa: E402
import titan_east as te  # noqa: E402

PACKS = ROOT / "ArtDirection/titan/t1_revival/packs_1785b4bd"


def old_pipeline(key: str, clip: Path, work: Path) -> tuple[Path, dict]:
    """giants.video("T") with its two output folders redirected into `work`."""
    src = inspect.getsource(giants.video)
    a = 'sa = ROOT / "unity/Ochrebound/Assets/StreamingAssets/giants"; sa.mkdir(parents=True, exist_ok=True)'
    b = 'out_dir = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks" / f"giant_{name}"'
    if src.count(a) != 1 or src.count(b) != 1:
        raise SystemExit("giants.video changed: its output folders could not be redirected (nothing written)")
    src = src.replace(a, f'sa = Path({str(work / "sa")!r}); sa.mkdir(parents=True, exist_ok=True)')
    src = src.replace(b, f'out_dir = Path({str(work / "out")!r})')
    exec(compile(src, giants.__file__, "exec"), giants.__dict__)
    res = giants.video("T", {key: clip})
    return work / "sa" / f"T_{key}.mp4", res


def main():
    kv = dict(x.split("=", 1) for x in sys.argv[1:])
    if len(kv) != 1:
        raise SystemExit(__doc__)
    key, clip = next(iter(kv.items()))
    if not key.startswith("night"):
        raise SystemExit("this tool adds a night loop (key night_*); the day loops stay as shipped")
    j0 = json.loads((PACKS / "giant_T_video.json").read_text())
    jp = te.OUT / "giant_TA_video.json"
    ja = json.loads(jp.read_text())
    work = Path(tempfile.mkdtemp(prefix="ashkar_night_", dir="/tmp/claude-1000"))
    try:
        packed, res = old_pipeline(key, Path(clip), work)
        sc = j0["scale"]
        if abs(res["scale"] - sc) > 1e-6:
            raise SystemExit(f"scale {res['scale']} differs from the shipped {sc}")
        wp, hp, w_, h_ = j0["tex"]
        nwp, nhp, nw_, nh_ = res["tex"]
        # box origins in view px -> texel offset of the shipped box inside the new one
        dx = int(round((j0["box"][0] - res["box"][0]) * sc)); dy = int(round((j0["box"][1] - res["box"][1]) * sc))
        print(f"{key}: new box {res['box']} tex {res['tex']}; shipped box {j0['box']} tex {j0['tex']}; offset {dx},{dy}", flush=True)
        fr = work / "fr"; fr.mkdir()
        subprocess.run(["ffmpeg", "-v", "error", "-i", str(packed), "-vf", "scale=in_color_matrix=bt709:in_range=tv,format=rgb24",
                        str(fr / "%04d.png")], check=True)
        pad_top = hp - h_
        HP = hp + te.AIR + te.BOT_AIR
        old_top = te.AIR + pad_top
        worst, dropped, lost = 0, 0, 0.0
        files = sorted(fr.glob("*.png"))
        for f in files:
            im = np.asarray(Image.open(f).convert("RGB")).astype(np.float32) / 255
            ncol = im[:nhp]; ncov = te.lin(im[nhp:2 * nhp, :, 0])
            # content sits at the bottom of each half: row r of the content = half row (nhp - nh_) + r
            ccol = ncol[nhp - nh_:, :nw_]; ccov = ncov[nhp - nh_:, :nw_]
            col = np.zeros((hp, wp, 3), np.float32); cov = np.zeros((hp, wp), np.float32)
            ys, xs = slice(max(0, dy), max(0, dy) + h_), slice(max(0, dx), max(0, dx) + w_)
            sub_c, sub_a = ccol[ys, xs], ccov[ys, xs]
            col[pad_top:pad_top + sub_c.shape[0], :sub_c.shape[1]] = sub_c
            cov[pad_top:pad_top + sub_a.shape[0], :sub_a.shape[1]] = sub_a
            lost = max(lost, float(ccov.sum() - sub_a.sum()) / max(1.0, float(ccov.sum())))
            col[:pad_top] = col[pad_top:pad_top + 1]; col[:, w_:] = col[:, w_ - 1:w_]       # edges bled, as packed
            col = np.concatenate([np.zeros((te.AIR, wp, 3), np.float32), col, np.repeat(col[hp - 1:hp], te.BOT_AIR, 0)], 0)
            cov = np.concatenate([np.zeros((te.AIR, wp), np.float32), cov, np.zeros((te.BOT_AIR, wp), np.float32)], 0)
            cov, d = te.clean(col, cov, old_top)
            dropped += d
            worst = max(worst, te.edges(cov[:, :w_]))
            pk = np.concatenate([col, np.repeat(te.srgb(np.clip(cov, 0, 1))[..., None], 3, 2)], 0)
            Image.fromarray((np.clip(pk, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f)
        print(f"{key}: {len(files)} frames, sky-tab texels {dropped}, border texels max {worst}, coverage outside the shipped box max {lost * 100:.2f} %", flush=True)
        if worst > 0 or lost > 0.01:
            raise SystemExit(f"REFUSED: {key} reaches the box border ({worst} texels) or past the shipped box ({lost * 100:.2f} %)")
        dst = te.SA / f"TA_{key}.mp4"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(fr / "%04d.png")] + te.ENC + [str(dst)], check=True)
        ja["loops"] = [l for l in ja["loops"] if l["key"] != key] + [
            {"key": key, "laugh": False, "file": f"giants/TA_{key}.mp4", "frames": len(files), "src": [1920, 1080], "bytes": dst.stat().st_size}]
        ja["loops"].sort(key=lambda l: l["key"])
        ja.setdefault("cleanup", {}).setdefault("loops", {})[key] = {"frames": len(files), "sky_tab_texels": dropped,
                                                                       "border_texels_max": worst, "bytes": dst.stat().st_size}
        jp.write_text(json.dumps(ja, indent=1))
        print("written", dst, "and", jp)
    finally:
        shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    main()
