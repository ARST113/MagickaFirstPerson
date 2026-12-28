from place import *
import struct,os,io,sys,subprocess
from PIL import Image
def compile():
 path=here.parents[1]/'rebuild_all/enclosures/auto_eye_clearance_preflight/SourceXnb.cs'
 src=path.read_text(encoding='utf-8-sig')
 src=src.replace('public byte[] indexBytes;', '''public byte[] indexBytes, rawVertices;
    public int uv0=-1,uv1=-1,tint=-1;
    public void ReadUV(BinaryWriter b) {
        b.Write(primitiveCount); b.Write(uv0); b.Write(uv1); b.Write(tint);
        b.Write((float)alpha); b.Write(vertexColor); b.Write(alphaMask0); b.Write(alphaMask1);
        for(int i=0;i<primitiveCount;i++)for(int j=0;j<3;j++){
            int at=Index(i,j)*stride;
            foreach(int k in new int[]{uv0,uv1}) {
                b.Write(k<0?0:BitConverter.ToSingle(rawVertices,at+k));
                b.Write(k<0?0:BitConverter.ToSingle(rawVertices,at+k+4));
            }
            for(int m=0;m<4;m++)b.Write(tint<0?1f:BitConverter.ToSingle(rawVertices,at+tint+4*m));
        }
    }''')
 src=src.replace('if(stream==0&&usage==0&&usageIndex==0', '''if(stream==0&&usage==5&&format==1) {
                if(usageIndex==0)m.uv0=offset;
                if(usageIndex==1)m.uv1=offset;
            }
            if(stream==0&&usage==10&&format==3)m.tint=offset;
            if(stream==0&&usage==0&&usageIndex==0''')
 src=src.replace('m.positions=new SVec[m.vertexCount];','m.rawVertices=vertices;m.positions=new SVec[m.vertexCount];')
 anchor='OriginalLevel level=new OriginalLevel {sha256=actual,'
 src=src.replace(anchor, '''if(xnb.Contains("Textures")) {
            using(var src=new BinaryReader(new MemoryStream(expanded))) {
                int n=Seven(src); for(int i=0;i<n;i++){src.ReadString();src.ReadInt32();}
                Seven(src);Seven(src);
                int type=src.ReadInt32(),w=src.ReadInt32(),h=src.ReadInt32(),levels=src.ReadInt32();
                var bytes=src.ReadBytes(src.ReadInt32());
                ColorInspect.stream.Write(type);ColorInspect.stream.Write(w);ColorInspect.stream.Write(h);
                ColorInspect.stream.Write(bytes.Length);ColorInspect.stream.Write(bytes);
            }
            return null;
        }
        '''+anchor)
 src+='''
internal static class ColorInspect {
    public static BinaryWriter stream;
    public static void Main(string[] args) {
        string p=args[0];
        using(stream=new BinaryWriter(new BufferedStream(Console.OpenStandardOutput(),65536))){
            OriginalLevel level=SourceXnb.Load(p,SourceXnb.FileSHA(p));
            for(int i=1;i<args.Length;i++)level.roots[Int32.Parse(args[i])].ReadUV(stream);
        }
    }
}
'''
 (here/'ColorSource.cs').write_text(src,encoding='utf-8-sig')
 cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 subprocess.run([cc,'/nologo','/platform:x86','/optimize','/reference:'+str(xna),'/out:'+str(here/'Color.exe'),here/'ColorSource.cs'],check=True)
 (here/'Color.exe.config').write_text('<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>',encoding='ascii')
@lru_cache(maxsize=42)
def texture(path):
 s=io.BytesIO(subprocess.check_output([here/'Color.exe',str(path)]))
 k,w,h,n=struct.unpack('<4i',s.read(16))
 data=s.read(n)
 if '--debug'in sys.argv:print(path.name,k,w,h,n)
 if n==w*h//2:img=Image.frombytes("RGBA",(w,h),data,"bcn",(1,"DXT1"))
 elif n==w*h:img=Image.frombytes("RGBA",(w,h),data,"bcn",(3,"DXT5"))
 elif n==w*h*4:img=Image.frombytes("RGBA",(w,h),data,"raw","BGRA")
 else:raise ValueError((k,w,h,n))
 return np.asarray(img,dtype=float)
def inspect(a,ids):
 root=levels/'Ruins'
 src=io.BytesIO(subprocess.check_output([here/'Color.exe',root/(a.name+'.xnb')]+list(map(str,ids))))
 rec={}
 for k in ids:
  count,u,v,t,alpha,col,mask1,mask2=struct.unpack('<4if???',src.read(23))
  arr=np.frombuffer(src.read(count*3*32),dtype=[('u','<f4',(2,2)),('c','f4',(4,))]).reshape(count,3)
  if '--debug'in sys.argv:print(a.name,k,'uv',u,v,t,'alpha',alpha,col,mask1,mask2)
  assert u==a.r[k]['uv0_offset']
  assert len(arr)==len(a.t[k])
  textures=[texture(root/(i['xnb_ref']+'.xnb')) for i in a.r[k]['texture_refs'] if i['role'].startswith('diffuse')and i['xnb_ref']]
  rec[k]=arr,textures,mask1,mask2,v>=0
 return rec
def luminance(a,k,faces,n,rec):
 ar,images,mask1,mask2,hasuv1=rec[k]
 w=np.random.default_rng(59186).dirichlet(np.ones(3),size=n)
 points=ar[faces]
 c=w@points['c']
 out=[]
 for layer,image in enumerate(images):
  u=w@points['u'][:,:,layer if hasuv1 else 0,:]
  x,y=((u%1)*image.shape[1::-1]).astype(int).transpose(2,0,1)
  color=image[y,x]
  out.append(color[:,:,:3]@[.2126,.7152,.0722])
 return np.stack(out),c
def scan(a):
 source={k:set()for k,r,m,t in a.pieces}
 for k,r,m,t in a.pieces:
  for i,j in r: source[k].update(range(i,j))
 rec=inspect(a,list(source))
 for (k,i),m in a.sources.items():
  values,c=luminance(a,k,[i,i+1],1024,rec)
  print(a.name,k,i,'rgb luma',values.mean((1,2)).round(1),'dark %',(100*(values<12).mean((1,2))).round(1),'tint',c.mean((0,1)).round(3))
 for k,faces in source.items():
  ids=sorted(faces)
  values,c=luminance(a,k,ids,64,rec)
  dark=np.max(values.mean(2),0)<12.
  if dark.any():print('  dark faces both layers',k,np.array(ids)[dark][:9])
 if a.name=='ru_s4':
  for k,i in [(0,702),(0,708),(0,696)]:
   v,c=luminance(a,k,[i,i+1],1024,rec)
   print('  old corridor',i,v.mean((1,2)).round(1),c.mean((0,1)).round(3))
if __name__=='__main__':
 compile()
 for f in forms:scan(f())

