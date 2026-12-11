# The sealed page and proof on a real GPU

## What a visitor must not be able to pull out

A browser game cannot hide its engine's own files from a determined reader. It can stop handing out its workings to anyone who
presses a key:

- **Minify at build, never in the source.** Every inline script and style through a real minifier with comments dropped, HTML
  comments stripped. Fail the build if a listed word survives (tool names, people, dates, local paths). Then move the big
  stylesheet and script into content-named files so the HTML stays small and the edge compresses everything.
- **Do not ship source-only files.** Inputs inlined at build time (data URIs, inlined scripts) and editor-only previews stay out
  of the output folder. Fail the build if the page still references one.
- **Test switches answer to a key.** Switches in the address (start in the street, teleport, show overlays) are stripped before
  the engine reads the address, and the console is silenced, unless the browser holds a private key. Keep the key outside the
  repository; the page holds only its hash. Localhost keeps test mode, so local previews need nothing.
- **Nothing to select or drag.** `user-select: none` on the page, no drag on images and canvases, no image context menu, while
  form fields stay selectable. A select-all over layered art otherwise reveals every hidden plane as a highlighted rectangle.
- **Strict Content-Security-Policy** with hashes of the final (minified) inline scripts, computed after minification.

## Probes that cannot pass for nothing

A sealed page silences its console, so a probe watching the console for errors would see none and pass. Every probe that reads
the console or uses a test switch must:

1. carry the key into the page before any page script runs (an init script that sets it), using a route that works with
   storage blocked as well;
2. check on every page load that the console is really the browser's own, and fail the whole run if not.

## Proof on a real GPU

Software rendering and headless browsers misreport GPU time and texture memory. Prove changes in a real browser on the weakest
real GPU you support:

- **Boot:** time from the click to the first interactive frame, cold and warm cache, per quality tier.
- **Frame pacing:** a trace of real frame intervals; report late frames as a share, at the capped rate.
- **Pictures:** 1:1 crops of every changed frame, at every hour or state the change touches, looked at by a person. Thumbnails
  hide problems and invent others.
- **Deploy:** fetch every deployed file and compare its bytes with the build; check the headers (content type, encoding, CSP).
- **Visitor eyes:** load the live page from a non-local address without the key and assert the switches are gone, the console
  is silent and select-all selects nothing; then with the key, assert test mode works.

## Docs and content gates in CI

- A copy audit over every player-facing line: placeholders, stock marketing phrases, shouting.
- A docs and media audit: every image referenced exists and is not a large-file pointer, no em dashes, no machine paths, every
  engine asset has its metadata file.
- Run the gates that need a GPU locally and say so in the report; never mark a skipped check as passed.
