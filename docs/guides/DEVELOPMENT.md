# Development Setup

Practical setup for opening, running, and testing Ochrebound locally.

## Prerequisites

| Tool | Version | Required For |
| :--- | :--- | :--- |
| Unity Editor | `6000.6.10f1` (URP 2D) + WebGL Build Support | Opening `unity/Ochrebound/`, EditMode/PlayMode tests, builds |
| Git + Git LFS | Git 2.40+, Git LFS 3.x | Pulling editable binaries and art plates |
| Python | 3.12+ | QA audits, art/typography pipelines, `webgl_site.py` |
| Node.js | 22+ | `tier_check.mjs`, `loader_check.cjs`, Playwright audits, Wrangler 4 |
| FFmpeg / FFprobe | 6.x+ | Packaging opening teaser streams and OST audio in `webgl_site.py` |
| Blender | 4.x+ (optional) | Re-rendering character maquettes (`tools/blender/`, `tools/anim/`) |

## 1. Clone and Git LFS

Showcase assets in `docs/media/` are tracked directly in Git (not LFS). Large art plates, audio, and fonts under `unity/Ochrebound/` use Git LFS.

Full checkout (needed for Unity builds and art work):

```bash
git clone https://github.com/xIBBAx/ochrebound.git
cd ochrebound
git lfs pull
```

Lightweight checkout for documentation, web shell, and CI-only work (matches `.github/workflows/checks.yml`):

```bash
GIT_LFS_SKIP_SMUDGE=1 git clone https://github.com/xIBBAx/ochrebound.git
cd ochrebound
git lfs pull --include="unity/Ochrebound/Assets/Ochrebound/Fonts/Amiri-Regular.ttf,unity/Ochrebound/Assets/Ochrebound/Art/Places/**"
```

## 2. Python Environment

Create a virtual environment and install the QA and packaging dependencies:

```bash
python3 -m venv .venv
source .venv/bin/activate
pip install -r tools/requirements.txt
pip install numpy pillow scipy uharfbuzz freetype-py fonttools
```

Run scripts with `-I` (isolated mode) when matching CI:

```bash
python3 -I tools/qa/docs_media_audit.py
python3 -I tools/qa/copy_audit.py
python3 -I tools/art/arabic_plates.py --check
node tools/web/tier_check.mjs
```

## 3. Opening the Unity Project

1. Install Unity `6000.6.10f1` (exact version recorded in `unity/Ochrebound/ProjectSettings/ProjectVersion.txt`) with the **WebGL Build Support** module.
2. Open `unity/Ochrebound` in Unity Hub.
3. Wait for Package Manager to resolve packages from `unity/Ochrebound/Packages/manifest.json` (URP 2D, Input System, Cinemachine 3.1.7, Timeline 1.8.13, TextMeshPro, Test Framework).
4. Open the shipped Old Quarter scene at `unity/Ochrebound/Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity` (or run `Ochrebound > Setup` via `tools/unity.sh setup` if rebuilding generated assets).

### CLI Operations (`tools/unity.sh`)

Close any interactive Unity Editor instance holding the project lock before running CLI commands:

```bash
tools/unity.sh setup        # Import art, rebuild scenes, apply project settings
tools/unity.sh test edit    # Run Unity EditMode test suite (293 tests)
tools/unity.sh test play    # Run Unity PlayMode test suite
tools/unity.sh build        # Build Windows Standalone player
```

See [Testing and QA](TESTING_AND_QA.md) for the full verification matrix.

## 4. Local Web Shell Preview

If you have a built WebGL output folder, package it locally and serve the resulting `dist/` folder over localhost (WebGL and `CacheStorage` require HTTP or localhost, not `file://`):

```bash
python3 -I tools/web/webgl_site.py \
  --build <path-to-unity-webgl-build> \
  --out ../ochrebound-web/dist \
  --template webgl_living.html \
  --film web_cinematic/opening_cinematic.mp4 \
  --teaser <path-to-5s-arrival-teaser.mp4> \
  --title ArtDirection/hero_frame/plate_clean.png \
  --menu-music audio/ost/ochrebound_menu_theme.ogg \
  --streaming-dirs giants,home,ambience,soundtrack

python3 -m http.server 8080 --directory ../ochrebound-web/dist
```

Open `http://127.0.0.1:8080/` in a desktop browser with WebGL 2 enabled.

## 5. Common Gotchas

- **WSL2 invoking Windows binaries:** Redirect stdin (`< /dev/null`) when calling `powershell.exe` or Windows executables from WSL2 scripts to avoid terminal negotiation hangs.
- **Unity `.meta` pairing:** Never add, move, or delete files under `unity/Ochrebound/Assets/` outside Unity without updating the paired `.meta` file. `tools/qa/docs_media_audit.py` verifies tracked `.meta` pairing in CI.
- **Generated build artifacts:** Never commit `unity/Ochrebound/Library/`, `unity/Ochrebound/Builds/`, `art/build/`, `captures/**/*.png`, or `.wrangler/`. Check `.gitignore` before staging.
- **Player-facing copy:** Any new player-facing string in C# or scenes is checked by `tools/qa/copy_audit.py` for placeholders, stock hype words, shouting, and accidental duplicates.
