# Checking entry into the Old Quarter

Run these commands from the repository root. Use Python 3.11 or newer in a clean virtual environment, Node.js 22 or newer and the browser locked in the bench package. Build the players with the same sources and quality settings. Use a fresh output folder for **each** run. Place evidence outside the exported site.

```sh
python -m pip install ./tools/web
python -I -m unittest discover -s tools/web/tests
node --test tools/web/entry/*.test.cjs
npm ci --prefix tools/web/bench
node tools/web/bench/node_modules/playwright/cli.js install chromium --no-shell
```

## How the two menus share control

```mermaid
stateDiagram-v2
    [*] --> Title : PageHold and first draw
    Title --> Options : Open
    Options --> Title : Discard
    Options --> Title : Save
    Title --> Crossing : Wander
    Crossing --> Street : PageMode on final camera tick
    Title --> Folio : Sound
    Street --> Title : Return to title
    Folio --> Title : Return to title
```

The browser owns selection and keyboard focus on the title. Unity draws the street behind it. The browser uses the engine's camera clock while the paper lifts. The stall indicator runs on the compositor and never advances the camera. Returning restores the button used to leave.

## Recording a candidate

Use a hardware-accelerated machine in a quiet window with the target display refresh. Keep screen recording, other players and unrelated GPU work out of timing runs. The loopback server serves the exact files in the supplied export. Each invocation records a sorted list of file paths, byte lengths and SHA-256 hashes before opening a fresh Chromium session.

Set `SITE`, `DEV` and `OUT` to paths for the release export, development export and a directory for evidence. The two exports must use the same revision of the scene, the menu and the engine code.

```sh
ochre-check --root . --dist "$SITE"
node tools/web/entry/run.cjs "$SITE" "$OUT/handoff"
node tools/web/entry/run.cjs "$DEV" "$OUT/development" --development
node tools/web/entry/run.cjs "$SITE" "$OUT/returns" --case day --visits 100
node tools/web/entry/routes.cjs "$SITE" "$OUT/routes"
node tools/web/entry/run.cjs "$SITE" "$OUT/native" --native
node tools/web/entry/gpu.cjs "$SITE" "$OUT/gpu"
```

The six entry cases cover immediate input, a settled title, a fast pointer reversal, Enter, Space and night. Each measures both animation-frame and actual WebGL draw intervals. A case needs continuous coverage across the 1.8-second window, a 99th percentile of at most 18.5 ms and no interval above 24 ms. The development build must emit `OCHRE_GC` and `OCHRE_FLIGHT`. The test fails on absent or incomplete counters, an allocation or a collection. The additional `--native` run measures day and night entry at 3840 by 2160 in Painterly High. It requires a matching four-sample renderbuffer before input and applies the same timing, focus and setup gates. Keep both traces with the release evidence.

Measure the native title and street separately with WebGL timer queries and four samples per pixel. Keep disjoint or missing query results as failures.

Use the Unity test runner's complete EditMode and rendered PlayMode XML files. A filtered rerun helps diagnose a failure but cannot replace the complete run.

```sh
ochre-proof --site "$SITE" --edit "$EDIT_XML" --play "$PLAY_XML" \
  --handoff "$OUT/handoff" --development "$OUT/development" \
  --returns "$OUT/returns" --routes "$OUT/routes" --gpu "$OUT/gpu" \
  --output "$OUT/verified.json"
```

Recompute the evidence if **any** player file changes. Keep raw results alongside the summary. An export digest ties the measurements to one set of bytes. The index records each raw entry trace by SHA-256. The collector checks those hashes and the player identity inside each trace, so a partial or mixed run fails. It does not replace a test of the deployed URL or prove which files a remote service returned.
