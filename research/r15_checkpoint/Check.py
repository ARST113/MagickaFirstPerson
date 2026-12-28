from pathlib import Path
import xml.etree.ElementTree as ET
import csv, json
from ctypes import c_int32

research=Path(__file__).resolve().parents[1]
content=research.parents[1]/'Content'
root=ET.parse(content/'Levels/Swamp/sw_s3.xml')
tr={x.attrib["id"]:x for x in root.findall('trigger')}
assert 'The Wave' not in tr
assert len(tr['Start of level first time'].findall("then/spawnboss[@boss='necromancer']"))==3
actions=list(tr['More necromancers'].find('then'))
start=next(a for a in actions if a.get('name')=='monastery_fight')
snap=next(a for a in actions if a.tag=='triggerCheckpoint')
assert start.get('value')=='1' and start.get('action')=='set'
assert start.get('delay')==snap.get('delay')=='9' and snap.get('spawnPoint')=='intro'
assert len(snap)==0 and actions.index(start)<actions.index(snap)
assert list(tr['End fight'].find('if'))[0].attrib == dict(name='monastery_fight',compareMethod='equal',value='1')
assert list(tr['End fight'].find('if'))[1].attrib == dict(type='necromancer',area='any',compareMethod='equal',nr='0')
assert tr['End fight'].get('repeat')=='false'
assert tr['End fight'].find("then/counter[@name='monastery_fight']").get('value')=='0'
assert list(tr['NextScene'].find('if'))[0].attrib == dict(type='wizard',area='trigger_exit',compareMethod='greater',nr='0')
assert list(tr['NextScene'].find('if'))[1].attrib == dict(name='monastery_fight',compareMethod='equal',value='0')
assert tr['NextScene'].find('then/changescene').get('scene')=='sw_s2'
def game_id(t):
    # Reproduce the engine's string identifiers, for matching table entries.
    a=b=352654597
    u=t.encode("utf-16-le")+b'\0\0\0\0'
    word=lambda k: int.from_bytes(u[2*k:2*k+4],'little')
    for k in range(0,len(t),4):
        a=c_int32((a*33+(a>>27))^word(k)).value
        if k+2<len(t): b=c_int32((b*33+(b>>27))^word(k+2)).value
    return c_int32(a+b*1566083941).value

print('Begin & checkpoint order OK. Active triggers, in ascending id order')
for key in sorted(tr,key=lambda k:game_id(k.lower())):
    print('%12d %s'%(game_id(key.lower()),key))
assert game_id('sw_s3')==1356915537
for s in ('monastery_fight', 'necromancer', 'wizard', 'trigger_exit','any'):
    print('%12d %s'%(game_id(s),s))
assert len(root.findall(".//then/counter[@name='monastery_fight']"))==2

with (research/'r13_map/sw_s3.tsv').open(encoding='utf-8-sig') as f:
    data={a['name']:a for a in csv.DictReader(f,delimiter='\t')}
exit=data['trigger_exit']
def col(key):return tuple(float(exit[key+'_'+letter]) for letter in 'xyz')
def dot(v1,v2):return sum(x*y for x,y in zip(v1,v2))
axes=[col(a)for a in 'uvw']
assert all(abs(dot(a,b))<.005 for i,a in enumerate(axes)for b in axes[:i])
def inside(p):
    vec=[p[letter]-b for letter,b in zip('xyz',col('base'))]
    return [dot(a,vec)/dot(a,a) for a in axes]
print('Live snapshots inside oriented trigger_exit. Fractional coordinates 0..1')
inside_names=[]
monastery=[]
for live in sorted((research/'r13_run').glob('live-*')):
    for path in sorted(live.glob('church*-state.json'),key=lambda p:p.stat().st_mtime):
        frame=json.loads(path.read_text(encoding="utf-8-sig"))
        scene=frame.get('scene',{})
        if scene and scene.get("scene_name")=='sw_s2' and path.name.startswith('churchN'):print('Passed into sw_s2',path.name)
        if not scene or scene.get("scene_name")!='sw_s3':continue
        pos=frame.get('player',{}).get('position')
        if not pos:continue
        uvw=inside(pos)
        cue=frame.get('audio',{}).get('current_music')or{}
        info=f"{path.stem.split('-')[0]} life={frame['player'].get('alive')} music={cue.get('playing')} {cue.get('name')}"
        if min(uvw)>=0 and max(uvw)<=1:
            print(info,'uvw='+','.join('%0.4f'%u for u in uvw))
            inside_names.append(path.name)
        if 'monastery_fight' in scene:
            monastery.append((info,{k:v for k,v in scene.items() if k.startswith('monastery_')}))
assert all('churchL%d-state.json'%n in inside_names for n in (39,42,49))
if monastery:
    print('Additional snapshots, directly measured in QA branch')
    for info,data in monastery:print(info,data)
states={info.split(' ')[0]: (data['monastery_fight'],data['monastery_present']) for info,data in monastery}
for n,expected in [(1,(1,3)),(3,(1,2)),(6,(1,1)),(7,(0,0)),(10,(0,0))]:
    assert states['churchN%d'%n]==expected
series=research/'r13_run/live-27432'
for file,expected in [('churchN18-state.json','sw_s3'),('postN1-state.json','sw_s2')]:
    snapshot=json.loads((series/file).read_text(encoding="utf-8-sig"))
    assert snapshot['scene']['scene_name']==expected
    print(file,expected,'position',snapshot['player']['position'])
print('OK')
