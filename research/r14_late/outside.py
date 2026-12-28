from shape import *
def outside(name):
 t,n,p,r,x,h=load(name)
 vis=static(t,r)
 orig=np.concatenate(list(vis.values()))
 anchors=n.mean(1)
 d=np.array([[0,-1.,0]])
 samples=np.concatenate([anchors[:,None,:],.9*n+.1*anchors[:,None,:],.45*(n+n[:,[1,2,0]])+.1*anchors[:,None,:]],axis=1)
 b,j=rays(orig,samples.reshape(-1,3)+[0,.62,0],d)
 b=b.reshape(len(n),-1)
 miss=(b>=300)
 print(name,len(n),'navigation centers, missing',int(miss[:,0].sum()),'of',len(n),'mixed',int(miss.sum()),'of',b.size)
 parts={row['key']:row for row in csv.DictReader(open(here/'support.tsv'),delimiter='\t')if row['model']==name}
 ii,jj=np.where(miss)
 for i,j in zip(ii,jj):
  k='nav'+str(i)+(f'p{j}' if j else '')
  row=parts[k]
  pt=np.array([row[key]for key in 'xyz'],float)
  assert np.linalg.norm(pt-samples[i,j])<.0002,(k,pt,samples[i,j])
  assert row['part'].startswith('Water_'),(name,k,row)
  print('  ',k,pt.round(2), row['part'],'water height',round(float(pt[1])-float(row['gap']),3))
 return b.size,len(ii)
if __name__=='__main__':
 result=[outside(name) for name in scenes if name not in ('sw_s2S','sw_s3','sw_s6','sw_s7BF')]
 count,water=np.sum(result,axis=0)
 print('PASS',count,'outdoor probes including',water,'over authored liquid meshes.')

