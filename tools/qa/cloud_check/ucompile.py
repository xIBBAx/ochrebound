#!/usr/bin/env python3
"""Compile Ochrebound's assemblies (and the package assemblies they need) with Roslyn against Unity 6.6's managed
DLLs, the way the Unity editor would, without running Unity. Usage:

  ucompile.py [--variant editor|webgl] [--only NAME,...] [--rebuild-packages]

Package assemblies are compiled once into OUT/<variant>/ and reused; project assemblies always recompile.
"""
import argparse, glob, json, os, re, subprocess, sys, hashlib, tempfile

# Where things are (environment variables override): the editor's Data folder from the Linux editor download for 6000.6.10f1,
# the registry packages the lock names (unpacked as <dir>/<package name>), and a scratch folder for the build.
HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = os.environ.get('OCHRE_UNITY_DATA', '/home/user/unity6/Editor/Data')
BUILTIN = f'{UNITY}/Resources/PackageManager/BuiltInPackages'
UPM = os.environ.get('OCHRE_UPM', '/home/user/upm')
PROJECT = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'unity', 'Ochrebound'))
OUT = os.environ.get('OCHRE_CHECK_OUT', os.path.join(tempfile.gettempdir(), 'ochre-check'))
DOTNET = os.environ.get('OCHRE_DOTNET', '/home/user/dotnet/dotnet')
CSC = (glob.glob(os.path.join(os.path.dirname(DOTNET), 'sdk', '*', 'Roslyn', 'bincore', 'csc.dll')) or [''])[-1]
VERSION = (6000, 6, 10)

PROJECT_ASSEMBLIES = ['Ochrebound.Core', 'Ochrebound.Game', 'Ochrebound.Editor', 'Ochrebound.Tests.EditMode', 'Ochrebound.Tests.PlayMode']


def lock_packages():
    lock = json.load(open(f'{PROJECT}/Packages/packages-lock.json'))['dependencies']
    roots = {}
    for name, d in lock.items():
        if d['source'] == 'builtin':
            p = f'{BUILTIN}/{name}'
        else:
            p = f'{UPM}/{name}'
        if os.path.isdir(p):
            roots[name] = (p, d['version'])
    return roots


def strip_json(text):
    text = re.sub(r'^\s*//.*$', '', text, flags=re.M)
    return json.loads(text)


def guid_of(path):
    try:
        for line in open(path + '.meta', encoding='utf-8', errors='replace'):
            if line.startswith('guid:'):
                return line.split(':', 1)[1].strip()
    except FileNotFoundError:
        return None


def walk_sources(root):
    """Map each folder to its asmdef/asmref; return assemblies with their .cs files."""
    asm = {}
    owners = {}  # dir -> assembly name
    asmrefs = []
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if not d.endswith('~') and not d.startswith('.')]
        for f in filenames:
            if f.endswith('.asmdef'):
                p = os.path.join(dirpath, f)
                d = strip_json(open(p, encoding='utf-8-sig').read())
                d['_path'] = p
                d['_dir'] = dirpath
                d['_guid'] = guid_of(p)
                asm[d['name']] = d
                owners[dirpath] = d['name']
            elif f.endswith('.asmref'):
                p = os.path.join(dirpath, f)
                asmrefs.append((dirpath, strip_json(open(p, encoding='utf-8-sig').read())['reference']))
    return asm, owners, asmrefs


