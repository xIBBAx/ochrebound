"""Remove Flow's sparkle mark from a 1080p Flow download by reversing its blend, never by blurring.

The mark is a fixed translucent light star composited over the picture: out = in * (1 - a) + C * a. Over a pure black
clip (black_1080.mp4, Flow, same project) out = C * a, so the black clip's mean over all its frames gives C * a for
every pixel. C (the star's own colour) is chosen from the clips themselves: the value whose correction leaves the least
residue along the star's outline. Then every frame of a clip gets in = (out - C a) / (1 - a), inside the star's box
only. Moving content under the star (the pigeon pecking there, the satchel lifted) comes back as it was.

Run:  ~/.venvs/ochrebound/bin/python -I unspark.py measure            (writes check/spark_alpha.npy, picks C)
      ~/.venvs/ochrebound/bin/python -I unspark.py fix SRC.mp4 OUT.mp4 (the corrected clip, silent, H.264 CRF 20)
"""
import json
import subprocess
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
W, H = 1920, 1080
BOX = (820, 980, 1660, 1820)  # y0, y1, x0, x1: around the star (measured at 1703..1777 x 863..935)


def frames(path):
    p = subprocess.Popen(["ffmpeg", "-v", "error", "-i", str(path), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         stdout=subprocess.PIPE)
    n = W * H * 3
    while True:
        b = p.stdout.read(n)
        if len(b) < n:
            break
        yield np.frombuffer(b, np.uint8).reshape(H, W, 3)
    p.wait()


def measure():
    y0, y1, x0, x1 = BOX
    acc, k = None, 0
    for f in frames(HERE / "black_1080.mp4"):
        r = f[y0:y1, x0:x1].astype(np.float64)
        acc = r if acc is None else acc + r
        k += 1
    ca = acc / k                                         # C * a per pixel and channel
    floor = np.median(ca[:12, :12])                      # the black clip's own black level away from the star
    ca = np.clip(ca - floor, 0, None)
    print(f"black clip: {k} frames, black level {floor:.2f}, star peak {ca.max():.1f}")
    np.save(HERE / "check/spark_ca.npy", ca)
    # choose C on the real clips: the outline of the star should vanish
    star = ca.max(2) > 3.0
    from scipy import ndimage
    edge = star ^ ndimage.binary_erosion(star, iterations=2)
    ring = ndimage.binary_dilation(star, iterations=3) & ~star
    best = None
    samples = []
    for clip in ("rest_a_1080.mp4", "rest_b_1080.mp4", "rest_c_1080.mp4"):
        for i, f in enumerate(frames(HERE / clip)):
            if i % 24 == 0:
                samples.append(f[y0:y1, x0:x1].astype(np.float64))
    for C in range(180, 256, 4):
        a = np.clip(ca / C, 0, 0.97)
        err = 0.0
        for s in samples:
            fixed = (s - C * a) / (1 - a)
            g = np.abs(np.gradient(fixed.mean(2))[0]) + np.abs(np.gradient(fixed.mean(2))[1])
            err += g[edge].mean() - g[ring].mean()
        err /= len(samples)
        if best is None or err < best[0]:
            best = (err, C)
        print(f"C {C}: outline residue {err:.3f}")
    print("chosen C", best[1])
    (HERE / "check/spark.json").write_text(json.dumps({"C": best[1], "box": BOX, "black_level": floor}))


def fix(src, out):
    meta = json.loads((HERE / "check/spark.json").read_text())
    C = meta["C"]
    y0, y1, x0, x1 = BOX
    ca = np.load(HERE / "check/spark_ca.npy")
    a = np.clip(ca / C, 0, 0.97)
    # the outline: compression softens the star's edge differently in each clip, so a hairline is left there; it is
    # filled from the restored stone and rug just around it (normalised gaussian over the pixels outside the band)
    from scipy import ndimage
    star = ca.max(2) > 3.0
    band = ndimage.binary_dilation(star, iterations=2) & ~ndimage.binary_erosion(star, iterations=2)
    keep = (~band).astype(np.float64)
    def fill(img):
        out = img.copy()
        wk = ndimage.gaussian_filter(keep, 1.6)
        for c in range(3):
            v = ndimage.gaussian_filter(img[..., c] * keep, 1.6) / np.maximum(wk, 1e-3)
            out[..., c] = np.where(band, v, img[..., c])
        return out
    enc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", "24",
                            "-i", "-", "-an", "-c:v", "libx264", "-profile:v", "high", "-pix_fmt", "yuv420p", "-crf", "20",
                            "-preset", "slow", "-movflags", "+faststart", str(out)], stdin=subprocess.PIPE)
    n = 0
    for f in frames(src):
        g = f.copy()
        r = g[y0:y1, x0:x1].astype(np.float64)
        g[y0:y1, x0:x1] = np.clip(fill((r - C * a) / (1 - a)) + 0.5, 0, 255).astype(np.uint8)
        enc.stdin.write(g.tobytes())
        n += 1
    enc.stdin.close()
    enc.wait()
    print(f"{out}: {n} frames, C {C}")


if __name__ == "__main__":
    if sys.argv[1] == "measure":
        measure()
    else:
        fix(Path(sys.argv[2]), Path(sys.argv[3]))
