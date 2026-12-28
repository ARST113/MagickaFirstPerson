"""Print offline walking landmarks on the local XNB navigation triangles.
Example: uv run --no-project python -B trail.py md_s3 38.1,-20.4 trigger_secret
Only reads <scene>.tsv and <scene>-nav.tsv. Coordinates are world X,Y,Z.
"""
import argparse
import csv
import heapq
import math
import re
import sys
from collections import defaultdict, deque
from pathlib import Path
from typing import NamedTuple

BASE = Path(__file__).resolve().parent
EPS = 1e-7
CELL = 8.0


class Pin(NamedTuple):
    p: tuple            # X, Y, Z on a triangle
    faces: tuple        # incident triangles


def load(scene, suffix=''):
    name = scene.lower()
    if not re.fullmatch('[a-z0-9_]+', name):
        raise ValueError('Expected a scene name such as md_s3')
    path = BASE / (name + suffix + '.tsv')
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream, delimiter='\t'))


def length(a,b):
    return math.hypot(a[0]-b[0], a[2]-b[2])


def blend(a,b,t):
    return (a[0]+t*(b[0]-a[0]), a[1]+t*(b[1]-a[1]), a[2]+t*(b[2]-a[2]))


def side(a,b,c):
    return (b[0]-a[0])*(c[2]-a[2]) - (c[0]-a[0])*(b[2]-a[2])


def project(p,a,b):
    x,z = b[0]-a[0], b[2]-a[2]
    d = x*x+z*z
    t = ((p[0]-a[0])*x+(p[2]-a[2])*z)/d if d else 0
    return blend(a,b,max(0,min(1,t)))


def closest_rim_pair(a,b,c,d):
    """Closest points of two 3D segments, including a projected XZ crossing."""
    ab=tuple(j-i for i,j in zip(a,b))
    cd=tuple(j-i for i,j in zip(c,d))
    w=tuple(i-j for i,j in zip(a,c))
    def dot(u,v):
        return u[0]*v[0]+u[1]*v[1]+u[2]*v[2]
    aa,bb,cc,dd,ee=dot(ab,ab),dot(ab,cd),dot(cd,cd),dot(ab,w),dot(cd,w)
    det=aa*cc-bb*bb
    s=max(0.,min(1.,(bb*ee-cc*dd)/det)) if det>1e-14 else 0.
    t=(bb*s+ee)/cc if cc else 0.
    if t<0. or t>1.:
        t=max(0.,min(1.,t))
        s=max(0.,min(1.,(bb*t-dd)/aa)) if aa else 0.
    return blend(a,b,s),blend(c,d,t)


def wall_range(a,b,c,d):
    if side(a,b,c)*side(a,b,d) < 0 and side(c,d,a)*side(c,d,b) < 0:
        return 0
    return min(length(a,project(a,c,d)),length(b,project(b,c,d)),
               length(c,project(c,a,b)),length(d,project(d,a,b)))


def grid(a,b,pad):
    for x in range(math.floor((min(a[0],b[0])-pad)/CELL),math.floor((max(a[0],b[0])+pad)/CELL)+1):
        for z in range(math.floor((min(a[2],b[2])-pad)/CELL),math.floor((max(a[2],b[2])+pad)/CELL)+1):
            yield x,z


def triangle_span(a,b,tri):
    """Clip the whole XZ segment to a closed triangle, in parametric coordinates."""
    lo,hi = 0.,1.
    for p,q in zip(tri,tri[1:]+tri[:1]):
        t0,t1 = side(p,q,a),side(p,q,b)
        if max(t0,t1) < -EPS:
            return None
        if t0 < -EPS: lo=max(lo,t0/(t0-t1))
        if t1 < -EPS: hi=min(hi,t0/(t0-t1))
        if lo > hi+EPS:return None
    return lo,hi


