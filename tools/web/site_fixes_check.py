"""Run ochre-check --root . [--dist PATH] after installing tools/web."""
import argparse
from html.parser import HTMLParser
from pathlib import Path
import re


class Chapter(HTMLParser):
    """Read the visible caption separately from the accessible label."""

    def __init__(self):
        super().__init__()
        self.buttons = []
        self.current = False
        self.text = []
        self.label = []
        self.status = []
        self.badge = False
        self.hidden = False
        self.duplicate = False

    def handle_starttag(self, name, attrs):
        fields = dict(attrs)
        if fields.get("id") == "chapter":
            self.buttons.append(fields)
            self.current = name == "button"
            self.duplicate |= len(attrs) != len(fields)
        if not self.current:
            return
        self.hidden |= "hidden" in fields or "inert" in fields
        if name == "span" and "soon" in fields.get("class", "").split():
            self.badge = fields.get("aria-hidden") == "true"

    def handle_data(self, data):
        if self.current:
            self.text.append(data)
            (self.status if self.badge else self.label).append(data)

    def handle_endtag(self, name):
        if name == "button":
            self.current = False
        if name == "span":
            self.badge = False


def chapter_errors(html):
    ch = Chapter()
    ch.feed(html)
    ch.close()
    if len(ch.buttons) != 1 or ch.duplicate:
        return ["expected one unambiguous #chapter button"]
    fields = ch.buttons[0]
    errors = []
    if ch.hidden or "disabled" in fields or fields.get("tabindex", "0") != "0":
        errors.append("#chapter is unreachable")
    if fields.get("aria-disabled") != "true" or fields.get("aria-label") != "Story Chapters, in production":
        errors.append("#chapter missing accessible state or availability")
    if " ".join("".join(ch.label).split()) != "Story Chapters":
        errors.append("#chapter missing visible title")
    if " ".join("".join(ch.status).split()) != "In production" or "Soon" in ch.text:
        errors.append("#chapter missing visible availability")
    if "Explore Wander" not in fields.get("data-note", ""):
        errors.append("#chapter missing Wander guidance message")
    return errors


def preset_errors(source):
    errors = []
    choices = re.findall(r"opt\.quality\s*=\s*cyc\(\s*\[([-\d,\s]+)\]\s*,\s*opt\.quality\s*,\s*d\s*\)", source)
    if len(choices) != 1 or [s.strip() for s in choices[0].split(",")] != ["-1", "0", "1", "2", "3"]:
        errors.append("Quality preset cycle order changed")
    if not re.search(r"T\.coolLaptopLabel\(\s*opt\s*,\s*detected\(\)\.tier\s*\)", source):
        errors.append("Cool laptop label lost its active tier")
    return errors


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", type=Path, help="Ochrebound checkout, defaults to the source tree or current directory")
    ap.add_argument("--dist", type=Path, help="Also require a complete exported site at this path")
    args = ap.parse_args()
    dist = args.dist
    if dist is not None and not dist.is_dir():
        ap.error("Export directory is missing")
    tree = Path(__file__).resolve().parents[2]
    root = args.root or (tree if (tree / "tools/web/webgl_living.html").is_file() else Path.cwd())
    src = (root / "tools/web/webgl_living.html").read_text(encoding="utf-8")
    readme = (root / "README.md").read_text(encoding="utf-8")
    llms = (root / "tools/web/llms.txt").read_text(encoding="utf-8")
    errs = []

    # 1. Unified honest genre label (no "platformer", no "hand-painted")
    for name, text in [("README.md", readme), ("tools/web/llms.txt", llms), ("tools/web/webgl_living.html", src)]:
        if "painted 2.5D exploration game" not in text:
            errs.append(f"{name}: missing 'painted 2.5D exploration game'")
        if re.search(r"\bhand-painted\b", text, re.I):
            errs.append(f"{name}: still contains 'hand-painted'")
        if re.search(r"\bplatformer\b", text, re.I):
            errs.append(f"{name}: still contains 'platformer'")

    errs.extend(f"webgl_living.html: {e}" for e in preset_errors(src) + chapter_errors(src))
    if dist is not None:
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
        errs.extend(f"dist/index.html: {e}" for e in chapter_errors(idx))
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
