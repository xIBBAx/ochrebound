#!/usr/bin/env python3
"""Audit Ochrebound's documentation, showcase media, internal links, prose hygiene, and Unity .meta pairing.

    python3 -I tools/qa/docs_media_audit.py

Validates:
1. Showcase media (README.md, docs/archive/*.md, docs/media/, docs/archive/MANIFEST.json):
   - Missing or corrupt images/GIFs (via Pillow) and non-empty alt text
   - SHA-256 uniqueness, zero unreferenced files, zero Git LFS pointers, size budgets (1.5 MB still / 6.0 MB GIF)
   - Exact parity with docs/archive/MANIFEST.json
2. Relative Markdown and HTML internal links across README.md, CONTRIBUTING.md, AGENTS.md,
   .github/**/*.md, docs/**/*.md, and folder signposts
3. Anti-slop and public-readiness hygiene across all public docs:
   - Strict low em-dash budget (<= 2 per doc)
   - Zero banned AI clichés, personal machine paths, or AI vendor names
4. Unity .meta pairing across tracked files and directories under unity/Ochrebound/Assets/
5. The Ochrebound Field Guide (the Mintlify site rooted at docs/, published through docs/.mintignore):
   - Every page in docs/docs.json exists and is published by the .mintignore whitelist
   - The same anti-slop rules on every guide page, with a zero em-dash budget; vendor names and personal paths in
     its pages, scripts and styles
   - Every /media/ reference exists, every image has alt text, every internal link resolves to a page
"""
import hashlib
import json
import re
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
MEDIA_DIR = ROOT / "docs/media"
ARCHIVE_DIR = ROOT / "docs/archive"
MANIFEST_PATH = ARCHIVE_DIR / "MANIFEST.json"

MAX_STILL_BYTES = int(1.5 * 1024 * 1024)
MAX_GIF_BYTES = int(6.0 * 1024 * 1024)
MAX_EMDASHES_PER_DOC = 2

FORBIDDEN_PATHS = ["/mnt/d", "C:\\Users", "D:\\ochrebound", "D:/ochrebound", "~/.venvs"]
# Any user's home directory (/home/<name>/...), but not a project folder that happens to be called "home"
# (cinematic/home/rest_a): the character before "/home/" must not be part of a path.
PERSONAL_HOME = re.compile(r"(?<![\w./-])/home/[A-Za-z_][\w.-]*")
FORBIDDEN_VENDORS = re.compile(
    r"\b(anthropic|openai|anomaly|claude|chatgpt|gemini|seedance|tripo|mixamo|midjourney|runwayml|kling)\b",
    re.I,
)
BANNED_CLICHES = [
    (r"\bdelve\b", "delve"),
    (r"\btapestry\b", "tapestry"),
    (r"\btestament\b", "testament"),
    (r"\belevate\b", "elevate"),
    (r"\bseamless(?:ly)?\b", "seamless/seamlessly"),
    (r"\brobust\b", "robust"),
    (r"\bcomprehensive\b", "comprehensive"),
    (r"\bcutting[- ]edge\b", "cutting-edge"),
    (r"\bleverage\b", "leverage"),
    (r"\bmeticulously crafted\b", "meticulously crafted"),
    (r"\bat its core\b", "at its core"),
    (r"\bin essence\b", "in essence"),
    (r"\bserves as a\b", "serves as a"),
    (r"\bboasts\b", "boasts"),
    (r"\brich ecosystem\b", "rich ecosystem"),
    (r"\bnot just\b.{1,40}\bbut\b", "not just X, but Y"),
    (r"\bwhether you are\b", "whether you are"),
    (r"\bunlock(?:s|ing)?\s+(?:the\s+)?(?:power|potential|possibilities|your|endless)\b", "unlock cliché"),
    (r"\bempowers?\b", "empower"),
    (r"\bstreamlines?\b", "streamline"),
]

