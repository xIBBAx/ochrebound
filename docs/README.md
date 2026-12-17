# Ochrebound Documentation

Navigation index for Ochrebound's engineering guides, system architecture, story canon, licensing records, and illustrated development archive.

## Current release

[17 December changelog](../CHANGELOG.md) covers the first walk, Sound Folio, controls and the remaining native 4K timing issue. [Title and first walk](guides/TESTING_AND_QA.md#title-and-first-walk) describes the checks. The [original design brief](menu_revamp_spec.md) records the early layout targets.

## Field Guide

The public Field Guide is live at [docs.ochrebound.ibrahimsultan.com](https://docs.ochrebound.ibrahimsultan.com). It is a Mintlify site built from this folder, and [`.mintignore`](.mintignore) decides what it publishes: `docs.json`, `index.mdx`, `style.css`, `ochre.js`, `brand/`, `media/`, and the `start/`, `world/`, `craft/`, `web/` and `contribute/` sections. Everything else listed on this page stays GitHub reading only. A push to `main` publishes the guide.

## Developer Guides

| Document | Contents |
| :--- | :--- |
| [Development Setup](guides/DEVELOPMENT.md) | Unity 6.6 (`6000.6.10f1`), Python 3.12, Node.js 22, Git LFS setup, local run, and common issues |
| [Build and Deploy](guides/BUILD_AND_DEPLOY.md) | `OchreboundBuild.WebGLLiving`, `webgl_site.py`, NPOT-m4 BC7 rules, CSP hashing, and Cloudflare Workers |
| [Testing and QA](guides/TESTING_AND_QA.md) | EditMode and PlayMode suites, `verify_all.sh`, CI checks, tier parity, loader, and GPU checks |
| [Contributing](../CONTRIBUTING.md) | Code and shader conventions, `.meta` rules, project invariants, and pre-PR checks |
| [License](../LICENSE) | Split license: MIT source code, All Rights Reserved original artwork/story/score |
| [Code of Conduct](../CODE_OF_CONDUCT.md) & [Security Policy](../SECURITY.md) | Community standards and private vulnerability disclosure |
| [Working Notes (AGENTS.md)](../AGENTS.md) | Character maquette pipeline, numeric QA gates, and automation conventions |

## Architecture

| Document | Contents |
| :--- | :--- |
| [System Architecture](architecture/ARCHITECTURE.md) | Assembly boundaries, URP 2D shaders, `StitchInk`, `SettingsDomain`, `GameControls`, loader, and mobile gate |
| [Unity Project Layout](../unity/Ochrebound/Assets/Ochrebound/README.md) | Folder map for `Runtime/Core`, `Runtime/Game`, `Editor`, `Shaders`, `Resources`, `Art`, and `Tests` |
| [Tools Index](../tools/README.md) | CLI reference for `tools/web/`, `tools/art/`, `tools/qa/`, `tools/anim/`, `tools/blender/`, and `tools/unity.sh` |

## Illustrated Development Archive

Visual record of the shipped Old Quarter, character sheets, recovered early prototypes, shader breakdowns, cinematics, live captures, benchmarks, and audio mastering.

- [Archive Index](archive/README.md) (curated non-LFS assets in `docs/media/`, indexed in [MANIFEST.json](archive/MANIFEST.json))
- [I. The World Atlas](archive/world.md)
- [II. Ishia and Kai](archive/children.md)
- [III. Worlds That Came Before](archive/prototypes.md)
- [IV. Behind the Ink](archive/behind-the-ink.md)
- [V. Cinematic Archive](archive/cinematics.md)
- [VI. A Living World](archive/living-world.md)
- [VII. Engineering](archive/engineering.md)
- [VIII. Sound and Score](archive/sound.md)

## The Open Craft Skill

- [skills/ochrebound-2d-webgl-craft](../skills/ochrebound-2d-webgl-craft/SKILL.md): the project's web and painted-2D craft as an installable, MIT-licensed skill (install: `npx skills add xIBBAx/ochrebound`).

## Story, Art, and Licensing Specs

| Document | Scope | Status |
| :--- | :--- | :--- |
| [Story Bible](STORY.md) | Characters, rules of the Binding, Ochre Oath, thimbles, and multi-act outline | Active canon |
| [Master Narrative Bible](lore/OCHREBOUND_Master_Narrative.txt) | Extended Basin lore, Colossi, Kiln-Town, and act scripts | Active lore reference |
| [Art Direction](ART_DIRECTION.md) | Gouache/ink rules, `CinemaPrint`, wardrobe dyes, typography, and Titans | Active spec |
| [Cinematic Direction](CINEMATIC_DIRECTION.md) | Film language, caption rules, and `CinematicDirector` contract | Active spec |
| [Progression and Economy](PROGRESSION_AND_ECONOMY.md) | Inkmarks, Proof-Seals, and `SaveStore` invariants | Active core spec |
| [Sound and Score](AUDIO.md) | The catalogue, the day and night themes, the Sound Folio, its jackets and machines, and the audio tools | Active spec |
| [Asset Licenses](ASSET_LICENSES.md) | Upstream Unity packages, OFL fonts, CC0 audio/art, and MIT web libraries | Active provenance |
| [World Design (Sunlit Margin)](WORLD_DESIGN.md) | Stage 0 place names, architecture kit, and upgrade slots | Historical M1 spec (superseded by Hero Frame Old Quarter) |
| [Painterly Pipeline](PAINTERLY_PIPELINE.md) | 2D parallax value bands, lighting bible, and plane sorting | Historical Era-3 spec (evolved into Hero Frame) |

## Historical Milestone Logs and Research

Preserved at their original paths for traceability (some older scripts and code comments cite their section numbers):

- [Milestone 1 Execution Status](MILESTONE_1_EXECUTION_STATUS.md) and [Milestone 1 Checkpoint](MILESTONE1_EXECUTION_CHECKPOINT.md)
- [27 Nov 2026 Close-Out](STEER_2026-11-27_CLOSEOUT.md) and [22 Nov Storage Cleanup](STORAGE_CLEANUP_2026-11-22.md)
- [10 Dec 2026 Handoff: Chapters 1 to 3, The Desk Wakes and Things That Hold Weight](HANDOFF_2026-12-10_CHAPTER_ONE.md): what is on the branch, what was checked in the cloud, and the local test, build and deploy steps
- [Research: Engine and Tools](research/engine-and-tools.md), [Cinematic Direction Research](research/cinematic-direction-research.md), [Craft, Story, and Type](research/craft-story-type.md), and [Brands and Legal](research/brands-and-legal.md)
