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
