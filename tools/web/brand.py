"""Ochrebound's type and marks (owner, 28 Nov 2026: "zero AI slop, fonts included"), built from the game's own font files:

  * menu/fonts/cormorant-600.woff2, cormorant-600i.woff2: Cormorant Garamond SemiBold and SemiBold Italic, subset to Latin
    with the real punctuation (em dash, interpunct, curly quotes, ellipsis, arrows), self-hosted so a slow or offline
    visit never flashes a system font.
  * menu/wordmark.svg: the OCHREBOUND logotype. The capitals are the font's own outlines, hand-spaced (optical kerning per
    pair, not the font's metrics), given a calligraphic swell (a hairline stroke of the same ink), a fine engraved inline
    cut through the stems (as on engraved title pages), and an ink edge that bleeds a little into the paper (SVG filter:
    turbulence-displaced, softened, re-sharpened alpha). Iron-gall ink #2A1B12.
  * Raster copies for the game and the share card are made from this SVG by tools/web/brand_raster.mjs (Chromium).

    ~/.venvs/ochrebound/bin/python -I tools/web/brand.py
"""
from pathlib import Path

from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.subset import Options, Subsetter
from fontTools.ttLib import TTFont

ROOT = Path("/mnt/d/ochrebound")
FONTS = ROOT / "unity/Ochrebound/Assets/Ochrebound/Fonts"
OUT = ROOT / "tools/web/menu"
TEXT_SET = ("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"
            " .,:;!?'\"()[]/&%+-=*#@_<>|~—–·’‘“”…←→↑↓›▶ éèüöä")

# hand-set spacing for O C H R E B O U N D, in font units at 1000 upm (positive opens, negative closes): rounds against
# rounds closed up, straight stems opened a touch so the word reads with even colour
TRACK = 120
KERN = {("O", "C"): -18, ("C", "H"): 12, ("H", "R"): 6, ("R", "E"): -6, ("E", "B"): 8, ("B", "O"): -12, ("O", "U"): -10,
        ("U", "N"): 8, ("N", "D"): 6}
WORD = "OCHREBOUND"
INK = "#2A1B12"


def subset(src: Path, dst: Path):
    f = TTFont(str(src))
    o = Options(); o.flavor = "woff2"; o.layout_features = ["kern", "liga", "onum", "lnum", "case", "smcp"]; o.name_IDs = ["*"]
    s = Subsetter(o); s.populate(text=TEXT_SET); s.subset(f)
    f.flavor = "woff2"; f.save(str(dst))
    print(dst.name, dst.stat().st_size, "bytes")


def wordmark(src: Path, dst: Path):
    font = TTFont(str(src))
    gs = font.getGlyphSet(); cmap = font.getBestCmap(); upm = font["head"].unitsPerEm
    hmtx = font["hmtx"]
    paths, x = [], 0.0
    for i, ch in enumerate(WORD):
        gn = cmap[ord(ch)]
        pen = SVGPathPen(gs)
        gs[gn].draw(TransformPen(pen, (1, 0, 0, -1, x, 0)))       # y up -> SVG y down
        paths.append(pen.getCommands())
        adv = hmtx[gn][0]
        nxt = WORD[i + 1] if i + 1 < len(WORD) else None
        x += adv + (TRACK + KERN.get((ch, nxt), 0) if nxt else 0) * upm / 1000
    cap = font["OS/2"].sCapHeight or 650
    pad = 40
    w, h = x + 2 * pad, cap + 2 * pad
    d = " ".join(paths)
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="{-pad:.0f} {-cap - pad:.0f} {w:.0f} {h:.0f}" width="{w:.0f}" height="{h:.0f}" role="img" aria-label="Ochrebound">
  <title>Ochrebound</title>
  <defs>
    <!-- the ink's edge: a little bleed into the paper's tooth, then held crisp -->
    <filter id="bleed" x="-2%" y="-8%" width="104%" height="116%" color-interpolation-filters="sRGB">
      <feTurbulence type="fractalNoise" baseFrequency="0.085" numOctaves="2" seed="7" result="tooth"/>
      <feDisplacementMap in="SourceGraphic" in2="tooth" scale="3.2" xChannelSelector="R" yChannelSelector="G" result="moved"/>
      <feGaussianBlur in="moved" stdDeviation="0.9" result="soft"/>
      <feComponentTransfer in="soft"><feFuncA type="table" tableValues="0 0 0.55 0.92 1 1"/></feComponentTransfer>
    </filter>
    <!-- the engraved inline: the letters' shape, eroded, drawn back as a fine paper-coloured cut through the stems -->
    <filter id="inline" x="-2%" y="-8%" width="104%" height="116%">
      <feMorphology in="SourceAlpha" operator="erode" radius="17" result="core"/>
      <feMorphology in="core" operator="erode" radius="4.5" result="inner"/>
      <feComposite in="core" in2="inner" operator="out" result="cut"/>
      <feGaussianBlur in="cut" stdDeviation="0.6" result="cutSoft"/>
      <feFlood flood-color="#F3E9DC" flood-opacity="0.78"/>
      <feComposite in2="cutSoft" operator="in"/>
    </filter>
  </defs>
  <g filter="url(#bleed)">
    <path d="{d}" fill="{INK}" stroke="{INK}" stroke-width="7" stroke-linejoin="round"/>
  </g>
  <g filter="url(#inline)"><path d="{d}" fill="#000"/></g>
</svg>
'''
    dst.write_text(svg)
    print(dst.name, f"{w:.0f}x{h:.0f}", len(svg), "bytes")


def main():
    (OUT / "fonts").mkdir(parents=True, exist_ok=True)
    subset(FONTS / "CormorantGaramond-SemiBold.otf", OUT / "fonts/cormorant-600.woff2")
    subset(FONTS / "CormorantGaramond-SemiBoldItalic.otf", OUT / "fonts/cormorant-600i.woff2")
    wordmark(FONTS / "CormorantGaramond-SemiBold.otf", OUT / "wordmark.svg")


if __name__ == "__main__":
    main()
