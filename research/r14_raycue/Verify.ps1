$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path "$root/../..").Path
$game=(Resolve-Path "$mod/..").Path
$build="$root/../r13_run/R14g"
$work="$root/check-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
New-Item "$work/tools","$work/src" -ItemType Directory -Force | Out-Null
$env:TMP=$env:TEMP=$env:TMPDIR=$work
Copy-Item "$build-sources/PatchMagicka.cs" "$work/tools"
Get-ChildItem "$build-sources/*.cs" | Where-Object Name -ne 'PatchMagicka.cs' | ForEach-Object {Copy-Item $_.FullName "$work/src"}
Push-Location $work
try {
    git apply --no-index --check "$root/RayCue.diff"
    if($LASTEXITCODE){throw "diff mismatch"}
    git apply --no-index "$root/RayCue.diff"
    if($LASTEXITCODE){throw "diff apply"}
    Copy-Item "$build/Mono.Cecil.dll","$build/Mono.Cecil.Rocks.dll","$game/JigLibX.dll","$game/XNAnimation.dll" $work
    Copy-Item "$build/PolygonHead.FPS.staged.dll" "$work/PolygonHead.dll"
    $csc4="$env:WINDIR/Microsoft.NET/Framework/v4.0.30319/csc.exe"
    $csc2="$env:WINDIR/Microsoft.NET/Framework/v2.0.50727/csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $core=Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    $polygon="$game\PolygonHead.dll.before_firstperson_v11042"
    $files=@(Get-ChildItem "$work/src/*.cs" | Select-Object -ExpandProperty FullName)
    & $csc2 /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE /reference:System.Drawing.dll /nowarn:0649 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$polygon" "/reference:$core" /reference:JigLibX.dll /reference:XNAnimation.dll /out:MagickaFirstPerson.dll @files
    if($LASTEXITCODE){throw 'runtime compile'}
    & $csc4 /nologo /target:exe /platform:x86 /reference:Mono.Cecil.dll /reference:Mono.Cecil.Rocks.dll /out:patch.exe "$work\tools\PatchMagicka.cs"
    if($LASTEXITCODE){throw "compile patcher"}
    & ./patch.exe "$stock" "$work/MagickaFirstPerson.dll" "$work/candidate.bin" | Select-String 'Railgun.Update|error|exception'
    if($LASTEXITCODE){throw "patcher failed"}
    "PASS R14g diff and isolated patcher on original 1.10.4.2"
    $runtime=Get-Content "$work/src/RuntimeHooks.cs" -Raw
    $hud=Get-Content "$work/src/CombatHud.cs" -Raw
    $gate=[regex]::Match($runtime,'(?ms)^        private static bool sDamageDirection = true;.*?^        internal static bool DamageArrow\(.*?^        \}')
    $badge=[regex]::Match($hud,'(?ms)^        private static void DamageGlyph\(.*?^        \}')
    $previous=Get-Content "$root/../r14_contact/DamageProbe.cs" -Raw
    $tests=Get-Content "$root/BeamTests.inc" -Raw
    $probe=$previous.Replace('// INSERT_RUNTIME',$gate.Value).Replace('// INSERT_GLYPH',$badge.Value).Replace('        static void Rejects()', $tests+[Environment]::NewLine+'        static void Rejects()').Replace('Rejects();Directions();Lifetime();','Rejects();Directions();Lifetime();BeamTests();')
    Set-Content "$work/RuntimeProbe.cs" $probe -Encoding UTF8
    Set-Content "$work/Gate.exe.config" '<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>' -Encoding ASCII
    & $csc4 /nologo /target:exe /platform:x86 /reference:System.Drawing.dll "/reference:$xna" /out:Gate.exe RuntimeProbe.cs
    if($LASTEXITCODE){throw 'simulation compile'}
    & ./Gate.exe "$work/glyph.png"
    if($LASTEXITCODE){throw 'runtime simulation'}
    & $csc2 /nologo /target:exe /platform:x86 /out:prepare.exe "$root\RailPrepare.cs"
    if($LASTEXITCODE){throw 'compile JIT probe'}
    & ./prepare.exe "$work/candidate.bin"
    if($LASTEXITCODE){throw 'JIT probe'}
} finally {Pop-Location}
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$mod/tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
$baseAssembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$build/Magicka.FPS.staged.exe").Path)
$newAssembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$work/candidate.bin")
function Get-CueMethod($asm,$type,$name){
    return $asm.MainModule.GetType($type).Methods | Where-Object Name -eq $name
}
function Get-CueIL($m,$extras) {
    $ins=$m.Body.Instructions
    $map=@{}
    $n=0
    foreach($i in $ins){
        if($i.Offset -notin $extras){$map[$i.Offset]=$n++}
    }
    foreach($i in $ins){
        if($i.Offset -in $extras){continue}
        $operand=$i.Operand
        if($operand -is [Mono.Cecil.Cil.Instruction]){
            if(!$map.ContainsKey($operand.Offset)){throw 'Unexpected branch into hook'}
            $operand='to'+$map[$operand.Offset]
        }
        if($operand -is [Mono.Cecil.Cil.Instruction[]]){
            $operand=($operand | ForEach-Object {$map[$_.Offset]}) -join ','
        }
        "$($i.OpCode.Name -replace '\.s$','') $operand"
    }
}
try {
    $rail='Magicka.GameLogic.Spells.Railgun'
    $old=Get-CueMethod $baseAssembly $rail Update
    $new=Get-CueMethod $newAssembly $rail Update
    $code=$new.Body.Instructions
    $contact=@($code | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -like '*Magicka.Helper::Damage(*'})
    if($contact.Count -ne 1 -or $new.Body.ExceptionHandlers.Count -ne 1){throw 'bad site'}
    $k=$code.IndexOf($contact[0])
    $eh=$new.Body.ExceptionHandlers[0]
    if($eh.HandlerType.ToString() -ne 'Finally' -or $eh.TryStart -ne $code[$k-7] -or $eh.HandlerStart -ne $code[$k+3] -or $eh.HandlerEnd -ne $code[$k+6]){throw 'cleanup bounds'}
    if($code[$k-9].Operand.Name -ne 'BeginRailContact' -or $code[$k+4].Operand.Name -ne 'EndRailContact' -or $code[$k-8].Operand -ne $code[$k+3].Operand){throw 'cleanup pair'}
    if($code[$k-16].Operand.Index -ne 13 -or $code[$k-15].Operand.Index -ne 65 -or $code[$k-14].Operand.Index -ne 14 -or $code[$k-12].Operand.Name -ne 'mPosition' -or $code[$k-10].Operand.Name -ne 'mDirection'){throw 'wrong segment or owner'}
    $omit=@($code[($k-16)..($k-8)].Offset)+@($code[($k+2)..($k+5)].Offset)
    $a=Get-CueIL $old @()
    $b=Get-CueIL $new $omit
    if(($a -join '|') -cne ($b -join '|')){throw 'Railgun.Update changed beyond the two hook blocks'}
    "PASS all $($a.Count) original Railgun.Update instructions and branch targets including V_13 V_64 V_65 timestamp V_14, Helper.Damage and pop"
    foreach ($case in 'Magicka.GameLogic.Entities.Avatar/InternalDamage','Magicka.Helper/Damage','Magicka.GameLogic.Entities.Character/InternalDamage'){
        $type,$name=$case.Split('/')
        $a=@(Get-CueMethod $baseAssembly $type $name)
        $b=@(Get-CueMethod $newAssembly $type $name)
        if(!$a.Count -or $a.Count -ne $b.Count){throw 'method missing'}
        for($i=0;$i -lt $a.Count;$i++){
            if(($a[$i].Body.Instructions -join ';') -cne ($b[$i].Body.Instructions -join ';')){throw "$case changed"}
        }
        "PASS unchanged $case x$($a.Count)"
    }
} finally {$baseAssembly.Dispose();$newAssembly.Dispose()}


