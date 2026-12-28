from math import sqrt
from collections import defaultdict
import sys
from pathlib import Path
src=Path(__file__).parents[2]/'rebuild_all/exports'
def uv(x,y,z):
 return [(x+z)/sqrt(2),(z-x)/sqrt(2),y]
def at(p):
 return " ".join(f"{n:.2f}" for n in p)
def mesh(file):
 verts=[[]]
 tris=defaultdict(list)
 for l in open(src/(file+".obj")):
  if l.startswith('o root_'): r=int(l.split('_')[1])
  elif l.startswith('v '): verts.append(uv(*map(float,l.split()[1:4])))
  elif l.startswith('f '):
   vs=[verts[int(x.split('/')[0])] for x in l.split()[1:]]
   tris[r].append(vs)
 return tris
if __name__=="__main__":
 tris=mesh("wc_s1")
 for root in [int(k) for k in sys.argv[1:]]:
  for i,t in enumerate(tris[root]):
   a=[min(v[j] for v in t) for j in range(3)]
   b=[max(v[j] for v in t) for j in range(3)]
   if a[0]>35 or b[0]<-2 or a[1]>45 or b[1]<16:continue
   print(root,i,at(a),"->",at(b))
