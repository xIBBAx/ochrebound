# Runs Unity's official `unity` CLI with this project's editor, keeping every cache on the D drive.
# Editor: $env:OCHRE_UNITY_EDITOR, default Unity 6.6 (6000.6.10f1). The Unity 6.3 baseline (tag baseline-unity63)
# used D:\Unity\Editors\6000.3.28f1-user\Editor\Unity.exe.
$Rest = $args
$env:Path += ';' + [Environment]::GetEnvironmentVariable('Path','User')
$env:UNITY_NO_BANNER = '1'
$env:UPM_CACHE_ROOT = 'D:\Unity\Cache\upm'
$env:UPM_NPM_CACHE_PATH = 'D:\Unity\Cache\npm'
$env:UNITY_ASSET_CACHE = 'D:\Unity\Cache\assets'
$env:TEMP = 'D:\Unity\Cache\temp'; $env:TMP = 'D:\Unity\Cache\temp'
New-Item -ItemType Directory -Force 'D:\Unity\Cache\upm','D:\Unity\Cache\npm','D:\Unity\Cache\temp' | Out-Null
$editor = if ($env:OCHRE_UNITY_EDITOR) { $env:OCHRE_UNITY_EDITOR } else { 'D:\UnityEditors\6000.6.10f1\Editor\Unity.exe' }
$sub = $Rest[0]; $more = @(); if ($Rest.Count -gt 1) { $more = $Rest[1..($Rest.Count-1)] }
& unity $sub --editor-path $editor @more 2>&1 | ForEach-Object { "$_" }
"unity exit $LASTEXITCODE"
