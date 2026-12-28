"""Create a self-contained offline scene atlas from the verified local XNB files."""
import csv
import json
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from functools import lru_cache
from urllib.parse import quote

HERE = Path(__file__).resolve().parent
LANDMARKS = json.loads((HERE / 'landmarks.json').read_text(encoding='utf-8'))
LANDMARKS.update(json.loads((HERE / 'campaign.json').read_text(encoding='utf-8')))
LANDMARKS.update(json.loads((HERE / 'sequel.json').read_text(encoding='utf-8')))
LEVELS = HERE.parents[2] / 'Content' / 'Levels'
CHAPTERS = ('Wizard_Castle', 'Mountaindale', 'Highlands', 'Havindr',
            'Battlefield', 'EndofWorld', 'Wizard_Castle2', 'Mines',
            'Swamp', 'Niflheim', 'Ruins', 'EndofWorld2')

@lru_cache(maxsize=1)
def sources():
    """Keep canonical scene names and chapter order from the active level manifests."""
    result = {}
    for chapter, name in enumerate(CHAPTERS, 1):
        manifest=ET.parse(LEVELS/(name+'.lvl')).getroot()
        if manifest.findtext('Name') != f'#Chapter_{chapter:02}':
            raise ValueError(f'Chapter order changed in {name}.lvl')
        for node in manifest.find('Scenes'):
            path=Path(node.text.strip())
            result[path.stem.lower()] = (chapter,path)
    return result

def conditions(scene,rows):
    chapter, path = sources().get(scene,(None,None))
    if path is None:
        return dict(chapter=None,code=scene,xml=None,checkpoints=[],transitions=[])
    xml=ET.parse(LEVELS/path).getroot()
    available={row['name'].lower() for row in rows}
    checkpoints=[]
    transitions=[]
    for tr in xml:
        for child in tr.iter():
            action=child.tag.lower()
            keys={k.lower():v for k,v in child.attrib.items()}
            if action=='triggercheckpoint':
                key=keys['spawnpoint']+'0'
                if key.lower() not in available:raise ValueError(f'{scene}: missing {key}')
                if key not in checkpoints:checkpoints.append(key)
            if action=='changescene' or (action=='endgame' and keys.get('type','').lower()=='levelcomplete'):
                areas=[]; cleared=[]
                for branch in tr:
                    if branch.tag.lower()!='if':continue
                    for cond in branch:
                        attrs={k.lower():v for k,v in cond.attrib.items()}
                        if cond.tag.lower()=='present' and attrs.get('type','').lower()=='wizard':
                            key=attrs.get('area','')
                            if key.lower() not in available:raise ValueError(f'{scene}: missing {key}')
                            if attrs.get('comparemethod','').lower()=='less' and attrs.get('nr')=='1':
                                cleared.append(key)
                            else:
                                areas.append(key)
                target=keys.get('scene','LevelComplete')
                entry=keys['spawnpoint']+'0' if 'spawnpoint' in keys else None
                pair=dict(target=target,areas=areas,cleared=cleared,entry=entry)
                if pair not in transitions:transitions.append(pair)
    return dict(chapter=chapter,code=path.stem,xml=path.as_posix(),
                checkpoints=checkpoints,transitions=transitions)

def extract(scene, nav=False, cached=False):
    if not re.fullmatch(r'[A-Za-z0-9_]+', scene):
        raise SystemExit('Specify an XNB scene basename such as wc_s4')
    path = HERE / (scene + ('-nav' if nav else '') + '.tsv')
    if cached and path.exists():
        return list(csv.DictReader(path.read_text(encoding='utf-8-sig').splitlines(), delimiter='\t'))
    args = [str(HERE / 'SceneMap.exe'), scene] + (['--nav'] if nav else [])
    data = subprocess.run(args, check=True, stdout=subprocess.PIPE).stdout.decode('utf-8-sig')
    rows = list(csv.DictReader(data.splitlines(), delimiter='\t'))
    path.write_text(data.replace('\r\n', '\n'), encoding='utf-8-sig')
    return rows

def height(tri,x,z):
    a,b,c=tri
    i,k=b[0]-a[0],b[2]-a[2]
    j,l=c[0]-a[0],c[2]-a[2]
    dx,dz=x-a[0],z-a[2]
    det=i*l-k*j
    if abs(det)<.00001:return
    u,v=(dx*l-dz*j)/det,(dz*i-dx*k)/det
    if 0<=u and 0<=v and u+v<=1:return a[1]+u*(b[1]-a[1])+v*(c[1]-a[1])

