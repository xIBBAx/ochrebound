#!/usr/bin/env bash
# Builds tools/web/menu/page_stitch.js: page_stitch.src.js with Anime.js v5 (MIT) tree-shaken in, minified, its licence
# notice kept. Anime.js and esbuild are pinned in package.json / package-lock.json; node_modules stays out of git.
set -euo pipefail
cd "$(dirname "$0")"
[ -d node_modules/animejs ] || npm ci --no-audit --no-fund
lic=$(sed -e 's/\*\//* \//g' node_modules/animejs/LICENSE.md)
ver=$(node -p "require('./node_modules/animejs/package.json').version")
./node_modules/.bin/esbuild page_stitch.src.js --bundle --format=esm --minify --target=es2020 --legal-comments=none \
  --banner:js="/* Ochrebound: the page takes a stitch (tools/web/stitch/page_stitch.src.js). Includes Anime.js v${ver}, https://animejs.com
${lic}
*/" \
  --outfile=../menu/page_stitch.js
ls -l ../menu/page_stitch.js
