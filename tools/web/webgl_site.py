"""Turn the Unity WebGL build into a static site any host can serve (Cloudflare Pages: 25 MiB per file).

    ~/.venvs/ochrebound/bin/python -I tools/web/webgl_site.py [--build D:/ochrebound-web/Ochrebound/Builds/WebGL] [--out D:/ochrebound-web/dist]
    npx wrangler@4 pages deploy D:/ochrebound-web/dist --project-name ochrebound --branch main

Unity's four files (loader, data, framework, code) are taken from the build folder by kind; StreamingAssets (the films) is copied as is. Files over 24 MiB are split into parts named by content
hash; the page downloads them (with a real progress bar and the browser's Cache API, so a second visit is instant),
joins them into a Blob and hands Unity a blob URL. The build is gzip with Unity's own decompression, so no special
server headers are needed.

Launch (owner, 28 Nov 2026): the page is public (share cards need the social crawlers; --private puts noindex back),
carries Open Graph / Twitter cards with absolute URLs (--site-url), a web manifest, an optional Cloudflare Web Analytics
beacon (--analytics-token; nothing is loaded without one), and _headers: hashed /Build files and ?v=-versioned page
assets immutable for a year, the page itself always revalidated, nothing marked no-transform. Every file stays under
25 MiB (Cloudflare's static-asset limit) or the build stops.
"""
import argparse
import base64
from datetime import datetime, timezone
import hashlib
import json
import re
import shutil
import struct
import sys
from pathlib import Path

PART = 24 * 1024 * 1024


def _probe(path, stream, what="packet=pts_time", n=8):
    import subprocess
    r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", stream, "-show_entries", what, "-read_intervals", f"%+#{n}",
                        "-of", "csv=p=0", str(path)], check=True, capture_output=True, text=True)
    vals = [x.split(",")[0].strip() for x in r.stdout.split()]          # side data adds trailing CSV fields
    return [float(x) for x in vals if x not in ("", "N/A")]


def _count(path, stream):
    import subprocess
    r = subprocess.run(["ffprobe", "-v", "error", "-count_packets", "-select_streams", stream, "-show_entries", "stream=nb_read_packets",
                        "-of", "csv=p=0", str(path)], check=True, capture_output=True, text=True)
    return int(r.stdout.strip())


def film_streams(film_dir: Path) -> dict:
    """The teaser for the page's own stream (29 Nov 2026, the SKIP abort fix; see feedFilm in the page). The film's video and
    audio are remuxed, untouched (-c copy), into two fragmented MP4s for Media Source Extensions; the original stays for
    browsers without MSE. Fragmenting drops the original's edit lists (the video's B-frame delay, the AAC priming frame), so
    the page puts them back as two timestamp offsets measured here: a frame or a sample lands at exactly the time it has in
    the original file. Packet counts must match, or the build stops."""
    import subprocess
    src = film_dir / "opening.mp4"
    tracks = {"v": ("v:0", ["-map", "0:v:0"]), "a": ("a:0", ["-map", "0:a:0"])}
    info = {"src": "film/opening.mp4"}
    for k, (sel, mp) in tracks.items():
        dst = film_dir / f"opening_{k}.mp4"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(src), *mp, "-c", "copy",
                        "-movflags", "+frag_keyframe+empty_moov+default_base_moof", str(dst)], check=True)
        n0, n1 = _count(src, sel), _count(dst, sel)
        if n0 != n1:
            raise SystemExit(f"the teaser's {k} track lost packets in the remux ({n0} -> {n1})")
        t0, t1 = min(_probe(src, sel)), min(_probe(dst, sel))          # earliest presentation time of the first packets
        info[k] = f"film/opening_{k}.mp4"; info[k + "s"] = dst.stat().st_size; info[k + "off"] = round(t0 - t1, 6)
        if dst.stat().st_size > 25 * 1024 * 1024:
            raise SystemExit(f"{dst.name} is over 25 MiB")
    raw = src.read_bytes()
    i = raw.find(b"avcC")
    if i < 0:
        raise SystemExit("the teaser has no avcC box (not H.264?)")
    prof, compat, level = raw[i + 5], raw[i + 6], raw[i + 7]
    info["vtype"] = f'video/mp4; codecs="avc1.{prof:02x}{compat:02x}{level:02x}"'
    aprof = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=profile", "-of", "csv=p=0", str(src)],
                           check=True, capture_output=True, text=True).stdout.strip()
    if aprof != "LC":
        raise SystemExit(f"the teaser's audio is AAC {aprof}, the page declares AAC LC")
    info["atype"] = 'audio/mp4; codecs="mp4a.40.2"'
    info["dur"] = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(src)],
                                       check=True, capture_output=True, text=True).stdout.strip())
    info["voff"], info["aoff"] = info.pop("voff"), info.pop("aoff")
    print("film streams:", json.dumps(info))
    return info


def stinger_meta(out: Path, src: Path) -> dict:
    """The five-second arrival stinger (fresh visits only): a <=5 MB H.264/AAC web master plus its first-frame poster."""
    import subprocess
    if src.stat().st_size > 5_000_000:
        raise SystemExit(f"the arrival stinger is {src.stat().st_size} bytes, over its 5 MB budget")
    probe = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=codec_type,codec_name:format=duration",
                            "-of", "json", str(src)], check=True, capture_output=True, text=True)
    info = json.loads(probe.stdout)
    kinds = {s.get("codec_type"): s.get("codec_name") for s in info.get("streams", [])}
    if kinds.get("video") != "h264" or kinds.get("audio") != "aac":
        raise SystemExit(f"the arrival stinger must carry H.264 video and AAC audio (found {kinds})")
    (out / "film").mkdir(exist_ok=True)
    shutil.copyfile(src, out / "film" / "teaser.mp4")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(src), "-frames:v", "1", "-c:v", "libwebp",
                    "-quality", "88", "-compression_level", "6", str(out / "film" / "teaser-poster.webp")], check=True)
    meta = {"src": "film/teaser.mp4", "poster": "film/teaser-poster.webp", "dur": round(float(info["format"]["duration"]), 6)}
    print("arrival stinger:", json.dumps(meta))
    return meta


