# Engine and tools research: Ochrebound

> **Historical Milestone 1 research (20 Nov 2026):** Written when evaluating Unity 6.3. Ochrebound now ships on Unity 6.6 (`6000.6.10f1`). See [docs/architecture/ARCHITECTURE.md](../architecture/ARCHITECTURE.md).


Researched 2026-11-20. Every claim below links to a page I read on that date, or is marked as verified locally.
**UNVERIFIED** means I could not confirm it from a primary source, so treat it as an open question.
Interpretations of legal text are mine. They are labelled as interpretations and are not legal advice.

---

## 0. Local baseline (not re-researched)

- Verified locally via Unity CLI 1.0.1 `unity releases`, 2026-11-20:
  - LTS: **6000.3.29f1** (6.3 LTS, newest LTS patch) and 6000.0.86f1 (6.0 LTS).
  - Newest supported non-LTS: 6000.6.10f1. Beta: 6000.7.0b10. Alpha: 7000.0.0a20.
  - Installed here: **6000.3.28f1**, with an assigned Unity Personal licence.
- Also verified locally on 2026-11-20 by reading the editor's own package manifest at
  `<unity-editor-dir>/Editor/Data/Resources/PackageManager/Editor/manifest.json`.
  Section 2 uses the versions from this file.

---

## 1. Unity 6.3 LTS: support, the next LTS, Unity 7

| Item | Fact | Source |
|---|---|---|
| 6.3 LTS launch | Announced 4 Dec 2025, with "two years of dedicated support". Enterprise and Industry get "an additional year of support (three years total)" | Unity blog |
| 6.3 LTS end of support | "Unity 6.3 LTS is supported until December 2027." endoflife.date: security support ends **4 Dec 2027**, extended LTS ends 4 Dec 2028 | Unity support page; endoflife.date |
| 6.0 LTS | "supported through October 2026". endoflife.date says it ended 16 Oct 2026, so it is now out of standard support | Unity support page; endoflife.date |
| LTS cadence | One LTS per year, each supported for two years | Unity support page |
| 6.7 = next LTS? | **Yes, by Unity staff wording.** The breaking-changes post (RichardFine, 22 Oct 2026) refers to the "6.7 LTS" lifetime as **end of 2028, or end of 2029 for Extended LTS**. It also says 6.7 LTS is the last release with Enlighten Realtime GI and the Intel Mac Editor. The beta thread links a "6.7 (LTS) Beta Sweepstakes" | Unity Discussions |
| 6.7 LTS release date | **UNVERIFIED.** No official date found. The 6.7 public beta opened 17 Sep 2026. Latest beta today is 6000.7.0b10, and the beta page mentions "Fixed in 6000.7.0f1" but gives no timing | Unity Discussions; Unity beta page |
| Unity 7 | "Unity 7 will enter early Beta testing in December, with the Full Release scheduled for Q1 2027" (press release, 20/21 Jul 2026). Unity calls it "a direct continuation of the Unity 6 architecture" | Unity news; Unite Seoul recap |
| Unity 7 breaking changes (2D-relevant) | The Editor moves to CoreCLR. The Built-in RP is removed. **The 2D Pixel Perfect package will not work in 7.0**: "Remove this package and use the URP Pixel Perfect Camera component instead". Some serialization warnings become errors, for example `[SerializeReference]` on a type that is not `[Serializable]`. Render graph Y-flip handling changes | Unity Discussions |
| 6.6 / 6.7 features (dates unconfirmed) | Unite Seoul (21 Jul 2026) showed Physics Core 2D (multi-threaded, on Box2D v3), RenderSprite APIs ("render thousands of sprites without GameObject overhead", compatible with 2D lights, Sprite Masks and the SRP Batcher) and a new 2D profiler. **Which release ships these is UNVERIFIED.** Fast Enter Play Mode becomes the default for new projects from 6.6 | Unite Seoul recap |

