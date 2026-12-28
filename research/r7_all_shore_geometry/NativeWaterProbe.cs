// Offline source-XNB water geometry forensic scanner (.NET 2.0, x86, XNA 3.1).
// Reads files only. No game, ContentManager, GraphicsDevice or physics mutation.
// Schema: Magicka.Levels.Liquid.Read -> RenderDeferredLiquidEffect.Read ->
// Magicka.Levels.Water(ContentReader), pinned to the original installed DLLs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static class NativeWaterProbe
{
    private static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    private sealed class Hit
    {
        public int Offset, Vertices, Triangles, Stride, BoundaryEdges, NonManifoldEdges;
        public bool Collision, Freezable, AutoFreeze, Index16;
        public double[] Min = {double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity};
        public double[] Max = {double.NegativeInfinity,double.NegativeInfinity,double.NegativeInfinity};
        public string Reflection, BottomTexture, NormalTexture, IceTexture, IceNormal;
    }
    private static void Require(bool condition,string message)
    {
        if(!condition) throw new InvalidDataException(message);
    }
    private static string Hash(string file)
    {
        using(FileStream stream=File.OpenRead(file))
        using(SHA256 sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    private static int Seven(BinaryReader r)
    {
        int result=0;
        for(int i=0;i<5;i++){
            byte b=r.ReadByte();
            if(i==4 && (b&0xF0)!=0)throw new InvalidDataException("Invalid 7bit int");
            result|=(b&0x7F)<<(i*7);
            if((b&0x80)==0)return result;
        }
        throw new InvalidDataException("7bit int too long");
    }
    private static string StringBounded(BinaryReader r,int cap)
    {
        int n=Seven(r); Require(n>=0&&n<=cap&&n<=r.BaseStream.Length-r.BaseStream.Position,"invalid XNB string length");
        byte[] bytes=r.ReadBytes(n); string str=Encoding.UTF8.GetString(bytes);
        for(int i=0;i<str.Length;i++)Require(str[i]>=32||str[i]=='\t',"control in external XNB string");
        return str;
    }
    private static float Float(BinaryReader r)
    {
        float x=r.ReadSingle();Require(!float.IsInfinity(x)&&!float.IsNaN(x)&&Math.Abs(x)<1E9f,"nonfinite input float");return x;
    }
    private static void Floats(BinaryReader r,int n)
    {
        for(int i=0;i<n;i++)Float(r);
    }
    private static int Reader(List<string> manifest,string exact)
    {
        for(int i=0;i<manifest.Count;i++)if(manifest[i].StartsWith(exact+",",StringComparison.Ordinal)||
            manifest[i]==exact)return i+1;
        return 0;
    }
    private static int Object(BinaryReader r,int expected)
    {
        int observed=Seven(r);Require(observed==expected,"wrong content reader ID");return observed;
    }
    private static void Edge(Dictionary<ulong,int> edges,int a,int b)
    {
        uint lo=(uint)Math.Min(a,b), hi=(uint)Math.Max(a,b);
        ulong key=((ulong)lo<<32)|hi;
        int count;edges.TryGetValue(key,out count);edges[key]=count+1;
    }
    private static int Ix(byte[] bytes,int at,bool shortIndex)
    {
        return shortIndex?BitConverter.ToUInt16(bytes,at*2):BitConverter.ToInt32(bytes,at*4);
    }
    private static Hit ParseCandidate(BinaryReader r,int offset,int waterReader,int vboReader,int iboReader,int declReader)
    {
        r.BaseStream.Position=offset;
        Object(r,waterReader);
        // PolygonHead.Effects.RenderDeferredLiquidEffect.Read(ContentReader),
        // fields serialized in the exact native reader order.
        Hit h=new Hit();h.Offset=offset;
        h.Reflection=StringBounded(r,400);Floats(r,1+2+2+1+3+3+1+1+1);
        h.BottomTexture=StringBounded(r,400);h.NormalTexture=StringBounded(r,400);
        Floats(r,1+3+1+1+1);
        h.IceTexture=StringBounded(r,400);h.IceNormal=StringBounded(r,400);

        Object(r,vboReader);
        int vbSize=r.ReadInt32();Require(vbSize>=12&&vbSize<=60*1024*1024&&
            vbSize<=r.BaseStream.Length-r.BaseStream.Position,"bad water VBO size");
        byte[] verts=r.ReadBytes(vbSize);
        Object(r,iboReader);
        h.Index16=r.ReadBoolean();
        int ibSize=r.ReadInt32();Require(ibSize>=6&&ibSize<=16*1024*1024&&
            ibSize<=r.BaseStream.Length-r.BaseStream.Position,"bad water IBO size");
        int indexWidth=h.Index16?2:4;
        Require(ibSize%indexWidth==0,"unaligned water IBO");
        byte[] indices=r.ReadBytes(ibSize);
        Object(r,declReader);
        int elements=r.ReadInt32();Require(elements>=1&&elements<=30,"bad water declaration length");
        int positionOffset=-1;int colorOffset=-1;
        for(int i=0;i<elements;i++){
            short stream=r.ReadInt16();short off=r.ReadInt16();
            byte format=r.ReadByte();byte method=r.ReadByte();byte usage=r.ReadByte();byte usageIndex=r.ReadByte();
            if(stream==0&&method==0&&usage==0&&usageIndex==0&&format==2)positionOffset=off;
            if(stream==0&&method==0&&usage==3&&usageIndex==0)colorOffset=off;
        }
        h.Stride=r.ReadInt32();h.Vertices=r.ReadInt32();h.Triangles=r.ReadInt32();
        Require(h.Stride>=12&&h.Stride<=256&&h.Vertices>=3&&h.Vertices<=2000000&&
            h.Triangles>0&&h.Triangles<=2000000,"bad water stride/counts");
        Require((long)h.Vertices*h.Stride==vbSize,"water vertices/count do not match");
        Require((long)h.Triangles*3*indexWidth<=ibSize,"water index/count mismatch");
        Require(positionOffset>=0&&positionOffset+12<=h.Stride&&
            colorOffset>=0&&colorOffset+4<=h.Stride,"missing native water Position/Color float data");
        h.Collision=r.ReadBoolean();h.Freezable=r.ReadBoolean();h.AutoFreeze=r.ReadBoolean();

        for(int i=0;i<h.Vertices;i++)for(int axis=0;axis<3;axis++){
            double v=BitConverter.ToSingle(verts,i*h.Stride+positionOffset+axis*4);
            Require(!Double.IsNaN(v)&&!Double.IsInfinity(v)&&Math.Abs(v)<1E8,"bad water XYZ");
            h.Min[axis]=Math.Min(h.Min[axis],v);h.Max[axis]=Math.Max(h.Max[axis],v);
        }
        Dictionary<ulong,int> edgeCount=new Dictionary<ulong,int>();
        for(int tri=0;tri<h.Triangles;tri++){
            int a=Ix(indices,tri*3,h.Index16),b=Ix(indices,tri*3+1,h.Index16),c=Ix(indices,tri*3+2,h.Index16);
            Require(a>=0&&a<h.Vertices&&b>=0&&b<h.Vertices&&c>=0&&c<h.Vertices,"water index beyond vertices");
            Edge(edgeCount,a,b);Edge(edgeCount,b,c);Edge(edgeCount,c,a);
        }
        foreach(int n in edgeCount.Values){if(n==1)h.BoundaryEdges++;else if(n>2)h.NonManifoldEdges++;}
        return h;
    }
    private static string Safe(string value)
    {
        return (value??"").Replace('\t',' ').Replace('\n',' ').Replace('\r',' ');
    }
    private static string F(double n){return n.ToString("R",CI);}
    private static void Run(string path,StreamWriter sources,StreamWriter details)
    {
        string sha=Hash(path), expandedSha="",status="",errors="";
        List<Hit> hits=new List<Hit>();int waterReader=0,lavaReader=0,rootReader=0,count=0;
        try {
            byte[] expanded;
            using(FileStream file=File.OpenRead(path))using(BinaryReader header=new BinaryReader(file,Encoding.UTF8)){
                Require(new string(header.ReadChars(3))=="XNB"&&header.ReadByte()=='w'&&header.ReadByte()==4,
                    "not Windows native XNB4");
                byte flags=header.ReadByte();Require((flags&0x7F)==0,"unsupported XNB flags");
                int declared=header.ReadInt32();Require(declared==file.Length,"stored length mismatch");
                int expandedLength=(flags&0x80)!=0?header.ReadInt32():declared-10;
                Require(expandedLength>=0&&expandedLength<=150*1024*1024,"expanded length beyond safe cap");
                Stream decoded=file;
                if((flags&0x80)!=0){
                    Assembly a=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                    Type t=a.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                    decoded=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                        null,new object[]{file,declared-14,expandedLength},null);
                }
                using(MemoryStream outp=new MemoryStream(expandedLength)){
                    byte[] buf=new byte[65536];int n;
                    while((n=decoded.Read(buf,0,buf.Length))>0){outp.Write(buf,0,n);Require(outp.Length<=expandedLength,"expanded stream overflow");}
                    Require(outp.Length==expandedLength,"expanded payload length mismatch");
                    expanded=outp.ToArray();
                }
            }
            using(SHA256 sh=SHA256.Create())expandedSha=BitConverter.ToString(sh.ComputeHash(expanded)).Replace("-","");
            int payloadStart;
            using(BinaryReader r=new BinaryReader(new MemoryStream(expanded,false),Encoding.UTF8)){
                count=Seven(r);Require(count>0&&count<=256,"reader manifest size out of range");
                List<string> manifest=new List<string>();
                for(int i=0;i<count;i++){manifest.Add(StringBounded(r,1024));r.ReadInt32();}
                if(Environment.GetEnvironmentVariable("R7_WATER_DUMP_READERS")=="1")
                    for(int i=0;i<manifest.Count;i++)Console.WriteLine("NATIVE_READER "+(i+1)+" "+manifest[i]);
                waterReader=Reader(manifest,"PolygonHead.Pipeline.RenderDeferredLiquidEffectReader");
                lavaReader=Reader(manifest,"PolygonHead.Pipeline.LavaEffectReader");
                rootReader=Reader(manifest,"Magicka.ContentReaders.LevelModelReader");
                Require(rootReader>0,"not native LevelModel reader");
                int shared=Seven(r);Require(shared>=0&&shared<10000,"bad shared resource count");
                Object(r,rootReader);payloadStart=(int)r.BaseStream.Position;
                if(waterReader>0){
                    int vbo=Reader(manifest,"Microsoft.Xna.Framework.Content.VertexBufferReader");
                    int ibo=Reader(manifest,"Microsoft.Xna.Framework.Content.IndexBufferReader");
                    int decl=Reader(manifest,"Microsoft.Xna.Framework.Content.VertexDeclarationReader");
                    Require(vbo>0&&ibo>0&&decl>0,"native water readers missing");
                    Require(waterReader<128,"water reader has multibyte ID; scanner fails closed");
                    byte id=(byte)waterReader;
                    // Strong typed signature anchored to XNB's own reader table.
                    // Never infer Water from a static BiTree texture or material name.
                    for(int off=payloadStart;off<expanded.Length-80;off++){
                        if(expanded[off]!=id)continue;
                        try {
                            Hit h=ParseCandidate(r,off,waterReader,vbo,ibo,decl);
                            bool duplicate=false;foreach(Hit old in hits)if(old.Offset==h.Offset)duplicate=true;
                            if(!duplicate)hits.Add(h);
                        }
                        catch(Exception){}
                    }
                }
            }
            status=waterReader==0?"NO_NATIVE_WATER_READER_IN_LEVEL_XNB":
                (hits.Count>0?"STRICT_WATER_RENDER_AND_COLLISION_FLAG_DECODED":"WATER_READER_PRESENT_BUT_NO_STRICT_MESH_MATCH");
        }
        catch(Exception ex){status="FAIL_CLOSED_XNB_PARSE";errors=ex.GetType().Name+":"+ex.Message;}
        int withCollision=0,totalTris=0,boundary=0;
        for(int i=0;i<hits.Count;i++){
            Hit h=hits[i];if(h.Collision)withCollision++;totalTris+=h.Triangles;boundary+=h.BoundaryEdges;
            details.WriteLine(Safe(path)+"\t"+sha+"\t"+i+"\t"+h.Offset+"\t"+h.Vertices+"\t"+h.Triangles+"\t"+h.Stride+
                "\t"+(h.Index16?"16":"32")+"\t"+(h.Collision?"true":"false")+"\t"+(h.Freezable?"true":"false")+
                "\t"+(h.AutoFreeze?"true":"false")+"\t"+h.BoundaryEdges+"\t"+h.NonManifoldEdges+
                "\t"+F(h.Min[0])+"\t"+F(h.Min[1])+"\t"+F(h.Min[2])+"\t"+F(h.Max[0])+"\t"+F(h.Max[1])+"\t"+F(h.Max[2])+
                "\t"+Safe(h.Reflection)+"\t"+Safe(h.BottomTexture)+"\t"+Safe(h.NormalTexture)+"\t"+Safe(h.IceTexture)+"\t"+Safe(h.IceNormal));
        }
        sources.WriteLine(Safe(path)+"\t"+sha+"\t"+expandedSha+"\t"+status+"\t"+count+"\t"+waterReader+"\t"+lavaReader+
            "\t"+hits.Count+"\t"+withCollision+"\t"+totalTris+"\t"+boundary+"\t"+Safe(errors));
        Console.WriteLine("WATER_XNB "+Path.GetFileName(path)+" "+status+" water="+hits.Count+" collider="+withCollision);
    }
    private static int Main(string[] args)
    {
        try{
            Require(args.Length==3,"Usage NativeWaterProbe.exe input_xnb_paths.txt sources.tsv details.tsv");
            using(StreamWriter summary=new StreamWriter(new FileStream(args[1],FileMode.CreateNew),new UTF8Encoding(false)))
            using(StreamWriter detail=new StreamWriter(new FileStream(args[2],FileMode.CreateNew),new UTF8Encoding(false))){
                summary.WriteLine("xnb_path\txnb_sha256\texpanded_sha256\twater_parse_status\treader_count\twater_reader_id\tlava_reader_id\twater_mesh_count\twater_collision_enabled_count\twater_triangles\twater_boundary_edges\terror");
                detail.WriteLine("xnb_path\txnb_sha256\twater_index\tpayload_offset\tvertices\ttriangles\tvertex_stride\tindex_bits\tcollision_enabled\tfreezable\tautofreeze\tboundary_edges\tnonmanifold_edges\tmin_x\tmin_y\tmin_z\tmax_x\tmax_y\tmax_z\treflection_map\tbottom_texture\twater_normal\tice_diffuse\tice_normal");
                Dictionary<string,bool> seen=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
                foreach(string line in File.ReadAllLines(args[0])){
                    string path=line.Trim().Trim('\uFEFF');if(path.Length==0||seen.ContainsKey(path))continue;
                    seen[path]=true;
                    Require(File.Exists(path),"Missing manifest model XNB "+path);
                    Run(path,summary,detail);
                    summary.Flush();detail.Flush();
                }
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine("FAIL_CLOSED "+ex);return 1;}
    }
}
