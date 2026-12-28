# Shared D:-only temporary storage and an exclusive build/stage/validation lock.
# The lock file is intentionally persistent: releasing only closes the handle,
# so a process can never delete a lock that another process has acquired.

$script:ModTempDirectory = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\research\live_qa_mcp\tmp'
$script:ModBuildStageLockPath = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\research\live_qa_mcp\build-stage.lock'

function Assert-ModDOnlyPath {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][string]$Path)

    $fullPath = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetPathRoot($fullPath) -ne 'D:\') {
        throw "Refusing to use a path outside D: for FirstPersonMod infrastructure: $fullPath"
    }
    return $fullPath
}

function Assert-ModDOnlyDirectory {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][string]$Path)

    $fullPath = Assert-ModDOnlyPath -Path $Path
    if (Test-Path -LiteralPath $fullPath) {
        if (-not (Test-Path -LiteralPath $fullPath -PathType Container)) {
            throw "Expected a directory on D:, found a file: $fullPath"
        }
        return $fullPath
    }

    # Directory.CreateDirectory is idempotent, so concurrent first starts do
    # not race between a separate existence check and directory creation.
    [IO.Directory]::CreateDirectory($fullPath) | Out-Null
    if (-not (Test-Path -LiteralPath $fullPath -PathType Container)) {
        throw "Failed to create directory on D: $fullPath"
    }
    return $fullPath
}

function Initialize-ModTempDirectory {
    $tempDirectory = Assert-ModDOnlyDirectory -Path $script:ModTempDirectory
    $env:TEMP = $tempDirectory
    $env:TMP = $tempDirectory
    $env:TMPDIR = $tempDirectory
}

function Enter-ModBuildLock {
    [CmdletBinding()]
    param([string]$LockPath = $script:ModBuildStageLockPath)

    $fullPath = Assert-ModDOnlyPath -Path $LockPath
    [void](Assert-ModDOnlyDirectory -Path ([IO.Path]::GetDirectoryName($fullPath)))
    try {
        $stream = [IO.File]::Open(
            $fullPath,
            [IO.FileMode]::OpenOrCreate,
            [IO.FileAccess]::ReadWrite,
            [IO.FileShare]::None)
    } catch [IO.IOException] {
        throw "Build/stage/validation lock is busy; another process holds it: $fullPath"
    } catch [UnauthorizedAccessException] {
        throw "Cannot acquire build/stage/validation lock: $fullPath. $($_.Exception.Message)"
    }

    try {
        $owner = "owner_pid=$PID`r`nowner_machine=$env:COMPUTERNAME`r`nacquired_utc=$([DateTime]::UtcNow.ToString('o'))`r`n"
        $bytes = [Text.Encoding]::UTF8.GetBytes($owner)
        $stream.Position = 0
        $stream.SetLength(0)
        $stream.Write($bytes, 0, $bytes.Length)
        $stream.Flush()
    } catch {
        $stream.Dispose()
        throw
    }

    return $stream
}

function Exit-ModBuildLock {
    param([System.IO.FileStream]$Lock)

    if ($null -ne $Lock) {
        $Lock.Dispose()
    }
}
