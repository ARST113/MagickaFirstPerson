$ErrorActionPreference='Stop'
function Insert-TransitionHook([string]$file,[string]$source,[string]$marker) {
    $inFile=(Resolve-Path "a/$file").Path
    $bom=[IO.File]::ReadAllBytes($inFile)[0] -eq 239
    $text=[IO.File]::ReadAllText($inFile)
    if (!$text.Contains($marker)) { throw "missing marker $marker" }
    $nl=if($text.Contains("`r`n")){"`r`n"}else{"`n"}
    $code=([IO.File]::ReadAllText((Resolve-Path $source).Path)).Replace("`r`n","`n").Replace("`n",$nl)
    [IO.File]::WriteAllText((Resolve-Path "b/$file").Path,$text.Replace($marker,$code+$marker),[Text.UTF8Encoding]::new($bom))
}
Push-Location $PSScriptRoot
try {
    Insert-TransitionHook 'src/RuntimeHooks.cs' 'hook.txt' '        // The tutorial atlas has fixed shift+click, space and primary mouse'
    Insert-TransitionHook 'tools/PatchMagicka.cs' 'il.txt' '                // Only BottomRight uses a 5% vertical margin. Change its shared'
    $diff=git -c core.autocrlf=false diff --no-index --no-prefix -- a b
    if($LASTEXITCODE -ne 1) {throw 'diff failed'}
    [IO.File]::WriteAllText("$PSScriptRoot\village.diff",(($diff -join "`n")+"`n"),[Text.UTF8Encoding]::new($false))
} finally { Pop-Location }
