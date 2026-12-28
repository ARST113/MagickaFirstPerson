"""Static audit. Does not read account/save data or overwrite a filled test sheet."""
from pathlib import Path
import xml.etree.ElementTree as ET
import csv, json, hashlib, sys, re
D=Path(__file__).resolve().parent
G=D.parents[2]
atlas=json.loads((D.parent/'r13_atlas/atlas.json').read_text('utf8'))
ls=[l for l in atlas['levels'] if l['group']!='main']
ss={s['id']:s for s in atlas['scenes'] if s['level_id'] in {l['id'] for l in ls}}
rules=[r['title']['text'] for r in atlas['versus_rules'] if r['in_selector']]
def val(x,k):return next((v for a,v in x.attrib.items() if a.lower()==k.lower()),'')
def nodes(x,t):return [a for a in x if a.tag.lower()==t]
def check(f,*args):
 t=(D/(f+'.cs')).read_text('utf-8-sig')
 for z in args:assert z in t,(f,z)
check('LevelManager','"ch_vietnam", "ch_osotc", "ch_dungeons_ch1", "ch_dungeons_ch2"','mMythosCampaign[2]','mVersus = new LevelNode[files.Length]')
check('SubMenuDLC','GameType.Mythos','GameType.StoryChallange',*[f'"{l["id"]}"' for l in ls[3:7]])
check('SubMenuCharacterSelect','return num >= 2;','new PlayerState[4]','num2 == 0 || num3 == 0','new Rulesets[3]','Rulesets.Kreitor','#challenge_vietnam')
check('GameScene','((SurvivalRuleset)mRuleset).ReadWave(xmlNode2)','new DeathMatch(','new Brawl(','new Krietor(')
check('SurvivalRuleset','mWaves.Add(wave);','mCurrentWaveNr + 1 > mWaves.Count','Endgame(EndGameCondition.Victory')
check('DeathMatch','{ 0, 5, 10, 30, 50 }','{ 2147483647, 5, 10, 20, 50 }')
check('Brawl','{ 1, 5, 10, 20, 50 }','mMaxRespawns = mSettings.Lives;')
check('Krietor','{ 5, 10 }','mSuddenDeath = true;')
assert len(ls)==36 and len(ss)==78 and len(rules)==3
assert {x.stem for folder in ('Tsar','Challenges','Versus') for x in (G/'Content/Levels'/folder).glob('*.lvl')}=={l['id'] for l in ls}
edges=[];rows=[];nw={};miss=[];reachable=set()
story=[
('Победить Хранителя (bossDead при Parker=1) → LevelComplete','Проверить обзор арены при старте и выходе'),
('Dagon до 0 HP → подойти к отступившему starspawn2 в trigger_finalseq → LevelComplete','В s3 зайти в s3S через trigger_secret, вернуться, выйти в s4'),
('Cthulhu → BossDead → диалог Влада → титры','Из s2 проверить воду, управление водой, пропасть, зеркало, финал и босса. Из s6 в s7 при doorS6=1'),
('Wurstmacher до 0 HP → сцена s9_c1 → ToBeContinued','Факел в s2. Повторить с hard_on=1 отдельно'),
('В s9 убрать отряд боссов, выйти через trigger_exit → в s10 финал и титры','Факел в s1. Повторить с hard_on=1. В s10 портал запускает сценарий'),
('После паладинов пройти к Владу → vlad_defeated=1 → s4_c4 → s4_c5 → титры','Проверить реплики и камеру Алучарта. В .lvl один wizardalu и три wizardnec'),
('В s3 держать поле более 80 с, убрать тролля и оставить меньше трёх врагов на поле → вертолёт → LevelComplete','Доп. цели на очки — 2 вышки, 5 клеток, 1 план, 2 склада. Эвакуация учитывается отдельно')]
notes=['Базовый тест волн и смены оружия','Дождь и предупреждения об опасности','Отличить от Vietnam Rescue Mission','Взрывные подарки','Обзор краёв поляны','Поочерёдно проверить четыре рычага poi_machine_lever1…4','Вагонетка и лифт','Подъём и опускание кристаллов','Урон ауры и призывы','Случайная разблокировка стихий','Поведение старейшин','Атака Влада','Движущиеся секции пола','Разрушение гонга','Отверстия на арене','Смена разрешённых стихий','Зрители и эффекты конфетти']
versus=['Проверить оба рычага poi_lever_down и poi_lever_up','Видимость на льду','Возрождение у краёв арены','Ядовитые споры. Сверить английское имя в RU','Появление посоха. Сверить английское имя в RU','Первый контрольный матч','Разрушение гонга','Обзор с башни','Зоны гибели и конфетти','Смена разрешённых стихий','Понтоны и зоны гибели','Конфетти после гибели']
wins=['Лимит очков либо времени. Для проверки задать 5 очков и 5 мин','Последний игрок или команда с учётом возрождений либо таймер. Для проверки 1 возрождение','За выживание в раунде дают очко. Лидер через 5 или 10 мин, при ничьей решающий раунд']
for i,l in enumerate(ls):
 root=ET.parse(G/l['file']).getroot()
 start=val(nodes(root,'start')[0],'scene')
 assert start==l['entry']
 assert [a.text.strip().replace('\\','/').split('/')[-1][:-4].lower() for a in nodes(root,'scenes')[0]]==[x.lower() for x in l['scenes']]
 assert nodes(root,'name')[0].text.lower()==l['level_name_key'].lower()
 title=l['title']
 loc=ET.parse(G/title['file'])
 assert any(len(t)>1 and t[0].lower()==title['key'].lower() and t[1].strip()==title['text'].strip() for r in loc.findall('.//{*}Row') if (t:=[a.text or '' for a in r.findall('.//{*}Data')])),l['id']
 g={x.lower():x for x in l['scenes']};adj={}
 for x in g.values():
  s=ss[x]; assert (G/s['model']).is_file()
  xml=ET.parse(G/s['script']).getroot()
  acts=[a for a in xml.iter() if a.tag.lower() in {'enterscene','changescene','endgame','rollcredits'}]
  assert len(acts)==len(s['actions']),(x,acts)
  adj[x]=[]
  for node,a in zip(acts,s['actions']):
   assert node.tag.lower()==a['action']
   if val(node,'scene'):
    dest=g[val(node,'scene').lower()]
    assert dest==a['resolved_scene']
    adj[x].append(dest)
   else: dest=val(node,'type') or val(node,'file') or 'Титры'
   trg=a['trigger']
   guards=' | '.join(p['type']+' '+' '.join(k+'='+v for k,v in p['params'].items()) for p in trg['guards'])
   edges.append([title['text'],x,'Да' if s['path_from_xml_start'] else 'Нет',dest,trg['id'],guards or 'По сценарию',a['action'],s['script'],a['line']])
  if i>=7:
   rs=nodes(xml,'ruleset')[0]
   assert val(rs,'type').lower()==('survival' if i<24 else 'versus')
   if i<24:
    n=sum(a.tag.lower()=='wave' for a in list(xml)[list(xml).index(rs)+1:])
    declared=int(val(rs,'waves'));nw[x]=n
    if declared!=n:miss.append((x,declared,n))
 todo=[start];seen=set()
 while todo:
  x=todo.pop()
  if x not in seen:seen.add(x);todo+=adj[x]
 assert seen=={x for x in g.values() if ss[x]['path_from_xml_start']}
 reachable.update(seen)
 path=[x for x in g.values() if x in seen]
 if i==1:path.insert(4,'tmd_s3')
 if i==2:path=['tr_s1','tr_s2','tr_s4','tr_s2','tr_s5','tr_s2','tr_s6','tr_s7','tr_s2','tr_s8','tr_s2','tr_s9BF']
 assert all(b in adj[a] for a,b in zip(path,path[1:])),path
 assert set(path)==seen and path[0]==start
 if i<7:
  menu='DLC'; modes=['The Stars Are Left · Chapter '+str(i+1) if i<3 else 'Сюжетная миссия'];win,note=story[i]
 elif i<24:
  menu='Испытания';modes=['Выживание'];win=f'Завершить {n} волн и дождаться Victory';note=notes[i-7]
 else:menu='Противоборство';modes=rules;note=versus[i-24]
 for j,mode in enumerate(modes):
  endless='Нет'
  if i>=24:
   win=wins[j];endless=['Оба лимита можно снять','Только время, запас возрождений конечен','Нет, при ничьей без таймера до развязки'][j]
  rows.append([len(rows)+1,menu,mode,title['text'],'1–4' if i<24 else '2–4',' → '.join(path),win,n if 7<=i<24 else '',declared if 7<=i<24 else '',endless,note,l['id'],*['']*7])
