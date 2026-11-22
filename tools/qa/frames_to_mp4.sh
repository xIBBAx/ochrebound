#!/bin/bash
# Encode a play_windows.py run (frames/NNNNN.jpg + frames.txt timestamps [+ audio.wav, audio_offset.txt]) or a
# web_play.js screencast (video/NNNNNN.jpg + frames.txt with CDP timestamps) into a normal-speed MP4.
#   tools/qa/frames_to_mp4.sh RUN_DIR OUT.mp4 [--web]
set -e
D=$1; OUT=$2; WEB=$3
TMP=$(mktemp -d)
if [ "$WEB" = "--web" ]; then
  awk 'NR==1{t0=$2} {if (NR>1) printf "file '\''%s/video/%s.jpg'\''\nduration %.4f\n", D, prev, $2-pt; prev=$1; pt=$2} END{printf "file '\''%s/video/%s.jpg'\''\nduration 0.0333\n", D, prev}' D="$D" "$D/video/frames.txt" > $TMP/list.txt
else
  awk '{if (NR>1) printf "file '\''%s/frames/%s.jpg'\''\nduration %.4f\n", D, prev, $2-pt; prev=$1; pt=$2} END{printf "file '\''%s/frames/%s.jpg'\''\nduration 0.0333\n", D, prev}' D="$D" "$D/frames.txt" > $TMP/list.txt
fi
if [ -f "$D/audio.wav" ] && [ -z "$WEB" ]; then
  OFF=$(tr -d '\r\n ' < "$D/audio_offset.txt" 2>/dev/null || echo 0)
  ffmpeg -y -loglevel error -f concat -safe 0 -i $TMP/list.txt -ss "$OFF" -i "$D/audio.wav" -map 0:v -map 1:a \
    -vf "fps=30,scale=trunc(iw/2)*2:trunc(ih/2)*2" -c:v libx264 -crf 18 -pix_fmt yuv420p -c:a aac -b:a 192k -shortest "$OUT"
else
  ffmpeg -y -loglevel error -f concat -safe 0 -i $TMP/list.txt -vf "fps=30,scale=trunc(iw/2)*2:trunc(ih/2)*2" -c:v libx264 -crf 18 -pix_fmt yuv420p "$OUT"
fi
rm -rf $TMP
echo "$OUT"