class Mesh:
    def __init__(self,scene):
        self.scene = scene.lower()
        self.points = {r['name'].lower():r for r in load(scene)}
        self.tri = {}
        edges = defaultdict(list)
        for row in load(scene,'-nav'):
            i = int(row['triangle'])
            tri = tuple(tuple(float(row[v+k]) for k in 'xyz') for v in 'abc')
            area = side(*tri)
            if abs(area)<EPS:continue
            if area<0:tri=tri[::-1]
            self.tri[i] = tri
            for a,b in zip(tri,tri[1:]+tri[:1]):
                edges[tuple(sorted((a,b)))].append(i)
        if not self.tri:raise ValueError('The scene has no usable navigation triangles')
        self.nei = defaultdict(list)
        self.walls = []
        self.edges = {}
        for edge,faces in edges.items():
            if len(faces)==2:
                u,v = faces
                self.nei[u].append(v)
                self.nei[v].append(u)
                self.edges[min(u,v),max(u,v)] = edge
            else:
                self.walls.extend((i,edge[0],edge[1]) for i in faces)
        self.group = {}
        for i in self.tri:
            if i in self.group:continue
            self.group[i]=i
            stack=[i]
            while stack:
                for j in self.nei[stack.pop()]:
                    if j not in self.group:
                        self.group[j]=i
                        stack.append(j)
        self.rim = defaultdict(list)
        self.index = defaultdict(list)
        for i,a,b in self.walls:
            g=self.group[i]
            self.rim[g].append((i,a,b))
            for cell in grid(a,b,0):
                self.index[g,cell].append((a,b))

    def where(self,words):
        token=words.pop(0)
        if token.lower() in self.points:
            rec=self.points[token.lower()]
            return rec['name'],tuple(float(rec[k]) for k in 'xyz')
        values=token.split(',')
        if len(values)==1 and words:
            values.append(words.pop(0))
        if len(values) not in (2,3):
            raise ValueError('Expected NAME, X,Z, X Z, or X,Y,Z at '+token)
        try:
            xyz=tuple(float(v) for v in values)
        except ValueError:
            raise ValueError('Unknown point or coordinate: '+token) from None
        if not all(math.isfinite(v) for v in xyz):raise ValueError('Coordinates must be finite')
        return ','.join(values),xyz if len(xyz)==3 else (xyz[0],None,xyz[1])

    def locate(self,p):
        """Use given Y to break ties between vertically stacked landings."""
        best=None
        for i,tri in self.tri.items():
            a,b,c=tri
            den=side(a,b,c)
            w = side(a,b,p)/den
            v = side(c,a,p)/den
            if min(v,w,1-v-w)>=-EPS:
                q = p[0],a[1]+v*(b[1]-a[1])+w*(c[1]-a[1]),p[2]
            else:
                q=min((project(p,a,b),project(p,b,c),project(p,c,a)),key=lambda t:length(t,p))
            score=(length(p,q),abs(p[1]-q[1]) if p[1] is not None else 0,i)
            if best is None or score<best[0]:best=score,Pin(q,(i,))
        return best[1]

    def clear(self,g,a,b,cap):
        """Minimum XZ margin from a potential shortcut to the mesh boundary."""
        best=cap
        for cell in grid(a,b,cap):
            for c,d in self.index.get((g,cell),()):
                if max(c[0],d[0])+best<min(a[0],b[0]) or min(c[0],d[0])-best>max(a[0],b[0]):continue
                if max(c[2],d[2])+best<min(a[2],b[2]) or min(c[2],d[2])-best>max(a[2],b[2]):continue
                best=min(best,wall_range(a,b,c,d))
                if best<EPS:return 0.
        return best

    def covered(self,a,b):
        """Require a continuous chain of adjacent triangles for the entire shortcut.
        A gap, even a narrow one, is not walkable. Never join overpasses by XZ alone.
        """
        if set(a.faces).intersection(b.faces):return True
        front=deque((f,0.) for f in a.faces)
        seen={}
        while front:
            i,entry=front.popleft()
            if seen.get(i,2)<=entry+EPS:continue
            seen[i]=entry
            span=triangle_span(a.p,b.p,self.tri[i])
            if not span:continue
            lo,hi=span
            if hi<entry-EPS or lo>entry+EPS:continue
            if i in b.faces and hi>=1-EPS:return True
            for j in self.nei[i]:
                if seen.get(j,2)<=entry+EPS:continue
                lohi=triangle_span(a.p,b.p,self.tri[j])
                if lohi and lohi[0]<=hi+EPS and lohi[1]>=entry-EPS:
                    front.append((j,max(entry,lohi[0])))
        return False

    def corridor(self,start,end,margin):
        """A* over shared-edge midpoints. Each raw leg stays inside one face."""
        g=self.group[start.faces[0]]
        last=(-1,-1)
        first=(-2,-2)
        pins={first:start,last:end}
        costs={first:0.}
        prev={}
        queue=[(0.,0.,first)]
        while queue:
            _,cost,index=heapq.heappop(queue)
            if cost>costs[index]:continue
            if index==last:
                result=[end]
                while index!=first:
                    index=prev[index]
                    result.append(pins[index])
                return result[::-1]
            pin=pins[index]
            for i in pin.faces:
                options=[(min(i,j),max(i,j))for j in self.nei[i]]
                if i in end.faces:options.append(last)
                for k in options:
                    if k==index:continue
                    if k not in pins:
                        a,b=self.edges[k]
                        pins[k]=Pin(blend(a,b,.5),k)
                    q=pins[k]
                    d=math.dist(pin.p,q.p)
                    if cost+d>=costs.get(k,math.inf):continue
                    clearance=self.clear(g,pin.p,q.p,margin) if margin else 0
                    trial=cost+d*(1+.6*max(0,margin-clearance)**2)
                    if trial+EPS<costs.get(k,math.inf):
                        costs[k]=trial
                        prev[k]=index
                        heapq.heappush(queue,(trial+length(q.p,end.p),trial,k))
        raise ValueError('No connected triangle corridor')

    def compact(self,raw,step,margin):
        """Densify long faces, then prefer longer verified legs away from rims."""
        g=self.group[raw[0].faces[0]]
        path=[raw[0]]
        for a,b in zip(raw,raw[1:]):
            n=max(1,math.ceil(math.dist(a.p,b.p)/min(4.,step-.01)))
            bridge=tuple(set(a.faces)&set(b.faces))
            for k in range(1,n):path.append(Pin(blend(a.p,b.p,k/n),bridge))
            path.append(b)
        trail=[raw[0]]
        i=0
        while i<len(path)-1:
            a=path[i]
            reached=i+1
            arc=0.
            for j in range(i+1,len(path)):
                arc+=length(path[j-1].p,path[j].p)
                if arc>step*2.7:break
                if math.dist(a.p,path[j].p)<=step-.005:reached=j
            choice=i+1
            best=-math.inf
            for j in range(reached,i,-1):
                b=path[j]
                d=math.dist(a.p,b.p)
                if d>step-.005:continue
                free=self.clear(g,a.p,b.p,margin) if margin else 0
                # Prefer a fully clear leg over a longer corner cut. Only
                # relax the margin when this part of the trail is narrow.
                if free>=margin-EPS:
                    if not self.covered(a,b):continue
                    choice=j
                    break
                quality=d/(1+3*(margin-free)**2)
                if quality>best and self.covered(a,b):
                    best,choice=quality,j
            trail.append(path[choice])
            i=choice
        # Remove short redundant bends without losing wall clearance.
        out=[]
        for c in trail:
            while len(out)>1:
                a,b=out[-2:]
                if math.dist(a.p,c.p)>step-.005 or not self.covered(a,c):break
                need=min(self.clear(g,a.p,b.p,margin),self.clear(g,b.p,c.p,margin))
                if self.clear(g,a.p,c.p,margin)<need-.01:break
                out.pop()
            out.append(c)
        return out

    def gap(self,src,dst):
        """Closest pair of mesh rims in XYZ. Prefer goal-facing ties."""
        g,h=self.group[src.faces[0]],self.group[dst.faces[0]]
        best=math.inf
        pick=None
        for i,a,b in self.rim[g]:
            for j,c,d in self.rim[h]:
                if max(c[0],d[0])+best<min(a[0],b[0]) or min(c[0],d[0])-best>max(a[0],b[0]):continue
                if max(c[2],d[2])+best<min(a[2],b[2]) or min(c[2],d[2])-best>max(a[2],b[2]):continue
                pairs=[closest_rim_pair(a,b,c,d)]
                # At parallel shores include the projection closest to the target.
                if abs((b[0]-a[0])*(d[2]-c[2])-(b[2]-a[2])*(d[0]-c[0]))<EPS:
                    f=project(dst.p,a,b);pairs.append((f,project(f,c,d)))
                    e=project(dst.p,c,d);pairs.append((project(e,a,b),e))
                for u,v in pairs:
                    score=(math.dist(u,v),length(v,dst.p),length(u,src.p))
                    if pick is None or score<pick[0]:
                        best=score[0]
                        pick=(score,Pin(u,(i,)),Pin(v,(j,)))
        if not pick:raise ValueError('No rim on one of the selected surfaces')
        return pick[1:]

    def route(self,a,b,step=25.,margin=1.):
        if not 1<=step<=25 or not 0<=margin<=3:
            raise ValueError('Use step 1..25 m and margin 0..3 m')
        start=self.locate(a)
        end=self.locate(b)
        gap=None
        goal=end
        if self.group[start.faces[0]]!=self.group[end.faces[0]]:
            gap=self.gap(start,end)
            goal=gap[0]
        raw=self.corridor(start,goal,margin)
        if gap:
            # Rim coordinates are reported separately. Stop before the edge.
            near=gap[0].p
            g=self.group[start.faces[0]]
            for i in range(len(raw)-1,0,-1):
                a,b=raw[i-1:i+1]
                n=max(1,math.ceil(length(a.p,b.p)*4))
                adj=tuple(set(a.faces)&set(b.faces))
                safe=None
                for j in range(1,n+1):
                    q=blend(b.p,a.p,j/n)
                    if length(q,near)>=1.0 and self.clear(g,q,q,1.)>=.7:
                        safe=Pin(q,adj)
                        break
                if safe:
                    raw=raw[:i]+[safe]
                    break
            else:
                raw=[start]
        parts=self.compact(raw,step,margin)
        return parts,gap,end


