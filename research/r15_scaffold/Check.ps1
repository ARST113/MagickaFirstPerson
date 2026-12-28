$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$TMP0=$env:TMP
$TEMP0=$env:TEMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $compiler="$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $read=Get-Content -Raw -Encoding UTF8 "$mod\research\r13_chill\BladeData.cs"
    $start=$read.IndexOf('static byte[] Payload(')
    $stop=$read.IndexOf('static void Check(')
    if($start -lt 0 -or $stop -le $start){throw 'Decoder extraction failed'}
    $decoder=$read.Substring($start,$stop-$start).Replace('s.CopyTo(output);','byte[] block = new byte[16384]; int n; while ((n=s.Read(block,0,block.Length))>0) output.Write(block,0,n);')
    $clipcheck=(Get-Content -Raw -Encoding UTF8 "$root\Scaffold.cs").Replace('// INSERT_XNB',$decoder)
    Set-Content -LiteralPath "$work\Scaffold.cs" -Encoding UTF8 -Value $clipcheck
    & $compiler /nologo /target:exe /platform:x86 "/reference:$xna" "/out:$work\Scaffold.exe" "$work\Scaffold.cs"
    if($LASTEXITCODE){throw 'Scaffold compile failed'}
    & "$work\Scaffold.exe" "$game\Content"
    if($LASTEXITCODE){throw 'Scaffold failed'}
    
} finally {
    $env:TEMP=$TEMP0
    $env:TMP=$TMP0
    if(Test-Path -LiteralPath $work -PathType Container){
        $resolved=(Resolve-Path -LiteralPath $work).ProviderPath
        if($resolved -eq $work -and [IO.Path]::GetDirectoryName($resolved) -eq $root -and
           [IO.Path]::GetFileName($resolved) -match '^check-[0-9a-f]{32}$'){
            Remove-Item -LiteralPath $resolved -Force -Recurse
        }
    }
}
