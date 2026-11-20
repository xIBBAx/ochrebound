#!/bin/bash
# Waits for the owner's maquette files (Drive link-shared folder, or copied in by hand), then files them.
# Originals are never modified: they land in art/incoming/<char>/ exactly as delivered.
FOLDER=11sazrxMKj1bYDTCE_6DVKkdp3OUStpm7
DL=/mnt/d/ochrebound-tools/drive_dl
IN=/mnt/d/ochrebound/art/incoming
GD=~/.venvs/imgprep/bin/gdown
declare -A SIZE=([tripo_ishia.glb]=67452596 [ishia_h31_original.blend]=162115227 [tripo_kai.glb]=68151468 [kai_h31_original.blend]=81236019)
have_all() { for f in "${!SIZE[@]}"; do c=${f#*_}; c=${c%%_*}; [[ $f == tripo_* ]] && c=${f#tripo_} && c=${c%.glb}
  p="$IN/$c/$f"; [ -f "$p" ] && [ "$(stat -c%s "$p")" = "${SIZE[$f]}" ] || return 1; done; }
for i in $(seq 1 180); do
  if have_all; then echo "all maquettes present after attempt $i"; ls -la $IN/ishia $IN/kai; exit 0; fi
  mkdir -p $DL; timeout 1200 $GD "https://drive.google.com/drive/folders/$FOLDER" -O $DL --remaining-ok >$DL/gdown.log 2>&1
  for f in "${!SIZE[@]}"; do src=$(find $DL -name "$f" | head -1); [ -n "$src" ] || continue
    c=$([[ $f == tripo_* ]] && { x=${f#tripo_}; echo ${x%.glb}; } || echo ${f%%_*})
    [ "$(stat -c%s "$src")" = "${SIZE[$f]}" ] && mv -n "$src" "$IN/$c/$f"; done
  have_all && continue
  sleep 60
done
echo "gave up after 3 h"; tail -3 $DL/gdown.log; exit 1