def collect():
    packages = lock_packages()
    all_asm, all_owners, all_refs = {}, {}, []
    pkg_of = {}
    for name, (root, ver) in packages.items():
        a, o, r = walk_sources(root)
        for k, v in a.items():
            v['_package'] = name
            v['_version'] = ver
        all_asm.update(a); all_owners.update(o); all_refs.extend(r)
    a, o, r = walk_sources(f'{PROJECT}/Assets')
    for k, v in a.items():
        v['_package'] = None
    all_asm.update(a); all_owners.update(o); all_refs.extend(r)
    by_guid = {v['_guid']: k for k, v in all_asm.items() if v.get('_guid')}
    for dirpath, ref in all_refs:
        target = by_guid.get(ref[5:]) if ref.startswith('GUID:') else ref
        if target:
            all_owners[dirpath] = target
    # sources
    roots = [p for p, _ in packages.values()] + [f'{PROJECT}/Assets']
    for v in all_asm.values():
        v['_sources'] = []
    for root in roots:
        for dirpath, dirnames, filenames in os.walk(root):
            dirnames[:] = [d for d in dirnames if not d.endswith('~') and not d.startswith('.')]
            owner = None
            d = dirpath
            while True:
                if d in all_owners:
                    owner = all_owners[d]; break
                if d == root or len(d) <= len(root):
                    break
                d = os.path.dirname(d)
            if owner is None or owner not in all_asm:
                continue
            for f in filenames:
                if f.endswith('.cs'):
                    all_asm[owner]['_sources'].append(os.path.join(dirpath, f))
    return packages, all_asm, by_guid


def parse_ver(s):
    parts = re.findall(r'\d+', s)
    return tuple(int(x) for x in parts[:4]) if parts else ()


def cmp(a, b):
    n = max(len(a), len(b))
    a = a + (0,) * (n - len(a)); b = b + (0,) * (n - len(b))
    return (a > b) - (a < b)


def in_range(ver, expr):
    expr = expr.strip()
    if not expr:
        return True
    if expr[0] in '[(':
        lo_inc = expr[0] == '['; hi_inc = expr[-1] == ']'
        inner = expr[1:-1]
        if ',' not in inner:
            v = parse_ver(inner)
            return cmp(ver, v) == 0
        lo, hi = inner.split(',', 1)
        if lo.strip():
            c = cmp(ver, parse_ver(lo))
            if c < 0 or (c == 0 and not lo_inc):
                return False
        if hi.strip():
            c = cmp(ver, parse_ver(hi))
            if c > 0 or (c == 0 and not hi_inc):
                return False
        return True
    return cmp(ver, parse_ver(expr)) >= 0


def base_defines(variant):
    d = ['UNITY_ASSERTIONS', 'TRACE', 'ENABLE_PROFILER', 'ENABLE_INPUT_SYSTEM', 'ENABLE_MONO', 'CSHARP_7_3_OR_NEWER',
         'CSHARP_7_OR_LATER', 'ENABLE_UNITYWEBREQUEST', 'ENABLE_PHYSICS', 'ENABLE_WEBCAM', 'ENABLE_CLOUD_SERVICES',
         'UNITY_PRO_LICENSE', 'TEXTCORE_FONT_ENGINE_1_5_OR_NEWER', 'TEXTCORE_1_0_OR_NEWER', 'UNITY_POST_PROCESSING_STACK_V2', 'UNITY_MCP_READY', 'UNITY_MCP_DEPS_54']
    y = 2017
    for yr in range(2017, 2024):
        for m in range(1, 5):
            d.append(f'UNITY_{yr}_{m}_OR_NEWER')
    d += ['UNITY_2017_OR_NEWER'.replace('2017', str(y)) for y in range(2017, 2024)]
    for m in range(0, VERSION[1] + 1):
        d.append(f'UNITY_6000_{m}_OR_NEWER')
    d += [f'UNITY_6000_{VERSION[1]}', f'UNITY_6000_{VERSION[1]}_{VERSION[2]}', 'UNITY_6000']
    if variant == 'editor':
        d += ['UNITY_EDITOR', 'UNITY_EDITOR_64', 'UNITY_EDITOR_WIN', 'UNITY_STANDALONE_WIN', 'UNITY_STANDALONE',
              'PLATFORM_STANDALONE_WIN', 'PLATFORM_STANDALONE', 'DEBUG', 'NET_4_6', 'NET_UNITY_4_8',
              'ENABLE_MONO', 'UNITY_INCLUDE_TESTS', 'UNITY_64', 'ENABLE_UNITY_COLLECTIONS_CHECKS', 'ENABLE_BURST_AOT',
              'ENABLE_AUDIO', 'ENABLE_CACHING', 'ENABLE_CLOTH', 'ENABLE_MICROPHONE', 'ENABLE_MULTIPLE_DISPLAYS',
              'ENABLE_TEXTURE_STREAMING', 'ENABLE_VIRTUALTEXTURING', 'ENABLE_LZMA', 'ENABLE_UNITYEVENTS', 'ENABLE_VR',
              'ENABLE_WWW', 'ENABLE_DIRECTOR', 'ENABLE_TERRAIN', 'ENABLE_SPRITES', 'ENABLE_GRID', 'ENABLE_TILEMAP',
              'ENABLE_VIDEO', 'ENABLE_RUNTIME_GI', 'ENABLE_NETWORK', 'ENABLE_CUSTOM_RENDER_TEXTURE', 'ENABLE_DIRECTOR_AUDIO',
              'ENABLE_DIRECTOR_TEXTURE', 'ENABLE_MANAGED_JOBS', 'ENABLE_MANAGED_TRANSFORM_JOBS', 'ENABLE_MANAGED_ANIMATION_JOBS',
              'ENABLE_MANAGED_AUDIO_JOBS', 'INCLUDE_DYNAMIC_GI', 'PLATFORM_ARCH_64', 'ENABLE_MODULAR_UNITYENGINE_ASSEMBLIES',
              'ENABLE_MONO_BDWGC', 'ENABLE_SCRIPTING_GC_WBARRIERS', 'ENABLE_EVENT_QUEUE', 'ENABLE_UNITY_GAME_SERVICES_ANALYTICS_SUPPORT']
    elif variant == 'webgl':
        d += ['UNITY_WEBGL', 'PLATFORM_WEBGL', 'NET_STANDARD_2_0', 'NET_STANDARD_2_1', 'NET_STANDARD',
              'ENABLE_IL2CPP', 'UNITY_IL2CPP']
    elif variant == 'player':
        d += ['UNITY_STANDALONE_WIN', 'UNITY_STANDALONE', 'PLATFORM_STANDALONE_WIN', 'PLATFORM_STANDALONE',
              'NET_STANDARD_2_0', 'NET_STANDARD_2_1', 'NET_STANDARD', 'UNITY_64']
    return d


