using System;
using System.Collections.Generic;
using MagickaFirstPerson;
class Measure
{
    static void Check(bool test) { if (!test) throw new Exception("Stair wall validation failed"); }
    static void Main(string[] args)
    {
        OriginalLevel level=SourceXnb.Load(args[0],"DDE24826005A2D6B45C15161FC5339194262E7890E9E5BEEC1DB254514B54E7E");
        NativeRoot wall=level.roots[1];
        Check(wall.stride==60 && wall.positionOffset==0 && wall.uv0==24 && wall.vertexCount==1010);
        float[] native=new float[wall.rawVertices.Length/4];
        Buffer.BlockCopy(wall.rawVertices,0,native,0,wall.rawVertices.Length);
        float[] v=(float[])native.Clone();
        int n=StairWall.Retile(v);
        Console.WriteLine("Reprojected vertices: "+n);
        Dictionary<int,bool> used=new Dictionary<int,bool>();
        int aligned=0, edges=0;
        for(int i=323;i<=408;++i)
        for(int k=0;k<3;++k)
        {
            int p=wall.Index(i,k)*15, q=wall.Index(i,(k+1)%3)*15;
            used[p]=true;
            double dx=v[p]-v[q],dy=v[p+1]-v[q+1],dz=v[p+2]-v[q+2];
            double d=Math.Sqrt(dx*dx+dy*dy+dz*dz);
            double du=v[p+6]-v[q+6],dv=v[p+7]-v[q+7];
            double rate=Math.Sqrt(du*du+dv*dv)/d;
            Check(rate>.192 && rate<.194);
            ++edges;
            bool matched=false;
            for(int j=0;j<v.Length;j+=15)
                if(native[j]==v[p] && native[j+2]==v[p+2] && native[j+1]>=11.22f && native[j+1]<=11.24f &&
                    native[j+6]==v[p+6] && Math.Abs(native[j+7]-(v[p+1]-v[j+1])*.1931f-v[p+7])<.00001f)
                    matched=true;
            Check(matched); ++aligned;
        }
        int other=0, lo=1010,hi=0;
        foreach (int p in used.Keys) {lo=Math.Min(lo,p/15);hi=Math.Max(hi,p/15);}
        Console.WriteLine("Indices {0}..{1}",lo,hi);
        for(int i=0;i<v.Length;i++) if(v[i]!=native[i])
        {
            Check(i%15==6 || i%15==7);
            if(!used.ContainsKey(i-i%15))
            {
                if (other < 10 && i%15==6)
                    Console.WriteLine("Outside {0} Y{1} n={2} {3} {4} UV={5} {6}",i/15,native[i-5],native[i-3],native[i-2],native[i-1],native[i],native[i+1]);
                ++other;
            }
        }
        Check(other==0 && n==used.Count && n==172 && lo==641 && hi==812);
        Console.WriteLine("PASS 86 triangles, "+aligned+" matches, "+edges+" edges. Used "+used.Count+", changes outside wall "+other);
    }
}