assert set(ss)-reachable=={'tr_s3','chs_osotc_s4_credits'}
assert len(rows)==60 and len(edges)==63 and len(miss)==3 and sum(nw.values())==316
def sheet(name,headers,items):
 f=D/name
 if not f.exists():
  with f.open('w',newline='',encoding='utf-8-sig') as out:
   w=csv.writer(out,delimiter=';');w.writerow(headers);w.writerows(items)
 with f.open('r',newline='',encoding='utf-8-sig') as data:
  actual=list(csv.reader(data,delimiter=';'))
 assert actual[0]==headers and len(actual)==len(items)+1
 for a,b in zip(actual[1:],items):
  k=12 if name=='Plan.csv' else len(headers)
  assert len(a)==len(b)==len(headers) and a[:k]==list(map(str,b[:k]))
sheet('Plan.csv','№|Меню|Режим|Карта или глава|Игроков|Маршрут по XML|Финиш|Волн по загрузчику|Волн в заголовке|Без лимита|Отдельная проверка|Уровень|Доступ|Старт|Маршрут проверен|Финиш в игре|Доп. проверка|Дата и запись|Замечания'.split('|'),rows)
sheet('Links.csv','Карта или глава|Из сцены|Есть путь от старта|Куда или чем заканчивается|Триггер|Проверки XML в исходном порядке|Действие|Файл|Строка'.split('|'),edges)
print('PASS: 36 levels, 78 XML, 76 graph nodes reached, 63 transition/end actions, 17 finite maps, 316 waves, 12 x 3 PvP candidates, 60 plan rows')
print('Declared vs loaded:',miss)
print('Original assembly SHA-256:',hashlib.sha256((G/'Magicka.exe.before_firstperson_v11042').read_bytes()).hexdigest())
