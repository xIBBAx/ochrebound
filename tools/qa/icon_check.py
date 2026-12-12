"""Check the Presshouse marks on a packaged game, before deploying it.

Run with python3 -I tools/qa/icon_check.py path/to/package. Requires Pillow.
"""
from hashlib import sha256
from html.parser import HTMLParser
import json
from pathlib import Path
import sys
from urllib.parse import urlsplit
import xml.etree.ElementTree as ET
from PIL import Image


class IconLinks(HTMLParser):
    def __init__(self):
        super().__init__()
        self.icons = {}

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag == "link" and a.get("rel") in ("icon", "apple-touch-icon"):
            self.icons[a["sizes"]] = a["href"]


def check_page(root, name):
    page = IconLinks()
    page.feed((root / name).read_text(encoding="utf-8"))
    expected = {"16x16", "32x32", "any"}
    if name == "index.html":
        expected.update(["96x96", "180x180"])
    if set(page.icons) != expected:
        raise ValueError(f"{name} has unexpected favicon sizes {page.icons}")
    return page.icons


def check_sheet(root, filename, names):
    vector = root / "menu" / filename
    sheet = ET.parse(vector).getroot()
    cells = sheet.findall("{http://www.w3.org/2000/svg}path")
    if sheet.get("viewBox") != f"0 0 256 {len(names) // 4 * 64}" or [cell.get("id") for cell in cells] != names:
        raise ValueError(f"Wrong {filename} sheet or cell order")
    for i, cell in enumerate(cells):
        if not cell.get("d") or cell.get("transform") != f"translate({i % 4 * 64} {i // 4 * 64})":
            raise ValueError(f"Missing or misplaced cut: {names[i]}")
    css, = (root / "menu").glob("site.*.css")
    digest = sha256(vector.read_bytes()).hexdigest()[:10]
    if f"{filename}?v={digest}" not in css.read_text(encoding="utf-8"):
        raise ValueError(f"Menu refers to an old {filename}")


def check_menu(root):
    # Unity reads the first twelve cells from the top down. Each browser mask
    # uses the same 64-unit grid, including the smaller footer and mobile marks.
    names = "swift lock sound tuning resume ledger viewfinder letter ochrebound door quill film".split()
    links = "comma-fork link return frame gauge display pad check".split()
    check_sheet(root, "presshouse.svg", names)
    check_sheet(root, "presslinks.svg", links)
    project = Path(__file__).resolve().parents[2] / "unity/Ochrebound"
    with Image.open(project / "Assets/Ochrebound/Resources/Menu/presshouse.png") as im:
        if im.size != (384, 288) or "A" not in im.getbands():
            raise ValueError("The menu atlas must have twelve transparent 96 px cells")
        alpha = im.getchannel("A")
        for i, name in enumerate(names):
            x, y = i % 4 * 96, i // 4 * 96
            box = alpha.crop((x, y, x + 96, y + 96)).getbbox()
            if not box or min(box[:2]) < 2 or max(box[2:]) > 94:
                raise ValueError(f"Empty or bleeding menu cut: {name}")
    print(f"{len(names) + len(links)} menu cuts verified")


def check(root):
    root = Path(root)
    assets = []
    for name in ("index.html", "404.html"):
        for size, url in check_page(root, name).items():
            assets.append((size, url, name == "index.html", False))
    manifest = json.loads((root / "manifest.webmanifest").read_text(encoding="utf-8"))
    types = {(x["sizes"], x.get("purpose", "any")) for x in manifest["icons"]}
    if types != {("192x192", "any"), ("512x512", "any"), ("512x512", "maskable")}:
        raise ValueError("Expected the two app icons and a maskable version")
    for entry in manifest["icons"]:
        assets.append((entry["sizes"], entry["src"], True, entry.get("purpose") == "maskable"))
    for size, url, hashed, masked in assets:
        ref = urlsplit(url)
        path = root / ref.path.lstrip("/")
        if ref.netloc or ref.scheme or path.parent != root / "menu":
            raise ValueError(f"Expected a local icon, got {url}")
        digest = sha256(path.read_bytes()).hexdigest()[:10]
        if hashed and ref.query != "v=" + digest:
            raise ValueError(f"Stale icon in {url}")
        if size == "any":
            drawing = ET.parse(path).getroot()
            if drawing.get("viewBox") != "0 0 64 64":
                raise ValueError(f"Wrong SVG artboard in {url}")
            continue
        with Image.open(path) as im:
            if im.format != "PNG" or im.size != tuple(map(int, size.split("x"))):
                raise ValueError(f"Wrong pixel dimensions for {url}")
            rgba = im.convert("RGBA")
            if rgba.getchannel("A").getextrema() != (255, 255):
                raise ValueError(f"Transparent edge in {url}")
            colors = {pixel for count, pixel in rgba.getcolors(maxcolors=im.width * im.height)}
            if not {(42, 27, 18, 255), (154, 59, 34, 255), (243, 233, 220, 255)} <= colors:
                raise ValueError(f"Missing ink, sun or paper in {url}")
            if masked:
                # W3C appmanifest safe zone: a central circle, radius 40% of the side.
                n = im.width
                bg = rgba.getpixel((0, 0))
                radius = max(((x + .5 - n / 2)**2 + (y + .5 - n / 2)**2)**.5
                             for y in range(n) for x in range(n) if rgba.getpixel((x, y)) != bg)
                if radius > .4 * n:
                    raise ValueError(f"Clipped by an app mask at {radius / n:.2%} of the side")
                print(f"Mask radius used {radius / n:.2%}, allowed 40%")
    print(f"{len(assets)} icon references verified")
    check_menu(root)


if __name__ == "__main__":
    check(sys.argv[1])
