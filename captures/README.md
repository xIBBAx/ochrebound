# QA Captures and Telemetry (`captures/`)

Outputs and saved reports from Ochrebound's automated QA, motion, typography, and copy-audit pipelines.

## Why This Directory Stays Here

Multiple scripts in `tools/qa/`, `tools/art/`, and `tools/unity.sh` read and write directly under `captures/` (for example, `tools/qa/copy_audit.py` writes `captures/qa/copy_audit.json`, `tools/qa/dye_check.py` writes `captures/qa/dye_report.json`, and `tools/qa/type_check.py` writes `captures/qa/type_report.json`).

## Subdirectories

| Path | Contents |
| :--- | :--- |
| `captures/qa/` | JSON audit outputs (`copy_audit.json`, `dye_report.json`, `type_report.json`, motion reports) and QA summaries |
| `captures/playtest_ishia/`, `captures/playtest_kai/` | Motion reports and telemetry from scripted character playtests |
| `captures/gate1/`, `captures/gate2/`, `captures/gate2_kai/`, `captures/camtest/`, `captures/camtest_kai/` | Historical milestone locomotion and camera verification traces |

## Rules

- Large frame dumps (`captures/**/*.png`) are gitignored and must not be committed.
- Showcase images displayed on GitHub live in `docs/media/` (not `captures/`). See [docs/archive/MANIFEST.json](../docs/archive/MANIFEST.json).
