#!/usr/bin/env python3
"""Run real Safari cold/warm on one disposable safaridriver session."""
import datetime as dt
import json
import os
from pathlib import Path
import platform
import subprocess
import sys
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

URL = "https://ochrebound.ibrahimsultan.com/"
PORT = 18765
WEBDRIVER = f"http://127.0.0.1:{PORT}"
ELEMENT_KEY = "element-6066-11e4-a52e-4f735466cecf"
PROBE = Path(__file__).with_name("boot-probe.js").read_text(encoding="utf-8")

def rpc(method, route, data=None, timeout=50):
    body = None if data is None else json.dumps(data).encode()
    req = Request(WEBDRIVER + route, body, headers={"Content-Type": "application/json"}, method=method)
    try:
        with urlopen(req, timeout=timeout) as response:
            return json.load(response)["value"]
    except HTTPError as exc:
        detail = exc.read().decode(errors="replace")
        raise RuntimeError(f"Safari WebDriver {method} {route}: {detail}") from exc

def wait_for(fn, maximum, what, interval=0.5):
    deadline = time.monotonic() + maximum
    while time.monotonic() < deadline:
        value = fn()
        if value:
            return value
        time.sleep(interval)
    raise TimeoutError(f"Safari timed out waiting for {what} ({maximum}s)")

