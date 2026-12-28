using System; class NicheHarness {
            internal static int Former(float[] data)
            {
                if (data == null || data.Length != 3194*20) return 0;
                int changed = 0;
                for (int i=0; i<data.Length; i+=20)
                {
                    if (data[i+8] != 0f || data[i+9] != 0f || data[i+10] != 0f) continue;
                    float shade = .24f - .038f * data[i+1];
                    if (!(shade > .11f && shade < .25f) || data[i+11] != 0f) return 0;
                    data[i+8] = data[i+9] = data[i+10] = shade;
                    ++changed;
                }
                return changed;
            }

            internal static int TintNiches(float[] data)
            {
                if (data == null || data.Length != 3194*20) return 0;
                int changed = 0;
                for (int i=0; i<data.Length; i+=20)
                {
                    if (data[i+8] != 0f || data[i+9] != 0f || data[i+10] != 0f) continue;
                    // Even with the lanterns, the rear stone only receives
                    // dim spill light. Avoid multiplying that down to black.
                    float shade = .94f - .080f * data[i+1];
                    if (!(shade > .68f && shade < .96f) || data[i+11] != 0f) return 0;
                    data[i+8] = data[i+9] = data[i+10] = shade;
                    ++changed;
                }
                return changed;
            }

    private static void Main(string[] args)
    {
        OriginalLevel scene = SourceXnb.Load(args[0],"B97614D4C957FC30B1B0F6257DBFA636A46D1F22E169D8EBA93F79DACE0E87A6");
        NativeRoot r=scene.roots[9];
        Require(r.vertexCount==3194 && r.stride==80 && r.tint==32 && r.uv0==24 && r.uv1==48 && r.vertexColor && r.primitiveCount==4081,"asset");
        Require(TintNiches(null)==0 && TintNiches(new float[20])==0,"unknown layout");
        float[] old=new float[3194*20];
        Buffer.BlockCopy(r.rawVertices,0,old,0,r.rawVertices.Length);
        float[] data=(float[])old.Clone(), prev=(float[])old.Clone();
        Require(TintNiches(data)==362 && Former(prev)==362,"guard");
        Require(TintNiches(data)==0,"idempotence");
        bool[] edit=new bool[r.vertexCount];
        int changed=0,backs=0,sides=0,other=0;
        float min=1,max=0;
        System.Collections.Generic.Dictionary<string,float> seams=new System.Collections.Generic.Dictionary<string,float>();
        for(int i=0;i<r.vertexCount;i++){
           int j=i*20;
           edit[i]=old[j+8]!=data[j+8];
           Require(edit[i]==(old[j+8]!=prev[j+8]),"changed locus");
           for(int k=0;k<20;k++)if(!edit[i]||k<8||k>10)
              Require(SourceXnb.Bits(old[j+k])==SourceXnb.Bits(data[j+k]),"modified UV/normal/alpha/etc");
           if(!edit[i])continue;
           changed++;
           float x=data[j+8];
           Require(x==data[j+9] && x==data[j+10] && x<1 && x>.68f && x>prev[j+8]*3.8f,"clamp");
           min=Math.Min(min,x);max=Math.Max(max,x);
           string key=SourceXnb.Bits(data[j])+","+SourceXnb.Bits(data[j+1])+","+SourceXnb.Bits(data[j+2]);
           if(seams.ContainsKey(key))Require(seams[key]==x,"seam");
           seams[key]=x;
        }
        for(int f=0;f<r.primitiveCount;f++){
            int n=0;
            for(int k=0;k<3;k++)if(edit[r.Index(f,k)])++n;
            if(n==3)backs++;else if(n>0)sides++;else other++;
        }
        Require(changed==362 && backs==64 && sides==234 && other==3783,"face counts");
        Console.WriteLine("PASS {0} RGB edits on exactly the R15v footprint ({1} seam coordinates), range {2:F4}..{3:F4}",changed,seams.Count,min,max);
        Console.WriteLine("PASS {0} back faces, {1} reveals, {2} untouched triangles. Both UV layers, positions, normals, alpha and all other attributes bitwise unchanged.",backs,sides,other);
        Console.WriteLine("PASS {0}, {1}",r.diffuse0,r.diffuse1);
    }
    static void Require(bool good, string why){if(!good)throw new Exception(why);}

}