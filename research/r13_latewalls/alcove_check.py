from pocket import *
def outside(a):
 t,n,p,r,x,h=load(a.name)
 vis=static(t,r)
 near=local(n.mean(1))
 keep=(np.linalg.norm(near,axis=1)<50)
 keep[[343,349]]=False
 ids=np.flatnonzero(keep);e=near[ids]+[0,.62,0]
 d=fan(np.arange(0,359,4),np.arange(-67,82,5))
 u=local(np.concatenate(list(vis.values())))
 v,k=rays(a.mesh(),e,d)
 useful=np.any(k>=0,axis=1)
 print('outside',len(e),'positions',useful.sum(),'possible chamber directions from outside')
 e=e[useful];ids=ids[useful];v=v[useful];k=k[useful]
 path=here/'outside.npz'
 if not path.exists():
  h,j=rays(u,e,d)
  np.savez_compressed(path,h=h,j=j,d=d,e=e)
 store=np.load(path)
 assert np.allclose(store['d'],d) and np.allclose(store['e'],e)
 h,j=store['h'],store['j']
 blocked=v+1e-3<h
 print('affected outward rays',blocked.sum())
 for i in np.flatnonzero(blocked.any(1))[:12]:
  print(ids[i],e[i].round(1),int(blocked[i].sum()),'nearest',round(float(v[i,blocked[i]].min()),2),'faces',np.unique(k[i,blocked[i]])[:8])
 return ids,e,d,h,j,v,k,blocked

from check import matrix_file,matrix_mesh,moving
def prism_contact(tri,nav):
 # SAT for the full triangular prism, excluding degenerate axes.
 d=np.array([[0,-.25,0],[0,2.1,0]])
 vertices=(nav[:,None]+d).reshape(-1,3)
 e=nav-nav[[1,2,0]]
 g=tri-tri[[1,2,0]]
 z=np.array([0,1.,0])
 axes=np.vstack([np.cross(e[0],e[1]),np.cross(g[0],g[1]),np.cross(e,z),np.cross(np.vstack([e,z])[:,None,:],g).reshape(-1,3)])
 p,q=axes@tri.T,axes@vertices.T
 return not (((p.max(1)+1.e-6)<q.min(1))|((q.max(1)+1.e-6)<p.min(1))).any()
def audit():
 m0=matrix_file('matricesCandidate.txt');m1=matrix_file('matricesAlcove.txt')
 assert m0.keys()|{'mi_s1'}==m1.keys()
 assert all(m1[n]==txt for n,txt in m0.items())
 a=pocket()
 root=matrix_mesh(a.name,m1[a.name],'Alcove.cs')
 assert np.max(np.abs(root-world(a.mesh())))<.00005
 a.mesh=lambda:local(root)
 t,n,p,r,x,h=load(a.name)
 assert x.find('.//spawnMagick[@area="spawn_item0"][@magick="Thunders"]') is not None
 assert x.find('.//spawn[@area="spawn_ambush"]') is not None
 occ=0
 for i,v in enumerate(n):
  lo=v.min(0)-[0,.25,0];hi=v.max(0)+[0,2.1,0]
  for tri in root[((root.min(1)<=hi)&(root.max(1)>=lo)).all(1)]:
   assert not prism_contact(tri,v),(i,tri)
 print(len(n),'nav faces clear of 2.1 m prism intersections.')
 moving(a.name,root)
 ct,cs=collision(a.name)
 q=np.array([p['spawn_item0'],p['spawn_ambush'],n[343].mean(0),n[349].mean(0)])
 native=np.concatenate(list(static(t,r).values()))
 assert all(i<0 for i,z in sample(native,np.arange(len(native)),q))
 for pt,(k,delta),(i,d) in zip(q,sample(ct,cs,q),sample(root,np.arange(len(root)),q)):
  assert k==2 and i>=0 and 0<d-delta<.16,(pt,delta,d)
  print('position',pt.round(3),'native collision Y',round(float(pt[1]-delta),3),'rendered floor Y',round(float(pt[1]-d),3))
 views,ds,old,j,new,k=qtest(a,True)
 for i in [0,1,4,5,8,9]:
  assert not ((j[i]<0)&(k[i]<0)).any()
  assert new[i].min()>.83
 print('Interior',6*len(ds),'samples from book, spawn and 2 supported triangles at two eye levels. No new gaps.')
 ids,e,d,h,j,v,k,blocked=outside(a)
 assert not blocked.any()
 print(len(d)*len(e),'outside rays unchanged with the native scene including its entrance cover.')
 mouth=np.array([[.4,.4,1.8]])
 ray=(local(q[0])-mouth[0])[None,:]
 h,j=rays(local(t[5]),mouth,ray)
 assert h[0,0]<1 and (890<=j[0,0]<=895 or j[0,0]==909)
 v,k=rays(a.mesh(),mouth,ray)
 assert v[0,0]>1
 print('Sightline to the book already covered by native face',int(j[0,0]),'at',round(float(h[0,0]),3),'of the distance. The candidate adds no blocker to that segment.')
 print('PASS. Native cap remains in place. Visual opacity at the lip needs game verification.')
if __name__=='__main__':audit()

