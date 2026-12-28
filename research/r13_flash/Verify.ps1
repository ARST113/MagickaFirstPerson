$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:TMP=$env:TEMP=$PSScriptRoot
$game=(Resolve-Path '../../..').Path
$cecil=(Resolve-Path '../../tools/cecil/lib/net40').Path
$csc="$env:windir/Microsoft.NET/Framework/v4.0.30319/csc.exe"
$xna="$env:windir/assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll"
Copy-Item "$game/PolygonHead.dll","$cecil/Mono.Cecil.dll","$cecil/Mono.Cecil.Rocks.dll" .
Copy-Item ../r13_hammer/PoseTest.exe.config EnumTest.exe.config
$x=Get-Content after/src/RuntimeHooks.cs -Raw
$body=$x.Substring($x.IndexOf('        public static void IceVolleyVisual('))
$body=$body.Substring(0,$body.IndexOf('        public static void AimMissile('))
$stub=$x.Substring(0,$x.IndexOf('    // Pure binding'))+@"
public static class RuntimeHooks {
    private static Avatar sAvatar;
    private static PolygonHead.Camera sSavedCamera;
    private static bool RenderActive, sDrawActive, sRemapped;
    private static void LogError(Exception e) {}
    public static void AimMissile(ISpellCaster caster, Magicka.GameLogic.Spells.CastType type, Vector3 source, ref Vector3 velocity, ref Magicka.GameLogic.Spells.Spell spell, float splash, Magicka.Network.NetworkState mode) {}
"@+$body+"}}"
Set-Content Hooks.cs $stub -Encoding UTF8
& $csc /nologo /target:library /platform:x86 /nowarn:0649 /out:Hooks.dll "/r:$xna" "/r:$env:windir/assembly/GAC_32/Microsoft.Xna.Framework.Game/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.Game.dll" /r:PolygonHead.dll "/r:$game/Magicka.exe" "/r:$game/JigLibX.dll" "/r:$game/XNAnimation.dll" Hooks.cs
if($LASTEXITCODE){throw 'Hook did not compile'}
$scale=$body.Substring($body.IndexOf('        private static class IceTrail'))
$scale=$scale.Substring(0,$scale.IndexOf('            internal static void Bind(')).Replace('private static class IceTrail','internal static class IceTrail') -replace '(?m)^.*FieldInfo (refs|effects|emitters) = .*?;',''
Set-Content Scale.cs ("using System; using System.Reflection; using PolygonHead.ParticleEffects;"+$scale+"}") -Encoding UTF8
& $csc /nologo /target:exe /platform:x86 /main:EnumTest /out:EnumTest.exe "/r:$xna" /r:PolygonHead.dll /r:Mono.Cecil.dll /r:Mono.Cecil.Rocks.dll EnumTest.cs Scale.cs after\tools\PatchMagicka.cs
if($LASTEXITCODE){throw 'Test did not compile'}
& .\EnumTest.exe "$game/Magicka.exe" '../r7_native_hands/sandbox_assets/Content/Effects/Spells/Projectile' | Tee-Object -FilePath verify.log
if($LASTEXITCODE){throw 'Failed'}
Push-Location before
try {
 git apply --no-index --check ../IceVolley.diff
 if($LASTEXITCODE){throw 'Diff failed'}
} finally {Pop-Location}

