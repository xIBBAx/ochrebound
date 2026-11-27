# Street props along the children's lane (audit, 27 Nov 2026)

Owner steer (27 Nov): "curve around the props, step behind the deep ones (the well, crates, carts, stalls), real
occlusion, no clipping". Audited on the 22 street stills (`D:\ochrebound-tools\um\live\shots\fresh9`, cams 7.6-54.4 m,
lane band sheets in the session scratchpad) and on the painted planes.

What the paintings are: in Panels 2-4 the street is a narrow paved walkway along the aqueduct's deck. The children's lane
already runs at its front edge (canvas y 1525; 1543 in Panel 4, `HeroFrameBuilder` "the children's lane"). In front of
it is the deck's coping and the drop to the arches; behind it, at canvas y ~1505-1515, the props stand against the shop
fronts and house walls. A prop with a wall or a shop directly behind it has no floor behind it: walking "behind" it would
put the children inside the wall or the shop. Only where the back of the walkway opens can they pass behind.

| Panel | Prop (cam where seen) | Stands | Children |
|---|---|---|---|
| 1 | press stall: papers, the pressman (7.6-10) | shop front | in front (front edge) |
| 1 | the Door's stair: rocks, grass, pots (10-17) | the stair itself | climb it (physics steps) |
| 2 | forge: anvil and stump, coal baskets, tool rack (13.5-22) | forge front | in front |
| 2 | carpenter's bench, wheel, timber (17.5-27) | shop | in front |
| 2 | porter's flour sacks and the porter (17.5-30) | his lane is IN FRONT of theirs (canvas 1536), drawn at orders 20-23 | already pass behind him and his sacks |
| 2 | bakery: bread table, baskets, oven (22.5-32) | shop front | in front |
| 3 | scribe's stall (30-37.5) | shop | in front |
| 3 | potted tree by the arch (30-37.5) | against the wall left of the arch | in front |
| 3 | **the well: posts, beam, rope, bucket, stone base, ring stones, big amphora, small pot (32.5-40)** | **free-standing in front of the arch's steps, paving behind it** | **pass BEHIND it** (below) |
| 3 | potter's stall, amphorae, wheel (35-42.5) | shop | in front |
| 3 | dyer's cloths, barrels, baskets (37.5-47.5) | against the wall | in front |
| 3 | the great stair up and its planter (40-47.5) | the stair's foot | in front |
| 4 | kiln and its bread (42.5-52.5) | house front | in front |
| 4 | binder's stall, trestles (45-54) | shop | in front (lane at the walkway's front edge, 1543) |
| 4 | reader's bench, flower pot, lantern (50-54.4) | against the wall | in front |

The well (Panel 3, world x 33.9-36.4 m): `World.StreetDepthLane` arcs the lane 0.27 m up the paving (canvas 1525 -> 1462)
over 0.52 m in and out (Art/HeroFrame/lane.json, Panel 3 canvas x 1265-1850), the body 3.5 % smaller back there; the well
is cut out of the shipped street plane by `tools/art/occluders.py well` (SAM 2.1, pixel for pixel, order 15 over the
children's 9-10; the bucket raised to 16) so its rim, base and posts hide their legs; they glance at it as they come up;
shadow, dust and footstep flecks follow the drawn feet; a rigid lean (<= 1.5 deg) and turn (<= 3.5 % narrower) only
while the lane bends. Kai takes the same arc a step behind (the depth is the street's, by x); physics, spacing (>= 0.85 m)
and jumps are untouched, and nothing collides with the well (no collider: no snagging).

Checked on production (27 Nov 2026, Workers 70902c99 = 04162ffc, the owner's Chrome, headed, GPU): one continuous walk
east through all four panels and back west, a frame every ~150 ms (542 frames, 0 console errors, 0 failed requests;
`/mnt/d/ochrebound-tools/winnode/prop_strips.js` + `prop_strips.py`, strips in `winnode/out/prod_props_7090`). Every
prop in the table above stays where the table says: the children pass in front of every shop, stall, stair and kiln
(their lane is the walkway's front edge, so nothing of those can overlap them), and behind the well's rim, base and
posts both ways; a jump at the well from behind it lands back on the curved lane (`well_proof.js ... jump 20200`,
`winnode/out/prod_jump_7090`). Spacing is measured separately, in the editor's Play mode on the same route (kai_test:
minimum gap 0.850 m, 0 frames under it).
