from pathlib import Path
import difflib,subprocess,sys,os
D=Path(__file__).parent
R=D.parent
G=D.parents[2]
os.environ['TEMP']=os.environ['TMP']=str(D)
src='FirstPersonMod/src/SkyBackground.cs'
base=D/'SkyBase.cs'
if not base.exists():base.write_bytes((G/src).read_bytes())
original=base.read_text('utf-8-sig')
signature='float4 PS(VOut input) : COLOR0 {'
mask='    clip(TowerWindow(CameraPosition-float3(12.30,6.81,-29.85),direction,float2(0,-1)));'
assert original.count(signature)==original.count(mask)==1
p=original.replace(signature,'''#ifdef SWAMP_STAIR
float4 PS(VOut input, out float skyZ : DEPTH0) : COLOR0 {
#else
float4 PS(VOut input) : COLOR0 {
#endif''').replace(mask,mask+'''
    // Root 2 is a black floor at Y=0 extending far outside the castle.
    // Intersect Y=.075 in projected depth, after the window clip. Upward
    // rays stay at 1. The sill and bars are above Y=4 and still win Z.
    float gap = farPoint.y - .075*farPoint.w;
    float rise = .075*InverseViewProjection._34 - InverseViewProjection._32;
    skyZ = saturate(1 + gap/max(.001,rise));''')
(D/'Sill.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),p.splitlines(True),'a/'+src,'b/'+src)),encoding='utf8',newline='\n')
target=D/src
target.parent.mkdir(exist_ok=True,parents=True)
target.write_bytes(base.read_bytes())
subprocess.run(['git','apply','--whitespace=error-all','Sill.diff'],cwd=D,check=True)
assert target.read_text('utf-8-sig')==p
(D/'NightSky.cs').write_text(p,encoding='utf-8-sig')
q=(R/'r15_tower/Fixture.py').read_text('utf-8-sig').replace('variant<10','variant!=10').replace('new Tower','new sill depth')
(D/'Test.py').write_text(q,encoding='utf-8-sig')
subprocess.run([sys.executable,'-B',D/'Test.py'],cwd=D,check=True)

