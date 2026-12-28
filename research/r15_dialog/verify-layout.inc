    $code=Get-Content "$work/src/RuntimeHooks.cs" -Raw
    $hook=[regex]::Match($code,'(?ms)^        public static void PositionLocalDialog\(.*?^        \}').Value
    if(!$hook){throw "hook source"}
    (Get-Content "$root/Layout.inc" -Raw).Replace('// HOOK',$hook) | Set-Content "$work/Layout.cs" -Encoding UTF8
    & $csc2 /nologo /target:exe /platform:x86 "/reference:$xna" /out:Layout.exe Layout.cs
    if($LASTEXITCODE){throw "layout compiler"}
    & ./Layout.exe
    if($LASTEXITCODE){throw "layout tests"}

