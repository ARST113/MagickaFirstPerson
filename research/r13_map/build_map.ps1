$ErrorActionPreference='Stop'
$r=$PSScriptRoot
$m=[IO.Path]::GetFullPath((Join-Path $r '..\..'))
$framework="$env:WINDIR\Microsoft.NET\Framework"
$compiler="$framework\v3.5\csc.exe"
 if(!(Test-Path $compiler)){ $compiler="$framework\v4.0.30319\csc.exe" }
 & "$compiler" /nologo /platform:x86 /nostdlib /noconfig "/reference:$framework\v2.0.50727\mscorlib.dll" "/reference:$framework\v2.0.50727\System.dll" "/out:$r\SceneMap.exe" "$r\SceneMap.cs" "$m\research\semantic_scene_catalog_20261125\SourceXnb.Clr2.cs"
if($LASTEXITCODE){throw 'SceneMap compile failed'}

