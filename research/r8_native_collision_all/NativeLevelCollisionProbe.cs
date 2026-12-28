// Strict read-only forensic decoder of original Magicka LevelModel.CollisionSkin.
// Standalone .NET Framework 2.0 x86: uses ONLY native XNA 3.1 decompressor.
// No game launch, renderer, physics simulation, content or DLL modifications.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static class NativeLevelCollisionProbe
{
    sealed class Mesh
    {
        public int Slot, VertexCount, TriangleCount, Boundary, NonManifold, Offset;
        public bool Present;
        public float[] Min={float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity};
        public float[] Max={float.NegativeInfinity,float.NegativeInfinity,float.NegativeInfinity};
        public string DataSha="";
    }
    sealed class Candidate
    {
        public int Offset, End, NavVertices, NavTriangles, Triggers, Locators, CollidingSlots, TrailingBytes;
        public Mesh[] Meshes;
        public Mesh Camera;
    }
    static readonly CultureInfo CI=CultureInfo.InvariantCulture;
    static void Check(bool v,string message) { if(!v)throw new InvalidDataException(message); }
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
    static string SHA(byte[] bytes){using(SHA256 sha=SHA256.Create())return Hex(sha.ComputeHash(bytes));}
    static string SHA(string path){using(FileStream f=File.OpenRead(path))using(SHA256 sha=SHA256.Create())return Hex(sha.ComputeHash(f));}
    static int Seven(BinaryReader r){int value=0;for(int i=0;i<5;i++){byte b=r.ReadByte(); Check(i!=4 || (b&0xf0)==0,"too-long 7-bit field");value|=(b&127)<<(7*i);if((b&128)==0)return value;}throw new InvalidDataException("no 7-bit terminator");}
    static string Str(BinaryReader r,int limit){int length=Seven(r);Check(length>=0&&length<=limit&&r.BaseStream.Length-r.BaseStream.Position>=length,"invalid source string");return Encoding.UTF8.GetString(r.ReadBytes(length));}
    static float F(BinaryReader r) {float n=r.ReadSingle();Check(!float.IsNaN(n)&&!float.IsInfinity(n)&&Math.Abs(n)<1E7,"nonfinite native float");return n;}
    static bool Bool(BinaryReader r){byte b=r.ReadByte();Check(b<=1,"invalid native bool");return b==1;}
    static void Floats(BinaryReader r,int count){for(int i=0;i<count;i++)F(r);}
    static int I32(BinaryReader r,int limit){int n=r.ReadInt32();Check(n>=0&&n<=limit,"unexpected negative/large field "+n);return n;}
    static int Reader(List<string> readers,string match){for(int i=0;i<readers.Count;i++)if(readers[i]==match||readers[i].StartsWith(match+",",StringComparison.Ordinal))return i+1;return 0;}
    static void Edge(Dictionary<ulong,int> incidence,int a,int b){uint lo=(uint)Math.Min(a,b),hi=(uint)Math.Max(a,b);ulong key=((ulong)lo<<32)|hi;int n;incidence.TryGetValue(key,out n);incidence[key]=n+1;}
    static Mesh ReadMesh(BinaryReader r,int slot,int listReader,bool isCamera)
    {
        Mesh m=new Mesh();m.Slot=slot;m.Offset=(int)r.BaseStream.Position;
        m.Present=Bool(r);
        if(!m.Present)return m;
        Check(Seven(r)==listReader,"not source List<Vector3> reader");
        m.VertexCount=I32(r,1000000);
        // Native LevelModel does not assert a minimum length; preserve even
        // degenerate/empty source lists rather than inventing geometry.
        long vectorBytes=12L*m.VertexCount;
        Check(vectorBytes<=r.BaseStream.Length-r.BaseStream.Position,"vertex data truncated");
        int start=(int)r.BaseStream.Position;
        float[] xyz=new float[m.VertexCount*3];
        for(int i=0;i<xyz.Length;i++){
            float n=F(r);xyz[i]=n;
            int axis=i%3;m.Min[axis]=Math.Min(m.Min[axis],n);m.Max[axis]=Math.Max(m.Max[axis],n);
        }
        m.TriangleCount=I32(r,2000000);
        Check(m.TriangleCount==0||m.VertexCount>0,"triangle data with zero vertices");
        Check(12L*m.TriangleCount<=r.BaseStream.Length-r.BaseStream.Position,"triangle data truncated");
        Dictionary<ulong,int> edges=new Dictionary<ulong,int>();
        for(int i=0;i<m.TriangleCount;i++){
            int a=r.ReadInt32(),b=r.ReadInt32(),c=r.ReadInt32();
            Check(a>=0&&b>=0&&c>=0&&a<m.VertexCount&&b<m.VertexCount&&c<m.VertexCount,"collision triangle index out of bounds");
            Edge(edges,a,b);Edge(edges,b,c);Edge(edges,c,a);
        }
        foreach(int n in edges.Values){if(n==1)m.Boundary++;else if(n>2)m.NonManifold++;}
        int end=(int)r.BaseStream.Position;
        // Hash exactly source bytes of the 3D mesh (including native bool/reader/counts).
        r.BaseStream.Position=m.Offset;
        byte[] raw=r.ReadBytes(end-m.Offset);
        Check(raw.Length==end-m.Offset,"short source mesh SHA read");
        m.DataSha=SHA(raw);
        r.BaseStream.Position=end;
        return m;
    }
    static Candidate Parse(BinaryReader r,int off,int listReader)
    {
        r.BaseStream.Position=off;
        Candidate c=new Candidate();c.Offset=off;c.Meshes=new Mesh[10];
        for(int i=0;i<10;i++){
            c.Meshes[i]=ReadMesh(r,i,listReader,false);
            if(c.Meshes[i].Present)c.CollidingSlots++;
        }
        c.Camera=ReadMesh(r,10,listReader,true);

        // Source suffix independent of collision: LevelModel.cs reads the
        // triggers, locators and NavMesh IMMEDIATELY after CameraMesh.
        c.Triggers=I32(r,50000);
        for(int i=0;i<c.Triggers;i++){
            string key=Str(r,400);Check(key.Length>0,"empty trigger name");
            for(int j=0;j<10;j++)F(r); // TriggerArea.Read Vector3+Vector3+Quaternion
        }
        c.Locators=I32(r,50000);
        for(int i=0;i<c.Locators;i++){
            string key=Str(r,400);Check(key.Length>0,"empty locator name");
            for(int j=0;j<16;j++)F(r);
            F(r); // Locator.Read: Matrix + Radius
        }
        c.NavVertices=r.ReadUInt16();
        Check(c.NavVertices<30000,"navmesh vertex count unreasonable");
        float[] nav=new float[c.NavVertices*3];
        Check(12L*c.NavVertices<=r.BaseStream.Length-r.BaseStream.Position,"navmesh vertex payload truncated");
        for(int i=0;i<nav.Length;i++)nav[i]=F(r);
        c.NavTriangles=r.ReadUInt16();
        Check(25L*c.NavTriangles<=r.BaseStream.Length-r.BaseStream.Position,"navmesh triangle payload truncated");
        for(int i=0;i<c.NavTriangles;i++){
            int a=r.ReadUInt16(),b=r.ReadUInt16(),d=r.ReadUInt16();
            r.ReadUInt16();r.ReadUInt16();r.ReadUInt16();
            Check(a<c.NavVertices&&b<c.NavVertices&&d<c.NavVertices,"navmesh triangle index beyond vertex set");
            for(int j=0;j<3;j++)F(r);
            r.ReadByte();
        }
        c.End=(int)r.BaseStream.Position;
        c.TrailingBytes=(int)(r.BaseStream.Length-c.End);
        Check(c.TrailingBytes>=0,"native navmesh beyond XNB payload");
        // Strong proof mode intentionally requires a nonempty source NavMesh.
        // The native constructor permits empty arrays; they are deliberately
        // failed closed to prevent accidental zero-filled suffix matches.
        Check(c.NavVertices>0&&c.NavTriangles>0,"empty native NavMesh: ambiguous scanner anchor");
        return c;
    }
    static void SharedEffects(BinaryReader r,int shared,int deferredReader,int additiveReader)
    {
        for(int i=0;i<shared;i++){
            int type=Seven(r);
            if(type==0)continue; // XNA null reference
            if(type==deferredReader){
                Floats(r,2); Bool(r);Bool(r);Str(r,500);
                Bool(r);Bool(r);Floats(r,3+5);
                for(int j=0;j<3;j++)Str(r,500);
                if(Bool(r)){
                    Bool(r);Bool(r);Floats(r,8);
                    for(int j=0;j<3;j++)Str(r,500);
                }
            }else if(type==additiveReader&&additiveReader>0){
                Floats(r,3);Bool(r);Bool(r);Str(r,500);
            }else{throw new InvalidDataException("unsupported shared content reader ID "+type+" of "+shared);}
        }
        Check(r.BaseStream.Position==r.BaseStream.Length,"shared resources did not end at XNB payload EOF");
    }
    static string Fmt(float n){return float.IsInfinity(n)?"":n.ToString("R",CI);}
    static string Fmt(double n){return n.ToString("R",CI);}
    static string FormatMesh(string xnb,string xnbsha,string expandedsha,Candidate c,Mesh m,string kind)
    {
        return String.Join("\t",new string[]{xnb,xnbsha,expandedsha,kind,m.Slot.ToString(),m.Present?"true":"false",m.Offset.ToString(),m.VertexCount.ToString(),m.TriangleCount.ToString(),m.Boundary.ToString(),m.NonManifold.ToString(),m.DataSha,
            Fmt(m.Min[0]),Fmt(m.Min[1]),Fmt(m.Min[2]),Fmt(m.Max[0]),Fmt(m.Max[1]),Fmt(m.Max[2]),c.Offset.ToString(),c.End.ToString(),c.NavVertices.ToString(),c.NavTriangles.ToString(),c.Triggers.ToString(),c.Locators.ToString()});
    }
    static void Run(string path,string expectedSha,int waterCount,StreamWriter src,StreamWriter detail)
    {
        string sha=SHA(path),status="",expandedSha="",error="";Candidate chosen=null;
        int valid=0, readerCount=0, listReader=0, searchStart=0, searchEnd=0, failures=0;
        try{
            Check(sha.Equals(expectedSha,StringComparison.OrdinalIgnoreCase),"XNB SHA changed vs pinned manifest");
            byte[] expanded;
            using(FileStream f=File.OpenRead(path))using(BinaryReader h=new BinaryReader(f,Encoding.UTF8)){
                Check(new string(h.ReadChars(3))=="XNB"&&h.ReadByte()=='w'&&h.ReadByte()==4,"not original Windows XNB4");
                byte flags=h.ReadByte();Check((flags&127)==0,"unsupported XNB flags");
                int stored=h.ReadInt32();Check(stored==f.Length,"stored length mismatch");
                int expandedLength=(flags&128)!=0?h.ReadInt32():stored-10;
                Check(expandedLength>=0&&expandedLength<=150*1024*1024,"unsafe expanded length");
                Stream d=f;
                if((flags&128)!=0){Assembly a=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");Type t=a.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                    d=(Stream)Activator.CreateInstance(t,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{f,stored-14,expandedLength},null);
                }
                using(MemoryStream memory=new MemoryStream(expandedLength)){
                    byte[] buf=new byte[65536];int n;
                    while((n=d.Read(buf,0,buf.Length))>0){memory.Write(buf,0,n);Check(memory.Length<=expandedLength,"native decompressor overflow");}
                    Check(memory.Length==expandedLength,"native decompression length mismatch");expanded=memory.ToArray();
                }
            }
            expandedSha=SHA(expanded);
            using(BinaryReader r=new BinaryReader(new MemoryStream(expanded,false),Encoding.UTF8)){
                readerCount=Seven(r);Check(readerCount>0&&readerCount<=256,"reader manifest length invalid");
                List<string> readers=new List<string>();
                for(int i=0;i<readerCount;i++){readers.Add(Str(r,2048));r.ReadInt32();}
                listReader=Reader(readers,"Microsoft.Xna.Framework.Content.ListReader`1[[Microsoft.Xna.Framework.Vector3");
                if(listReader==0){for(int i=0;i<readers.Count;i++)if(readers[i].StartsWith("Microsoft.Xna.Framework.Content.ListReader`1[[Microsoft.Xna.Framework.Vector3",StringComparison.Ordinal))listReader=i+1;}
                int levelReader=Reader(readers,"Magicka.ContentReaders.LevelModelReader");
                Check(listReader>0&&levelReader>0,"native list vector3 / level reader absent");
                int shared=Seven(r);Check(shared>=0&&shared<10000,"implausible shared resource count");
                int deferredReader=Reader(readers,"PolygonHead.Pipeline.RenderDeferredEffectReader");
                int additiveReader=Reader(readers,"PolygonHead.Pipeline.AdditiveEffectReader");
                int lavaReader=Reader(readers,"PolygonHead.Pipeline.LavaEffectReader");
                Check(Seven(r)==levelReader,"root reader ID not LevelModel");
                int afterHeader=(int)r.BaseStream.Position;
                // An open-ended heuristic scan is *not* accepted as proof by
                // itself: 10 slots, camera flag, trigger/locator decoding and
                // EXACT NavMesh suffix EOF must all parse and yield ONE offset.
                searchEnd=expanded.Length-16;
                searchStart=Math.Max(afterHeader,expanded.Length-
                    (Environment.GetEnvironmentVariable("R8_FULLSCAN")=="1" ? expanded.Length : 2*1024*1024));
                for(int off=searchStart;off<searchEnd;off++){
                    if(expanded[off]!=0&&expanded[off]!=1)continue;
                    // LevelModel reads ForceField count immediately before
                    // ten collider slots. In this verified parser we accept
                    // only no-forcefield scenes: the 4-byte prefix MUST be 0.
                    if(off<4||BitConverter.ToInt32(expanded,off-4)!=0)continue;
                    // When native water count is zero, original LevelModel
                    // serializes two adjacent zero Int32 fields immediately
                    // ahead of slot0: Waters.Count=0, ForceFields.Count=0.
                    // This prevents interpreting slot1+ as a new slot0 when
                    // its final triangle vertex ID happens to be zero.
                    // A level with LavaEffectReader can contain Lava objects
                    // without any WaterMesh. Therefore a zero *water* count
                    // from r7 does NOT prove Liquid.Read count is zero there.
                    if(waterCount==0 && lavaReader==0 &&
                       (off<8||BitConverter.ToInt32(expanded,off-8)!=0))continue;
                    if(expanded[off]==1 && (off+1>=expanded.Length || expanded[off+1]!=(byte)listReader))continue;
                    Candidate trial=null;
                    try{
                        trial=Parse(r,off,listReader);
                        if(Environment.GetEnvironmentVariable("R8_TRACE_CANDIDATES")=="1")Console.WriteLine("R8_PARSED_OFF "+off+" shared="+shared+" trailing="+trial.TrailingBytes);
                        SharedEffects(r,shared,deferredReader,additiveReader);
                        // Native source requires the preceding ForceField-count
                        // Int32. This is a complete anchor if it equals zero;
                        // nonzero ForceFields require independent parsing.
                        Check(off>=4&&BitConverter.ToInt32(expanded,off-4)==0,"cannot prove zero ForceField count before collision block");
                        if(Environment.GetEnvironmentVariable("R8_TRACE_CANDIDATES")=="1")
                            Console.WriteLine("R8_CANDIDATE off="+off+" end="+trial.End+" trailing="+trial.TrailingBytes+" slots="+trial.CollidingSlots+" camera="+trial.Camera.Present+" nav="+trial.NavVertices+"/"+trial.NavTriangles+" triggers="+trial.Triggers+" locators="+trial.Locators+
                                " prev4="+(off>=4?BitConverter.ToInt32(expanded,off-4).ToString():"?")+" prev8="+(off>=8?BitConverter.ToInt32(expanded,off-8).ToString():"?")+" trailing_reader="+(trial.End<expanded.Length?expanded[trial.End].ToString():"none"));
                        chosen=trial;valid++;
                        if(valid>1)break;
                    }catch(Exception ex){failures++;
                        if(trial!=null&&Environment.GetEnvironmentVariable("R8_TRACE_CANDIDATES")=="1")Console.WriteLine("R8_REJECT_PARSED_OFF "+off+" reason="+ex.Message);
                    }
                }
                if(valid==1){status="EXACT_10_SLOT_CAMERA_NAV_AND_SHARED_TO_EOF_ZERO_FORCEFIELDS";
                    foreach(Mesh m in chosen.Meshes)detail.WriteLine(FormatMesh(path,sha,expandedSha,chosen,m,"LevelModel.CollisionSkin"));
                    detail.WriteLine(FormatMesh(path,sha,expandedSha,chosen,chosen.Camera,"LevelModel.CameraMesh"));
                }
                else status=valid>1?"AMBIGUOUS_MULTIPLE_SUFFIX_MATCHES":"NO_EXACT_SOURCE_SUFFIX_MATCH";
            }
        }catch(Exception ex){status="FAIL_CLOSED_SOURCE_PARSE";error=ex.GetType().Name+":"+ex.Message;}
        src.WriteLine(String.Join("\t",new string[]{path,sha,expandedSha,status,error,readerCount.ToString(),listReader.ToString(),searchStart.ToString(),searchEnd.ToString(),valid.ToString(),chosen==null?"":chosen.Offset.ToString(),chosen==null?"":chosen.CollidingSlots.ToString(),chosen==null?"":(chosen.Camera.Present?"true":"false"),chosen==null?"":chosen.NavVertices.ToString(),chosen==null?"":chosen.NavTriangles.ToString(),chosen==null?"":chosen.Triggers.ToString(),chosen==null?"":chosen.Locators.ToString()}));
        Console.WriteLine("COLLISION_XNB "+Path.GetFileName(path)+" status="+status+" candidate="+valid+" slot="+(chosen==null?"?":chosen.CollidingSlots.ToString()));
    }
    static int Main(string[] args){
        try{
            Check(args.Length==3,"Usage: NativeLevelCollisionProbe.exe pinned_xnb.tsv sources_output.tsv meshes_output.tsv");
            using(StreamWriter src=new StreamWriter(new FileStream(args[1],FileMode.CreateNew),new UTF8Encoding(false)))
            using(StreamWriter mesh=new StreamWriter(new FileStream(args[2],FileMode.CreateNew),new UTF8Encoding(false))) {
                src.WriteLine("xnb_path\txnb_sha256\texpanded_sha256\tstatus\terror\treader_count\tlist_reader_id\tsearch_start\tsearch_end\tunique_suffix_candidates\tphysical_block_offset\tpresent_collision_slots\tcamera_present\tnav_vertices\tnav_triangles\ttrigger_count\tlocator_count");
                mesh.WriteLine("xnb_path\txnb_sha256\texpanded_sha256\tmesh_kind\tslot_index\tpresent\tmesh_byte_offset\tvertices\ttriangles\tindex_boundary_edges\tindex_nonmanifold_edges\tserialized_mesh_sha256\tmin_x\tmin_y\tmin_z\tmax_x\tmax_y\tmax_z\tphysical_block_offset\tlevelmodel_payload_end\tnav_vertices\tnav_triangles\ttrigger_count\tlocator_count");
                using(StreamReader m=new StreamReader(args[0],Encoding.UTF8)){
                    string line;bool header=true;int count=0;
                    while((line=m.ReadLine())!=null){if(header){header=false;continue;}if(line.Trim().Length==0)continue;
                        string[] parts=line.Split('\t');Check(parts.Length>=2,"bad pinned TSV line");
                        Check(parts.Length>=3,"source pinned water count missing");
                        int waterCount=Int32.Parse(parts[2],CI);Check(waterCount>=0&&waterCount<=1000,"bad source water count");
                        Run(parts[0],parts[1],waterCount,src,mesh);count++;src.Flush();mesh.Flush();
                    }
                    Check(count==131 || (Environment.GetEnvironmentVariable("R8_SAMPLE") == "1" && count>=1),"expected unique XNB model count 131");
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine("FAIL_CLOSED "+e);return 1;}
    }
}
