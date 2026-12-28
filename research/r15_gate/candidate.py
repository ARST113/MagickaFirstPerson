from diag import *
import color
before=a.mesh()
mats=np.loadtxt(here/'gateMatrices.txt')
blocks=[]
for k,row in enumerate(mats):
 i,j,n=map(int,row[:3])
 t=a.t[i][j:j+n]@row[3:12].reshape(3,3)+row[12:15]
 assert (t>=row[15:18]).all()and(t<=row[18:21]).all()
 blocks.append((i,j,n,t))
a.blocks=blocks
baseUV=a.u[6].copy()
baseVerts=np.fromfile(here/'vertex6.bin','<f4').reshape(-1,20)
verts=np.fromfile(here/'arch.bin','<f4').reshape(-1,20)
indices=np.fromfile(here/'index6.bin','<u2').reshape(-1,3)
a.u[6]=a.u[6].copy()
a.u[6][:,:,4:8]=verts[indices][:,:,8:12]
ti,bi,fi=a.mesh()
changed=np.flatnonzero((np.fromfile(here/'index9.bin','<u2').reshape(-1,3)!=np.fromfile(here/'wall.bin','<u2').reshape(-1,3)).any(1))
assert len(changed)==34
mask=~((bi==9)&np.isin(fi,changed))
after=ti[mask],bi[mask],fi[mask]
allnew=np.concatenate([b[3]for b in blocks])
def grab(k):
 c=json.loads((here.parent/'r13_run'/'live-24320'/f'graveL{k}-state.json').read_text(encoding="utf-8-sig"))['camera']
 e=np.array(list(c['position'].values()))
 d=np.array(list(c['direction'].values()))
 r=np.cross(d,[0,1,0]);r/=np.linalg.norm(r)
 p=np.cross(r,d)
 y,x=np.mgrid[0:90,0:160]
 f=np.tan(c['fov']/2)
 dirs=d+f*((x.reshape(-1,1)-79.5)*r+(44.5-y.reshape(-1,1))*p)/45
 return e[None,:],dirs/np.linalg.norm(dirs,axis=1)[:,None]
def test():
 print('verts',np.where((baseVerts!=verts).any(1))[0],np.where((baseVerts!=verts).any(0))[0])
 for i,b in enumerate(blocks):print(i,box(b[3]@u))
 for k in (23,34,35,36,29,30,31,32):
  E,D=grab(k)
  h,r,j=cast(*before,E,D)
  h1,r1,j1=cast(*after,E,D)
  m=(r==9)&np.isin(j,changed)
  print(k,'lost',int((r1[m]==-1).sum()),'hits',int(m.sum()),'prior mask%',round(100*m.mean(),2),'hits now',Counter(map(int,r1[m])).most_common(10),'new islands',np.sum(~m&(r1<-1)))
  if k>=29 and k<33:assert not np.any((r1!=r)|(j1!=j))
  if k==36:
   print('replacements',Counter((int(i),int(j))for i,j in zip(r1[m],j1[m])if i>=0).most_common(10))
if __name__=="__main__":test()