### 6000.3.29f1 release notes (released 19 Nov 2026): items relevant to 2D or URP
- **URP:** Fixed Shadow Caster 2D on a Sprite Skin keeping the unflipped shadow after the sprite was flipped (UUM-158409). This matters for a character that flips to face left and right.
- **2D:** Fixed a LineRenderer or TrailRenderer with Mask Interaction None being clipped by a Sprite Mask (UUM-158602).
- **2D:** Fixed sprites and UI not rendering on some OpenGL ES devices with a particular 2D Renderer Depth/Stencil Buffer setting (UUM-159093).
- **2D:** Fixed a crash in `SpriteShapeUtility.Generate` (UUM-156213). The notes say that API "will be deprecated in an upcoming version", and point to `SpriteShapeGenerator.cs` in the Sprite Shape package for future use.
- **URP:** Fixed multi-display support in standalone URP 2D and 3D apps (UUM-155833). The remaining fixes are for the Forward+/Deferred+ path, a WebGL light shape bug, and the Render Pipeline Converter losing prefab changes (UUM-160400).
- **SRP Core:** Fixed Render Graph closing a native render pass after 8 raster passes (UUM-158401).
- Known issues: two Mecanim crashes involving the legacy Animation component (UUM-161463, UUM-161382).
- No package bumps for the 2D, URP, Cinemachine or Input System packages in this patch.

**Sources**
- https://unity.com/releases/unity-6/support
- https://endoflife.date/unity
- https://unity.com/blog/unity-6-3-lts-is-now-available
- https://discussions.unity.com/t/planned-breaking-changes-in-unity-7-0/1740094
- https://discussions.unity.com/t/unity-6-7-beta-is-now-available/1736830
- https://discussions.unity.com/c/unity-editor/product-update/205
- https://unity.com/releases/editor/beta
- https://unity.com/news/unity-7-roadmap-revealed-at-unite-seoul
- https://unity.com/blog/unite-seoul-keynote-2026-recap
- https://unity.com/releases/editor/whats-new/6000.3.29f1

---

## 2. Package versions for Unity 6.3 (editor 6000.3)

The "6.3 list" column shows the major.minor version that the Unity 6.3 manual links for each package. The "latest patch" column comes from each package's changelog. The "editor default" column is the `version` field in the local 6000.3.28f1 editor manifest.

| Package | 6.3 list | Latest patch (changelog date) | Editor default (local) | Notes |
|---|---|---|---|---|
| com.unity.render-pipelines.universal | 17.3 (core) | n/a | 17.3.0 | Core package: "distributed alongside each version of the Unity Editor". "You can't pick different versions of core packages" |
| com.unity.shadergraph | 17.3 (core) | n/a | 17.3.0 | Core |
| com.unity.render-pipelines.core | 17.3 (core) | n/a | 17.3.0 | Core |
| com.unity.2d.sprite | 1.0 (core) | n/a | 1.0.0 | Core, built in |
| com.unity.2d.tilemap | 1.0 (core) | n/a | 1.0.0 | Core, built in |
| com.unity.test-framework | 1.6 (core) | 1.6.0 (2025-08-11) | 1.6.0 | Core |
| com.unity.2d.animation | 13.0 | 13.0.6 (2026-08-05) | 13.0.6 | Docs table: 13.x.x is for 6000.3 |
| com.unity.2d.psdimporter | 12.0 | 12.0.2 (2026-04-29) | 12.0.2 | |
| com.unity.2d.spriteshape | 13.0 | 13.0.0 (2025-07-17) | 13.0.0 | |
| com.unity.2d.tilemap.extras | 6.0 | 6.0.3 (2026-08-05) | 6.0.3 | |
| com.unity.2d.aseprite | 3.0 | 3.0.2 (2026-04-29) | 3.0.2 | |
| com.unity.inputsystem | 1.20 | 1.20.1 (2026-10-05) | 1.20.1 | |
| com.unity.cinemachine | **3.1** | 3.1.7 (2026-06-08) | **2.10.7** | Conflict, see below |
| com.unity.2d.pixel-perfect | 5.1 | not checked | 5.1.1 | Breaks in Unity 7. Prefer URP's Pixel Perfect Camera |
| com.unity.feature.2d (feature set) | n/a | n/a | 2.0.2 | Pulls in animation, pixel-perfect, psdimporter, sprite, spriteshape, tilemap, tilemap.extras, aseprite, 2d.tooling ("default" versions) |
| com.unity.2d.common / 2d.tooling | n/a | n/a | 12.0.4 / 1.0.4 | Dependencies |

