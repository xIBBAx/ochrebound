# Sound and Score: How It Works

Every piece of music in Ochrebound, how the street moves between its day and its night, and the Sound Folio, the room on the title page where all of it can be played. The [sound effects production notes](SFX_PRODUCTION.md) cover the live Foley bank and place beds.

## The catalogue

Key, tempo, loudness and length are measured from the recordings by `tools/audio/analyze_music.py` (results in [`audio/ost/analysis.json`](../audio/ost/analysis.json)). `SoundtrackAssetTests` fails if this catalogue in code says anything else.

| No. | Title | Where it plays | Key | BPM | LUFS | LRA | True peak | Length | Machine |
| :--- | :--- | :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- |
| OCHRE-00 | Ochrebound | the bound folio: all seven in order | | | | | | | The Bound Train |
| OCHRE-01 | The Colossus Rests | the title page | E major | 72 | -16.5 | 9.8 | -4.5 | 2:37.8 | The Proof-Seal Astrolabe |
| OCHRE-02 | The Old Quarter | the street by day | E flat minor | 88 | -16.5 | 6.2 | -3.4 | 2:35.9 | The Aqueduct Water-Clock |
| OCHRE-03 | Night of the Basin | the street by night | E flat minor | 90 | -18.0 | 7.9 | -1.8 | 2:29.3 | The Curfew Escapement |
| OCHRE-04 | Beyond the Cloud Citadel | the opening film | D minor | 124 | -16.5 | 6.3 | -4.5 | 1:02.6 | The Stone Compass |
| OCHRE-05 | Beneath the Ochre Arch | the first opening score, since replaced | D Dorian | 74 | -16.5 | 7.5 | -4.3 | 2:27.2 | The Ink Roller |
| OCHRE-06 | Ochre and Stone | the Field Guide | F major | 60 | -16.0 | 3.8 | -3.2 | 2:56.0 | The Thread-Wheel |
| OCHRE-07 | Lofi Again | the Lo-Fi Ambient choice | F Lydian | 60 | -19.5 | 3.9 | -0.6 | 1:27.8 | Comma's Metronome |

Everything plays back at one loudness, -16.5 LUFS: `SoundtrackCatalog.PlayGain` trims each piece at run time, so nothing jumps.

## Day, dusk and night

`Runtime/Core/Soundtrack/ScoreBlend.cs` decides, engine-free and tested; `Runtime/Game/Audio/StreetMusic.cs` plays.

- **The two themes share a tonic.** Both are in E flat minor, with six of their seven strongest notes in common (pitch-class correlation 0.88). Their tempos differ by 2.3 percent, so over a five-second cross they drift 111 ms apart: they cross at constant power, starting on a bar line, and are never beat-locked.
- **Dusk** lays a warm low-pass over the day's theme (7 kHz) and asks for the night's recording in the background.
- **Nightfall** crosses the two in five seconds, the filter sweeping down to 2.4 kHz and opening again. `ScoreClimate` waits 0.9 s for the hour to settle and has separate thresholds up and down (0.66 and 0.40), so pressing H through the hours never makes the music flap.
- **The night breathes.** The theme plays through, then leaves the crickets alone for 11 to 19 seconds and comes back at another four-bar phrase (`NightCycle`).
- **Morning** takes the day's theme up from the bar it stopped in.
- **Who has the floor** (`ScoreFloor`): the Listening Desk or a folio of the story takes the street's music down 4 dB; the title and the Sound Folio stop it where it is, and whoever closes last gives it back.

On the desktop the low-pass is an `AudioLowPassFilter`. A browser ignores that, so the web uses one Web Audio biquad in `Plugins/WebGL/OchreAudio.jslib`.

## Mastering the night theme

```bash
python -I tools/audio/ingest_night_track.py --source path/to/ochrebound_night.mp3
```

It writes the game's recording, the archive copy, the lossless master (`audio/ost/masters/ochrebound_night_theme.flac`) and `night_theme_report.json`, and stops with an error if a target is missed. Run `analyze_music.py`, `bake_envelopes.py` and `web_recordings.py` after it.

| | As supplied | Mastered |
| :--- | ---: | ---: |
| Integrated loudness | -13.1 LUFS | -18.0 LUFS |
| Loudness range | 13.8 LU | 7.9 LU |
| True peak | +0.2 dBTP, 56 clipped samples | -1.8 dBTP, none |
| Length | 159.3 s | 149.333 s: 56 bars, 6,585,600 samples |

The loop is the first 56 bars, with the first bar cross-faded out of the 57th. The join is not a click: its attack ranks 48th loudest of the piece's 56 downbeats, and the step across it is inside the ordinary range.

## Recordings, and what the web downloads

`Ochrebound > Soundtrack > Ensure Import Settings` (`Editor/SoundtrackImport.cs`) writes the import settings, and a test holds them there.

