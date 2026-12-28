$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$src="$root/research/r13_run/R15z-sources"
$game=(Resolve-Path "$root/..").Path
$env:TMP=$env:TEMP=$PSScriptRoot
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
Push-Location $PSScriptRoot
try {
 & $py -B Make.py
 if($LASTEXITCODE){throw 'Patch'}
 & $py -B Harness.py
 if($LASTEXITCODE){throw 'Harness'}
 $csc="$env:WINDIR/Microsoft.NET/Framework/v2.0.50727/csc.exe"
 $refs=@("$game\Magicka.exe.before_firstperson_v11042","$game\JigLibX.dll","$game\PolygonHead.dll.before_firstperson_v11042","$game\XNAnimation.dll",
 "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll",
 "$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll",
 (Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'),'System.Drawing.dll')
 $flags=@('/nologo','/nowarn:0649','/platform:x86','/define:R7_NATIVE_RENDER_PROBE')
 foreach ($ref in $refs) {$flags+=('/reference:'+$ref)}
 $files=@(Get-ChildItem "$src/*.cs" | Where-Object { $_.Name -notlike 'Patch*.cs' -and $_.Name -notin 'CastleRuins.cs', 'CastleMarsh.cs' } | ForEach-Object {$_.FullName})
 & $csc @flags /target:library /out:Offline.dll @files src\CastleMarsh.cs src\CastleRuins.cs
 if($LASTEXITCODE){throw 'compile'}
 Write-Output 'PASS R15z offline compile'
 & "$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe" /nologo /platform:x86 /out:Normals.exe Reader.cs Normals.cs
 if($LASTEXITCODE){throw 'XNB reader'}
 & ./Normals.exe ../../../Content/Levels/Ruins |Tee-Object hashes.txt
 if($LASTEXITCODE){throw 'XNB data'}
 & $py -u -B Verify.py
 if($LASTEXITCODE){throw 'Geometry'}
} finally {Pop-Location}

