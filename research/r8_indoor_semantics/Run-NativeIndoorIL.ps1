[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
$here=[IO.Path]::GetFullPath($PSScriptRoot)
$game=[IO.Path]::GetFullPath((Join-Path $here '../../..'))
$csc=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$ref=Join-Path $game 'FirstPersonMod/research/input_fix/Mono.Cecil.dll'
$local=Join-Path $here 'Mono.Cecil.dll'
if(-not (Test-Path -LiteralPath $local)){
  Copy-Item -LiteralPath $ref -Destination $local -ErrorAction Stop
}
if((Get-FileHash $local -Algorithm SHA256).Hash -cne (Get-FileHash $ref -Algorithm SHA256).Hash){throw 'FAIL_CLOSED_CECIL_REFERENCE_CHANGED'}
$exe=Join-Path $here 'NativeIndoorIL.exe'
& $csc /nologo /platform:x86 /target:exe /optimize+ ('/out:'+$exe) ('/r:'+$local) '/r:System.Web.Extensions.dll' (Join-Path $here 'NativeIndoorIL.cs')
if($LASTEXITCODE -ne 0){throw 'FAIL_CLOSED_NATIVE_IL_AUDIT_COMPILE'}
& $exe (Join-Path $game 'Magicka.exe') (Join-Path $game 'PolygonHead.dll') (Join-Path $here 'native_indoor_il.json')
if($LASTEXITCODE -ne 0){throw 'FAIL_CLOSED_NATIVE_IL_AUDIT_EXECUTION'}
