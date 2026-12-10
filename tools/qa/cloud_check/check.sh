#!/bin/bash
# The cloud check, without a Unity licence: every project assembly compiled with Roslyn against the Unity 6.6 editor's
# own managed assemblies and package sources (editor defines, then the WebGL player's for Core and Game), and the
# engine-free EditMode tests run on .NET 8. Needs the editor's Data folder (OCHRE_UNITY_DATA), the registry packages
# (OCHRE_UPM) and a .NET 8 SDK (OCHRE_DOTNET); see the top of ucompile.py.
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
DOTNET="${OCHRE_DOTNET:-/home/user/dotnet/dotnet}"
python3 "$HERE/ucompile.py" --variant editor 2>&1 | grep -v "missing assembly\|^skipped\|^  .*: ok" || true
python3 "$HERE/ucompile.py" --variant webgl --only Ochrebound.Game 2>&1 | grep "^P \|error" || true
cd "$HERE/core-tests" && DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 "$DOTNET" test 2>&1 | grep -E "Passed!|Failed!|error|Failed " | head -40
