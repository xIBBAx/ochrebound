#!/bin/bash
# Repaint every world tile from the saved passes with a palette key (style.json class_color/meadow world_<layer>),
# three painters per layer, into art/build/world/<OUT>/<layer> (default frames_meadow), never over the shipped frames.
#   tools/art/world_repaint.sh [OUT]
cd "$(dirname "$0")/../.." || exit 1
PY=~/.venvs/ochrebound/bin/python
OUT=${1:-frames_meadow}
for L in ${LAYERS:-far mid near play fore props}; do
  [ -f art/build/world/passes/$L/meta.json ] || continue
  todo=$($PY -c "
import json
m = json.load(open('art/build/world/passes/$L/meta.json'))
import os
only = os.environ.get('ONLY_$L', '')
want = set(int(x) for x in only.split(',') if x) if only else None
print(' '.join(str(d['frame']) for d in m['drawings']
               if not os.path.exists('art/build/world/$OUT/$L/%03d.png' % d['frame']) and (want is None or d['frame'] in want)))")
  key=world_$L; [ "$L" = props ] && key=world_play
  echo "$L: $(echo $todo | wc -w) tiles ($key)"
  for w in 0 1 2; do
    sel=$(echo $todo | tr ' ' '\n' | awk -v w=$w 'NF && NR%3==w' | paste -sd,)
    [ -n "$sel" ] && $PY tools/art/paint.py art/build/world/passes/$L --out art/build/world/$OUT/$L --only $sel --classes $key > /dev/null 2>&1 &
  done
  wait
  echo "$L done: $(ls art/build/world/$OUT/$L | grep -c '^[0-9]*\.png$')"
done
echo REPAINT_DONE
