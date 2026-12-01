#!/bin/bash
# Rebuild every background actor's flipbook from its (1080p) Flow clips, then give each the lost-and-found ink pass.
# (owner, 24-25 Nov 2026: every Flow clip 1080p, its own motion untouched; restrained outlines on everyone but Kai/Ishia)
#   tools/art/rebuild_books.sh [workers] [pigeons] [porter]     (no argument: all)
set -e
cd /mnt/d/ochrebound
P="$HOME/.venvs/ochrebound/bin/python -I"
B=unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks
want() { [ $# -eq 0 ] || [[ " $ARGS " == *" $1 "* ]]; }
ARGS="$*"
if [ -z "$ARGS" ] || [[ " $ARGS " == *" workers "* ]]; then
  # the baker: her clean loop 1 and loop 4 (25 Nov 2026: loop 2's peel crossed the clip's left edge, a cut; loop 3 walked
  # her toward the camera, out of her place)
  $P tools/art/flipbook.py v2 baker cinematic/actors/clip_baker_1.mp4 cinematic/actors/clip_baker_4.mp4
  $P tools/art/ink_soften.py book $B/baker 0.6
  # Panel 4, Old Kiln Square (25 Nov 2026): Mirek the bookbinder and the woman reading on the bench
  for n in carpenter potter press scribe binder reader; do
    $P tools/art/flipbook.py v2 $n cinematic/actors/clip_${n}_1.mp4 cinematic/actors/clip_${n}_2.mp4
    $P tools/art/ink_soften.py book $B/$n 0.6
  done
  $P tools/art/flipbook.py v2 smith cinematic/opening/flip_smith.mp4
  $P tools/art/ink_soften.py book $B/smith 0.6
  # Comma, the cat (1 Dec 2026): asleep on the press's fresh sheets; her loops: asleep, and waking to look (tools/art/comma.py)
  $P tools/art/flipbook.py v2 comma cinematic/actors/clip_comma_1.mp4 cinematic/actors/clip_comma_2.mp4
  $P tools/art/ink_soften.py book $B/comma 0.6
fi
if [ -z "$ARGS" ] || [[ " $ARGS " == *" pigeons "* ]]; then
  $P tools/art/pigeons.py ab cinematic/actors/clip_pigeons_ab_idle.mp4 cinematic/actors/clip_pigeons_ab_takeoff.mp4
  $P tools/art/pigeons.py c cinematic/actors/clip_pigeon_c_idle.mp4 cinematic/actors/clip_pigeon_c_takeoff.mp4
  $P tools/art/pigeons.py d cinematic/actors/clip_pigeon_d_idle.mp4 cinematic/actors/clip_pigeon_d_takeoff.mp4
  for g in pigeons_ab pigeons_c pigeons_d; do $P tools/art/ink_soften.py book $B/$g 0.6; done
fi
if [ -z "$ARGS" ] || [[ " $ARGS " == *" porter "* ]]; then
  $P tools/art/porter_job.py
  $P tools/art/ink_soften.py book $B/porter_job 0.6
fi
echo "books rebuilt"
