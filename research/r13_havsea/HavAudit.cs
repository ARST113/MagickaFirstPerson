// Numeric inspection of the original XNA 3.1 sky cubes and Havindr surfaces.
// No graphics device, game startup, image writes or extracted meshes.
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

internal static class HavAudit {
    static byte[] Payload(string file) {
        using(FileStream f = File.OpenRead(file))
        using(BinaryReader h = new BinaryReader(f,Encoding.UTF8))
        {
            if(new string(h.ReadChars(3))!="XNB" || h.ReadByte()!='w' || h.ReadByte()!=4) throw new InvalidDataException();
            byte flags = h.ReadByte();
            int declared = h.ReadInt32();
            if(declared!=f.Length) throw new InvalidDataException("file length");
            Stream s=f;
            if((flags&128)!=0)
            {
                int expandedLength = h.ReadInt32();
                Assembly assembly=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t=assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                s=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                    null,new object[]{f,declared-14,expandedLength},null);
            }
            using (MemoryStream output = new MemoryStream()) {
                s.CopyTo(output);
                return output.ToArray();
            }
        }
    }


    static readonly System.Globalization.CultureInfo CI=System.Globalization.CultureInfo.InvariantCulture;
    static readonly string[] Faces={"+X","-X","+Y","-Y","+Z","-Z"};
    static void Stats(StreamWriter output,string name,string format,int dim,string face,string region,byte[] pixels,int a,int end) {
        long[] sums=new long[3]; int[] hist=new int[256];int n=end-a;
        for(int p=a;p<end;p++){
            int b=pixels[4*p],g=pixels[4*p+1],r=pixels[4*p+2];
            int y=(r*54+g*183+b*19+128)/256;
            sums[0]+=r;sums[1]+=g;sums[2]+=b;hist[y]++;
        }
        int j=0,steps=0;
        var q=new List<int>();
        foreach(double percentile in new[]{.02,.1,.5,.9,.98,.999}) {
            while(steps<n*percentile && j<256) steps+=hist[j++];
            q.Add(j-1);
        }
        output.WriteLine("{0}\t{1}\t{2}\t{3}\t{4}\t{5:F2}\t{6:F2}\t{7:F2}\t{8}",
            name,format,dim,face,region,sums[0]/(double)n,sums[1]/(double)n,sums[2]/(double)n,String.Join("\t",q));
    }
    static void Cube(string file,StreamWriter output) {
        string name=Path.GetFileNameWithoutExtension(file);
        using(BinaryReader r=new BinaryReader(new MemoryStream(Payload(file)))) {
            int n=XnbTextureDecode.Read7Bit(r);
            List<string> types=new List<string>();
            for(int i=0;i<n;i++) {types.Add(r.ReadString());r.ReadInt32();}
            int shared=XnbTextureDecode.Read7Bit(r),root=XnbTextureDecode.Read7Bit(r)-1;
            if(shared!=0||!types[root].Contains("TextureCubeReader"))throw new InvalidDataException("cube type");
            string format=XnbTextureDecode.SurfaceFormatName(r.ReadInt32());
            int side=r.ReadInt32(),mips=r.ReadInt32();
            if(side<2||side>2048||mips<1||mips>16)throw new InvalidDataException("cube size");
            for(int face=0;face<6;face++)for(int l=0;l<mips;l++){
                int length=r.ReadInt32();
                if(length<0||length>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("cube mip");
                byte[] raw=r.ReadBytes(length);
                if(l!=0)continue;
                byte[] pix=XnbTextureDecode.DecodeMip(new XnbTextureDecode.Mip {Width=side, Height=side,Data=raw},format);
                Stats(output,name,format,side,Faces[face],"all",pix,0,side*side);
                if(face!=2&&face!=3){
                    Stats(output,name,format,side,Faces[face],"upper_near_horizon",pix,3*side*side/8,side*side/2);
                    Stats(output,name,format,side,Faces[face],"upper",pix,0,3*side*side/8);
                    Stats(output,name,format,side,Faces[face],"lower",pix,side*side/2,side*side);
                }
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("cube EOF");
            Console.WriteLine("{0}: {1}, 6x{2}x{2}, mips={3}",name,format,side,mips);
        }
    }

    // Orthographic shear turns the ray into a vertical point-in-triangle
    // test, retaining the original Y coordinate for the forward hit test.
    // Count static two-sided obstructions conservatively, including alpha cards.
    static int Open(OriginalLevel level,List<SVec> nav,double kx,double kz) {
        bool[] hit=new bool[nav.Count];
        double[] x=new double[nav.Count],z=new double[nav.Count];
        for(int p=0;p<nav.Count;p++){x[p]=nav[p].x-nav[p].y*kx; z[p]=nav[p].z-nav[p].y*kz;}
        foreach(NativeRoot m in level.roots) {
            if(!m.visible || m.additive)continue;
            double[] X=new double[m.positions.Length],Z=new double[m.positions.Length];
            for(int i=0;i<X.Length;i++){
                SVec v=m.positions[i];X[i]=v.x-v.y*kx;Z[i]=v.z-v.y*kz;
            }
            for(int j=0;j<m.primitiveCount;j++){
                int a=m.Index(j,0),b=m.Index(j,1),c=m.Index(j,2);
                double ux=X[b]-X[a],uz=Z[b]-Z[a],vx=X[c]-X[a],vz=Z[c]-Z[a];
                double d=ux*vz-vx*uz;
                if(Math.Abs(d)<1e-10)continue;
                double minX=Math.Min(X[a],Math.Min(X[b],X[c])),maxX=Math.Max(X[a],Math.Max(X[b],X[c]));
                double minZ=Math.Min(Z[a],Math.Min(Z[b],Z[c])),maxZ=Math.Max(Z[a],Math.Max(Z[b],Z[c]));
                double ay=m.positions[a].y,uy=m.positions[b].y-ay,vy=m.positions[c].y-ay;
                for(int p=0;p<nav.Count;p++){
                    if(hit[p]||x[p]<minX||x[p]>maxX||z[p]<minZ||z[p]>maxZ)continue;
                    double dx=x[p]-X[a],dz=z[p]-Z[a],u=(dx*vz-vx*dz)/d,v=(ux*dz-dx*uz)/d;
                    if(u>=0&&v>=0&&u+v<=1&&ay+u*uy+v*vy>nav[p].y+.01)hit[p]=true;
                }
            }
        }
        int count=0;foreach(bool closed in hit)if(!closed)count++;
        return count;
    }
    static void Survey(string folder,string root) {
        string previous=Path.Combine(folder,@"..\r13_hills");
        string[] names={"havindr_s1","havindr_s3","havindr_s4","havindr_s6"};
        var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string row in File.ReadAllLines(Path.Combine(previous,"levels.tsv"))) {
            string[] cells=row.Split('\t');hashes[cells[0]]=cells[1];
        }
        Breach.Check(SourceXnb.Load(Path.Combine(root,@"Havindr\havindr_s2.xnb"),hashes["havindr_s2"]),folder);
        Breach.Palace(SourceXnb.Load(Path.Combine(root,@"Havindr\havindr_s7BF.xnb"),hashes["havindr_s7BF"]),folder);
        string[] navRows=File.ReadAllLines(Path.Combine(previous,"points.tsv"));
        using(StreamWriter w=File.CreateText(Path.Combine(folder,"sky-openings.tsv"))){
            w.WriteLine("scene\tsamples\tup\tpositive_x\tnegative_x\tpositive_z\tnegative_z\topen_total\trays\topen_percent");
            foreach(string name in names) {
                OriginalLevel l=SourceXnb.Load(Path.Combine(root,@"Havindr\"+name+".xnb"),hashes[name]);
                List<SVec> points=new List<SVec>();
                foreach(string row in navRows) {
                    var c=row.Split('\t');
                    if(c[0]!=name||c[1]!="nav")continue;
                    points.Add(new SVec(double.Parse(c[2],CI),double.Parse(c[3],CI)+.90,double.Parse(c[4],CI)));
                }
                int up=Open(l,points,0,0),e=Open(l,points,.7,0),west=Open(l,points,-.7,0);
                int south=Open(l,points,0,.7),north=Open(l,points,0,-.7);
                int total=up+e+west+south+north;
                double rate=100.0*total/(5*points.Count);
                w.WriteLine("{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9:F2}",name,points.Count,
                    up,e,west,south,north,total,5*points.Count,rate);
                Console.WriteLine("{0} outdoor probes: {1}/{2} upward rays without a static hit ({3:F2}%)",name,total,5*points.Count,rate);
            }
        }
    }

    static void Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CI;
        string folder=args[0],root=args[1];
        using(var stats=File.CreateText(Path.Combine(folder,"sky-cubes.tsv"))){
            stats.WriteLine("cube\tformat\tside\tface\tregion\tr\tg\tb\tlum02\tlum10\tlum50\tlum90\tlum98\tlum999");
            foreach(string tex in new[]{"SkyCubeClouds_0","SkyCubeNight_0","SkyCubeSunset_0"})
                Cube(Path.Combine(root,@"Textures\Sky\"+tex+".xnb"),stats);
        }
        Survey(folder,root);
    }
}
