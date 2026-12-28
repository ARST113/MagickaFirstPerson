# Rebuild from the user's local decompilation. Never runs Magicka.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$r=(Resolve-Path -LiteralPath "$root\..").ProviderPath
$base="$r\r13_run\R15v-sources"
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler4="$fw\v4.0.30319\csc.exe"
    $target="$work\FirstPersonMod\src"
    New-Item -ItemType Directory -Path $target | Out-Null
    Copy-Item -LiteralPath "$base\SpellPreset.cs" -Destination $target
    $old=(Get-Content "$base\SpellPreset.cs" -Raw -Encoding UTF8).Replace("SpellPreset","OldSpellPreset")
    [IO.File]::WriteAllText("$work\OldSpellPreset.cs",$old)
    & git -C "$work" apply --whitespace=error-all "$root\CompleteBook.diff"
    if($LASTEXITCODE){throw 'Isolated diff failed'}
    & "$fw\v2.0.50727\csc.exe" /nologo /target:library /platform:x86 "/out:$work\New.dll" "$target\SpellPreset.cs"
    if($LASTEXITCODE){throw 'CLR2 compile failed'}
    Write-Output 'PASS patch application to R15v copy, CLR 2 x86'
    # Reuse the local decompilation for an offline queue-only test.
    $sp=Get-Content "$r\r15_endgame\Spell.cs" -Encoding UTF8
    $sm=Get-Content "$r\r11_controls\cast\SpellManager.cs" -Encoding UTF8

    $spellCode=$sp[39..62 + 138..166 + 256..260 + 1061..1153 + 1173..1218 + 1268..1284] -join [Environment]::NewLine
    $managerCode=($sm[340..356 + 495..706] | Where-Object {$_ -notmatch 'iPlayer\?\.|ChantSpells iChantSpell|ChantSpellManager\.|iChantSpell\.State'}) -join [Environment]::NewLine
    $managerCode=$managerCode.Replace("Player iPlayer","object iPlayer").Replace("Magicka.GameLogic.Entities.Character iOwner","object iOwner")

    $probe=(Get-Content "$root\QueueHarness.cs" -Encoding UTF8 -Raw).Replace('// SPELL_BODY',$spellCode).Replace('// MANAGER_BODY',$managerCode)
    [IO.File]::WriteAllText("$work\Queue.cs",$probe)
    & $compiler4 /nologo /target:exe /platform:x86 "/out:$work\Graph.exe" "$work\Queue.cs" "$base\SpellSlots.cs" "$target\SpellPreset.cs" "$work\OldSpellPreset.cs" "$root\BookTests.cs"
    if($LASTEXITCODE){throw 'Graph test compile failed'}
    & "$work\Graph.exe" "$root\recipes.tsv"
    if($LASTEXITCODE){throw 'Graph checks failed'}
    $hooks=Get-Content "$base\FavoriteRuntime.cs" -Encoding UTF8 -Raw
    $gate=[regex]::Match($hooks,'(?ms)^        private static string FavoriteBlock\(Avatar a, Elements needed\).*?^        \}')
    if(!$gate.Success){throw 'Missing R15v favorite guard'}
    if(!$hooks.Contains("FavoriteBlock(a,(Elements)sPlan.ElementsRequired)") -or !$hooks.Contains("!SpireView.Local()")){throw 'Wrong integration guard'}
    $safety=(Get-Content "$root\SafetyTests.cs" -Encoding UTF8 -Raw).Replace('// FAVORITE_BLOCK',$gate.Value)
    [IO.File]::WriteAllText("$work\Safety.cs",$safety)
    & $compiler4 /nologo /target:exe /platform:x86 /nowarn:0649 "/out:$work\Safety.exe" "$work\Safety.cs" "$target\SpellPreset.cs"
    if($LASTEXITCODE){throw 'Gate compile failed'}
    & "$work\Safety.exe" "$root\recipes.tsv"
    if($LASTEXITCODE){throw 'Gate checks failed'}
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    if(Test-Path -LiteralPath $work -PathType Container){
        $resolved=(Resolve-Path -LiteralPath $work).ProviderPath
        if($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
           [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$'){
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
