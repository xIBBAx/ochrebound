# Boot and video memory

Measured on the shipped game (Unity 6, WebGL player, Cloudflare Workers static assets, a GTX 1660 Ti laptop in Chrome).

## The wait after the opening film: 30.8 s to about 3 s

| Change | Effect |
| --- | --- |
| Fetch and stream-compile the engine while the opening film plays | the compile leaves the critical path |
| Ship the `.wasm` raw; the edge encodes it (zstd for Chrome, brotli elsewhere) | 22.4 MB raw, 8.0 MB on the wire with zstd |
| Game data as gzip parts under the per-file host limit, inflated by the browser (`DecompressionStream`) | parallel fetch, no engine-side decompression |
| Data parts cached under the build's hash | a return visit downloads nothing |
| Link-time optimisation for disk size + size-optimised IL2CPP code generation | `.wasm` 44.6 MB to 22.4 MB, no runtime regression |

Painterly High, cold cache: 30.8 s (with a 4.9 s main-thread stall) before; 2.76 s (0.18 s stall) after.

### Traps

- An edge that compresses responses will double-encode a file you already compressed. Either ship raw and let it encode, or
  serve the pre-compressed file with a content type it leaves alone.
- An edge that injects scripts into HTML (analytics beacons) collides with a strict Content-Security-Policy and logs an error
  on every visit. Allow the beacon's hosts by name in the policy rather than serving the page `no-transform`: that header also
  stops the edge compressing the page (Ochrebound shipped 158 KB of raw HTML that way).
- Keep every static file under the host's per-file limit (25 MiB on common hosts); split data into parts.
- The engine must not reset main-loop timing after your frame-rate governor sets it. Re-send the interval periodically and
  verify the cap is really applied: measure frame intervals, not settings.

## Video memory: spend it on what is seen

| Change | Measured |
| --- | --- |
| Ten street plates as BC7 instead of raw RGBA | 96.5 MB to 19.7 MB |
| Two vista paintings padded to powers of two, then BC7 with mipmaps | about 56 MB less |

### The BC7 rule

BC7 encodes 4 by 4 blocks. A texture whose sides are not multiples of 4 falls back to raw RGBA on WebGL without any warning.

1. Pad the canvas to the next multiple of 4 (or the next power of two when the texture needs mipmaps). Repeat the last row and
   column outward (edge mode) for opaque art, or pad with clear pixels for art with transparency.
2. Keep the sprite rectangle on the original painting, so nothing on screen moves and no padding is ever drawn.
3. Set an explicit WebGL override to BC7 at full quality, and check the built size per texture.

### Tiers

- Detect, do not guess: read the GPU's compressed formats and maximum texture size at boot.
- No BC7, or a maximum texture size under 8192: cap the tier, because the browser expands BC7 to RGBA in memory and large
  plates will not upload.
- Lower tiers upload mipmapped textures from their second level: a quarter of the memory and the upload, and no visible
  loss when the drawn picture is never wide enough to sample the full level.

## The first frame on a phone

A desktop-scale painted world can be wrong for a phone. Decide before a single heavy byte loads: a small card that explains
and offers the link for later. Measure that a phone visit downloads nothing heavy (the engine, the data, the film).
