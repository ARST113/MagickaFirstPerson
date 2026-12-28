from extra import *
import struct
def audit():
 m=(here/'mechanism.bin').read_bytes()
 assert struct.unpack_from('<???fi?i',m,391)==(False,False,True,140.,400,False,0)
 walls=np.frombuffer(m,offset=510,dtype='<f4',count=72).reshape(24,3)
 assert np.allclose(walls.min(0),[-.5,-.5,-.5])and np.allclose(walls.max(0),[.5,.5,.5])
 print('Invisible mechanism data passed: 400 HP, 1 metre cube at wobbly.')
 t,r,i=extra()
 names=[n for n in group() if (here/(n+"front.npz")).exists() and n.startswith('shaftMainH') and int(n[10:])<=30 and json.loads((shots/(n+'-state.json')).read_text(encoding="utf-8-sig"))["camera"]["render_active"]]
 pp=[];dd=[];slices={}
 cursor=0
 for n in names:
  o,d,h,r0,j,rgb=samples(n)
  mask=rgb.max(2)<7
  pp.append(np.repeat(o[None,:],int(mask.sum()),axis=0));dd.append(d[mask])
  slices[n]=slice(cursor,cursor+int(mask.sum()));cursor+=int(mask.sum())
 h1,k=front.segments(t,np.vstack(pp),np.vstack(dd))
 tint=0;good=0;cap=0;line=0
 for n in names:
  o,d,h,r0,j,rgb=samples(n)
  mask=rgb.max(2)<7
  at=slices[n];facesNow=k[at];pick=(facesNow>=0)&(h1[at]<h[mask])
  r0[mask]=np.where(pick,r[facesNow],r0[mask]);j[mask]=np.where(pick,i[facesNow],j[mask])
  wire=int(np.sum(mask&(r0>=156)&(r0<=159)));line+=wire
  bare=int(np.sum(mask&(r0==155)));cap+=bare
  prev=0;lift=0
  for root in (1,2,4,5,72):
   pre=verts('vertex'if root in [2,5]else 'lit',root);v=verts('west',root)
   result=balance(o,d,h,r0,j,root,pre,v)
   if not result:continue
   p,old,new=result
   q=mask[r0==root]&(p[:,1]>-3)&(old<.2)
   prev+=int(q.sum());lift+=int((new[q]>=.2).sum())
  tint+=prev;good+=lift
  print(n,prev,lift,bare,wire)
 print(len(names),'active frames, tint',tint,'lifted',good,'ledge',cap,'cables',line)
 assert tint==good
if __name__=="__main__":audit()

