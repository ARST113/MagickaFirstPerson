# Standalone offline collision and route survey. Does not build or launch the game or mod.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod = (Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game = (Resolve-Path -LiteralPath "$mod\..").ProviderPath
$work = Join-Path $root ('check-' + [Guid]::NewGuid().ToString('N'))
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldTmpDir = $env:TMPDIR
function Assert-EdgeCommand([string]$phase) {
    if ($LASTEXITCODE -ne 0) { throw "$phase exited with $LASTEXITCODE" }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $py="$env:USERPROFILE/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
    $base="$mod\research\r13_ewcontrol"
    [void][Reflection.Assembly]::LoadFrom("$base\Mono.Cecil.dll")
    $asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$game\Magicka.exe.before_firstperson_v11042")
    try {
        $manager=$asm.MainModule.GetType('Magicka.Physics.PhysicsManager')
        $il=@($manager.Methods | ForEach-Object {$_.Body.Instructions})
        $registered=$false
        $epsilon=0.0
        for ($i=1;$i -lt $il.Count;$i++){
            $call=$il[$i].Operand.Name
            if ($call -eq 'RegisterCollDetectFunctor' -and $il[$i-1].Operand.DeclaringType.Name -eq 'CustomCapsuleStaticMesh'){$registered=$true}
            if ($call -eq 'set_AllowedPenetration'){$epsilon=[double]$il[$i-1].Operand}
        }
        if (!$registered -or [math]::Abs($epsilon-.001) -gt .0000001) {throw 'PhysicsManager configuration differs'}
        Write-Output 'PASS registered CustomCapsuleStaticMesh and .001 allowed penetration in original executable'
    } finally { $asm.Dispose() }
    & $compiler /nologo /target:exe /platform:x86 "/out:$work\WizardCapsule.exe" "$mod\research\r13_motion\WizardCapsule.cs"
    Assert-EdgeCommand 'Compile XNB size probe'
    & "$work\WizardCapsule.exe" "$game\Content\Data\Characters\Wizard.xnb"
    Assert-EdgeCommand 'Verify capsule dimensions'
    & $compiler /nologo /target:exe /platform:x86 /unsafe "/reference:$xna" "/reference:$game\JigLibX.dll" "/out:$work\EdgeProbe.exe" "$root\EdgeProbe.cs"
    Assert-EdgeCommand 'Compile contact fixtures'
    Copy-Item -LiteralPath "$game\JigLibX.dll" -Destination $work
    & $py -B "$root\Geometry.py" $work
    Assert-EdgeCommand 'Read measurements and generate fixtures'
    & "$work\EdgeProbe.exe" "$base\triangles.tsv" "$work\fixtures.tsv" "$work\contacts.tsv" "$game\Magicka.exe.before_firstperson_v11042"
    Assert-EdgeCommand 'Original Magicka geometry contact checks'
    & $py -B "$root\Results.py" $work
    Assert-EdgeCommand 'Check D1 movement, D11-D17 contacts, 135 arrival points'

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
