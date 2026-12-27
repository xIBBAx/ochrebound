# Ochrebound world audio audit

Spotted against the published Wander branch at **3352b373**. The WebGL player loads **Boot** and **HeroFrame_OldQuarter**. The project also contains **CharacterSelect**, **GateRoom**, and **SunlitMargin**. These are retained earlier scenes. Their legacy sound banks and scene references remain relevant to editor builds.

The scene pass read object records, component GUIDs and parent transforms. It identified 386 sound-relevant or acoustic-context objects in Hero Frame, including 2 controllable bodies, 18 ground polygons/boxes, 4 colossi, 10 worker flipbooks, 1 live porter routine, 12 individual decorative birds, 3 pigeon flocks, 1 kiln-swift flock, 2 Titan bird/dust reactions, 6 flickering lights, 1 camera/listener, and 1 serialized music source. Multiple components can belong to the same object. The count also covers painted and night variants, so it is larger than the number of independent emitters.

## Movement and player actions

| Scene or action | Verified implementation | Spotting decision |
| --- | --- | --- |
| Ishia and Kai | Player starts at (7.42, 1.4678, 0). Kai starts at (6.21, 1.4678, 0). FrameAnimator stores left/right plants and CharacterAnimationDriver advances walk poses by distance. | Give each child distinct weight and clothing, with foot contacts bound to the same drawn pose. |
| Street cobbles, paving, bridge landing | The Hero Frame uses Physics2D ground colliders. FootstepSurfaceFX starts from Stone, checks named stair, landing and slope colliders, and resolves zone flags at each foot position. | Split stone and mortar stairs, with a quiet close stance. |
| Steps and grass | Named stair treads lead to the Door's grass landing and slope. The fig leaf zone covers x 12.6 to 15.8. | Distinct stair grit and grass; leaf brush as an occasional layer. |
| Timber | FootstepSurfaceFX marks wood zones at x 2.0 to 6.5 and 22.6 to 26.6. Legacy FoleyPlayer also detects bridge colliders by name. | Let the timber sound resonate under the heel, and bind intermittent timber movement near the carpentry and bridge. |
| Damp and dry ground | Wet cobble at the courtyard well, x 31.8 to 35.0. Dry chalk x 47.0 to 61.5. | Make the wet detail a short splash over a sole, and give the Scar its own granular ground. There is no separate traversable open water, deep mud or beach in Wander. |
| Jump, land and crouch | FootstepSurfaceFX emits separately from MovementModel jump and land counts, using impact for hard landings and a distinct crouch mode for gait. | Distinguish launch brush from landing mass, with velocity-driven level. |
| Binding stitch | One action in StitchStep performs both siblings' thimble/thread craft. Ishia starts; Kai's ink echo follows at the existing kaiBeat. It has a successful destination and a refusal path. | Two related signatures drawn from the same acoustic materials, with cue times tied to accepted movement. Canon provides no second personal cast or separate weave key. |
| Climb, home, rest and beckon | DepthClimbPath uses the drawn stair route, HomeArch stages entry/interior/exit, and StreetExpression owns rest, beckon, hour and wind. | Close breath, leather and cloth; soften the street at rest and the viewfinder and keep indoor air smaller. |
| Survey and observation | SurveyLantern, StreetInspections, ViewfinderMode, PlaceLedger and Postcard own light and observation. | Cloth or contact where an object is physically handled; retain quiet reading time. |
| Tremor | SeismicEmpowerment responds to GiantDirector's laugh and reports TremorRolled. The colossi themselves do not shake. | Place the low roll across the basin and any small rattles on the listener side. |
| Legacy stages | SunlitMargin has 10 InspectPoints, 8 InkmarkTokens, 3 PillarDoors, 5 WorkerAnimations, 8 Townsfolk, a bridge, a RhythmicProp and GiantStride. GateRoom and SunlitMargin use legacy FoleyPlayer. | Retain their scene compatibility and existing categories. The live route does not enter these scenes. |

## Workers and places

The live street's inspector prompts are independent of set dressing. The visible worker transform below is the scene's authored origin. A press or wheel should sound from its actor or machine, while a prompted paper sound belongs to the child or to the inspector's site.