def tricks_meta(out: Path):
    """The loader's acrobatics (tools/art/shadow_tricks.py writes tools/web/menu/tricks.json, its CSS and atlases, all
    content-hashed because /menu/* is cached for a year): what the page needs to load them, after checking every file is in
    the site and the CSS names every atlas. None when there are none (she runs as before)."""
    j = Path(__file__).resolve().parent / "menu/tricks.json"
    if not j.is_file():
        return None
    t = json.loads(j.read_text())
    files = [t["css"]] + [f["file"] for f in t["her"]] + [t["props"]["file"]]
    for f in files:
        if not (out / "menu" / f).is_file():
            raise SystemExit(f"tricks.json names menu/{f}, which is not in the site")
    css = (out / "menu" / t["css"]).read_text()
    for k in range(len(t["her"])):
        if f".tk{k} img" not in css:
            raise SystemExit(f"{t['css']} has no rule for her atlas {k}")
    if "tk-run" not in css or "tk-propx" not in css:
        raise SystemExit(f"{t['css']} is not the acrobatics' timeline")
    return {"css": t["css"], "her": [{"file": f["file"]} for f in t["her"]], "props": {"file": t["props"]["file"]},
            "loop_s": t["loop_s"], "runs": t["runs"]}


def check_runner_css(html: str, r: dict):
    """The page's runner CSS is written by hand; its numbers must be runner.json's (tools/art/shadow_spinner.py)."""
    w, h, n = r["frame_w"] // 2, r["frame_h"] // 2, r["frames"]
    cyc = round(r["cycle_s"] * 1000)
    need = [f".runner {{ position: relative; width: {w}px; height: {h}px;", f"width: {w * n}px; height: {h}px; background: var(--run) 0 0 / {w * n}px {h}px",
            f"animation: run {cyc}ms steps({n}) infinite", f"translate3d(-{w * n}px, 0, 0)", f"background: var(--ready) 0 0 / {w}px {h}px"]
    need += [f"animation-delay: {round((k + 1) / n * cyc)}ms" for k in r.get("toe_off", [])]
    missing = [x for x in need if x not in html]
    if r["frame_w"] % 2 or r["frame_h"] % 2:
        missing.append("even frame size")
    if missing:
        raise SystemExit("the page's runner CSS does not match tools/web/menu/runner.json: " + "; ".join(missing))


def check_font_coverage(html: str, fonts_dir: Path):
    """Every character the page can show must be in its self-hosted Cormorant (29 Nov 2026: the Options' "W · ↑" drew its
    arrows in the system serif because the subset lacked them). Visible text = the markup's text plus the script's string
    literals (labels, notes); template-literal syntax (${ } and $) is code, not text."""
    import html as htmlmod, re
    from fontTools.ttLib import TTFont
    body = re.sub(r"<style.*?</style>", "", html, flags=re.S)
    scripts = " ".join(re.findall(r"<script[^>]*>(.*?)</script>", body, flags=re.S))
    text = htmlmod.unescape(re.sub(r"<[^>]+>", " ", re.sub(r"<script.*?</script>", "", body, flags=re.S)))
    # string literals as the script means them: an escaped quote does not end a literal, and \" \\ \n \u2014 are read as
    # the characters they stand for (29 Nov 2026: the injected film-stream JSON's codecs=\"avc1...\" read as a visible "\")
    def unescape(t):
        def one(m):
            e = m.group(1)
            if e[0] == "u" and e[1:2] == "{": return chr(int(e[2:-1], 16))
            if e[0] in "ux": return chr(int(e[1:], 16))
            return {"n": "\n", "t": "\t", "r": "\r", "b": "\b", "f": "\f", "v": "\v", "0": "\0"}.get(e, e)
        return re.sub(r"\\(u\{[0-9a-fA-F]+\}|u[0-9a-fA-F]{4}|x[0-9a-fA-F]{2}|.)", one, t)
    lits = " ".join(unescape(m[1]) for m in re.findall(r"([\"'`])((?:\\.|(?!\1)[^\\\n]){1,200})\1", scripts))
    lits = re.sub(r"\$\{[^}]*\}", " ", lits)
    chars = {c for c in text + lits if ord(c) > 32 and not c.isspace()} - set("${}")
    bad = []
    for name in ("cormorant-600.woff2", "cormorant-600i.woff2"):
        cmap = TTFont(str(fonts_dir / name)).getBestCmap()
        bad += [f"{name}: U+{ord(c):04X} {c}" for c in sorted(chars) if ord(c) not in cmap]
    if bad:
        raise SystemExit("the page shows characters its own fonts lack (they would fall back to a system font): " + "; ".join(bad)
                         + " -> add them to TEXT_SET in tools/web/brand.py and rebuild the subsets")


# ---- the page keeps its own counsel (9 Dec 2026) ----
# A visitor's browser gets the page without its workings: every inline script and style minified with no comments, no
# HTML comments, and none of the source-only files that sit beside the page's art in tools/web/menu. The build stops if
# any word that would name the tools, the people or the dates behind the page is still in what ships.
ESBUILD = Path("/mnt/d/ochrebound-tools/esbuild/node_modules/.bin/esbuild")
SOURCE_ONLY = ("acrobat.js", "acrobat.json", "layers.json", "tricks.json", "runner.json", "tiers.js", "wordmark.png",
               "postcard_mark.png", "runner.png", "runner_ready.png", "swift.png", "arches.png", "arch-vector.svg", "titan_haze.png")
TELLS = ("Gemini", "ChatGPT", "Nano Banana", "Claude", "Codex", "Antigravity", "Mixamo", "Blender", "owner", " Nov 2026",
         " Dec 2026", "Oct 2026", "tools/art", "tools/web", "ArtDirection", "D:\\", "/mnt/")


def minify(src: str, loader: str) -> str:
    import subprocess
    if not ESBUILD.is_file():
        raise SystemExit(f"{ESBUILD} is missing: npm i esbuild@0.24.2 in {ESBUILD.parents[2]} (the page ships minified)")
    r = subprocess.run([str(ESBUILD), f"--loader={loader}", "--minify", "--legal-comments=none", "--charset=utf8",
                        "--log-level=error"], input=src.encode("utf-8"), capture_output=True)
    if r.returncode:
        raise SystemExit(f"the page's {loader} did not minify: {r.stderr.decode('utf-8', 'replace')[:600]}")
    return r.stdout.decode("utf-8").strip()


