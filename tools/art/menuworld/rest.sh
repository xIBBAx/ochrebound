#!/bin/bash
# rest.sh [from step] [to step] : paintings -> what the engine draws, in the one order that works. After regrey.sh.
cd /mnt/d/ochrebound-handoff/menu360; P=~/.venvs/ochrebound/bin/python; FROM=${1:-1}; TO=${2:-99}; N=0
run() { N=$((N+1)); { [ $N -lt $FROM ] || [ $N -gt $TO ]; } && return; echo "== $N $* $(date +%T)"; $P tools/"$@" 2>&1 | grep -v WARN | tail -6; [ ${PIPESTATUS[0]} = 0 ] || { echo "FAILED at $N: $*"; exit 1; }; }
also() { { [ $N -lt $FROM ] || [ $N -gt $TO ]; } && return; echo "== $N+ $* $(date +%T)"; $P tools/"$@" 2>&1 | grep -v WARN | tail -4; [ ${PIPESTATUS[0]} = 0 ] || { echo "FAILED at $N+: $*"; exit 1; }; }
copy() { N=$((N+1)); { [ $N -lt $FROM ] || [ $N -gt $TO ]; } && return; while [ $# -gt 1 ]; do cp "$1" "$2"; shift 2; done; }
run row.py west            # 1  the row of houses, painted front on, into the west picture
run pier.py west           # 2  the bridge's far pier, whole
run houses.py              # 3  the same houses into the Sound picture
run pier.py sound          # 4
run bunting.py             # 5
run soundfix.py            # 5b  the half window over the awning, the banner's tassels
run filmsout.py            # 6
run life.py sound          # 7
copy up/films.png out/films.png   # 8
[ $N -lt $FROM ] || $P tools/storyfar.py 2>&1 | grep -v WARN     # 8b the Story page gets the whole distance behind the street
run fringe.py              # 9
run bake.py seen atlas     # 10
run wallcut.py             # 11
copy out/_a_col.png out/_s_col.png out/_a_ok.png out/_s_ok.png out/_a_fine.png out/_s_fine.png   # 12  so that what follows can be done again by itself
run patch.py               # 13
run walls.py               # 14
run plate.py               # 15
run row.py atlas           # 16
run legs.py                # 17
run weak.py                # 18
run tidy.py                # 19
run sills.py               # 20
run foot.py                # 21
copy out/_a_col.png out/_q_col.png out/_a_ok.png out/_q_ok.png   # 22
run quay.py                # 23
run lane.py                # 24
run paving.py              # 24b  one paving, from the lane's west end to where the Story painting takes over
copy out/_a_col.png out/_lane_col.png out/_a_ok.png out/_lane_ok.png   # 25  (piers.py works on a copy of this: legs first, one fill, then all of it)
[ $N -lt $FROM ] || { $P tools/piers.py legs && $P tools/fill.py && cp out/_lane_col.png out/_a_col.png && cp out/_lane_ok.png out/_a_ok.png && $P tools/piers.py && cp out/_a_col.png out/_b_col.png && cp out/_a_ok.png out/_b_ok.png; } 2>&1 | grep -v WARN     # 25b
run fill.py                # 26
[ $N -lt $FROM ] || { cp grey/shell_before_room.npz grey/shell.npz; $P tools/reroom.py && $P tools/view2/unseen.py && $P tools/relantern.py; } 2>&1 | grep -v WARN | tail -12     # 26a  the room's near walls, the lantern and its table get finer places on the page (the solid from before that: grey/shell_before_room.npz, written by the step that makes the solid)
run after.py               # 26b  things, wall, heads ...: laid on the finished page to the pixel (tools/eye.py)
for l in page.py "bake.py 192" whose.py relight.py lampmap.py; do run light/$l; done     # 26c  one light on the page, and the lamps' own map (tools/light)
run surfaces.py            # 27
also relief/sight.py       # 27b  what the paintings surely see, now that things stand out from the walls (tools/relief)
run under.py               # 28
run life.py masks          # 29
run skyplate.py            # 30
run cube.py                # 31
also storyair.py           # 31b  the sky on the Story page is that sky, and the small arch at its upper edge
run east.py                # 32
also endvaults.py          # 32b  the arches of the bridge past the last house of the street
echo "== done $(date +%T)"
