"""Anti-slop audit of every word a player can read (no captures: the strings themselves).

    ~/.venvs/ochrebound/bin/python -I tools/qa/copy_audit.py

Collects the player-facing text: string literals in the game's C# that read as prose, every TextMeshPro text saved in
the scenes, and the place data. Fails on placeholders (TODO, lorem, TBD...), stock marketing words that make game copy
sound generated (embark, unleash, seamless, immersive, delve, epic adventure...), shouting (!!, ALL CAPS sentences) and
exact duplicates said by different things; reports every line so a person can read the whole script in one place.
"""
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
U = ROOT / "unity/Ochrebound/Assets/Ochrebound"
PLACEHOLDER = re.compile(r"\b(todo|fixme|tbd|lorem|ipsum|placeholder|xxx|foo|bar baz|sample text)\b", re.I)
SLOP = re.compile(r"\b(embark|unleash|seamless(ly)?|immersive|delve|elevate|unlock your|epic adventure|journey awaits|"
                  r"breathtaking|stunning|magical|revolutionary|game-?changer|next-?level|dive in|get ready)\b", re.I)
# Small-caps folio/ledger headings and deliberately shared UI strings (attribution, postcard fallback, overlook cue).
HEADING_SOURCES = {"code:FieldLedger.cs", "code:PlaceLedger.cs", "code:StreetInspections.cs", "code:StreetInspections.SmoothPages.cs", "code:MenuRoot.cs", "code:OptionsLedger.cs",
                   "code:StreetInspections.Story.cs", "code:StreetInspections.Saba.cs", "code:StreetInspections.Noor.cs",
                   "code:ListeningDesk.cs", "code:ListeningDesk.Trace.cs", "code:FolioReader.cs"}   # slip titles, the Desk's and a folio's headings
SHARED_OK = {
    "The postcard could not be kept on this machine.",
    "An independent personal project; not affiliated with Anthropic, OpenAI or Anomaly. Logos belong to their owners.",
    "Leaves by the dye-makers' stair",
}
# The street's window names are keys, not lines: the window table (StreetWindows) and the households behind the windows
# (TownNight, engine-free in Core, so it cannot read the table) name the same windows.
KEY_SHARED = {frozenset({"code:StreetWindows.cs", "code:TownNight.cs"})}


def literals():
    out = []
    for cs in sorted((U / "Runtime").rglob("*.cs")):
        src = re.sub(r"//[^\n]*", "", cs.read_text(errors="ignore"))
        src = re.sub(r"/\*.*?\*/", "", src, flags=re.S)
        for m in re.finditer(r'\$?@?"((?:[^"\\\n]|\\.)*)"', src):
            s = re.sub(r"\{[^}]*\}", "#", m.group(1))
            if "/" in s or not re.search(r"[A-Za-z]{3,} [A-Za-z]{2,}", s) or s.startswith(("ochre.", "-ochre")):
                continue
            out.append(("code:" + cs.name, s.replace("\\n", " ")))
    return out


def scene_texts():
    out = []
    for sc in sorted((U / "Scenes").glob("*.unity")):
        for m in re.finditer(r"\n  m_text: (.*)", sc.read_text(errors="ignore")):
            t = m.group(1).strip().strip("'\"")
            if t and re.search(r"[A-Za-z]{2,}", t):
                out.append(("scene:" + sc.stem, t.replace("\\n", " ")))
    return out


def main():
    spec = json.loads((ROOT / "art/spec/world/places.json").read_text())
    lines = literals() + scene_texts() + [("places.json", f"{p['name']}: {p['meaning']}") for p in spec["places"]]
    findings = []
    seen = {}
    for src, t in lines:
        if PLACEHOLDER.search(t):
            findings.append(("placeholder", src, t))
        if SLOP.search(t):
            findings.append(("stock phrase", src, t))
        if "!!" in t or (len(t) > 12 and t.isupper() and " " in t and "·" not in t and src not in HEADING_SOURCES):
            findings.append(("shouting", src, t))
        seen.setdefault(t, set()).add(src)
    for t, srcs in seen.items():
        if len(srcs) > 1 and len(t) > 30 and t not in SHARED_OK and frozenset(srcs) not in KEY_SHARED and not all(s.startswith("scene:") for s in srcs):
            findings.append(("duplicate", ", ".join(sorted(srcs)), t))
    out = ROOT / "captures/qa/copy_audit.json"
    out.write_text(json.dumps({"lines": [{"source": s, "text": t} for s, t in lines], "findings": [{"kind": k, "source": s, "text": t} for k, s, t in findings]},
                              indent=1, ensure_ascii=False))
    print(f"{len(lines)} player-facing lines read, {len(findings)} findings")
    for k, s, t in findings:
        print(f"  {k}: [{s}] {t}")
    raise SystemExit(1 if findings else 0)


if __name__ == "__main__":
    main()
