$ErrorActionPreference='Stop'
$text=[IO.File]::ReadAllText("$PSScriptRoot\a\src\RuntimeHooks.cs")
$nl=if($text.Contains("`r`n")){"`r`n"}else{"`n"}
$helpers=([IO.File]::ReadAllText("$PSScriptRoot\helpers.txt")).Replace("`r`n","`n").Replace("`n",$nl)
$focus=([IO.File]::ReadAllText("$PSScriptRoot\focus.txt")).Replace("`r`n","`n").Replace("`n",$nl)
$a=$text.IndexOf('        private static void FrameCutscene(')
$b=$text.IndexOf('            if (behaviour != "MoveToTarget"', $a)
$c=$text.IndexOf('            Vector3 offset = focus - eye;', $b)
$text=$text.Substring(0,$a)+$helpers+$text.Substring($a,$b-$a)+$focus+$text.Substring($c)
[IO.File]::WriteAllText("$PSScriptRoot\b\src\RuntimeHooks.cs",$text,[Text.UTF8Encoding]::new($true))
Push-Location $PSScriptRoot
try {
    $patch=git -c core.autocrlf=false diff --no-index --no-prefix -- a b
    if ($LASTEXITCODE -ne 1) {throw 'diff failed'}
    [IO.File]::WriteAllText("$PSScriptRoot\dialog.diff",(($patch -join "`n")+"`n"),[Text.UTF8Encoding]::new($false))
} finally {Pop-Location}

