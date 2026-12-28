using System;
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
            BiTreeRootNode ledge = (BiTreeRootNode)scene.Model.Trees[155];
            if (ledge.Visible && ledge.VertexStride == 60)
            {
                Matrix offset = Matrix.CreateTranslation(.006f,.006f,0);
                rock.Pieces.Add(new Surface(ledge,(BiTreeRootNode)scene.Model.Trees[2],new int[]{0,2},
                    offset,new BoundingBox(new Vector3(-91.5f,2.2f,13.6f),new Vector3(-62.8f,2.5f,37))));
                rock.Pieces.Add(new Surface(ledge,(BiTreeRootNode)scene.Model.Trees[5],new int[]{2,24},
                    offset,new BoundingBox(new Vector3(-122.7f,-17.8f,-45.3f),new Vector3(-62.8f,14.7f,37.3f))));
            }

  return rock.Pieces;
 }
            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box, bool nativeLight)
            {
                bounds = box;
                root = source;
                ranges = spans;
                RenderDeferredEffect effect = source.Effect as RenderDeferredEffect;
                if (effect == null || effect.DiffuseTexture0 == null || !source.Visible)
                    throw new InvalidDataException("Missing native surface material");
                material.FetchFromEffect(effect);
                material.WorldTransform = transform;
                if (nativeLight) return;
                material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,
                    Math.Min(RuntimeHooks.EnclosureEmissive, .075f));
            }
            private readonly bool originalWinding;
            internal Surface(BiTreeRootNode untextured, BiTreeRootNode adjacent, int[] spans,
                Matrix transform, BoundingBox box) : this(adjacent,spans,transform,box,true)
            {
                root = untextured;
                originalWinding = true;
                material.VertexColorEnabled = false;
                material.DiffuseColor0 *= .565f;
                material.DiffuseColor1 *= .565f;
            }
            private bool backOnly;
            internal Surface BackFaces()
            {
                backOnly = true;
                return this;
            }
            private void DrawRanges(RenderDeferredEffect effect, bool depth)
            {
                GraphicsDevice device = effect.GraphicsDevice;
                CullMode cull = device.RenderState.CullMode;
                int stencil = device.RenderState.ReferenceStencil;
                try
                {
                    if (depth) material.AssignOpacityToEffect(effect);
                    else
                    {
                        material.AssignToEffect(effect);
                        device.RenderState.ReferenceStencil = 1;
                    }
                    effect.SwayEnabled = false;
                    effect.CommitChanges();
                    // A reflection reverses winding. Limit this change to these
                    // draws, including the matching depth prepass.
                    if (!originalWinding)
                        device.RenderState.CullMode = backOnly ? CullMode.CullClockwiseFace : CullMode.None;
                    for (int i=0; i<ranges.Length; i+=2)
                        device.DrawIndexedPrimitives(PrimitiveType.TriangleList,0,0,
                            Vertices.SizeInBytes / VertexStride,3*ranges[i],ranges[i+1]);
                }
                finally
                {
                    device.RenderState.CullMode = cull;
                    device.RenderState.ReferenceStencil = stencil;
                }
            }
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