- **Cinemachine conflict.** The 6.3 released-packages list links Cinemachine **3.1**, and the 3.1 docs say it is compatible with "2022.3 LTS and later". The local 6000.3.28f1 editor manifest bundles and defaults to **2.10.7**. The Cinemachine docs warn that "3.x architecture includes many breaking changes compared to Cinemachine 2.x". A new project should pin 3.1.x explicitly instead of taking the bundled 2.10.7.
- **Meaning of "Released".** The page calls these "fully supported packages that have undergone testing with a specific version of the Unity Editor" and "safe to use in production".

**Sources**
- https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe
- https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-core
- https://docs.unity3d.com/Packages/com.unity.2d.animation@13.0/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.2d.animation@13.0/manual/index.html (Unity version table)
- https://docs.unity3d.com/Packages/com.unity.2d.psdimporter@12.0/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.2d.spriteshape@13.0/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.2d.tilemap.extras@6.0/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.2d.aseprite@3.0/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.test-framework@1.6/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.inputsystem@1.20/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/InstallationAndUpgrade.html
- Local: the editor manifest path in section 0, plus `BuiltInPackages/com.unity.feature.2d/package.json`

---

## 3. URP 2D features for a hand-painted game (Unity 6.3)

### 3.1 Light 2D (component reference, 6000.3)
- **Types:** Spot (a cone from a point), Freeform (an editable polygon), Sprite (light in the shape of a sprite) and Global (no attenuation).
- **Global light limits:** Only "one global light per blend style and sorting layer". Global lights get no shadows, volumetrics or normal maps.
- **Blend Style:** Multiply, Additive, Multiply with Mask (R), Additive with Mask (R). The masked styles apply only where the sprite's mask map red channel is above 0.
- **Normal Map Quality:** Disabled, Fast ("can produce artefacts") or Accurate. **Normal Map Distance** sets the apparent distance between the light and the sprite.
- **Shadows:** Strength (0–1), Softness and Falloff Strength. **Volumetric:** Intensity (0–1) and Shadow Strength.
- Intensity above 1 with a Multiply style "will brighten sprites beyond their original color".

### 3.2 Normal maps and mask maps ("secondary textures")
- In the Sprite Editor, open the **Secondary Textures** tab and add `_NormalMap` (texture type Normal Map) or `_MaskTex` (Default, sRGB off). Each map must align to the sprite's UVs.
- Turn on Use Normal Map (Fast or Accurate) on the light, or choose a "with Mask (R)" blend style.
- Cost: a normal map "adds a depth pre-pass for each layer batch", which "can reduce performance".

### 3.3 Shadow Caster 2D (6000.3)
- **Casting Source:** Sprite Skin (the bounding box of its bones), Sprite Renderer (the shape from the Sprite Editor), Collider 2D, Shape Editor or None.
- **Casting Option:** Self Shadow, Cast Shadow (the default), Cast and Self Shadow, or None. Target Sorting Layers defaults to Everything.
- With Sprite Renderer as the source, Trim Edge defaults to 0.2 and Alpha Cutoff to 0.1.

### 3.4 Light textures, batching and Renderer 2D defaults
- "Each different blend style you use creates a new light render texture." Unity's advice: "use only one or two different blend styles in a scene".
- Sorting layers that need the same lights can share one light texture and one shadow texture (light batching). To inspect this, open **Window > 2D > Light Batching Debugger**.
- **Renderer 2D asset defaults:**
  - Light texture **Render Scale 0.5** of screen resolution.
  - **Max Light Render Textures 4**, **Max Shadow Render Textures 1**.
  - Default Material Type Lit, which assigns `Sprite-Lit-Default`.
  - Camera Sorting Layer Texture exposed as the shader variable `CameraSortingLayerTexture`.
  - HDR Emulation Scale.
  - A Depth/Stencil Buffer toggle; turning it off "can improve performance, especially on mobile".
  - Blend styles are configured per renderer: each has a Name, Mask Texture Channel and Blend Mode (Additive, Multiply or Subtractive).

