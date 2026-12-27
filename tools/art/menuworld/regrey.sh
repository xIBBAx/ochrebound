cd /mnt/d/ochrebound-handoff/menu360; export SPP=1
for v in story options sound films wander west east down sill up m_fs m_so m_uf m_uh m_of m_ow face_pz face_px face_nz face_nx face_py face_ny; do blender -b --factory-startup -P blender/greybox.py -- /mnt/d/ochrebound-handoff/menu360/grey $v 1080 > grey/log.txt 2>&1 || echo "failed $v"; echo "$v $(date +%T)"; done
~/.venvs/ochrebound/bin/python tools/cond.py
blender -b --factory-startup -P blender/shell.py -- grey/greybox.blend grey/shell.npz 4096 2>&1 | grep -E "cells|px per|verts|Error"
~/.venvs/ochrebound/bin/python tools/world.py; echo "all done $(date +%T)"
