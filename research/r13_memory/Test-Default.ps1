# Copies required inputs into a new local fixture. No game entry point or save data.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work=Join-Path $PSScriptRoot ('qa-'+(Get-Date -Format 'HHmmss'))
$mod=Join-Path $work 'fps'
$stage=Join-Path $mod 'dist\r13d'
$tmp=Join-Path $work 'tmp'
$ref=Join-Path $root 'research\r13_run\R13d'
foreach($dir in @($tmp,$stage,"$mod\src","$mod\tools","$mod\research\r7_memory","$stage\game_test")) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
Write-Output "Fixture $work"
$env:TEMP=$tmp; $env:TMP=$tmp; $env:TMPDIR=$tmp
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
foreach ($f in 'Magicka.exe','PolygonHead.dll','JigLibX.dll','XNAnimation.dll') { Copy-Item "$root\..\$f" $work }
Copy-Item "$work\Magicka.exe" "$work\Magicka.exe.before_firstperson_v11042"
Copy-Item "$root\src\*.cs" "$mod\src"
Copy-Item "$ref\MagickaFirstPerson.dll","$ref\PatchPolygonHead.exe","$ref\Mono.Cecil*.dll" $stage
Copy-Item "$ref\Mono.Cecil*.dll" "$mod\tools"
Copy-Item "$PSScriptRoot\a\tools\PatchMagicka.cs" "$mod\tools"
Copy-Item "$PSScriptRoot\a\research\ValidateOffline.ps1" "$mod\research"
foreach($tool in 'PeLaa.Core.ps1','Set-StagedLargeAddressAware.ps1','Verify-StagedLargeAddressAware.ps1') { Copy-Item "$root\research\r7_memory\$tool" "$mod\research\r7_memory" }
foreach ($subdir in 'input_fix','r11_controls','r12_input','r12_sword','runtime_mesh') {
    New-Item -ItemType Directory -Force "$mod\research\$subdir" | Out-Null
    Copy-Item "$root\research\$subdir\*.cs" "$mod\research\$subdir"
}
$infra=Get-Content "$root\tools\FirstPersonMod.Infrastructure.ps1" -Raw
$infra=$infra.Replace('D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\research\live_qa_mcp',$work)
if ($infra.Contains('live_qa_mcp')) {throw 'fixture infrastructure paths not isolated'}
$infra | Set-Content "$mod\tools\FirstPersonMod.Infrastructure.ps1" -Encoding UTF8
Push-Location $mod
try {
    git apply --ignore-space-change "$PSScriptRoot\laa-default.diff"
    if ($LASTEXITCODE -ne 0) {throw 'diff failed'}
    & $compiler /nologo /target:exe /platform:x86 "/out:$stage\PatchMagicka.exe" "/reference:$stage\Mono.Cecil.dll" "/reference:$stage\Mono.Cecil.Rocks.dll" "$mod\tools\PatchMagicka.cs"
    if ($LASTEXITCODE -ne 0) {throw 'Compile failed'}
    $file="$stage\Magicka.FPS.staged.exe"
    $validate="$mod\research\ValidateOffline.ps1"
    & pwsh.exe -NoProfile -File $validate -StageDir $stage
    if ($LASTEXITCODE -ne 0) {throw 'ValidateOffline failed'}
    $hash=(Get-FileHash $file).Hash
    & "$PSScriptRoot\VerifyLaunch.ps1" -PostCecil "$ref\Magicka.FPS.staged.exe" -LaunchCopy $file
    & "$mod\research\r7_memory\Set-StagedLargeAddressAware.ps1" -StageDir $stage
    if ((Get-FileHash $file).Hash -ne $hash) {throw 'stage_preview helper modified LAA image'}
    Copy-Item $file "$stage\game_test\Magicka.exe"
    & "$mod\research\r7_memory\Verify-StagedLargeAddressAware.ps1" -StageDir $stage
    $manual="$mod\dist\Magicka.FPS.staged.exe"
    Copy-Item "$stage\PatchMagicka.exe" "$mod\tools"
    Copy-Item "$stage\MagickaFirstPerson.dll" "$mod\dist"
    & "$mod\tools\PatchMagicka.exe" "$work\Magicka.exe" "$mod\dist\MagickaFirstPerson.dll" $manual
    if ($LASTEXITCODE -ne 0 -or (Get-FileHash $manual).Hash -ne $hash) {throw 'install.ps1 patcher invocation mismatch'}
    Write-Output 'PASS install.ps1 patcher invocation matches staged output'
    $negative=Join-Path $mod 'dist\negative'
    New-Item -ItemType Directory -Path $negative | Out-Null
    Copy-Item "$ref\Magicka.FPS.staged.exe" $negative
    $result=& pwsh.exe -NoProfile -File $validate -StageDir $negative 2>&1
    if ($LASTEXITCODE -eq 0 -or ($result -join ' ') -notmatch 'lacks LAA') { throw ('negative check failed '+$result) }
    Write-Output 'PASS rejected stale pre-existing EXE lacking LAA'
} finally { Pop-Location }

