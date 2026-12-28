$ErrorActionPreference = 'Stop'
$runtime = Get-Content "$PSScriptRoot\..\..\src\RuntimeHooks.cs" -Encoding UTF8 -Raw
$code = Get-Content "$PSScriptRoot\Layout.inc" -Encoding UTF8 -Raw
$hook = [regex]::Match($runtime,'(?ms)^        public static void AvoidSpellIcons\(.*?^        internal static void KeepSpeechClear\(.*?^        \}').Value
if (!$hook) {throw 'Cannot find speech layout functions'}
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
$compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
$code.Replace('// HOOK',$hook) | Set-Content "$PSScriptRoot\Layout.cs" -Encoding UTF8
& $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$PSScriptRoot\Layout.exe" "$PSScriptRoot\Layout.cs"
if ($LASTEXITCODE) {throw 'Compilation failed'}
& "$PSScriptRoot\Layout.exe"
if ($LASTEXITCODE) {throw 'Layout failure'}
