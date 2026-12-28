# Read-only verification of the November 10 shoreline evidence.
# The only file this script writes is evidence.json beside itself.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$folder = $PSScriptRoot
$project = [IO.Path]::GetFullPath((Join-Path $folder '..\..'))
$game = [IO.Path]::GetFullPath((Join-Path $project '..'))
$stage = Join-Path $project 'dist\rooms_integration_20261110_qoder_r5_skywall\game_test'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL $message" }
}
function SourceHash([string]$relative) {
    $file = Join-Path $game $relative
    Require (Test-Path -LiteralPath $file) "Missing original: $relative"
    return (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
}
function ReadRequired([string]$path) {
    Require (Test-Path -LiteralPath $path) "Missing source: $path"
    return [IO.File]::ReadAllText($path)
}

$originalExeHash = SourceHash 'Magicka.exe'
$backupExeHash = SourceHash 'Magicka.exe.before_firstperson_v11042'
$originalPolygonHash = SourceHash 'PolygonHead.dll'
$backupPolygonHash = SourceHash 'PolygonHead.dll.before_firstperson_v11042'
Require ($originalExeHash -eq $backupExeHash) 'Live Magicka.exe differs from the original pinned backup'
Require ($originalPolygonHash -eq $backupPolygonHash) 'Live PolygonHead.dll differs from the pinned backup'

$dllPath = Join-Path $stage 'MagickaFirstPerson.dll'
Require (Test-Path -LiteralPath $dllPath) 'Staged r5 MagickaFirstPerson.dll missing'
$stageDllHash = (Get-FileHash -LiteralPath $dllPath -Algorithm SHA256).Hash
Require ($stageDllHash -eq '83D715FFFB9AF983CF1EA122F98356F46C8CAA29259D400B9392B4FC653A7511') 'r5 stage DLL changed since diagnosis'

$r5 = ReadRequired (Join-Path $folder 'native\staged_r5_RuntimeHooks.cs')
$begin = $r5.IndexOf('private static Vector3 ClampToNavMesh(', [StringComparison]::Ordinal)
$end = $r5.IndexOf('public static void AfterCharacterForces(', [StringComparison]::Ordinal)
Require ($begin -ge 0 -and $end -gt $begin) 'Cannot identify r5 navmesh clamp method'
$clamp = $r5.Substring($begin, $end - $begin)
Require ([regex]::IsMatch($clamp, 'sIndoorsProperty\s*!=\s*null\s*&&\s*!\(bool\)sIndoorsProperty\.GetValue\([\s\S]*?return movement\s*;')) 'Missing proven outdoor early return in r5 stage'
Require ([regex]::IsMatch($r5, 'CollisionEnabled\s*=\s*false\s*;')) 'Missing FPS camera collision disable in r5 stage'

$water = ReadRequired (Join-Path $folder 'native\Magicka_Levels_Water.cs')
$liquid = ReadRequired (Join-Path $folder 'native\Magicka_Levels_Liquid.cs')
$body = ReadRequired (Join-Path $project 'research\CharacterBody.decompiled.cs')
$level = ReadRequired (Join-Path $project 'research\map\Magicka_Levels_LevelModel.cs')

Require ([regex]::IsMatch($water, 'public bool Cull\(BoundingFrustum iViewFrustum\)[\s\S]{0,100}return false\s*;')) 'Water render-data culling invariant changed'
Require ($water.Contains('DrawIndexedPrimitives') -and $water.Contains('mWaterVertices = iInput.ReadObject<VertexBuffer>()')) 'Native water is not the expected indexed XNB mesh'
Require ($water.Contains('mWaterCollisionMesh = new WaterMesh()') -and $water.Contains('mCollisionSkin.AddPrimitive(mWaterCollisionMesh')) 'Native WaterMesh collision registration missing'
Require ($liquid.Contains('new Water(effect as RenderDeferredLiquidEffect')) 'Liquid XNB dispatch has changed'
Require ($level.Contains('mWaters[m] = Liquid.Read(iInput, this, null);')) 'LevelModel water XNB read missing'
Require ($body.Contains('collisionSkin.GetPrimitiveLocal(num2) is WaterMesh') -and $body.Contains('Owner.Drown()') -and $body.Contains('mIsInWater = flag;')) 'Native water contact/death path changed'
Require ($body.Contains('MathHelper.Clamp(1f - Owner.WaterDepth * 0.5f, 0.5f, 1f)')) 'Native depth speed reduction missing'

$xmlOutdoors = Join-Path $game 'Content\Levels\MountainDale\md_s1.xml'
$xmlIndoors = Join-Path $game 'Content\Levels\WizardCastle\wc_s2.xml'
[xml]$outdoorScene = Get-Content -LiteralPath $xmlOutdoors -Raw
[xml]$indoorScene = Get-Content -LiteralPath $xmlIndoors -Raw
Require ($outdoorScene.Scene.Indoor -eq 'false') 'md_s1 outdoor XML classification changed'
Require ($indoorScene.Scene.Indoor -eq 'true') 'wc_s2 indoor XML classification changed'

$driftPath = Join-Path $stage 'MagickaFirstPerson.drift.log'
$drift = @(Get-Content -LiteralPath $driftPath)
$waterContacts = @($drift | Where-Object { $_ -match 'static/Water/' })
$deathInWater = @($drift | Where-Object { $_ -match 'static/Water/' -and $_ -match 'mIsInWater' -and $_ -match 'DeadState' })
$levelContacts = @($drift | Where-Object { $_ -match 'static/LevelModel/' })
Require ($deathInWater.Count -ge 1) 'r5 log no longer contains the water death observation'

$inputPath = Join-Path $stage 'MagickaFirstPerson.log'
$inputLines = @(Get-Content -LiteralPath $inputPath)
$activeW = @($inputLines | Where-Object { $_ -match '^FPS input W=True' })
Require ($activeW.Count -ge 1) 'r5 log contains no active W input samples'

$out = [ordered]@{
    evidence_version = 'r6_shore_1'
    analysis = 'offline read-only'
    original_sha256 = [ordered]@{
        Magicka_exe = $originalExeHash
        PolygonHead_dll = $originalPolygonHash
        wc_s2_xnb = (SourceHash 'Content\Levels\WizardCastle\wc_s2.xnb')
        md_s1_xnb = (SourceHash 'Content\Levels\MountainDale\md_s1.xnb')
    }
    staged_r5_dll_sha256 = $stageDllHash
    scene_xml = [ordered]@{ wc_s2_indoors = $true; md_s1_indoors = $false }
    verified_code = [ordered]@{
        r5_outdoor_navmesh_clamp_bypass = $true
        r5_fps_camera_collision_disabled = $true
        native_water_indexed_finite_mesh_from_xnb = $true
        native_water_render_cull_returns_false = $true
        native_water_contact_damping_and_drown = $true
    }
    logs = [ordered]@{
        drift_lines = $drift.Count
        lines_with_static_water = $waterContacts.Count
        lines_with_static_level_model = $levelContacts.Count
        lines_with_water_and_dead_state = $deathInWater.Count
        input_lines = $inputLines.Count
        active_W_samples = $activeW.Count
        observed_water_death_example = $deathInWater[0].Trim()
    }
    unresolved = @('Exact shoreline scene and frame capture', 'Body position and velocity across blocked frames', 'Contact normals/primIDs', 'Geometry footprint of the affected XNB water patch')
}
$target = Join-Path $folder 'evidence.json'
$out | ConvertTo-Json -Depth 8 | Out-File -LiteralPath $target -Encoding utf8
Write-Host ('PASS original Magicka.exe and PolygonHead.dll match their backups')
Write-Host ('PASS staged r5 SHA and outdoor navmesh bypass')
Write-Host ('PASS native Water/XNB indexed mesh and water physics checks')
Write-Host ('PASS r5 logs: {0} static/Water line(s), {1} dead-in-water line(s), {2} W-input samples' -f $waterContacts.Count,$deathInWater.Count,$activeW.Count)
Write-Host ("PASS reproducible report: $target")
