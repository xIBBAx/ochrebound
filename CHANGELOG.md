# Ochrebound changelog

## 28 December 2026

[Play Ochrebound](https://ochrebound.ibrahimsultan.com/) · [Game source at 6d9fd826](https://github.com/xIBBAx/ochrebound/tree/6d9fd826de00878c19fcd5d57a9d5122118f42b0) · [Changes since the previous build](https://github.com/xIBBAx/ochrebound/compare/85397573...6d9fd826)

### The menu turns as you move down it

- Move to a line of the menu and the view turns towards it, whether you use keys, a pointer or a controller. The menu stays where it is.
- Press the line and its page opens there. Close the page and the menu comes back, still facing the same way.
- Escape on the menu looks back at the street.
- The turned views now load together with the street. Before, the menu was up for 17 to 23 seconds before anything could turn, and for minutes on a slow line. A press in that time only showed a note that faded.
- Each view stands clear of the menu: the giant, the whole open book, the bell and the magic lantern are in full sight beside it.

### A smaller download after an update

The game's data is cut where its content changes and every piece is kept under the name of what it holds. After an update your browser fetches only the pieces that are new. Between the last two builds that is 27 MB instead of 327 MB. The first visit is as large as before.

## 27 December 2026

[Play Ochrebound](https://ochrebound.ibrahimsultan.com/) · [Game source at 85397573](https://github.com/xIBBAx/ochrebound/tree/8539757308319ac3e29a3bfde360e2e849c0fcb8) · [Changes since the previous build](https://github.com/xIBBAx/ochrebound/compare/4ad98dfd...85397573)

### The title turns round

- Choosing a page turns you towards it. **Story Chapters** looks down the whole lane to the gate and the giant. **Options** lies on a ledge at your feet. **Sound Folio** hangs up to your left, under an arch with a bell. The films play on the wall behind you.
- Press Escape at any moment to turn back, even halfway round.
- **Wander** and the street you walk are unchanged.
- Under Reduced Motion the view changes beneath a short dissolve, without a turn.

### Water, wind and small lives

- The channel in the lane runs, quicker in the middle than along its stones. Drops fall from the arch and leave rings. Puddles tremble in the wind.
- One gust passes the leaves, the washing, the flags and the lamps in the order in which it reaches them.
- 24 clouds cut from the painted skies go by behind the roofs, the hills and the giant.
- Butterflies fly by day, moths and fireflies at night. Leaves land on the lane, lie there and are taken on.
- At **Early Morning** mist lies in the lane: a breath over the stones near you, thick where they run towards the gate. It drains away over four seconds when you choose another hour.
- The sun on the channel throws moving light up into the arches under the street. The awning next door swings with the gusts, and the air trembles a little over the forge and the oven.

### What changed under the hood

The page now links the engine's shader programs while the street downloads. On a first visit the engine used to wait 10 to 25 seconds in all for its 52 programs, and the title stood still meanwhile. The same links now take 94 ms, measured on a GTX 1660 Ti laptop.

A picture of the turning title that stalls or breaks off on its way is now asked for again, up to seven times in all. Before, one lost file left that visit without the turn.

[How the turning title was made](https://docs.ochrebound.ibrahimsultan.com/craft/turning-title)

## 17 December 2026

[Play Ochrebound](https://ochrebound.ibrahimsultan.com/) · [Game source at 2f94c224](https://github.com/xIBBAx/ochrebound/tree/2f94c224cea384337febf189984b785987e88788) · [Changes since the previous build](https://github.com/xIBBAx/ochrebound/compare/717c72d19caea297c768ecc7886781e276fc40bb...2f94c224cea384337febf189984b785987e88788)

### From the title to the street

- **Wander** keeps the print shop and bridge in frame on wide windows. At 2560 × 1187 the old camera exposed the left edge of the painted street. The camera now follows the edge of the artwork as it settles. The painting is unchanged.
- **Sound Folio** opens through the original pencil drawing. Press Escape during the first part of the turn to reverse it. Focus returns to Sound Folio. Reduced motion shortens the turn.
- The browser tab reads **Ochrebound**. The links beneath Options keep their keyboard focus outline. Hovering over GitHub no longer draws a line under the link or the dot beside it.
- A tap made while Ishia is showing a stall cannot trigger a second action when play resumes. A postcard that has finished rendering can still be saved.
- The opening film remains available from the title. To play it before each walk, choose **Options**, then **Display & Sound**, set **Opening film** to **Play** and save.

### What changed under the hood

The browser checks the display again when the first few refreshes give an incomplete reading. This keeps a short first interval from making the game draw only once every three refreshes. Unity prepares the street lighting before the first walk past the presshouse. The Folio prepares its shaders in advance and brings in the artwork one layer per frame.

| Local comparison | Before | This build |
| :--- | ---: | ---: |
| Longest first Folio callback at 2560 × 1187 | 308.3 ms | 37.5 ms |
| Longest gap walking past the presshouse by day | 97.2 ms | 27.8 ms |
| Longest gap walking past the presshouse at night | 90.3 ms | 27.9 ms |

**Loading the page and entering Wander are separate waits.** One new production visit took 244 seconds to reach the menu, with the game data arriving at 229 seconds. A reload in that browser took 15.6 seconds. A second fresh browser showed the menu within 48 seconds. From the ready menu, Wander took 1.52 seconds to hand over control on the first visit.

The frame measurements describe specific runs on a GTX 1660 Ti laptop. At native 3840 × 2160 with 4× MSAA, median GPU time met the 14.7 ms target in all six scenes. The highest median was 14.29 ms on the night street.

**Known timing issue.** A cold Wander start can still miss a frame at native 4K. Across two sets of pointer, Enter and Space starts in daylight and at night, 12 of 12 starts at 1440 × 900 and 7 of 12 at 4K met both frame limits. The limits are 18.5 ms at the 99th percentile and 24 ms at peak. A separate 4K night check measured 20.8 ms at the 99th percentile. The first Folio turn can also take longer at 4K.

[How to reproduce these checks](docs/guides/TESTING_AND_QA.md#title-and-first-walk)

## 16 December 2026

[Game source at 717c72d1](https://github.com/xIBBAx/ochrebound/tree/717c72d19caea297c768ecc7886781e276fc40bb)

- The title opens on the Old Quarter. **Wander** takes you into the street by default. **Opening film** plays the original film on request.
- Activating a title action makes a brief mark and plays its own cue. Wander has a low thump. Moving the pointer between choices keeps the quieter selection behavior.
- Mist parts around the children as they walk, jump and Stitch, then settles when they stop. Ishia appears during a stall and leaves when control returns.
- Twenty illustrated marks appear across the title, controls and Sound Folio. Nineteen are available to Unity. Share belongs to the browser. The viewfinder and postcard still use **V** and **P**.
- The giant animations upload each new drawing once. Repeated display frames reuse the drawing.
