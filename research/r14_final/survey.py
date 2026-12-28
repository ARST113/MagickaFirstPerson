from place import *
from collections import Counter
import itertools
def dense(a,actual=None,dy=.63,keys=None):
 n=a.n;p=a.p
 if keys is None:keys=[k for k in p if k.startswith(('poi_', 'start','move0','exit','trigger_exit','trigger_secret','trigger_move','trigger_next','spawn_item','camerabox','upper0','back0','spawn_smith','cp_0','spawn_gates','camera_gates','camera_backup','cog'))]
 eyes=np.vstack([n.mean(1)+[0,dy,0],np.array([p[k]+[0,.62,0]for k in keys])])
 tags=['nav'+str(i)for i in range(len(n))]+keys
 pitch=[-60,-35,-20,-12,-6,-3,0,3,7,12,17,22,27,32,38,44,52,60,69,76,82,88]
 yaw=np.arange(0,359,3)
 ds=fan(yaw,pitch)
 path=here/(a.name+'-visibility.npz')
 if not path.exists() or '--refresh' in __import__('sys').argv:
  h,j=rays(a.static(),eyes,ds)
  np.savez_compressed(path,h=h,j=j,ds=ds,eyes=eyes)
 base=np.load(path)
 if np.allclose(ds,base['ds']) and eyes.shape==base['eyes'].shape and np.allclose(eyes,base['eyes']):
  h,j=base['h'],base['j']
 else:h,j=rays(a.static(),eyes,ds)
 t=a.mesh() if actual is None else actual
 v,k=rays(t,eyes,ds)
 gaps=(j<0)&(k<0)
 def count(f):return f.reshape(len(eyes),len(pitch),-1).sum((0,2))
 print(a.name,len(eyes),'positions',len(ds)*len(eyes),'rays',int((j<0).sum()),'missing before',gaps.sum(),'after',int(gaps[:,len(yaw)*6:].sum()),'at/above horizon, closest new hit',round(float(v.min()),2))
 print('gaps',count(gaps),'new <.48m',int(((v<h)&(v<.48)).sum()))
 print('most',[(tags[i],int(gaps[i].sum()))for i in np.argsort(-gaps.sum(1))[:4]])
 rows=np.argwhere(gaps)
 with open(here/(a.name+'-gaps.tsv'),'w')as fw:
  for i,t in rows:print(tags[i],*eyes[i].round(2),yaw[t%len(yaw)],pitch[t//len(yaw)],sep='\t',file=fw)
 return tags,eyes,ds,h,j,v,k
def review(a):
 rows=list(csv.reader(open(here/(a.name+'-gaps.tsv')),delimiter='\t'))
 print(a.name,len(rows),Counter(int(r[-2])//30*30 for r in rows).most_common(10))
 for t in rows[::max(1,len(rows)//7)]:print(' '.join(t))
if __name__=='__main__':
 for form in forms:dense(form())

