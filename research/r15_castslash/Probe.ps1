$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$mod=Join-Path $root FirstPersonMod
$dir=Join-Path $mod 'research\r13_run\R15s-sources'
$testDir="$PSScriptRoot\check"
if(!(Test-Path -LiteralPath $testDir)){New-Item -ItemType Directory -Path $testDir|Out-Null}
$src=Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\NativeHandsCandidate.cs"
$start=$src.IndexOf('        private static bool IsGungnir(Item weapon)')
$end=$src.IndexOf('        private static void UpdateAnimation(Avatar avatar, Item weapon)')
if($start -lt 0 -or $end -lt $start){throw 'bad substring'}
$template=Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\Probe.in"
$template.Replace('// DO_INSERT',$src.Substring($start,$end-$start))|Set-Content -Encoding UTF8 "$testDir\Probe.cs"
$compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
Push-Location -LiteralPath $testDir
try {
& $compiler /nologo /target:exe /platform:x86 /optimize /nowarn:0649 /reference:System.Drawing.dll /main:BladeProbe "/reference:$xna" "/out:$testDir\Probe.exe" "$mod\research\r13_chill\BladeData.cs" "$testDir\Probe.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs" "$PSScriptRoot\SwordStroke.cs" "$dir\NativeFirstPersonAnimation.cs"
if($LASTEXITCODE){throw 'compile failed'}
Copy-Item -LiteralPath "$PSScriptRoot\ClipProbe.exe.config" -Destination "$testDir\Probe.exe.config" -Force
& "$testDir\Probe.exe" "$root\Content"
if($LASTEXITCODE){throw 'pose tests failed'}
& $compiler /nologo /target:exe /platform:x86 /optimize "/reference:$xna" "/out:$testDir\Standard.exe" "$PSScriptRoot\SwordStroke.cs" "$mod\research\r12_sword\SwordStroke.Tests.cs"
if($LASTEXITCODE){throw 'compile failed'}
Copy-Item -LiteralPath "$PSScriptRoot\ClipProbe.exe.config" -Destination "$testDir\Standard.exe.config" -Force
& "$testDir\Standard.exe"
if($LASTEXITCODE){throw 'baseline tests failed'}
}finally{Pop-Location}
