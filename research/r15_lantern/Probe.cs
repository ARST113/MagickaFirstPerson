// Input is the original local level file. The game is never executed.
// This program receives TintNiches from the patched R15q copy at compile time.
using System;
using System.Collections.Generic;
internal static class LanternProbe
{
    // INSERT_HOOK
    private static void Assert(bool condition,string message)
    {
        if (!condition) throw new Exception(message);
    }
    public static void Main(string[] args)
    {
        NativeRoot wall = SourceXnb.Load(args[0],args[1]).roots[9];
        Assert(wall.id==9 && wall.vertexCount==3194 && wall.stride==80 && wall.positionOffset==0 &&
            wall.primitiveCount==4081 && wall.tint==32 && wall.uv0==24 && wall.uv1==48 &&
            wall.vertexColor && wall.visible && wall.secondLayer && !wall.additive && wall.indexStart==0,
            "original layout");
        Assert(wall.diffuse0.EndsWith("stone00_0") && wall.diffuse1.EndsWith("stone01_0"),"materials");
        float[] data = new float[wall.rawVertices.Length/4];
        Buffer.BlockCopy(wall.rawVertices,0,data,0,wall.rawVertices.Length);
        float[] original = (float[])data.Clone();
        Assert(TintNiches(data)==362,"vertex count");
        byte[] raw = new byte[wall.rawVertices.Length];
        Buffer.BlockCopy(data,0,raw,0,raw.Length);
        int fields=0, changed=0, backs=0, sides=0, clear=0;
        float min=1f, max=0f;
        bool[] touched = new bool[wall.vertexCount];
        var seams = new Dictionary<string,float>();
        var quads = new HashSet<string>();
        for(int i=0;i<wall.vertexCount;i++)
        {
            int p=i*20;
            bool dark=original[p+8]==0 && original[p+9]==0 && original[p+10]==0;
            touched[i]=dark;
            for(int j=0;j<20;j++)
            {
                if(dark && j>=8 && j<=10)
                {
                    Assert(Math.Abs(data[p+j]-(.24f-.038f*data[p+1]))<1e-6f,"gain");
                    fields++;
                    continue;
                }
                for(int k=4*(p+j); k<4*(p+j+1);k++) Assert(raw[k]==wall.rawVertices[k],"unrelated byte");
            }
            if(!dark)continue;
            changed++;
            min=Math.Min(min,data[p+8]); max=Math.Max(max,data[p+8]);
            string pos=SourceXnb.Bits(data[p])+","+SourceXnb.Bits(data[p+1])+","+SourceXnb.Bits(data[p+2]);
            if(seams.ContainsKey(pos)) Assert(data[p+8]==seams[pos],"seam");
            else seams.Add(pos,data[p+8]);
        }
        for(int i=0;i<wall.primitiveCount;i++)
        {
            int n=0;
            for(int j=0;j<3;j++) if(touched[wall.Index(i,j)])n++;
            if(n==3)
            {
                backs++;
                for(int j=0;j<3;j++)
                {
                    int p=wall.Index(i,j)*20;
                    quads.Add(SourceXnb.Bits(data[p])+","+SourceXnb.Bits(data[p+1])+","+SourceXnb.Bits(data[p+2]));
                }
            }
            else if(n!=0)
            {
                sides++;
                for(int j=0;j<3;j++)
                {
                    int k=wall.Index(i,j);
                    if(!touched[k]) Assert(original[k*20+8]>max,"original rim must remain brighter");
                }
            }
            else clear++;
        }
        Assert(changed==362 && fields==1086 && seams.Count==128 && quads.SetEquals(seams.Keys),"ownership");
        Assert(backs==64 && sides==234 && clear==3783,"triangle scope");
        Console.WriteLine("PASS 3194 vertices, {0} RGB-only changes at {1} positions. Gain {2:F5}..{3:F5}",changed,seams.Count,min,max);
        Console.WriteLine("PASS {0} fully dark backs, {1} inner sides, {2} unaffected triangles. All normals, UVs and layer weights intact",backs,sides,clear);
        Assert(TintNiches(data)==0 && TintNiches(null)==0 && TintNiches(new float[15])==0,"repeat or invalid size");
        data=(float[])original.Clone(); data[11]=1;
        Assert(TintNiches(data)!=362,"invalid alpha");
        data=(float[])original.Clone(); data[1]=100;
        Assert(TintNiches(data)!=362,"invalid height");
        data=(float[])original.Clone(); data[8]=.5f;
        Assert(TintNiches(data)!=362,"unexpected nonblack point");
        Console.WriteLine("PASS static channel guards present. Unexpected size, altered color, alpha and height rejected");
    }
}
