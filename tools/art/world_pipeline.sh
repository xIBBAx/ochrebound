#!/bin/bash
# Render the world's depth layers on the GPU while three painters work through finished layers in parallel.
#   tools/art/world_pipeline.sh render   # GPU: every layer still missing its meta.json
#   tools/art/world_pipeline.sh paint    # CPU: paints each layer once its render is complete, skipping done tiles
cd "$(dirname "$0")/../.." || exit 1
PY=~/.venvs/ochrebound/bin/python
LAYERS=${LAYERS:-"far mid near play fore props"}
case "$1" in
  render)
    for L in $LAYERS; do
      [ -f art/build/world/passes/$L/meta.json ] && continue
      timeout 5400 blender -b art/source/world/margin_stage0.blend -P tools/blender/render_world.py -- $L 2>&1 | grep -E "^DONE|Traceback|Error:"
    done
    echo RENDERS_DONE ;;
  paint)
    for L in $LAYERS; do
      until [ -f art/build/world/passes/$L/meta.json ]; do sleep 5; done
      todo=$($PY -c "
import json, os
m = json.load(open('art/build/world/passes/$L/meta.json'))
print(' '.join(str(d['frame']) for d in m['drawings'] if not os.path.exists(f'art/build/world/frames/$L/{d[\"frame\"]:03d}.png')))")
      echo "$L: painting $(echo $todo | wc -w) tiles"
      for w in 0 1 2; do
        sel=$(echo $todo | tr ' ' '\n' | awk -v w=$w 'NF && NR%3==w' | paste -sd,)
        [ -n "$sel" ] && $PY tools/art/paint.py art/build/world/passes/$L --only $sel > /dev/null 2>&1 &
      done
      wait
      echo "$L painted: $(ls art/build/world/frames/$L | grep -c '[0-9].png$')"
    done
    echo PAINT_DONE ;;
esac
