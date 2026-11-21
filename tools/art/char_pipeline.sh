#!/bin/bash
# Render, paint and pack one character's clips:  tools/art/char_pipeline.sh CHAR clip1,clip2,...
#   GPU renders a clip, then three CPU painters split its drawings while the GPU moves on to the next clip.
cd "$(dirname "$0")/../.." || exit 1
PY=~/.venvs/ochrebound/bin/python
C=$1; CLIPS=$2
paint_clip() {
  local d=art/build/$C/passes/$1
  local n; n=$($PY -c "import json;print(len(json.load(open('$d/meta.json'))['drawings']))")
  for w in 0 1 2; do
    sel=$($PY -c "import json;m=json.load(open('$d/meta.json'));print(','.join(str(x['frame']) for i,x in enumerate(m['drawings']) if i%3==$w))")
    [ -n "$sel" ] && $PY tools/art/paint.py "$d" --only "$sel" > /dev/null 2>&1 &
  done
  wait
  # the painters each wrote meta.json; it is identical, but write it once more cleanly
  $PY tools/art/paint.py "$d" --only 99999 > /dev/null 2>&1
  echo "painted $C/$1 ($n)"
}
for clip in ${CLIPS//,/ }; do
  (cd tools/anim && timeout 3600 blender -b ../../art/source/characters/$C/${C}_rig.blend -P ../blender/render_frames.py -- \
      --moves ${C}_moves --anims "$clip" 2>&1 | grep -E "^rendered|Traceback|Error:" | tail -1)
  paint_clip "$clip" &
done
wait
$PY tools/art/pack_unity.py "$C"
echo "PIPELINE_DONE $C"
