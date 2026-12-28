$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:TMP=$env:TEMP=$PSScriptRoot
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
$dir=$PSScriptRoot
& $py -B "$dir/probe.py"
if($LASTEXITCODE){throw 'Failed to prepare probe'}
$compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
& $compiler /nologo /target:exe /platform:x86 /optimize "/reference:$xna" /main:WorldSurvey "/out:$dir\Probe.exe" "$dir\Probe.cs" "$dir\Decoder.cs" "..\..\rebuild_all\enclosures\auto_eye_clearance_preflight\SourceXnb.cs"
if ($LASTEXITCODE){throw 'Isolated probe build failed'}
Copy-Item ../r13_endworld/Probe.exe.config "$dir"
Push-Location $dir
& .\Probe.exe "$dir\..\..\..\Content\Levels\EndofWorld" "$dir" > triangles.tsv
Get-Content frames.tsv -First 2
Get-Content triangles.tsv -Last 2
Pop-Location
if($LASTEXITCODE){throw 'Failed to read XNB'}
& $py -B "$dir/Route.py" |Tee-Object -FilePath "$dir/route.log"
if($LASTEXITCODE){throw 'Route tests failed'}
