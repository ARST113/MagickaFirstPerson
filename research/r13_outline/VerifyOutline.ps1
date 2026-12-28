# Rebuild the isolated candidate from the diff. No Magicka entry point is called.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-OutlineCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    New-Item -ItemType Directory -Path "$work\tools" | Out-Null
    Copy-Item -LiteralPath "$mod\tools\PatchMagicka.cs" -Destination "$work\tools"
    $patcher = "$work\tools\PatchMagicka.cs"
    if (-not (Select-String -Quiet -SimpleMatch 'static void InstallAvatarOutlineHook(' -LiteralPath $patcher)) {
        & git -C $work apply --check "$root\avatar-outline.diff"
        Assert-OutlineCommand 'git apply --check'
        & git -C $work apply "$root\avatar-outline.diff"
        Assert-OutlineCommand 'git apply'
    }
    $source = "$game\Magicka.exe.before_firstperson_v11042"
    if (-not (Test-Path -LiteralPath $source)) { $source = "$game\Magicka.exe" }
    $compiler2 = "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $compiler4 = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    Copy-Item -LiteralPath "$mod\research\r13_run\R13d\MagickaFirstPerson.dll" -Destination $work
    Copy-Item -LiteralPath "$mod\tools\Mono.Cecil.dll","$mod\tools\Mono.Cecil.Rocks.dll" -Destination $work
    & $compiler4 /nologo /target:exe /platform:x86 "/out:$work\PatchMagicka.exe" "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" $patcher
    Assert-OutlineCommand 'Cecil patcher'
    & "$work\PatchMagicka.exe" $source "$work\MagickaFirstPerson.dll" "$work\candidate.exe"
    Assert-OutlineCommand 'Offline apply'
    & $compiler2 /target:exe /nologo /platform:x86 "/out:$work\OutlineJit.exe" "$root\OutlineJit.cs"
    Assert-OutlineCommand 'JIT test compile'
    & "$work\OutlineJit.exe" "$work\candidate.exe" $game
    Assert-OutlineCommand 'JIT'
    [void][System.Reflection.Assembly]::LoadFrom("$mod\tools\Mono.Cecil.dll")
    [void][System.Reflection.Assembly]::LoadFrom("$mod\tools\Mono.Cecil.Rocks.dll")
    $baseline = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($source)
    $preview = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$work\candidate.exe")
    try {
        $type = "Magicka.GameLogic.Entities.Avatar"
        $original = $baseline.MainModule.GetType($type).Methods | Where-Object { $_.Name -eq 'Update' -and $_.Parameters.Count -eq 2 }
        $target = $preview.MainModule.GetType($type).Methods | Where-Object { $_.Name -eq 'Update' -and $_.Parameters.Count -eq 2 }
        [Mono.Cecil.Rocks.MethodBodyRocks]::SimplifyMacros($original.Body)
        [Mono.Cecil.Rocks.MethodBodyRocks]::SimplifyMacros($target.Body)
        $code = $target.Body.Instructions
        $old = $original.Body.Instructions
        $guards = @($code | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'HideThirdPersonBody' })
        if ($guards.Count -ne 1 -or $code.Count -ne $old.Count + 3) { throw 'Unexpected IL delta' }
        $guard = $guards[0]
        $branch = $guard.Next
        $projections = @($code | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'AddProjection' })
        if ($projections.Count -ne 2 -or $guard.Previous.Operand -ne $target.Body.ThisParameter -or
            $branch.OpCode.Name -ne 'brtrue' -or $branch.Operand -ne $projections[0].Next -or
            $code.IndexOf($projections[0]) - $code.IndexOf($branch) -ne 6 -or
            $projections[0].Previous.Operand.VariableType.Name -ne 'OutlineRenderData' -or
            $projections[1].Previous.Operand.VariableType.Name -ne 'TargettingRenderData') {
            throw 'Unexpected guard branch or projection type'
        }
        $oldCalls = @($old | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] } | ForEach-Object { $_.Operand.FullName })
        $newCalls = @($code | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_ -ne $guard } | ForEach-Object { $_.Operand.FullName })
        if ($oldCalls.Count -ne $newCalls.Count -or ($oldCalls -join '|') -ne ($newCalls -join '|')) {
            throw 'Unexpected change to native method calls'
        }
        Write-Output ("PASS Avatar.Update adds 3 instructions, {0} native calls unchanged, only OutlineRenderData skipped" -f $oldCalls.Count)
    }
    finally {
        $baseline.Dispose()
        $preview.Dispose()
    }
}
finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    $env:TMPDIR = $oldTmpDir
    if (Test-Path -LiteralPath $work -PathType Container) {
        $resolved = (Resolve-Path -LiteralPath $work).ProviderPath
        if ($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
            [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
