"""The postcard's corner mark (owner, 28 Nov 2026: "Keep a Postcard"): "Ochrebound · ochrebound.ibrahim-sultan.workers.dev"
set in Cormorant Garamond SemiBold Italic, iron-gall ink (#2A1B12) with a soft vellum halo so it reads on light and dark
corners, rendered once at 4x and downsampled for clean edges. Output: Resources/Menu/postcard_mark.png (premultiplied by
nothing: straight alpha), and the web copy tools/web/menu/postcard_mark.png.

    ~/.venvs/ochrebound/bin/python -I tools/art/postcard_mark.py
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path("/mnt/d/ochrebound")
FONT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Fonts/CormorantGaramond-SemiBoldItalic.otf"
OUTS = [ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Menu/postcard_mark.png", ROOT / "tools/web/menu/postcard_mark.png"]
TEXT = "Ochrebound  ·  ochrebound.ibrahim-sultan.workers.dev"
S = 4                      # supersampling
SIZE = 26                  # final cap height-ish in px at 1920 wide
INK = (0x2A, 0x1B, 0x12)
VELLUM = (0xF3, 0xE9, 0xDC)

font = ImageFont.truetype(str(FONT), SIZE * S)
l, t, r, b = font.getbbox(TEXT)
pad = 14 * S
W, H = r - l + 2 * pad, b - t + 2 * pad
# the halo: the text's shape, widened and blurred, in vellum at low alpha
mask = Image.new("L", (W, H), 0)
ImageDraw.Draw(mask).text((pad - l, pad - t), TEXT, font=font, fill=255)
halo = mask.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(6 * S))
img = Image.new("RGBA", (W, H), VELLUM + (0,))
img.putalpha(halo.point(lambda v: int(v * 0.55)))
ink = Image.new("RGBA", (W, H), INK + (0,))
ink.putalpha(mask.point(lambda v: int(v * 0.88)))
img = Image.alpha_composite(img, ink)
img = img.resize((W // S, H // S), Image.LANCZOS)
for o in OUTS:
    o.parent.mkdir(parents=True, exist_ok=True)
    img.save(o)
    print(o, img.size)
