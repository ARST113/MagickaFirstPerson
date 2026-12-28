"""Cross-check trail.py against all campaign meshes and representative individual legs."""
import json
import math
from collections import defaultdict, Counter
from trail import BASE,Mesh,length,side,blend,grid,heading,EPS

maps=json.JSONDecoder().raw_decode((BASE/'atlas.html').read_text(encoding='utf-8').split('const maps=',1)[1])[0]
counts=Counter()

def test(scene,m,idx,start,goal,step=25.,margin=1.,require=None):
    a,b=(m.where([k])[1] if isinstance(k,str) else k for k in (start,goal))
    pins,gap,end=m.route(a,b,step,margin)
    g=m.group[pins[0].faces[0]]
    assert bool(gap)==(m.group[end.faces[0]]!=g)
    if gap:
        assert gap[0].p!=end.p or gap[0].faces!=end.faces
        assert m.group[gap[0].faces[0]]==g and m.group[gap[1].faces[0]]!=g
        if len(pins)>1:
            assert length(pins[-1].p,gap[0].p)>=1-EPS
        counts['disconnected']+=1
    else:
        assert pins[-1].p==end.p
    for q in pins:
        assert all(m.group[i]==g for i in q.faces)
        for f in q.faces:
            x,y,z=m.tri[f]
            u=side(y,z,q.p)/side(x,y,z)
            v=side(z,x,q.p)/side(x,y,z)
            w=1-u-v
            assert min(u,v,w)>-1e-5,(scene,q,u,v,w)
            assert abs(q.p[1]-u*x[1]-v*y[1]-w*z[1])<1e-4
    for u,v in zip(pins,pins[1:]):
        p,q=u.p,v.p
        assert math.dist(p,q)<=step+EPS
        # Independently sample every 20 cm in world XZ. A sample must lie
        # on at least one triangle in the exact component of the start.
        n=math.ceil(length(p,q)*5)
        for j in range(1,n):
            pt=blend(p,q,j/n)
            cell=next(grid(pt,pt,0))
            assert any(min(side(x,y,pt),side(y,z,pt),side(z,x,pt))>=-EPS for x,y,z in idx.get((g,cell),())),(scene,p,q,pt)
            counts['inside_samples']+=1
        ang=math.radians(heading(p,q))
        assert abs(length(p,q)*math.sin(ang)-(q[0]-p[0]))<1e-5
        assert abs(length(p,q)*math.cos(ang)-(q[2]-p[2]))<1e-5
        if require:
            assert m.clear(g,p,q,require)>=require-EPS,(scene,start,goal,p,q)
        counts['legs']+=1
    counts['trails']+=1
    return pins,gap

for item in maps:
    scene=item['name']
    m=Mesh(scene)
    idx=defaultdict(list)
    for i,tri in m.tri.items():
        low=tuple(map(min,zip(*tri)))
        high=tuple(map(max,zip(*tri)))
        for cell in grid(low,high,0):
            idx[m.group[i],cell].append(tri)
    start={'ew_s4':'starta0','ew_s5':'endspawn0','wc2_s1':'loop0'}.get(scene,'start0')
    goals={k for tr in item['transitions']for k in tr['areas']}
    if not goals:
        goals.add(max((p for p in item['entries'] if p['type']!='sample'and p['title']),
                      key=lambda q:length(m.where([start])[1],q['pos']))['key'])
    for goal in sorted(goals):
        pins,gap=test(scene,m,idx,start,goal)
        if scene=='wc_s4':
            assert gap and 14.<length(gap[0].p,gap[1].p)<16.
    if scene=='md_s3':
        for name in ('cp_0','move0'):test(scene,m,idx,name,'trigger_secret',require=1)
        test(scene,m,idx,'return0','trigger_exit',require=1)
        test(scene,m,idx,(38.1,None,-20.4),(67.4,None,-56.2),step=10.,margin=1.2)
        test(scene,m,idx,(-4.3,.77,11.7),'trigger_secret',step=5.)
        assert m.where(['-4.3,11.7'])[1]==(-4.3,None,11.7)
        assert m.where(['-4.3','11.7'])[1]==(-4.3,None,11.7)
        assert m.where(['-4.3,0.77,11.7'])[1]==(-4.3,.77,11.7)
    if scene=='md_s4':
        test(scene,m,idx,'move0','trigger_shaman',require=1)
        test(scene,m,idx,'trigger_shaman','trigger_exit',require=1)
    if scene=='ru_s2':
        test(scene,m,idx,'upper0','trigger_exit2')
    counts['meshes']+=1
print('PASS',dict(counts))

