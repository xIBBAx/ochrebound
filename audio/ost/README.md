# Ochrebound OST

The original score, and the archive of its masters. How each piece is used, with every measurement, is in [docs/AUDIO.md](../../docs/AUDIO.md); the numbers themselves are in `analysis.json`.

| File | Track title | Used for | Length |
| :--- | :--- | :--- | :--- |
| `ochrebound_menu_theme.ogg` | OCHRE-01 The Colossus Rests | The title page (web: `music/menu.m4a`) | `2:37.80`, loops |
| `ochrebound_street_theme.ogg` | OCHRE-02 The Old Quarter | The street by day (`Resources/Audio/street_theme.ogg`) | `2:35.85`, loops |
| `ochrebound_night_theme.ogg` | OCHRE-03 Night of the Basin | The street by night (`Resources/Audio/night_theme.ogg`) | `2:29.33`, loops, 56 bars |
| `masters/ochrebound_night_theme.flac` | the same, lossless | The night theme's master | `2:29.33` |
| `ochrebound_film_score.ogg` | OCHRE-05 Beneath the Ochre Arch | The first opening score, kept in the Sound Folio | `2:27.15` |

The opening film's score, OCHRE-04 Beyond the Cloud Citadel, is kept as `Resources/Audio/cloud_citadel.ogg`. Until 10 Dec 2026 this page gave its name to `ochrebound_film_score.ogg`; measured against the two recordings, that file is Beneath the Ochre Arch.

The title and street themes were approved by Ibrahim Sultan on 28 Nov 2026 and mastered with `ffmpeg`: silent tails trimmed, a `5 ms` fade in and an `80 ms` fade out at the loop cut, and flat gain to `-16.5 LUFS`. The night theme (10 Dec 2026) is mastered by `tools/audio/ingest_night_track.py` to `-18.0 LUFS` and `-1.8 dBTP`; what it measured is in `night_theme_report.json`. The lo-fi track (`Resources/Audio/lofi_again.ogg`, CC0) is untouched.
