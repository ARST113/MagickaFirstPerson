# R15q source copy only. Never executes Magicka, its patcher or the compiled library.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$mod=(Resolve-Path -LiteralPath "$root\..\..").ProviderPath
$game=(Resolve-Path -LiteralPath "$mod\..").ProviderPath
$base="$mod\research\r13_run\R15q-sources"
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$work=Join-Path $root ('check-'+[Guid]::NewGuid().ToString('N'))
try{
    New-Item -ItemType Directory -Path $work | Out-Null
    $env:TEMP=$env:TMP=$work
    $src=Join-Path $work 'FirstPersonMod\src'
    New-Item -ItemType Directory -Path $src | Out-Null
    foreach($file in Get-ChildItem "$base" -Filter '*.cs' | Where-Object {$_.Name -ne 'PatchMagicka.cs'}){
        Copy-Item -LiteralPath $file.FullName -Destination $src
    }
    $tools=Join-Path $work 'FirstPersonMod\tools'
    New-Item -ItemType Directory -Path $tools | Out-Null
    Copy-Item -LiteralPath "$base\PatchMagicka.cs" -Destination $tools
    & git -C "$work" apply --whitespace=error-all "$root\Lantern.diff"
    if($LASTEXITCODE){throw 'Isolated diff failed'}
    $fw="$env:WINDIR\Microsoft.NET\Framework"
    $compiler="$fw\v2.0.50727\csc.exe"
    $xna="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.dll"
    $xnagame="$env:WINDIR\assembly\GAC_32\Microsoft.Xna.Framework.Game\3.1.0.0__6d5c3888ef60e27d\Microsoft.Xna.Framework.Game.dll"
    $core=Join-Path (Get-Item 'Env:ProgramFiles(x86)').Value 'Reference Assemblies\Microsoft\Framework\v3.5\System.Core.dll'
    $stock="$game\Magicka.exe.before_firstperson_v11042"
    [void][System.Reflection.Assembly]::LoadFrom("$mod\tools\cecil\lib\net40\Mono.Cecil.dll")
    $framework=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($xna)
    $engine=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$game\PolygonHead.dll")
    try {
        $readerType=$framework.MainModule.GetType('Microsoft.Xna.Framework.Content.VertexBufferReader')
        $ctor=($readerType.Methods | Where-Object Name -eq Read).Body.Instructions |
            Where-Object {$_.OpCode.Name -eq 'newobj' -and $_.Operand.DeclaringType.Name -eq 'VertexBuffer'}
        $none=$framework.MainModule.GetType('Microsoft.Xna.Framework.Graphics.BufferUsage').Fields | Where-Object Name -eq None
        if ($none.Constant -ne 0 -or $ctor.Previous.OpCode.Name -ne 'ldc.i4.0') {throw 'Readback disabled'}
        $scene=$engine.MainModule.GetType('PolygonHead.Scene')
        foreach ($method in 'Draw','DrawDepth','DrawShadows') {
            $calls=@(($scene.Methods | Where-Object Name -eq $method).Body.Instructions |
                Where-Object {$_.Operand -is [Mono.Cecil.MethodReference]} | ForEach-Object {$_.Operand.FullName})
            if(!($calls -match 'IRenderableObject::get_Vertices') -or !($calls -match 'VertexStream::SetSource') -or
                !($calls -match 'IRenderableObject::get_Indices')) {throw "Unexpected binding $method"}
        }
        Write-Output 'PASS XNA 3.1 VertexBufferReader uses BufferUsage.None. Native Draw/DrawDepth/DrawShadows bind IRenderableObject buffers'
    } finally { $framework.Dispose();$engine.Dispose() }
    $files=@(Get-ChildItem "$src\*.cs"|ForEach-Object {$_.FullName})
    & $compiler /nologo /target:library /platform:x86 /define:R7_NATIVE_RENDER_PROBE /reference:System.Drawing.dll /nowarn:0649 "/reference:$xna" "/reference:$xnagame" "/reference:$stock" "/reference:$game\PolygonHead.dll" "/reference:$game\JigLibX.dll" "/reference:$game\XNAnimation.dll" "/reference:$core" "/out:$work\Isolated.dll" @files
    if($LASTEXITCODE){throw 'Isolated compile failed'}
    Write-Output 'PASS R15q copy, patch application, CLR 2 x86, stock game/XNA 3.1 references'
    $hooks=Get-Content -LiteralPath "$src\CastleDungeon.cs" -Encoding UTF8 -Raw
    $gate=[regex]::Match($hooks,'(?ms)^            internal static int TintNiches\(float\[\] data\).*?^            \}')
    if(!$gate.Success){throw 'Missing TintNiches'}
    $digest=[regex]::Match($hooks,'NiflheimMarketDigest = "([0-9A-F]{64})"').Groups[1].Value
    $native="$game\Content\Levels\Niflheim\nh_s2.xnb"
    if(!$digest -or $digest -ne (Get-FileHash -LiteralPath $native).Hash){throw 'Unexpected stock file'}
    foreach($line in 'new SceneLayout("nh_s2",false,NiflheimMarket,NiflheimMarketDigest)',
        'scene.PlayState.GameType != Magicka.GameLogic.GameStates.GameType.Campaign',
        'if (TintNiches(data) != 362) return false;',
        'mineTint = new TunnelPart[] { niches };','if (mineTint == null) niches.Release();',
        'LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? copy : native.Vertices',
        'foreach (TunnelPart part in mineTint) AlcoveDraw.Attach(this,scene,channel,part)',
        'foreach (TunnelPart part in mineTint) part.Release()'){
        if(!$hooks.Contains($line)){throw "Missing render guard $line"}
    }
    $part=(Get-Content "$root\Probe.cs" -Raw -Encoding UTF8).Replace('// INSERT_HOOK',$gate.Value)
    [IO.File]::WriteAllText("$work\Probe.cs",$part)
    $compiler4="$fw\v4.0.30319\csc.exe"
    $reader="$mod\research\r15_late\Reader.cs"
    & $compiler4 /nologo /target:exe /platform:x86 /nowarn:0649,0414 /main:LanternProbe "/reference:$xna" "/out:$work\Probe.exe" "$work\Probe.cs" $reader
    if($LASTEXITCODE){throw 'Isolated XNB probe compile failed'}
    [IO.File]::WriteAllText("$work\Probe.exe.config",'<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>')
    & "$work\Probe.exe" $native $digest
    if($LASTEXITCODE){throw 'XNB vertex test failed'}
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
