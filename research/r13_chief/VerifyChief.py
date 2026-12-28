# Independent offline check of scripted IDs, trigger ordering, the line
# through house02, and walkable ground beneath the eye-height insert.
import csv, json, math, pathlib, xml.etree.ElementTree as ET
here=pathlib.Path(__file__).resolve().parent
r=here.parent
xml=ET.parse(r.parents[1]/'Content/Levels/Highlands/hl_s5BF.xml')
shots=r/'r13_run/live-18296'
patch=(here/'chief.diff').read_text(encoding='utf-8')
def id32(s):
    def i32(x): return ((x+2**31)%2**32)-2**31
    def step(v,s): return i32(((v<<5)+v+(v>>27))^int.from_bytes(s.encode('utf-16le'),'little'))
    a=b=352654597
    for i in range(0,len(s),4):
        a=step(a,s[i:i+2])
        if i+2<len(s): b=step(b,s[i+2:i+4])
    return i32(a+1566083941*b)
scene=json.loads((shots/'villageBossK3-state.json').read_text(encoding='utf-8-sig'))
assert id32('hl_s5bf')==scene['scene']['scene_id']
for name in ('village_intro4','skip_intro','Start'):
    t=xml.find(f".//trigger[@id='{name}']")
    assert t is not None and str(id32(name.lower())) in patch
boss=xml.find(".//spawn[@type='beastman_chieftain']")
assert str(id32(boss.get('id').lower())) in patch
cam=xml.find(".//trigger[@id='village_intro4']/then/cameraMove")
assert cam.get('target')=='move_chieftain' and cam.get('offset')=='4,0,7'
def rows(suffix):
    with (r/('r13_map/hl_s5bf'+suffix+'.tsv')).open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f,delimiter='\t'))
coords={a['name']:(float(a['x']),float(a['z'])) for a in rows('')}
nav=[[(float(a[v+'x']),float(a[v+'z'])) for v in 'abc'] for a in rows('-nav')]
def triangles(p):
    def side(a,b): return (b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0])
    for i,(a,b,c) in enumerate(nav):
        d=[side(a,b),side(b,c),side(c,a)]
        if min(d)>=-1e-6 or max(d)<=1e-6: yield i
def between(a,b,t): return tuple(x+t*(y-x) for x,y in zip(a,b))
chief=coords['move_chieftain']
eye=scene['camera']['position']
local=(eye['x'], eye['z'])
street=(22.599,-99.815)
assert math.dist(street,(chief[0]+4,chief[1]+7))<.001
house=coords['house02']
cross=between(local,chief,(house[1]-local[1])/(chief[1]-local[1]))
assert math.dist(cross,house)<1
print('Old ray at house02',cross,'distance from center',math.dist(cross,house))
print('New eye XZ',street,'nav triangles',list(triangles(street)),'distance to chief',math.dist(street,chief))
assert list(triangles(street))
for source in (local,street):
    samples=[between(source,chief,i/100) for i in range(101)]
    valid=sum(any(True for _ in triangles(p)) for p in samples)
    print(source,'-> move_chieftain, walkable projected samples',valid,'of',len(samples))
    if source==street: assert valid==101
for shot in ('villageBossK','villageBossK2','villageBossK3','startAttackK','startAttackK2'):
    s=json.loads((shots/(shot+'-state.json')).read_text(encoding='utf-8-sig'))
    print(shot,'cutscene',s['state']['cutscene'],'yaw',round(math.degrees(s['camera']['yaw']),1))

