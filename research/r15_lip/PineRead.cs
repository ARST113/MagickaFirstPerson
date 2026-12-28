// Original XNA 3.1 XNB4 read-only static mesh, effect, and gameplay locator proof.
// Reader order and layout pinned to installed Magicka source readers and
// existing FirstPersonMod/rebuild_all/XnbExport.cs and the independent
// native_alpha_multi_scene/NativeVertexAlphaProbe.cs research.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal sealed class SVec
{
    public double x, y, z;
    public SVec(double a, double b, double c) { x=a; y=b; z=c; }
    public static SVec operator +(SVec a,SVec b){return new SVec(a.x+b.x,a.y+b.y,a.z+b.z);}
    public static SVec operator -(SVec a,SVec b){return new SVec(a.x-b.x,a.y-b.y,a.z-b.z);}
    public static SVec operator *(SVec a,double k){return new SVec(a.x*k,a.y*k,a.z*k);}
    public double Dot(SVec v){return x*v.x+y*v.y+z*v.z;}
    public SVec Cross(SVec v){return new SVec(y*v.z-z*v.y,z*v.x-x*v.z,x*v.y-y*v.x);}
    public double Length2(){return Dot(this);}
    public double Length(){return Math.Sqrt(Length2());}
    public SVec Normalized(){double d=Length();if(d<1e-12)throw new InvalidDataException("zero-length direction");return this*(1/d);}
    public double[] Array(){return new[]{x,y,z};}
}
internal sealed class NativeRoot
{
    public int id, vertexCount, stride, primitiveCount, indexStart, positionOffset=-1;
    public bool visible, additive, index16, vertexColor, alphaDisabled0, alphaMask0, secondLayer, alphaDisabled1, alphaMask1;
    public double alpha, sharpness;
    public string diffuse0="",diffuse1="";
    public byte[] indexBytes, rawVertices;
    public int uv0=-1,uv1=-1,tint=-1;
    public void ReadUV(BinaryWriter b) {
        b.Write(primitiveCount); b.Write(uv0); b.Write(uv1); b.Write(tint);
        b.Write((float)alpha); b.Write(vertexColor); b.Write(alphaMask0); b.Write(alphaMask1);
        for(int i=0;i<primitiveCount;i++)for(int j=0;j<3;j++){
            int at=Index(i,j)*stride;
            foreach(int k in new int[]{uv0,uv1}) {
                b.Write(k<0?0:BitConverter.ToSingle(rawVertices,at+k));
                b.Write(k<0?0:BitConverter.ToSingle(rawVertices,at+k+4));
            }
            for(int m=0;m<4;m++)b.Write(tint<0?1f:BitConverter.ToSingle(rawVertices,at+tint+4*m));
        }
    }
    public SVec[] positions;
    public int Index(int triangle,int corner)
    {
        int off=(indexStart+triangle*3+corner)*(index16?2:4);
        SourceXnb.Require(off>=0 && off+(index16?2:4)<=indexBytes.Length,"source face outside native index buffer");
        int i=index16?(int)BitConverter.ToUInt16(indexBytes,off):BitConverter.ToInt32(indexBytes,off);
        SourceXnb.Require(i>=0 && i<vertexCount,"source triangle index outside original vertices");
        return i;
    }
    public object Flags()
    {
        return new {root_id=id,source_visible=visible,source_additive=additive,source_effect_alpha=alpha,
            source_sharpness=sharpness,source_vertex_color_enabled=vertexColor,
            source_diffuse0_alpha_disabled=alphaDisabled0,source_alpha_mask0=alphaMask0,
            source_second_layer=secondLayer,source_diffuse1_alpha_disabled=alphaDisabled1,
            source_alpha_mask1=alphaMask1,source_diffuse0=diffuse0,source_diffuse1=diffuse1,
            primary_diffuse_alpha_opaque_flags_source_proven=PrimaryAlphaOpaque(),
            secondary_layer_alpha_mask1_source_present=secondLayer&&alphaMask1,
            added_alpha_1_no_masks_opaque_flags_only=FlagsOnlyOpaque()};
    }
    public bool PrimaryAlphaOpaque()
    {
        return !additive&&alpha>=.999999&&alpha<=1.000001&&alphaDisabled0&&!alphaMask0;
    }
    public bool FlagsOnlyOpaque()
    {
        return !additive && alpha>=.999999 && alpha<=1.000001 && alphaDisabled0 && !alphaMask0 &&
            (!secondLayer || (alphaDisabled1 && !alphaMask1));
    }
}
internal sealed class OriginalLevel
{
    public string sha256, expanded_sha256;
    public byte[] expanded;
    public readonly List<NativeRoot> roots=new List<NativeRoot>();
}
internal sealed class NativeLocator
{
    public string name;
    public int signatureOffset;
    public SVec marker;
    public object ToObject(){return new {name,signature_offset=signatureOffset,source_original_xyz=marker.Array()};}
}
internal static class SourceXnb
{
    static readonly CultureInfo CI=CultureInfo.InvariantCulture;
    static int levelReader,treeReader,declReader,vertexReader,indexReader,deferredReader,additiveReader;
    public static void Require(bool b,string msg){if(!b)throw new InvalidDataException("FAIL_CLOSED: "+msg);}
    public static string Hash(byte[] d)
    {
        using(SHA256 s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(d)).Replace("-","").ToLowerInvariant();
    }
    public static string FileSHA(string p)
    {
        using(FileStream f=File.OpenRead(p))using(SHA256 s=SHA256.Create())
            return BitConverter.ToString(s.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    public static string FP(float f){return f.ToString("R",CI);}
    public static int Bits(float f){return BitConverter.ToInt32(BitConverter.GetBytes(f),0);}
    static int Seven(BinaryReader r)
    {
        int v=0;
        for(int i=0;i<5;i++){
            int b=r.ReadByte(); Require(i!=4||(b&0xf0)==0,"invalid 7-bit XNB type index");
            v|=(b&0x7f)<<(7*i);if((b&0x80)==0)return v;
        }
        throw new InvalidDataException("invalid 7-bit continued XNB type");
    }
    static int Find(List<string> readers,string type,bool required)
    {
        int id=0;
        for(int i=0;i<readers.Count;i++)
            if(readers[i]==type || readers[i].StartsWith(type+",",StringComparison.Ordinal)){
                Require(id==0,"duplicate XNB type reader "+type);id=i+1;
            }
        Require(!required||id>0,"missing XNB reader "+type);
        return id;
    }
    static void ObjectId(BinaryReader r,int expected)
    {
        Require(expected!=0&&Seven(r)==expected,"unexpected XNB object reader at "+r.BaseStream.Position);
    }
    static void Floats(BinaryReader r,int count){for(int i=0;i<count;i++)r.ReadSingle();}
    static byte[] Bytes(BinaryReader r,int n)
    {
        Require(n>=0&&n<=60*1024*1024&&n<=r.BaseStream.Length-r.BaseStream.Position,"invalid XNB buffer size "+n);
        byte[] data=r.ReadBytes(n);
        Require(data.Length==n,"truncated XNB buffer");return data;
    }
    static void Node(BinaryReader r,NativeRoot m,int depth)
    {
        Require(depth<150,"XNB geometry tree depth exceeded");
        int n=r.ReadInt32(),start=r.ReadInt32();
        Require(n>=0&&start>=0&&start+3L*n<=m.indexBytes.Length/(m.index16?2:4),"XNB index tree range invalid");
        Floats(r,6);
        if(depth==0){m.primitiveCount=n;m.indexStart=start;}
        if(r.ReadBoolean())Node(r,m,depth+1);
        if(r.ReadBoolean())Node(r,m,depth+1);
    }
    static NativeRoot Mesh(BinaryReader r,int id)
    {
        NativeRoot m=new NativeRoot {id=id};
        m.visible=r.ReadBoolean();bool other=r.ReadBoolean();float a=r.ReadSingle(),b=r.ReadSingle(),c=r.ReadSingle();if(id==19)Console.Error.WriteLine("root {0} status {1}, {2}, {3}, {4}, {5}",id,m.visible,other,a,b,c);
        m.vertexCount=r.ReadInt32();m.stride=r.ReadInt32();
        Require(m.vertexCount>0&&m.vertexCount<=1500000&&m.stride>=12&&m.stride<=256,"unhandled native root vertex count/stride "+id);
        ObjectId(r,declReader);
        int elemCount=r.ReadInt32();
        Require(elemCount>0&&elemCount<=32,"native vertex elements malformed");
        for(int i=0;i<elemCount;i++){
            short stream=r.ReadInt16(),offset=r.ReadInt16();
            byte format=r.ReadByte(),method=r.ReadByte(),usage=r.ReadByte(),usageIndex=r.ReadByte();
            if(stream==0&&usage==5&&format==1) {
                if(usageIndex==0)m.uv0=offset;
                if(usageIndex==1)m.uv1=offset;
            }
            if(stream==0&&usage==10&&format==3)m.tint=offset;
            if(stream==0&&usage==0&&usageIndex==0&&method==0&&format==2){
                Require(m.positionOffset<0,"ambiguous Position0 in XNB");m.positionOffset=offset;
            }
        }
        Require(m.positionOffset>=0&&m.positionOffset+12<=m.stride,"unsupported Position0 native declaration at root "+id);
        ObjectId(r,vertexReader);
        byte[] vertices=Bytes(r,r.ReadInt32());
        Require(vertices.Length==m.vertexCount*(long)m.stride,"native source vertex byte count mismatch");
        ObjectId(r,indexReader);
        m.index16=r.ReadBoolean();
        m.indexBytes=Bytes(r,r.ReadInt32());
        Require(m.indexBytes.Length%(m.index16?2:4)==0,"native source index buffer misaligned");
        int effect=Seven(r);
        Require(effect==deferredReader||(additiveReader>0&&effect==additiveReader),"unknown native shader effect reader at root "+id);
        m.additive=effect==additiveReader;
        if(m.additive){
            Floats(r,3);r.ReadBoolean();r.ReadBoolean();r.ReadString();
        }else{
            m.alpha=r.ReadSingle();m.sharpness=r.ReadSingle();
            m.vertexColor=r.ReadBoolean();r.ReadBoolean();r.ReadString();
            m.alphaDisabled0=r.ReadBoolean();m.alphaMask0=r.ReadBoolean();
            Floats(r,8);m.diffuse0=r.ReadString();r.ReadString();r.ReadString();
            m.secondLayer=r.ReadBoolean();if(id==19)Console.Error.WriteLine("AlphaDisabled0={0};alphaMask0={1};Alpha={2};Sharpness={3}",m.alphaDisabled0,m.alphaMask0,m.alpha,m.sharpness);
            if(m.secondLayer){
                m.alphaDisabled1=r.ReadBoolean();m.alphaMask1=r.ReadBoolean();
                Floats(r,8);m.diffuse1=r.ReadString();r.ReadString();r.ReadString();
            }
            Require(!double.IsNaN(m.alpha)&&!double.IsNaN(m.sharpness),"native effect float nonfinite");
        }
        Node(r,m,0);
        m.rawVertices=vertices;m.positions=new SVec[m.vertexCount];
        for(int i=0;i<m.vertexCount;i++){
            int at=i*m.stride+m.positionOffset;
            float x=BitConverter.ToSingle(vertices,at),y=BitConverter.ToSingle(vertices,at+4),z=BitConverter.ToSingle(vertices,at+8);
            Require(!float.IsNaN(x)&&!float.IsNaN(y)&&!float.IsNaN(z)&&!float.IsInfinity(x)&&!float.IsInfinity(y)&&!float.IsInfinity(z),"original XYZ nonfinite");
            m.positions[i]=new SVec(x,y,z);
        }
        return m;
    }
    public static OriginalLevel Load(string xnb,string sha256)
    {
        byte[] raw=File.ReadAllBytes(xnb);
        string actual=Hash(raw);
        Require(sha256.ToLowerInvariant()==actual,"original XNB SHA differs from source-pinned manifest: "+xnb);
        byte[] expanded;
        using(MemoryStream f=new MemoryStream(raw,false))
        using(BinaryReader h=new BinaryReader(f,Encoding.UTF8)){
            Require(new string(h.ReadChars(3))=="XNB"&&h.ReadByte()==(byte)'w'&&h.ReadByte()==4,"only Windows XNB4 source accepted");
            byte flags=h.ReadByte();
            Require((flags&0x7f)==0,"unsupported XNB flags");
            int declared=h.ReadInt32();
            Require(declared==raw.Length,"XNB declared length mismatch");
            bool compressed=(flags&0x80)!=0;
            int expandedLength=compressed?h.ReadInt32():declared-10;
            Require(expandedLength>=0&&expandedLength<=150*1024*1024,"invalid original XNB decompressed size");
            Stream s=f;
            if(compressed){
                Assembly assembly=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t=assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                s=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                    null,new object[]{f,declared-14,expandedLength},null);
            }
            using(MemoryStream outp=new MemoryStream(expandedLength)){
                s.CopyTo(outp);
                Require(outp.Length==expandedLength,"native XNB decompression mismatch");
                expanded=outp.ToArray();
            }
        }
        if(xnb.Contains("Textures")) {
            using(var src=new BinaryReader(new MemoryStream(expanded))) {
                int n=Seven(src); for(int i=0;i<n;i++){src.ReadString();src.ReadInt32();}
                Seven(src);Seven(src);
                int type=src.ReadInt32(),w=src.ReadInt32(),h=src.ReadInt32(),levels=src.ReadInt32();
                var bytes=src.ReadBytes(src.ReadInt32());
                ColorInspect.stream.Write(type);ColorInspect.stream.Write(w);ColorInspect.stream.Write(h);
                ColorInspect.stream.Write(bytes.Length);ColorInspect.stream.Write(bytes);
            }
            return null;
        }
        OriginalLevel level=new OriginalLevel {sha256=actual, expanded_sha256=Hash(expanded), expanded=expanded};
        using(BinaryReader r=new BinaryReader(new MemoryStream(expanded,false),Encoding.UTF8)){
            int readers=Seven(r);Require(readers>0&&readers<=256,"invalid native XNB reader count");
            List<string> names=new List<string>();
            for(int i=0;i<readers;i++){names.Add(r.ReadString());r.ReadInt32();}
            levelReader=Find(names,"Magicka.ContentReaders.LevelModelReader",true);
            treeReader=Find(names,"PolygonHead.Pipeline.BiTreeModelReader",true);
            declReader=Find(names,"Microsoft.Xna.Framework.Content.VertexDeclarationReader",true);
            vertexReader=Find(names,"Microsoft.Xna.Framework.Content.VertexBufferReader",true);
            indexReader=Find(names,"Microsoft.Xna.Framework.Content.IndexBufferReader",true);
            deferredReader=Find(names,"PolygonHead.Pipeline.RenderDeferredEffectReader",true);
            additiveReader=Find(names,"PolygonHead.Pipeline.AdditiveEffectReader",false);
            Seven(r);ObjectId(r,levelReader);ObjectId(r,treeReader);
            int count=r.ReadInt32();
            Require(count>=0&&count<=4096&&count*64L<=r.BaseStream.Length-r.BaseStream.Position,"unsupported XNB root count");
            for(int i=0;i<count;i++)level.roots.Add(Mesh(r,i));
            Require(r.BaseStream.Length-r.BaseStream.Position>=4,"truncated original XNB after mesh roots");
            int animated=r.ReadInt32();Require(animated>=0&&animated<=100000,"malformed original animated model count");
        }
        return level;
    }
    public static SVec ValidateLocator(OriginalLevel level,string name,int offset,string sx,string sy,string sz)
    {
        byte[] bytes=level.expanded;
        byte[] label=Encoding.ASCII.GetBytes(name);
        Require(name=="exit"||System.Text.RegularExpressions.Regex.IsMatch(name,@"^(start\d+|move\d+)$"),"untrusted locator kind");
        Require(offset>0&&offset+label.Length+64<=bytes.Length,"XNB locator byte offset outside expanded payload");
        Require(bytes[offset-1]==label.Length,"XNB locator string preceding length mismatch");
        for(int j=0;j<label.Length;j++)Require(bytes[offset+j]==label[j],"source XNB locator label mismatch at byte "+offset);
        int at=offset+label.Length;
        float[] transform=new float[16];
        for(int i=0;i<16;i++){
            transform[i]=BitConverter.ToSingle(bytes,at+4*i);
            Require(!float.IsNaN(transform[i])&&!float.IsInfinity(transform[i])&&Math.Abs(transform[i])<100000,"nonfinite XNB locator matrix");
        }
        Require(Math.Abs(transform[15]-1)<.001 && Math.Abs(transform[3])+Math.Abs(transform[7])+Math.Abs(transform[11])<.001,"XNB locator not affine transform");
        SVec[] axes=new SVec[3];
        for(int i=0;i<3;i++){
            axes[i]=new SVec(transform[4*i],transform[4*i+1],transform[4*i+2]);
            Require(Math.Abs(axes[i].Length()-1)<.03,"XNB locator basis not unit axis");
        }
        for(int i=0;i<3;i++)for(int j=i+1;j<3;j++)Require(Math.Abs(axes[i].Dot(axes[j]))<.04,"XNB locator basis non-orthogonal");
        float x=float.Parse(sx,CI),y=float.Parse(sy,CI),z=float.Parse(sz,CI);
        Require(Bits(x)==Bits(transform[12])&&Bits(y)==Bits(transform[13])&&Bits(z)==Bits(transform[14]),
            "XNB original transform XYZ not bit-equivalent to source_locator_candidates.tsv");
        return new SVec(x,y,z);
    }
    public static List<NativeLocator> DiscoverAllSourceAffineLocators(OriginalLevel level)
    {
        // Source byte scan intentionally supports start2/start3/... and
        // move2/...; old LocatorViewProbe enumerated only five literal names.
        // Serialized XNA strings have a one-byte 7-bit ASCII length for these
        // short gameplay labels, followed by exactly 16 little-endian floats.
        List<NativeLocator> found=new List<NativeLocator>();
        byte[] data=level.expanded;
        for(int offset=1;offset+4+64<data.Length;offset++){
            int n=data[offset-1];
            if(n<4||n>28||offset+n+64>data.Length)continue;
            if(data[offset]!=(byte)'s'&&data[offset]!=(byte)'m'&&data[offset]!=(byte)'e')continue;
            bool ascii=true;
            for(int j=0;j<n;j++)if(data[offset+j]<48||data[offset+j]>122){ascii=false;break;}
            if(!ascii)continue;
            string label=Encoding.ASCII.GetString(data,offset,n);
            if(label!="exit"&&!System.Text.RegularExpressions.Regex.IsMatch(label,@"^(start\d+|move\d+)$"))continue;
            int at=offset+n+48;
            float x=BitConverter.ToSingle(data,at),y=BitConverter.ToSingle(data,at+4),z=BitConverter.ToSingle(data,at+8);
            if(float.IsNaN(x)||float.IsNaN(y)||float.IsNaN(z)||
                float.IsInfinity(x)||float.IsInfinity(y)||float.IsInfinity(z))continue;
            try{
                SVec marker=ValidateLocator(level,label,offset,FP(x),FP(y),FP(z));
                found.Add(new NativeLocator{name=label,signatureOffset=offset,marker=marker});
            }catch(InvalidDataException){ /* string-like bytes that are not an XNB affine gameplay marker */ }
        }
        found.Sort((a,b)=>a.signatureOffset.CompareTo(b.signatureOffset));
        return found;
    }
}

internal static class ColorInspect {
    public static BinaryWriter stream;
    public static void Main(string[] args) {
        string p=args[0];
        using(stream=new BinaryWriter(new BufferedStream(Console.OpenStandardOutput(),65536))){
            OriginalLevel level=SourceXnb.Load(p,SourceXnb.FileSHA(p));
            for(int i=1;i<args.Length;i++)level.roots[Int32.Parse(args[i])].ReadUV(stream);
        }
    }
}
