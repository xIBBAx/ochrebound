#!/bin/bash
# joinall.sh : after lanehouses.py and/or loggia.py: both parts of the relief into one sheet and one set of meshes, the cards along the
# outlines, the world without what the relief replaces, what each painting sees with the relief in it, and the lamps on it. Play must be off
# (fringe.py writes into Assets). Then: um/import.sh "relief light seen"
cd /mnt/d/ochrebound-handoff/menu360; P=~/.venvs/ochrebound/bin/python; set -e
for s in tools/relief/join.py tools/fringe.py tools/world.py tools/relief/sight.py; do echo "== $s $(date -u +%T)"; $P $s 2>&1 | tail -3; done
echo "== glow $(date -u +%T)"; $P tools/relief/glow.py 200 2>&1 | tail -3; echo "JOINED $(date -u +%T)"