def main():
    if len(sys.argv) != 2 or platform.system() != "Darwin":
        raise SystemExit("usage on macOS: python3 safari-pair.py <new output directory>")
    output = Path(sys.argv[1])
    output.mkdir(parents=True)
    metadata = {
        "engine": "Apple Safari (safaridriver)", "mode": "pair", "url": URL,
        "host": {"os": platform.system(), "release": platform.mac_ver()[0], "arch": platform.machine()},
        "execution": {"hostedRunner": os.getenv("GITHUB_ACTIONS") == "true", "webdriverPrivateSession": True},
    }
    label, session, armed = "cold", None, False
    driver = None
    def execute(script, async_=False):
        return rpc("POST", session + ("/execute/async" if async_ else "/execute/sync"), {"script": script, "args": []})

    def save(result):
        data = {**metadata, "label": label, "measuredAt": dt.datetime.now(dt.timezone.utc).isoformat(), "result": result}
        with (output / f"{label}.json").open("x", encoding="utf-8") as handle:
            json.dump(data, handle, indent=2, allow_nan=False)
        print(json.dumps({"label": label, "valid": result.get("valid"), "build": result.get("before", {}).get("build"),
                          "metrics": result.get("metrics"), "invalidReasons": result.get("invalidReasons"), "error": result.get("error")}), flush=True)

    def evaluate_probe(operation):
        return execute(f"""
            const done = arguments[arguments.length - 1];
            window.obBench.{operation}().then(done, e => done({{error: String(e)}}));
        """, async_=True)

    try:
        driver = subprocess.Popen(["/usr/bin/safaridriver", "--port", str(PORT)])
        def ready():
            if driver.poll() is not None:
                raise RuntimeError(f"safaridriver exited ({driver.returncode})")
            try:
                return rpc("GET", "/status", timeout=2).get("ready")
            except (URLError, TimeoutError):
                return False
        wait_for(ready, 30, "safaridriver startup")
        info = rpc("POST", "/session", {"capabilities": {"alwaysMatch": {"browserName": "safari"}}})
        session = "/session/" + info["sessionId"]
        capabilities = info["capabilities"]
        if capabilities.get("browserName", "").lower() != "safari":
            raise RuntimeError(f"Expected native Safari, got {capabilities}")
        metadata["browserVersion"] = capabilities.get("browserVersion")
        metadata["webdriverCapabilities"] = capabilities
        rpc("POST", session + "/timeouts", {"pageLoad": 180000, "script": 45000, "implicit": 0})
        rpc("POST", session + "/window/rect", {"width": 1280, "height": 800})
        # This text-only same-origin page sets test preferences before the first game load;
        # verify it did not redirect to the game or load game assets.
        rpc("POST", session + "/url", {"url": URL + "llms.txt"}, timeout=190)
        initial = execute("""
            if (location.pathname !== '/llms.txt' || document.querySelector('#wander') || document.contentType !== 'text/plain')
                throw Error('Expected text-only preference bootstrap');
            const film = localStorage.getItem('ochre.film');
            const raw = localStorage.getItem('ochre.options');
            if (film !== null || raw !== null) throw Error('Safari did not start from clean game storage');
            localStorage.setItem('ochre.options', JSON.stringify({schema_version: 2, quality: 3, gpu: ''}));
            return {optionsPresent: false, filmPreference: null};
        """)
        cold_build = None
        for label in ("cold", "warm"):
            armed = False
            # Leave the previous document before the second navigation; no browser restart, refresh,
            # cache mutation or extra Ochrebound visit between the two measurements.
            if label == "warm":
                rpc("POST", session + "/url", {"url": "about:blank"}, timeout=190)
            rpc("POST", session + "/url", {"url": URL}, timeout=190)
            wait_for(lambda: execute("return Boolean(typeof ochreBootReport === 'function' && document.querySelector('#wander')?.getClientRects().length);"),
                     30, "Ochrebound title and boot report")
            time.sleep(3.5)
            # Keep the return expression on its own open parenthesis: the probe
            # starts with // comments and otherwise triggers semicolon insertion.
            installed = execute("return (\n" + PROBE.strip().removesuffix(";") + "\n);")
            if not isinstance(installed, str) or not installed.startswith("Installed."):
                raise RuntimeError(f"Safari boot probe was not installed: {installed!r}")
            before = evaluate_probe("arm")
            if not before or before.get("error"):
                raise RuntimeError(f"Safari boot probe could not arm: {before}")
            armed = True
            button = rpc("POST", session + "/element", {"using": "css selector", "value": "#wander"})
            rpc("POST", session + f"/element/{button[ELEMENT_KEY]}/click", {})
            wait_for(lambda: execute("return performance.getEntriesByName('ochre:playable').length > 0"), 600, "playable mark")
            time.sleep(0.3)
            result = evaluate_probe("finish")
            armed = False
            if not result or result.get("error"):
                raise RuntimeError(f"Safari boot probe could not finish: {result}")
            result["storageBeforeConfiguration"] = (initial if label == "cold" else None)
            cache = before.get("cache", {})
            entries = cache.get("entries") or {}
            build = before.get("build")
            invalid = result.setdefault("invalidReasons", [])
            if label == "cold":
                cold_build = build
                if not cache.get("available") or any(entries.values()):
                    invalid.append("fresh build cache not established")
            elif build != cold_build or not entries.get("ochrebound-build-" + build):
                invalid.append("same-build application cache not observed on immediate return")
            result["valid"] = bool(result.get("valid") and not invalid)
            save(result)
            if not result.get("valid"):
                raise RuntimeError(f"{label.capitalize()} failed validation; not advancing")
            time.sleep(10)
    except (RuntimeError, URLError, TimeoutError, OSError) as exc:
        if not (output / f"{label}.json").exists():
            result = {}
            if armed:
                try:
                    result = evaluate_probe("finish") or {}
                except (RuntimeError, URLError, TimeoutError, OSError):
                    pass
            save({**result, "valid": False, "error": str(exc),
                  "invalidReasons": result.get("invalidReasons") or ["Safari measurement or setup failed"]})
        print(f"{type(exc).__name__}: {exc}", file=sys.stderr)
        return 1
    finally:
        if session:
            try:
                rpc("DELETE", session, timeout=10)
            except (RuntimeError, URLError, TimeoutError, OSError):
                pass
        if driver and driver.poll() is None:
            driver.terminate()
            try:
                driver.wait(timeout=10)
            except subprocess.TimeoutExpired:
                driver.kill()
                driver.wait()
    return 0

if __name__ == "__main__":
    raise SystemExit(main())