FOLDER_DOCS = [
    "README.md",
    "CONTRIBUTING.md",
    "AGENTS.md",
    "tools/README.md",
    "art/README.md",
    "art/incoming/MANIFEST.md",
    "ArtDirection/README.md",
    "captures/README.md",
    "audio/ost/README.md",
    "unity/Ochrebound/Assets/Ochrebound/README.md",
]


def sha256_file(p: Path) -> str:
    h = hashlib.sha256()
    with p.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def resolve_ref(doc: Path, ref: str) -> Path:
    clean = ref.split("#", 1)[0].split("?", 1)[0]
    return (doc.parent / clean).resolve()


def strip_code(md: str) -> str:
    """Remove fenced code blocks and inline code spans before scanning Markdown links."""
    out = re.sub(r"```[\s\S]*?```", "", md)
    out = re.sub(r"`[^`\n]+`", "", out)
    return out


def collect_public_docs() -> list[Path]:
    docs: set[Path] = set()
    for rel in FOLDER_DOCS:
        p = ROOT / rel
        if p.exists():
            docs.add(p)
    gh_dir = ROOT / ".github"
    if gh_dir.exists():
        for p in gh_dir.rglob("*.md"):
            docs.add(p)
    docs_dir = ROOT / "docs"
    if docs_dir.exists():
        for p in docs_dir.rglob("*.md"):
            if "docs/media/" not in p.relative_to(ROOT).as_posix():
                docs.add(p)
    lore_txt = ROOT / "docs/lore/OCHREBOUND_Master_Narrative.txt"
    if lore_txt.exists():
        docs.add(lore_txt)
    return sorted(docs)


def check_unity_meta_pairing(errors: list[str]) -> tuple[int, int]:
    """Verify every tracked file and folder under unity/Ochrebound/Assets/ has a paired .meta file."""
    r = subprocess.run(
        ["git", "-C", str(ROOT), "ls-files", "unity/Ochrebound/Assets/"],
        capture_output=True,
        text=True,
    )
    if r.returncode != 0:
        errors.append(f"git ls-files failed for Unity .meta check: {r.stderr.strip()}")
        return 0, 0
    tracked = set(r.stdout.splitlines())
    if not tracked:
        return 0, 0

    tracked_dirs: set[str] = set()
    for p in tracked:
        parts = p.split("/")
        for i in range(4, len(parts)):  # unity/Ochrebound/Assets/<subdir>
            tracked_dirs.add("/".join(parts[:i]))

    def unity_ignored(path_str: str) -> bool:
        name = path_str.rsplit("/", 1)[-1]
        return name.startswith(".") or name.endswith("~") or name.endswith(".tmp")

    missing = 0
    orphans = 0
    for p in sorted(tracked):
        if p.endswith(".meta"):
            target = p[:-5]
            if target not in tracked and target not in tracked_dirs:
                orphans += 1
                errors.append(f"Orphan Unity .meta file (missing target): {p}")
        elif not unity_ignored(p):
            if (p + ".meta") not in tracked:
                missing += 1
                errors.append(f"Missing Unity .meta file for tracked asset: {p}")

    for d in sorted(tracked_dirs):
        if not unity_ignored(d) and (d + ".meta") not in tracked:
            missing += 1
            errors.append(f"Missing Unity .meta file for tracked directory: {d}")

    return len(tracked), missing + orphans


GUIDE_SECTIONS = ["start", "world", "craft", "web", "contribute"]
GUIDE_EXTRA = ["index.mdx", "docs.json", "style.css", "ochre.js"]
MAX_EMDASHES_GUIDE = 0


def guide_published(rel: str, rules: list[tuple[bool, str]]) -> bool:
    """Apply docs/.mintignore (gitignore-style, last matching rule wins) to a path relative to docs/."""
    import fnmatch

    parts = rel.split("/")

    def matches(pat: str) -> bool:
        anchored = pat.startswith("/")
        body = pat.strip("/")
        if pat.endswith("/"):
            if anchored:
                return rel.startswith(body + "/")
            return body in parts[:-1]
        if anchored:
            # a pattern that matches a leading directory excludes everything inside it
            return any(fnmatch.fnmatch("/".join(parts[: i + 1]), body) for i in range(len(parts)))
        return fnmatch.fnmatch(parts[-1], body)

    ignored = False
    for negate, pat in rules:
        if matches(pat):
            ignored = not negate
    return not ignored


