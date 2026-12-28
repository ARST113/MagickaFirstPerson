$ErrorActionPreference='Stop'
$env:TMP=$env:TEMP=$PSScriptRoot
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
Push-Location $PSScriptRoot
try {
 & $py -B Patch.py
 if($LASTEXITCODE){throw 'Patch'}
 Copy-Item ../r15_late/Dump.exe.config NicheHarness.exe.config -Force
 & "$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe" /nologo /platform:x86 /out:NicheHarness.exe NicheHarness.cs ..\r15_late\Reader.cs
 if($LASTEXITCODE){throw 'compile'}
 & ./NicheHarness.exe ../../../Content/Levels/Niflheim/nh_s2.xnb
 if($LASTEXITCODE){throw 'vertices'}
} finally {Pop-Location}

