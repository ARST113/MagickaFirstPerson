from Aperture import *
def mask(s,e,d):
 # Execute equivalent half-space tests in bay coordinates.
 active=np.zeros(len(d),dtype=np.bool_)
 for p,n in wins(s):
  span=np.sum((p-e)*n,axis=-1)
  slope=d[:,0]*n[0]+d[:,2]*n[2]
  q=(e-p)*slope[:,None]+d*span.reshape((-1,1))
  w=np.abs(-q[:,0]*n[2]+q[:,2]*n[0]);y=q[:,1]
  active |= (span>=0)&(slope>=.00001)&(w<=1.16*slope)&(np.abs(y)<=2.55*slope)&(y+.60*w<=2.61*slope)&(y+1.65*w<=3.43*slope)
 return active
def color(img,d):
 a=d@rot.T
 a=a/np.linalg.norm(a,axis=1,keepdims=True)
 rays=a.copy();rays[:,1]=np.maximum(.095,.35+.68*a[:,1])
 assert np.min(rays[:,1])>=.095
 value=cube(img,rays)[:,0]/255.
 def ramp(x):
  x=np.clip(x,0,1);return (x*x*(3-2*x))[:,None]
 h=ramp((a[:,1]+.30)/.325)
 t=ramp((value-.285)/.68)
 storm=[.072,.093,.145]+t*[.164,.172,.189]
 return 255*((1-h)*[.058,.071,.110]+h*storm)
def samplegrid(s):
 t,k=model(s)
 arr=list(sample(s,35));J,x,y,e,d=zip(*arr)
 rays=np.concatenate(d);origins=np.concatenate(e)
 active=mask(s,origins,rays);idx=cast(t,origins,rays,False)
 print(s,'frontal rays',len(idx),'under arch',active.sum(),'fully open',((idx<0)&active).sum(),'bar and sill hits',np.sum(active&(idx>=0)&np.isin(k[idx],[10,11] if s=='sw_s6' else [2])),flush=True)

 for j,(p,n) in enumerate(wins(s)):
  inds=np.repeat(np.array(J)==j,len(x[0]));dx,dy=np.concatenate(x),np.concatenate(y)
  good=inds&(idx<0)&active
  wall=(np.abs(dx)>1.21)|(np.abs(dy)>2.66)|(dy+.6*np.abs(dx)>2.7)
  uncovered=inds&(idx<0)&~active
  print('window',j,'open',good.sum(),'outside mask in +/-1.65x2.95',uncovered.sum(),'other window leakage',(good&wall).sum(),'bar samples',(inds&(idx>=0)&active&np.isin(k[idx],[10,11]if s=='sw_s6'else [2])).sum())
  assert good.sum()>100
  if uncovered.sum()>0:print('outside',dx[uncovered].min(),dx[uncovered].max(),dy[uncovered].min(),dy[uncovered].max())
  assert not np.any(good&wall)
  e0=p-2*n
  side=np.array([-n[2],0,n[0]])
  vv=np.array([p+off*side+np.array([0,y,0])-e0 for off,y in [(0,0),(.35,.8),(-.4,.4),(1.32,0),(-1.32,0),(0,2.77),(0,-2.8),(.95,2.34),(-.94,2.39)]])
  assert list(mask(s,e0,vv))==[True,True,True,False,False,False,False,False,False],j
def real(n):
 s,e,d=cam(n);t,k=model(s);r=d.reshape(-1,3)
 a=mask(s,e,r);r=r[a]
 if len(r)==0:return
 idx=cast(t,np.tile(e,(len(r),1)),r,False)
 rgb=np.array(Image.open(live/('castleO'+str(n)+'.png')).convert('RGB')).reshape(-1,3)[a]
 black=(rgb.max(1)<=10)
 if np.any(idx<0):
  c=color(img,r[idx<0])
  print(n,s,'mask',len(r),'open',(idx<0).sum(),'black and open',(black&(idx<0)).sum(),'occluded',(idx>=0).sum(),'RGB before post',np.round(np.percentile(c,[1,50,99],axis=0),1).tolist(),flush=True)
 if n==22:
  for x,y in [(448,157),(458,80),(483,253),(467,240),(470,300)]:
   print('  sample',x,y,'in aperture',a[y*800+x], 'first',[(int(k[i]),bool(b))for _,i,b in rays(t,e,d[y,x])][:1])
  assert not a[157*800+448] and not a[80*800+458]
  assert a[240*800+467] and a[300*800+470]
if __name__=='__main__':
 img=faces()
 for s in ['sw_s6','sw_s7BF']:samplegrid(s)
 for n in [16,19,20,21,22]:real(n)


