from data import *
for name in scenes:
 tris,nav,pts,roots,tree,digest=model(name)
 modelname=tree.findtext('model')
 with open(here/('spots-'+modelname+'.tsv'),'w')as fw:
  for k,o in pts.items():print(k,*o,sep='\t',file=fw)
  for i,q in enumerate(nav.mean(1)):print(f'nav{i}',*q,sep='\t',file=fw)

