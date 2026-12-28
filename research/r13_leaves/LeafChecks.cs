// The verification script substitutes the new methods verbatim from an isolated
// copy of the patched source. API only compiles them against XNA 3.1. The
// runtime check below uses no real graphics device, game or window.
using System;
using Microsoft.Xna.Framework.Graphics;
#if API
using PolygonHead.Effects;
#else
internal class Texture2D {
    internal int Width=64, Height=128;
    internal SurfaceFormat Format=SurfaceFormat.Dxt5;
}
internal class RenderDeferredEffect {
    internal Texture2D DiffuseTexture0=new Texture2D(), DiffuseTexture1;
    internal bool DiffuseTexture0AlphaDisabled;
}
internal class RenderState {
    internal bool AlphaTestEnable;
    internal int ReferenceAlpha;
    internal CompareFunction AlphaFunction;
}
internal class ModelMeshPart {
    internal int BaseVertex=21, NumVertices=399, StartIndex=3, PrimitiveCount=211;
}
internal class GraphicsDevice {
    internal RenderState RenderState=new RenderState();
    internal bool Throw, Test;
    internal int Draws, Reference;
    internal CompareFunction Function;
    internal void DrawIndexedPrimitives(PrimitiveType mode, int first, int low, int count, int start, int triangles) {
        if(mode!=PrimitiveType.TriangleList || first!=21 || low!=0 || count!=399 || start!=3 || triangles!=211)
            throw new Exception("geometry changed");
        Draws++;
        Test=RenderState.AlphaTestEnable;
        Reference=RenderState.ReferenceAlpha;
        Function=RenderState.AlphaFunction;
        if (Throw) throw new InvalidOperationException("expected draw failure");
    }
}
#endif

internal class LeafChecks {
    private readonly GraphicsDevice device;
    internal LeafChecks(GraphicsDevice d) {device=d;}
    private sealed class Part {
        internal readonly ModelMeshPart MeshPart;
        internal readonly bool LeafCutout;
        internal Part(ModelMeshPart m, bool cutout) {MeshPart=m; LeafCutout=cutout;}
    }

    /*CHECKED_METHODS*/

#if !API
    static void Check(bool success, string failure) {
        if(!success) throw new Exception(failure);
    }
    static void Main() {
        string id="staff_of_life";
        RenderDeferredEffect effect=new RenderDeferredEffect();
        Check(NeedsLeafCutout(id, effect) && NeedsLeafCutout(id.ToUpperInvariant(),effect), "profile rejected");
        foreach (string other in new string[] {null,"","staff_basic","weapon_blade_of_surt","weapon_epicswordofdestruction","staff_of_life2"})
            Check(!NeedsLeafCutout(other,effect),"wrong item");
        effect.DiffuseTexture0AlphaDisabled=true;
        Check(!NeedsLeafCutout(id,effect),"disabled alpha");
        effect.DiffuseTexture0AlphaDisabled=false;
        effect.DiffuseTexture1=new Texture2D();
        Check(!NeedsLeafCutout(id,effect),"second layer");
        effect.DiffuseTexture1=null;
        effect.DiffuseTexture0.Format=SurfaceFormat.Dxt1;
        Check(!NeedsLeafCutout(id,effect),"wrong format");
        effect.DiffuseTexture0.Format=SurfaceFormat.Dxt5;
        effect.DiffuseTexture0.Width=128;
        Check(!NeedsLeafCutout(id,effect),"wrong width");
        effect.DiffuseTexture0.Width=64;
        effect.DiffuseTexture0.Height=256;
        Check(!NeedsLeafCutout(id,effect),"wrong height");
        effect.DiffuseTexture0=null;
        Check(!NeedsLeafCutout(id,effect),"missing texture");
        GraphicsDevice d=new GraphicsDevice();
        LeafChecks h=new LeafChecks(d);
        bool[] both=new bool[] {false,true};
        float[] fades=new float[] {1f,.8f,.501f,.5f,.2f,.1f,.01f,0f};
        foreach (bool previous in both)
        foreach (float fade in fades)
        foreach (bool fail in both)
        for (int pass=0; pass<2; ++pass)
        foreach (bool leaf in new bool[] {true,false}) {
            RenderState state=d.RenderState;
            state.AlphaTestEnable=previous;
            state.AlphaFunction=CompareFunction.LessEqual;
            state.ReferenceAlpha=185;
            int before=d.Draws;
            bool failed=false;
            d.Throw=fail;
            try { h.DrawPart(new Part(new ModelMeshPart(),leaf),fade); }
            catch(InvalidOperationException) { failed=true; }
            Check(d.Draws==before+1 && failed==fail,"draw failure handling");
            Check(state.AlphaTestEnable==previous && state.AlphaFunction==CompareFunction.LessEqual &&
                  state.ReferenceAlpha==185,"state leaked after draw");
            if (leaf) {
                Check(d.Test && d.Function==CompareFunction.Greater && d.Reference>=0,"alpha zero leaked");
                Check((Math.Round(fade * 255.0)>d.Reference)==(fade>0),"opaque coverage lost");
                if(fade==1f) Check(d.Reference==127,"cutoff");
            } else {
                Check(d.Test==previous && d.Function==CompareFunction.LessEqual &&
                      d.Reference==185,"non-leaf state changed");
            }
        }
        Console.WriteLine("PASS metadata gates, {0} mock draws, two passes, {1} fade levels, state recovery on success and exception",d.Draws,fades.Length);
    }
#endif
}
