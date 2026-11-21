#!/bin/bash
# Build the Windows installer from the release build (run tools/unity.sh build first).
#   tools/installer/build_installer.sh   ->  unity/Ochrebound/Builds/Installer/Ochrebound-Setup.exe
cd "$(dirname "$0")/../.." || exit 1
VER=$(sed 's/Milestone 1 · /M1-/; s/ · /-/g; s/ /_/g' unity/Ochrebound/Assets/Ochrebound/Resources/build_info.txt 2>/dev/null | tr -d '\r\n')
ISCC="/mnt/c/Users/$(cmd.exe /c 'echo %USERNAME%' 2>/dev/null | tr -d '\r')/AppData/Local/Programs/Inno Setup 6/ISCC.exe"
[ -x "$ISCC" ] || ISCC="/mnt/c/Program Files (x86)/Inno Setup 6/ISCC.exe"
"$ISCC" /Q "/DAppVersion=${VER:-M1}" 'D:\ochrebound\tools\installer\ochrebound.iss' && ls -la unity/Ochrebound/Builds/Installer/Ochrebound-Setup.exe
