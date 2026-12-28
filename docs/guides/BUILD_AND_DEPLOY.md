# Build and Deploy

End-to-end release flow for the live web edition at `https://ochrebound.ibrahimsultan.com/`.

## Pipeline Overview

1. **Unity WebGL Build (`OchreboundBuild.WebGLLiving`):** Compiles `HeroFrame_OldQuarter`, enforces WebGL BC7 compression and hero mipmap rules, and emits uncompressed `.wasm`, `.data`, `.framework.js`, and `.loader.js` hashed files.
2. **Static Site Packaging (`tools/web/webgl_site.py`):** Packs the archive inside `.data` again in blocks that follow its content and cuts it into gzip-9 pieces of a few MB (`tools/web/street_data.py`), remuxes the opening teaser into MSE fragmented MP4 streams, inlines Frame-0 tier rules and runner art, verifies Cormorant font glyph coverage, computes strict CSP SHA-256 script hashes, and writes `_headers`, `manifest.webmanifest`, and `.assetsignore`.
3. **Edge Deployment (`wrangler.jsonc`):** Uploads static assets to Cloudflare Workers Static Assets and routes `ochrebound.ibrahimsultan.com`.

## 1. Unity WebGL Build Settings

`unity/Ochrebound/Assets/Ochrebound/Editor/OchreboundBuild.cs` (`WebGLLiving`) configures every release invariant in code so inspector drift cannot regress a build:

| Setting | Value | Reason |
| :--- | :--- | :--- |
| `compressionFormat` | `Disabled` | Avoids main-thread JS decompression fallback; Cloudflare edge encodes `.wasm` with zstd/brotli and `webgl_site.py` gzips the pieces of `.data` for native `DecompressionStream` |
| `decompressionFallback` | `false` | Keeps the main thread free during download and startup |
| `dataCaching` | `false` | Disables Unity IndexedDB caching; the web shell caches the pieces itself in Cache Storage, by content hash, so an update fetches only what is new |
| `nameFilesAsHashes` | `true` | Enables 1-year `immutable` caching on `/Build/*` |
| `wasm2023` | `true` | Native WebAssembly exceptions and modern SIMD support |
| `codeOptimization` | `DiskSizeLTO` | Link-time optimization (`44.6 MB` -> `22.4 MB` raw `.wasm`) |
| `Il2CppCodeGeneration` | `OptimizeSize` | Minimizes binary footprint without frame regression |
| `ManagedStrippingLevel` | `High` | Strips unused engine/managed code; `Assets/Ochrebound/link.xml` preserves JS-invoked assemblies and `Editor/WebShaderStripping.cs` strips unused shader variants |
| `debugSymbolMode` | `Off` | Excludes debug symbols from shipped `.wasm` |
| `initialMemorySize` / `maximumMemorySize` | `256` / `4096` MB (`Geometric`) | Low initial floor with safe growth ceiling |

### Texture Compression Rules (`OchreboundBuild.WebTextures`)

- **NPOT multiple-of-4 BC7 unlock:** Unity WebGL silently falls back to uncompressed `RGBA32` on mipmapped non-power-of-two (NPOT) textures even when BC7 is set. For painted 2D street sprites (`>= 256x256`, both dimensions divisible by 4, non-data), `WebTextures()` disables mipmaps on NPOT textures and sets an explicit WebGL `BC7` override (`compressionQuality = 100`). This cut 10 street sprites from `96.5 MB` to `19.7 MB` VRAM (`-76.8 MB`).
- **Power-of-two padding for mipmapped vista paintings:** `parapet.png` and `mend_ashkar_ridge.png` keep their mips, so the NPOT rule cannot help them. `tools/art/pad_web_pot.py` pads them to 8192x2048 (edge repeat) and 4096x1024 (clear) with the painting at the bottom-left; the parapet's sprite keeps the painting's own rect (`parapet.json` `px`) and `HeroFrameBuilder.VistaParts` preserves it on a rebuild. Both ship as BC7 with mips (`71.8 MB` and `11.2 MB` down to `21.3 MB` and `5.3 MB`); `WebTexturePaddingTests` pins them.
- **Data maps excluded:** Any texture matching `(_m|_n|mask|flow|motion|relief|depth|normal|noise|class)` is never block-compressed.
- **Hero mipmap protection:** The 5 Ishia and Kai color sheets set `ignoreMipmapLimit = true` so `Eco` and `Laptop Cool` (`globalTextureMipmapLimit = 1` in `TextureBudget.cs`) cut background VRAM without softening character ink linework.

Invoke from the Unity CLI:

```bash
# Execute OchreboundBuild.WebGLLiving against a clean build workspace
unity-cli build --target WebGL \
  --execute-method Ochrebound.EditorTools.OchreboundBuild.WebGLLiving \
  unity/Ochrebound
```

## 2. Static Site Packaging (`tools/web/webgl_site.py`)

