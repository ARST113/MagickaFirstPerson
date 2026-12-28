from pathlib import Path
import subprocess,os
here=Path(__file__).parent.resolve()
def pick(t,a,b):return t[t.index(a):t.index(b,t.index(a))]
def verify():
 src=(here/'Pine.cs').read_text(encoding="utf-8-sig")
 s="""using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
class VertexBuffer{ public int SizeInBytes=1475*44; }
class State { public CullMode CullMode; public int ReferenceStencil; }
class GraphicsDevice{
 public State RenderState=new State();
 public int calls,stop;
 public CullMode expected;
 public int stencil;
 public void DrawIndexedPrimitives(PrimitiveType shape,int a,int b,int count,int start,int length){
  ++calls;
  if(RenderState.CullMode!=expected || RenderState.ReferenceStencil!=stencil)throw new Exception("state leak");
  if(shape!=PrimitiveType.TriangleList||count!=1475||start!=(calls==1?3*330:3*360)||length!=(calls==1?4:232))throw new Exception("wrong geometry");
  if(calls==stop)throw new ApplicationException();
 }
}
class RenderDeferredEffect{
 public GraphicsDevice GraphicsDevice=new GraphicsDevice();
 public bool SwayEnabled;public int assignment;
 public void CommitChanges(){if(SwayEnabled||assignment==0)throw new Exception("invalid material");}
}
class Material{
 public void AssignOpacityToEffect(RenderDeferredEffect e){e.assignment=1;}
 public void AssignToEffect(RenderDeferredEffect e){e.assignment=2;}
}
class BiTreeRootNode{public bool Visible=true;public float Sway;}
class SpriteModel{ public object[] Trees=new object[20];}
class Scene{ public SpriteModel Model=new SpriteModel();}
class Surface{
 int[] ranges;
 Material material=new Material();
 VertexBuffer Vertices=new VertexBuffer();int VertexStride=44;
 public Surface(BiTreeRootNode tree,int[] spans,Matrix world,BoundingBox bounds,bool native){
  if(!world.Equals(Matrix.Identity)||!native)throw new Exception("wrong position");
  ranges=spans;
 }
 static Surface Create(Scene scene){
  Surface alcovePine=null;
"""
 s+=pick(src,"            BiTreeRootNode pine =","\n        }")+"\n  return alcovePine;\n }\n"
 s+=pick(src,"            private bool backOnly;","            internal Surface WithoutVertexTint()")
 s+=pick(src,"            private void DrawRanges(","\n        }\n    }")
 s+="""
 public static void Main(){
  if((int)CullMode.CullCounterClockwiseFace!=3||(int)CullMode.CullClockwiseFace!=2)throw new Exception("XNA winding enum differs");
  Scene scene=new Scene();BiTreeRootNode node=new BiTreeRootNode();scene.Model.Trees[19]=node;
  node.Sway=1;if(Create(scene)!=null)throw new Exception("moving target");node.Sway=0;
  node.Visible=false;if(Create(scene)!=null)throw new Exception("hidden target");node.Visible=true;
  Surface reverse=Create(scene);Surface drape=Create(scene);drape.backOnly=false;
  int trials=0;
  foreach(Surface part in new[]{reverse,drape})
  foreach(CullMode mode in new[]{CullMode.None,CullMode.CullClockwiseFace,CullMode.CullCounterClockwiseFace})
  foreach(bool depth in new[]{true,false})
  foreach(int stop in new int[]{0,1,2}){
    RenderDeferredEffect effect=new RenderDeferredEffect();effect.SwayEnabled=true;
    GraphicsDevice gpu=effect.GraphicsDevice;
    gpu.stop=stop;
    gpu.RenderState.CullMode=mode;gpu.RenderState.ReferenceStencil=93;
    gpu.expected=part==reverse?CullMode.CullClockwiseFace:CullMode.None;
    gpu.stencil=depth?93:1;
    try{part.DrawRanges(effect,depth);if(stop!=0)throw new Exception("draw count");}
    catch(ApplicationException){if(stop==0)throw;}
    if(gpu.RenderState.CullMode!=mode||gpu.RenderState.ReferenceStencil!=93||effect.assignment!=(depth?1:2))throw new Exception("state restoration");
    ++trials;
  }
  Console.WriteLine("Passed {0} material/depth, winding, exception and state restoration cases. Hidden and animated models skipped.",trials);
 }
}
"""
 (here/'PineTest.cs').write_text(s,encoding="utf-8-sig")
 compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 subprocess.run([compiler,'/nologo','/platform:x86','/nowarn:0649,0162','/reference:'+str(xna),'/out:PineTest.exe','PineTest.cs'],check=True,cwd=here)
 (here/'PineTest.exe.config').write_text('<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>',encoding='ascii')
 subprocess.run([here/'PineTest.exe'],check=True,cwd=here)
if __name__=="__main__":verify()