def audit_field_guide(errors: list[str], referenced_media: set[Path]) -> int:
    """The Field Guide: navigation, publication, prose hygiene, media references, alt text and internal links."""
    docs = ROOT / "docs"
    cfg_path = docs / "docs.json"
    if not cfg_path.exists():
        return 0
    cfg = json.loads(cfg_path.read_text(encoding="utf-8"))
    ignore_path = docs / ".mintignore"
    rules: list[tuple[bool, str]] = []
    if ignore_path.exists():
        for line in ignore_path.read_text(encoding="utf-8").splitlines():
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            rules.append((line.startswith("!"), line.lstrip("!")))
    else:
        errors.append("Field Guide: docs/.mintignore is missing, so every internal doc would be published")

    def nav_pages(node) -> list[str]:
        out = []
        if isinstance(node, dict):
            for k, v in node.items():
                if k == "pages" and isinstance(v, list):
                    for item in v:
                        out.extend([item] if isinstance(item, str) else nav_pages(item))
                else:
                    out.extend(nav_pages(v))
        elif isinstance(node, list):
            for item in node:
                out.extend(nav_pages(item))
        return out

    pages = nav_pages(cfg.get("navigation", {}))
    page_set = set(pages)
    for pg in pages:
        f = docs / f"{pg}.mdx"
        if not f.exists():
            errors.append(f"Field Guide: navigation page '{pg}' has no {pg}.mdx")
        elif rules and not guide_published(f"{pg}.mdx", rules):
            errors.append(f"Field Guide: navigation page '{pg}.mdx' is excluded by docs/.mintignore")

    files = [docs / x for x in GUIDE_EXTRA if (docs / x).exists()]
    for sec in GUIDE_SECTIONS:
        if (docs / sec).exists():
            files.extend(sorted((docs / sec).rglob("*.mdx")))
    for f in files:
        rel = f.relative_to(ROOT).as_posix()
        text = f.read_text(encoding="utf-8")
        for pat in FORBIDDEN_PATHS:
            if pat in text:
                errors.append(f"Personal path '{pat}' found in {rel}")
        for m in PERSONAL_HOME.finditer(text):
            errors.append(f"Personal path '{m.group(0)}' found in {rel}")
        for m in FORBIDDEN_VENDORS.finditer(text):
            errors.append(f"Vendor name '{m.group(0)}' found in {rel}")
        for m in re.finditer(r"""(?:["'(]|https://docs\.ochrebound\.ibrahimsultan\.com)(/media/[^"')\s]+)""", text):
            target = docs / m.group(1).lstrip("/")
            if not target.exists():
                errors.append(f"Field Guide: missing media '{m.group(1)}' referenced in {rel}")
            else:
                referenced_media.add(target.resolve())
        if f.suffix != ".mdx":
            continue
        if f.relative_to(docs).as_posix().split("/")[0] in GUIDE_SECTIONS or f.name == "index.mdx":
            slug = f.relative_to(docs).with_suffix("").as_posix()
            if slug not in page_set:
                errors.append(f"Field Guide: {rel} is not in docs.json navigation")
        em = text.count("\u2014") + text.count("&mdash;")
        if em > MAX_EMDASHES_GUIDE:
            errors.append(f"Field Guide: em-dash count ({em} > {MAX_EMDASHES_GUIDE}) in {rel}")
        for pat, label in BANNED_CLICHES:
            m = re.search(pat, text, flags=re.I)
            if m:
                errors.append(f"Banned cliché '{label}' ('{m.group(0)}') found in {rel}")
        no_code = strip_code(text)
        for m in re.finditer(r"<img\b([^>]+)>", no_code, flags=re.I | re.S):
            alt = re.search(r'\balt="([^"]*)"', m.group(1))
            if not alt or not alt.group(1).strip():
                errors.append(f"Field Guide: image without alt text in {rel}")
        for m in re.finditer(r"(?<!!)\[[^\]]+\]\((/[^)\s#]*)(#[^)\s]*)?\)|href=\"(/[^\"#]*)(#[^\"]*)?\"", no_code):
            link = (m.group(1) or m.group(3) or "").rstrip("/")
            if link.startswith("/media/") or link == "":
                continue
            if link.lstrip("/") not in page_set:
                errors.append(f"Field Guide: broken internal link '{link}' in {rel}")
    return len(files)


