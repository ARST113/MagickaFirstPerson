$ErrorActionPreference='Stop'
$dir=$PSScriptRoot
$env:TMP=$env:TEMP=$dir
$py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
Set-Location $dir
Push-Location before
try {
    git apply --no-index --check ../Gate.diff
    if($LASTEXITCODE){throw 'Patch mismatch in isolated R14d copy'}
} finally {Pop-Location}
& "$dir/Link.ps1"
& "$dir/capture.ps1"
& $py -B "$dir/probe.py"
if($LASTEXITCODE){throw 'Cannot prepare probe'}
$compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
& $compiler /nologo /target:exe /platform:x86 /optimize "/reference:$xna" /main:WorldSurvey "/out:$dir\Probe.exe" "$dir\Probe.cs" "$dir\Decoder.cs" "$dir\SourceXnb.cs"
if ($LASTEXITCODE){throw 'Isolated probe build failed'}
Copy-Item ..//r13_endworld/Probe.exe.config "$dir"
Push-Location $dir
& .\Probe.exe "$dir\..\..\..\Content\Levels\Battlefield" "$dir" | Set-Content -Encoding ASCII "$dir/probe.log"
Pop-Location
if($LASTEXITCODE){throw 'XNB read failed'}
& $py -B "$dir/check.py" |Tee-Object -FilePath "$dir/check.log"
if($LASTEXITCODE){throw 'Gate checks failed'}

