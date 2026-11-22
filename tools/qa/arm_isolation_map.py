"""Draw the side-view maps from arm_isolation.py's .npz dumps: red = torso/garment vertices moving >1 cm with the arm,
blue = the arm itself, grey = still. One sheet per character."""
import sys, glob
import numpy as np
from PIL import Image, ImageDraw
d = sys.argv[1]
TORSO = ("spine", "chest", "hips", "satchel", "coat_L", "coat_R", "coat_B", "thigh_L", "thigh_R", "neck")
for ch in ("ishia", "kai"):
    tiles = []
    for f in sorted(glob.glob(f"{d}/{ch}_*_*.npz")):
        a = np.load(f); y, z, dd, g = a["y"], a["z"], a["d"], a["g"]
        W, H = 420, 640; img = Image.new("RGB", (W, H), (236, 228, 210)); dr = ImageDraw.Draw(img)
        s = min((W - 30) / (y.max() - y.min()), (H - 50) / (z.max() - z.min()))
        X = 15 + (y - y.min()) * s; Y = H - 15 - (z - z.min()) * s
        torso = np.isin(g, TORSO); gs = g.astype(str); arm = np.char.startswith(gs, "upper_arm") | np.char.startswith(gs, "forearm") | np.char.startswith(gs, "hand")
        for m, col in ((~torso & ~arm, (150, 142, 128)), (arm & (dd <= 0.01), (160, 180, 215)), (arm & (dd > 0.01), (40, 90, 200)), (torso & (dd > 0.01), (210, 25, 25))):
            for px, py in zip(X[m][::2], Y[m][::2]): dr.point((px, py), fill=col)
        name = f.split("/")[-1][:-4]
        dr.rectangle((0, 0, W, 34), fill=(30, 24, 20)); dr.text((6, 4), name, fill=(255, 255, 255))
        dr.text((6, 18), f"red: {int((torso & (dd > 0.01)).sum())} garment verts follow the arm (max {dd[torso].max()*100:.0f} cm)", fill=(255, 200, 200))
        tiles.append(img)
    if tiles:
        sheet = Image.new("RGB", (420 * len(tiles), 640)); [sheet.paste(t, (420 * i, 0)) for i, t in enumerate(tiles)]
        sheet.save(f"{d}/{ch}_arm_isolation_sheet.png"); print(f"{d}/{ch}_arm_isolation_sheet.png")
