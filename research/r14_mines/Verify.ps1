$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path "$root/../..").Path
$game=(Resolve-Path "$mod/..").Path
$build="$root/../r13_run/R14f"
$work="$root/check-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
New-Item "$work/tools" -ItemType Directory -Force | Out-Null
$env:TMP=$env:TEMP=$env:TMPDIR=$work
Copy-Item "$root/../r13_run/R14f-sources/PatchMagicka.cs" "$work/tools"
Push-Location $work
try {
    git apply --no-index --check "$root/Mines.diff"
    if($LASTEXITCODE){throw "diff mismatch"}
    git apply --no-index "$root/Mines.diff"
    if($LASTEXITCODE){throw "diff apply"}
    Copy-Item "$build/Mono.Cecil.dll","$build/Mono.Cecil.Rocks.dll","$build/MagickaFirstPerson.dll","$game/JigLibX.dll","$game/XNAnimation.dll" $work
    Copy-Item "$build/PolygonHead.FPS.staged.dll" "$work/PolygonHead.dll"
    $csc4="$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe"
    & $csc4 /nologo /target:exe /platform:x86 /reference:Mono.Cecil.dll /reference:Mono.Cecil.Rocks.dll /out:patch.exe "$work\tools\PatchMagicka.cs"
    if($LASTEXITCODE){throw "compile patcher"}
    & ./patch.exe "$game/Magicka.exe.before_firstperson_v11042" "$work/MagickaFirstPerson.dll" "$work/candidate.bin" | Select-String 'armor draw|error|exception'
    if($LASTEXITCODE){throw "patcher failed"}
    $csc2="$env:WINDIR/Microsoft.NET/Framework/v2.0.50727/csc.exe"
    $xna="$env:WINDIR/assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll"
    & $csc2 /nologo /target:exe /platform:x86 /reference:PolygonHead.dll "/reference:$xna" /out:DepthTest.exe "$root\DepthTest.cs"
    if($LASTEXITCODE){throw "compile test"}
    & ./DepthTest.exe "$build/Magicka.FPS.staged.exe" before
    if($LASTEXITCODE){throw "baseline check"}
    & ./DepthTest.exe "$work/candidate.bin"
    if($LASTEXITCODE){throw "new check"}
} finally {Pop-Location}

[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$mod/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
$baseAssembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$build/Magicka.FPS.staged.exe").Path)
$newAssembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$work/candidate.bin")
$ph=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$work/PolygonHead.dll")
try {
    $armor="Magicka.GameLogic.Entities.Character/BarrierSkinRenderData"
    $getter=$newAssembly.MainModule.GetType($armor).Methods | Where-Object Name -eq "get_DepthTechnique"
    if (!$getter.IsVirtual -or $getter.IsNewSlot -or $getter.Body.Instructions[1].Operand.Name -ne 'HideFpsShell'){throw 'Not the hidden-shell override'}
    foreach ($type in $armor,'Magicka.GameLogic.Entities.SpellMine','Magicka.GameLogic.Entities.SpellMine/RenderData','Magicka.GameLogic.Spells.SpellEffects.ShieldSpell','Magicka.GameLogic.Entities.Character'){
        $src=$baseAssembly.MainModule.GetType($type)
        $dst=$newAssembly.MainModule.GetType($type)
        if(!$src -or !$dst){throw "Missing $type"}
        if($dst.Methods.Count-$src.Methods.Count -ne [int]($type -eq $armor)){throw "Unexpected method count $type"}
        $count=0
        foreach($m in $src.Methods){
            if(!$m.HasBody){continue}
            $after=$dst.Methods | Where-Object FullName -CEQ $m.FullName
            if(($m.Body.Instructions -join ';') -cne ($after.Body.Instructions -join ';')){throw "Method changed: $m"}
            $count++
        }
        "PASS unchanged original bodies x$count  $type"
    }
    $scene=$ph.MainModule.GetType('PolygonHead.Scene')
    foreach ($pair in 'DrawDepth/get_DepthTechnique','DrawShadows/get_ShadowTechnique'){
        $name,$tech=$pair.Split('/')
        $body=($scene.Methods | Where-Object Name -eq $name).Body.Instructions
        $dispatch=@($body | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'DrawShadow'})
        $techs=@($body | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq $tech})
        if($dispatch.Count -ne 2 -or $techs.Count -lt 3){throw "unexpected $name"}
        "PASS $name, $tech x$($techs.Count), DrawShadow x$($dispatch.Count)"
    }
} finally {
    $baseAssembly.Dispose()
    $newAssembly.Dispose()
    $ph.Dispose()
}

