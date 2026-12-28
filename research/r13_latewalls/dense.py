from design import *
def dense(a):
 name=a.name
 tris,nav,pts,roots,tree,digest=load(name)
 old=np.concatenate(list(static(tris,roots).values()))
 keys=[k for k in pts if k.startswith(('poi_','start','move','exit','trigger_exit','trigger_secret','spectate','camera','spawn_warlock5'))]
 o1=nav.mean(1)+[0,1.02,0]
 o2=np.array([pts[k]+[0,.62,0] for k in keys])
 eyes=np.vstack([o1,o2])
 pitch=[-25,-15,-5,0,3,7,10,14,18,22,27,34,41,49,58,68,80,89]
 yaw=np.arange(0,359,3)
 ds=fan(yaw,pitch)
 path=here/(name+'-'+str(len(ds))+'-audit.npz')
 if not path.exists():
  h,j=rays(old,eyes,ds)
  np.savez_compressed(path,h=h,j=j,ds=ds,eyes=eyes)
 base=np.load(path)
 assert np.allclose(ds,base['ds']) and np.allclose(eyes,base['eyes'])
 h,j=base['h'],base['j']
 v,k=rays(a.mesh(),eyes,ds)
 def count(f):return f.reshape(len(eyes),len(pitch),-1).sum((0,2))
 gaps=(j<0)&(k<0)
 print(name,len(eyes),'positions',len(ds)*len(eyes),'rays',int((j<0).sum()),'missing before',gaps.sum(),'after',int(gaps[:,len(yaw)*3:].sum()),'at/above horizon, closest new hit',round(float(v.min()),2))
 print('gaps',count(gaps))
 print('new depth <4m',count((v<h)&(v<4)))
 rows=np.argwhere(gaps)
 with open(here/(name+'-gaps.tsv'),'w')as fw:
  for i,t in rows:
   print('nav'+str(i) if i<len(nav) else keys[i-len(nav)],*eyes[i].round(2),yaw[t%len(yaw)],pitch[t//len(yaw)],sep='\t',file=fw)
 return eyes,ds,h,j,v,k
if __name__=='__main__':
 for form in (drift,scaffold,bridge,cult):
  dense(form())

