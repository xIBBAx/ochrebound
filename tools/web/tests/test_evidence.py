import hashlib
import json
from pathlib import Path
import tempfile
import unittest

from release_evidence import check_entry, native, nunit, verify_package


class ReleaseEvidence(unittest.TestCase):
    def test_no_borrowed_native_or_partial_median(self):
        sample = {
            "digest": "player", "renderer": "GPU", "errors": [], "disjoint": False,
            "size": [3840, 2160], "msaa": [[4, 35907, 3840, 2160]],
            "frames": [13] * 360, "stats": {"failures": []}
        }
        self.assertEqual(native(sample, "player")["median"], 13)
        for override in [
            {"digest": "old"}, {"disjoint": True}, {"frames": [1] * 359},
            {"msaa": [[2, 35907, 3840, 2160]]}, {"frames": [15] * 360}
        ]:
            with self.subTest(change=list(override)), self.assertRaises(ValueError):
                native(sample | override, "player")

    def test_missing_failed_and_skipped_editor_outcomes_fail(self):
        with tempfile.TemporaryDirectory() as td:
            path = Path(td) / "result.xml"
            template = ('<test-run total="1" passed="1" result="Passed" duration="1.25">'
                        '<test-case result="{}" /></test-run>')
            for state in ("Inconclusive", "Skipped", "Failed"):
                path.write_text(template.format(state))
                with self.assertRaises(ValueError):
                    nunit(path, 1)
            path.write_text(template.format("Passed"))
            with self.assertRaises(ValueError):
                nunit(path, 2)
            self.assertEqual(nunit(path, 1)["passed"], 1)

    def test_manifest_matches_node_and_detects_drift(self):
        with tempfile.TemporaryDirectory() as td:
            site = Path(td)
            with self.assertRaises(ValueError):
                verify_package(site)
            (site / "Build").mkdir()
            for name in ("Build/a", "_headers", "index.html"):
                (site / name).write_bytes(b"")
            h = hashlib.sha256(b"").hexdigest()
            expected = f'[["Build/a",0,"{h}"],["_headers",0,"{h}"],["index.html",0,"{h}"]]'
            sig = verify_package(site)
            self.assertEqual(sig["sha256"], hashlib.sha256(expected.encode()).hexdigest())
            (site / "Build/a").write_bytes(b"A")
            self.assertNotEqual(verify_package(site), sig)

    def test_single_case_cannot_stand_in_for_full_or_repeated_handoff(self):
        with tempfile.TemporaryDirectory() as td:
            folder = Path(td)
            result = {"ok": True, "digest": "fresh", "runs": [{"name": "day", "ok": True}]}
            (folder / "index.json").write_text(json.dumps(result))
            with self.assertRaisesRegex(ValueError, "Missing entry cases"):
                check_entry(folder, "fresh")
            with self.assertRaisesRegex(ValueError, "Wrong player"):
                check_entry(folder, "old", cycles=100)
            measure = {"covered": True, "frames": 110, "p99": 14, "max": 14}
            case = {
                "ok": True, "errors": [], "failures": [], "name": "day", "development": False, "digest": "fresh",
                "texture": {"failures": []}, "returns": [],
                "report": {"failures": [], "ms": 1512, "reversePx": 0, "maxStepMs": 15,
                           "draws": measure, "raf": measure}
            }

            def record():
                raw = json.dumps(case).encode()
                (folder / "day.json").write_bytes(raw)
                result["runs"][0]["traceSha256"] = hashlib.sha256(raw).hexdigest()
                (folder / "index.json").write_text(json.dumps(result))

            record()
            with self.assertRaisesRegex(ValueError, "Return residency"):
                check_entry(folder, "fresh", cycles=100)
            case["returns"] = [{"context": True, "focus": "wander", "selected": ["wander"]}] * 100
            record()
            self.assertEqual(check_entry(folder, "fresh", cycles=100)["day"]["ms"], 1512)
            (folder / "day.json").write_text(json.dumps(case | {"trace": {"setup": [[16, "compileShader"]]}}))
            with self.assertRaisesRegex(ValueError, "changed raw trace"):
                check_entry(folder, "fresh", cycles=100)
            case["digest"] = "other"
            record()
            with self.assertRaisesRegex(ValueError, "different player"):
                check_entry(folder, "fresh", cycles=100)
            case["digest"] = "fresh"
            measure["max"] = 34
            record()
            with self.assertRaisesRegex(ValueError, "Frame timing"):
                check_entry(folder, "fresh", cycles=100)
