from verify import *
import difflib
import harness
src=(here/'Marsh.cs').read_text(encoding="utf-8-sig")
key='''new Vector3(-12.1127f,9.7786f,-43.8121f),
                new Vector3(7.8961f,0,0),new Vector3(0,3.5853f,0))'''
val='''new Vector3(-12.1125f,9.7787f,-43.812146f),
                new Vector3(7.8957f,0,0),new Vector3(0,3.58503f,.000256f))'''
assert src.count(key)==1
candidate=src.replace(key,val)
(here/'MarshSeam.cs').write_bytes(candidate.encode('utf-8'))
generator=(here/'harness.py').read_text(encoding='utf-8')
generator=generator.replace("'After' if candidate","'Seam' if candidate").replace("'Marsh.cs'if candidate","'MarshSeam.cs'if candidate")
env={"__name__":"seam_harness"}
exec(generator,env)
env['build']()
old,new,ref=map(rows,('Before.txt','Seam.txt','matricesCandidate.txt'))
a=Scene("sw_s3")
proofs(a,old[a.name],new[a.name],ref[a.name])
e,d,h,r,j,s=a.data()
q0=e[np.argmin(np.linalg.norm(e-[16.95,1.95,-25.8],axis=1))]
ds=front.fan(np.arange(-8.04,-7.96,.00025),[6.9,7,7.1])
for group0 in [rows("After.txt")[a.name],new[a.name]]:
 blocks=[]
 for row in group0:
  k,start,n=map(int,row[:3])
  blocks.append((k,start,n,a.t[k][start:start+n]@row[3:12].reshape(3,3)+row[12:15]))
 a.blocks=blocks
 hf,rf,jf=cast(*a.mesh(),q0[None,:],ds)
 print("narrow probe",len(ds),"rays, open",int((rf==-1).sum()))
assert (rf!=-1).all()
path='FirstPersonMod/src/CastleMarsh.cs'
diff='diff --git a/'+path+' b/'+path+'\n'+''.join(difflib.unified_diff(src.splitlines(1),candidate.splitlines(1),'a/'+path,'b/'+path))
(here/'Seam.diff').write_bytes(diff.encode("utf-8"))

