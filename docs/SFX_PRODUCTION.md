# Sound effects production

The live street uses a recorded Foley bank for the children, local objects, work, nature and the distant cast. The bank is split into short contact cues, point-source effects and place beds. Gameplay owns timing and the camera owns the listening perspective.

## Edit session

1. Spot the build and establish what the player needs to hear, how close it is, when it starts and when it can overlap. See the [world audit](AUDIO_WORLD_AUDIT.md).
2. Select discrete takes. The eight ground pools use six independent hits apiece. Ishia's scarf and bright thread pull sit in a different register from Kai's jacket and heavier binding contact. Landings keep their contact, cloth and breath as separate mix elements. The Titan and court sources came from separate original performance reels.
3. Print 48 kHz masters. Apply material-specific high-pass cleanup, de-harshing, fades and subdued stone reflections. Retain longer equal-power joins for the place beds and remove the wrap discontinuity before export.
4. Measure the decoded Vorbis files. Review short-event quiet padding, integrated loudness, true peaks, residual DC, spectral energy and all loop seams. Each deployed asset has a SHA-256 in the report, and the suffix in its filename ties the browser cache to the delivered bytes.

The programmatic editing session is [audio_master.py](../scripts/audio_master.py). The [spotting recipes](../scripts/audio_spotting.json) hold take cuts and edit decisions. The private ledger and 24-bit masters stay in the studio. The [audio credit](AUDIO_CREDITS.md) applies to the sound production.

## In the game

| Mix surface | Timing |
| --- | --- |
| Music and Sound Effects | Independent settings in Display & Sound. Each previews immediately and Save persists the change on Unity and the web. Soundtrack still chooses Original Score or Lo-Fi Ambient. The Sound Folio retains its own transport. |
| The street with music off | The world mix rises by 3 dB over 600 ms. The score toggle opens and closes over 250 ms independently. |
| Siblings | Use the drawn contact, speed, vertical impact and actual stitch, stair, doorway and collision states. Six takes per surface give the siblings different samples and independent pitch and stereo variation. |
| Place and worker details | Brief or local cues use authored anchors. Nearby loops ease over 700 ms; the new weather bed starts before the outgoing one falls. Day, morning, dusk, overcast and night use separate stereo mixes. |
| Colossi | Voices follow the neck position along the parallax plane, behind a fixed acoustic depth. The listener follows the camera with a small bias toward Ishia. Air absorption, changing pan and a common basin return convey the distance. A major call can replace a quieter voice and gently give the score room. |
| Browser focus | The world holds one-shots when a frame stalls or the tab is hidden. Transfers can finish warming the cache, but a completed transfer cannot replay an event. A cinematic fade holds the shared output and restores its current settings. |
| Asset loading | No effects download from the title or spinner. Once the street starts, two concurrent transfers warm the selected hour, nearby takes and distant assets as they become relevant. The runtime caps decoded memory and limits competing voices on each bus. |

## Verification

Use Unity's EditMode and PlayMode suites and the web package under the shipped content policy. Move and release the controller with both audio settings, reopen the ledger after saving, and compare cold visits through the same browser and graphics renderer. Include the handheld gate and verify it makes no engine request.

The [decoded audio measurements](../qa/audio_qc_sheets/audio-qc.json) contain the release bank's complete asset checks. The corresponding proof sheets pair each waveform with its frequency distribution.
