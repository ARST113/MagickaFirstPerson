# Run on Windows with a local installation. No game or third-party installer is run.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$GameDir,
    [Parameter(Mandatory=$true)][string]$Installer,
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [string]$CommunityDir
)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $GameDir).ProviderPath
$setup=(Resolve-Path -LiteralPath $Installer).ProviderPath
if (Test-Path -LiteralPath $OutputDir) {throw 'Choose a new test folder.'}
$lab=[IO.Directory]::CreateDirectory($OutputDir).FullName
$dependencies=@('Magicka.exe','PolygonHead.dll','JigLibX.dll','XNAnimation.dll',
    'steam_api.dll','SteamWrapper.dll','BouncyCastle_GameSparks.dll','GameSparks.Api.dll',
    'GameSparks.dll','Interop.UPNPLib.dll','Magicka.exe.config','PdxConnect.dll',
    'pops_api.dll','PopsApiWrapper.dll','XInputHelper.dll')
function Invoke-SetupTest([string]$Label,[string]$Mode,[bool]$ExpectFailure=$false) {
    $proc=Start-Process -FilePath $setup -ArgumentList @($Mode,'--no-shortcut','--game-dir',('"'+$root+'"')) -WorkingDirectory $lab -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput "$lab\$Label.log" -RedirectStandardError "$lab\$Label.err"
    $problem=[IO.File]::ReadAllText("$lab\$Label.err")
    if ($ExpectFailure) {
        if (!$proc.ExitCode -or (Test-Path -LiteralPath $installed) -or !$problem.Contains('Magicka.exe')) {throw "Bad error handling in $Label"}
    } elseif ($proc.ExitCode) { throw "$Label - $problem" }
}
$cases=@('Steam','Invalid','Missing')
if ($CommunityDir) {$cases+='Community'}
foreach($case in $cases) {
    $root=Join-Path $lab "$case Library\Magicka"
    $installed=Join-Path $root 'FirstPersonMod\dist\fps_r29f'
    foreach ($folder in 'Content','Cursors','SaveData'){[void][IO.Directory]::CreateDirectory("$root\$folder")}
    if ($case -eq 'Missing'){
        Invoke-SetupTest $case '--install-only' $true
        Write-Output 'PASS missing Magicka.exe'
        continue
    }
    foreach ($file in $dependencies){Copy-Item -LiteralPath "$game\$file" -Destination $root}
    if ($case -eq 'Invalid'){
        [IO.File]::WriteAllText("$root\Magicka.exe",'Not a managed game')
        Invoke-SetupTest $case '--install-only' $true
        Write-Output 'PASS invalid assembly, no partial install'
        continue
    }
    if ($case -eq 'Community'){
        foreach ($file in 'Magicka.exe','PolygonHead.dll','Magicka.GcDiagnostics.dll'){
            Copy-Item -LiteralPath "$CommunityDir\$file" -Destination $root -Force
        }
        [void][IO.Directory]::CreateDirectory("$root\CommunityPatch\GcDiagnostics\test")
        [IO.File]::WriteAllText("$root\CommunityPatch\GcDiagnostics\test\marker.txt",'nested')
        [IO.File]::WriteAllLines("$root\CommunityPatch\patch-settings.ini",@('[MagickaCommunityPatch]','auto_update=true','usage_sharing=false'))
    }
    $source=@(Get-ChildItem -LiteralPath $root -Recurse -File | Get-FileHash)
    Invoke-SetupTest $case '--install-only'
    $gt=Join-Path $installed 'game_test'
    & "$PSScriptRoot\Test-Install.ps1" -GameDir $root -Version R29f
    if ($case -eq 'Community'){
        $ini=Get-Content -LiteralPath "$gt\CommunityPatch\patch-settings.ini"
        if ($ini -notcontains 'usage_sharing=false' -or $ini -notcontains 'auto_update=false' -or
            !(Test-Path -LiteralPath "$gt\CommunityPatch\GcDiagnostics\test\marker.txt")) {throw 'Community Patch settings'}
    }
    [IO.File]::WriteAllText("$gt\SaveData\campaign.sav",'keep')
    $writer=[IO.BinaryWriter]::new([IO.File]::Create("$gt\SaveData\Settings.sav"))
    try {
        $writer.Write('9.9.9.custom')
        $writer.Write([byte[]]::new(15))
        $writer.Write([int16]1280); $writer.Write([int16]720); $writer.Write([int16]60); $writer.Write($false)
    } finally { $writer.Dispose() }
    Invoke-SetupTest "$case-repeat" '--install-only'
    Invoke-SetupTest "$case-check" '--check-only'
    if ([IO.File]::ReadAllText("$gt\SaveData\campaign.sav") -ne 'keep'){throw 'Save overwritten'}
    foreach ($item in $source) {
        if((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash){throw "Changed source $($item.Path)"}
    }
    $p=Start-Process -FilePath "$installed\Magicka-FPS.exe" -ArgumentList '--check' -WorkingDirectory $installed -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode){throw 'Launcher check'}
    Write-Output "PASS $case install, retry, original files, saves, launcher"
}
