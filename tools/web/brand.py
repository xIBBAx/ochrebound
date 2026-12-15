"""Ochrebound's type and marks (owner, 28 Nov 2026: "zero AI slop, fonts included"), built from the game's own font files:

  * menu/fonts/cormorant-600.woff2, cormorant-600i.woff2: Cormorant Garamond SemiBold and SemiBold Italic, subset to Latin
    with the real punctuation (em dash, interpunct, curly quotes, ellipsis, arrows), self-hosted so a slow or offline
    visit never flashes a system font.
  * menu/wordmark.svg and the two original display fonts come only from the
    Presshouse master in tools/fonts/build_ochrebound_display.py.
  * Raster copies for the game and the share card are made from this SVG by tools/web/brand_raster.mjs (Chromium).

    ~/.venvs/ochrebound/bin/python -I tools/web/brand.py
"""
from pathlib import Path

import runpy

from fontTools.subset import Options, Subsetter
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[2]
FONTS = ROOT / "unity/Ochrebound/Assets/Ochrebound/Fonts"
OUT = ROOT / "tools/web/menu"
TEXT_SET = ("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"
            " .,:;!?'\"()[]/&%+-=*#@_<>|~—–·’‘“”…←→↑↓›▶ éèüöä")

def subset(src: Path, dst: Path):
    f = TTFont(str(src))
    o = Options(); o.flavor = "woff2"; o.layout_features = ["kern", "liga", "onum", "lnum", "case", "smcp"]; o.name_IDs = ["*"]
    s = Subsetter(o); s.populate(text=TEXT_SET); s.subset(f)
    f.flavor = "woff2"; f.save(str(dst))
    print(dst.name, dst.stat().st_size, "bytes")


def main():
    (OUT / "fonts").mkdir(parents=True, exist_ok=True)
    subset(FONTS / "CormorantGaramond-SemiBold.otf", OUT / "fonts/cormorant-600.woff2")
    subset(FONTS / "CormorantGaramond-SemiBoldItalic.otf", OUT / "fonts/cormorant-600i.woff2")
    runpy.run_path(str(ROOT / "tools/fonts/build_ochrebound_display.py"), run_name="__main__")


if __name__ == "__main__":
    main()
