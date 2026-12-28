# Offline only. Never load the game or run the patcher.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$r=(Resolve-Path -LiteralPath "$root\..").ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$r\r13_run\R15r-sources"
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler4="$fw\v4.0.30319\csc.exe"
    foreach ($assembly in 'Mono.Cecil.dll','Mono.Cecil.Rocks.dll') {Copy-Item -LiteralPath "$mod\tools\cecil\lib\net40\$assembly" -Destination $work}
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    & $compiler4 /nologo /target:exe /platform:x86 "/reference:$work\Mono.Cecil.dll" "/reference:$work\Mono.Cecil.Rocks.dll" "/out:$work\Audit.exe" "$root\Audit.cs"
    if($LASTEXITCODE){throw 'Metadata test compile failed'}
    & "$work\Audit.exe" $stock
    if($LASTEXITCODE){throw 'Metadata checks failed'}
    $compiler="$fw\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    & $compiler /nologo /target:library /platform:x86 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$game\PolygonHead.dll" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/out:$work\Reader.dll" "$base\SpellSlots.cs" "$root\WeaponQueueSample.cs"
    if($LASTEXITCODE){throw 'Isolated reader compile failed'}
    Write-Output 'PASS weapon snapshot vs actual Item, Attachment, Avatar, Spell and R15r SpellSlots, CLR 2 x86'
    # Reuse the local decompilation for an offline queue-only test.
    $sp=Get-Content "$r\r15_endgame\Spell.cs" -Encoding UTF8
    $sm=Get-Content "$r\r11_controls\cast\SpellManager.cs" -Encoding UTF8
    $it=Get-Content "$r\r11_controls\cast\Item.cs" -Encoding UTF8
    $spellCode=$sp[39..62 + 138..166 + 256..260 + 1061..1153 + 1173..1218 + 1268..1284] -join [Environment]::NewLine
    $managerCode=($sm[340..356 + 495..706] | Where-Object {$_ -notmatch 'iPlayer\?\.|ChantSpells iChantSpell|ChantSpellManager\.|iChantSpell\.State'}) -join [Environment]::NewLine
    $managerCode=$managerCode.Replace("Player iPlayer","object iPlayer").Replace("Magicka.GameLogic.Entities.Character iOwner","object iOwner")
    $itemCode=($it[2100..2142] -join [Environment]::NewLine).Replace("Spell.DefaultSpell(Elements.Lightning, out var oSpell);","Spell oSpell; Spell.DefaultSpell(Elements.Lightning, out oSpell);")
    $probe=(Get-Content "$root\QueueProbe.cs" -Encoding UTF8 -Raw).Replace('// SPELL_BODY',$spellCode).Replace('// MANAGER_BODY',$managerCode).Replace('// ITEM_BODY',$itemCode)
    [IO.File]::WriteAllText("$work\Queue.cs",$probe)
    & $compiler4 /nologo /target:exe /platform:x86 "/out:$work\Queue.exe" "$work\Queue.cs" "$base\FpsButtons.cs" "$base\SpellDial.cs" "$base\SpellSlots.cs" "$root\WeaponQueueSample.cs"
    if($LASTEXITCODE){throw 'Queue test compile failed'}
    & "$work\Queue.exe"
    if($LASTEXITCODE){throw 'Queue test failed'}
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
