# Creates an independent runnable sandbox ONLY under this research folder.
# THIS SCRIPT NEVER STARTS MAGICKA. Run only after prime's live QA exits.
# It copies Content/Cursors to a NEW local asset store; no links to original
# game content or original SaveData are used in the runnable stage.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateSet('probe','draw','anchor')][string]$Mode,
    [switch]$CopyAssets
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path (Join-Path $root '../..')).Path
$game=(Resolve-Path (Join-Path $mod '..')).Path
$baseline=(Resolve-Path (Join-Path $mod 'dist/rooms_integration_20261110_r7_refcount_candidate/game_test')).Path
$dir=(Resolve-Path (Join-Path $root ('stage_'+$Mode))).Path
$output=Join-Path $dir 'game_test'
$assets=Join-Path $root 'sandbox_assets'
$original=Join-Path $game 'Magicka.exe'
$originalPoly=Join-Path $game 'PolygonHead.dll'
$expectedExe='D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3'
$expectedPoly='AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8'
$expectedR7='3693DE59F923C411E5598D9C41E9F079E0BBDD011A3BF2138A24098E1335C018'
$preppedExe=Join-Path $dir 'Magicka.r7refcount.native.preview.exe'
$preppedDll=Join-Path $dir 'MagickaFirstPerson.dll'

function Sha([string]$file) { (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
function Require([bool]$yes,[string]$message) { if (!$yes) {throw $message} }
function CopyDirectory([string]$src,[string]$dst) {
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    & robocopy.exe $src $dst /E /COPY:DAT /DCOPY:DAT /R:1 /W:1 /NP /NFL /NDL /NJH /NJS | Out-Null
    Require ($LASTEXITCODE -lt 8) ("robocopy failed exit="+$LASTEXITCODE+" source="+$src)
}

Require ((Sha $original) -eq $expectedExe) 'Original Magicka.exe changed'
Require ((Sha $originalPoly) -eq $expectedPoly) 'Original PolygonHead.dll changed'
Require ((Sha (Join-Path $baseline 'Magicka.exe')) -eq $expectedR7) 'R7 refcount baseline changed'
Require ((Test-Path $preppedExe -PathType Leaf) -and (Test-Path $preppedDll -PathType Leaf)) 'New native preview build missing'
Require (!(Test-Path -LiteralPath $output)) 'Native QA output already exists; refusing to reuse game files'
Require (@(Get-Process Magicka -ErrorAction SilentlyContinue).Count -eq 0) 'Another Magicka process is running; no sandbox construction now'
Require ($output.StartsWith($root+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) 'Destination outside isolated research root'

foreach($name in @('Content','Cursors')) {
    $src=Join-Path $game $name
    $dst=Join-Path $assets $name
    if ($CopyAssets) {
        # Robocopy is resumable if a prior copy was interrupted, and never
        # uses /MIR or deletes user data. Source assets are READ-ONLY inputs.
        CopyDirectory $src $dst
    } elseif (!(Test-Path $dst)) {
        Require ([bool]$CopyAssets) ("Independent cloned "+$name+" missing. Rerun with -CopyAssets AFTER prime game exits")
    }
    $inputStats=Get-ChildItem -LiteralPath $src -Recurse -File |
        Measure-Object -Property Length -Sum
    $copyStats=Get-ChildItem -LiteralPath $dst -Recurse -File |
        Measure-Object -Property Length -Sum
    Require ($inputStats.Count -eq $copyStats.Count -and
        $inputStats.Sum -eq $copyStats.Sum) ("Incomplete "+$name+" clone")
}
$asset='Models/Characters/Wizard/avatar_wizard1_mesh_0.xnb'
Require ((Sha (Join-Path $assets ('Content/'+$asset))) -eq
         (Sha (Join-Path $game ('Content/'+$asset)))) 'Avatar source asset copy differs'

New-Item -ItemType Directory -Force -Path $output | Out-Null
foreach($file in @(Get-ChildItem -LiteralPath $baseline -File)) {
    if ($file.Name -in @('Magicka.exe','MagickaFirstPerson.dll') -or
        $file.Name.EndsWith('.log',[StringComparison]::OrdinalIgnoreCase) -or
        $file.Name.StartsWith('errorReport_', [StringComparison]::OrdinalIgnoreCase)) {continue}
    Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $output $file.Name) -ErrorAction Stop
}
foreach($subdir in @('SaveData','FirstPersonEnclosures')) {
    $from=Join-Path $baseline $subdir
    if(Test-Path $from) { CopyDirectory $from (Join-Path $output $subdir) }
}
New-Item -ItemType Directory -Path (Join-Path $output 'cache') -Force | Out-Null
foreach($name in @('Content','Cursors')) {
    $link=Join-Path $output $name
    Require (!(Test-Path $link)) 'Sandbox link exists unexpectedly'
    New-Item -ItemType Junction -Path $link -Target (Join-Path $assets $name) | Out-Null
    $item=Get-Item -LiteralPath $link
    Require (($item.LinkType -eq 'Junction') -and
        ($item.Target[0] -eq (Join-Path $assets $name))) 'Sandbox junction target invalid'
}
Copy-Item -LiteralPath $preppedExe -Destination (Join-Path $output 'Magicka.exe')
Copy-Item -LiteralPath $preppedDll -Destination (Join-Path $output 'MagickaFirstPerson.dll')
Require ((Sha (Join-Path $output 'Magicka.exe')) -eq (Sha $preppedExe)) 'Staged executable hash differs'
Require ((Sha (Join-Path $output 'MagickaFirstPerson.dll')) -eq (Sha $preppedDll)) 'Staged runtime hash differs'
Require ((Sha $original) -eq $expectedExe -and (Sha $originalPoly) -eq $expectedPoly) 'Original binaries changed'

$manifest=[ordered]@{
  mode=$Mode
  input_r7_refcount_sha256=$expectedR7
  staged_exe_sha256=(Sha $preppedExe)
  staged_runtime_sha256=(Sha $preppedDll)
  sandbox_content=(Join-Path $assets 'Content')
  sandbox_game=$output
  game_started=$false
  native_world_item_suppression=$false
  has_original_game_content_junction=$false
  clone_avatar_xnb_sha256=(Sha (Join-Path $assets ('Content/'+$asset)))
  prepared_at_utc=[DateTime]::UtcNow.ToString('o')
}
$manifest | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $dir 'stage_manifest.json') -Encoding UTF8
Write-Output ('STAGE_READY_NO_LAUNCH '+$Mode+' '+$output)