def seal(html: str) -> str:
    def js(m):
        attrs, body = m.group(1), m.group(2)
        if "src=" in attrs or not body.strip():
            return m.group(0)
        if "application/ld+json" in attrs:                       # data, never run: kept as compact JSON, not minified as code
            return f"<script{attrs}>{json.dumps(json.loads(body), separators=(',', ':'))}</script>"
        return f"<script{attrs}>{minify(body, 'js')}</script>"
    html = re.sub(r"<script([^>]*)>([\s\S]*?)</script>", js, html)
    html = re.sub(r"<style([^>]*)>([\s\S]*?)</style>", lambda m: f"<style{m.group(1)}>{minify(m.group(2), 'css')}</style>", html)
    parts = re.split(r"(<script[\s\S]*?</script>|<style[\s\S]*?</style>)", html)
    html = "".join(p if p.startswith(("<script", "<style")) else re.sub(r"<!--[\s\S]*?-->", "", p) for p in parts)
    left = [t for t in TELLS if t in html]
    if left:
        raise SystemExit(f"the sealed page still names {left}")
    return html


def externalize(html: str, out: Path) -> str:
    """The sealed page's stylesheet and its largest inline script become menu/site.<hash>.css and .js (11 Dec 2026): the
    HTML a visitor waits for drops from ~160 KB to a few KB, and both files are compressed at the edge and kept a year."""
    styles = re.findall(r"<style>([\s\S]*?)</style>", html)
    if len(styles) != 1:
        raise SystemExit(f"expected the page's one <style>, found {len(styles)}")
    # its url()s were written for the page at the site's root; the file lives in menu/
    def rebase(m):
        q, ref = m.group(1), m.group(2)
        return f"url({q}{ref[5:] if ref.startswith('menu/') else '../' + ref}"
    css = re.sub(r"url\((['\"]?)(?!data:|https?:|/|#)([^)'\"]+)", rebase, styles[0]).encode("utf-8")
    cname = f"menu/site.{hashlib.sha256(css).hexdigest()[:12]}.css"
    (out / cname).write_bytes(css)
    html = html.replace(f"<style>{styles[0]}</style>", f'<link rel="stylesheet" href="{cname}">', 1)
    scripts = [m for m in re.finditer(r"<script>([\s\S]*?)</script>", html)]
    main = max(scripts, key=lambda m: len(m.group(1)))
    if "ochreBootReport" not in main.group(1):
        raise SystemExit("the page's main script was not the largest inline script")
    js = main.group(1).encode("utf-8")
    jname = f"menu/site.{hashlib.sha256(js).hexdigest()[:12]}.js"
    (out / jname).write_bytes(js)
    html = html[:main.start()] + f'<script src="{jname}"></script>' + html[main.end():]
    for old in (out / "menu").glob("site.*"):
        if old.name not in (Path(cname).name, Path(jname).name):
            old.unlink()
    return html


NOT_FOUND = """<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Not found · Ochrebound</title>
<meta name="robots" content="noindex">
<link rel="icon" href="/menu/icon.svg" type="image/svg+xml" sizes="any">
<link rel="icon" href="/menu/icon-32.png" type="image/png" sizes="32x32">
<link rel="icon" href="/menu/icon-16.png" type="image/png" sizes="16x16">
<style>
@font-face { font-family: "Cormorant Garamond"; font-weight: 400; font-style: normal; font-display: swap; src: url(/menu/fonts/cormorant-600.woff2) format("woff2"); }
@font-face { font-family: "Cormorant Garamond"; font-weight: 400; font-style: italic; font-display: swap; src: url(/menu/fonts/cormorant-600i.woff2) format("woff2"); }
html, body { margin: 0; height: 100%; background: #f3e9dc; color: #2a1b12; font: 400 18px/1.5 "Cormorant Garamond"; }
main { min-height: 100%; display: grid; place-content: center; justify-items: center; gap: 18px; padding: 24px; text-align: center; }
img { width: min(420px, 80vw); height: auto; mix-blend-mode: multiply; }
h1 { margin: 0; font-size: 26px; font-weight: 400; letter-spacing: .14em; text-transform: uppercase; }
p { margin: 0; max-width: 32em; font-style: italic; color: #583f30; }
a { display: inline-flex; align-items: center; min-height: 44px; color: #9a3b22; text-underline-offset: 4px; letter-spacing: .12em; text-transform: uppercase; font-style: normal; }
a::before { content: ""; width: 1.12em; height: 1.12em; margin-right: .45em; background: currentColor;
  -webkit-mask: url("/MENU_SWIFT") 0 0 / 400% 300% no-repeat; mask: url("/MENU_SWIFT") 0 0 / 400% 300% no-repeat; }
a:focus-visible { outline: 2px solid #9a3b22; outline-offset: 3px; }
</style>
</head>
<body>
<main>
<img src="/menu/wordmark.svg" alt="" width="1100" height="96">
<h1>This page is not in the Basin</h1>
<p>The address leads nowhere in the Old Quarter. The game, the film and the Field Guide are a click away.</p>
<a href="/">Back to the title page</a>
</main>
</body>
</html>
"""


def write_favicon(out: Path) -> None:
    """Direct visits to a postcard or text file lack the page's icon links.
    Put the existing PNGs in the default ICO container without re-encoding."""
    sizes = (16, 32, 96)
    header = struct.pack("<HHH", 0, 1, len(sizes))
    entry = struct.Struct("<BBBBHHII")
    offset = len(header) + entry.size * len(sizes)
    directory, images = bytearray(), bytearray()
    for size in sizes:
        png = (out / "menu" / f"icon-{size}.png").read_bytes()
        directory.extend(entry.pack(size, size, 0, 0, 1, 32, len(png), offset + len(images)))
        images.extend(png)
    (out / "favicon.ico").write_bytes(header + directory + images)