### 3.5 Shader Graph sprite targets
- **Sprite Lit:** create it with Create > Shader Graph > URP > Sprite Lit Shader Graph. To light a custom sprite, wire Base Color, Alpha, Sprite Mask (from `MaskTex`) and Normal (Tangent Space) (from `NormalMap`). `Sprite-Lit-Default` already works with 2D lights.
- **Sprite Custom Lit:** "same Contexts and graph settings as the Sprite Lit", but "the compiled shader doesn't use a default lighting model". You write your own lighting.
  - Fragment inputs: Base Color, Sprite Mask, Normal (Tangent Space), Alpha, Alpha Clip Threshold.
  - Graph settings: Blending Mode (Alpha, Premultiply, Additive, Multiply), Depth Write, Alpha Clipping, Disable Color Tint, Sort 3D as 2D Compatible, Custom Editor GUI.
- **2D Light Texture node:** Documented for URP 16. There are "up to 4 textures each representing a blend style", and the Custom Lit target "does not sample the Light Textures" unless you use this node. **Whether the node exists and behaves the same in URP 17.3 is UNVERIFIED.**

### 3.6 Render graph in 6.3
- Unity staff post (17 Jul 2025): "Compatibility Mode is now hidden behind the `URP_COMPATIBILITY_MODE` compiler define". Projects opened in 6.3 start with Render Graph on. Compatibility Mode "will be removed in a future release very soon".
- Custom passes need `RecordRenderGraph`. Passes that only use `Execute` stop running.
- New in 6.3:
  - URP and HDRP share one Render Graph compiler.
  - `AddBlitPass` returns a builder.
  - Blits can target the backbuffer.
  - The Render Graph Viewer can connect to player builds.
- `ScriptableRenderPass2D` and `Universal2DResourceData` (access to the 2D light and shadow textures) appeared only in 6.4+ docs in search results. **I did not read them; their availability in 6.3 is UNVERIFIED.**

### 3.7 Sprite Atlas V2
- To switch on: back up V1 atlases, then go to Edit > Project Settings > Editor > Sprite Atlas > Mode and choose **Sprite Atlas V2 - Enabled**. The change is one-way: "You can't convert V2 assets back to V1". The V2 Inspector is the same as V1.
- The 6.3 LTS launch post adds a **Sprite Atlas Analyser**, which reports on atlas coverage, compression and wasted space.

### 3.8 Sprite Library and Sprite Resolver (2D Animation 13.0): frame-by-frame swapping
- A **Sprite Library Asset** groups sprites into Categories and Labels, and each Label references a single sprite. Variant libraries inherit from a Main Library.
- The **Sprite Library component** chooses which asset a hierarchy uses at runtime.
- The **Sprite Resolver** chooses a sprite by Category and Label.
- Sprite Swap supports "changing the rendered Sprite of a GameObject at runtime" and building animation clips by swapping sprites. Swapped skinned sprites "must have an identical skeleton".
- **Caveat:** if one clip in an Animator Controller animates `SpriteRenderer.sprite` and another animates the Sprite Resolver's sprite hash, "they will conflict with each other". Pick one approach per controller.
- 6.3 LTS post: 2D Animation got multithreading and cached deformed sprites for performance.

### 3.9 Other new 2D items in 6.3
- **Render 3D as 2D:** Mesh Renderer and Skinned Mesh Renderer can render with sprites in the 2D Renderer. With a compatible shader they receive 2D lights, work with Sprite Masks, and sort with sprites when Sort 3D As 2D is set on a Sorting Group.
- **Low-level 2D physics:** an integration of Box2D v3 under `UnityEngine.LowLevelPhysics2D`, with multi-threading, better determinism and visual debugging. The existing Rigidbody2D and Collider2D workflow continues alongside it.
- **Animator:** `ResetControllerState` on Animator and AnimatorControllerPlayable, for pooling.
- **Shader Graph:** a template browser, and Full Screen Pass material creation from the "New" dropdown.

**Sources**
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2d-index
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2d-index/2dlight-properties
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2d-index/secondary-textures
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2d-index/2d-shadows/shadow-caster2d
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2d-index/2d-light-batching-debugger
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2drenderer-data-overview
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2d-index/prep-shader
- https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/built-in/shaders-in-universalrp/prebuilt-shader-graphs-urp/sprite-custom-lit
- https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@16.0/manual/2d-customlit.html
- https://discussions.unity.com/t/render-graph-updates-in-unity-6-3/1668122
- https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/sprite/atlas/sprite-atlas-v2
- https://docs.unity3d.com/Packages/com.unity.2d.animation@13.0/manual/SpriteSwapIntro.html
- https://docs.unity3d.com/Packages/com.unity.2d.animation@13.0/manual/SLAsset.html
- https://docs.unity3d.com/Packages/com.unity.2d.animation@13.0/manual/SL-Resolver.html
- https://docs.unity3d.com/Packages/com.unity.2d.animation@13.0/manual/toc.html
- https://docs.unity.com/en-us/engine/6000.3/manual/whats-new/unity63
- https://unity.com/blog/unity-6-3-lts-is-now-available

