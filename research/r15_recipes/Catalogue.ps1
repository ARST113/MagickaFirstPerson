# Obtain IDs and ordered element slots from the installed game without executing its code.
param([string]$OutFile)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
[void][System.Reflection.Assembly]::LoadFrom("$mod\tools\cecil\lib\net40\Mono.Cecil.dll")
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$game\Magicka.exe.before_firstperson_v11042")
function Read-RecipeInt($instruction){
    $op=$instruction.OpCode.Name
    if($op -match '^ldc\.i4\.([0-8])$'){return [int]$Matches[1]}
    if($op -eq 'ldc.i4' -or $op -eq 'ldc.i4.s'){return [int]$instruction.Operand}
    throw "Expected integer at $instruction"
}
function Get-RecipeMethod($class,$method){
    ($assembly.MainModule.GetType($class).Methods|Where-Object {$_.Name -eq $method}).Body.Instructions
}
try{
    $manager='Magicka.GameLogic.Spells.SpellManager'
    $magic='Magicka.GameLogic.Spells.Magick'
    $controller='Magicka.GameLogic.Controls.KeyboardMouseController'
    $ctor=Get-RecipeMethod $manager '.ctor'
    $native=@{}
    foreach($ins in $ctor){
        if($ins.OpCode.Name -ne 'newarr' -or $ins.Operand.FullName -ne 'Magicka.Elements'){continue}
        $len=Read-RecipeInt $ins.Previous
        $id=Read-RecipeInt $ins.Previous.Previous
        $values=@()
        $next=$ins.Next
        while($next -and $next.Operand.Name -ne 'AddMagick'){
            if($next.OpCode.Name -eq 'stelem.i4'){
                if((Read-RecipeInt $next.Previous.Previous) -ne $values.Count){throw 'Slot order'}
                $values+=Read-RecipeInt $next.Previous
            }
            $next=$next.Next
        }
        if(!$next -or $values.Count -ne $len -or $native.ContainsKey($id)){throw "Recipe ID $id"}
        $native[$id]=$values -join ','
    }
    if($native.Count -ne 34){throw 'Unexpected recipe count'}
    $keys=@(Get-RecipeMethod $magic '.cctor' |Where-Object {$_.OpCode.Name -eq 'ldstr'}|ForEach-Object {$_.Operand}|Select-Object -First 34)
    if($keys.Count -ne 34 -or $keys[0] -ne '#magick_revive' -or $keys[33] -ne '#magick_amalgameddon'){throw 'Changed localization table'}
    $fields=$assembly.MainModule.GetType('Magicka.KeyboardBindings').Fields
    $expected='Water','Life','Shield','Cold','Lightning','Arcane','Earth','Fire','Cast','CastSelf','Boost','Move','Block','Shift','Inventory','PrevMagick','NextMagick'
    for($i=0;$i -lt $expected.Count;$i++){
        if(($fields|Where-Object {$_.Name -eq $expected[$i]}).Constant -ne $i){throw "Changed keyboard binding $i"}
    }
    $update=(Get-RecipeMethod $controller 'Update'|ForEach-Object {$_.ToString()}) -join ' '
    if($update -notmatch 'IsPressed.*get_TomeMagick.*IsMagickAllowed.*set_TomeMagick.*IsPressed.*get_TomeMagick.*IsMagickAllowed.*set_TomeMagick'){throw 'Native wheel changed'}
    $avatar=(Get-RecipeMethod 'Magicka.GameLogic.Entities.Avatar' 'Boost'|ForEach-Object {$_.ToString()}) -join ' '
    if($avatar -notmatch 'IsCastTypeEnabled.*CombineMagick'){throw 'Native cast gate'}
    $tutor=$assembly.MainModule.GetType('Magicka.Graphics.TutorialManager')
    foreach($field in 'mSingelton','mEnabledElements','mEnabledCastTypes'){
        if(!($tutor.Fields|Where-Object {$_.Name -eq $field -and $_.IsPrivate})){throw "Tutorial $field"}
    }
    $source=Get-Content "$mod\research\r13_run\R15e-sources\PatchMagicka.cs" -Encoding UTF8 -Raw
    if(!$source.Contains('(action == 10 || action == 15 || action == 16)') -or !$source.Contains('GetHook(mod, "RouteShortcut", 2)')){throw 'Controller route'}
    $rows=@()
    $missing=0
    $languageCount=0
    foreach($lang in Get-ChildItem "$game\Content\Languages" -Directory){
        $languageCount++
        $names=@{}
        foreach($table in Get-ChildItem $lang.FullName -Filter "*.loctable.xml"){
            $data=Get-Content $table.FullName -Encoding UTF8 -Raw
            foreach($match in [regex]::Matches($data,'(?is)>(#magick_\w+)</Data>\s*</Cell>\s*<Cell[^>]*>\s*<Data[^>]*>([^<>]+)</Data>')){
                $names[$match.Groups[1].Value]=[System.Net.WebUtility]::HtmlDecode($match.Groups[2].Value)
            }
        }
        for($id=1;$id -le 34;$id++){
            $name=$names[$keys[$id-1]]
            if(!$name){$missing++;continue}
            $rows+=($id,$native[$id],$lang.Name,$name -join ([char]9))
        }
    }
    if($languageCount -ne 8 -or $rows.Count -lt 240){throw "Locales $languageCount, name count $($rows.Count)"}
    Set-Content -LiteralPath $OutFile -Value $rows -Encoding UTF8
    Write-Output ("PASS metadata: 34 recipes, 17 bindings, wheel / learning / tutorial gates, {0} localized names in 8 languages, {1} missing" -f $rows.Count,$missing)
} finally {
    $assembly.Dispose()
}
