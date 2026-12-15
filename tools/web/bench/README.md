# Ochrebound: cold, warm and 7-day return benchmark

The benchmark lives in `tools/web/bench/` and measures the deployed game without changing the web build or using a private QA key.

## Source audit and baseline

- [docs/web/boot.mdx](https://github.com/xIBBAx/ochrebound/blob/main/docs/web/boot.mdx): Painterly High cold after optimization = **2.76 s post-film wait, 0.18 s longest main-thread stall**; warm = 2.60 s, 0.14 s. Before optimization cold = 30.8 s, 4.9 s. The README identifies the original platform as a GTX 1660 Ti laptop running Chrome. Other quality tiers are not directly comparable.
- [tools/web/webgl_living.html](https://github.com/xIBBAx/ochrebound/blob/main/tools/web/webgl_living.html#L1145-L1203): `ochreBootReport()` returns marks, stalls, worstStall, build. Marks include wander, code-in, code-compiled, data-in, engine-start[-behind-film], engine-up, first-frame, film-end, playable. The first-frame mark has a six-second timeout fallback, so do not use it as proof of a rendered frame.
- [Transition and film handling](https://github.com/xIBBAx/ochrebound/blob/main/tools/web/webgl_living.html#L1557-L1608): film-end marks entry into the gold-cover transition, even if the film was skipped or failed. playable marks the shell's point of returning control, before the gold cover's final fade; it is not a visual frame-presentation timestamp. The probe additionally requires a genuine natural video ended event. The repo may choose MSE or direct MP4; the actual chosen path is recorded rather than inferred from UA.
- [loader_check.cjs](https://github.com/xIBBAx/ochrebound/blob/main/tools/web/loader_check.cjs): headed persistent Chrome context; real #wander, #vid, #gold and #cv. It skips the film, changes settings, injects a 1.2 s stall and loses the graphics context. Useful regression check, not an untouched boot performance benchmark. It requires the private ochre-qa module on live site.
- [tier_check.mjs](https://github.com/xIBBAx/ochrebound/blob/main/tools/web/tier_check.mjs): JS/C# hardware-tier classifier parity, not a real Safari boot test.
- [site_fixes_check.py](https://github.com/xIBBAx/ochrebound/blob/main/tools/web/site_fixes_check.py): static source/dist regression checks.
- [web_type_check.cjs](https://github.com/xIBBAx/ochrebound/blob/main/tools/qa/web_type_check.cjs): headed Chrome web UI/type QA, not a film-to-street timing benchmark.
- [webgl_site.py](https://github.com/xIBBAx/ochrebound/blob/main/tools/web/webgl_site.py#L539-L546): /Build/, /menu/, /film/ and other hashed assets are immutable for a year. The document revalidates. The shell stores gzip data parts and raw WASM in Cache Storage keyed by build and deletes prior build caches on a new build's first visit. Other assets can use HTTP cache independently. The boot document describes 15 parts in the diagram but 13 in the prose, so measure actual cache entries/URLs instead of assuming a count.

Reference wait = 2760 ms; reference stall = 180 ms. Compare absolute delta = measured - reference and optionally % = 100 * delta / reference. Historical hardware/build/network and historical aggregation method are not fully pinned by the documentation. Treat comparisons as context, not causal proof; rerun Chrome on the same Mac and build for a browser comparison.

## Conditions

Use desktop hardware with actual GPU acceleration, plugged in, same graphics mode and native display refresh rate, same OS/build, viewport/DPR, same network/location, no other heavy tasks or tabs, no proxies/interception or download throttling, no service-worker blocking, no disabled cache. Record browser version, device/OS, GPU, power, display refresh, network and build hash. Keep "Painterly High" (quality 3), film Play, default frame cap/render scale and Reduced Motion off. A capability downgrade must be reported; inspect recorded hardware and settings instead of forcing unsupported features. Do not bypass the desktop/mobile gate. Run headed and do not change focus while entering the street.

| Condition | Initial browser state | Visit |
|--|--|--|
| Cold | Newly created dedicated profile; no prior site writes, no prior build cache | Normal top-level navigation, full film |
| Warm | Same browser profile immediately after successful cold visit, without quitting browser | New document via ordinary URL navigation, full film |
| Aged | Separate dedicated profile seeded once, closed and left untouched from this origin for at least 168 elapsed hours | Reopen regular profile and visit the same URL once |
| Aged/deployment changed | Aged seed build differs from current build | Separate result, not cache-expiry evidence |

Cold here means client cold, not CDN cold. Do not purge Cloudflare or alter cache-busting query strings. An HTTP cache hit, CDN HIT, and Cache Storage hit are distinct. Inspect cache inventories before Wander, same-origin resource transfer sizes (zero is an indicator, not proof), response encoding, CF-Cache-Status and Age when available. Playwright network callbacks and Resource Timing need not expose all internal cache or native media fetch activity. An unchanged cache inventory does not prove each entry was actually read.

For week-old return: seed 15 Dec; earliest revisit is 22 Dec 2026 at/after the same local time, assuming a 15 Dec completion. Do not set the system clock ahead or wait with the game's tab open. Record exact UTC timestamps and Safari active-use days: WebKit's storage eviction policy concerns time/use without site interaction, and 168 wall-clock hours during which Safari is unused is not necessarily equivalent to seven days of Safari use. Test both ordinary daily browser use on unrelated sites (same profile, don't visit Ochrebound) and a completely unused-profile cohort if you can. Do not promise that Safari will evict the cache: cache quotas, storage pressure, browser version, tracking prevention and deployed build can all change the outcome. See [WebKit tracking prevention](https://webkit.org/tracking-prevention/) and [Full Third-Party Cookie Blocking and More](https://webkit.org/blog/10218/full-third-party-cookie-blocking-and-more/).

## Automated Chrome / Playwright WebKit

From the repository root, change into `tools/web/bench/`. Use Node 20+ and actual installed Google Chrome. On Windows use native Windows Node, not WSL's Linux GPU/browser stack. On Mac, use native macOS Node and WebKit. WebKit on Linux is useful as smoke only: media codec and graphics differences matter.

From this folder:

```bash
npm ci
npx playwright install webkit
npm test
node -p "require('playwright/package.json').version"
```

The checked-in lockfile pins Playwright. Use npm ci on repeat hosts. Playwright WebKit is not Apple Safari; report the package version, engine, OS and UA. Apple's actual Safari is not a Playwright channel. See [Playwright browser guidance](https://playwright.dev/docs/browsers#webkit).

Pair run (one cold and one immediate warm; new isolated profile per pair):
```bash
node boot-bench.cjs chrome pair profiles/chrome-01 results/chrome-01
node boot-bench.cjs webkit pair profiles/webkit-01 results/webkit-01
# Repeat with independent profiles, sequentially (example for macOS/Linux):
for i in 02 03 04 05; do
  node boot-bench.cjs chrome pair "profiles/chrome-$i" "results/chrome-$i"
  node boot-bench.cjs webkit pair "profiles/webkit-$i" "results/webkit-$i"
done
```

The runner sets quality=3 before page initialization (only in its dedicated profiles), records whether persisted settings were present, enables full film, waits 3.5 s on the loaded title, then clicks the real Wander button. It does not skip, use QA switches, alter browser cache policy or spoof UA. It closes the measured page 10 s after collecting data for ordinary post-boot loading. Cold and warm share a process but use fresh documents; record this definition. If a seed or cold run fails, do not silently substitute a retry on the same profile.

For age cohort (use fresh profiles, one seed each):
```bash
node boot-bench.cjs chrome seed profiles/chrome-aged-01 results/chrome-seed-01
node boot-bench.cjs webkit seed profiles/webkit-aged-01 results/webkit-seed-01
# After >=168 hours, without visiting the origin in these profiles:
node boot-bench.cjs chrome aged profiles/chrome-aged-01 results/chrome-aged-01
node boot-bench.cjs webkit aged profiles/webkit-aged-01 results/webkit-aged-01
```

The runner records close timestamp, build ID, cached request URLs and requires a successful populated seed. It refuses an early or second aged attempt. This is a wall-clock guard, not proof nobody opened the profile in between; keep a usage log. WebKit's persistent context may retain differently from Safari; check inventories, never assume persistence. Optionally pass a final URL argument to target a pinned deployment. Prefer a fixed origin/build for the aging test, while a separately labeled live-site aged run answers what a real returning visitor experiences. Do not move these profiles between origins or engines.

## GitHub hosted smoke pairs

Routine benchmark PRs run `boot-desktop-smoke` with branded Google Chrome on Windows, Playwright WebKit on macOS, and native Apple Safari via SafariDriver on macOS. Each job must complete two full natural-film visits, from an observed empty build cache to an observed current-build cache on an immediate repeat of the same build. It uploads raw JSON, including failed attempts, and prints a summary. These are hosted smoke checks, not hardware-matched performance comparisons.

Hosted Windows Chrome can use SwiftShader. An observed warm sample reached the engine's first frame but needed about 604 seconds from the click to the natural film ending, with repeated 9.5–19.8 second main-thread stalls. Its old single deadline left no meaningful time for the final game transition. On this hosted job only, wait at most 720 seconds for the app's film-end mark and then at most 240 seconds for its playable mark, within a hard 960-second total measurement budget per visit and a 45-minute job cap. Other jobs and local visits retain their original deadlines. Natural media completion, playable mark order, and same-build cache checks remain required. Artifacts preserve phase timing, failure, and all raw latency; even a valid ten-minute visit is not performant.

`boot-linux-diagnostics` remains manually runnable on Ubuntu with the same real-film checks. Linux software-rendered runs have shown repeated Chrome MSE warm-film stalls/timeouts and a Playwright WebKit page crash; their historical failures are retained. The workflow reports Linux failures as failures, not passed timings, but is not used as the routine Windows/macOS check. `OCHRE_CI_SOFTWARE=1` labels those Linux measurements and allows Chrome SwiftShader when necessary. Browser install or launch failures are not measurements. Use a dedicated hardware-accelerated machine for comparable numbers.

## Actual Safari (macOS, normal browsing)

Use Safari 17+ dedicated normal browsing profiles or dedicated macOS test users. Actual shipping Safari's media pipeline and privacy behaviour are what Colin asked about. See [Apple Safari profiles](https://support.apple.com/en-in/105100). Do not use Private Browsing or safaridriver for the aging cohort: [Apple's WebDriver docs](https://developer.apple.com/documentation/webkit/about-webdriver-for-safari) explicitly describe isolated automation sessions that do not retain normal browsing state. WebDriver can be a separate fresh-session smoke benchmark; do not label its fresh session as a real regular-profile return.

For each normal profile:

1. Use a fresh dedicated Safari profile (for strongest isolation use a fresh macOS test user). Ensure no prior visit, no extensions/content blockers specific to this profile, no Develop > Disable Caches, no cache clearing during a pair/age cohort. Record Safari About version, macOS version (command: `sw_vers`), hardware (`system_profiler SPHardwareDataType SPDisplaysDataType`), screen, privacy settings and network. Keep ordinary Safari tracking prevention enabled. Open https://ochrebound.ibrahimsultan.com/ in a normal window.
2. Enable Safari developer tools if needed; open Web Inspector (undocked to avoid resizing). Paste the whole content of boot-probe.js into the Console; evaluate `await obBench.inspect()` and save the returned initial storage/cache inventory before altering any settings. This is especially important in the aged cohort if settings have been purged. For a cold test verify no old build keys. Wait for title to settle. Choose Options > Performance > Painterly High, save, ensure Opening Film is Play (never skip). Keep other settings identical. Record if quality cannot be saved. The normal UI settings route may preload menu music; use this same route for Safari and a matched manual Chrome run if comparing browsers directly, or explicitly label the difference from automated runner.
3. In Console run `await obBench.arm()`; verify build ID and quality 3. Close Inspector or keep it undocked identically across runs, then click Wander with a real mouse. Do not switch tabs, press Escape, change playback speed or seek. Let the full film and the gold-cover-to-street transition complete. If the game fails or the film does not naturally end, record the failure, not a fast measurement.
4. After control returns to the street, reopen Inspector and evaluate `JSON.stringify(await obBench.finish(), null, 2)`. Save the returned JSON object (not the surrounding console quotation/escape encoding) as a file. Inspect `valid`, `invalidReasons`, `metrics`, `filmEvents` and `before/after`. The probe uses only public marks; it does not depend on console.log, which the shipped page silences.
5. For warm, close the tab 10 s after measurement (or log actual delay), navigate to the same URL in a new tab of the same profile, repeat steps 2–4. Do not reload with cache bypass. For aging, use a different freshly seeded normal profile; capture the seed build and current-build cache URL list from `after.cache.entries`, close tab, quit Safari, note UTC close time. Do not revisit the origin until >=168h. Log Safari use (or inactivity) on unrelated sites; prevent auto-restoring Ochrebound tabs. On return capture the inventory before the Wander click and only then standardize options if needed. Record any erased settings as evidence, not as proof of a particular eviction policy.

To aggregate native Safari outputs, wrap each saved probe object in a JSON envelope (no fake numbers; derive ageHours from the recorded UTC timestamps):
```json
{
  "engine": "Safari [exact version and macOS]",
  "label": "cold",
  "result": "REPLACE WITH SAVED PROBE OBJECT"
}
```

For aged label add "seedBuild", "seedUrls" (array), "seedClosedAt" (UTC), "ageHours" and record the usage log externally. Save initial pre-configuration inventory separately. If you need precise age computation:
```bash
python3 -c 'from datetime import datetime as D; import sys; print((D.fromisoformat(sys.argv[2])-D.fromisoformat(sys.argv[1])).total_seconds()/3600)' SEED_CLOSE_ISO_UTC AGED_NAVIGATION_ISO_UTC
```
Supply real ISO timestamps with timezone in place of the placeholders.

## Metrics and results

Primary:
- postFilmWaitMs = playable - film-end (same in-app endpoints; not load event or film duration).
- longestLongTaskMs = maximum observed Long Tasks API duration for tasks beginning from wander through playable. A zero is meaningful only when the API is supported and no qualifying tasks were observed. Preserve the original ochreBootReport() for cross-checks. If unavailable, value is null, not zero. Do not subtract 180 ms from a frame-gap proxy.
- Also record click-to-playable, post-film-only longest long task, actual natural film end/source, marks for download/compile/start, foreground status, and longest requestAnimationFrame gap. RAF gaps include normal frame cadence, GPU/rendering and scheduling; use them as a separate proxy across browsers, never call them exact main-thread stall duration. A gap ending after playable is omitted by design. If an exact Safari stall is needed and Long Tasks is unsupported, use a separately labeled Safari Timelines recording; inspector profiling adds overhead.

Each run saves a JSON containing raw timing marks, observed long tasks, film events, quality, build, cache inventory, resource metadata, and measurement environment. Invalid runs keep failure detail. The runner captures HTTP response metadata when available; manual Safari can export a Network recording separately if needed (avoid enabling profiling in the main timing set). Do not treat absence of a reported error as proof of successful playback.

Aggregate:
```bash
python3 summarize.py results/chrome-*/*.json results/webkit-*/*.json
# or pass individual Safari envelope files as well
```

The summary prints each usable run then groups by browser, visit condition, build and observed cache state, with median/min/max and count for each supported metric. It excludes invalid runs and unestablished cold/warm cache conditions. Aged changed-build runs have their own group. Aged seed retention = intersection of seeded and pre-Wander cached URL sets / seeded set. An identical cache name with missing parts is distinct from full retention. The summary cannot prove HTTPS cache state, visual correctness, or absence of intermediate visits. For high-confidence stats collect at least 5 valid independent cold/warm pairs per engine, 5 independently seeded aged profiles if feasible, and report sample count, median, range and failure count. Only compute p90/p95 with enough samples (e.g. >=20). Do not combine different machines, builds or media-failure runs.

| Browser / condition | Post-film wait | Longest main-thread stall | Cache state |
|---|---:|---:|---|
| Historical Chrome / Painterly High cold | 2.76 s | 0.18 s | Historical baseline |
| Historical Chrome / Painterly High warm | 2.60 s | 0.14 s | Historical baseline |
| Retest Chrome / cold, warm, aged | Pending | Pending | Pending |
| Playwright WebKit / cold, warm, aged | Pending | Pending / N/A if unsupported | Pending |
| Actual Safari / cold, warm, aged | Pending | Pending / N/A if unsupported | Pending |

Only replace pending entries after verifying valid JSON for that condition. Local execution on 15 Dec 2026 was blocked before navigation: Chrome 159.0.8154.58 could not create its browser singleton socket; Playwright 1.62.1 WebKit could not launch because GTK 4 and Graphene were missing. These are execution-host limitations, not Ochrebound regressions. Actual Safari and aged-cache results remain pending.

## Hosted desktop cross-check

`boot-desktop-smoke` tests branded Google Chrome on a standard Windows runner and two distinct engines on standard Apple Silicon runners: Apple Safari through the built-in SafariDriver, and Playwright WebKit (which is not Safari). Reports record the browser and host separately. None of these hosted runners should be considered hardware-matched to the original Windows Chrome baseline. The Safari job sets only the tested site's quality preference on its same-origin text-only page before cold navigation and uses one isolated WebDriver browser session for cold and warm. It requires a natural film ending and observed cache state on both visits; failed playback, missing cache storage, or a changed build are not accepted timings. The GitHub runner and Safari automation session are disposable, so no hosted job measures real seven-day cache retention or Safari's normal-profile eviction behavior; use the native manual protocol above for that.
