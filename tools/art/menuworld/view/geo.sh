#!/bin/bash
# geo.sh : blender/greybox.py -> clay and depth of every view, the solid cut into cells, its places on the pages, the shade, the meshes. Play has to be off.
cd /mnt/d/ochrebound-handoff/menu360; set -o pipefail
bash tools/regrey.sh || exit 1
cp grey/shell.npz grey/shell_cut.npz; bash tools/view/rp.sh && ~/.venvs/ochrebound/bin/python tools/same.py; echo "GEO DONE $(date +%T)"
