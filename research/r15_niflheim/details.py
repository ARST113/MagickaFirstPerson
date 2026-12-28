"""Confirm six likely views using the shipped camera angle and near plane.
Measures geometry and vertex colour, not final lit pixel colours.
"""
from survey import *
views={
'nh_s1':[('middle',126,-11),('exit',180,-12)],
'nh_s2':[('atDoor',90,-7),('bridgeRim',90,-18),('market',120,0),('exit',-179,-9)]}
def rects(a):
 m=a.u[9][:,:,4:7].max((1,2))<.03
 vert=a.t[9][m]
 # Join triangles that share an edge, expect pairs.
 edgegroups=[]
 for tri in vert:
  p={tuple(x)for x in tri}
  for g in edgegroups:
   if len(g&p)>=2:g.update(p);break
  else:edgegroups.append(p)
 print('root9 non-degenerate vertical quads',sum(len(g)==4 for g in edgegroups),'of',len(edgegroups))
 ex=np.array([list(g)for g in edgegroups if len(g)==4]);rel=ex.max(1)-ex.min(1)
 print('width min/median/max',np.percentile(np.linalg.norm(rel[:,::2],axis=1),[0,50,100]),'height',np.percentile(rel[:,1],[0,50,100]))
 print('atDoor black pair bounds',box(a.t[9][1853:1855]))
def cone(yaw,pitch,w=160,h=90):
 u,v=np.meshgrid(np.arange(w)+.5-w/2,h/2-.5-np.arange(h))
 right=front.fan([yaw+90],[0])[0]
 fwd=front.fan([yaw],[pitch])[0];up=np.cross(fwd,right)
 vScale=np.tan(np.radians(78/2))*2/h
 d=fwd+vScale*(u.reshape(-1,1)*right+v.reshape(-1,1)*up)
 return d/np.linalg.norm(d,axis=1)[:,None],.15*d
def detail(a):
 ray=np.load(a.name+'-rays.npz')
 e,d,k,j,h,s,b,c,g=[ray[x]for x in 'eyes ds r j h s b c g'.split()]
 yy=np.degrees(np.arctan2(d[:,0],d[:,2]));pp=np.degrees(np.arcsin(d[:,1]))
 for root in sorted(set(b[(k<0)&(b>=0)])):
  iv,jv=np.where((k<0)&(b==root)); i=Counter(iv).most_common(1)[0][0];jj=jv[iv==i]
  print('rear only',root,len(iv),tx(a.r[root]),'angle',np.percentile(pp[jv],[0,50,100]),'dist',np.percentile(g[iv,jv],[0,50,100]),'hits',box(e[iv]+d[jv]*g[iv,jv,None]),'worst',e[i],len(jj),'yaw',np.percentile(yy[jj],[0,50,100]),'pitch',np.percentile(pp[jj],[0,50,100]))
 t,r,l=a.mesh();ds=[];org=[];pt=[]
 for label,yaw,pitch in views[a.name]:
  i=np.argmin(np.linalg.norm(e[:,::2]-[24.36,-92.1],axis=1)) if label=='market'else np.flatnonzero(ray['tag']==label)[0]
  q,offset=cone(yaw,pitch)
  ds.append(q);org.append(e[i]+offset);pt.append(e[i])
 d=np.concatenate(ds);o=np.concatenate(org)
 h,ids=front.segments(t,o,d);bh,back=front.segments(t[:,::-1],o,d)
 h=h+np.linalg.norm(o-np.repeat(pt,len(ds[0]),axis=0),axis=1)
 maxd=h[ids>=0].max();print('max hit for six-camera test',maxd,'in fog',sum((h>=200)&(ids>=0)))
 m=faces()
 for i,((label,yaw,pitch),eye)in enumerate(zip(views[a.name],pt)):
  iv=slice(len(ds[i])*i,len(ds[i])*(i+1));jj=ids[iv];ss=jj<0
  k=np.where(ss,-1,r[jj]);j=np.where(ss,-1,l[jj])
  sh=measure(a,eye[None,:],ds[i],k[None,:],j[None,:],h[iv][None,:])[0]
  mask=ss&(back[iv]>=0)
  mean=rgb(m,ds[i][ss],eye[1]).mean(0) if ss.any()else '-'
  print('%-10s'%label,eye,yaw,pitch,'open',sum(ss),'low <-8',sum(ss&(ds[i][:,1]<np.sin(np.radians(-8)))),'dark RGB<.03',sum(sh<.03),'dark pair',sum((k==9)&(j>=1853)&(j<=1854)),'reverse',sum(mask),'nearest reverse',round(float(bh[iv][mask].min()),1)if mask.any()else '-','sky mean',mean)
if __name__=='__main__':
 for name in views:
  print(name)
  a=Scene(name)
  if name=='nh_s2':rects(a)
  detail(a)