def engine_refs(variant, editor_asm):
    refs = []
    for f in sorted(glob.glob(f'{UNITY}/Managed/UnityEngine/*.dll')):
        b = os.path.basename(f)
        if not (b.startswith('UnityEngine') or b.startswith('UnityEditor') or b == 'Unity.Scripting.dll') or b == 'UnityEditor.MSBuild.dll':
            continue
        if b.startswith('UnityEditor') and not editor_asm:
            continue
        refs.append(f)
    if editor_asm:
        for b in ['UnityEditor.Graphs.dll', 'Unity.CompilationPipeline.Common.dll']:
            if os.path.exists(f'{UNITY}/Managed/{b}'):
                refs.append(f'{UNITY}/Managed/{b}')
    return refs


def framework_refs(variant, editor_asm):
    if True:
        base = f'{UNITY}/UnityReferenceAssemblies/unity-4.8-api'
        refs = [f'{base}/{n}.dll' for n in ['mscorlib', 'System', 'System.Core', 'System.Runtime.Serialization', 'System.Xml',
                                             'System.Xml.Linq', 'System.Numerics', 'System.Data', 'System.Drawing',
                                             'System.IO.Compression', 'System.IO.Compression.FileSystem', 'System.Net.Http',
                                             'Microsoft.CSharp', 'System.ComponentModel.Composition', 'System.Transactions',
                                             'System.Configuration', 'System.Security', 'System.Web', 'System.Runtime.Remoting']]
        refs += sorted(glob.glob(f'{base}/Facades/*.dll'))
        refs += [f'{UNITY}/NetStandard/EditorExtensions/System.Runtime.CompilerServices.Unsafe.dll',
                 f'{UNITY}/Tools/BuildPipeline/Compilation/ApiUpdater/System.Collections.Immutable.dll']
        return [r for r in refs if os.path.exists(r)]
    return [f'{UNITY}/NetStandard/ref/2.1.0/netstandard.dll'] + sorted(glob.glob(f'{UNITY}/NetStandard/Extensions/2.0.0/*.dll'))


