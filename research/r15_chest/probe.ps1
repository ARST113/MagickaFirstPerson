param()
$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$m=(Resolve-Path "$r\..\..").Path
$levels=(Resolve-Path "$m\..\Content\Levels").Path
uv run --offline --no-project --with numpy python -B "$r\spots.py"
if ($LASTEXITCODE) {throw 'Failed to prepare geometry sampling'}
uv run --offline --no-project python -B "$r\hooks.py"
if ($LASTEXITCODE) {throw 'Failed to prepare read-only probe'}
$compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
& $compiler /nologo /target:exe /platform:x86 /optimize "/reference:$xna" /main:WorldSurvey "/out:$r\Probe.exe" "$r\Probe.cs" "$r\Decoder.cs" "$m\rebuild_all\enclosures\auto_eye_clearance_preflight\SourceXnb.cs"
if ($LASTEXITCODE){throw 'Isolated probe build failed'}
Set-Content -LiteralPath "$r\Probe.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
& "$r\Probe.exe" "$levels" "$r" | Tee-Object "$r\probe.txt"
if ($LASTEXITCODE){throw 'XNB parse failed'}



