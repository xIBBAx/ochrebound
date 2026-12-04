# Contributing to Ochrebound

Ochrebound is an independent project by Ibrahim Sultan. If you work in this repository, read the architecture and invariants below first so changes fit the codebase cleanly.

## Before Making Changes

1. Read [docs/guides/DEVELOPMENT.md](docs/guides/DEVELOPMENT.md) and [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md).
2. Keep pull requests focused on one fix, system, or documentation improvement.
3. Understand every line you submit. Do not open unreviewed generated diffs or placeholder code.

## Non-Negotiable Project Invariants

- **Gameplay parity:** Ishia and Kai share one `MovementTuning`. Personality belongs in animation, silhouette, and cloth (`ScarfRibbon`), never asymmetric physics.
- **No Shift bindings, no slide transitions:** `Stitch` lives on `Q`, Left Click, or Gamepad `RB` (repeated `Shift` triggers Windows Sticky Keys). The Title Folio keeps its plain crossfade.
- **Settings domain isolation:** Changing an option must only notify its own `SettingsDomain` bitmask listeners (`Audio`, `Graphics`, `Display`, `Controls`, `Hud`, `World`, `Accessibility`).
- **Assembly boundaries:** `Ochrebound.Core` has `noEngineReferences: true`. Keep Unity types out of `Runtime/Core/`.
- **WebGL shader and texture safety:** Shaders in the live street must stay WebGL 2-safe (no compute shaders, explicit LOD in varying-exit loops). Respect `OchreboundBuild.WebTextures()` BC7 rules and hero mipmap exemptions.
- **Unity `.meta` pairing:** Every tracked file and directory under `unity/Ochrebound/Assets/` must have a matching `.meta` file, and no orphaned `.meta` files may remain. Never rename or move Unity assets without moving their `.meta` files or using Unity Editor.

## Code, Shader, and Prose Style

- **C#:** Follow the existing compact style in `Runtime/Core/` and `Runtime/Game/`. Prefer allocation-free runtime update loops and deterministic data serialization (logical slot IDs, never ephemeral runtime GUIDs).
- **Shaders (HLSL):** Keep includes minimal, document channel packing at the top of each `.hlsl` / `.shader` file (e.g., `_ReliefTex` RGBA channels, `_m.png` RG16 class/ink channels), and verify WebGL 2 compilation.
- **Player copy and docs:** Write plainly and briefly. Avoid marketing filler, stock clichés, emoji bullet lists, and excessive em dashes. Every player-facing line is checked by `tools/qa/copy_audit.py`. Never commit personal machine paths or private credentials.

## Required Pre-PR Checks

Run these locally before pushing (all four run automatically in `.github/workflows/checks.yml`):

```bash
python3 -I tools/qa/docs_media_audit.py
python3 -I tools/qa/copy_audit.py
python3 -I tools/art/arabic_plates.py --check
node tools/web/tier_check.mjs
```

If your change touches C# code, shaders, scenes, or Unity assets under `unity/Ochrebound/`, also run:

```bash
tools/unity.sh test edit
tools/unity.sh test play
```

For full release verification, see [docs/guides/TESTING_AND_QA.md](docs/guides/TESTING_AND_QA.md) and [docs/guides/BUILD_AND_DEPLOY.md](docs/guides/BUILD_AND_DEPLOY.md).
