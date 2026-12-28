from pathlib import Path
import csv, difflib, json, math, subprocess, xml.etree.ElementTree as ET
work=Path(__file__).resolve().parent
research=work.parent
source='FirstPersonMod/src/RuntimeHooks.cs'
base=research/'r13_run/R15z-sources/RuntimeHooks.cs'
live=research/'r13_run/live-23068'
folder=research.parents[1]/'Content/Levels/Ruins'
a,b,c=[ET.parse(folder/('ru_s%d.xml'%i)) for i in [1,2,3]]
def only(elem,key):
 found=[node for node in elem.iter() if node.tag.lower()==key.lower()]
 assert len(found)==1
 return found[0]
gate=a.find(".//trigger[@id='open_door']")
assert only(gate,'cameraMove').attrib['target']=='camera_door'
assert all(m.attrib['position']=='exit' for m in gate.iter('Move') if m.attrib['position']!='spawn_snowtroll0')
for s,id_,point in [(a,'NextScene','start'),(a,'NextSceneTeleport','start'),(c,'NextScene','upper')]:
    node=only(s.find(".//trigger[@id='%s']"%id_),'changescene')
    assert node.attrib['scene']=='ru_s2' and node.attrib['spawnPoint']==point and node.attrib['spawnPlayers']=='true'
with (research/'r13_map/ru_s1.tsv').open(encoding='utf-8-sig') as file:
    markers={q['name']:tuple(float(q[k]) for k in 'xyz') for q in csv.DictReader(file,delimiter='\t') if q['type']=='point'}
with (research/'r13_map/ru_s2.tsv').open(encoding='utf-8-sig') as file:
    points={q['name']:tuple(float(q[k]) for k in 'xyz') for q in csv.DictReader(file,delimiter='\t') if q['type']=='point'}
def point(a):
    return tuple(a[k] for k in 'xyz')
def liveData(name):
    return json.loads((live/(name+'-state.json')).read_text('utf-8-sig'))
def vector(v):return 'new Vector3('+','.join('%.9ff'%x for x in v)+')'
def heading(a,b):return math.degrees(math.atan2(b[0]-a[0],b[2]-a[2]))
def xzdelta(a,b):return math.hypot(a[0]-b[0],a[2]-b[2])
def replace(q,a,b):
    assert q.count(a)==1,a
    return q.replace(a,b)
assert liveData('ruinZ37')['scene']['scene_name']=='ru_s1'
before=point(liveData('ruinZ37')['camera']['position'])
b0,b1=[liveData('ruinB%d'%i) for i in (0,1)]
assert b0['scene']['scene_name']=='ru_s2' and not b0['ui']['cutscene']
print('Door -> exit %.4f deg (reverse %.4f), B0 %.4f deg, manual B1 %.4f deg'%(
    heading(markers['camera_door'],markers['exit']),heading(markers['exit'],markers['camera_door']),
    math.degrees(b0['camera']['yaw']),math.degrees(b1['camera']['yaw'])))
assert abs(heading(points['start0'],points['move0'])-math.degrees(b1['camera']['yaw']))<.03
for entry,move,tname in [('start','move','statoflevel'),('upper','uppermove','second start of level')]:
    trigger=b.find(".//trigger[@id='%s']"%tname)
    walk=only(trigger,'AvatarMove')
    for i in range(4):
        assert only(walk.find('Player%d'%(i+1)),'Move').attrib['position']==move+str(i)
        src,dst=points[entry+str(i)],points[move+str(i)]
        print('%s%d -> %s%d %.4fm yaw %.4f'%(entry,i,move,i,xzdelta(src,dst),heading(src,dst)))
original=base.read_text('utf-8-sig')
klass=(work/'RuinGate.inc').read_text('utf-8-sig').strip('\n')+'\n\n'
marker='        private static void FrameCutscene(PlayState state, Magicka.Graphics.MagickCamera camera,'
q=replace(original,marker,klass+marker)
q=replace(q,'''            Vector3 offset = focus - eye;
            float flat = offset.X*offset.X + offset.Z*offset.Z;''','''            if (!pan && behaviour == "MoveToTarget" && state.GameType == GameType.Campaign &&
                String.Equals(state.Level.CurrentScene.Name,"ru_s1",StringComparison.OrdinalIgnoreCase))
                RuinGate.Passage(state.Level.CurrentScene,eye,ref focus);
            Vector3 offset = focus - eye;
            float flat = offset.X*offset.X + offset.Z*offset.Z;''')
q=replace(q,'                SpireView.Resume(current, avatar);','                SpireView.Resume(current, avatar);\n                RuinGate.Arrive(current,avatar);')
q=replace(q,'                SpireView.Frame(state, ref position, ref shot, deltaTime);','                SpireView.Frame(state, ref position, ref shot, deltaTime);\n                RuinGate.Arrive(state,sAvatar);')
assert q.index('RuinGate.Arrive(current,avatar)')<q.index('sRelativeMouse.Consume(out dx, out dy)')
assert q.index('RuinGate.Arrive(state,sAvatar)')<q.index('camera.Direction = shot == Vector3.Zero')
patch=''.join(difflib.unified_diff(original.splitlines(True),q.splitlines(True),'a/'+source,'b/'+source))
(work/'Gate.diff').write_text(patch,encoding='utf-8',newline='\n')
target=work/source
target.parent.mkdir(parents=True,exist_ok=True)
target.write_bytes(base.read_bytes())
subprocess.run(['git','apply','--ignore-space-change','--whitespace=error-all','Gate.diff'],cwd=work,check=True)
assert target.read_text('utf-8-sig')==q
test=(research/'r15_portus/Shot.Tests.cs').read_text('utf-8-sig').replace('#if BASELINE','#if PRE_PORTUS')
extra=(work/'Gate.Tests.inc').read_text('utf-8-sig')
paths=','.join('{'+','.join(vector(points[k+str(i)]) for k in ['start','move','upper','uppermove'])+'}' for i in range(4))
for k,v in [('PATHS',paths),('GATE_DOOR',vector(markers['camera_door'])),('GATE_EXIT',vector(markers['exit'])),('GATE_BEFORE',vector(before)),('B0_BODY',vector(point(b0['player']['position']))),('B0_YAW','%.9ff'%b0['camera']['yaw'])]:
    extra=extra.replace(k,v)
test=replace(test,'    static void VerifyAll(){',extra+'\n    static void VerifyAll(){')
test=replace(test,'        ThroneTests();','        ThroneTests();\n        GateTests();')
(work/'Shot.Tests.cs').write_text(test,encoding='utf-8-sig')
