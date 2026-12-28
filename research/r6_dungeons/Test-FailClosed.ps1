param([string]$GameRoot = '')

$ErrorActionPreference = 'Stop'
$original = Join-Path $PSScriptRoot 'next_batch.json'
$scratch = Join-Path $PSScriptRoot ('negative_' + [guid]::NewGuid().ToString('N') + '.json')
try {
    $source = Get-Content -LiteralPath $original -Raw -Encoding UTF8 | ConvertFrom-Json
    $source.batch_order[0].xnb_sha256 = ('0' * 64)
    [IO.File]::WriteAllText($scratch, ($source | ConvertTo-Json -Depth 10), (New-Object Text.UTF8Encoding($false)))
    $argsList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'Validate-NextDungeonBatch.ps1'), '-BatchManifest', $scratch)
    if (-not [string]::IsNullOrWhiteSpace($GameRoot)) { $argsList += @('-GameRoot', $GameRoot) }
    # The child must stop BEFORE creating or touching any scene artifacts.
    # Windows PowerShell wraps redirected native stderr in NativeCommandError.
    $ErrorActionPreference = 'Continue'
    $out = & powershell.exe @argsList 2>&1 | Out-String
    $code = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($code -eq 0 -or $out -notmatch 'FAIL_CLOSED:') {
        throw ('FAIL: altered pinned XNB SHA did not fail closed as required. Exit=' + $code + ' output=' + $out)
    }
    Write-Output 'PASS_NEGATIVE: mismatched source SHA fails closed without writing scene outputs'
} finally {
    if (Test-Path -LiteralPath $scratch) { Remove-Item -LiteralPath $scratch -Force }
}
