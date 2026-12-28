from pathlib import Path
import math,csv,difflib,subprocess,json,xml.etree.ElementTree as ET
work=Path(__file__).parent.resolve()
res=work.parent
levels=res.parents[1]/'Content/Levels/Ruins'
def inc(file,n):
    return ' '*n+(work/file).read_text('utf-8-sig').strip()
def replace(s,before,after):
    assert s.count(before)==1,before
    return s.replace(before,after)
def vector(v):return 'new Vector3('+','.join('%.9ff'%x for x in v)+')'
def getmap(s):
    with open(res/'r13_map'/f'ru_s{s}.tsv',encoding='utf-8-sig') as f:
        return {q['name']:tuple(float(q[k]) for k in 'xyz') for q in csv.DictReader(f,delimiter='\t')}
def heading(a,b):return math.degrees(math.atan2(b[0]-a[0],b[2]-a[2]))
def record(i):
    return json.loads((res/'r13_run/live-23068'/f'ruinC{i}-state.json').read_text('utf-8-sig'))
old,new=record(20),record(21)
assert old['scene']['scene_name']==new['scene']['scene_name']=='ru_s3'
assert old['player']['dead'] and not new['player']['dead']
pos=tuple(new['player']['position'][a] for a in 'xyz')
def xml(n):return ET.parse(levels/f'ru_s{n}.xml')
for n in (2,3):
    assert xml(n).find(".//triggerCheckpoint").attrib['spawnPoint']=='move'
    for i in range(4): assert xml(n).find(".//AvatarMove/Player%d/Move"%(i+1)).attrib['position']=='move%d'%i
for n,out,entry in [('2','ru_s3','start'),('3s','ru_s3','back'),('3','ru_s2','upper'),('3','ru_s3s','start')]:
    change=xml(n).find(".//changescene[@scene='%s']"%out)
    assert change.attrib['spawnPoint']==entry and change.attrib['spawnPlayers']=='true'
for i in range(4):
    assert xml(3).find(".//trigger[@id='Exit secret area']/then/AvatarMove/Player%d/Move"%(i+1)).attrib['position']=='moveback%d'%i
markers=getmap(3)
assert math.dist(pos[::2],markers['move0'][::2])<.001
print('C21 XZ deviation %.6fm, yaw %.3f, desired %.3f'%(math.dist(pos[::2],markers['move0'][::2]),math.degrees(new['camera']['yaw']),heading(markers['start0'],markers['move0'])))
for n in [2,3]:
    marks=getmap(n)
    pairs=[('start','move'),('upper','uppermove') if n==2 else ('back','moveback')]
    for a,b in pairs:
        print(f'ru_s{n} {a} -> {b}',[round(heading(marks[a+str(i)],marks[b+str(i)]),3) for i in range(4)])
patch=[]
for file in ('src/RuntimeHooks.cs','tools/PatchMagicka.cs'):
    path='FirstPersonMod/'+file
    base=(work/'base'/Path(file).name)
    original=base.read_text('utf-8-sig')
    s=original
    if file.startswith('src/'):
        anchor='        private static class RuinGate'
        s=replace(s,anchor,inc('Ruin.inc',8)+'\n\n'+anchor)
        a=s.index('            // Columns: startN, moveN')
        b=s.index('\n        }\n\n        private static void FrameCutscene',a)
        s=s[:a]+inc('Arrive.inc',12)+s[b:]
    else:
        anchor='    private static void InstallDreamArrival(AssemblyDefinition game, AssemblyDefinition mod)'
        s=replace(s,anchor,inc('Patch.inc',4)+'\n\n'+anchor)
        anchor='                InstallDreamArrival(original,mod);'
        s=replace(s,anchor,anchor+'\n                InstallRuinCheckpoint(original,mod);')
        anchor='                VerifyAim(verified,DreamBoss,"TeleportPlayers",1,"DreamArrival",1);'
        s=replace(s,anchor,anchor+'\n                VerifyAim(verified,CheckpointPlay,"ApplyState",2,"RuinCheckpoint",1);')
    patch.extend(difflib.unified_diff(original.splitlines(True),s.splitlines(True),'a/'+path,'b/'+path))
    target=work/path
    target.parent.mkdir(exist_ok=True,parents=True)
    target.write_bytes(base.read_bytes())
(work/'Arrival.diff').write_text(''.join(patch),encoding='utf-8',newline='\n')
subprocess.run(['git','apply','--ignore-space-change','--whitespace=error-all','Arrival.diff'],check=True,cwd=work)
test=(res/'r16_gate'/'Shot.Tests.cs').read_text('utf-8-sig')
test=test.replace('#if BASELINE','#if PRE_GATE').replace('#if !BASELINE','#if !PRE_GATE')
paths=','.join('{'+','.join(vector(markers[k+str(i)]) for k in ['start','move','back','moveback'])+'}' for i in range(4))
extra=inc('Arrival.Tests.inc',8).replace('BRIDGES',paths).replace('C21_BODY',vector(pos)).replace('C21_YAW','%.9ff'%new['camera']['yaw'])
tag='        Console.WriteLine("PASS {0} arrivals, {1} manual angles, 9 exclusions, lower {2:F4} degrees, upper {3:F4} degrees.",count,count*12,MathHelper.ToDegrees(Direction(loc[0,0],loc[0,1])),MathHelper.ToDegrees(Direction(loc[0,2],loc[0,3])));'
test=replace(test,tag,tag+'\n'+extra)
(work/'Arrival.Tests.cs').write_text(test,encoding='utf-8-sig')
