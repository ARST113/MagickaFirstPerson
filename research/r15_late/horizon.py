from night import *
def rgb(m,d,y):
 h=d[:,1]+np.clip(y,-1,6)/240
 fade=np.clip((h-.02)/(.33-.02),0,1)
 fade=(fade*fade*(3-2*fade))[:,None]
 mist=1/(1+16*np.minimum(h,0)**2)
 base=np.array([.012,.014,.026])+(np.array([.076,.087,.123])-np.array([.012,.014,.026]))*mist[:,None]
 star=cube(m,d)/255*.48+[.013,.015,.022]
 return (base+fade*(star-base))*255
def horizon():
 src=(here/'NightSky.cs').read_text(encoding="utf-8-sig")
 for p in ['float h = direction.y + clamp(CameraPosition.y,-1,6)/240;', 'float below = min(h,0);','float3(.012,.014,.026),float3(.076,.087,.123),1.0/(1+16*below*below)', 'texCUBE(SkySampler,direction).rgb*.48 + float3(.013,.015,.022);','smoothstep(.02,.33,h)']:
  assert p in src
 m=faces()
 full=front.fan(np.arange(-180,180,.25),np.linspace(-90,90,361))
 for y in [-5,.45,1.35,2.1,3.8,15.]:
  sample=rgb(m,full,y)
  assert np.isfinite(sample).all()and sample.min()>3 and sample.max()<145
  below=full[:,1]<-.015
  assert (sample[below,0]<sample[below,1]).all() and (sample[below,1]<sample[below,2]).all()
  row=sample.reshape(361,-1,3).mean(1)
  assert np.max(np.abs(np.diff(row[:182],axis=0)))<.7
  print('Y',y,'horizon offset',round(float(np.degrees(np.arcsin(-np.clip(y,-1,6)/240))),3),'deg. Mean RGB -90°, -30°, 0°, 30°',np.round(row[[0,120,180,240]],1).tolist())
 for name in ['nh_s1','nh_s2','nh_s3BF']:
  a=Scene(name);e,d,h,r,j,s=a.data()
  n=samples(a.n)
  mask=(r==-1)&(d[:,1]==0)
  print(name,len(e),'navigation centres. Clear bearings in sampling',int(mask.sum()),'/',int((d[:,1]==0).sum()*len(e)))
  print('  camera height range',np.round(np.percentile(n[:,1]+.87,[0,100]),3), 'approx. pitch',np.round(np.degrees(np.arcsin(-(np.percentile(n[:,1]+.87,[0,100]))/240)),3))
  v=front.fan(np.arange(-180,180),[0])
  for key in ['move0','trigger_exit','trigger_prebridge','trigger_skeletons2','spawn_mug','camera_box','death_spawn']:
   if key not in a.p:continue
   p=a.p[key]
   at=n[np.argmin(np.linalg.norm((n-p)[:,::2],axis=1))]+[0,.87,0]
   _,k=front.rays(a.mesh()[0],at[None,:],v)
   opened=(k[0]<0)
   roll=np.r_[opened,opened]
   edges=np.diff(np.r_[False,roll,False].astype(int))
   starts=np.where(edges==1)[0];ends=np.where(edges==-1)[0]
   if len(starts):
    i=np.argmax(ends-starts)
    print(' ',key,at.round(2),'open width',min(360,int(ends[i]-starts[i])),'bearing',int((.5*(ends[i]+starts[i]))%360-180))
  for node in a.x.iter():
   if node.tag.lower()=='cameramove'and 'target'in node.attrib:
    key=node.attrib['target'];assert key in a.p,key
    print('  camera',key,a.p[key].round(2),'offset',node.attrib.get('offset','-'),'time',node.attrib.get('time','-'))
  print('  gate markers', [p.attrib.get('scene','-') for p in a.x.iter()if p.tag.lower()=='changescene'])
if __name__=="__main__":horizon()

