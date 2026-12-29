# Per-checkout temporary storage and an exclusive build/stage/validation lock.
# The lock file is intentionally persistent: releasing only closes the handle,
# so a process can never delete a lock that another process has acquired.

$script:ModCheckout = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$script:ModTempDirectory = Join-Path $script:ModCheckout 'research\live_qa_mcp\tmp'
$script:ModBuildStageLockPath = Join-Path $script:ModCheckout 'research\live_qa_mcp\build-stage.lock'

function Assert-ModCheckoutPath {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][string]$Path)

    $fullPath = [IO.Path]::GetFullPath($Path)
    if (!$fullPath.StartsWith($script:ModCheckout.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Expected a temporary path under the current mod checkout. Got $fullPath"
    }
    return $fullPath
}

function Assert-ModCheckoutDirectory {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][string]$Path)

    $fullPath = Assert-ModCheckoutPath -Path $Path
    if (Test-Path -LiteralPath $fullPath) {
        if (-not (Test-Path -LiteralPath $fullPath -PathType Container)) {
            throw "Expected a directory, found a file: $fullPath"
        }
        return $fullPath
    }

    # Directory.CreateDirectory is idempotent, so concurrent first starts do
    # not race between a separate existence check and directory creation.
    [IO.Directory]::CreateDirectory($fullPath) | Out-Null
    if (-not (Test-Path -LiteralPath $fullPath -PathType Container)) {
        throw "Failed to create directory $fullPath"
    }
    return $fullPath
}

function Initialize-ModTempDirectory {
    $tempDirectory = Assert-ModCheckoutDirectory -Path $script:ModTempDirectory
    $env:TEMP = $tempDirectory
    $env:TMP = $tempDirectory
    $env:TMPDIR = $tempDirectory
}

function Enter-ModBuildLock {
    [CmdletBinding()]
    param([string]$LockPath = $script:ModBuildStageLockPath)

    $fullPath = Assert-ModCheckoutPath -Path $LockPath
    [void](Assert-ModCheckoutDirectory -Path ([IO.Path]::GetDirectoryName($fullPath)))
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