| | Editor and Windows | Web |
| :--- | :--- | :--- |
| The seven recordings | Vorbis 0.6, streamed from disk, loaded in the background | AAC 0.6, held compressed |
| The lo-fi track | as it has always been, so its loop stays gapless | the same |
| The jackets | 1024 px, BC7 | 256 px, BC7: the most the shelf shows |

The web build does not carry the five recordings a visitor may never hear. `OchreboundBuild.WebGLLiving` holds them out of `Resources` while it builds (`SoundtrackImport.WebHold`), and the player fetches each one the first time it is wanted (`ScoreRecordings.cs`) from `StreamingAssets/soundtrack/music`:

| Piece | Web copy |
| :--- | ---: |
| OCHRE-01 The Colossus Rests | 3.84 MB |
| OCHRE-03 Night of the Basin | 3.69 MB |
| OCHRE-04 Beyond the Cloud Citadel | 1.47 MB |
| OCHRE-05 Beneath the Ochre Arch | 3.59 MB |
| OCHRE-06 Ochre and Stone | 4.28 MB |

`tools/audio/web_recordings.py` makes them. The folio's pictures are fetched the same way. Keep `soundtrack` in the packager's `--streaming-dirs`; the packager ships that folder even when the list forgets it.

## The Sound Folio

Choose **Sound Folio** on the title page. The **Music** switch in Display & Sound controls the score and the Folio independently of **Sound Effects**. The **Soundtrack** row chooses the original score or the lo-fi track.

The web title reveals the pencil drawing before it calls `PageMode("soundtrack")`. Escape before that handoff reverses the turn and restores focus. After the handoff, `Runtime/Game/Soundtrack/SoundFolio.cs` handles the jacket and player. Back closes the jacket first, then returns to the title. `SoundFolioArt.cs` prepares the original artwork one layer per frame.

| Action | Keyboard | Pad | Pointer |
| :--- | :--- | :--- | :--- |
| Play, pause | Space, Enter | South | the word |
| The piece before, after | Left and Right, Q and E | LB and RB | the words, or a jacket on the shelf |
| Ten seconds back, on | A and D | LT and RT | drag along the line of ink |
| Louder, quieter; mute | Up and Down, W and S; M | D-pad; left stick press | the line; the word |
| This piece again, the whole folio, once through | R | West | the word |
| The jacket, full size | F | North | the jacket |
| Back | Esc, Backspace | East | the word |

It reads its keys only while it is open, and every other page and the street stay quiet behind it. Shutting it gives the title its own theme back from where it stopped, and lets every recording and picture go.

### The machines

One for each piece, never a disc (`SoundFolioStage.cs`). The wheels have weight (`Flywheel`), the reading arm is a damped hinge (`Hinge`), and what moves on the music reads a table baked from the recording: thirty rows a second, 21 columns (`bake_envelopes.py`, `SoundtrackEnvelope.cs`). A browser gives a Unity build no spectrum, so the same table drives the editor, Windows and the web. Nothing is allocated per frame.

### The jackets

Each is printed by `tools/audio/build_soundtrack_covers.py` from its key art (`art/soundtrack/key`, see [its notes](../art/soundtrack/README.md)): graded, lettered in struck metal from the game's own typeface, and sealed. It writes the 1024 px jacket and the layers that bring it to life in the folio (`Resources/Shaders/OchreLivingJacket.shader`): depth, smoke, sparks between the planes, cloth in the wind, the picture's lights on the bass, lettering in front. **Reduced Motion** and the Eco tier keep the printed jacket still.

### The Cover Studio

`Ochrebound > Soundtrack > Capture Real Scene Frames & Rebuild Covers` films thirteen 3840 x 2160 stills of the live street into `captures/soundtrack`, the references a jacket's key art is made from, and prints every jacket again. To change a jacket, replace its `key_NN.png` and choose **Rebuild Covers From Their Key Art**.

## Adding a piece

1. Put the recording in `Resources/Audio`, its row in `tools/audio/soundtrack.json` and its entry in `SoundtrackCatalog.cs`.
2. Run `analyze_music.py` and copy the measured key, tempo, loudness and length into the entry.
3. Run `bake_envelopes.py`, add the key art, run `build_soundtrack_covers.py`.
4. To leave it out of the web's first download, add its id to `ScoreRecordings.OnDemand` and run `web_recordings.py`.
5. Give it a machine in `SoundFolioStage.cs`, then run **Ensure Import Settings**.

The tests name whatever is still missing.

## Tests

| Suite | What it holds |
| :--- | :--- |
| `SoundtrackTests` (EditMode, engine-free, also in `tools/qa/cloud_check`) | the cross, its hysteresis and filter sweep, the night's phrases, ducking, the catalogue, the transport, the machines' weight, the envelope table |
| `SoundtrackAssetTests` (EditMode) | every file a piece needs, the measurements, the import settings, the web copies |
| `SoundFolioTests` (PlayMode) | opened from the title: every piece on its own machine, the transport, the poster, the way back with the title's music restored and no key still listening, and the web page's way in |
