#!/bin/bash
# buildall.sh [stretch ...] : builds the stretches of the street front, two at a time (each needs about 1.7 GB); logs out/build_<stretch>.log, end mark out/buildall.log
cd /mnt/d/ochrebound-handoff/menu360; [ -e /tmp/w ] || { mkdir -p ~/.cache/ochre_w; ln -sfn ~/.cache/ochre_w /tmp/w; }; P=~/.venvs/ochrebound/bin/python; rm -f out/buildall.log;
printf '%s\n' ${@:-paper garden works bakery well stairs wall} | OMP_NUM_THREADS=5 xargs -P ${N:-2} -I{} bash -c "nice -n 5 $P -u ${PROF:+-m cProfile -o /tmp/w/{\}.prof} tools/street/scene.py {} > out/build_{}.log 2>&1"
echo DONE > out/buildall.log