---

## 4. Unity licensing in force today

| Topic | Fact | Source |
|---|---|---|
| Personal eligibility | "The Financial Threshold for Unity Personal is $200,000 USD for the most recent twelve (12) month period." It counts revenue **and funds raised**. Above the threshold "you may not use Unity Personal at all, even for internal projects or prototyping". Eligibility is checked on each day of use against the trailing 12 months | Editor Software Terms §1.1; Unity Personal page |
| Runtime Fee | Cancelled for games customers on 12 Sep 2024, "effective immediately" (CEO Matt Bromberg). Editor Terms §2.2: distribution "without royalty, revenue share, or a runtime fee" for Unity 6 or earlier projects | Unity blog; Editor Terms §2.2 |
| Splash screen | "The Made with Unity splash screen will become optional for Unity Personal games made with Unity 6" (Sep 2024). Support article (updated 20 Oct 2025): Personal users "can remove" it for Unity 6 builds (Player > Splash Image > Show Splash Screen), but not for earlier versions | Unity blog; Unity support |
| Attribution | Editor Terms §2.12: **if** a project "includes credits and attributions", it must display Unity's trademark and copyright notice | Editor Terms §2.12 |
| Consoles | Personal needs Pro or a platform holder's Preferred Platform key, plus platform-holder approval | Unity Personal page |
| Pro price | $2,200 per seat per year from 1 Jan 2025 | Unity blog |

### AI agents and automation: Editor Software Terms (last updated 16 Nov 2026)
- **§2.5 Unity Build Server** is expanded to cover "running automated processes on your Projects, including builds, testing, and tasks performed by AI agents acting on your behalf through Authorized Agentic Access".
  - Build Server use "must run without the Unity Editor graphical user interface".
  - "You may not use Unity Build Server with the Unity Personal tier".
- **"What's changed" note:** "The definition of 'Machine' now covers all tiers of the Unity Software and other headless modes".
  - §4 Machine includes anything configured to "(b) run the Unity Software in batch-mode or other headless mode that Unity Build Server unlocks".
- **§2.8 (concurrent use):** a seat may be used on one computer at a time, "with no more than three (3) concurrent instances of the Unity Editor on that computer". Third-party providers may not run the Editor except as your Authorized User.

### AI agents and automation: Unity Terms of Service (last updated 16 Nov 2026)
- **§17.2(ff):** access by "command line interface" or an "MCP client or server" is prohibited "unless such access is via Authorized Agentic Access".
- **§26 definition of Authorized Agentic Access:**
  - Access must be "routed through a gateway or interface operated or designated by Unity for such purpose", "including the Unity command line interface".
  - "agents and other automated callers that you operate are authorized for access through the Unity command line interface".
  - Unity "may modify, suspend or revoke any such authorization ... at any time".
- **§5 and §12.1:** you are responsible for any AI agent or MCP client acting through your account.
- **§17.2(dd):** no training of ML or AI models on Unity Offerings without prior authorization.
- **§17.2(ee):** no automated crawling of the Offerings for model training or knowledge-base replication.
- **§12.7:** Unity "will not use Project Materials to train machine learning or artificial intelligence models" unless you opt in.
- **Forum context (non-binding).** Unity's Principal Advocate (Mike-Geig) said on 6 Jul 2026 that the replies are not legal guidance. His statements:
  - Local tools that touch only your own files are "in the clear".
  - "If it is driving the Unity editor, that is where the terms come into play".
  - Cloning the documentation for agents "directly violates Section 17.2".
  - Agents reading engine source are "Definitely not allowed".

**Interpretation (mine, UNVERIFIED with Unity):** Driving the Editor through the official Unity CLI looks like the designated route under §26. It is unclear whether batchmode runs driven by an agent on a Personal seat count as Build Server use. §2.5 bans Build Server on Personal, while the Machine definition refers to headless modes "that Unity Build Server unlocks". Get a written answer from Unity before relying on unattended headless agent runs under Personal.

