$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$env:TMP=$env:TEMP=$root
$csc="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
$src=(Resolve-Path "$root/../r13_run/R15a-sources").Path
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$root/../../tools/cecil/lib/netstandard2.0/Mono.Cecil.dll").Path)
$archive=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path "$root/../r13_run/R15a/Magicka.FPS.staged.exe").Path)
try {
    $method=$archive.MainModule.GetType('Magicka.GameLogic.Controls.KeyboardMouseController').Methods | Where-Object Name -eq Update
    $queries=$method.Body.Instructions | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'RouteShortcut'}
    $actions=$queries | ForEach-Object {
        if ($_.Previous.Operand.Name -ne 'IsPressed') {throw 'Expected native edge'}
        $_.Previous.Previous.Previous.Operand
    }
    if (($actions -join ',') -ne '15,16,10') {throw 'Unexpected R15a shortcut calls'}
    $entangled=$archive.MainModule.GetType('Magicka.GameLogic.Entities.Character').Methods | Where-Object Name -eq get_IsEntangled
    if (!$entangled.IsPublic) {throw 'Inaccessible IsEntangled'}
    'PASS R15a IL, Prev/Next/Boost=15,16,10 and public IsEntangled'
} finally {$archive.Dispose()}
$work="$root/local"
New-Item -ItemType Directory -Force "$work/src","$work/tools" | Out-Null
Copy-Item "$src/RuntimeHooks.cs" "$work/src"
Copy-Item "$src/PatchMagicka.cs" "$work/tools"
Push-Location $work
try {
    foreach ($stage in "before","after"){
        if($stage -eq "after"){
            git apply --no-index --check "$root/Shortcut.diff"
            if($LASTEXITCODE){throw "diff mismatch"}
            git apply --no-index "$root/Shortcut.diff"
            if($LASTEXITCODE){throw "diff error"}
        }
        $r=Get-Content "$work/src/RuntimeHooks.cs" -Raw
        $p=Get-Content "$work/tools/PatchMagicka.cs" -Raw
        $f=''
        foreach($n in 'RouteElement','RouteButton','RouteShortcut','ResetButtons','PollActions'){
            $method=[regex]::Match($r,'(?ms)^        (private|public) static (void|bool) '+$n+'\(.*?^        \}').Value
            if(!$method){throw "missing $n"}
            $f+=$method+"`n"
        }
        $snap=[regex]::Match($r,'(?ms)sGripped = avatar.IsGripped.*?sChantingMagick = avatar.ChantingMagick;').Value
        if(!$snap){throw "before input snapshot missing"}
        $test=(Get-Content "$root/Test.inc" -Raw).Replace('// EXTRACT',$f).Replace('// SNAPSHOT',$snap)
        if($stage -eq 'after'){
            $test=$test.Replace('/*ACTION*/',', action')
            if(!$p.Contains('GetHook(mod, "RouteShortcut", 2)') -or !$p.Contains('var shortcut = il.Create(OpCodes.Ldc_I4, action);') -or !$p.Contains('il.InsertAfter(shortcut, il.Create(OpCodes.Call, shortcutQuery));')){throw "wrong shortcut IL"}
        }
        $test | Set-Content "$stage.cs" -Encoding UTF8
        & $csc /nologo /platform:x86 /nowarn:0649,0414 "/out:$stage.exe" "$stage.cs" "$src\SpellDial.cs" "$src\FpsButtons.cs" "$src\RelativeMouseInput.cs"
        if($LASTEXITCODE){throw "test compile"}
        Write-Output $stage
        & ".\$stage.exe"
        if(($stage -eq "after" -and $LASTEXITCODE) -or ($stage -eq "before" -and !$LASTEXITCODE)){throw "unexpected test result"}
    }
} finally { Pop-Location }
