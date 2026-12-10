"""Write Unity .meta files for new scripts and folders (fresh GUIDs), never overwriting one that exists."""
import sys, uuid, os
SCRIPT = """fileFormatVersion: 2
guid: {g}
MonoImporter:
  externalObjects: {{}}
  serializedVersion: 2
  defaultReferences: []
  executionOrder: 0
  icon: {{instanceID: 0}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
FOLDER = """fileFormatVersion: 2
guid: {g}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
TEXT = """fileFormatVersion: 2
guid: {g}
TextScriptImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
for p in sys.argv[1:]:
    p = p.rstrip('/')
    m = p + '.meta'
    if os.path.exists(m):
        print('keep', m); continue
    g = uuid.uuid4().hex
    tpl = FOLDER if os.path.isdir(p) else SCRIPT if p.endswith('.cs') else TEXT
    open(m, 'w', newline='\n').write(tpl.format(g=g))
    print('made', m)
