from locate import *
import color
color.compile()
seen=set()
for name in indoor:
 a=Scene(name)
 for k in set(x[0]for x in a.blocks):
  for ref in a.r[k]['texture_refs']:
   if not ref['role'].startswith('diffuse')or not ref['xnb_ref']:continue
   path=levels/'Swamp'/(ref['xnb_ref']+'.xnb')
   if path in seen:continue
   seen.add(path)
   data=color.texture(path)
   print(path.name,data.shape[:2], np.round(np.percentile(data[:,:,:3].mean(2),[5,50,95])),np.round(np.percentile(data[:,:,3],[0,10,50,100])))
