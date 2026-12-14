---
name: ochrebound-2d-webgl-craft
description: Ship a painted 2.5D game to the browser so it boots fast, stays light in video memory, looks like paint rather than CG, and cannot be picked apart by visitors. Use when building or optimising a Unity WebGL (or any WebGL/WebGPU) 2D or 2.5D game made of large painted layers; when the wait after a menu or opening film is long; when the .wasm or data download is heavy; when big non-power-of-two textures blow the video-memory budget; when parallax, lighting, night grading, fog or matted video characters look flat, torn or cheap; when frame pacing hitches from per-frame allocations; when a production page leaks test switches, console logs, source comments or draggable art; or when claims about any of this need to be proven on a real GPU rather than by eye. Distilled from Ochrebound, an open-source painted 2.5D exploration game (Wander open now, story chapters in production) that boots in about 3 seconds after its opening film.
license: MIT
compatibility: Agent-agnostic. Most rules apply to any WebGL or WebGPU 2D renderer; the engine-specific ones are written for Unity 6 with URP 2D and the WebGL player. Helper scripts need Python 3.10+ (standard library only).
---

# Painted 2D on the web: the Ochrebound craft

A painted 2D game lives or dies on three things a player feels before they think: how long they wait, whether the picture
reads as paint, and whether it ever stutters. This skill is the working method behind a browser game whose post-film wait
fell from 30.8 s to about 3 s, whose engine binary halved from 44.6 MB to 22.4 MB, and whose street plates dropped from
96.5 MB to 19.7 MB of video memory, with every number measured on a real GPU.

Use the sections in order when starting; jump to one when fixing.

## 1. Measure before you touch anything

1. Pick the three numbers that matter for the problem and write down how each is measured: the wait after the menu or film
   (from click to first interactive frame), the bytes on the wire per first visit, and the frame-time distribution (late
   frames as a percentage, not the average).
2. Measure on the weakest real GPU you support, in a real browser, with the cache cold and then warm. Software rendering and
   headless browsers lie about both GPU time and texture memory.
3. Keep a before file. A change without a before number is not an optimisation, it is a guess.

Never trust a test count you have not seen produced in this run: delete the previous result file before running, and treat
a missing file as a failure. A build that cannot compile will otherwise report yesterday's green.

## 2. Boot behind something the player is already watching

The single largest win is starting the engine while the player watches something else (an opening film, a title page).

- Fetch and compile the engine during the film: stream-compile the raw `.wasm` (`WebAssembly.compileStreaming`, buffered
  fallback), and fetch the game data in parallel parts the browser inflates itself (`DecompressionStream`).
- Keep the engine's picture hidden and its input locked until the film ends, then reveal the first real frame.
- Ship the `.wasm` uncompressed and let the edge compress it (zstd for browsers that accept it, brotli otherwise). An edge that
  re-encodes an already-compressed file double-encodes it; serve pre-compressed files only with headers the edge honours.
- Cache the data parts under a build hash, so a returning visitor downloads nothing.
- Size the binary for disk: link-time optimisation for size, size-optimised IL2CPP code generation, high managed stripping
  with your own assemblies kept whole if the page calls them by name.

Details, measurements and traps: [references/webgl-boot-and-vram.md](references/webgl-boot-and-vram.md).

## 3. Spend video memory like money

- Large painted plates are the budget. Raw RGBA costs 4 bytes a pixel; BC7 costs 1 and stays on the GPU compressed.
- BC7 needs sides that are multiples of 4. Pad a plate to the next multiple (or a power of two when it needs mipmaps) without
  moving a single painted pixel: repeat the edge, keep the sprite rectangle on the original painting.
- Give lower quality tiers a mip budget (start uploads at the second mip level) instead of smaller art.
- Detect the GPU's real limits (BC7 support, maximum texture size) and cap the tier when they are missing: a browser without
  BC7 silently expands it back to RGBA.
- On phones, the right first frame may be a page that downloads nothing heavy at all. Gate before the engine loads.

## 4. Keep the frame free of garbage

- Allocation-free per frame: no `new`, LINQ, string building, closures or boxing in `Update`. Cache shader property IDs, reuse
  arrays, set colours only when they change.
- One component per concern, booted from scene load, each checking it belongs in this scene.
- Release web players often expose no per-frame GC counter. Measure allocation on a development twin of the same build, and
  report "not measured" rather than zero when the counter is missing.
- Components that look up objects once at boot can miss things that wake later (a web boot behind a film staggers this).
  Look up again on demand.

Patterns and checks: [references/zero-gc-unity-2d-urp.md](references/zero-gc-unity-2d-urp.md).

## 5. Make it read as paint

- Depth comes from planes, not geometry: 4 to 6 painted planes with honest parallax factors. Move the camera, never slide a
  plane on its own, and anything that belongs to a plane (mist, glows) rides that plane's transform.
- Light the paint, do not replace it: a normal-lit relief pass for recesses, a value band per plane for atmosphere, and lights
  that only lift what the painting already says.
- Night is a tone curve, not a blue filter. Collapsing colour to one tinted luminance flattens everything into one band; an
  S-curve on the moonlit value, a silver lift on the brightest paint and warm lamps excluded from the grade keep it legible.
- Fog is layered and patchy: low mist on the ground, haze between planes, valley mist at the far plane's feet. Draw it as lit
  sprites and every existing lamp warms the mist around it for free.
- Matted video characters: key offline, dilate colour into the matte edge, pack colour and alpha into one video (top and
  bottom halves) and composite in a shader. Live chroma keys tear on motion blur.

Recipes and failure cases: [references/painted-2d-atmosphere-and-vfx.md](references/painted-2d-atmosphere-and-vfx.md).

## 6. Seal the page, then prove it on a real GPU

- Production pages ship minified with no comments, no test switches, a silent console and nothing selectable or draggable.
  Test switches answer only to a private key kept outside the repository (the page holds only its hash) or to localhost.
- Every probe that watches the console must first prove the console is really listening; otherwise a sealed page passes
  every check for nothing.
- Prove each claim with a real-GPU browser run: boot timings, a frame-time trace, 1:1 crops of the frames that changed, a
  byte-exact sweep of the deployed files, and a visitor-eyes check.

The full method: [references/sealed-web-and-real-gpu-qa.md](references/sealed-web-and-real-gpu-qa.md).

## Checklists

Before a release:

- [ ] Before and after numbers for every claim, from the same machine, browser and cache state.
- [ ] Fresh test results (the old file deleted first) and zero compiler errors in the log, not just a pass count.
- [ ] 1:1 crops of every changed frame looked at by a person, at every hour or state the change touches.
- [ ] Bytes on the wire for a first visit and a return visit.
- [ ] The sealed page checked from a visitor's address: switches stripped, console silent, select-all selects nothing.
- [ ] Every deployed file byte-identical to the build.

Never:

- Never relax a threshold, skip a test or silence an error to get a pass. Fix the cause.
- Never claim a number you did not measure in this run.
- Never ship art through a filter that changes its painted pixels to make an optimisation work.

## Helper

`scripts/loop_seam_check.py` measures whether a looped audio bed has an audible seam: the sample jump and level step at the
wrap compared with the steps inside the loop (standard library only, 16-bit PCM WAV input).
