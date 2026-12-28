from data import *
import subprocess,os
def buildray():
 orig=here.parents[1]/'rebuild_all/enclosures/manual_review_mi_s3_rock/SourceRockBVH.cs'
 src=orig.read_text(encoding='utf-8-sig')
 # Read-only reuse of the project's double-precision triangle BVH in a pipe.
 # Internal branch depth capped at ceil(log2(triangles)). Use a bounded stack.
 src='using System; using System.Collections.Generic; using System.IO; class Ray {\n'+src[src.index('    struct Vec {'):src.index('    static CultureInfo ci=')].replace('new int[Nodes.Count]','new int[48]')
 src=src.replace('if(Math.Abs(det)<1e-12)','if(det>=-1e-12)')
 src+="""
 static Vec V(BinaryReader r){return new Vec(r.ReadDouble(),r.ReadDouble(),r.ReadDouble());}
 static void Main(){
  BinaryReader r=new BinaryReader(Console.OpenStandardInput());
  BinaryWriter w=new BinaryWriter(new BufferedStream(Console.OpenStandardOutput(),65536));
  int n=r.ReadInt32(),m=r.ReadInt32(),k=r.ReadInt32();
  List<Tri> ts=new List<Tri>(n);
  for(int i=0;i<n;i++)ts.Add(new Tri(V(r),V(r),V(r),0,i));
  BVH b=new BVH(ts);
  if(k<0){
   Vec[] p=new Vec[m]; for(int i=0;i<m;i++)p[i]=V(r);
   for(int i=0;i<m;i++){
    Vec d=V(r);
    Hit h=b.First(p[i],d,375);
    w.Write((float)h.T);w.Write(h.Index);
   }
   w.Flush();return;
  }
  Vec[] eyes=new Vec[m],ds=new Vec[k];
  for(int i=0;i<m;i++)eyes[i]=V(r);
  for(int i=0;i<k;i++)ds[i]=V(r);
  foreach(Vec eye in eyes)foreach(Vec d in ds){
   Hit h=b.First(eye,d,375);
   w.Write((float)h.T);w.Write(h.Index);
  }
  w.Flush();
 }
}
"""
 (here/'Front.cs').write_text(src)
 cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
 subprocess.run([cc,'/nologo','/optimize','/out:'+str(here/'Front.exe'),here/'Front.cs'],check=True)
def rays(t,eyes,ds):
 t,eyes,ds=[np.asarray(z,np.float64)for z in [t,eyes,ds]]
 assert t.shape[1:]==(3,3) and len(eyes.shape)==2 and len(ds.shape)==2
 if not (here/'Front.exe').exists():buildray()
 send=np.array([len(t),len(eyes),len(ds)],'i4').tobytes()+t.tobytes()+eyes.tobytes()+ds.tobytes()
 out=subprocess.run([here/'Front.exe'],input=send,stdout=subprocess.PIPE,check=True)
 u=np.frombuffer(out.stdout,dtype=[('d','f4'),('f','i4')]).reshape(len(eyes),len(ds))
 return u['d'],u['f']
def segments(t,eyes,ds):
 t,eyes,ds=[np.asarray(z,np.float64)for z in [t,eyes,ds]]
 assert t.shape[1:]==(3,3) and eyes.shape==ds.shape and len(ds.shape)==2
 if not (here/'Front.exe').exists():buildray()
 send=np.array([len(t),len(eyes),-1],'i4').tobytes()+t.tobytes()+eyes.tobytes()+ds.tobytes()
 out=subprocess.run([here/'Front.exe'],input=send,stdout=subprocess.PIPE,check=True)
 u=np.frombuffer(out.stdout,dtype=[('d','f4'),('f','i4')])
 return u['d'],u['f']
def fan(yaw,pitch):
 u,v=np.radians(np.meshgrid(yaw,pitch))
 return np.stack((np.sin(u)*np.cos(v),np.sin(v),np.cos(u)*np.cos(v)),axis=2).reshape(-1,3)
def rough(name):
 tris,nav,pts,roots,tree,digest=model(name)
 t=np.concatenate(list(static(tris,roots).values()))
 o=nav.mean(1)+[0,.64,0]
 angles=[-15,0,15,30,45,65,88]
 ds=fan(np.arange(0,359,9),angles)
 h,j=rays(t,o,ds)
 misses=(j<0).reshape(len(o),len(angles),-1)
 print(name,'miss % at -15,0,15,30,45,65,88', np.round(100*misses.mean((0,2)),2))
 with open(here/(name+'-vis.txt'),'w')as fw:
  for i,q in enumerate(o):
   vals=misses[i,1]
   if vals.any():
    print(i,*np.round(q,2),round(vals.mean(),3),' '.join(str(c)for c in np.flatnonzero(vals)*9),file=fw)
if __name__=='__main__':
 buildray()
 for name in scenes:rough(name)

