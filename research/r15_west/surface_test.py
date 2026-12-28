from pathlib import Path
import subprocess,os
here=Path(__file__).parent.resolve()
def pick(t,a,b):return t[t.index(a):t.index(b,t.index(a))]
def verify():
 src=(here/'Ledge.cs').read_text(encoding="utf-8-sig")
 s="""using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
class VertexBuffer{ public int SizeInBytes=48*60; }
class State { public CullMode CullMode; public int ReferenceStencil; }
class GraphicsDevice{
 public State RenderState=new State();
 public int calls,stop,first,len;
 public CullMode expected;
 public int stencil;
 public void DrawIndexedPrimitives(PrimitiveType shape,int a,int b,int count,int start,int length){
  ++calls;
  if(RenderState.CullMode!=expected || RenderState.ReferenceStencil!=stencil)throw new Exception("state leak");
  if(shape!=PrimitiveType.TriangleList||count!=48||start!=first||length!=len)throw new Exception("wrong geometry");
  if(calls==stop)throw new ApplicationException();
 }
}
class RenderDeferredEffect{
 public GraphicsDevice GraphicsDevice=new GraphicsDevice();
 public bool SwayEnabled;public int assignment;
 public object DiffuseTexture0=new object(); public Vector3 one=new Vector3(.9f,.8f,.7f); public Vector3 two=new Vector3(.4f,.5f,.6f);
 public void CommitChanges(){if(SwayEnabled||assignment==0)throw new Exception("invalid material");}
}
struct RenderDeferredMaterial{
 public Vector3 DiffuseColor0,DiffuseColor1;
 public Matrix WorldTransform;
 public bool VertexColorEnabled;
 public object DiffuseTexture0;
 public float EmissiveAmount0;
 public void FetchFromEffect(RenderDeferredEffect e){
  DiffuseTexture0=e.DiffuseTexture0;
  DiffuseColor0=e.one;DiffuseColor1=e.two;VertexColorEnabled=true;EmissiveAmount0=.01f;
 }
 public void AssignOpacityToEffect(RenderDeferredEffect e){e.assignment=1;}
 public void AssignToEffect(RenderDeferredEffect e){e.assignment=2;}
}
class BiTreeRootNode{public bool Visible=true;public int VertexStride=60;public VertexBuffer VertexBuffer=new VertexBuffer(); public object Effect=new RenderDeferredEffect();}
class SpriteModel{ public object[] Trees=new object[160];}
class Scene{ public SpriteModel Model=new SpriteModel();}
class RuntimeHooks{public static float EnclosureEmissive=.075f;}
class Enclosure{ public List<Surface> Pieces=new List<Surface>();}
class Surface{
 private readonly BiTreeRootNode root;
 private readonly int[] ranges;
 private RenderDeferredMaterial material;
 private readonly BoundingBox bounds;
 public VertexBuffer Vertices {get{return root.VertexBuffer;}}
 public int VertexStride {get{return root.VertexStride;}}
 static List<Surface> Create(Scene scene){
  Enclosure rock=new Enclosure();
"""
 s+=pick(src,"            BiTreeRootNode ledge =","            // Run the two rails")+"\n  return rock.Pieces;\n }\n"
 s+=pick(src,"            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box, bool nativeLight)","            internal Surface WithoutVertexTint()")
 s+=pick(src,"            private void DrawRanges(","\n        }\n    }")
 s+="""
 public static void Main(){
  Scene scene=new Scene();
  BiTreeRootNode node=new BiTreeRootNode();scene.Model.Trees[155]=node;node.Effect=null;
  BiTreeRootNode d0=new BiTreeRootNode(),d1=new BiTreeRootNode();scene.Model.Trees[2]=d0;scene.Model.Trees[5]=d1;
  node.Visible=false;if(Create(scene).Count!=0)throw new Exception("hidden target");node.Visible=true;
  node.VertexStride=44;if(Create(scene).Count!=0)throw new Exception("stride");node.VertexStride=60;
  d0.Visible=false;try{Create(scene);throw new Exception("missing material");}catch(InvalidDataException){}d0.Visible=true;
  List<Surface> p=Create(scene);if(p.Count!=2)throw new Exception("surface count");
  for(int i=0;i<2;++i){
   RenderDeferredEffect e=(RenderDeferredEffect)(i==0?d0:d1).Effect;
   RenderDeferredMaterial m=p[i].material;
   if(p[i].root!=node || !p[i].originalWinding || p[i].ranges[0]!=(i==0?0:2) || p[i].ranges[1]!=(i==0?2:24))throw new Exception("surface mismatch");
   if(m.VertexColorEnabled || m.DiffuseTexture0!=e.DiffuseTexture0 || m.DiffuseColor0!=e.one*.565f || m.DiffuseColor1!=e.two*.565f || m.EmissiveAmount0!=.01f || m.WorldTransform!=Matrix.CreateTranslation(.006f,.006f,0))throw new Exception("material mismatch");
   if(e.one!=new Vector3(.9f,.8f,.7f)||e.two!=new Vector3(.4f,.5f,.6f))throw new Exception("donor altered");
  }
  Surface reverse=new Surface(d0,new int[]{4,1},Matrix.Identity,new BoundingBox(),true).BackFaces();
  Surface drape=new Surface(d1,new int[]{5,6},Matrix.Identity,new BoundingBox(),false);
  if(!drape.material.VertexColorEnabled || drape.material.EmissiveAmount0!=.075f)throw new Exception("drape tint");
  int trials=0;
  foreach(Surface part in new[]{p[0],p[1],reverse,drape})
  foreach(CullMode mode in new[]{CullMode.None,CullMode.CullClockwiseFace,CullMode.CullCounterClockwiseFace})
  foreach(bool depth in new[]{true,false})
  foreach(int stop in new int[]{0,1}){
    RenderDeferredEffect effect=new RenderDeferredEffect();effect.SwayEnabled=true;
    GraphicsDevice gpu=effect.GraphicsDevice;
    gpu.stop=stop;
    gpu.first=part.ranges[0]*3;gpu.len=part.ranges[1];
    gpu.RenderState.CullMode=mode;gpu.RenderState.ReferenceStencil=93;
    gpu.expected=part==reverse?CullMode.CullClockwiseFace:(part==drape?CullMode.None:mode);
    gpu.stencil=depth?93:1;
    try{part.DrawRanges(effect,depth);if(stop!=0)throw new Exception("no exception");}
    catch(ApplicationException){if(stop==0)throw;}
    if(gpu.calls!=1 || gpu.RenderState.CullMode!=mode||gpu.RenderState.ReferenceStencil!=93||effect.assignment!=(depth?1:2))throw new Exception("state restoration");
    ++trials;
  }
  Console.WriteLine("Passed {0} material/depth, winding, exception and cull/stencil restoration cases. Distinct donor textures and native ranges confirmed.",trials);
 }
}
"""
 (here/'LedgeTest.cs').write_text(s,encoding="utf-8-sig")
 compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 subprocess.run([compiler,'/nologo','/platform:x86','/nowarn:0649,0162,0414','/reference:'+str(xna),'/out:LedgeTest.exe','LedgeTest.cs'],check=True,cwd=here)
 (here/'LedgeTest.exe.config').write_text('<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>',encoding='ascii')
 subprocess.run([here/'LedgeTest.exe'],check=True,cwd=here)
if __name__=="__main__":verify()

