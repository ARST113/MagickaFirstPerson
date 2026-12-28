$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$mod=Join-Path $root FirstPersonMod
$dir=Join-Path $mod 'research\r13_run\R15s-sources'
$testDir=Join-Path $PSScriptRoot 'check'
if(-not (Test-Path -LiteralPath $testDir)){New-Item -ItemType Directory -Path $testDir |Out-Null}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v2.0.50727\csc.exe'
$toolcompiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$xna=Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll'
$xnag=Join-Path $env:WINDIR 'assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll'
$core=Join-Path $env:WINDIR 'assembly\GAC_MSIL\System.Core\3.5.0.0__b77a5c561934e089\System.Core.dll'
$copy=Join-Path $testDir 'MagickaFirstPerson.dll'
$game=Join-Path $root 'Magicka.exe.before_firstperson_v11042'
$engine=Join-Path $root 'PolygonHead.dll.before_firstperson_v11042'
$files=@(Get-ChildItem -LiteralPath $dir -Filter *.cs|Where-Object {$_.Name -notin 'SwordStroke.cs','NativeHandsCandidate.cs','PatchMagicka.cs','PatchPolygonHead.cs'}|ForEach-Object {$_.FullName})
$files+=Join-Path $PSScriptRoot 'NativeHandsCandidate.cs'
$files+=Join-Path $PSScriptRoot 'SwordStroke.cs'
& $compiler /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE "/out:$copy" "/reference:$game" "/reference:$engine" "/reference:$root\JigLibX.dll" "/reference:$root\XNAnimation.dll" "/reference:$core" "/reference:$xna" "/reference:$xnag" /reference:System.Drawing.dll @files
if($LASTEXITCODE){throw 'Isolated runtime test failed'}
Copy-Item -LiteralPath $engine -Destination "$testDir\PolygonHead.dll" -Force
& $compiler /nologo /target:exe /platform:x86 "/out:$testDir\JitProbe.exe" "$PSScriptRoot\JitProbe.cs"
if ($LASTEXITCODE){throw 'Test harness compile failed'}
& "$testDir\JitProbe.exe" $root $PSScriptRoot
if ($LASTEXITCODE){throw 'JIT test failed'}
