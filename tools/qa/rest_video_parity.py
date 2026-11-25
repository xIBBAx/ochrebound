"""Rest drawing vs its videos' first frames, offline, as GiantLit composites them (25 Nov 2026): the giant at rest is the
rest PNG (premultiplied in the key convention); a playing loop is the packed video's straight colour x coverage
(coverage stored sRGB-encoded in the lower half), decoded BT.709 limited range as tagged. Each loop starts on the rest
pose, so at the switch the two must agree: a colour/gamma mismatch shows as a mean luma (and per-channel) offset over the
pixels both cover. Reports per loop: mean luma difference video - rest (0-255), mean |difference|, per-channel means.
    ~/.venvs/ochrebound/bin/python -I tools/qa/rest_video_parity.py [G1 G2 T]
"""
import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

R = Path("/mnt/d/ochrebound/unity/Ochrebound/Assets")
out = {}
for name in (sys.argv[1:] or ["G1", "G2", "T"]):
    fb = R / f"Ochrebound/Art/HeroFrame/flipbooks/giant_{name}"
    v = json.loads((fb / f"giant_{name}_video.json").read_text())
    wp, hp, w_, h_ = v["tex"]
    rest = np.asarray(Image.open(fb / "rest.png").convert("RGBA")).astype(np.float32) / 255
    ra = rest[..., 3]; rc = rest[..., :3]                      # premultiplied colour, coverage
    for lp in v["loops"]:
        f = R / "StreamingAssets" / lp["file"]
        raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(f), "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                             capture_output=True, check=True).stdout
        fr = np.frombuffer(raw, np.uint8).reshape(2 * hp, wp, 3).astype(np.float32) / 255
        col = fr[:hp]; a = fr[hp:, :, 1]
        a = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
        vc = col * a[..., None]                                 # video, premultiplied the same way
        both = (ra > 0.98) & (a > 0.98)
        dl = ((vc - rc) @ np.float32([0.2126, 0.7152, 0.0722]))[both] * 255
        dch = ((vc - rc)[both] * 255).mean(0)
        out[f"{name}/{lp['key']}"] = {"px": int(both.sum()), "luma_mean": round(float(dl.mean()), 2),
                                      "luma_abs": round(float(np.abs(dl).mean()), 2),
                                      "rgb_mean": [round(float(x), 2) for x in dch]}
for k, r in out.items():
    print(f"{k:24s} px {r['px']:6d}  luma video-rest {r['luma_mean']:+.2f}  |d| {r['luma_abs']:.2f}  rgb {r['rgb_mean']}")
worst = max(abs(r["luma_mean"]) for r in out.values())
print(f"worst mean luma offset {worst:.2f}/255 over {len(out)} loops")
