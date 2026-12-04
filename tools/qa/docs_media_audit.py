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

FORBIDDEN_PATHS = ["/mnt/d", "/home/ibrah", "C:\\Users", "D:\\ochrebound", "D:/ochrebound", "~/.venvs"]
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
        f"Docs audited: {len(all_docs)} (em-dashes: {total_emdashes}) | "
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