**Sources**
- https://unity.com/legal/editor-terms-of-service/software
- https://unity.com/legal/terms-of-service
- https://discussions.unity.com/t/new-terms-of-service-is-unity-restricting-local-ai-tools-and-ai-training/1724661
- https://unity.com/products/unity-personal
- https://unity.com/blog/unity-is-canceling-the-runtime-fee
- https://support.unity.com/hc/en-us/articles/212165803

---

## 5. Godot (for comparison)

- **Latest stable: Godot 4.7.2, 18 August 2026.** The 4.7 release came on 18 June 2026. There is no 4.8 stable or 4.7.3 on the release blog as of today. Licence: **MIT**.
- **2D lighting:** PointLight2D (point or spot), DirectionalLight2D, LightOccluder2D (polygon shadows, also usable inside TileMapLayer) and CanvasModulate for ambient.
  - Normal and specular maps come through a **CanvasTexture**.
  - Shadow filters: None, PCF5, PCF13.
  - Lighting is computed at viewport resolution.
- **Skeletal 2D:** Skeleton2D and Bone2D drive Polygon2D meshes with painted weights. The docs page is marked "not yet updated for Godot 4.7" and warns about manual rest-pose and bone syncing.
- **AnimationTree:** StateMachine (Immediate, Sync or At End transitions, `travel()` pathfinding), BlendTree (Blend2/3, OneShot, TimeScale), BlendSpace1D/2D, and root motion.

**Sources**
- https://godotengine.org/download/windows/
- https://godotengine.org/blog/release/
- https://docs.godotengine.org/en/stable/tutorials/2d/2d_lights_and_shadows.html
- https://docs.godotengine.org/en/stable/tutorials/animation/2d_skeletons.html
- https://docs.godotengine.org/en/stable/tutorials/animation/animation_tree.html
- Licence: GitHub API `repos/godotengine/godot/license` → MIT (read 2026-11-20)

---

## 6. Art tools

| Tool | Latest stable (date) | Licence or cost | Source |
|---|---|---|---|
| Krita | **5.3.4.1** (download page: "Released on: Wednesday, 7 October 2026"). 5.3.4 was announced 15 Sep 2026. 6.0.4 (the Qt6 line) ships alongside but is "more experimental"; the team says 5.3.4 is "suitable for productive work" | GNU GPL v3 | krita.org download page and 5.3.4 post |
| Blender | **5.3** (10 Nov 2026) is the latest stable. **5.2 LTS** (14 Jul 2026) is supported until Jul 2028; 4.5 LTS until Jul 2027 | GNU GPL ("Apart from the GNU GPL, Blender is not available under other licenses"; the repo ships the GPL v2 text) | developer.blender.org release notes; Blender COPYING |
| OpenToonz | **v1.8.0** (GitHub release, 19 Jun 2026) | Source under the New BSD License | GitHub API; opentoonz.github.io |
| Spine | **4.3.26** (7 Sep 2026); 4.3.95-beta also listed | Essential $69 or $99 and Professional $379 or $449. The page shows each pair without saying which is the sale price. Enterprise: $2,499 base plus $379 per user per year, required for businesses with more than $500k USD annual revenue (financing counts). A Spine licence covers using the Spine Runtimes in your games | esotericsoftware.com |
| Aseprite | **v1.3.18.6** (GitHub release, 22 Sep 2026) | Paid: $19.99 USD minimum on itch.io, which includes a Steam key and upgrades through v1.9. Covered by a EULA, not open source; the source may be compiled "only ... for your own personal purpose or to propose a contribution" | GitHub API and EULA.txt; itch.io |

**Sources**
- https://krita.org/en/download/
- https://krita.org/en/posts/
- https://krita.org/en/posts/2026/krita-5.3.4-released/
- https://developer.blender.org/docs/release_notes/
- https://projects.blender.org/blender/blender/raw/branch/main/COPYING
- https://projects.blender.org/blender/blender/raw/branch/main/doc/license/GPL-license.txt
- https://opentoonz.github.io/e/
- GitHub API `repos/opentoonz/opentoonz/releases/latest` (read 2026-11-20)
- https://esotericsoftware.com/spine-purchase
- https://esotericsoftware.com/spine-changelog
- GitHub API `repos/aseprite/aseprite/releases` and `contents/EULA.txt` (read 2026-11-20)
- https://dacap.itch.io/aseprite
- blender.org/download and blender.org/about/license returned HTTP 403 to automated fetches, so the Blender rows rely on developer.blender.org and projects.blender.org.

