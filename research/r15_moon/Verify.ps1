$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$mod=Join-Path $root FirstPersonMod
$basis="$mod\research\r13_run\R15q-sources"
$prior="$mod\research\r15_staff_light"
$testDir="$PSScriptRoot\check"
Add-Type -Path "$mod\tools\Mono.Cecil.dll"
function Verify-Flag([bool]$test,[string]$message){
 if(-not $test){throw $message}
 "OK $message"
}
function Get-IlString($img,[string]$type,[string]$name){
  $body=($img.MainModule.GetType($type).Methods |Where-Object {$_.Name -eq $name})[0].Body.Instructions
  ($body|ForEach-Object {$_.ToString()}) -join [Environment]::NewLine
}
$base=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$mod\research\r13_run\R15q\PolygonHead.FPS.staged.dll")
$compiled=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$testDir\PolygonHead.dll")
try{
 foreach($key in 'UpdateLights','DrawLightShadows','ClearLights','DrawDepth','DrawAdditive'){
  $orig=Get-IlString $base 'PolygonHead.Scene' $key
  Verify-Flag ($orig -and (Get-IlString $compiled 'PolygonHead.Scene' $key) -ceq $orig) "Scene.$key unchanged"
 }
 $a=$compiled.MainModule.GetType('PolygonHead.Scene').Methods |Where-Object {$_.Name -eq 'DrawLights'}
 $instructions=$a.Body.Instructions
 $hook=@($instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'NightLight'})
 Verify-Flag ($hook.Count -eq 1) 'exactly one added hook in Scene.DrawLights'
 $hook=$hook[0]
 $after=$hook.Next.Next.Next
 $guard=$hook.Previous.Previous.Previous.Previous
 Verify-Flag ($guard.OpCode.Name -like 'bne.un*' -and $guard.Operand.OpCode.Name -like 'leave*' -and $guard.Operand -eq $after.Next) 'extra iteration guarded by equality, skipped after original count'
 Verify-Flag ($after.OpCode.Name -like 'brtrue*' -and $after.Operand.Next.Next.Operand.Name -eq 'ShouldDraw' -and $after.Operand.Operand -eq $hook.Next.Operand) 'extra light enters ShouldDraw directly and never indexes list'
 $loop=$guard.Previous.Previous.Previous
 Verify-Flag ($loop.OpCode.Name -like 'blt*' -and $loop.Previous.Operand -eq $guard.Previous.Operand -and $loop.Previous.Previous.Operand -eq $guard.Previous.Previous.Operand) 'same outer index and count as stock loop'
 $inner=$instructions | Where-Object {$_.OpCode.Name -like 'blt*' -and $_.Previous.Operand -eq $loop.Previous.Operand -and $_.Offset -lt $loop.Offset}
 Verify-Flag ($inner.Previous.Previous.Operand -eq $loop.Previous.Previous.Previous.Previous.Operand -and $loop.Previous.Previous.Previous.Operand -eq $loop.Previous.Previous.Operand) 'inner index becomes next outer index'
 $start=$instructions | Where-Object {$_.OpCode.Name -like 'stloc*' -and $_.Operand -eq $inner.Previous.Previous.Operand}|Select-Object -First 1
 Verify-Flag ($start.Previous.OpCode.Name -eq 'add' -and $start.Previous.Previous.OpCode.Name -eq 'ldc.i4.1' -and $start.Previous.Previous.Previous.Operand -eq $loop.Previous.Previous.Operand) 'extra light advances outer index once past count'
 Verify-Flag ($a.Body.ExceptionHandlers.Count -eq 1 -and $a.Body.ExceptionHandlers[0].HandlerType -eq 'Finally' -and $hook.Offset -lt $a.Body.ExceptionHandlers[0].TryEnd.Offset) 'stock render lock released by existing finally'
 foreach($img in $base,$compiled){
  $light=(Get-IlString $img 'PolygonHead.Scene' 'DrawLights')
  Verify-Flag (([regex]::Matches($light,'::mLights\b')).Count -eq 3) 'same three reads of mLights'
 }
}finally{$base.Dispose();$compiled.Dispose()}
function Get-MethodText([string]$path,[string]$name) {
    $source=Get-Content -Raw -Encoding UTF8 -LiteralPath $path
    $matchesAll=[regex]::Matches($source, "(?ms)^        (?:public|private|internal) static [\w\.]+ "+$name+"\(.*?^        \}")
    if ($matchesAll.Count -ne 1){throw "Unexpected method count $name"}
    $matchesAll[0].Value
}
$light=('WorldView','ClearLightBuffer','DrawLocalLight','NightLight'|ForEach-Object {Get-MethodText "$PSScriptRoot\RuntimeHooks.cs" $_}) -join [Environment]::NewLine
$sky=('Niflheim','StockFile'|ForEach-Object {Get-MethodText "$basis\SkyBackground.cs" $_}) -join [Environment]::NewLine
$sky=$sky.Replace('AppDomain.CurrentDomain.BaseDirectory','Fixture.Root')
$template=Get-Content -Raw -Encoding UTF8 -LiteralPath "$prior\Harness.in"
$mock=@'
namespace PolygonHead.Lights {
    using MagickaFirstPerson;
    class Light { public bool CastShadow; public float SpecularAmount; protected float mIntensity; public float Intensity {get{return mIntensity;}} }
    class Buffer {public GraphicsDevice GraphicsDevice;public bool IsDisposed;}
    class DirectionalLight:Light {
        public Buffer VertexBuffer;
        public Vector3 AmbientColor, DiffuseColor, Direction;
        public DirectionalLight(GraphicsDevice device,Vector3 direction,bool shadows){
            Direction=direction;CastShadow=shadows;VertexBuffer=new Buffer { GraphicsDevice=device };
        }
    }
}
namespace MagickaFirstPerson {
    struct Vector3 {
        public float X,Y,Z;
        public static Vector3 Zero {get{return new Vector3();}}
        public Vector3(float x,float y,float z){X=x;Y=y;Z=z;}
    }
}
'@
$validation=@'
            bool moon=expected && mode!="switch-during-draw" && g.Name=="nh_s1";
            var obj=NightLight(s,d) as Moonlight;
            Assert((obj!=null)==moon,mode+" moon gate");
            if(moon) {
                Assert(obj.Intensity==1f && obj.SpecularAmount==0f && obj.AmbientColor.Equals(Vector3.Zero) && !obj.CastShadow,mode+" moon parameters");
                Assert(Object.ReferenceEquals(obj,NightLight(s,d)),mode+" reuse");
                obj.VertexBuffer.IsDisposed=true;
                Assert(!Object.ReferenceEquals(obj,NightLight(s,d)),mode+" recreation");
            }
            bool failed=false;
'@
$src=Get-Content -Raw -Encoding UTF8 -LiteralPath "$PSScriptRoot\RuntimeHooks.cs"
$moon=$src.Substring($src.IndexOf('        private sealed class Moonlight'),$src.IndexOf('        public static PolygonHead.Lights.Light NightLight')-$src.IndexOf('        private sealed class Moonlight'))
$fixture=$template.Replace('/* SKY_METHODS */',$sky).Replace('/* LIGHT_METHODS */',$moon+" static void LogError(Exception e) {throw e;} "+$light).Replace('            bool failed=false;',$validation)
($fixture+$mock) | Set-Content -Encoding UTF8 -LiteralPath "$testDir\Fixture.cs"
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /nowarn:0414 /optimize "/out:$testDir\Fixture.exe" "$testDir\Fixture.cs" "$basis\SceneEnclosureSource.cs"
if ($LASTEXITCODE){throw "Failed to compile isolated test"}
& "$testDir\Fixture.exe" $root
if ($LASTEXITCODE){throw "Test failed"}
