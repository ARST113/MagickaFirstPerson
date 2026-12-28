from room import *
from collections import Counter, defaultdict
def tab(name):
 with open(here/(name+'.tsv'))as f:
  for row in csv.DictReader(f,delimiter='\t'):yield row
def audit():
 aux=defaultdict(dict)
 for r in tab('support'):
  if r['key'].startswith('nav'):aux[r['model']][r['key']]=r
 lights=defaultdict(Counter)
 for r in tab('lights'):lights[r['model']][r['type']]+=1
 for name in scenes:
  t,n,p,r,x,h=load(name)
  ambient=[tuple(v[k]for k in ('ar','ag','ab'))for v in tab('lights')if v['model']==name and v['type']=='1']
  print(name,x.findtext('model'),'ambient',ambient,'lights in XNB',dict(lights[name]))
  if name not in ('ru_s1','ru_s5','ew2_s1','ew2_s2'):continue
  rows=list(aux[name].values())
  assert len(rows)==7*len(n)
  origins=np.array([[float(q[k])for k in 'xyz']for q in rows])
  keys=[v['key']for v in rows]
  cent=np.array(['p'not in k for k in keys])
  moving=np.array([v['part']for v in rows])
  d,j=rays(np.concatenate(list(static(t,r).values())),origins+[0,.62,0],np.array([[0,-1.,0.]]))
  bad=j[:,0]<0
  gap=bad&(moving=='none')
  print('  static misses, centroids',int((cent&bad).sum()),'of',cent.sum(),'all samples',bad.sum(),'of',len(gap))
  print('  nearest other surface in static gaps',Counter(moving[bad].tolist()).most_common(8))
  print('  remaining without any support',gap.sum(),Counter(moving[cent].tolist()).most_common(5))
  if name=='ru_s1':
   assert np.all(origins[gap,2]<-108.),origins[gap][:3]
  if name=='ru_s5':
   assert (np.char.startswith(moving[cent],'Lava')).sum()>12560
   for q in np.flatnonzero(gap&cent):print(' ',keys[q],origins[q].round(2))
  if name.startswith('ew2'):
   assert x.findtext('skymap')=='../Textures/Sky/Horizon'
   assert not (gap&cent).any()
   if name=='ew2_s1':
    assert x.findtext('model')=='ew_s3'
    assert all(v=='cliff@first'for v in moving[cent&bad])
    assert len([r for r in tab('parts')if r['model']==name and r['part'].startswith('cliff@')])==60
   for q in np.flatnonzero(gap)[:7]:print(' ',keys[q],origins[q].round(2))
 print('PASS. Outdoor navigation kept separate from intentional sky and animated transitions.')
if __name__=='__main__':audit()

