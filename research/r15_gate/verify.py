from candidate import *
from PIL import Image
def prism_contact(tri,nav):
 # SAT for the full triangular prism, excluding degenerate axes.
 d=np.array([[0,-.05,0],[0,2.1,0]])
 vertices=(nav[:,None]+d).reshape(-1,3)
 e=nav-nav[[1,2,0]]
 g=tri-tri[[1,2,0]]
 z=np.array([0,1.,0])
 axes=np.vstack([np.cross(e[0],e[1]),np.cross(g[0],g[1]),np.cross(e,z),np.cross(np.vstack([e,z])[:,None,:],g).reshape(-1,3)])
 p,q=axes@tri.T,axes@vertices.T
 return not (((p.max(1)+1.e-6)<q.min(1))|((q.max(1)+1.e-6)<p.min(1))).any()

def probe(n,t):
 lower=t.min(1);upper=t.max(1);bad=[]
 for i,p in enumerate(n):
  lo=p.min(0)-[0,.05,0]
  hi=p.max(0)+[0,2.1,0]
  for j in np.flatnonzero(((lower<=hi)&(upper>=lo)).all(1)):
   if prism_contact(t[j],p):bad.append((i,int(j)))
 return bad

def fast(group):
 t,r,j=group
 m=cut(t@u,-39,-25,-.6,6,-79,-60)
 return t[m],r[m],j[m]
def nav():
 e,d,h,r,j,s=a.data()
 fit=np.load(here/'nav-legs.npz')
 h1,r1,j1=fit['h'],fit['r'],fit['j']
 m=(r==9)&np.isin(j,changed)
 assert ((r1==r)&(h1==h))[~m].all()and(r1[m]<-1).all()
 tie=(~m)&(j!=j1)
 assert np.all(r[tie]==26)and np.all(h[tie]==h1[tie])
 print('Coplanar ties on unrelated tree 26 at identical depth',tie.sum())
 print('Nav',len(a.n),'triangles.',m.size,'bearings,',m.sum(),'mask samples replaced. Side surroundings and crypt unchanged.')
 assert len(probe(a.n,allnew))==0
 rows=list(csv.DictReader(open(here/'pose_parts.tsv'),delimiter='\t'))
 doors=[row for row in rows if row['part'].startswith(('door','chain','lock'))]
 furthest=min(float(row['minZ'])for row in doors)
 maxz=(allnew@u)[:,:,2].max()
 assert furthest>maxz+.75
 print(len(doors),'synchronized poses of lock, chains and six door sections, minimum depth margin',round(furthest-maxz,4))
 q=np.load(here/'in-legs.npz')
 eyes=q['eyes'];ds=q['d'];r=q['r'];j=q['j'];h=q['h']
 m=(ds[:,2]<-.00001)&(eyes[:,2:3]<-66.8)
 assert (r[m]!=-1).all()
 print(m.sum(),'inward tunnel directions, no gaps. Other original triangles',Counter((int(b),int(n))for b,n in zip(r[m],j[m])if b>=0 and b!=6))
 assert not np.any((r==9)&np.isin(j,changed))
def geometry():
 assert a.hash in (here/'Proposed.cs').read_text(encoding="utf-8-sig")
 assert ((baseVerts!=verts).any(1)).sum()==21 and ((baseVerts!=verts).any(0)).sum()==3
 assert np.allclose(verts[:,8:11][(baseVerts!=verts).any(1)],.68)
 assert np.array_equal(a.u[6][:403],baseUV[:403]) and np.array_equal(a.u[6][423:],baseUV[423:])
 assert np.array_equal(changed,np.r_[0:4,34:36,62:64,67:69,195:197,292:312,317:319])
 assert np.allclose(mats[:3,-1],.68**np.arange(1,4))
 assert np.allclose(mats[3:,-1],.68**4)
 print('Tree 6 changed only RGB on 21 private far-rim vertices. Tree 9 suppressed',len(changed),'of',len(a.t[9]),'triangles in FPS index copy.')
 print('Extension',len(allnew),'triangles, bounds',box(allnew),'in local coordinates',box(allnew@u))
 slab=a.phys[6][2509:2515]@u
 end=(allnew@u)[:,:,2].min()
 assert end<slab[:,:,2].min()-.1
 print('End beyond collider',round(float(slab[:,:,2].min()-end),4),'behind scripted goal',round(float((a.p['monastery']@u)[2]-end),4))
 E=np.linspace(grab(36)[0][0],a.p['monastery']+[0,1.3,0],100)
 low=a.p['monastery']
 legs=np.linspace(a.p['trigger_monastery'],low,30)
 pts=np.vstack((E,legs))
 for i in [-1,0,1]:
  P=pts+[0,.05,0]+(np.array([.56*i,0,0])@u.T)
  assert len(probe(np.repeat(P[:,None,:],3,1),allnew))==0
  tri=np.stack([P[:-1],P[1:],P[:-1]+[0,.01,0]],axis=1)
  assert len(probe(tri,allnew))==0
 print(len(pts)*3,'sampled body positions including approach and goal clear.')
 for i,b in enumerate(blocks):
  tint=a.u[b[0]][b[1]:b[1]+b[2],:,4] if b[0]==6 else np.ones(3)
  s=tint*mats[i,-1]
  assert s.min()>=.21
  print('  segment',i,'tree',b[0],'light coefficient',round(float(s.max()),4),'to',round(float(s.min()),4))
def colours():
 for k in [6,9]:
  tex=(levels/'Swamp'/next(t["xnb_ref"]for t in a.r[k]["texture_refs"] if t["role"]=="diffuse0")).with_suffix(".xnb")
  im=color.texture(tex)
  sz=np.array(im.shape[:2])[::-1]
  q=a.u[k][np.arange(403,423)if k==6 else np.r_[0:2,34:36,62:64,67:69],:,:2]
  bary=np.random.default_rng(42).dirichlet(np.ones(3),size=(1000,1))
  uv=(bary@q.reshape(len(q),1,3,2)).reshape(-1,2)
  px=(uv*sz).astype(int)%sz
  rgb=im[px[:,1],px[:,0],:3]
  print(tex.name,'original RGB 1%, 50%, 99%',np.percentile(rgb,[1,50,99],axis=0).round().astype(int).tolist())
  assert rgb.min()>30
def shots():
 for k in (23,34,35,36):
  E,D=grab(k)
  h,r,j=cast(*fast(before),E,D)
  h1,r1,j1=cast(*fast(after),E,D)
  m=(r==9)&np.isin(j,changed)
  assert (r1[m]<-1).all() and (r1[~m]==r[~m]).all()
  image=np.asarray(Image.open(here.parent/'r13_run'/'live-24320'/f'graveL{k}.png'))[:,:,:3][2::5,2::5].reshape(-1,3)
  darkness=image.max(1)<=4
  mask=darkness&m[0]
  print('graveL'+str(k),int(m.sum()),'of',m.size,'rays to cutaway now covered by stone.',int(mask.sum()),'of them covered a near-black pixel in capture.')
  print('Reticle distance to stone',round(float(h[0,7280]),3),'->',round(float(h1[0,7280]),3))
if __name__=="__main__":geometry();nav();colours();shots()

