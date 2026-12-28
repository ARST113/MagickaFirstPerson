"""Audit local XNB-derived coordinates and active XML links without starting Magicka."""
import json
import math
import re
import xml.etree.ElementTree as ET
from collections import Counter
from urllib.parse import unquote
from atlas import HERE,LEVELS,CHAPTERS,LANDMARKS,sources,scene_data

sources_by_scene=sources()
expected=set(sources_by_scene)-{'wc_s1','wc_s2','wc_s3'}
page=(HERE/'atlas.html').read_text(encoding='utf-8')
stored=json.JSONDecoder().raw_decode(page.split('const maps=',1)[1])[0]
data={row['name']:row for row in stored}
assert set(data)==expected==set(LANDMARKS)
assert len(stored)==len(set(data))==60
guide=(HERE/'guide.md').read_text(encoding='utf-8')
visited=set()
missing=[]
refs=Counter()

def marker(scene,key):
    entry=[p for p in data[scene]['entries'] if p['key'].lower()==key.lower()]
    assert len(entry)==1,(scene,key,'missing or ambiguous')
    return entry[0]

def important(scene,key):
    p=marker(scene,key)
    assert p['title'],(scene,key,'hidden')
    return p

def walk(scene):
    if scene in visited:return
    visited.add(scene)
    for t in data[scene]['transitions']:
        if t['target'].lower() in data:walk(t['target'].lower())

for idx,chapter in enumerate(CHAPTERS,1):
    if idx<2:continue
    level=ET.parse(LEVELS/(chapter+'.lvl')).getroot()
    start=level.find('Start')
    first=start.attrib['scene'].lower()
    important(first,start.attrib['area']+'0')
    walk(first)
assert (expected-visited)=={'wc_s4','wc_s5','mi_s4h'},expected-visited

for scene,s in data.items():
    chapter,path=sources_by_scene[scene]
    assert s['chapter']==chapter and s['code']==path.stem
    rebuilt=json.loads(json.dumps(scene_data(scene,cached=True)))
    assert s==rebuilt,scene
    listed=Counter(p['key'].lower() for p in s['entries'])
    assert all(v==1 for v in listed.values()),scene
    for p in s['entries']:
        assert all(math.isfinite(x) for x in p['pos'])
        if p['type']=='sample':
            refs['navmesh_samples']+=1
            assert p['key'].startswith('NavMesh #')
            assert 0<=int(p['key'].split('#')[1])<len(s['nav'])
        if p['title']:refs['labels']+=1
    for key in s['checkpoints']:
        important(scene,key)
        refs['checkpoint_groups']+=1
    for t in s['transitions']:
        for k in t['areas']+t['cleared']:important(scene,k)
        if t['target']=='LevelComplete':continue
        dst=t['target'].lower()
        if dst not in expected:
            missing.append((scene,dst))
            assert f'atlas.html#{dst}' not in guide
            continue
        assert data[dst]['chapter']==chapter,(scene,dst)
        assert t['entry'],(scene,dst)
        important(dst,t['entry'])
        refs['scene_links']+=1
    if chapter<3:continue
    root=ET.parse(LEVELS/path).getroot()
    for tr in root:
        for node in tr.iter():
            tag=node.tag.lower()
            a={k.lower():v for k,v in node.attrib.items()}
            if tag=='oninteract' and a.get('type','').lower() in ('interact','activate'):
                important(scene,a['locator'])
                refs['interactive_points']+=1
            if tag in ('spawnmagick','spawnboss'):
                important(scene,a['area'])
                refs[tag]+=1
            if tag=='foundsecretarea':
                refs['secret_events']+=1
                for cond in tr.iter():
                    if cond.tag.lower()=='present' and cond.attrib.get('area'):
                        important(scene,cond.attrib['area'])
            if tag=='spawnphys' and a.get('object','').lower() in ('bridgehandle_mechanism','fire_mechanism','mines_door','yard_door','invisible_mechanism'):
                important(scene,a['area'])
                refs['mechanisms']+=1

assert missing==[('mi_s4h','mi_s5hbf')],missing
for document,text in [('guide',guide),('readme',(HERE/'README.md').read_text(encoding='utf-8'))]:
    for name,key in re.findall(r'\]\(atlas.html#([^/)]+)(?:/([^)]*))?\)',text):
        assert name in data,name
        if key:
            important(name,unquote(key))
            refs[document+'_anchors']+=1
assert refs['guide_anchors']>=refs['labels']
assert data['ru_s1']['transitions'][0]['cleared']==['checkbox_outside']
assert data['ru_s1']['transitions'][0]['areas']==['checkbox_exit']
for home,destination,spawn in [('ru_s3','ru_s2','upper0'),('sw_s3','sw_s2','post0'),('sw_s2s','sw_s2','back0'),('ew_s4','ew_s5','endspawn0')]:
    assert any(t['target'].lower()==destination and t['entry']==spawn for t in data[home]['transitions'])
print('PASS',len(data),'scenes,',sum(len(s['entries']) for s in stored),'markers,',sum(len(s['nav']) for s in stored),'navigation triangles')
print(dict(refs))
print('Unused mine branch and missing destination',missing)

