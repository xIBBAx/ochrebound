#!/bin/bash
# The opening story film (owner, 23 Nov): three Flow (Omni 1.2 Flash) shots made from ChatGPT keyframes, cut for the web.
#   s1 establishing (sky-ship, upper city, dive into the old quarter) -> soft dissolve
#   s2 discovery (Kai and Ishia before the Door)                      -> golden flash
#   s3 awakening (the hand on the iron ring, the light blooms; ends in a golden field the page dissolves into the game)
# Flow's sparkle mark (lower right, ~64x80 px at 1080p) is removed with delogo; silent (the game's lo-fi plays under it).
set -e
D=/mnt/d/ochrebound/cinematic/opening
OUT=/mnt/d/ochrebound/web_cinematic/opening_cinematic.mp4
L="delogo=x=1702:y=852:w=78:h=96"
d1=$(ffprobe -v error -show_entries format=duration -of csv=p=0 $D/s1_establishing.mp4)
d2=$(ffprobe -v error -show_entries format=duration -of csv=p=0 $D/s2_discovery.mp4)
o1=$(python3 -c "print(round($d1-0.7,3))"); o2=$(python3 -c "print(round($d1-0.7+$d2-0.5,3))")
ffmpeg -v error -y -i $D/s1_establishing.mp4 -i $D/s2_discovery.mp4 -i $D/s3_awakening.mp4 -filter_complex "\
[0:v]$L,scale=1920:1080:flags=lanczos,fps=24,format=yuv420p,setsar=1[a];\
[1:v]$L,scale=1920:1080:flags=lanczos,fps=24,format=yuv420p,setsar=1[b];\
[2:v]$L,scale=1920:1080:flags=lanczos,fps=24,format=yuv420p,setsar=1[c];\
[a][b]xfade=transition=fade:duration=0.7:offset=$o1[ab];\
[ab][c]xfade=transition=fadewhite:duration=0.5:offset=$o2[abc];\
[abc]fade=t=in:st=0:d=0.6[out]" -map "[out]" -c:v libx264 -preset slow -crf 21 -maxrate 7M -bufsize 14M -profile:v high -pix_fmt yuv420p -movflags +faststart -an "$OUT"
ffprobe -v error -show_entries format=duration,size -of compact "$OUT"
