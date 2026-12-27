#!/bin/bash
# tail.sh [from step] : the page's last part alone, after a change of the solid's places on it (reroom.py) or of a part in after.py. Six minutes. Then um/import.sh "surfaces street light seen"
cd /mnt/d/ochrebound-handoff/menu360; P=~/.venvs/ochrebound/bin/python; FROM=${1:-1}; N=0
run() { N=$((N+1)); [ $N -lt $FROM ] && return; echo "== $N $* $(date +%T)"; $P tools/"$@" 2>&1 | grep -v WARN | tail -30; [ ${PIPESTATUS[0]} = 0 ] || { echo "FAILED at $N: $*"; exit 1; }; }
run light/page.py          # 1
run light/bake.py 192      # 2  the light on the solid
run light/whose.py         # 3
run after.py               # 4  carry, floor ... heads, inside
run light/relight.py       # 5
run light/lampmap.py       # 6
run bake.py seen           # 7
run surfaces.py            # 8
run relief/sight.py        # 9  what the paintings surely see, now that things stand out from the walls
run under.py               # 10
run world.py               # 11
echo "== done $(date +%T)"
