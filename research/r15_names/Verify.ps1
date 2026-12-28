$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path "$root/../..").Path
$game=(Resolve-Path "$mod/..").Path
$build="$root/../r13_run/R15g"
$work="$root/check-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
New-Item "$work/tools","$work/src" -ItemType Directory -Force | Out-Null
$env:TMP=$env:TEMP=$env:TMPDIR=$work
Copy-Item "$build-sources/PatchMagicka.cs" "$work/tools"
Get-ChildItem "$build-sources/*.cs" | Where-Object Name -ne "PatchMagicka.cs" | Where-Object Name -ne 'PatchMagicka.cs' | ForEach-Object {Copy-Item $_.FullName "$work/src"}
Push-Location $work
try {
    git apply --no-index --check "$root/Names.diff"
    if($LASTEXITCODE){throw "diff mismatch"}
    git apply --no-index "$root/Names.diff"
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
    & ./patch.exe "$stock" "$work/MagickaFirstPerson.dll" "$work/candidate.bin" | Select-String 'Dialog|error|exception'
    if($LASTEXITCODE){throw "patcher failed"}
    "PASS R15g diff and isolated patcher on original 1.10.4.2"
} finally { Pop-Location }
& "$root/../r15_recipes/Catalogue.ps1" -OutFile "$root/catalog.tsv"
& "$root/CheckLabels.ps1" -root $root -work $work -csc2 $csc2
$old=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$build/Magicka.FPS.staged.exe").Path)
$new=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$work/candidate.bin")
try {
    $type="Magicka.GameLogic.Controls.KeyboardMouseController"
    $a=($old.MainModule.GetType($type).Methods | Where-Object Name -eq Update).Body.Instructions
    $b=($new.MainModule.GetType($type).Methods | Where-Object Name -eq Update).Body.Instructions
    if($a.Count -ne $b.Count){ throw 'controller body size' }
    $changed=0
    for($i=0;$i -lt $a.Count; $i++){
        if($a[$i].ToString() -ceq $b[$i].ToString()){continue}
        if($a[$i].Operand.Name -ne 'GetString' -or $b[$i].Operand.Name -ne 'ReadyMagickName' -or
           $a[$i-5].Operand.Name -ne 'NAME_LOCALIZATION' -or $a[$i-2].Operand.Name -ne 'get_MagickType' -or
           $b[$i].Operand.Parameters.Count -ne 2 -or $b[$i].OpCode.Name -ne 'call'){throw "other change at $i"}
        $changed++
    }
    if ($changed -ne 1){throw "change count $changed"}
    "PASS staged R15g comparison, 1 label lookup changed in $($a.Count) KeyboardMouseController.Update instructions"
}finally{ $old.Dispose(); $new.Dispose() }

