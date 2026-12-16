"""Collect Unity outcomes and independently verify the measured WebGL export."""
import argparse
import hashlib
import json
from pathlib import Path
import statistics
from xml.etree import ElementTree


def require(ok, message):
    if not ok:
        raise ValueError(message)


def digest(file):
    with file.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def verify_package(site):
    rows = []
    for file in site.rglob("*"):
        require(not file.is_symlink(), "Export contains a link")
        if file.is_file():
            rows.append([file.relative_to(site).as_posix(), file.stat().st_size, digest(file)])
    files = {row[0] for row in rows}
    require({"index.html", "_headers"} <= files and any(f.startswith("Build/") for f in files), "Not a WebGL export")
    data = json.dumps(sorted(rows), ensure_ascii=False, separators=(",", ":")).encode()
    return {"sha256": hashlib.sha256(data).hexdigest(), "files": len(rows), "bytes": sum(row[1] for row in rows)}


def nunit(path, minimum):
    report = ElementTree.parse(path).getroot()
    tests = list(report.iter("test-case"))
    require(len(tests) >= minimum, "Incomplete Unity run")
    require(len(tests) == int(report.attrib["total"]) == int(report.attrib["passed"]), "Unity totals")
    require(report.get("result") == "Passed" and all(t.get("result") == "Passed" for t in tests),
            "Failed or skipped Unity tests")
    return {"passed": len(tests), "seconds": float(report.attrib["duration"]), "xml": digest(path)}


def check_entry(folder, expected, *, development=False, cycles=1):
    report = json.loads((folder / "index.json").read_text())
    require(report["ok"] and report["digest"] == expected, "Wrong player or incomplete handoff test")
    names = [s["name"] for s in report["runs"]]
    cases = ["day", "flick", "immediate", "keyboard", "night", "space"]
    require(sorted(names) == (cases if cycles == 1 else ["day"]), "Missing entry cases")
    output = {}
    for recorded in report["runs"]:
        name = recorded["name"]
        raw = (folder / f"{name}.json").read_bytes()
        require(recorded.get("traceSha256") == hashlib.sha256(raw).hexdigest(), "Missing or changed raw trace")
        row = json.loads(raw)
        require(recorded["ok"] and row.get("digest") == expected, "Trace from a different player")
        timing = row["report"]
        require(row["ok"] and not row["failures"] and not row["errors"] and not timing["failures"], name)
        require(row["development"] is development and row["name"] == name, "Unexpected player type")
        require(len(row["returns"]) == cycles and not row["texture"]["failures"], "Return residency")
        require(all(v["context"] and v["focus"] == "wander" and v["selected"] == ["wander"]
                    for v in row["returns"]), "Lost context or incorrect focus")
        require(timing["reversePx"] < 1 and timing["maxStepMs"] <= 33.334, "Camera path")
        for clock in ("raf", "draws"):
            a = timing[clock]
            require(a["covered"] and a["frames"] >= 75 and a["p99"] <= 18.5 and a["max"] <= 24, "Frame timing")
        output[name] = {k: timing[k] for k in ("ms", "draws", "raf", "reversePx")}
        output[name]["texture"] = row["texture"]
        output[name]["traceSha256"] = recorded["traceSha256"]
        if development:
            heap, frames = row["heap"], row["frames"]
            require(heap["development_player"] and heap["gc_valid"] and heap["frames"] == len(frames),
                    "Unavailable development counters")
            require(sum(s[0] for s in frames) >= 1800000 and
                    all(s[1] == 0 and s[2] == 0 for s in frames) and
                    all(heap[k] == 0 for k in ("gc_bytes_total", "gc_allocs_total", "gc_collections", "frames_with_gc")),
                    "Managed allocations")
            output[name].update(observedFrames=len(frames), allocatedBytes=heap["gc_bytes_total"])
    return output


def native(sample, expected):
    require(sample["digest"] == expected and not sample["errors"] and not sample["disjoint"], "GPU evidence")
    require(sample["size"] == [3840, 2160] and any(
        samples == 4 and (w, h) == (3840, 2160) for samples, _, w, h in sample["msaa"]), "Native multisampling")
    values = sorted(sample["frames"])
    require(len(values) == 360 and all(0 < v < float("inf") for v in values), "Invalid GPU timings")
    require(not sample["stats"]["failures"] and statistics.median(values) <= 14.7, "GPU budget")
    return {"renderer": sample["renderer"], "frames": len(values),
            "median": statistics.median(values), "p95": values[341], "max": values[-1]}


def collect(args):
    site = verify_package(args.site)
    sha = site["sha256"]
    development = json.loads((args.development / "manifest.json").read_text())["sha256"]
    require(sha != development, "A development player cannot ship")
    routes = json.loads((args.routes / "routes.json").read_text())
    require(routes["ok"] and routes["digest"] == sha and routes["reopened"] == 1 and
            len(routes["history"]) == 3 and len(routes["quality"]) == 8, "Route checks")
    return {
        "package": site, "edit": nunit(args.edit, 344), "play": nunit(args.play, 96),
        "handoff": check_entry(args.handoff, sha),
        "developmentPackage": development,
        "heap": check_entry(args.development, development, development=True),
        "returns": check_entry(args.returns, sha, cycles=100),
        "routes": routes["history"], "quality": routes["quality"],
        "gpu": {name: native(json.loads((args.gpu / f"{name}.json").read_text()), sha)
                for name in ("title", "street")},
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for field in ("site", "edit", "play", "handoff", "development", "returns", "routes", "gpu", "output"):
        parser.add_argument("--" + field, type=Path, required=True)
    args = parser.parse_args()
    if args.output.resolve().is_relative_to(args.site.resolve()):
        parser.error("Write evidence outside the export")
    data = collect(args)
    with args.output.open("x", encoding="utf-8") as f:
        json.dump(data, f, indent=2, allow_nan=False)
        f.write("\n")
    print(data["package"]["sha256"])


if __name__ == "__main__":
    main()
