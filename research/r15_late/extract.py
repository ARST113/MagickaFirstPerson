from data import *
import struct,os,io,sys,subprocess
from PIL import Image
indoor=[s for s in scenes if s.startswith('ru_') and s!='ru_s5']
swamps=scenes[8:]+scenes[:8]
def compile():
 path=here.parents[1]/'rebuild_all/enclosures/auto_eye_clearance_preflight/SourceXnb.cs'
 src=path.read_text(encoding='utf-8-sig')
 src=src.replace('public byte[] indexBytes;', '''public byte[] indexBytes, rawVertices;
    public int uv0=-1,uv1=-1,tint=-1;
    public float[] d0=new float[8],d1=new float[8];
    public void ReadUV(BinaryWriter b) {
        b.Write(id);b.Write(primitiveCount); b.Write(uv0); b.Write(uv1); b.Write(tint);
        b.Write((float)alpha); b.Write(vertexColor); b.Write(alphaMask0); b.Write(alphaMask1);
        b.Write(secondLayer);b.Write(alphaDisabled0);b.Write(alphaDisabled1);b.Write(additive);
        foreach (float f in d0)b.Write(f);foreach (float f in d1)b.Write(f);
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
 for i in [0,1]:
  src=src.replace(f"Floats(r,8);m.diffuse{i}=",f"for(int k=0;k<8;k++)m.d{i}[k]=r.ReadSingle();m.diffuse{i}=")
 (here/'Reader.cs').write_text(src,encoding='utf-8-sig')
 dec=(here.parent/'r8_native_collision_all/r8_fail3_decode_20261124/SequentialLevelModelDecoder.cs').read_text(encoding='utf-8-sig')
 dec=dec.replace("internal static class SequentialLevelModelDecoder","internal static partial class SequentialLevelModelDecoder")
 dec=dec.replace('if (i == 0) Require(time == 0.0f, field + " first authored keyframe is not time zero");','if (i == 0 && time != 0f) Console.WriteLine(field+" "+name+" first authored keyframe at "+time);')
 (here/'Decoder.cs').write_text(dec,encoding='utf-8-sig')
 survey=(here.parent/'r13_hills/Survey.cs').read_text(encoding='utf-8-sig')
 survey=survey.replace('ReadLiquids(name,waters,output);','')
 key='ReadLights(name,lights);'
 survey=survey.replace(key,'''using(BinaryWriter writer=new BinaryWriter(File.Create(Path.Combine(output,name+".bin")))){
                 writer.Write(level.roots.Count);
                 foreach(NativeRoot m in level.roots) {
                    m.ReadUV(writer);
                    if (name=="ru_s4" && m.id==6) {
                        Require(m.index16 && m.indexStart==0 && m.primitiveCount==92,"unexpected mask");
                        File.WriteAllBytes(Path.Combine(output,"maskIndex.bin"),m.indexBytes);
                        File.WriteAllBytes(Path.Combine(output,"maskVertices.bin"),m.rawVertices);
                    }
                 }
                 foreach(Mesh m in Current.Meshes){
                    if(!m.Present)continue;
                    R.BaseStream.Position=m.Offset+1;
                    Require(SevenReader(R)==ListReader,"collision type");
                    writer.Write(m.Slot);
                    int n=R.ReadInt32();
                    Require(n==m.VertexCount,"collision vertices");writer.Write(n);
                    writer.Write(R.ReadBytes(n*12));
                    n=R.ReadInt32();Require(n==m.TriangleCount,"collision triangles");writer.Write(n);
                    writer.Write(R.ReadBytes(n*12));
                 }
                 writer.Write(-1);
            }
            '''+key)
 survey=survey.replace("ReadLights(name,lights);","ReadLights(name,lights);")
 survey=survey.replace('if(name!="hl_s2")WaterEdges(output,name,ib,vb,weight,stride,tris,data);','''using(BinaryWriter writer=new BinaryWriter(File.Create(Path.Combine(output,name+"-water-"+liquid.Offset+".bin")))){
              for(int i=0;i<3*tris;i++){
                  int v=Index(ib,i,"liquid");
                  int p=v*stride+decl.Position;
                  writer.Write(vb.Data,p,12);
              }
            }''')
 (here/'Survey.cs').write_text(survey,encoding='utf-8-sig')
 cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
 subprocess.run([cc,'/nologo','/platform:x86','/optimize','/main:HillsProgram','/reference:System.Drawing.dll','/out:Dump.exe','Reader.cs','Decoder.cs','Survey.cs',here.parent/'r13_hills/RimColour.cs'],check=True,cwd=here)
 (here/'Dump.exe.config').write_text('<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>',encoding='ascii')
 subprocess.run([here/'Dump.exe',here]+[levels/('Ruins'if i.startswith('ru_')else'Niflheim')/(i+'.xnb') for i in swamps],check=True,cwd=here)
def read(name):
 s=io.BytesIO((here/(name+'.bin')).read_bytes())
 def integer():return struct.unpack('<i',s.read(4))[0]
 count=integer();m={};uv={};f={}
 for q in range(count):
  k,count,uv0,uv1,tint,alpha,vc,am0,am1,layer,a0,a1,add=struct.unpack('<5if7?',s.read(31))
  diffuse=np.frombuffer(s.read(64),dtype='<f4').reshape(2,8)
  m[k]=(uv0,uv1,tint,alpha,vc,am0,am1,layer,a0,a1,add,diffuse)
  uv[k]=np.frombuffer(s.read(count*96),dtype='<f4').reshape(-1,3,8)
 while True:
  slot=integer()
  if slot<0:break
  v=np.frombuffer(s.read(integer()*12),dtype='<f4').reshape(-1,3)
  i=np.frombuffer(s.read(integer()*12),dtype='<i4').reshape(-1,3)
  f[slot]=v[i].astype(float)
 assert not s.read()
 return m,uv,f
if __name__=="__main__":
 compile()
 for name in swamps:
  m,u,f=read(name)
  print(name,len(m),{k:len(v)for k,v in f.items()})

