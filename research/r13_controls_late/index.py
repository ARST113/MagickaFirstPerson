from pathlib import Path
import re,sys,collections as c
dir=Path(sys.argv[1]); levels=Path(sys.argv[2]); maps={}
def clean(p):
 return re.sub(r'<!--.*?-->',lambda m:'\n'*m.group(0).count('\n'),p.read_text(encoding='utf-8-sig',errors='replace'),flags=re.S)
for lv in levels.glob('*.lvl'):
 s=clean(lv)
 n=int(re.search(r'#Chapter_(\d+)',s,re.I)[1])
 if n>=5:
  for x in re.findall(r'<Scene>(.*?)</Scene>',s,re.I):
   p=levels/x
   maps[p.stem]=(n,p,clean(p))
maps=dict(sorted(maps.items(),key=lambda x:x[1][0]))
def query(tags,pattern='',limit=240):
 for key,(n,p,s) in maps.items():
  for m in re.finditer(r'<(?:'+tags+r')\b[^>]+>',s,re.I):
   if re.search(pattern,m[0],re.I):print(key,s[:m.start()].count('\n')+1,' '.join(m[0].split())[:limit])
import csv,math
from collections import Counter
idx=[['chapter','scene','source','line','action','name','mode','x','y','z','radius','xml']]
skips=[['chapter','scene','source','line','onSkip','triggerLine','activeTags']]
summary=[['chapter','scene','interactions','avatarMoves','cameraMoves','cutsceneTags','bossTags']]
for key,(n,p,s) in maps.items():
 f=dir.parent/'r13_map'/(key+'.tsv')
 pos={}
 if f.exists():
  pos={r['name'].lower():r for r in csv.DictReader(f.read_text('utf-8-sig').splitlines(),delimiter='\t')}
 tags=Counter(x.lower() for x in re.findall(r'<(\w+)',s))
 summary.append([n,key,*[tags[t] for t in ('oninteract','avatarmove','cameramove','cutscene','spawnboss')]])
 for m in re.finditer(r'<(oninteract|spawnmagick|spawnitem|unlockmagick|assignitem|wizardcontrol|cameramove|camerafollow|spawnboss|spawnphys|changescene|cameralock|disableui|rollcredits|EndGame)\b[^>]*>',s,re.I):
  attrs={k.lower():v for k,v in re.findall(r'(\w+)="([^"]*)"',m[0])}
  target=next((attrs[t] for t in ('locator','target','area','scene','magicktype','action','id') if t in attrs),'')
  mode=next((attrs[t] for t in ('type','lockinput','magick','object','boss','item') if t in attrs),'')
  pt=pos.get(target.lower(),{})
  idx.append([n,key,p.relative_to(levels),s[:m.start()].count('\n')+1,m[1],target,mode,*[pt.get(t,'') for t in ('x','y','z','radius')],' '.join(m[0].split())])
 for m in re.finditer(r'<cutscene\b[^>]+?onskip="([^"]+)"[^>]*>',s,re.I):
  q=re.search(r'<trigger\s+id="'+re.escape(m[1])+r'"[^>]*>(.*?)</trigger>',s,re.I|re.S)
  if q:
   ops=Counter(x.lower() for x in re.findall(r'<(\w+)',q[1]) if x.lower()!='then')
   skips.append([n,key,p.relative_to(levels),s[:m.start()].count('\n')+1,m[1],s[:q.start()].count('\n')+1,','.join(ops) or 'EMPTY'])
for name,rows in [('scenes',summary),('actions',idx),('skips',skips)]:
 with (dir/(name+'.tsv')).open('w',encoding='utf-8-sig',newline='') as f:csv.writer(f,delimiter='\t').writerows(rows)
 print(name,len(rows)-1)
print(Counter(r[6] for r in idx if r[4].lower()=='oninteract'))
print('missing',[r[1]+'.'+r[5] for r in idx if r[4].lower()=='oninteract' and not r[7]])
print('empty skips',sum(r[-1]=='EMPTY' for r in skips))
for r in idx:
 if r[6] in ['Interact','Activate'] and r[4].lower()=='oninteract':
  print(r[1],r[5],r[7:11])

