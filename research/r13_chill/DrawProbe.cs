// Standalone check with no GPU. Check the same method signatures in the
// native XNA API first, then verify the exact two draw ranges on a fake.
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FirstPersonMod.Research.Hands;
#if API
using Magicka.GameLogic.Entities.Items;
#else
internal class Item { public string Name; }
internal class ModelMeshPart { public int VertexStride=40, NumVertices=43, PrimitiveCount=48, StartIndex=0, BaseVertex=0; }
internal class Texture2D { public int Width=32, Height=64; public SurfaceFormat Format=SurfaceFormat.Dxt1; }
internal class BasicEffect
{
    internal Vector3 DiffuseColor=Vector3.One;
    internal int Commits;
    public void CommitChanges() { ++Commits; }
}
internal class EffectPass
{
    public int Open;
    public void Begin() { ++Open; }
    public void End() { --Open; }
}
internal class GraphicsDevice
{
    public BasicEffect effect;
    public bool inject;
    public int calls;
    public int[] counts = new int[48];
    public void DrawIndexedPrimitives(PrimitiveType t,int b,int first,int num,int index,int primitives)
    {
        if(t!=PrimitiveType.TriangleList || b!=0 || first!=0 || num!=43 || index%3!=0)
            throw new Exception("changed vertex declaration");
        ++calls;
        for(int i=index/3;i<index/3+primitives;i++){
            Vector3 expected = i>=28 ? Vector3.One : new Vector3(.60f,.78f,.86f);
            if(effect.DiffuseColor!=expected)throw new Exception("unexpected colour " + i);
            ++counts[i];
        }
        if(inject && calls==2)throw new InvalidOperationException("test");
    }
}
#endif
internal class DrawProbe
{
    private class Part
    {
        internal ModelMeshPart MeshPart;
        internal BasicEffect Effect;
    }
    private GraphicsDevice device;
    private static SwordCut cut;
    private static float ViewmodelFovRadians = MathHelper.ToRadians(72f);
    // METHODS
#if !API
    static void Check(bool ok,string why) { if(!ok) throw new Exception(why); }
    static void Main()
    {
        string id="weapon_blade_of_chill",mesh="Cylinder09";
        Texture2D t=new Texture2D();ModelMeshPart data=new ModelMeshPart();
        Check(IsChillEdge(id,mesh,data,t),"missing profile");
        foreach(string other in new string[]{null,"","weapon_blade_of_surt","staff_of_life","weapon_thunderblade","weapon_gungnr"})
        {
            Check(!IsChillEdge(other,mesh,data,t),"wrong item");
            if(other!="weapon_thunderblade") Check(BladeMotion(new Item{Name=other},0,.4f).Blade==SwordStroke.Sample(0,.4f).Blade,"pose changed");
        }
        Check(!IsChillEdge(id,"OtherMesh",data,t) && !IsChillEdge(id,mesh,data,null),"foreign mesh");
        t.Width=64;Check(!IsChillEdge(id,mesh,data,t),"width");t.Width=32;
        t.Format=SurfaceFormat.Dxt5;Check(!IsChillEdge(id,mesh,data,t),"format");t.Format=SurfaceFormat.Dxt1;
        data.PrimitiveCount=49;Check(!IsChillEdge(id,mesh,data,t),"indices");data.PrimitiveCount=48;
        data.VertexStride=32;Check(!IsChillEdge(id,mesh,data,t),"stride");data.VertexStride=40;
        Item ice=new Item{Name=id};
        foreach(SwordCut direction in Enum.GetValues(typeof(SwordCut))) {
            cut=direction;
            Check(BladeMotion(ice,0,.4f).Blade==SwordStroke.Chill(0,.4f,cut,ViewmodelFovRadians).Blade,"ready");
            Check(BladeMotion(ice,.4f,.4f).Blade==SwordStroke.Sample(.4f,.4f,cut).Blade,"contact");
            Check(BladeMotion(null,.4f,.4f).Blade==SwordStroke.Sample(.4f,.4f,cut).Blade,"null item");
        }
        foreach(bool exception in new bool[]{false,true}){
            DrawProbe probe=new DrawProbe(); BasicEffect effect=new BasicEffect();
            probe.device=new GraphicsDevice{effect=effect,inject=exception};
            Part p=new Part{MeshPart=data,Effect=effect}; EffectPass pass=new EffectPass();
            try { probe.DrawChill(p,pass); Check(!exception,"missing injected exception"); }
            catch(InvalidOperationException failure) { Check(exception && failure.Message=="test","unexpected failure"); }
            Check(probe.device.calls==2 && effect.Commits==1 && pass.Open==0 && effect.DiffuseColor==Vector3.One,"state restoration");
            foreach(int n in probe.device.counts) Check(n==1,"overlap");
        }
        Console.WriteLine("PASS Chill only, 28 tinted triangles + 20 original, draw state restored even on a failed submission");
    }
#endif
}
