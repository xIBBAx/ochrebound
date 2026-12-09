#!/bin/bash
# Drive the Unity project through the Unity CLI only (never Unity.exe directly).
#   tools/unity.sh setup | test edit|play | build | capture SCRIPT | profile-build | profile-report RAW OUT
set -o pipefail
P='D:\ochrebound\unity\Ochrebound'
L=/mnt/d/ochrebound/unity/Ochrebound/Logs; mkdir -p $L
U() { timeout 2400 powershell.exe -NoProfile -ExecutionPolicy Bypass -File 'D:\ochrebound\tools\unity_cli.ps1' "$@" 2>&1 | tr -d '\r' | tail -3; }
case "$1" in
  setup) U run --no-tail --timeout 2300 --log-file 'D:\ochrebound\unity\Ochrebound\Logs\setup.log' "$P" -- -executeMethod Ochrebound.EditorTools.ProjectSetup.Run
         grep -E 'error CS|Ochrebound|Exception' $L/setup.log | cut -c1-220 | sort -u | head -40 ;;
  test)  M=$([ "$2" = play ] && echo PlayMode || echo EditMode)
         # a run that cannot compile writes no results: the last run's file must never be read as this one's (9 Dec 2026)
         rm -f "$L/$2.xml"
         U test --mode $M -o "D:\\ochrebound\\unity\\Ochrebound\\Logs\\$2.xml" "$P"
         [ -s "$L/$2.xml" ] || { echo "{'testcasecount': '0', 'passed': '0', 'failed': '1', 'skipped': '0'}"; echo "FAILED no test results were written (the scripts did not compile, or Unity did not run): see $L/Editor.log"; grep -h "error CS" "$L"/Editor.log 2>/dev/null | sort -u | head -5; exit 1; }
         python3 - "$L/$2.xml" <<'PY'
import sys, xml.etree.ElementTree as E
r = E.parse(sys.argv[1]).getroot()
print({k: r.get(k) for k in ['testcasecount', 'passed', 'failed', 'skipped']})
for t in r.iter('test-case'):
    if t.get('result') == 'Failed':
        m = t.find('.//message'); print('FAILED', t.get('name'), (m.text or '')[:400] if m is not None else '')
PY
         ;;
  typeaudit) U run --no-tail --timeout 2300 --log-file 'D:\ochrebound\unity\Ochrebound\Logs\typeaudit.log' "$P" -- -executeMethod Ochrebound.EditorTools.TypographyAudit.Run
         grep -E 'error CS|type audit|Exception' $L/typeaudit.log | cut -c1-220 | sort -u | tail -12 ;;
  profile-build) U build --target StandaloneWindows64 --execute-method Ochrebound.EditorTools.OchreboundBuild.WindowsProfile --no-tail --log-file 'D:\ochrebound\unity\Ochrebound\Logs\profile_build.log' "$P"
         grep -E 'Ochrebound profile build|error CS' $L/profile_build.log | cut -c1-200 | tail -3 ;;
  profile-report) U run --no-tail --timeout 1200 --log-file 'D:\ochrebound\unity\Ochrebound\Logs\profile_report.log' "$P" -- -executeMethod Ochrebound.EditorTools.ProfileReport.Run -ochreRaw "$2" -ochreOut "$3"
         grep -E 'ProfileReport|error CS|Exception' $L/profile_report.log | cut -c1-200 | tail -3 ;;
  build) U build --target StandaloneWindows64 --execute-method Ochrebound.EditorTools.OchreboundBuild.Windows --no-tail --log-file 'D:\ochrebound\unity\Ochrebound\Logs\build.log' "$P"
         grep -E 'Ochrebound build|error CS' $L/build.log | cut -c1-200 | tail -5 ;;
  capture) # capture SCRIPT [OUTNAME] [extra player args...], e.g. capture gate2 gate2_kai -ochre-character kai
         OUT=${3:-$2}; D="D:\\ochrebound\\captures\\$OUT"; rm -rf "/mnt/d/ochrebound/captures/$OUT"
         timeout 900 "/mnt/d/ochrebound/unity/Ochrebound/Builds/Windows/Ochrebound.exe" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -ochre-capture "$D" -ochre-script "$2" "${@:4}" -logFile "D:\\ochrebound\\unity\\Ochrebound\\Logs\\capture.log"
         ls "/mnt/d/ochrebound/captures/$OUT" | wc -l ;;
  capture-select) D="D:\\ochrebound\\captures\\select"; rm -rf /mnt/d/ochrebound/captures/select
         timeout 600 "/mnt/d/ochrebound/unity/Ochrebound/Builds/Windows/Ochrebound.exe" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -ochre-capture "$D" -ochre-select-demo -logFile "D:\\ochrebound\\unity\\Ochrebound\\Logs\\capture_select.log"
         ls /mnt/d/ochrebound/captures/select | wc -l ;;
esac
