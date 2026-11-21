#!/bin/bash
# Repaint (no re-render) a character's shipped clips from their saved passes, then repack:
#   tools/art/repaint.sh CHAR [clip1,clip2,...]     (default: every clip the packer ships)
# Use after a paint.py or style change; the Blender passes in art/build/CHAR/passes are reused as they are.
cd "$(dirname "$0")/../.." || exit 1
PY=~/.venvs/ochrebound/bin/python
C=$1; W=${PAINT_WORKERS:-5}
CLIPS=${2:-$($PY -c "
import sys; sys.path.insert(0,'tools/art'); import pack_unity as p; from pathlib import Path
print(','.join(sorted(d.name for d in Path('art/build/$C/passes').iterdir() if (d/'meta.json').exists() and d.name not in p.SKIP)))")}
for clip in ${CLIPS//,/ }; do
  d=art/build/$C/passes/$clip
  for w in $(seq 0 $((W - 1))); do
    sel=$($PY -c "import json;m=json.load(open('$d/meta.json'));print(','.join(str(x['frame']) for i,x in enumerate(m['drawings']) if i%$W==$w))")
    [ -n "$sel" ] && $PY tools/art/paint.py "$d" --only "$sel" > /dev/null 2>&1 &
  done
  wait
  $PY tools/art/paint.py "$d" --only 99999 > /dev/null 2>&1
  echo "repainted $C/$clip"
done
$PY tools/art/pack_unity.py "$C"
echo "REPAINT_DONE $C"