| Audible site or actor | Scene anchor, state or source |
| --- | --- |
| Presshouse, platen, notice papers and binding | Press flipbook (0.644, 1.288), the Presshouse site x 4.46, scribe (29.528, 1.987), binder (47.193, 1.871) and reader (52.721, 1.584). Press contact is a hand screw and paper; no steam machinery. |
| Door of the Kiln and fig | Door lantern and hearth (13.536, 4.071), carved inspection x 13.70, fig leaves at the approach, one fig canopy near the stairs and further planted foliage. |
| Laundry Arch and home | Painted laundry at (16.781, 4.335), HomeArch has separate entry, interior and exit. Doorway air, hanging cloth and small indoor room are distinct from the street. |
| Smithy and carpentry | Smith flipbook (17.082, 1.502), forge (20.259, 3.034), inspection x 20.26, carpenter (20.773, 1.897). Smith sparks have authored BurstFrames. Other work textures use the actor's own activity window. |
| Porter and deliveries | PorterRoutine begins near (21.900, 1.880), then follows its work track. Nearby crate and timber use short discrete transients. |
| Bakery and balcony | Baker (27.039, 1.502), the hearth (29.085, 3.173), inspection x 29.09, balcony (30.834, 3.850). The lit façades follow household activity at night. |
| Market, well and sweep | Market flipbook (33.919, 2.927), well (33.917, 1.969), x 31.8 to 35.0 damp zone. The crowd, water and brush each occupy a different layer. |
| Potter, Dye-makers' Steps and High Parapet | Potter (35.794, 2.206), wheel inspection x 38.56. Stairs access the separate parapet view. Open wind replaces some street sound as the view climbs. |
| Atlas, Walled-up Arch and Eastern Scar | Atlas x 49.55 and arch x 59.95. The arch's own copy describes three beats then a long rest. Dust, stone reflections and air take over at the end of the street. |
| Aqueduct and basin | The King and Queen stand along the far arcade. Near water is the courtyard well. The upper channel carries a separate narrow distant water source. |
| Interior air and heat | Door, forge, oven, lanterns and chimneys; use a close hearth layer and smooth approaches. At curfew the forge is banked, the bakery shuts and households have their own light schedules. |
| Night watch | The night warden, household silhouettes and moving lanterns are part of NightOfTheBasin. They use restrained night movement and warm fire. |
| Ground birds, swifts and nocturnal life | Pigeon groups are anchored at (30.104, 5.180), (32.417, 3.003) and (38.372, 4.548). The swifts and basin flock have separate routes. TitanEcho scatters ridge birds. NightCreatures drives night ecology. The current NightStorm script renders two banks of mist. |
| Objects in older scenes | SunlitMargin still has the Saqiya waterwheel, notices, lanterns, three locked Pillars, inkmarks and Copyhouse-era worker categories. No live standalone shrine, fountain, market purchase or collectible trigger exists in the Wander scene. |

## Colossi and the listening position

The serialized camera is at (7.42, 3.8069, -10). The values below are straight-line distances from that pose to the serialized actor origins. They measure editor geometry before parallax, and the common z=0 is a drawing plane. On each camera move ParallaxLayer applies its authored factor; motion therefore changes the projected neck position. The acoustic implementation uses the moving neck anchor and an authored basin depth, with the camera/player blend in the near plane.

| Actor | Serialized origin | Distance from serialized camera | Verified scene activity |
| --- | --- | ---: | --- |
| Ashkar-Dun, Witness of the Scar | (15.0098, 7.4998, 0) | 13.09 units | Strictly culled Eastern Ridge actor, framed around street camera x 42 to 56. help_hum, help_watch, laugh_grin, laugh_roar and night_watch. Eerie, dry-throated vocal identity. |
| Orom-Bael, Watching Ridge | (47.7454, 7.7512, 0) | 41.73 units | Aqueduct along the northern ridge. help_hum, help_listen, help_shelter, laugh_grin, laugh_roar and night_breath. Warm, very heavy chest resonance. |
| The King | (47.1282, 8.1718, 0) | 41.18 units | Plane L2. Offers bread and water, idles, laughs and keeps vigil. |
| The Queen | (52.4415, 8.1847, 0) | 46.33 units | Plane L2. Fans the city, offers fruit and water, laughs and keeps watch. |

GiantDirector chooses helping animations from shuffle bags and exposes LaughBegan and LaughEnded. One actor notices or laughs at a time. It stops initiating laughs at curfew. Royal speech is wordless and deliberately indistinct from the playing bank of the basin.

## Existing music and delivery

* StreetMusic chooses the street score, night score or existing low-fi choice. It uses ScoreBlend, SceneLighting and NightCycle; the web's music veil uses the existing low-pass bridge.
* WorldSoundscape supplies synthetic web shoe and storm transients and low wind. It also layers the real night bed and the three older AAC place beds. The older authored FoleyPlayer, WorkerAnimation, GiantStride, PillarDoor and RhythmicProp one-shots are muted in code. The live scene has no Unity AudioMixer asset.
* GameSettings, SettingsService, WebOptions and the title's ochre.options localStorage entry are the settings authority. Before this pass, Soundtrack Off was part of the score selector; Sound Folio had its own transport gain and mute.
* The web wraps the title score in a gesture-unlocked audio player. The 62-second film and five-second stinger control engine audio around their cut. The Ishia loader is a visual transition and has no own SFX. The game ships at desktop WebGL resolutions with a handheld gate.
* The lighting states are Afternoon, Early Morning, Amber Dusk, Silver Overcast and Night. The engine uses eased light weights; Night controls curfew, windows, fauna and the existing music transition.

## Production method

Spot the build before opening the source pool. Each cue gets a job, emitter, interruption rule, mix priority and playback budget. Final assets come from material-specific selects, isolated vocal performances and layered effects edited against motion. Print a listenable reference and measure the decoded deliverable. Then work in the interactive mix and check the actual triggers, with score and world each soloed at least once.

A workstation such as REAPER handles spotting, takes, envelopes, render regions and revision. This pass uses the same edit steps with deterministic Python/SciPy sessions and FFmpeg, source and take records, lossless masters, encoded deliveries and proof sheets. The runtime maps switches, random containers, parameters and mixer buses to Unity and Web Audio. Wwise and FMOD are examples of middleware that expose those same controls.

* [REAPER User Guide](https://www.reaper.fm/userguide.php)
* [Wwise Project Adventure](https://www.audiokinetic.com/download/documents/WwiseProjectAdventure_en.pdf)
* [FMOD authoring and auditioning events](https://fmod.com/docs/studio/authoring-events.html)
* [FMOD profiling](https://fmod.com/docs/2.04/studio/profiling.html)