---

## 7. Platform feel: primary sources

### 7.1 Kyle Pittman, "Building a Better Jump" (GDC 2016, Math for Game Programmers)
This section comes from the speaker's own paper (PDF), downloaded from the Math for Game Programmers site and read in full.
- **Approach:** model the player as a projectile, design the arc on paper, then derive the constants. The talk assumes no drag.
- **Peak height h and time to peak t_h:**
  - `v0 = 2h / t_h`
  - `g = -2h / t_h²`
- **Foot speed v_x and horizontal distance to peak x_h** (since `t_h = x_h / v_x`):
  - `v0 = 2h·v_x / x_h`
  - `g = -2h·v_x² / x_h²`
- **Non-parabolic jumps:** build the path as "a series of parabolic arcs". At each break, keep position and velocity continuous and choose a new gravity. Examples in the talk:
  - fast falling (heavier gravity after the peak)
  - variable-height jumping (heavier gravity when jump is released)
  - double jumping
- **Integration:**
  - Euler is "Unstable".
  - RK4 is "Too complex for our needs".
  - Velocity Verlet: `pos += vel*dt + ½acc*dt²; new_acc = f(pos); vel += ½(acc+new_acc)*dt`.
  - With constant acceleration, `pos += vel*dt + ½acc*dt²; vel += acc*dt` is "100% accurate". When acceleration changes, the error is about `Δacc·dt²`.

### 7.2 Celeste forgiveness (Maddy Thorson / Extremely OK Games)
**Article "Celeste & Forgiveness"** (Maddy; the page shows no date):
1. Coyote time
2. Jump buffering ("you will jump on the exact frame that you land")
3. Halved-gravity jump peak, when jump is held
4. Jump corner correction
5. Dash corner correction
6. Semi-solid popping
7. Lift momentum storage (kept "for a few frames" after the platform stops)
8. Wall jump from **2 px** away ("a quarter of a tile" at 320×180)
9. Super wall jump from about **5 px** ("I think it's 5 pixels")
10. Stamina refunds

The article gives no frame counts.

**Published `Player.cs`** (NoelFB/Celeste repo, MIT; units are pixels and seconds at 320×180):

| Group | Constants |
|---|---|
| Coyote time | `JumpGraceTime = 0.1f` s, about 6 frames at 60 fps |
| Jump | `JumpSpeed = -105` (negative means up); `VarJumpTime = 0.2` s (while jump is held, vertical speed is held at the jump speed); `JumpHBoost = 40` added in the move direction |
| Gravity | `Gravity = 900`. A multiplier of **0.5** applies when `|Speed.Y| < HalfGravThreshold (40)` **and** jump is held (or AutoJump) |
| Fall | `MaxFall = 160`; `FastMaxFall = 240` while holding down, reached at `FastMaxAccel = 300` |
| Run | `MaxRun = 90`, `RunAccel = 1000`, `RunReduce = 400`, `AirMult = 0.65` (air control) |
| Corrections | `UpwardCornerCorrection = 4` px; `CeilingVarJumpGrace = 0.05` s; `WallJumpCheckDist = 3`; `DashCornerCorrection = 4` |
| Dash | `DashSpeed = 240`, `DashTime = 0.15` s |

- **Derived (my arithmetic, not a published figure):** a fully held ground jump rises about 21 px during VarJumpTime, plus about 5.2 px decelerating from 105 to 40, plus about 1.8 px at half gravity. That totals **≈ 28 px, about 3.5 tiles of 8 px**.
- **Jump-buffer duration: UNVERIFIED.** The buffer lives in `Input.Jump` (Monocle `VirtualButton`), which is not in the published source. `Player.cs` only calls `Input.Jump.ConsumeBuffer()`.

