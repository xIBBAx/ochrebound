"""Prove the dev-only world-stage hook is absent from the release build (and present in the editor, so the check is real).

    tools/unity.sh build        # release player (BuildOptions.None)
    ~/.venvs/ochrebound/bin/python -I tools/qa/release_check.py

WorldStageHarness, WorldSimulator and DevWorldStage are compiled only under UNITY_EDITOR || DEVELOPMENT_BUILD. This scans
the release player's managed assemblies and runtime-initialise list for their names and for the -ochre-dev-stage flag;
it also confirms the same names ARE in the editor's compiled assemblies (Library/ScriptAssemblies), so an absence in
the build means the guard worked, not that the scan is blind.
"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
U = ROOT / "unity/Ochrebound"
NAMES = [b"WorldStageHarness", b"WorldSimulator", b"DevWorldStage", b"-ochre-dev-stage"]


def scan(files):
    found = {}
    for f in files:
        data = f.read_bytes()
        for n in NAMES:
            if n in data or n.decode().encode("utf-16-le") in data:
                found.setdefault(n.decode(), []).append(f.name)
    return found


def main():
    build = U / "Builds/Windows/Ochrebound_Data"
    shipped = list((build / "Managed").glob("Ochrebound*.dll")) + [build / "RuntimeInitializeOnLoads.json", build / "ScriptingAssemblies.json"]
    editor = list((U / "Library/ScriptAssemblies").glob("Ochrebound*.dll"))
    in_build, in_editor = scan([f for f in shipped if f.exists()]), scan(editor)
    ok = not in_build and all(n.decode() in in_editor for n in NAMES[:3])
    print("release build:", "clean" if not in_build else in_build)
    print("editor assemblies contain the dev hook:", sorted(in_editor))
    print("PASS: the dev world-stage hook is compiled out of the release build" if ok else "FAIL")
    raise SystemExit(0 if ok else 1)


if __name__ == "__main__":
    main()
