from pathlib import Path
import csv, difflib, json, math, subprocess, xml.etree.ElementTree as ET
work=Path(__file__).resolve().parent
research=work.parent
source='FirstPersonMod/src/RuntimeHooks.cs'
base=research/'r13_run/R15w-sources/RuntimeHooks.cs'
live=research/'r13_run/live-29476'
scene=ET.parse(research.parents[1]/'Content/Levels/Swamp/sw_s7BF.xml')
assert scene.find(".//trigger[@id='boss_end']/then/cameraMove").attrib['offset']=='-4,0,1'
assert scene.find(".//trigger[@id='boss_end']/then/cameraMove").attrib['target']=='boss_spawn'
for i in range(4):
    assert scene.find(".//trigger[@id='teleport1']/then/AvatarMove/Player%d/Animation"%(i+1)).attrib['trigger']=='removePlayer%d'%(i+1)
    assert scene.find(".//trigger[@id='removePlayer%d']/then/setPosition"%(i+1)).attrib['area']=='start%d'%i
with (research/'r13_map/sw_s7bf.tsv').open(encoding='utf-8-sig') as file:
    markers={q['name']:tuple(float(q[k]) for k in 'xyz') for q in csv.DictReader(file,delimiter='\t') if q['type']=='point'}
data=[json.loads((live/('throneV%d-state.json'%i)).read_text('utf-8-sig')) for i in [12,13,14]]
assert all(q['scene']['scene_name']=='sw_s7bf' and q['ui']['cutscene'] and q['camera']['render_active'] for q in data)
p=[tuple(q['camera']['position'][k] for k in 'xyz') for q in data]
assert math.dist(p[1],p[0])>32 and math.dist(p[1],p[2])<.001
assert abs(markers['start0'][0]-p[1][0])<.001 and abs(markers['start0'][2]-p[1][2])<.001
center=tuple(v+b for v,b in zip(markers['boss_spawn'],[-4,1.15,1]))
x,y,z=(v-b for v,b in zip(center,p[1]))
yaw,pitch=math.atan2(x,z),math.atan2(y,math.hypot(x,z))
assert abs(data[2]['camera']['yaw']-yaw)<.00001 and abs(data[2]['camera']['pitch']-pitch)<.00001
print('V12..V14 yaw', [round(math.degrees(q['camera']['yaw']),4) for q in data])
print('teleport %.4f m, exit target %.4f %.4f %.4f, derived yaw %.6f pitch %.6f'%(math.dist(p[1],p[0]),*center,math.degrees(yaw),math.degrees(pitch)))
original=base.read_text('utf-8-sig')
def replace(q,a,b):
    assert q.count(a)==1,a
    return q.replace(a,b)
q=replace(original,'''            internal static bool TryFocus(PlayState state, out Vector3 focus)
            {
                focus = Vector3.Zero;
                if (Actor == null || sAvatar == null || sAvatar.Player == null ||
                    state.EntityManager == null) return false;''','''            private static readonly int[] Start = { -1584551588, -1584486052, -1584682660, -1584617124 };

            internal static bool TryFocus(PlayState state, Vector3 eye, out Vector3 focus, out bool portus)
            {
                focus = Vector3.Zero;
                portus = false;
                if (sAvatar == null || sAvatar.Player == null) return false;''')
q=replace(q,'''                    !hall.Triggers.TryGetValue(Leave[player], out gone) || gone.HasTriggered) return false;
                Magicka.StaticList<Entity> actors = state.EntityManager.Entities;''','''                    !hall.Triggers.TryGetValue(Leave[player], out gone)) return false;
                if (gone.HasTriggered)
                {
                    // Portus cuts from the fight to start0..3. Only cut the
                    // view once the local eye has reached its own arrival mark.
                    Matrix start, throne;
                    if (hall.LevelModel == null || !hall.TryGetLocator(Start[player], out start) ||
                        !hall.TryGetLocator(-917376056, out throne)) return false; // boss_spawn
                    Vector3 drift = eye - start.Translation;
                    if (!(drift.X*drift.X + drift.Z*drift.Z < .25f)) return false;
                    // boss_end cameraMove (-4,0,1), plus normal eye targeting.
                    focus = throne.Translation + new Vector3(-4f,1.15f,1f);
                    portus = true;
                    return true;
                }
                if (Actor == null || state.EntityManager == null) return false;
                Magicka.StaticList<Entity> actors = state.EntityManager.Entities;''')
q=replace(q,'''            bool boss = !pan && state.GameType == GameType.Campaign &&''','''            bool portus = false;
            bool boss = !pan && state.GameType == GameType.Campaign &&''')
q=replace(q,'VladFarewell.TryFocus(state, out focus)','VladFarewell.TryFocus(state, eye, out focus, out portus)')
q=replace(q,'''            sYaw = CutsceneTurn(sYaw, yaw, delta);
            sPitch = CutsceneTurn(sPitch, MathHelper.Clamp(pitch, -limit, limit), delta);''','''            pitch = MathHelper.Clamp(pitch, -limit, limit);
            sYaw = portus ? yaw : CutsceneTurn(sYaw, yaw, delta);
            sPitch = portus ? pitch : CutsceneTurn(sPitch, pitch, delta);''')
patch=''.join(difflib.unified_diff(original.splitlines(True),q.splitlines(True),'a/'+source,'b/'+source))
(work/'Portus.diff').write_text(patch,encoding='utf-8',newline='\n')
target=work/source
target.parent.mkdir(parents=True,exist_ok=True)
target.write_bytes(base.read_bytes())
subprocess.run(['git','apply','--ignore-space-change','--whitespace=error-all','Portus.diff'],cwd=work,check=True)
assert target.read_text('utf-8-sig')==q
test=(research/'r15_vlad_cut/nh/Shot.Tests.cs').read_text('utf-8-sig')
def vector(v):return 'new Vector3('+','.join('%.9ff'%x for x in v)+')'
extra=(work/'Portus.Tests.inc').read_text('utf-8-sig')
for i,pos in enumerate(p):
    ii=str(12+i)
    extra=extra.replace('EYE'+ii,vector(pos)).replace('YAW'+ii,'%.10ff'%data[i]['camera']['yaw']).replace('PITCH'+ii,'%.10ff'%data[i]['camera']['pitch'])
extra=extra.replace('STARTS',','.join(vector(markers['start%d'%i]) for i in range(4)))
extra=extra.replace('BOSS_SPAWN',vector(markers['boss_spawn']))
test=replace(test,'    public static void Main(){',extra+'''
    public static void Main() {
        try { VerifyAll(); }
        catch (Exception ex) { Console.WriteLine(ex.ToString()); Environment.ExitCode=1; }
    }
    static void VerifyAll(){''')
test=replace(test,'        ThroneTests();','        PortusTests();\n        ThroneTests();')
(work/'Shot.Tests.cs').write_text(test,encoding='utf-8-sig')
