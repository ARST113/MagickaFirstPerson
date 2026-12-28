from pathlib import Path
import difflib,subprocess
D=Path(__file__).parent
P=D.parents[1]/'src/SkyBackground.cs'
base=D/'SkyBase.cs'
if not base.exists():base.write_bytes(P.read_bytes())
s=original=base.read_text('utf-8-sig')
def replace(a,b):
 global s
 assert s.count(a)==1,a
 s=s.replace(a,b)
replace('        private static bool CanDrawScene(bool fps, GameScene scene, DataChannel channel)', '''        // CastleDungeon.Create verifies both model paths and SHA-256 before
        // HasRoom can become true for this scene and render channel.
        private static bool IsTower(GameScene scene)
        {
            return scene.Indoors && (String.Equals(scene.Name, "sw_s6", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(scene.Name, "sw_s7BF", StringComparison.OrdinalIgnoreCase));
        }

        private static bool CanDrawScene(bool fps, GameScene scene, DataChannel channel, GameType mode)''')
replace('            bool enclosed = scene.Indoors', '''            if (IsTower(scene))
                return mode == GameType.Campaign && fps && scene.SkyMap == null &&
                    LevelGeometryOverlay.HasRoom(scene, channel);
            bool enclosed = scene.Indoors''')
replace('CanDrawScene(RuntimeHooks.RenderActive, scene, channel)','CanDrawScene(RuntimeHooks.RenderActive, scene, channel, state.GameType)')
replace('rock == null && !IsAbbey(scene))','rock == null && !IsAbbey(scene) && !IsTower(scene))')
replace('                if (IsAbbey(scene)) source',r'''                if (IsTower(scene))
                    source = (String.Equals(scene.Name, "sw_s6", StringComparison.OrdinalIgnoreCase)
                        ? "#define SWAMP_STAIR 1\n" : "#define SWAMP_THRONE 1\n") + source;
                if (IsAbbey(scene)) source''')
replace('struct VOut { float4 Position', '''#if defined(SWAMP_STAIR) || defined(SWAMP_THRONE)
// Signed clearance at the centre plane of the bars. Scale both distances
// by the outgoing ray slope, avoiding division at grazing angles.
float TowerArch(float span, float slope, float width, float height) {
    float jamb = min(1.16*slope-width,2.55*slope-abs(height));
    float arch = min(2.61*slope-.60*width,3.43*slope-1.65*width)-height;
    return min(min(span,slope-.00001),min(jamb,arch));
}
float TowerWindow(float3 p, float3 d, float2 normal) {
    float slope = dot(d.xz,normal);
    float span = -dot(p.xz,normal);
    float3 q = p*slope + d*span;
    return TowerArch(span,slope,abs(dot(q.xz,float2(-normal.y,normal.x))),q.y);
}
#ifdef SWAMP_THRONE
// Root 2, four identical bays down the aisle and three in the apse.
float TowerSide(float3 p, float3 d) {
    float span = p.x + 4.466;
    float slope = -d.x;
    float2 q = (p.yz-float2(5.085,-.2384))*slope + d.yz*span;
    float4 w = abs(q.y + (5.30102*slope)*float4(0,1,2,3));
    float result = TowerArch(span,slope,min(min(w.x,w.y),min(w.z,w.w)),q.x);
    result = max(result,TowerWindow(p-float3(-8.901,5.211,-27.655),d,float2(-1,0)));
    result = max(result,TowerWindow(p-float3(-6.188,5.150,-34.153),d,float2(-.70710678,-.70710678)));
    return max(result,TowerWindow(p-float3(-6.252,5.137,-21.157),d,float2(-.70710678,.70710678)));
}
#endif
#endif
struct VOut { float4 Position''')
replace('#ifdef NIFLHEIM_NIGHT', '''#if defined(SWAMP_STAIR) || defined(SWAMP_THRONE)
#ifdef SWAMP_STAIR
    // Roots 10 and 11. The upper bevel is a wall, not part of this opening.
    clip(TowerWindow(CameraPosition-float3(12.30,6.81,-29.85),direction,float2(0,-1)));
#else
    // Invert the 45 degree room transform and VladHall's mirrored bay placement.
    float3 p = float3(CameraPosition.x+CameraPosition.z,CameraPosition.y,CameraPosition.z-CameraPosition.x);
    float3 d = float3(direction.x+direction.z,direction.y,direction.z-direction.x);
    p.xz *= .70710678;
    d.xz *= .70710678;
    clip(max(TowerSide(p,d),TowerSide(float3(.489-p.x,p.y+.042,p.z),float3(-d.x,d.yz))));
#endif
    // Sample only the cloud bank, never the green lower hemisphere.
    // A fixed slate tint leaves both lightning and exposure to the scene.
    float3 cloudRay = float3(direction.x,max(.095,.35+.68*direction.y),direction.z);
    float cloud = texCUBE(SkySampler,cloudRay).r;
    float3 storm = lerp(float3(.072,.093,.145),float3(.236,.265,.334),smoothstep(.285,.965,cloud));
    return float4(lerp(float3(.058,.071,.110),storm,smoothstep(-.30,.025,direction.y)),1);
#elif defined(NIFLHEIM_NIGHT)''')
dest='FirstPersonMod/src/SkyBackground.cs'
diff=''.join(difflib.unified_diff(original.splitlines(True),s.splitlines(True),'a/'+dest,'b/'+dest))
(D/'Tower.diff').write_text(diff,encoding='utf8',newline='\n')
f=D/dest;f.parent.mkdir(exist_ok=True,parents=True);f.write_bytes(base.read_bytes())
subprocess.run(['git','apply','--whitespace=error-all','Tower.diff'],cwd=D,check=True)
assert f.read_text('utf-8-sig')==s
(D/'NightSky.cs').write_text(s,encoding='utf-8-sig')
print('Applied on isolated copy, no change outside shader and selection')

