$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$m=(Resolve-Path "$r\..\..").Path
$compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
Copy-Item -LiteralPath "$m\tools\Mono.Cecil.dll" -Destination "$r\Mono.Cecil.dll"
& "$compiler" /nologo "/reference:$r\Mono.Cecil.dll" "/out:$r\VerifyNative.exe" "$r\VerifyNative.cs"
if ($LASTEXITCODE){throw 'Native verifier build failed'}
& "$r\VerifyNative.exe" "$m\..\PolygonHead.dll"
if ($LASTEXITCODE){throw 'Native verifier failed'}
