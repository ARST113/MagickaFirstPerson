$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$mod=(Resolve-Path "$root/../..").Path
$game=(Resolve-Path "$mod/..").Path
$build="$root/../r13_run/R15b"
$work="$root/check-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
New-Item "$work/tools","$work/src" -ItemType Directory -Force | Out-Null
$env:TMP=$env:TEMP=$env:TMPDIR=$work
Copy-Item "$root/base/tools/PatchMagicka.cs" "$work/tools"
Get-ChildItem "$root/base/src/*.cs" | Where-Object Name -ne 'PatchMagicka.cs' | ForEach-Object {Copy-Item $_.FullName "$work/src"}
Push-Location $work
try {
    git apply --no-index --check "$root/Dialog.diff"
    if($LASTEXITCODE){throw "diff mismatch"}
    git apply --no-index "$root/Dialog.diff"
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
    "PASS R15b diff and isolated patcher on original 1.10.4.2"
    $code=Get-Content "$work/src/RuntimeHooks.cs" -Raw
    $hook=[regex]::Match($code,'(?ms)^        public static void PositionLocalDialog\(.*?^        \}').Value
    if(!$hook){throw "hook source"}
    (Get-Content "$root/Layout.inc" -Raw).Replace('// HOOK',$hook) | Set-Content "$work/Layout.cs" -Encoding UTF8
    & $csc2 /nologo /target:exe /platform:x86 "/reference:$xna" /out:Layout.exe Layout.cs
    if($LASTEXITCODE){throw "layout compiler"}
    & ./Layout.exe
    if($LASTEXITCODE){throw "layout tests"}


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
    $old=Get-CueMethod $baseAssembly Magicka.Graphics.TextBox Update
    $new=Get-CueMethod $newAssembly Magicka.Graphics.TextBox Update
    $il=$new.Body.Instructions
    $hook=@($il | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'PositionLocalDialog'})
    if($hook.Count -ne 1){throw "unexpected call count"}
    $n=$il.IndexOf($hook[0])
    if($il[$n-7].Operand.Name -ne 'mSize' -or $il[$n-5].Operand.Name -ne 'mWorldPosition' -or
       $il[$n-3].Operand.Name -ne 'mIsScreenPos' -or $il[$n-1].Operand.Name -ne 'mForceOnScreen' -or
       $il[$n+5].Operand.Name -ne 'AddRenderableGUIObject'){throw "wrong render data or location"}
    $omit=@($il[($n-9)..$n].Offset)
    if(((Get-CueIL $old @()) -join '|') -cne ((Get-CueIL $new $omit) -join '|')){throw "other change to TextBox.Update"}
    $count=0
    foreach($type in 'Magicka.Graphics.TextBox/RenderData','Magicka.Graphics.CutsceneText','Magicka.Graphics.CutsceneText/CutSceneRenderData','Magicka.GameLogic.UI.DialogManager','Magicka.GameLogic.UI.KeyboardHUD/RenderData','Magicka.Graphics.TutorialManager/HintRenderData'){
        $src=$baseAssembly.MainModule.GetType($type);$dst=$newAssembly.MainModule.GetType($type)
        if(!$src -or !$dst){throw "missing $type"}
        foreach($m in $src.Methods){
            if(!$m.HasBody){continue}
            $other=$dst.Methods | Where-Object FullName -eq $m.FullName
            if(!$other -or ((Get-CueIL $m @()) -join '|') -cne ((Get-CueIL $other @()) -join '|')){throw "other change $($m.FullName)"}
            $count++
        }
    }
    "PASS TextBox.Update unchanged except 10 injected instructions; $count other R15b methods identical"
} finally {$baseAssembly.Dispose();$newAssembly.Dispose()}
