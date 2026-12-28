# Read-only PE and IL fingerprint of the specific R13a artefacts.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
. "$root/research/r7_memory/PeLaa.Core.ps1"
Add-Type -Path "$root/tools/Mono.Cecil.dll"
function Get-MethodFingerprint([string]$path,[string]$type,[string]$method) {
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
    try {
        $methods=@($assembly.MainModule.GetType($type).Methods | Where-Object Name -eq $method)
        if ($methods.Count -ne 1) {throw "Multiple or zero $method"}
        $ins=$methods[0].Body.Instructions
        $text=($ins | ForEach-Object {$_.ToString()}) -join [Environment]::NewLine
        $sha=[Security.Cryptography.SHA256]::Create()
        try {
            $hash=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))).Replace('-','')
        } finally { $sha.Dispose() }
        $count=@($ins | Where-Object { $_.ToString().Contains('::Dispose(') }).Count
        "$($type)::$method instructions=$($ins.Count) DisposeCalls=$count normalizedIL=$hash"
    } finally { $assembly.Dispose() }
}
foreach($name in @('../Magicka.exe','research/r13_run/R13a/Magicka.FPS.staged.exe','dist/manual_test_20261128_01/game_test/Magicka.exe','dist/fps_r13a/Magicka.FPS.staged.exe')){
    $file=(Resolve-Path "$root/$name").Path
    $pe=Read-Pe32Clr $file
    "{0} COFF=0x{1:X4} CLR=0x{2:X8} checksum={3:X8} SHA256={4}" -f $name,$pe.Characteristics,$pe.ClrFlags,$pe.Checksum,(Get-FileHash $file).Hash
    Get-MethodFingerprint $file 'Magicka.SharedContentManager/CommonContentManager' 'Load'
}
foreach($name in @('../PolygonHead.dll','research/r13_run/R13a/PolygonHead.FPS.staged.dll','dist/manual_test_20261128_01/game_test/PolygonHead.dll','research/r7_effect_oom/PolygonHead.FPS.earlydispose.finally.candidate.dll')){
    $file=(Resolve-Path "$root/$name").Path
    "$name"
    Get-MethodFingerprint $file 'PolygonHead.Models.BiTreeModel' 'Read'
}

