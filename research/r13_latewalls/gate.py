from design import *
def overlap(t1,t2):
 for tri in (t1,t2):
  for i,q in enumerate(tri):
   d=q-tri[(i+1)%3]
   n=np.array([-d[1],d[0]])
   l=t1@n;r=t2@n
   if l.max()<r.min()-1.e-6 or r.max()<l.min()-1.e-6:return False
 return True
def nav_test(name,t,head=2.8):
 origin,nav,pts,roots,tree,digest=load(name)
 ok=True;n=0;bad=[]
 lower=t.min(1);upper=t.max(1)
 for i,a in enumerate(nav):
  lo=a.min(0)-[0,.25,0];hi=a.max(0)+[0,head,0]
  for j in np.flatnonzero(((lo<=upper)&(hi>=lower)).all(1)):
   if overlap(a[:,::2],t[j,:,::2]):
    bad.append((i,j))
 print(name,len(nav),'nav',head,'m conservative prism overlaps',len(bad))
 if bad:
  print(bad[:5])
  for i,j in bad[:2]:print(i,j,box(nav[i]),box(t[j]))
 return bad
def sample_test(name,t,high=2.9):
 origin,nav,pts,roots,tree,digest=load(name)
 pp=[]
 for a in range(5):
  for b in range(5-a):
   pp.append(np.array([a,b,4-a-b])/4)
 q=np.unique(np.einsum('pj,ajk->apk',np.array(pp),nav).reshape(-1,3),axis=0)
 h,j=rays(t,q,np.array([[0,1.,0.],[0,-1.,0.]]))
 k=h[:,0].argmin()
 print(len(h),'floor/ceiling probes, lowest ceiling at',q[k].round(2),np.round(h[k,0],2),'downward',h[:,1].min())
 allowed=[val for val in pts if not val.startswith(('mi_s','effect'))]
 pp=np.array([pts[val]for val in allowed]);h,j=rays(t,pp,fan(np.arange(0,359,30),[-89,-45,-10,0,10,45,89]))
 closest=h.min(1)
 print('closest to locators',[(allowed[i],round(float(closest[i]),2)) for i in np.argsort(closest)[:3]])
if __name__=='__main__':
 for f in [drift,scaffold,bridge,cult]:
  a=f();nav_test(a.name,a.mesh());sample_test(a.name,a.mesh())

