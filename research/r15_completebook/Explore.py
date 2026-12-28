from pathlib import Path
from collections import Counter, defaultdict,deque
base = Path(__file__).parent
keys="1234QERF"
native={}
missing=set()
for line in (base/'states.tsv').read_text().splitlines():
 s, ok,*edges=line.split()
 node=s[::-1] if s!='0' else ''
 native[node]={k:(e[::-1] if e!='0' else '') for k,e in zip(keys,edges)}
 if ok=='0' and node:missing.add(node)

def bfs(allowed=keys,accept=lambda s,t:True):
 q=deque(['']); paths={'':''}
 while q:
  s=q.popleft()
  for k in allowed:
   nxt=native[s][k]
   if nxt not in paths and accept(s,nxt):
    paths[nxt]=paths[s]+k
    q.append(nxt)
 return paths
paths=bfs()
plain=bfs(accept=lambda s,t:len(s)<5)
no_remove=bfs(accept=lambda s,t:len(t)>=len(s))
no_remove_full=bfs(accept=lambda s,t:len(s)<5 or len(t)>=5)
strict=bfs('14FQ')
print('missing',len(missing),'lengths',Counter(map(len,missing)))
print('tiles',Counter(k for s in missing for k in s))
print('water/ice/steam by size',Counter((len(s),s.count('2'),s.count('9'),s.count('A')) for s in missing))
print('distances',Counter(len(paths[s]) for s in missing))
print('allow only len<5',len(missing.intersection(plain)), 'no-remove',len(missing.intersection(no_remove)),'no full remove',len(missing.intersection(no_remove_full)),'base keys only',len(missing.intersection(strict)))
def required(s):
 return '14QF'+('2' if '7' in s else '')+('3' if '8'in s else '')+('E' if '6'in s else '')
pools={k:bfs(k) for k in set(map(required,missing))}
ach={s:pools[required(s)][s] for s in missing if s in pools[required(s)]}
print('natural non surplus',len(ach),'exact optimal',sum(len(p)==len(paths[s])for s,p in ach.items()))
print('unreachable with intended keys',sorted(missing-set(ach))[:30])
def move(s,path):
 for k in path:
  s=native[s][k]
  yield s
for order in [lambda s:len(s),lambda s:-len(paths[s]),lambda s:-s.count('9'),lambda s:-s.count('2'),lambda s:-s.count('A')]:
 for s in sorted(missing,key=lambda s:(order(s),s))[:3]: print(s,paths[s],list(move('',paths[s])))
print('distances by extra',Counter((len(s),len(paths[s])-len(s)-2*s.count('2')-s.count('9')-s.count('A')) for s in missing))
