# Standalone offline asset checks. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-LeafCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    # Work on an isolated text copy only. Re-running after integration should
    # validate the actual implementation if the patch is already present.
    New-Item -ItemType Directory -Path "$work\src" | Out-Null
    Copy-Item -LiteralPath "$mod\src\NativeStaffTrial.cs" -Destination "$work\src\NativeStaffTrial.cs"
    if (Select-String -Quiet -LiteralPath "$work\src\NativeStaffTrial.cs" -Pattern 'private static bool NeedsLeafCutout') {
        & git -C "$work" apply --reverse --check "$root\leaf-cutout.diff"
        Assert-LeafCommand 'Verify integrated patch on isolated text copy'
        Write-Output 'PASS patch present, reverse check on isolated text copy'
    } else {
        & git -C "$work" apply --whitespace=error-all "$root\leaf-cutout.diff"
        Assert-LeafCommand 'Patch isolated copy'
        Write-Output 'PASS patch applied to isolated copy'
    }
    $source=[IO.File]::ReadAllText("$work\src\NativeStaffTrial.cs")
    $owner=[IO.File]::ReadAllText("$mod\src\NativeHandsCandidate.cs")
    if ($source -notmatch 'part\.LeafCutout = NeedsLeafCutout\(originalItem\.Name, sourceEffect\);' -or
        $source -notmatch '(?s)pass\.Begin\(\);\s*try\s*\{\s*DrawPart\(part, visibility\);\s*\}\s*finally \{ pass\.End\(\);' -or
        $source -notmatch 'effect\.Alpha = visibility;' -or
        $owner -notmatch '(?s)SetColorPassState\(render, [^,]*, false\);.*?DrawViewmodelGeometry\(device,.*?SetColorPassState\(render, [^,]*, true\);.*?DrawViewmodelGeometry\(device,' -or
        $owner -notmatch 'sStaff\.Draw\(staffVisual, projection, visibility\);') { throw 'Viewmodel draw order or forwarding changed' }
    $checked=@('private static bool NeedsLeafCutout', 'private void DrawPart', 'private void SubmitPart') | ForEach-Object {
        $snippet=[regex]::Match($source,'(?ms)^        ' + [regex]::Escape($_) + '\(.*?^        \}')
        if (!$snippet.Success) { throw "Missing method $_" }
        $snippet.Value
    }
    $harness=[IO.File]::ReadAllText("$root\LeafChecks.cs").Replace('/*CHECKED_METHODS*/',($checked -join [Environment]::NewLine))
    Set-Content -LiteralPath "$work\Checks.cs" -Value $harness -Encoding UTF8
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $compiler35="$env:WINDIR\Microsoft.NET\Framework\v3.5\csc.exe"
    & $compiler35 /nologo /target:library /platform:x86 /define:API "/reference:$xna" "/reference:$game\PolygonHead.dll" "/out:$work\LeafApi.dll" "$work\Checks.cs"
    Assert-LeafCommand 'Leaf API contract'
    Write-Output 'PASS extracted handlers compile with XNA 3.1 and PolygonHead, depth and colour call sites present'
    & $compiler35 /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\LeafMock.exe" "$work\Checks.cs"
    Assert-LeafCommand 'Leaf mock compile'
    & "$work\LeafMock.exe"
    Assert-LeafCommand 'Leaf mock test'
    $compiler4 = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    & $compiler4 /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /main:InspectStaff "/out:$work\InspectStaff.exe" "$root\InspectStaff.cs" "$mod\rebuild_all\textures\XnbTextureDecode.cs"
    Assert-LeafCommand 'Offline probe compile'
    Set-Content -LiteralPath "$work\InspectStaff.exe.config" -Value '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    $samples=@("$game\Content\Data\items\Wizard\staff_of_life.xnb")
    $samples+=@(Get-ChildItem "$game\Content\Models\Items_Wizard" -Filter 'staff_life*.xnb' -File | Select-Object -ExpandProperty FullName)
    $samples+=@("$game\Content\Data\Items\Wizard\weapon_blade_of_surt.xnb", "$game\Content\Models\Items_Wizard\sword_flaming_0.xnb", "$game\Content\Models\Items_Wizard\surtr_0.xnb")
    $samples+=$args
    $facts = & "$work\InspectStaff.exe" @samples
    Assert-LeafCommand 'Metadata and alpha'
    $facts | Where-Object { $_ -notmatch 'sha256' }
    if (!($facts -match 'staff_life_0 alpha=1 disabled=False mask=False diffuse=staff_life_1 ') -or
        !($facts -match 'Alpha 64x128 zero=719,255=7473,<128=719,>=128=7473') -or
        !($facts -match 'sword_flaming_0 alpha=1 disabled=False mask=False diffuse=surtr_0 ')) { throw 'Installed stock XNB differs' }
    $scan = & "$work\InspectStaff.exe" --scan "$game\Content\Models\Items_Wizard"
    Assert-LeafCommand 'Item material survey'
    if (!($scan -match 'staff_life_0 .* Dxt5 64x128 zero=719 full=7473 partial=0') -or
        !($scan -match 'sword_flaming_0 .* Dxt1 32x64 zero=0 full=2048 partial=0')) { throw 'Stock profile mismatch' }
    $scan | Where-Object { $_ -notmatch 'zero=0 ' -or $_ -match 'mask=True|layer1|surtr_0|TOTAL' }
    Write-Output 'PASS installed material and alpha checks'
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
