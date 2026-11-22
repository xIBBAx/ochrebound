# Ready to generate: the five films with hosted references

The playground's 422 (request 01a202a5-13cd-7c33-85f1-9c44c6a6cded) came from sending browser File objects as
`image_urls`. This folder gives each film its references as public HTTPS URLs instead.

**Status.** The URLs are hosted on the isolated Cloudflare Pages project `ochrebound-seedance-refs` (https://ochrebound-seedance-refs.pages.dev, deployed from `cinematic/seedance/pages_refs` with wrangler) and verified by `tools/cinematic/host_refs.py --pages`, which checked every one: HTTPS, unauthenticated GET 200, image/png, 1920x1080, SHA-256 identical to the source. The files below exist only after it has run and verified every URL. If
`FILM_0N_image_urls.json` is missing, nothing has been hosted yet.

## For each film, 01 to 05

1. Open Seedance 2.5 **Reference to Video** (`bytedance/seedance-2.5/us/reference-to-video`).
2. In **image_urls**, enter the URLs from `FILM_0N_image_urls.json` **in the listed order**: the first is @Image1, the
   second @Image2, and so on. If the playground offers a JSON or raw input toggle, paste the file's whole contents
   instead. Do not attach files from the computer.
3. **prompt:** paste `UPLOAD_NOW/Film_0N_*/PROMPT.txt` whole.
4. **Settings:** duration **10**, resolution **480p**, aspect_ratio **16:9**, generate_audio **off**, task
   **reference**. Leave video_urls and audio_urls empty; output mp4.
5. Before pressing Generate, check two things: the image count (4, 4, 4, 4, 5), and that every entry starts with
   `https://`.
6. Save the result as `Ochrebound_Cinematic_0N.mp4`.

`ALL_FILMS_REFERENCE_MANIFEST.json` lists every placement with its file, SHA-256, URL, size and verification result.
