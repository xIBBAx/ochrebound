#!/bin/bash
# Every Ochrebound gate in one command, with a summary; exits non-zero if any gate fails.
#   tools/verify_all.sh            # full: setup (rebuilds scenes), tests, every gate, Windows build, release check
#   tools/verify_all.sh --quick    # no setup and no build: tests and the gates that read existing outputs
# Close any interactive Unity Editor on this project first. Nothing is recorded: every gate measures.
cd "$(dirname "$0")/.." || exit 1
PY=~/.venvs/ochrebound/bin/python
QUICK=0; [ "$1" = "--quick" ] && QUICK=1
declare -a NAMES RESULTS
run() {   # run NAME COMMAND... ; a gate passes when its command exits 0 and, for Unity tests, nothing failed
  local name=$1; shift
  local out; out=$("$@" 2>&1); local code=$?
  if [[ "$name" == *tests* ]] && echo "$out" | grep -q "'failed': '[1-9]"; then code=1; fi
  NAMES+=("$name"); RESULTS+=("$([ $code -eq 0 ] && echo PASS || echo FAIL)  $(echo "$out" | grep -E "pass|PASS|testcasecount|Succeeded|findings|current" | tail -1 | cut -c1-110)")
  [ $code -eq 0 ] || echo "$out" | tail -15 > "unity/Ochrebound/Logs/verify_${name// /_}.log"
}
[ $QUICK -eq 0 ] && run "unity setup" bash -c 'tools/unity.sh setup >/dev/null 2>&1; grep -q "Ochrebound project set up" unity/Ochrebound/Logs/setup.log && ! grep -q "error CS" unity/Ochrebound/Logs/setup.log && echo "setup PASS"'
run "editmode tests" tools/unity.sh test edit
run "playmode tests" tools/unity.sh test play
run "type audit" bash -c 'tools/unity.sh typeaudit >/dev/null 2>&1; '"$PY"' -I tools/qa/type_check.py | head -1; exit ${PIPESTATUS[0]}'
run "dye check" bash -c "$PY tools/qa/dye_check.py | head -1 | grep -E '^([0-9]+)/\1 '"
run "motion gate" bash -c "$PY tools/qa/motion_gate.py 2>&1 | grep -E '^([0-9]+)/\1 checks pass'"
run "opening edges" $PY -I tools/qa/opening_check.py
run "arabic plates" $PY -I tools/art/arabic_plates.py --check
run "copy audit" $PY -I tools/qa/copy_audit.py
if [ $QUICK -eq 0 ]; then
  run "windows build" bash -c 'tools/unity.sh build | grep "Ochrebound build: Succeeded"'
  run "release check" $PY -I tools/qa/release_check.py
fi
echo; echo "Ochrebound verification"; fail=0
for i in "${!NAMES[@]}"; do printf "  %-16s %s\n" "${NAMES[$i]}" "${RESULTS[$i]}"; [[ "${RESULTS[$i]}" == FAIL* ]] && fail=1; done
[ $fail -eq 0 ] && echo "ALL GATES PASS" || echo "SOME GATES FAILED (details in unity/Ochrebound/Logs/verify_*.log)"
exit $fail
