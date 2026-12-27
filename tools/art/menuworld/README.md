# The world round the title page (`tools/art/menuworld/`)

These scripts made every file in `unity/Ochrebound/Assets/StreamingAssets/menuworld/` and `Art/MenuWorld/`. They take a solid world, the paintings made over it, and the street's own plates, and they end in the packed pictures and meshes that Unity loads.

They are kept as the record of how each piece was made. They run in a bench folder outside the repository (`/mnt/d/ochrebound-handoff/menu360`), because the paintings, the depth pictures and the baked light together take tens of gigabytes. The first comment line of each file says what it does.

[How the turning title was made](https://docs.ochrebound.ibrahimsultan.com/craft/turning-title) tells the same story without the code.

## In the order of the work

| Step | Files | What comes out |
| :--- | :--- | :--- |
| 1. The solid | `blender/greybox.py`, `regrey.sh` | The loggia, the lane, the houses and the aqueduct in metres, and a clay picture with depth from every eye the menu has |
| 2. Its skin | `view/geo.sh`, `view/rp.sh`, `blender/shell.py`, `blender/rays.py`, `blender/repack.py`, `blender/shade.py`, `mend.py`, `world.py` | One closed shell cut into cells. Cells that the turns show from close by get more room on the page |
| 3. The paintings | `reg.py`, `regedge.py`, `regface.py`, `regshape.py`, `regview.py`, `snap.py`, `upscale.py` | Each painting fitted to the clay it was painted over, edge on edge |
| 4. The page | `rest.sh`, then `tail.sh` for its last part | One page of paint for the whole room. What no painting ever saw is filled from the same kind of surface next to it |
| 5. The street | `street/strip.py`, `street/scene.py`, `street/buildall.sh`, `street/ship.py`, `street/figures.py` | The flat street taken apart into 3D stalls, stairs, roofs and doors, each at its own depth and still carrying its own paint |
| 6. Things on walls | `relief/housefront.py`, `relief/lanehouses.py`, `relief/loggia.py`, `relief/join.py` | Shutters, sills, pots, vines and broken plaster that stand out from their walls |
| 7. Light | `light/page.py`, `light/bake.py`, `light/relight.py`, `light/lampmap.py` | Sky, sun and the four lamps, traced on the solid |
| 8. What moves | `life.py`, `water.py`, `ripple.py`, `nodrips.py`, `clouds.py`, `hung.py`, `soundcut.py`, `terracetown.py`, `washing.py` | Masks and pieces for wind, water, clouds, cloth and the open sky |
| 9. Packing | `pack.py` | The `.paint` files. `MenuWorldBuilder` reads them into Unity, and `OchrePaint.jslib` unpacks them in the browser |

## Checks

- `street/voids.py` looks at the standing street from every place along it and lists the openings that have no reason.
- `blender/holes.py` sends rays along every turn and reports any wall that is met from behind.
- `way/flow.py` measures how fast each of the 20 turns goes past the eye.
- `worst.py` lists the surfaces the turns show most that no painting covers.