def precompiled(packages):
    """Every DLL shipped inside a package (name -> path), with whether it is auto-referenced."""
    out = {}
    for name, (root, ver) in packages.items():
        for dirpath, dirnames, filenames in os.walk(root):
            dirnames[:] = [d for d in dirnames if not d.endswith('~') and not d.startswith('.')]
            for f in filenames:
                if f.endswith('.dll'):
                    p = os.path.join(dirpath, f)
                    meta = open(p + '.meta', errors='replace').read() if os.path.exists(p + '.meta') else ''
                    explicit = 'isExplicitlyReferenced: 1' in meta
                    analyzer = 'RoslynAnalyzer' in meta
                    out.setdefault(f, (p, explicit, analyzer))
    return out


def platform_ok(a, editor_asm_wanted, variant):
    inc = a.get('includePlatforms') or []
    exc = a.get('excludePlatforms') or []
    plat = 'Editor' if variant == 'editor' else ('WebGL' if variant == 'webgl' else 'WindowsStandalone64')
    if inc:
        return plat in inc
    if exc:
        return plat not in exc
    return True


def constraints_ok(a, defines):
    for c in a.get('defineConstraints') or []:
        ors = [x.strip() for x in c.split('||')]
        ok = False
        for o in ors:
            if o.startswith('!'):
                ok = ok or o[1:] not in defines
            else:
                ok = ok or o in defines
        if not ok:
            return False
    return True


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--variant', default='editor')
    ap.add_argument('--only', default='')
    ap.add_argument('--rebuild-packages', action='store_true')
    ap.add_argument('--warn', action='store_true')
    args = ap.parse_args()
    variant = args.variant
    packages, asms, by_guid = collect()
    pre = precompiled(packages)
    out = f'{OUT}/{variant}'
    os.makedirs(out, exist_ok=True)
    base = set(base_defines(variant))
    pkg_versions = {n: parse_ver(v) for n, (_, v) in packages.items()}

    aliases = {'Unity.ugui': 'UnityEngine.UI'}
    extra = {'Unity.ugui': ['UnityEditor.UI']} if variant == 'editor' else {}
    # the TextMeshPro assemblies use uGUI's types without naming it (Unity links them inside the package)
    by_name = {'Unity.TextMeshPro': ['UnityEngine.UI'], 'Unity.TextMeshPro.Editor': ['UnityEditor.UI', 'UnityEngine.UI']}
    for n, a in asms.items():
        rs = list(a.get('references') or [])
        for r in list(rs):
            rs += extra.get(r, [])
        rs += by_name.get(n, [])
        a['references'] = rs

    def resolve(ref):
        r = by_guid.get(ref[5:]) if ref.startswith('GUID:') else ref
        return aliases.get(r, r)

    def defines_for(a):
        d = set(base)
        for vd in a.get('versionDefines') or []:
            nm = vd.get('name'); ex = vd.get('expression', ''); df = vd.get('define')
            if nm == 'Unity':
                ver = VERSION
            elif nm in pkg_versions:
                ver = pkg_versions[nm]
            else:
                continue
            if df and in_range(ver, ex):
                d.add(df)
        return d

    order, seen, skipped = [], set(), set()

    def visit(name, chain=()):
        if name in seen or name in skipped:
            return name in seen
        a = asms.get(name)
        if a is None:
            if name and (name + '.dll' in pre or os.path.exists(f'{UNITY}/Managed/UnityEngine/{name}.dll')):
                skipped.add(name); return False
            print(f'  ! missing assembly {name} (from {" > ".join(chain)})')
            skipped.add(name); return False
        if not platform_ok(a, True, variant) or not constraints_ok(a, defines_for(a)):
            skipped.add(name); return False
        seen.add(name)
        for r in a.get('references') or []:
            visit(resolve(r), chain + (name,))
        order.append(name)
        return True

    targets = args.only.split(',') if args.only else PROJECT_ASSEMBLIES
    for t in targets:
        visit(t)

    built = {}
    failures = 0
    analyzers = glob.glob(f'{UNITY}/Tools/BuildPipeline/Unity.SourceGenerators/*.dll')
    for name in order:
        a = asms[name]
        dll = f'{out}/{name}.dll'
        is_project = a['_package'] is None
        srcs = sorted(a['_sources'])
        editor_asm = (a.get('includePlatforms') or []) == ['Editor'] or variant == 'editor'
        defs = defines_for(a)
        refs = []
        # Unity hands the compiler every assembly in the reference closure, not only the direct ones
        closure, stack = [], [resolve(r) for r in a.get('references') or []]
        while stack:
            rn = stack.pop()
            if rn in closure:
                continue
            closure.append(rn)
            if rn in asms:
                stack += [resolve(x) for x in asms[rn].get('references') or []]
        for rn in closure:
            if rn in built:
                refs.append(built[rn])
            elif rn and rn + '.dll' in pre:
                refs.append(pre[rn + '.dll'][0])
        # transitive references: Unity passes direct references only, but type-forward chains need them present
        if not a.get('noEngineReferences'):
            refs += engine_refs(variant, editor_asm)
        refs += framework_refs(variant, editor_asm)
        if a.get('overrideReferences'):
            for pr in a.get('precompiledReferences') or []:
                if pr in pre:
                    refs.append(pre[pr][0])
        else:
            for f, (p, explicit, analyzer) in pre.items():
                if not explicit and not analyzer and 'Tests' not in p:
                    refs.append(p)
        # every project assembly may use any auto-referenced package assembly (autoReferenced: true) only if it lists it; Unity's
        # predefined Assembly-CSharp is the only one that takes them all, so nothing else is added here
        if not srcs:
            print(f'  - {name}: no sources'); continue
        if not is_project and variant != 'editor':
            # player variants check the project's own #if branches; packages come from the editor build (the player
            # engine assemblies are not part of the editor download, so packages are not rebuilt for them)
            ed = f'{OUT}/editor/{name}.dll'
            if os.path.exists(ed):
                built[name] = ed
            continue
        key = hashlib.sha1(('\n'.join(srcs) + '|'.join(sorted(defs)) + '|'.join(refs)).encode()).hexdigest()
        stamp = dll + '.key'
        if not is_project and not args.rebuild_packages and os.path.exists(dll) and os.path.exists(stamp) and open(stamp).read() == key:
            built[name] = dll; continue
        rsp = f'{out}/{name}.rsp'
        with open(rsp, 'w') as f:
            f.write('-nologo\n-noconfig\n-nostdlib+\n-target:library\n-deterministic\n-debug:portable\n-optimize-\n')
            f.write('-langversion:9.0\n-nullable:disable\n-nowarn:0169,0649,0414,0618,0612,1701,1702,1705,0436,8632,CS8019\n')
            if a.get('allowUnsafeCode'):
                f.write('-unsafe\n')
            f.write(f'-out:"{dll}"\n')
            f.write('-define:' + ';'.join(sorted(defs)) + '\n')
            for r in dict.fromkeys(refs):
                f.write(f'-r:"{r}"\n')
            for an in analyzers:
                f.write(f'-analyzer:"{an}"\n')
            for s in srcs:
                f.write(f'"{s}"\n')
        res = subprocess.run([DOTNET, CSC, f'@{rsp}'], capture_output=True, text=True)
        lines = [l for l in (res.stdout + res.stderr).splitlines() if l.strip()]
        errs = [l for l in lines if 'error CS' in l]
        warns = [l for l in lines if ': warning ' in l and (is_project or args.warn)]
        status = 'ok' if res.returncode == 0 else 'FAILED'
        print(f'{"P" if is_project else " "} {name}: {status} ({len(srcs)} files, {len(errs)} errors{", %d warnings" % len(warns) if is_project else ""})')
        if res.returncode != 0:
            failures += 1
            for l in errs[:40]:
                print('    ' + l.replace(PROJECT + '/', '').replace(BUILTIN + '/', '').replace(UPM + '/', ''))
        else:
            open(stamp, 'w').write(key)
            built[name] = dll
            if is_project:
                for l in warns[:40]:
                    print('    ' + l.replace(PROJECT + '/', ''))
    print(f'skipped (platform/constraints): {", ".join(sorted(str(s) for s in skipped))}')
    sys.exit(1 if failures else 0)


if __name__ == '__main__':
    main()