```bash
python3 -I tools/web/webgl_site.py \
  --build <path-to-Builds/WebGLLiving> \
  --out ../ochrebound-web/dist \
  --template webgl_living.html \
  --film web_cinematic/opening_cinematic.mp4 \
  --teaser web_cinematic/teaser.mp4 \
  --title ArtDirection/hero_frame/plate_clean.png \
  --menu-music audio/ost/ochrebound_menu_theme.ogg \
  --streaming-dirs giants,home,ambience,soundtrack
```

What `webgl_site.py` verifies and emits (failing the build on any violation):

- **25 MiB Cloudflare asset cap:** Cuts `.data` into content-hashed gzip-9 pieces of `1.5` to `8 MiB` (`127` for the current build) and aborts if any single file in `dist/` reaches `25 MiB`.
- **MSE opening film:** Remuxes the 62-second film (`-c copy`) into fragmented video/audio tracks (`opening_v.mp4`, `opening_a.mp4`), checks exact packet counts, records presentation-time offsets, and keeps the original `.mp4` for Safari/non-MSE fallback. The page loads it lazily, only when opened.
- **Arrival stinger:** Copies the five-second H.264/AAC teaser (`--teaser`, at most 5 MB) to `film/teaser.mp4` and extracts `film/teaser-poster.webp` from its first frame; `webgl_site.py` fails if the video or audio codec is wrong or the budget is exceeded.
- **Frame-0 inlining:** Inlines `tools/web/menu/tiers.js` and base64-inlines the 5 runner/backdrop PNGs directly into `index.html` so first paint waits on zero extra requests.
- **Acrobat loader and font coverage:** Verifies `tools/web/menu/tricks.json`, CSS selector parity with `runner.json`, and confirms every visible character in `index.html` exists in the self-hosted `Cormorant` WOFF2 subset.
- **Strict CSP and `_headers`:** Hashes every inline `<script>` block with SHA-256 into `Content-Security-Policy` (`script-src 'self' 'wasm-unsafe-eval' blob: 'sha256-...'`, `frame-ancestors 'none'`, `object-src 'none'`), sets `max-age=0, must-revalidate` on `/` and `/index.html`, and `max-age=31536000, immutable` on `/Build/*`, `/menu/*`, `/film/*`, `/music/*`, and `/StreamingAssets/*`.
- **Deploy hygiene:** Writes `.assetsignore` (`.wrangler`, `.assetsignore`, `wrangler.jsonc`, `wrangler.toml`) so Wrangler's local cache files are never uploaded as public static files.

### Shader programs linked ahead (`--programs`)

On Windows the browser hands every shader program to the Direct3D compiler, and the engine waits for each one. On a first visit it waited 10 to 25 seconds in all for its 52 programs (GTX 1660 Ti, depending on what else the machine was doing), and the title stood still meanwhile. `tools/web/programs.js` links the same programs while the street downloads, two at a time, in a small context of its own. The browser keeps what it compiled, and the engine's own links are then answered at once: 94 ms in all in the same measurement.

The list belongs to one build. After packaging, record it from the packaged site in Chrome on the graphics card, then package the same build once more:

```bash
NODE_PATH=<directory with playwright-core> node tools/web/programs_record.cjs http://127.0.0.1:PORT/ programs.json
python3 -I tools/web/webgl_site.py <the same options> --programs programs.json
```

`webgl_site.py` refuses a list that was recorded from another build. The list also names the WebGL extensions the engine's context has: the browser finds a program again only for a context with the very same ones. Without a list the page works as it did before.

## 3. Cloudflare Workers Deployment

Configuration lives in `wrangler.jsonc`:

- Worker name: `ochrebound`
- Custom domain route: `ochrebound.ibrahimsultan.com` (`workers_dev: false`, `preview_urls: false`)
- Static assets directory: `../ochrebound-web/dist`

Deploy from the repository root (supplying `CLOUDFLARE_ACCOUNT_ID` in the environment when deploying to a multi-account login):

```bash
CLOUDFLARE_ACCOUNT_ID=<your-account-id> npx --yes wrangler@4 deploy --config wrangler.jsonc
```

> **Public repository hygiene:** `account_id` is intentionally omitted from `wrangler.jsonc` so no personal Cloudflare account identifier is committed to this public open-source repository. Supply `CLOUDFLARE_ACCOUNT_ID` in your local deploy environment or CI secret.

## 4. Post-Deploy Verification Checklist

After any production deploy, verify all four items before announcing completion:

1. **Asset 200 sweep:** Confirm every file in `dist/` (excluding `_headers`, `.assetsignore`, and `.wrangler/`) returns HTTP `200` on `https://ochrebound.ibrahimsultan.com/`.
2. **Internal path 404 check:** Confirm `/.wrangler/cache/wrangler-account.json`, `/.assetsignore`, and `/wrangler.jsonc` return HTTP `404`.
3. **Header and CSP check:** Inspect `curl -sSI https://ochrebound.ibrahimsultan.com/` for `Content-Security-Policy`, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, and zero unexpected third-party analytics beacons.
4. **Live browser probes:** Run `tools/web/loader_check.cjs` under the live CSP, verify real-GPU WebGL boot with `0` console errors, verify mobile gate on handheld viewports (`0 MB` WebGL download), and verify bidirectional control rebinding across Web Title Options and Unity Pause Options.
