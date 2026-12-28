param(
    [string]$GameRoot = 'D:\SteamLibrary\steamapps\common\Magicka',
    [string]$AssemblyFile = 'Magicka.exe',
    [string]$OutputDir = $PSScriptRoot
)

$ErrorActionPreference = 'Stop'
$gameFile = Join-Path $GameRoot $AssemblyFile
$gac31 = Join-Path $env:WINDIR 'assembly\GAC_32'
$gacMsil = Join-Path $env:WINDIR 'assembly\GAC_MSIL'
$loaded = @{}

$resolver = [ResolveEventHandler] {
    param($sender, $evt)
    $name = New-Object Reflection.AssemblyName($evt.Name)
    if ($loaded.ContainsKey($name.FullName)) { return $loaded[$name.FullName] }
    $candidates = @(
        (Join-Path $GameRoot ($name.Name + '.dll')),
        (Join-Path $gac31 ($name.Name + '\' + $name.Version + '__' + (([BitConverter]::ToString($name.GetPublicKeyToken())).Replace('-', '').ToLowerInvariant()) + '\' + $name.Name + '.dll')),
        (Join-Path $gacMsil ($name.Name + '\' + $name.Version + '__' + (([BitConverter]::ToString($name.GetPublicKeyToken())).Replace('-', '').ToLowerInvariant()) + '\' + $name.Name + '.dll'))
    )
    foreach ($p in $candidates) {
        if (Test-Path -LiteralPath $p) {
            $a = [Reflection.Assembly]::ReflectionOnlyLoadFrom($p)
            $loaded[$name.FullName] = $a
            return $a
        }
    }
    try {
        $a = [Reflection.Assembly]::ReflectionOnlyLoad($evt.Name)
        $loaded[$name.FullName] = $a
        return $a
    } catch {
        Write-Warning ("Unresolved reference: " + $evt.Name)
        return $null
    }
}.GetNewClosure()

[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve($resolver)
try {
    $a = [Reflection.Assembly]::ReflectionOnlyLoadFrom($gameFile)
    $loaderErrors = @()
    try { $types = @($a.GetTypes()) }
    catch [Reflection.ReflectionTypeLoadException] {
        $types = @($_.Exception.Types | Where-Object { $_ -ne $null })
        $loaderErrors = @($_.Exception.LoaderExceptions | ForEach-Object { $_.Message } | Select-Object -Unique)
    }
    $flags = [Reflection.BindingFlags]'Public,NonPublic,Instance,Static,DeclaredOnly'
    $pattern = 'Camera|Render|Graphics|View|Player|Input|Character|Avatar|Scene|Spell|Controller|PlayState|Light|Skinn|Model'
    $out = New-Object Collections.Generic.List[string]
    $out.Add("ASSEMBLY: " + $a.FullName)
    $out.Add("FILE: " + $gameFile)
    $out.Add("TYPES LOADED: " + $types.Count)
    foreach ($err in $loaderErrors) { $out.Add("LOADER ERROR: " + $err) }
    foreach ($t in $types | Where-Object { $_.FullName -match $pattern } | Sort-Object FullName) {
        $out.Add("")
        $out.Add("TYPE: " + $t.FullName)
        try {
            foreach ($f in $t.GetFields($flags) | Sort-Object Name) {
                $out.Add(("  FIELD 0x{0:X8} {1} {2}" -f $f.MetadataToken, $f.FieldType.FullName, $f.Name))
            }
            foreach ($p in $t.GetProperties($flags) | Sort-Object Name) {
                $out.Add(("  PROP {0} {1}" -f $p.PropertyType.FullName, $p.Name))
            }
            foreach ($m in $t.GetMethods($flags) | Sort-Object Name) {
                $out.Add(("  METHOD 0x{0:X8} {1}" -f $m.MetadataToken, $m.ToString()))
            }
        } catch { $out.Add("  ENUMERATION ERROR: " + $_.Exception.Message) }
    }
    $outFile = Join-Path $OutputDir ('graphics-signatures-' + [IO.Path]::GetFileNameWithoutExtension($AssemblyFile) + '.txt')
    [IO.File]::WriteAllLines($outFile, [string[]]$out, [Text.Encoding]::UTF8)
    Write-Output "Types found: $($types.Count); relevant types: $(($types | Where-Object FullName -Match $pattern).Count); signature file: $outFile; lines: $($out.Count)"
} finally {
    [AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolver)
}
