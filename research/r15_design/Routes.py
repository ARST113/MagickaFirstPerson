"""Read the local spell catalogue, test two-bank key maps and manual queue correction.
Does not read or write any saves. No game code is executed. Python 3.10+.
"""
import re, itertools
from collections import Counter, defaultdict, deque
from pathlib import Path
here=Path(__file__).resolve().parent
src=(here.parent/'controls'/'SpellManager.decompiled.cs').read_text(encoding='utf-8-sig')
# Use R14h labels as compact tokens. I = Ice, T = Steam, neither is a physical key.
keys='1234QERF'
element=dict(zip('Water Life Shield Cold Lightning Arcane Earth Fire Ice Steam'.split(),keys+'IT'))
recipes={}
for name,n,els in re.findall(r'AddMagick\(MagickType\.(\w+), new Elements\[(\d+)\]\s*\{([^}]+)\}',src):
    combo=''.join(element[x] for x in re.findall(r'Elements\.(\w+)',els))
    assert len(combo)==int(n)
    recipes[name]=combo
assert len(recipes)==34
opposites=dict.fromkeys(('2E','4F','RQ','1Q','33'),'')
reverse={'4T':'1','FI':'1'}
merge={'14':'I','1F':'T'}
stages=(opposites,reverse,merge)
for table in stages:table.update({k[::-1]:v for k,v in table.items()})
def at(q,x,table):
    for i in range(len(q)-1,-1,-1):
        if q[i]+x in table:return i,table[q[i]+x]
    return None
def step(q,x):
    if len(q)==5:
        for table in stages:
            m=at(q,x,table)
            if m is not None:
                i,z=m
                return q[:i]+z+q[i+1:]
        return q
    q+=x
    for table in stages:
        j=len(q)-1
        while j>=0:
            m=at(q[:j],q[j],table)
            if m is not None:
                i,z=m
                q=q[:i]+z+q[i+1:j]+q[j+1:]
                if not z:j-=1
            j-=1
    return q
def simulate(word):
    q=''
    for x in word:q=step(q,x)
    return q
for origin,x,target in (('1','4','I'),('1','F','T'),('T','4','1'),('I','F','1'),('3','3',''),('R','Q',''),('1','Q',''),('E','2',''),('4','F',''),('FFFFF','1','FFFFT'),('FFFFF','4','FFFF'),('FFFFF','F','FFFFF')):
    assert step(origin,x)==target
for word,name in (('4414','Blizzard'),('1FQEQ','ThunderB'),('QEF','Haste'),('QEQ','Teleport'),('11F','Rain')):
    assert simulate(word)==recipes[name]
# BFS over all reachable queues, holding only source keys, never assigning queue values to a game.
edges={}; parents=defaultdict(list); rev=defaultdict(list); dist={'':0}; todo=deque([''])
while todo:
    q=todo.popleft(); edges[q]={}
    for x in keys:
        v=step(q,x); edges[q][x]=v
        if q==v:continue
        rev[v].append((q,x))
        if v not in dist:dist[v]=dist[q]+1;todo.append(v)
        if dist[q]+1==dist[v]:parents[v].append((q,x))
def paths(q):
    if not q:yield '';return
    for p,x in parents[q]:
        for w in paths(p):yield w+x
words={name:list(paths(combo)) for name,combo in recipes.items()}
print('Registered',len(recipes),'reachable',sum(map(bool,words.values())),'queues',len(edges))
print('Unreachable',[name for name,routes in words.items() if not routes])
print('Physical input length histogram',sorted(Counter(map(lambda c:dist.get(c,-1),recipes.values())).items()))
print('Shortest variants',sum(map(len,words.values())))
def reversal(exclude=''):
    to_empty={'':''}; todo=deque([''])
    while todo:
        q=todo.popleft()
        for p,x in rev[q]:
            if p in to_empty or x in exclude:continue
            to_empty[p]=x+to_empty[q];todo.append(p)
    return to_empty
for block in ('','Q','F','QF'):
    back=reversal(block)
    print('Without',block or 'restrictions','to empty',len(back),'/',len(edges),'steps',sorted(Counter(map(len,back.values())).items()))
    if not block: assert len(edges)==len(back)
# Pair by element columns as displayed in the original keyboard HUD.
# Try each possible orientation. Give every registered magick the same weight.
pairs=('1Q','2E','3R','4F')
def mapped(w,base):
    physical=dict(zip(base,'QERF'))
    for i,p in enumerate(pairs):physical[next(x for x in p if x not in base)]='QERF'[i].lower()
    return ''.join(physical[x] for x in w)
def cost(w,base):
    q=mapped(w,base)
    banks=sum(c.islower() and (j==0 or q[j-1].isupper()) for j,c in enumerate(q))
    repeats=sum(x.upper()==y.upper() for x,y in zip(q,q[1:]))
    return banks,repeats,sum(c.islower() for c in q),w
def select(base,opts):
    return min(opts,key=lambda w:cost(w,base)) if opts else ''
def flatten(w):
    return w.replace('T','1F').replace('I','14')
print('Simple substitution fails',[(n,flatten(v)) for n,v in recipes.items() if simulate(flatten(v))!=v])
scores=[]
for candidate in itertools.product(*pairs):
    base=''.join(candidate)
    chosen=[select(base,opts) for n,opts in words.items() if opts]
    totals=[sum(xs) for xs in zip(*(cost(w,base)[:3] for w in chosen))]
    scores.append((totals[0],totals[1],totals[2],base))
for score in sorted(scores):print(*score)
with (here/'routes.tsv').open('w',encoding='utf-8',newline='') as f:
    print('magick','required_R14h','shortest_variants','raw_R14h','base_QERF','base_123F','base_1234','queue_trace_R14h',file=f,sep='\t')
    for n,v in recipes.items():
        w=select('QERF',words[n]);trace=' '.join(simulate(w[:j+1]) for j in range(len(w)))
        assert (not w) or simulate(w)==v
        print(n,v,len(words[n]),w,*(mapped(select(base,words[n]),base) for base in ('QERF','123F','1234')),trace,file=f,sep='\t')
for n in ('Haste','ThunderB','Blizzard','Tornado','Vortex','Amalgameddon'):
    w=select('QERF',words[n])
    print(n,recipes[n],w,mapped(w,'QERF'),mapped(select('123F',words[n]),'123F'))
print('Illustrative 16 actions, not measured player usage')
sample='QEF QEQ EFFFF 1FQEQ 4414 43 2 3 3R F 1 14 1F RRR E3 QQFFE'.split()
for base in ('QERF','123F','QE34','12RF','1ERF','1234'):
    costs=[cost(w,base)[:3] for w in sample]
    print(base,'modifier presses',sum(k[0] for k in costs),'shifted physical keys',sum(k[2] for k in costs))