def main():
    errors: list[str] = []
    warnings: list[str] = []

    showcase_docs = {ROOT / "README.md"}
    if ARCHIVE_DIR.exists():
        showcase_docs.update(ARCHIVE_DIR.glob("*.md"))

    all_docs = collect_public_docs()
    referenced_media: set[Path] = set()
    total_emdashes = 0

    for doc in all_docs:
        rel_doc = doc.relative_to(ROOT).as_posix()
        text = doc.read_text(encoding="utf-8")

        # 1. Anti-slop, em-dash budget, personal path, and vendor-name checks
        em_count = text.count("—") + text.count("&mdash;")
        total_emdashes += em_count
        if em_count > MAX_EMDASHES_PER_DOC:
            errors.append(f"Em-dash count ({em_count} > {MAX_EMDASHES_PER_DOC}) in {rel_doc}")

        for pat in FORBIDDEN_PATHS:
            if pat in text:
                errors.append(f"Personal path '{pat}' found in {rel_doc}")
        for m in PERSONAL_HOME.finditer(text):
            errors.append(f"Personal path '{m.group(0)}' found in {rel_doc}")

        for m in FORBIDDEN_VENDORS.finditer(text):
            errors.append(f"Vendor name '{m.group(0)}' found in {rel_doc}")

        for pat, label in BANNED_CLICHES:
            m = re.search(pat, text, flags=re.I)
            if m:
                errors.append(f"Banned cliché '{label}' ('{m.group(0)}') found in {rel_doc}")

        # 2. Link & image checks on Markdown files
        if doc.suffix.lower() != ".md":
            continue

        is_showcase = doc in showcase_docs
        no_code = strip_code(text)

        # HTML <img ...> tags
        for m in re.finditer(r"<img\b([^>]+)>", no_code, flags=re.I | re.S):
            attrs = m.group(1)
            src_m = re.search(r'\bsrc="([^"]+)"', attrs)
            alt_m = re.search(r'\balt="([^"]*)"', attrs)
            if not src_m:
                errors.append(f"<img> missing src in {rel_doc}")
                continue
            src = src_m.group(1)
            if is_showcase and (not alt_m or not alt_m.group(1).strip()):
                errors.append(f"Missing/empty alt text for '{src}' in {rel_doc}")
            if not src.startswith(("http://", "https://")):
                target = resolve_ref(doc, src)
                if not target.exists():
                    errors.append(f"Missing image '{src}' referenced in {rel_doc}")
                elif is_showcase:
                    referenced_media.add(target)

        # Markdown images ![alt](path)
        for m in re.finditer(r"!\[([^\]]*)\]\(([^)]+)\)", no_code):
            alt, src = m.group(1), m.group(2).strip()
            if is_showcase and not alt.strip():
                errors.append(f"Missing/empty Markdown alt text for '{src}' in {rel_doc}")
            if not src.startswith(("http://", "https://")):
                target = resolve_ref(doc, src)
                if not target.exists():
                    errors.append(f"Missing Markdown image '{src}' referenced in {rel_doc}")
                elif is_showcase:
                    referenced_media.add(target)

        # HTML <a href="..."> and Markdown [text](href) internal links
        html_hrefs = re.findall(r'\bhref="([^"]+)"', no_code)
        md_hrefs = [m.group(1) for m in re.finditer(r"(?<!!)\[[^\]]+\]\(([^)\s]+)(?:\s+\"[^\"]*\")?\)", no_code)]
        for href in html_hrefs + md_hrefs:
            h = href.strip()
            if not h or h.startswith(("http://", "https://", "#", "mailto:")):
                continue
            target = resolve_ref(doc, h)
            if not target.exists():
                errors.append(f"Broken relative link '{h}' in {rel_doc}")

    # 2b. The Field Guide (Mintlify) pages, config, script and style
    guide_files = audit_field_guide(errors, referenced_media)

    # 3. Inspect every file in docs/media/
    media_files = sorted(p for p in MEDIA_DIR.rglob("*") if p.is_file()) if MEDIA_DIR.exists() else []
    by_sha: dict[str, list[str]] = defaultdict(list)
    total_bytes = 0
    for p in media_files:
        rel = p.relative_to(ROOT).as_posix()
        sz = p.stat().st_size
        total_bytes += sz

        head = p.read_bytes()[:128]
        if head.startswith(b"version https://git-lfs.github.com/spec/v1"):
            errors.append(f"Unexpected Git LFS pointer file in showcase media: {rel}")
            continue

        is_gif = p.suffix.lower() == ".gif"
        limit = MAX_GIF_BYTES if is_gif else MAX_STILL_BYTES
        if sz > limit:
            errors.append(f"Asset exceeds size limit ({sz/1024/1024:.2f} MB > {limit/1024/1024:.1f} MB): {rel}")

        if p.suffix.lower() in {".jpg", ".jpeg", ".png", ".webp", ".gif"}:
            try:
                with Image.open(p) as im:
                    im.verify()
            except Exception as e:
                errors.append(f"Corrupt media file {rel}: {e}")

        by_sha[sha256_file(p)].append(rel)
        if p.resolve() not in referenced_media:
            warnings.append(f"Unreferenced media asset: {rel}")

    for sha, paths in by_sha.items():
        if len(paths) > 1:
            errors.append(f"Duplicate media files (SHA {sha[:12]}): {', '.join(paths)}")

    # 4. Manifest consistency
    if MANIFEST_PATH.exists():
        m_text = MANIFEST_PATH.read_text(encoding="utf-8")
        for pat in FORBIDDEN_PATHS:
            if pat in m_text:
                errors.append(f"Personal path '{pat}' found in MANIFEST.json")
        for m in PERSONAL_HOME.finditer(m_text):
            errors.append(f"Personal path '{m.group(0)}' found in MANIFEST.json")
        for m in FORBIDDEN_VENDORS.finditer(m_text):
            errors.append(f"Vendor name '{m.group(0)}' found in MANIFEST.json")
        man = json.loads(m_text)
        man_paths = {a["path"] for a in man.get("assets", [])}
        disk_paths = {p.relative_to(ROOT).as_posix() for p in media_files}
        for missing_in_man in sorted(disk_paths - man_paths):
            errors.append(f"Media file missing from MANIFEST.json: {missing_in_man}")
        for extra_in_man in sorted(man_paths - disk_paths):
            errors.append(f"MANIFEST.json lists nonexistent file: {extra_in_man}")
    else:
        errors.append("Missing docs/archive/MANIFEST.json")

    # 5. Unity .meta pairing check
    unity_entries, meta_issues = check_unity_meta_pairing(errors)

    print(
        f"Docs audited: {len(all_docs)} (em-dashes: {total_emdashes}) | Field Guide files: {guide_files} | "
        f"Media files: {len(media_files)} ({total_bytes/1024/1024:.2f} MB, referenced: {len(referenced_media)}) | "
        f"Unity tracked Assets entries: {unity_entries} (meta issues: {meta_issues})"
    )
    if warnings:
        print(f"Warnings ({len(warnings)}):")
        for w in warnings:
            print(f"  WARN: {w}")
    if errors:
        print(f"Errors ({len(errors)}):")
        for e in errors:
            print(f"  FAIL: {e}")
        sys.exit(1)
    print("ALL DOCS, MEDIA, ANTI-SLOP, AND UNITY META AUDITS PASSED")


if __name__ == "__main__":
    main()
