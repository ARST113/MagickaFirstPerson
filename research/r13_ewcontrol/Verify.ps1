$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:TMP=$env:TEMP=$PSScriptRoot
$game=(Resolve-Path '../../..').Path
$cecil=(Resolve-Path '../../tools/cecil/lib/net40').Path
$csc="$env:windir/Microsoft.NET/Framework/v4.0.30319/csc.exe"
$xna="$env:windir/assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll"
Copy-Item "$game/PolygonHead.dll","$cecil/Mono.Cecil.dll","$cecil/Mono.Cecil.Rocks.dll" .
Copy-Item ../r13_hammer/PoseTest.exe.config DreamTest.exe.config
$x=Get-Content after/src/RuntimeHooks.cs -Raw
$body=$x.Substring($x.IndexOf('        internal static bool DreamHeading('))
$body=$body.Substring(0,$body.IndexOf('        public static void BeforeInput('))
$stub=$x.Substring(0,$x.IndexOf('    // Pure binding'))+@"
public static class RuntimeHooks {
    private static Avatar sAvatar;
    private static bool RenderActive, sDrawActive, sRemapped, sCaptureMouse, sHaveYaw; private static float sYaw, sPitch;
    private static void LogError(Exception e) {}
"@+$body+"}}"
Set-Content Hooks.cs $stub -Encoding UTF8
& $csc /nologo /target:library /platform:x86 /nowarn:0649 /out:Hooks.dll "/r:$xna" "/r:$env:windir/assembly/GAC_32/Microsoft.Xna.Framework.Game/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.Game.dll" /r:PolygonHead.dll "/r:$game/Magicka.exe" "/r:$game/JigLibX.dll" "/r:$game/XNAnimation.dll" Hooks.cs
if($LASTEXITCODE){throw 'Hook did not compile'}
$scale=$body.Substring(0,$body.IndexOf('public static void DreamArrival('))
Set-Content Scale.cs ("using System; using Microsoft.Xna.Framework; internal static class Dream {"+$scale+"}") -Encoding UTF8
& $csc /nologo /target:exe /platform:x86 /main:DreamTest /out:DreamTest.exe "/r:$xna" /r:PolygonHead.dll /r:Mono.Cecil.dll /r:Mono.Cecil.Rocks.dll DreamTest.cs Scale.cs after\tools\PatchMagicka.cs
if($LASTEXITCODE){throw 'Test did not compile'}
& .\DreamTest.exe "$game/Magicka.exe" '../r13_map/ew_s4.tsv' | Tee-Object -FilePath verify.log
if($LASTEXITCODE){throw 'Failed'}
Push-Location before
try {
 git apply --no-index --check ../DreamArrival.diff
 if($LASTEXITCODE){throw 'Diff failed'}
} finally {Pop-Location}