def scene_data(scene, cached=False):
    info = LANDMARKS.get(scene, {})
    rows = extract(scene,cached=cached)
    nav = [[tuple(float(t[p+c]) for c in 'xyz') for p in 'abc'] for t in extract(scene,True,cached)]
    meta = conditions(scene,rows)
    labels = info.get('labels',{}).copy()
    if info:
        available={row['name'].lower():row['name'] for row in rows}
        def annotate(key,title):
            if key.lower() in available:
                labels.setdefault(available[key.lower()],title)
        annotate('start0','Начало сцены')
        for key in meta['checkpoints']:
            annotate(key,'Возрождение первого игрока')
        for tr in meta['transitions']:
            for key in tr['areas']:
                annotate(key,'Область перехода в '+tr['target'] if tr['target']!='LevelComplete' else 'Область завершения главы')
            for key in tr['cleared']:
                annotate(key,'Зона, которую нужно освободить')
        for node in ET.parse(LEVELS/meta['xml']).getroot().iter():
            a={k.lower():v for k,v in node.attrib.items()}
            if node.tag.lower()=='spawnmagick' and 'magick' in a:
                annotate(a.get('area',''),'Книга '+a['magick'])
            if node.tag.lower()=='oninteract' and a.get('type','').lower()=='activate':
                annotate(a.get('locator',''),'Активация контрольной точки')
    entries = []
    for row in rows:
        key = row['name']
        label = labels.get(key, '')
        if not info and key.lower().startswith(('start0','poi_', 'trigger_', 'checkpoint_', 'exit', 'cp_0', 'boss0', 'move0')):
            label = key
        entry = dict(key=key, type=row['type'], title=label, pos=[float(row[k]) for k in 'xyz'])
        if row['type']=='area':
            # Keep the original three vectors. Tilted boxes project to a convex hull in XZ.
            entry['basis'] = [[float(row[p+'_'+k]) for k in 'xyz'] for p in ('base','u','v','w')]
        else:
            entry['radius']=float(row['radius'])
        entries.append(entry)
    missing = set(labels) - {p['key'] for p in entries}
    if missing:
        raise ValueError(f'{scene}: unknown landmarks {missing}')
    for x,z,label in info.get('samples',[]):
        heights = [(i,round(v,4)) for i,tri in enumerate(nav) if (v:=height(tri,x,z)) is not None]
        if len(heights)!=1:
            raise ValueError(f'{scene}: ambiguous navmesh sample {x},{z}')
        i,y=heights[0]
        entries.append(dict(key=f'NavMesh #{i}',type='sample',title=label,pos=[x,y,z]))
    if not any(e['title'] for e in entries):
        for e in entries: e['title']=e['key']
    return dict(name=scene,title=info.get('title',scene),note=info.get('note',''),entries=entries,nav=nav,**meta)

def guide(scenes):
    included={s['name']for s in scenes}
    def link(name,key):
        return f'atlas.html#{name}/'+quote(key,safe='')
    lines=['# Ориентиры Magicka','',
           'Координаты взяты из местных XNB. Ось Y задаёт высоту. Для областей указаны центры повёрнутых объёмов. Высота центра может отличаться от высоты пола. Строки NavMesh обозначают выбранные по форме дороги ориентиры с высотой, рассчитанной внутри соответствующего треугольника. В колонке «Метка» приведено имя из файла или номер треугольника. Показаны старт и возрождение первого игрока. Для остальных игроков координаты есть в TSV.','',
           'В [атласе](atlas.html) можно выбрать сцену, найти точку по имени и посмотреть границы областей. Сетка отражает данные навигации уровня. Лёд, открытые двери и другие изменения во время игры на ней не отображаются.','']
    for chapter in range(1,len(CHAPTERS)+1):
        group=[f"[{s['code']}](atlas.html#{s['name']})" for s in scenes if s['chapter']==chapter]
        if group:lines.extend([f"**Глава {chapter}** · "+" · ".join(group),''])
    lines.extend(["Переходы и точки возрождения сверены с активными командами XML. Если в условии перехода нет отдельной области, его запускает сценарий. Указана позиция первого игрока в группе возрождения.",''])
    for scene in scenes:
        name=scene['name']
        labels={e['key']:e for e in scene['entries']}
        lines.extend([f"## {scene['code']} · {scene['title']}",'',scene['note'],''])
        for p in scene['checkpoints']:
            xyz=', '.join(f'{v:.2f}' for v in labels[p]['pos'])
            lines.append(f"- Возрождение `{p}` ({xyz})")
        for t in scene['transitions']:
            where=', '.join(f"[`{v}`]({link(name,v)})" for v in t['areas']) or 'По сценарию'
            if t['cleared']:
                where+=' при отсутствии волшебников в '+', '.join('`'+v+'`' for v in t['cleared'])
            target=t['target']
            destination='Завершение главы' if target=='LevelComplete' else f"[{target}](atlas.html#{target.lower()})"
            if t['entry'] and target.lower() in included:
                destination=f"[{target} · {t['entry']}]({link(target.lower(),t['entry'])})"
            if target!='LevelComplete' and target.lower() not in included:
                destination=f"`{target}` (нет в списке карт)"
            lines.append(f"- {where} → {destination}")
        lines.extend(['',f"[Открыть карту](atlas.html#{name}) · [Сценарий](../../../Content/Levels/{scene['xml']}) · [Все области и точки]({name}.tsv) · [Треугольники навигации]({name}-nav.tsv)",'', '| Ориентир | X | Y | Z | Метка |','|---|---:|---:|---:|---|'])
        for p in sorted(scene['entries'],key=lambda p:p['title']):
            if not p['title']:continue
            xyz=' | '.join(f'{v:.2f}' for v in p['pos'])
            lines.append(f"| [{p['title']}]({link(name,p['key'])}) | {xyz} | `{p['key']}` |")
        lines.append('')
    (HERE/'guide.md').write_text('\n'.join(lines),encoding='utf-8')

def main():
    cached='--cached' in sys.argv
    names = [name.lower() for name in sys.argv[1:] if name!='--cached']
    if not names: names=list(LANDMARKS)
    if len(names)!=len(set(names)):raise SystemExit('Duplicate scene names')
    scenes=[scene_data(name,cached) for name in names]
    template=(HERE/'atlas.template.html').read_text(encoding='utf-8')
    data=json.dumps(scenes,ensure_ascii=False,separators=(',',':'),allow_nan=False).replace('<','\\u003c')
    path=HERE/('atlas.html' if names==list(LANDMARKS) else ('scene-'+names[0]+'.html' if len(names)==1 else 'selected.html'))
    path.write_text(template.replace('/*DATA*/',data),encoding='utf-8')
    if names==list(LANDMARKS): guide(scenes)
    print(path)
    for s in scenes:
        print(s['name'],len(s['nav']),'nav triangles,',len(s['entries']),'markers and samples')

if __name__=='__main__':main()