### 7.3 Steve Swink, *Game Feel: A Game Designer's Guide to Virtual Sensation*
- Published by CRC Press, ©2009, 376 pp, ISBN 9780123743282 (from the Routledge URL).
- The Chapter 1 definition, read from a course-hosted copy of the chapter, is: "Real-time control of virtual objects in a simulated space, with interactions emphasized by polish."
- The three building blocks are real-time control, simulated space and polish.
- Swink's earlier article "Game Feel: The Secret Ingredient" (Gamasutra/Game Developer, 23 Nov 2007) lists six components: Input, Response, Context, Polish, Metaphor, Rules.
- **The perception and timing numbers in later chapters (for example around 100 ms or 240 ms) are UNVERIFIED.** Only Chapter 1 was read, and it contains no such numbers.

### 7.4 Unity fixed timestep and interpolation (6000.3 docs)
- **Time.fixedDeltaTime:** "The interval in seconds of in-game time at which physics and other fixed frame rate updates (like MonoBehaviour's MonoBehaviour.FixedUpdate()) are performed". It scales with `Time.timeScale`.
  - Set values are quantized; they "can differ by a single bit".
  - The **default 0.02 s (50 Hz)** is stated in the 6000.0 physics-frequency page. The 6000.3 Time settings page lists no defaults.
- **Fixed-update scheduling:** a fixed update "always needs a frame to run in". At a low frame rate, a backlog of fixed updates runs in the next frame. At a high frame rate, "each frame has one fixed update or none at all".
  - Example from the page: at 0.02 s and about 128 fps, a fixed update runs "every two or three frames".
  - **Maximum Allowed Timestep** caps how much simulation Unity catches up.
- **Rigidbody2D.interpolation:** useful "when the graphics update is much more frequent than the physics update", to avoid jerky "hops".
  - Interpolate smooths from previous positions.
  - Extrapolate predicts the next position.
- **Physics 2D Simulation Mode:**
  - Fixed Update runs right after `FixedUpdate`.
  - Update runs right after `Update`, with optional sub-stepping and Min Sub Step FPS.
  - Script runs on `Physics2D.Simulate`.
- **Trade-off:** a smaller Fixed Timestep is "more accurate and stable" but uses more CPU. A larger one risks "tunneling or ... jittery movement".
- Reading input in `Update` and applying it in `FixedUpdate` is common practice. The 6000.3 fixed-updates page does not state it, so treat it as convention, not documentation.

**Sources**
- http://www.mathforgameprogrammers.com/gdc2016/GDC2016_Pittman_Kyle_BuildingABetterJump.pdf
- https://www.gdcvault.com/play/1023559/Math-for-Game-Programmers-Building
- https://maddymakesgames.com/articles/celeste_and_forgiveness/index.html
- https://github.com/NoelFB/Celeste/blob/master/Source/Player/Player.cs (read via GitHub API)
- https://github.com/NoelFB/Celeste/blob/master/Source/Player/Readme.md
- https://www.routledge.com/Game-Feel-A-Game-Designers-Guide-to-Virtual-Sensation/Swink/p/book/9780123743282
- https://puccjogos.github.io/balanceamento-2017-1s/materiais/GameFeel_Chap1.pdf (third-party course copy of Chapter 1)
- https://www.gamedeveloper.com/design/game-feel-the-secret-ingredient
- https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/time/fixeddeltatime
- https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/rigidbody2d/interpolation
- https://docs.unity.com/en-us/engine/6000.3/manual/scripting/managing-time-and-frame-rate/fixed-updates
- https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-settings-reference/comp-manager-group/class-time-manager
- https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-settings-reference/comp-manager-group/class-physics2dsettings
- https://docs.unity.com/en-us/engine/6000.0/manual/physics-section/physics-overview/physics-optimization/cpu/frequency

---

## 8. Open questions (UNVERIFIED)
1. The release date of Unity 6.7 LTS (expected before Unity 7's Q1 2027 release; no official date).
2. Which release ships Physics Core 2D, the RenderSprite APIs and the 2D profiler.
3. Whether URP 17.3 has the 2D Light Texture node, and whether `ScriptableRenderPass2D` and `Universal2DResourceData` are available in Unity 6.3 (resolved on Unity 6.6 `6000.6.10f1`).
4. Whether agent-driven batchmode Unity on a Personal seat counts as Build Server use (Editor Terms §2.5 and §4). Ask Unity in writing.
5. The Celeste jump-buffer duration.
6. Swink's numeric perception thresholds (later chapters not read).
7. Which Spine price in each pair is the current list price.