def point(p):
    return ' '.join(f'{v:7.2f}' for v in p)


def heading(a,b):
    return math.degrees(math.atan2(b[0]-a[0],b[2]-a[2]))


def main():
    parser=argparse.ArgumentParser(description=__doc__,formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('scene')
    parser.add_argument('coords',nargs='+',help='Start and goal, each NAME, X,Z, X Z, or X,Y,Z')
    parser.add_argument('--step',type=float,default=25.,help='Maximum waypoint distance, 1..25 m')
    parser.add_argument('--margin',type=float,default=1.,help='Preferred margin from static boundaries, 0..3 m')
    # Argparse otherwise treats a negative X,Z pair as an option.
    argv=['@'+q if q.startswith('-') and ',' in q else q for q in sys.argv[1:]]
    opts=parser.parse_args(argv)
    try:
        table=Mesh(opts.scene)
        words=[s.lstrip('@') for s in opts.coords]
        if len(words)<2:raise ValueError('Need start and goal')
        s,a=table.where(words)
        t,b=table.where(words)
        if words:raise ValueError('Unexpected arguments: '+' '.join(words))
        trail,gap,end=table.route(a,b,opts.step,opts.margin)
        print(f'{table.scene} | {s} -> {t} | static mesh only')
        if length(a,trail[0].p)>.05:print(f'! start snapped {length(a,trail[0].p):.2f}m to navmesh')
        if length(b,end.p)>.05:print(f'! goal off mesh by {length(b,end.p):.2f}m; requested XZ {b[0]:.2f} {b[2]:.2f}')
        if opts.scene.lower()=='havindr_s4':
            print('! Lethal area trigger_kill near X=1.36 Z=-11.96. Keep clear.')
        print('       X       Y       Z     yaw      dXZ')
        print('  '+point(trail[0].p)+'    start')
        total=0.
        for u,v in zip(trail,trail[1:]):
            d=length(u.p,v.p)
            if d<.005:continue
            total+=d
            print('  '+point(v.p)+f' {heading(u.p,v.p):+7.1f} {d:7.2f}')
        print(f'{total:.1f}m XZ | yaw deg = atan2(dx,dz)')
        thin=[i for i,(u,v) in enumerate(zip(trail,trail[1:]),1)
              if table.clear(table.group[u.faces[0]],u.p,v.p,.40)<.40-EPS]
        if thin:print('! <0.4m to mesh edge on leg(s):',','.join(map(str,thin)))
        if gap:
            u,v=gap
            print('! GAP. Separate mesh components; rims are references only.')
            print('  near '+point(u.p)+' | far '+point(v.p)+f' | gap XZ {length(u.p,v.p):.2f}m, dY {v.p[1]-u.p[1]:+.2f}m')
            # Also report the goal-facing rim for widely separated components.
            g=table.group[u.faces[0]]
            toward=min((project(end.p,x,z) for _,x,z in table.rim[g]),key=lambda q:length(q,end.p))
            if length(toward,u.p)>.75:print('  nearest rim to goal '+point(toward))
            print('  goal '+point(end.p)+' | no walkable link in static data')
            if length(u.p,v.p)>25:
                print('! Distant islands or unloaded bridge. Pick a nearer landmark on the map.')
    except (ValueError,FileNotFoundError,IndexError) as err:
        parser.error(str(err))

if __name__=='__main__':main()

