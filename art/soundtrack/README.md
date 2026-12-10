# The Soundtrack's Jackets

`key/key_00.png` to `key_07.png` are the pictures on the eight jackets in the Sound Folio, 1254 x 1254, without lettering. They were made for Ochrebound by its owner's direction (10 Dec 2026): realistic, led by the characters, in the manner of a fighting game's poster.

| Key | Jacket | Made from |
| :--- | :--- | :--- |
| 00 | OCHRE-00 Ochrebound | Ishia and Kai, the King, the Queen and Orom-Bael as they are in the opening film and the street |
| 01 | OCHRE-01 The Colossus Rests | Orom-Bael asleep on the ridge, from the title page and the High Parapet |
| 02 | OCHRE-02 The Old Quarter | the street by day: the arcade, the awnings, the King's hand over the water |
| 03 | OCHRE-03 Night of the Basin | the same street after curfew: the moon, the listening-bell, the lit windows |
| 04 | OCHRE-04 Beyond the Cloud Citadel | the opening film's crossing and the citadel |
| 05 | OCHRE-05 Beneath the Ochre Arch | the film's bricked arch, opening |
| 06 | OCHRE-06 Ochre and Stone | the binder's bench: the Atlas, ochre pigment, the goggles |
| 07 | OCHRE-07 Lofi Again | Comma on the Presshouse counter |

The references were stills of the game itself (`Ochrebound > Soundtrack > Capture Real Scene Frames Only`) and of its own film. `tools/audio/build_soundtrack_covers.py` adds the lettering, the seal and the depth; see [docs/AUDIO.md](../../docs/AUDIO.md).

The machines' brass, oak, stone and wax parts (`unity/Ochrebound/Assets/StreamingAssets/soundtrack/parts`) were made the same way and cut out by `tools/audio/build_folio_parts.py`, which also measures each wheel's teeth so that the gears mesh.
