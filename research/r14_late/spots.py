from data import *
for name in scenes:
 tris,nav,pts,roots,tree,digest=model(name)
 modelname=tree.findtext('model')
 with open(here/('spots-'+modelname+'.tsv'),'w')as fw:
  for k,o in pts.items():print(k,*o,sep='\t',file=fw)
  for i,q in enumerate(nav.mean(1)):print(f'nav{i}',*q,sep='\t',file=fw)
  if name in ('sw_s2','sw_s4'):
   near=nav.mean(1)[:,None,:]
   edge=np.concatenate([.9*nav+.1*near,.45*(nav+nav[:,[1,2,0]])+.1*near],axis=1)
   for i,verts in enumerate(edge):
    for j,q in enumerate(verts):print(f'nav{i}p{j+1}',*q,sep='\t',file=fw)

