"""Focused regression check for Ochrebound web shell & packaged dist (Adam's 4 fixes).

    python3 -I tools/web/site_fixes_check.py [--dist ../ochrebound-web/dist]
"""
import argparse
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dist", default="/mnt/d/ochrebound-web/dist")
    args = ap.parse_args()
    dist = Path(args.dist)
    src = (ROOT / "tools/web/webgl_living.html").read_text(encoding="utf-8")
    readme = (ROOT / "README.md").read_text(encoding="utf-8")
    llms = (ROOT / "tools/web/llms.txt").read_text(encoding="utf-8")
    errs = []

    # 1. Unified honest genre label (no "platformer", no "hand-painted")
    for name, text in [("README.md", readme), ("tools/web/llms.txt", llms), ("tools/web/webgl_living.html", src)]:
        if "painted 2.5D exploration game" not in text:
            errs.append(f"{name}: missing 'painted 2.5D exploration game'")
        if re.search(r"\bhand-painted\b", text, re.I):
            errs.append(f"{name}: still contains 'hand-painted'")
        if name != "README.md" and re.search(r"\bplatformer\b", text, re.I):
            errs.append(f"{name}: still contains 'platformer'")
    if re.search(r"\bplatformer\b", readme, re.I):
        errs.append("README.md: still contains 'platformer'")

    # 2. Options > Performance preset order + Cool laptop sync
    if "cyc([-1, 0, 1, 2, 3], opt.quality, d)" not in src:
        errs.append("webgl_living.html: Quality preset cycle order changed")
    if "T.coolLaptopLabel(opt, detected().tier)" not in src:
        errs.append("webgl_living.html: Cool laptop row does not call T.coolLaptopLabel")

    # Chapter guidance stays operable for pointer and keyboard users.
    def check_chapter(name, html):
        ch = re.search(r'<button[^>]*id="chapter"[^>]*>.*?</button>', html, re.S)
        if not ch:
            errs.append(f"{name}: missing #chapter button")
            return
        tag = ch.group(0)
        if re.search(r'\sdisabled(?:[\s=>])', tag):
            errs.append(f"{name}: #chapter still uses native disabled attribute")
        if 'aria-disabled="true"' not in tag or 'aria-label="Story Chapters, in production"' not in tag:
            errs.append(f"{name}: #chapter missing accessible state or availability")
        if '<span class="soon" aria-hidden="true">In production</span>' not in tag or ">Soon<" in tag:
            errs.append(f"{name}: #chapter missing visible 'In production' tag")
        if "Explore Wander" not in tag:
            errs.append(f"{name}: #chapter missing Wander guidance message")

    check_chapter("webgl_living.html", src)

    # 4. Single canonical menu.m4a in built dist (if dist exists)
    if dist.is_dir():
        sa_menu = dist / "StreamingAssets" / "soundtrack" / "music" / "menu.m4a"
        dup_menu = dist / "music" / "menu.m4a"
        if not sa_menu.is_file():
            errs.append(f"dist missing canonical {sa_menu}")
        if dup_menu.is_file():
            errs.append(f"dist still ships duplicate {dup_menu}")
        js_files = list((dist / "menu").glob("site.*.js"))
        js_text = "\n".join(f.read_text(encoding="utf-8") for f in js_files)
        if "music/menu.m4a" in js_text and "StreamingAssets/soundtrack/music/menu.m4a" not in js_text:
            errs.append("dist site JS still points at /music/menu.m4a instead of StreamingAssets/soundtrack/music/menu.m4a")
        if re.search(r'(?<!soundtrack/)music/menu\.m4a', js_text):
            errs.append("dist site JS still references standalone music/menu.m4a")
        if "ochreMenuMusicUrl" not in js_text:
            errs.append("dist site JS missing window.ochreMenuMusicUrl bridge")
        idx = (dist / "index.html").read_text(encoding="utf-8")
        check_chapter("dist/index.html", idx)
        if '<h1 id="mark"><svg' not in idx or 'id="inline"' not in idx:
            errs.append("dist/index.html missing the engraved inline title")
        for face in ("OchreboundDisplay", "OchreboundDisplay-Italic"):
            url = f"menu/fonts/{face}.woff2"
            if url not in idx or not (dist / url).is_file():
                errs.append(f"dist missing opening typeface {face}")
        sketch = dist / "menu/folio-sketch.webp"
        if not sketch.is_file() or not 0 < sketch.stat().st_size <= 18000:
            errs.append("dist missing opening drawing or exceeds 18 KB")
        if "painted 2.5D exploration game" not in idx:
            errs.append("dist/index.html missing unified genre label")
        if '"@type":"WebSite"' not in idx:
            errs.append("dist/index.html missing WebSite JSON-LD node")
        if "WEBGL 2 IS UNAVAILABLE" in idx or "THE PICTURE STOPPED" in idx:
            errs.append("dist/index.html raw HTML still contains fault overlay copy")
        if "painted 2.5D exploration game (Wander open now, story chapters in production)" not in idx.split('class="mg-desc"', 1)[-1].split("</p>", 1)[0]:
            errs.append("dist/index.html missing the exact visible phone-card genre and availability")
        sm = (dist / "sitemap.xml").read_text(encoding="utf-8")
        if "<lastmod>" not in sm:
            errs.append("dist/sitemap.xml missing <lastmod>")

    if errs:
        for e in errs:
            print("FAIL:", e)
        raise SystemExit(1)
    print("site_fixes_check: ALL PASSED")


if __name__ == "__main__":
    main()
