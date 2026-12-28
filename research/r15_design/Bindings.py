"""Reference model for input edges only. No hooks, UI or game execution."""
from contextlib import redirect_stdout
from itertools import product
from pathlib import Path
import io
with redirect_stdout(io.StringIO()):
    from Routes import mapped,simulate,step,words,recipes,dist,select,edges,reversal,keys
rows='QERF'
# Rows and names correspond to the existing temporary keyboard table.
def element_edges(previous,now):
    row='1234' if 'Shift' in now or 'X1' in now else rows
    return ''.join(row[i] for i,k in enumerate(rows) if k in now-previous)
def entered(x,motion,modifier):
    k=mapped(x,'QERF')
    now=set(motion)|{k.upper()}
    if k.islower():now.add(modifier)
    return element_edges(set(motion),now)
checks=0
for motion in ('','W','A','S','D','WA','WD','SA','SD'):
    for modifier in ('Shift','X1'):
        for x in keys:
            assert entered(x,motion,modifier)==x
            checks+=1
        for subset in product((False,True),repeat=4):
            held=set(motion)|{k for k,on in zip(rows,subset) if on}
            assert not element_edges(held,held|{modifier})
            assert not element_edges(held|{modifier},held)
            checks+=2
print('Layer + movement + held key checks:',checks)
count=0
for n in range(1,6):
    for w in product(keys,repeat=n):
        u=mapped(''.join(w),'QERF')
        restored=''.join(('1234' if k.islower() else rows)[rows.index(k.upper())] for k in u)
        assert tuple(restored)==w
        count+=1
print('Ordered 1..5 physical element strings round trip:',count)
checks=0
for n,p in words.items():
    w=select('QERF',p)
    q=''; traces=['']
    for k in w:
        q=step(q,k); traces.append(q)
    assert len(traces)==len(set(traces)) and traces[-1]==recipes[n]
    # A rejected tap leaves the expected state unchanged; no step advances automatically.
    for i,k in enumerate(w):
        current=traces[i]
        assert w[traces.index(current)]==k and step(current,k)==traces[i+1]
        checks+=1
print('Manually advanced bookmark traces:',len(words),'accepted steps:',checks)
checks=0
for block in ('','Q','F','QF'):
    plans=reversal(block)
    for q,w in plans.items():
        current=q
        for k in w:
            assert k not in block
            current=edges[current][k]
            assert len(plans[current])<len(plans[q])
        assert current==''
        checks+=1
print('Neutralization paths (all, without lightning, fire, both):',checks)
one=reversal()
for q in ('3','2','R','I','T','4I4','TTTTT','IIIII'):
    print(q,'to empty in R14h labels:',one[q],', paired:',mapped(one[q],'QERF'))
