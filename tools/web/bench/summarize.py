#!/usr/bin/env python3
"""Aggregate valid results by actual browser, visit label, build and observed cache state.
Accepts Playwright runner JSON or manually wrapped Safari JSON. Values are milliseconds."""
import argparse
from collections import defaultdict
import json
from pathlib import Path
import statistics

def cache_state(r):
    before = r.get("before", {})
    cache = before.get("cache", {})
    build = before.get("build")
    entries = cache.get("entries")
    if not cache.get("available") or entries is None or not build:
        return "unknown", None
    key = "ochrebound-build-" + build
    have = set(entries.get(key, []))
    if not have:
        return ("old-build-only" if any(entries.values()) else "empty"), 0
    after_entries = r.get("after", {}).get("cache", {}).get("entries")
    if after_entries is None:
        return "current-build-present-after-unknown", len(have)
    after = set(after_entries.get(key, []))
    return ("current-build-present" if after <= have else "partial-current-build"), len(have)

def summarize(paths):
    groups = defaultdict(list)
    for path in paths:
        d = json.loads(Path(path).read_text(encoding="utf-8"))
        r = d["result"]
        state, count = cache_state(r)
        build = r.get("before", {}).get("build")
        flags = list(r.get("invalidReasons", []))
        if d.get("label") in ("cold", "seed") and state != "empty":
            flags.append("fresh cache not established")
        if d.get("label") == "warm" and state not in ("current-build-present", "partial-current-build"):
            flags.append("current build cache not observed on immediate return")
        if d.get("label") == "aged":
            if (d.get("ageHours") or 0) < 168:
                flags.append("age below 168h or undocumented")
            if not d.get("seedBuild"):
                flags.append("seed build undocumented")
        if not r.get("valid") or flags:
            print(json.dumps({"file":str(path),"excluded":True,"flags":flags,"error":r.get("error")}))
            continue
        scenario = d["label"]
        retention = None
        if scenario == "aged":
            if build != d.get("seedBuild"):
                scenario = "aged-build-changed"
            elif d.get("seedUrls"):
                seed_urls = set(d["seedUrls"])
                before_urls = set(r["before"]["cache"]["entries"].get("ochrebound-build-" + build, [])) if count is not None else None
                if before_urls is not None:
                    retention = len(seed_urls & before_urls) / len(seed_urls)
        print(json.dumps({"file":str(path),"label":scenario,"cache":state,"entryCount":count,
                          "seedRetention":retention,"metrics":r["metrics"]}))
        groups[(d["engine"],scenario,build,state)].append(r["metrics"])
    for key, rows in sorted(groups.items()):
        summary = {"engine":key[0],"label":key[1],"build":key[2],"cache":key[3],"n":len(rows)}
        for metric in ("postFilmWaitMs","longestLongTaskMs","rafMaxGapMs","clickToPlayableMs"):
            values = [r[metric] for r in rows if r.get(metric) is not None]
            summary[metric] = {"n":len(values),"median":statistics.median(values),"min":min(values),"max":max(values)} if values else None
        print(json.dumps(summary))

if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("files", nargs="+")
    summarize(p.parse_args().files)
