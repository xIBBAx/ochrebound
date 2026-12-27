#!/bin/bash
# rp.sh [again] : the cells' places on the pages, by what the turns really show of them. again: with the rays of the last run
cd /mnt/d/ochrebound-handoff/menu360; cp grey/shell_cut.npz grey/shell.npz
if [ "$1" != again ]; then rm -f grey/rays_*.npz; for k in 0 1 2 3; do blender -b --factory-startup -P blender/rays.py -- grey/shell_cut.npz $k 4 > grey/rays_$k.log 2>&1 & done; wait; tail -qn1 grey/rays_?.log; fi
echo "rays $(date +%T)"; blender -b --factory-startup --python-exit-code 1 -P blender/repack.py -- grey/greybox.blend grey/shell.npz | grep -E "page|cells|Error" || exit 1; echo "packed $(date +%T)"
blender -b --factory-startup --python-exit-code 1 -P blender/shade.py -- grey/greybox.blend grey/shell.npz grey/shade.npz > grey/shade.log 2>&1 || { tail -5 grey/shade.log; exit 1; }; echo "shade $(date +%T)"
~/.venvs/ochrebound/bin/python tools/mend.py && ~/.venvs/ochrebound/bin/python tools/world.py
