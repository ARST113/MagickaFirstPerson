$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path "$root/../..").Path
$game=(Resolve-Path "$mod/..").Path
$build="$root/../r13_run/R15c"
$work="$root/check-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
New-Item "$work/tools","$work/src" -ItemType Directory -Force | Out-Null
$env:TMP=$env:TEMP=$env:TMPDIR=$work
Copy-Item "$build-sources/PatchMagicka.cs" "$work/tools"
Get-ChildItem "$build-sources/*.cs" | Where-Object Name -ne "PatchMagicka.cs" | Where-Object Name -ne 'PatchMagicka.cs' | ForEach-Object {Copy-Item $_.FullName "$work/src"}
Push-Location $work
try {
    git apply --no-index --check "$root/NewMagic.diff"
    if($LASTEXITCODE){throw "diff mismatch"}
    git apply --no-index "$root/NewMagic.diff"
    if($LASTEXITCODE){throw "diff apply"}
    Copy-Item "$build/Mono.Cecil.dll","$build/Mono.Cecil.Rocks.dll","$game/JigLibX.dll","$game/XNAnimation.dll" $work
    Copy-Item "$build/PolygonHead.FPS.staged.dll" "$work/PolygonHead.dll"
    $csc4="$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe"
    $csc2="$env:WINDIR/Microsoft.NET/Framework/v2.0.50727/csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $core=Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $polygon="$game\PolygonHead.dll.before_firstperson_v11042"
    $files=@(Get-ChildItem "$work/src/*.cs" | Select-Object -ExpandProperty FullName)
    & $csc2 /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE /reference:System.Drawing.dll /nowarn:0649 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$polygon" "/reference:$core" /reference:JigLibX.dll /reference:XNAnimation.dll /out:MagickaFirstPerson.dll @files
    if($LASTEXITCODE){throw 'runtime compile'}
    & $csc4 /nologo /target:exe /platform:x86 /reference:Mono.Cecil.dll /reference:Mono.Cecil.Rocks.dll /out:patch.exe "$work\tools\PatchMagicka.cs"
    if($LASTEXITCODE){throw "compile patcher"}
    & ./patch.exe "$stock" "$work/MagickaFirstPerson.dll" "$work/candidate.bin" | Select-String 'Dialog|error|exception'
    if($LASTEXITCODE){throw "patcher failed"}
    "PASS R15c diff and isolated patcher on original 1.10.4.2"
    $code=Get-Content "$work/src/RuntimeHooks.cs" -Raw
    $hook=[regex]::Match($code,'(?ms)^        public static void PositionLocalDialog\(.*?^        \}').Value
    if(!$hook){throw "hook source"}
    $codeOld=Get-Content "$build-sources/RuntimeHooks.cs" -Raw
    $oldHook=[regex]::Match($codeOld,'(?ms)^        public static void PositionLocalDialog\(.*?^        \}').Value.Replace('void PositionLocalDialog(', 'void Original(')
    (Get-Content "$root/Layout.inc" -Raw).Replace('// ORIGINAL',$oldHook).Replace('// HOOK',$hook) | Set-Content "$work/Layout.cs" -Encoding UTF8
    & $csc2 /nologo /target:exe /platform:x86 "/reference:$xna" /out:Layout.exe Layout.cs
    if($LASTEXITCODE){throw "layout compiler"}
    & ./Layout.exe
    if($LASTEXITCODE){throw "layout tests"}


 } finally {Pop-Location}