def drop_source_only(out: Path, html: str):
    for name in SOURCE_ONLY:
        if f"menu/{name}" in html:
            raise SystemExit(f"the page loads menu/{name}, which is listed as source-only")
        f = out / "menu" / name
        if f.is_file():
            f.unlink()
    for f in (out / "menu").glob("tricks.*.css"):                # its generator's banner comment
        t = f.read_text(encoding="utf-8")
        if t.startswith("/*"):
            f.write_text(t[t.index("*/") + 2:].lstrip(), encoding="utf-8")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--build", default="/mnt/d/ochrebound-web/Ochrebound/Builds/WebGL")
    ap.add_argument("--out", default="/mnt/d/ochrebound-web/dist")
    ap.add_argument("--template", default="webgl_index.html")
    ap.add_argument("--film", default=None, help="the opening film (mp4), loaded only when the visitor opens it")
    ap.add_argument("--teaser", default=None, help="the five-second arrival stinger (mp4 with AAC audio; <= 5 MB)")
    ap.add_argument("--title", default=None, help="the title backdrop image (any format; written as title.webp)")
    ap.add_argument("--music", default=None, help="the lo-fi track the page plays under the film (encoded to AAC)")
    ap.add_argument("--menu-music", default=None, help="the title page's theme (audio/ost, approved 28 Nov 2026; encoded to AAC)")
    ap.add_argument("--no-streaming", action="store_true", help="leave StreamingAssets out (a build that plays no films from it)")
    ap.add_argument("--streaming-dirs", default="", help="only these StreamingAssets folders (comma list), e.g. giants")
    ap.add_argument("--site-url", default="https://ochrebound.ibrahimsultan.com/", help="the public address (share cards need absolute URLs)")
    ap.add_argument("--analytics-token", default="", help="Cloudflare Web Analytics site token (the beacon is added only with one)")
    ap.add_argument("--programs", default=None, help="the shader programs of this very build (tools/web/programs_record.cjs): the page links them while it downloads")
    ap.add_argument("--private", action="store_true", help="an unlisted preview: noindex, robots Disallow")
    a = ap.parse_args()
    build, out = Path(a.build), Path(a.out)
    names = {}
    kinds = {"loaderUrl": ".loader.js", "dataUrl": ".data", "frameworkUrl": ".framework.js", "codeUrl": ".wasm"}
    for f in sorted((build / "Build").iterdir()):
        for key, mark in kinds.items():
            if mark in f.name and (key != "loaderUrl" or f.name.endswith(".loader.js")):
                names[key] = f.name
    missing = [k for k in kinds if k not in names]
    if missing:
        raise SystemExit(f"build is missing {missing}")
    if out.exists():
        shutil.rmtree(out)
    (out / "Build").mkdir(parents=True)
    # The build as the browser takes it (4 Dec 2026, measured on Cloudflare Workers static assets): the edge encodes every
    # response of a compressible type itself (zstd for Chrome, brotli otherwise) and double-encodes any file that was already
    # compressed, whatever Content-Encoding _headers sets (no-transform included). So the engine's code (application/wasm,
    # in parts under the host's 25 MiB per file, each a .wasm so it keeps that type) and its framework (javascript) go up
    # RAW and the edge compresses them; the browser decodes them natively and the page compiles the code with
    # WebAssembly.compileStreaming. The data (~96 % BC7, which nothing compresses; served as application/octet-stream,
    # which the edge leaves alone) goes up as one gzip stream (level 9, no timestamp: the same build gives the same parts)
    # cut into parts, which the page inflates with the browser's own DecompressionStream. Unity's output is read whatever
    # its compression (none, gzip/.unityweb or brotli).
    import gzip as gz

    def raw_bytes(src: Path) -> bytes:
        b = src.read_bytes()
        if b[:2] == b"\x1f\x8b":
            return gz.decompress(b)
        if src.name.endswith(".br"):
            import brotli
            return brotli.decompress(b)
        return b

    def bare(fn: str) -> str:
        for suf in (".unityweb", ".gz", ".br"):
            if fn.endswith(suf):
                fn = fn[: -len(suf)]
        return fn

    manifest = {}
    for key, fn in names.items():
        raw, base = raw_bytes(build / "Build" / fn), bare(fn)
        if key == "dataUrl":
            # cut where its content says so (street_data.py), every piece packed by itself and named by what it holds: a
            # visitor who has been here before fetches only the pieces a new build changed
            sys.path.insert(0, str(Path(__file__).resolve().parent))
            import street_data
            from concurrent.futures import ThreadPoolExecutor
            source, whole = build / "Build" / fn, out / "Build" / "street.whole"
            if source.stat().st_size != len(raw):
                raise SystemExit(f"{fn} is packed already: build with compressionFormat Disabled")
            del raw
            must, may = street_data.repack(source, whole)

            def piece(at):
                with whole.open("rb") as f:
                    f.seek(at[0])
                    chunk = gz.compress(f.read(at[1] - at[0]), compresslevel=9, mtime=0)
                if len(chunk) > PART:
                    raise SystemExit("a piece of the game's data is over the host's limit")
                pn = f"street.{hashlib.sha256(chunk).hexdigest()[:12]}.part"
                (out / "Build" / pn).write_bytes(chunk)
                return {"url": "Build/" + pn, "size": len(chunk)}

            with ThreadPoolExecutor(8) as many:
                parts = list(many.map(piece, street_data.parts(whole.stat().st_size, must, may)))
            size = sum(p["size"] for p in parts)
            manifest[key] = {"each": True, "parts": parts, "size": size, "raw": whole.stat().st_size}
            print(f"data: {source.stat().st_size / 2**20:.1f} MB -> {size / 2**20:.1f} MB in {len(parts)} pieces")
            whole.unlink()
        elif key == "codeUrl" and len(raw) > PART:
            parts = []
            n = -(-len(raw) // PART)
            step = -(-len(raw) // n)
            for i in range(n):
                chunk = raw[i * step:(i + 1) * step]
                pn = f"{base[:-len('.wasm')]}.{i}.{hashlib.sha256(chunk).hexdigest()[:12]}.wasm"
                (out / "Build" / pn).write_bytes(chunk)
                parts.append({"url": "Build/" + pn, "size": len(chunk)})
            manifest[key] = {"parts": parts, "size": len(raw)}
            print(f"code: {len(raw) / 2**20:.1f} MB raw in {n} parts (the edge compresses them)")
        else:
            if len(raw) > PART:
                raise SystemExit(f"{base} is {len(raw)} bytes raw, over the host's limit, and is not split")
            (out / "Build" / base).write_bytes(raw)
            manifest[key] = {"url": "Build/" + base, "size": len(raw)}
    # the build's own name (the page's Cache Storage is one cache per build, and evicts the others)
    manifest["build"] = hashlib.sha256(json.dumps({k: v for k, v in manifest.items()}, sort_keys=True).encode()).hexdigest()[:12]
    if a.programs:
        # recorded from a package of the same build; a list of another build would only be work for nothing
        listed = json.loads(Path(a.programs).read_text(encoding="utf-8"))
        if listed["build"] != manifest["build"]:
            raise SystemExit(f"{a.programs} was recorded from build {listed['build']}, this is {manifest['build']}")
        body = json.dumps({"extensions": listed["extensions"], "programs": listed["programs"]}, separators=(",", ":")).encode()
        name = f"programs.{hashlib.sha256(body).hexdigest()[:12]}.json"
        (out / "Build" / name).write_bytes(body)
        manifest["programsUrl"] = {"url": "Build/" + name, "size": len(body)}
        print(f"programs: {len(listed['programs'])} linked ahead, {len(body) / 1024:.0f} KB raw")
    # the films stream from StreamingAssets (VideoPlayer URLs), never through the bundle; each stays under the host's limit
    sa = build / ("StreamingAssets" if not a.no_streaming else "__none__")
    world = sa / "menuworld"
    if world.is_dir():
        # the world the title turns to: the page fetches it with the street, under the very addresses the engine asks for
        # (MenuWorldPaint.cs). Their one stamp is made as MenuWorldBuilder.Stamp makes it, from the files as they are
        cs = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Runtime/Game/Menu/World/MenuWorldPaint.cs"
        paints = [n + ".paint" for n in re.findall(r'"(\w+)"', re.search(r"Names = \{([^}]*)\}", cs.read_text(encoding="utf-8")).group(1))]
        order = paints + ["standing.shape"]
        stamp = hashlib.sha256(b"".join(hashlib.sha256((world / n).read_bytes()).digest() for n in order)).hexdigest()[:12]
        files = [{"url": f"StreamingAssets/menuworld/{n}?v={stamp}", "size": (world / n).stat().st_size} for n in order]
        manifest["world"] = {"files": files, "size": sum(f["size"] for f in files)}
        print(f"the turning world: {len(files)} pictures, {manifest['world']['size'] / 2**20:.1f} MB, stamp {stamp}")
    giants, home_films, night_films = [], [], []
    ambience = {}
    if sa.is_dir():
        for f in sorted(sa.rglob("*")):
            if f.is_file() and f.suffix != ".meta":
                # the Sound Folio's pictures, the foley and the world round the title always ship: the game fetches them
                # itself, and a list that forgot them would leave jackets, steps or the turned view missing with nothing said
                if a.streaming_dirs and f.relative_to(sa).parts[0] not in a.streaming_dirs.split(",") + ["soundtrack", "foley", "menuworld"]:
                    continue
                if f.stat().st_size > 25 * 1024 * 1024:
                    raise SystemExit(f"{f.name} is over 25 MiB; a host like Pages would refuse it")
                dst = out / "StreamingAssets" / f.relative_to(sa)
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy(f, dst)
                rel = f.relative_to(sa).as_posix()
                if f.suffix == ".mp4" and (f.name.startswith("night_") or f.name.split("_", 1)[-1].startswith("night_")):
                    # Night of the Basin (5 Dec 2026): the night's giant loops and room films are fetched last, at low
                    # priority, after the street is up and the day's room films are in; never with the day's giants
                    # before the engine starts. Until one is here, its player streams it from StreamingAssets
                    night_films.append({"file": rel, "url": "StreamingAssets/" + rel + "?v=" + hashlib.sha256(f.read_bytes()).hexdigest()[:12],
                                        "size": f.stat().st_size})
                    continue
                if rel.startswith("giants/") and f.suffix == ".mp4":
                    # the page holds every giant clip in memory before the game starts (25 Nov 2026): the players read
                    # blob URLs, never the network; the hash in the query makes a new deploy's clip a new fetch
                    giants.append({"file": rel, "url": "StreamingAssets/" + rel + "?v=" + hashlib.sha256(f.read_bytes()).hexdigest()[:12],
                                   "size": f.stat().st_size})
                if rel.startswith("ambience/") and f.suffix == ".m4a":
                    # the street's place beds (9 Dec 2026): the engine's soundscape fetches each the first time it plays
                    ambience[f.stem] = "StreamingAssets/" + rel + "?v=" + hashlib.sha256(f.read_bytes()).hexdigest()[:12]
                if rel.startswith("home/") and f.suffix == ".mp4":
                    # the children's room (HomeFilm.cs): fetched after the street is up, never before it
                    home_films.append({"file": rel, "url": "StreamingAssets/" + rel + "?v=" + hashlib.sha256(f.read_bytes()).hexdigest()[:12],
                                       "size": f.stat().st_size})
    tpl = (Path(__file__).parent / a.template).read_text()
    if a.template == "webgl_living.html":
        here = Path(__file__).resolve().parent
        tpl = tpl.replace("/*TITLE_CSS*/", (here / "title.css").read_text())
        tpl = tpl.replace("/*TITLE_JS*/", (here / "title.js").read_text())
        tpl = tpl.replace("/*TURN_JS*/", (here / "turn.js").read_text())
        tpl = tpl.replace("/*PROGRAMS_JS*/", (here / "programs.js").read_text())
        tpl = tpl.replace("/*TITLE_GRID*/", (here / "title-grid.js").read_text())
        tpl = tpl.replace("/*FILM_JS*/", (here / "film.js").read_text())
        tpl = tpl.replace("/*SFX_JS*/", (here / "sfx.js").read_text())
        tpl = tpl.replace("<!--PRESSHOUSE_WORDMARK-->", (here / "menu/wordmark.svg").read_text())
        tpl = tpl.replace("<!--PRESSHOUSE_JAMB-->", (here / "presshouse-jamb.svg").read_text())
        for slot, name in (("SEAL", "basin-seal"), ("WANDER", "wander")):
            svg = (here / f"marks/ob-{name}.svg").read_text().strip()
            tpl = tpl.replace(f"<!--PRESSHOUSE_{slot}-->", svg.replace(
                "<svg ", '<svg class="press-cut" aria-hidden="true" focusable="false" ', 1))

        # A first visit to Options can be offline. Keep the original masks inside
        # the hashed stylesheet, including the short-lived listening state.
        def inline_cut(match):
            payload = base64.b64encode((here / match[1]).read_bytes()).decode("ascii")
            return f'url("data:image/svg+xml;base64,{payload}")'

        tpl = re.sub(r'url\("(marks/ob-[a-z-]+\.svg)"\)', inline_cut, tpl)
    film = poster = stinger = None
    if a.film and Path(a.film).exists():
        if Path(a.film).stat().st_size > 25 * 1024 * 1024:
            raise SystemExit("the film is over 25 MiB")
        (out / "film").mkdir(exist_ok=True); shutil.copy(a.film, out / "film" / "opening.mp4")
        film = film_streams(out / "film")
        # its first frame as the poster: what the Play click shows at once while the film starts (25 Nov 2026)
        import subprocess
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(out / "film" / "opening.mp4"), "-frames:v", "1",
                        "-c:v", "libwebp", "-quality", "88", str(out / "film" / "poster.webp")], check=True)
        poster = "film/poster.webp"
    if a.teaser and Path(a.teaser).exists():
        stinger = stinger_meta(out, Path(a.teaser))
    if a.title:
        from PIL import Image
        im = Image.open(a.title).convert("RGB"); im.thumbnail((2560, 1440)); im.save(out / "title.webp", "WEBP", quality=86, method=6)
    music = None
    if a.music:
        import subprocess
        (out / "music").mkdir(exist_ok=True)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", a.music, "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart",
                        str(out / "music" / "lofi.m4a")], check=True)
        music = "music/lofi.m4a"
    menu_music = None
    sa_menu_music = out / "StreamingAssets" / "soundtrack" / "music" / "menu.m4a"
    if sa_menu_music.is_file():
        # Reuse the canonical StreamingAssets copy so the web shell and Unity Sound Folio share one cached URL
        # instead of shipping and downloading a second copy at /music/menu.m4a.
        menu_music = "StreamingAssets/soundtrack/music/menu.m4a?v=" + hashlib.sha256(sa_menu_music.read_bytes()).hexdigest()[:10]
    elif a.menu_music:
        import subprocess
        (out / "music").mkdir(exist_ok=True)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", a.menu_music, "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart",
                        str(out / "music" / "menu.m4a")], check=True)
        menu_music = "music/menu.m4a"
    # the page's own scripts and art (28 Nov 2026): the hardware probe's GPU benchmark tables (detect-gpu, served from here,
    # never from a CDN), the Folio, the fonts, the wordmark and the share card
    for old in list((out / "menu").glob("trick_*.png")) + list((out / "menu").glob("tricks.*.css")) if (out / "menu").is_dir() else []:
        old.unlink()                                            # an earlier build's acrobatics (their names carry their hash)
    for sub in ("vendor", "menu"):
        src_dir = Path(__file__).resolve().parent / sub
        if src_dir.is_dir():
            shutil.copytree(src_dir, out / sub, dirs_exist_ok=True)
    # the first visit's download, as the title says it (11 Dec 2026): the data parts as sent, the engine's code and framework
    # as the edge compresses them (brotli, measured here), and the giants' films the page holds before the street starts
    import brotli
    sent = sum(f["size"] for f in manifest["dataUrl"].get("parts", [manifest["dataUrl"]]))
    for key in ("codeUrl", "frameworkUrl", "loaderUrl"):
        v = manifest[key]
        raw = b"".join((out / x["url"]).read_bytes() for x in v.get("parts", [v]))
        sent += len(brotli.compress(raw, quality=5))
    sent += sum(g["size"] for g in giants)
    dl_mb = int(round(sent / 1e6 / 10.0) * 10)
    print(f"first visit: about {dl_mb} MB")
    # the title drawing at three widths (11 Dec 2026): a 1280 or 1366 laptop takes ~0.3 MB, not the 1.5 MB master
    from PIL import Image as _Image
    with _Image.open(out / "menu" / "folio.webp") as _f:
        for w in (1280, 1920):
            _f.convert("RGB").resize((w, round(_f.height * w / _f.width)), _Image.LANCZOS).save(out / "menu" / f"folio-{w}.webp", "WEBP", quality=84, method=6)
    if a.template == "webgl_living.html":
        # Reuse the existing engraved plate. Keep the opening impression small
        # even when the drawing changes. The large versions remain for the film.
        import subprocess
        drawing = out / "menu/folio-sketch.webp"
        for quality in (12, 10, 8, 6, 4):
            subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-y", "-i", str(out / "menu/folio-1280.webp"),
                            "-vf", "scale=850:-2", "-map_metadata", "-1", "-frames:v", "1", "-c:v", "libwebp",
                            "-compression_level", "6", "-q:v", str(quality), str(drawing)], check=True)
            if drawing.stat().st_size <= 18000:
                break
        else:
            raise SystemExit("Opening drawing exceeds 18 KB")
    site = a.site_url if a.site_url.endswith("/") else a.site_url + "/"
    html = (tpl.replace("/*MANIFEST*/null", json.dumps(manifest)).replace("/*FILM*/null", json.dumps(film)).replace("/*POSTER*/null", json.dumps(poster)).replace("/*STINGER*/null", json.dumps(stinger))
               .replace("/*GIANTS*/null", json.dumps(giants)).replace("/*AMBIENCE*/null", json.dumps(ambience or None)).replace("/*HOMEFILMS*/null", json.dumps(home_films)).replace("/*NIGHTFILMS*/null", json.dumps(night_films)).replace("/*MUSIC*/null", json.dumps(music)).replace("/*MENUMUSIC*/null", json.dumps(menu_music))
               .replace("/*SITEURL*/", site).replace("/*DLMB*/0", str(dl_mb)).replace("/*TRICKS*/null", json.dumps(tricks_meta(out))))
    # Frame 0 (28 Nov 2026): nothing the first paint waits for may be a request. The tier rules (1.7 KB) are inlined in place
    # of their render-blocking <script src>, and the runner's two drawings (13 KB) are data URIs in the page's own CSS
    here = Path(__file__).resolve().parent
    tiers_tag = '<script src="menu/tiers.js"></script>'
    if tiers_tag not in html:
        raise SystemExit("the page no longer loads menu/tiers.js as expected (Frame-0 inlining)")
    html = html.replace(tiers_tag, "<script>\n" + (here / "menu/tiers.js").read_text() + "\n</script>")
    check_runner_css(html, json.loads((here / "menu/runner.json").read_text()))
    check_font_coverage(html, here / "menu/fonts")
    # the phone edition's script writes its own labels (19 Dec 2026). Its nested template literals defeat the literal reader
    # above, so every character beyond ASCII in the file (the ones a subset can lack: the middle dot, curly quotes) is
    # looked up directly; its ASCII text is the same alphabet the page already passes with
    from fontTools.ttLib import TTFont
    need = {c for c in (here / "menu/mobile.js").read_text(encoding="utf-8") if ord(c) > 126}
    for name in ("cormorant-600.woff2", "cormorant-600i.woff2"):
        cmap = TTFont(str(here / "menu/fonts" / name)).getBestCmap()
        lack = sorted(c for c in need if ord(c) not in cmap)
        if lack:
            raise SystemExit(f"menu/mobile.js shows characters {name} lacks: " + " ".join(f"U+{ord(c):04X}" for c in lack))
    for var, f in (("--run", "runner.png"), ("--ready", "runner_ready.png"), ("--swift", "swift.png"),
                   ("--arches", "arch-vector.svg"), ("--titan", "titan_haze.png")):            # the loader's running scene (3 Dec 2026)
        decl = f'{var}: url("menu/{f}")'
        if decl not in html:
            raise SystemExit(f"the page no longer declares {decl} (Frame-0 inlining)")
        mime = "image/svg+xml" if f.endswith(".svg") else "image/png"
        html = html.replace(decl, f'{var}: url("data:{mime};base64,{base64.b64encode((here / "menu" / f).read_bytes()).decode()}")')
    # The Options sheet can first open after the player has gone offline.
    if "--press-links:" in html:
        links = '--press-links: url("menu/presslinks.svg")'
        if html.count(links) != 1:
            raise SystemExit("the Options glyph sheet must be declared once")
        payload = base64.b64encode((here / "menu/presslinks.svg").read_bytes()).decode("ascii")
        html = html.replace(links, f'--press-links: url("data:image/svg+xml;base64,{payload}")')
    if "/*OFFLINE_MARKS*/null" in html:
        # Reuse the exact installed marks without waiting for a network cache.
        marks = {}
        for size, mime, filename in (("any", "svg+xml", "icon.svg"), ("180x180", "png", "apple-touch-icon.png")):
            payload = base64.b64encode((out / "menu" / filename).read_bytes()).decode("ascii")
            marks[size] = f"data:image/{mime};base64,{payload}"
        html = html.replace("/*OFFLINE_MARKS*/null", json.dumps(marks))
    # every page asset gets its content hash in the query, so a year-long immutable cache is safe across deploys
    def version(m):
        rel = m.group(2)
        f = out / rel
        if not f.is_file():
            return m.group(0)
        return f"{m.group(1)}{rel}?v={hashlib.sha256(f.read_bytes()).hexdigest()[:10]}"
    html = re.sub(r'(["(=])((?:menu|vendor|film|music)/[A-Za-z0-9_./-]+\.(?:webp|png|jpg|svg|woff2|js|mjs|css|m4a|mp4|ogg))(?![?\w])', version, html)
    beacon = ""
    if a.analytics_token:
        beacon = ('<script defer src="https://static.cloudflareinsights.com/beacon.min.js" '
                  f'data-cf-beacon=\'{json.dumps({"token": a.analytics_token})}\'></script>')
    html = html.replace("<!--CFBEACON-->", beacon)
    if a.private:
        html = html.replace('<meta charset="utf-8">', '<meta charset="utf-8">\n<meta name="robots" content="noindex, nofollow">', 1)
    html = seal(html)
    # the phone edition (19 Dec 2026): small stills of the two film posters for Films & Art, then every phone still by its
    # content hash (menu/* and film/* are cached for a year), handed to menu/mobile.js and written into the page's srcsets
    mx_art = {}
    for name in ("poster", "teaser-poster"):
        src = out / "film" / f"{name}.webp"
        if src.is_file():
            with _Image.open(src) as im:
                im.convert("RGB").resize((640, round(im.height * 640 / im.width)), _Image.LANCZOS).save(
                    out / "film" / f"{name}-640.webp", "WEBP", quality=78, method=6)
    for f in sorted(list((out / "menu" / "m").glob("*.webp")) + list((out / "film").glob("*-640.webp"))):
        rel = f.relative_to(out).as_posix()
        mx_art[rel] = f"{rel}?v={hashlib.sha256(f.read_bytes()).hexdigest()[:10]}"
    if not any(k.startswith("menu/m/basin-day-") for k in mx_art):
        raise SystemExit("menu/m/ has no phone stills: run tools/web/mobile_art.py")
    html = re.sub(r'(?<![\w/?])(menu/m/[A-Za-z0-9_.-]+\.webp|film/[A-Za-z0-9_.-]+-640\.webp)(?![?\w])', lambda m: mx_art.get(m.group(1), m.group(1)), html)
    for rel, loader in (("menu/mobile.css", "css"), ("menu/mobile.js", "js"), ("menu/ui-sfx.js", "js")):
        mf = out / rel
        if mf.is_file():
            body = mf.read_text(encoding="utf-8")
            if rel == "menu/ui-sfx.js":
                ui_dir = out / "menu" / "ui-sfx"
                if ui_dir.is_dir():
                    urls = {
                        p.stem: f"menu/ui-sfx/{p.name}?v={hashlib.sha256(p.read_bytes()).hexdigest()[:10]}"
                        for p in sorted(ui_dir.glob("*.m4a"))
                    }
                    body = f"window.__ochreUiSfxUrls={json.dumps(urls, separators=(',', ':'))};\n" + body
            if rel == "menu/mobile.js":
                body = f"window.__mxArt={json.dumps(mx_art, separators=(',', ':'))};\n" + body
            mf.write_text(minify(body, loader), encoding="utf-8", newline="\n")
    html = re.sub(r'(menu/(?:mobile\.(?:css|js)|ui-sfx\.js))\?v=[a-f0-9]+',
                  lambda m: f"{m.group(1)}?v={hashlib.sha256((out / m.group(1)).read_bytes()).hexdigest()[:10]}",
                  html)
    html = externalize(html, out)
    drop_source_only(out, html)
    (out / "index.html").write_text(html, encoding="utf-8", newline="\n")
    inline_hashes = [
        f"'sha256-{base64.b64encode(hashlib.sha256(body.encode('utf-8')).digest()).decode('ascii')}'"
        for attrs, body in re.findall(r"<script(?![^>]*\bsrc=)([^>]*)>([\s\S]*?)</script>", html)
        if body.strip() and "ld+json" not in attrs
    ]
    # the zone's Web Analytics may add its beacon to the page now the page can be transformed (compressed): it is allowed by
    # name, so it never shows a CSP error
    script_src = ["'self'", "'wasm-unsafe-eval'", "blob:"] + inline_hashes + ["https://static.cloudflareinsights.com"]
    connect_src = ["'self'", "blob:", "data:", "https://cloudflareinsights.com"]
    csp = "; ".join([
        "default-src 'self'",
        "script-src " + " ".join(script_src),
        "style-src 'self' 'unsafe-inline'",
        "img-src 'self' data: blob:",
        "font-src 'self' data:",
        "media-src 'self' blob: data:",
        "connect-src " + " ".join(connect_src),
        "worker-src 'self' blob:",
        "child-src 'self' blob:",
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'none'",
        "upgrade-insecure-requests",
    ])
    vq = lambda rel: f"{rel}?v={hashlib.sha256((out / rel).read_bytes()).hexdigest()[:10]}"
    write_favicon(out)
    (out / "manifest.webmanifest").write_text(json.dumps({
        "name": "Ochrebound", "short_name": "Ochrebound", "start_url": "./", "display": "fullscreen", "orientation": "landscape",
        "background_color": "#120c09", "theme_color": "#f3e9dc", "description": "Walk the sunlit quarter of the Ochre Basin beneath the Giants.",
        # Content hashes keep the Presshouse marks current during the one-year menu cache.
        # The maskable edition holds the complete O inside the platform's central safe circle.
        "icons": [{"src": vq("menu/icon-192.png"), "sizes": "192x192", "type": "image/png"},
                  {"src": vq("menu/icon-512.png"), "sizes": "512x512", "type": "image/png"},
                  {"src": vq("menu/icon-maskable-512.png"), "sizes": "512x512", "type": "image/png", "purpose": "maskable"}]}, indent=1))
    (out / "robots.txt").write_text("User-agent: *\nDisallow: /\n" if a.private else f"User-agent: *\nAllow: /\n\nSitemap: {site}sitemap.xml\n")
    if not a.private:
        (out / "llms.txt").write_text((Path(__file__).parent / "llms.txt").read_text(encoding="utf-8"), encoding="utf-8")
        for key in Path(__file__).parent.glob("[0-9a-f]" * 32 + ".txt"):   # IndexNow ownership key
            shutil.copyfile(key, out / key.name)
        lastmod = datetime.now(timezone.utc).strftime("%Y-%m-%d")
        (out / "sitemap.xml").write_text(f'<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:image="http://www.google.com/schemas/sitemap-image/1.1"><url><loc>{site}</loc><lastmod>{lastmod}</lastmod><image:image><image:loc>{site}menu/og-card.jpg</image:loc></image:image><image:image><image:loc>{site}title.webp</image:loc></image:image></url></urlset>\n')
    hdr = [
        "/*",
        f"  Content-Security-Policy: {csp}",
        "  X-Content-Type-Options: nosniff",
        "  X-Frame-Options: DENY",
        "  Referrer-Policy: strict-origin-when-cross-origin",
        "  Strict-Transport-Security: max-age=31536000; includeSubDomains",
        "  Permissions-Policy: camera=(), microphone=(), geolocation=(), payment=(), usb=(), serial=(), hid=(), midi=(), browsing-topics=(), gamepad=(self), fullscreen=(self)",
    ]
    if a.private:
        hdr.append("  X-Robots-Tag: noindex")
    # no-transform on the page itself (9 Dec 2026): the edge began injecting its analytics beacon into the HTML, which the
    # CSP then blocks with a console error; a response that forbids transformation is left exactly as written
    # the page itself revalidates on every visit and is compressed by the edge (11 Dec 2026: no-transform had kept the
    # 158 KB page uncompressed)
    hdr += ["/", "  Cache-Control: public, max-age=0, must-revalidate", "/index.html", "  Cache-Control: public, max-age=0, must-revalidate",
            "/Build/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/menu/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/vendor/*", "  Cache-Control: public, max-age=86400",            # imported by path (unversioned): a day
            "/film/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/music/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/StreamingAssets/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/manifest.webmanifest", "  Cache-Control: public, max-age=3600"]
    (out / "_headers").write_text("\n".join(hdr) + "\n", encoding="utf-8", newline="\n")
    # wrangler deploys from this folder and keeps its own cache in it (.wrangler/cache/wrangler-account.json: the account's
    # id and name) plus a temp folder while it deploys; without this list both were served as public files (found 3 Dec 2026)
    failure = NOT_FOUND.replace("MENU_SWIFT", vq("menu/presshouse.svg"))
    (out / "404.html").write_text(failure, encoding="utf-8", newline="\n")
    (out / ".assetsignore").write_text(".wrangler\n.assetsignore\nwrangler.jsonc\nwrangler.toml\n", encoding="utf-8", newline="\n")
    if (out / "StreamingAssets" / "soundtrack" / "music" / "menu.m4a").is_file() and (out / "music" / "menu.m4a").is_file():
        raise SystemExit("duplicate menu.m4a in dist: ship StreamingAssets/soundtrack/music/menu.m4a only")
    over = [f for f in out.rglob("*") if f.is_file() and f.stat().st_size >= 25 * 1024 * 1024]
    if over:
        raise SystemExit(f"over 25 MiB: {[str(f) for f in over]}")
    total = sum(f.stat().st_size for f in out.rglob("*") if f.is_file())
    big = max(f.stat().st_size for f in out.rglob("*") if f.is_file())
    print(json.dumps({k: (v.get("size"), len(v.get("parts", [])) or 1) if isinstance(v, dict) else v for k, v in manifest.items()}))
    print(f"site: {sum(1 for f in out.rglob('*') if f.is_file())} files, {total / 1e6:.1f} MB, largest {big / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
