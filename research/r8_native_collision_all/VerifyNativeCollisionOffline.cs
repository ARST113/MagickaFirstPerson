// Independently checks serialized native collider byte ranges and geometry.
// Uses its own parser and the installed XNA3.1 native decompressor, read-only.
// Does not search for any collider offsets or assume missing data exists.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static class VerifyNativeCollisionOffline
{
    private static readonly CultureInfo CI=CultureInfo.InvariantCulture;
    private static void Require(bool v,string message){if(!v)throw new InvalidDataException(message);}
    private static string Hash(byte[] d){using(SHA256 s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(d)).Replace("-","");}
    private static string HashFile(string f){using(FileStream fs=File.OpenRead(f))using(SHA256 s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(fs)).Replace("-","");}
    private static byte[] Decompress(string path){
        using(FileStream f=File.OpenRead(path))using(BinaryReader r=new BinaryReader(f,Encoding.UTF8)){
            Require(r.ReadByte()==(byte)'X'&&r.ReadByte()==(byte)'N'&&r.ReadByte()==(byte)'B'&&r.ReadByte()==(byte)'w'&&r.ReadByte()==4,"not XNBw4");
            byte flags=r.ReadByte();Require((flags&127)==0,"unsupported XNB flags");
            int stored=r.ReadInt32();Require(stored==f.Length,"source XNB size mismatch");
            int size=(flags&128)!=0?r.ReadInt32():stored-10;
            Require(size>=0&&size<=150*1024*1024,"unsafe decompression size");
            Stream content=f;
            if((flags&128)!=0){
                Assembly a=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t=a.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                content=(Stream)Activator.CreateInstance(t,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{f,stored-14,size},null);
            }
            using(MemoryStream dst=new MemoryStream(size)){
                byte[] buf=new byte[131072];int count;
                while((count=content.Read(buf,0,buf.Length))>0){dst.Write(buf,0,count);Require(dst.Length<=size,"expanded input overflow");}
                Require(dst.Length==size,"expanded input truncated");return dst.ToArray();
            }
        }
    }
    private static int Seven(BinaryReader r){int value=0;for(int i=0;i<5;i++){byte b=r.ReadByte();Require(i!=4||(b&240)==0,"invalid 7bit");value|=(b&127)<<(i*7);if((b&128)==0)return value;}throw new InvalidDataException("7bit too long");}
    private static string SourceName(BinaryReader r){int size=Seven(r);Require(size>=0&&size<=2048,"invalid reader name size");return Encoding.UTF8.GetString(r.ReadBytes(size));}
    private static void Edge(Dictionary<ulong,int> counts,int x,int y){uint a=(uint)Math.Min(x,y),b=(uint)Math.Max(x,y);ulong k=((ulong)a<<32)|b;int n;counts.TryGetValue(k,out n);counts[k]=n+1;}
    private sealed class Entry {public string[] Col;public Entry(string s){Col=s.Split('\t');}}
    private static int AsInt(string v){return Int32.Parse(v,NumberStyles.Integer,CI);}
    private static bool T(string v){return v.Equals("true",StringComparison.OrdinalIgnoreCase);}
    private static Dictionary<string,Entry> Sources(string path){
        Dictionary<string,Entry> d=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);bool header=true;
        foreach(string line in File.ReadAllLines(path,Encoding.UTF8)){
            if(header){header=false;continue;}if(line.Trim().Length==0)continue;
            Entry e=new Entry(line);Require(e.Col.Length>=17,"source TSV field count");Require(!d.ContainsKey(e.Col[0]),"source XNB repeated");d[e.Col[0]]=e;
        }
        return d;
    }
    private static Dictionary<string,List<Entry>> Meshes(string path){
        Dictionary<string,List<Entry>> d=new Dictionary<string,List<Entry>>(StringComparer.OrdinalIgnoreCase);bool header=true;
        foreach(string line in File.ReadAllLines(path,Encoding.UTF8)){
            if(header){header=false;continue;}if(line.Trim().Length==0)continue;
            Entry e=new Entry(line);Require(e.Col.Length>=24,"mesh TSV field count");
            List<Entry> list;
            if(!d.TryGetValue(e.Col[0],out list)){list=new List<Entry>();d[e.Col[0]]=list;}
            list.Add(e);
        }
        return d;
    }
    private static void ValidateOne(BinaryReader r,Entry e,int listReader,StringBuilder obj,ref int objBase)
    {
        string[] v=e.Col;
        int offset=AsInt(v[6]),vertexCount=AsInt(v[7]),triCount=AsInt(v[8]);
        r.BaseStream.Position=offset;
        byte b=r.ReadByte();Require(b<=1&&T(v[5])==(b==1),"original mesh-present flag mismatch");
        StringBuilder meshObj=obj==null?null:new StringBuilder();
        if(b==1){
            Require(Seven(r)==listReader,"typed original List<Vector3> reader mismatch");
            int nv=r.ReadInt32();Require(nv==vertexCount&&nv>=0&&nv<=1000000,"native vertex count mismatch");
            float[][] bounds={new float[]{float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity},
                              new float[]{float.NegativeInfinity,float.NegativeInfinity,float.NegativeInfinity}};
            for(int j=0;j<nv;j++){
                float[] xyz=new float[3];
                for(int axis=0;axis<3;axis++){
                    float n=r.ReadSingle();Require(!float.IsNaN(n)&&!float.IsInfinity(n),"native source vertex nonfinite");
                    xyz[axis]=n;bounds[0][axis]=Math.Min(bounds[0][axis],n);bounds[1][axis]=Math.Max(bounds[1][axis],n);
                }
                if(meshObj!=null)meshObj.Append("v ").Append(xyz[0].ToString("R",CI)).Append(' ')
                    .Append(xyz[1].ToString("R",CI)).Append(' ').Append(xyz[2].ToString("R",CI)).Append('\n');
            }
            int nt=r.ReadInt32();Require(nt==triCount&&nt>=0&&nt<=2000000,"native triangle count mismatch");
            Dictionary<ulong,int> edges=new Dictionary<ulong,int>();
            for(int i=0;i<nt;i++){
                int a=r.ReadInt32(),b0=r.ReadInt32(),c=r.ReadInt32();
                Require(a>=0&&a<nv&&b0>=0&&b0<nv&&c>=0&&c<nv,"native source collision indices invalid");
                Edge(edges,a,b0);Edge(edges,b0,c);Edge(edges,c,a);
                if(meshObj!=null)meshObj.Append("f ").Append(a+objBase+1).Append(' ')
                    .Append(b0+objBase+1).Append(' ').Append(c+objBase+1).Append('\n');
            }
            int boundary=0,nonmanifold=0;
            foreach(int incidence in edges.Values){if(incidence==1)boundary++;else if(incidence>2)nonmanifold++;}
            Require(boundary==AsInt(v[9])&&nonmanifold==AsInt(v[10]),"independent source topology mismatch");
            if(nv>0){
                for(int axis=0;axis<3;axis++){
                    float originalMin=float.Parse(v[12+axis],CI), originalMax=float.Parse(v[15+axis],CI);
                    Require(Math.Abs(originalMin-bounds[0][axis])<=0.00001f&&
                            Math.Abs(originalMax-bounds[1][axis])<=0.00001f,"native xyz bound mismatch");
                }
            }
            if(obj!=null){
                // Preserve original triangle indices/winding and Magicka Y-up.
                // One object per original physical slot, including CameraMesh.
                obj.Append("o ").Append(v[3]=="LevelModel.CameraMesh"?"camera_mesh":"collision_slot_"+v[4]).Append('\n');
                obj.Append("# serialized_mesh_sha256=").Append(v[11]).Append('\n');
                obj.Append(meshObj.ToString());objBase+=nv;
            }
        }else{
            Require(vertexCount==0&&triCount==0,"absent source mesh has invented geometry");
        }
        int end=(int)r.BaseStream.Position;
        r.BaseStream.Position=offset;
        byte[] data=r.ReadBytes(end-offset);
        Require(Hash(data).Equals(v[11],StringComparison.OrdinalIgnoreCase)||(!T(v[5])&&v[11].Length==0),
                "source native mesh SHA mismatch");
        r.BaseStream.Position=end;
    }
    private static int Main(string[] args){
        try{
            Require(args.Length==3||args.Length==4,"Usage VerifyNativeCollisionOffline.exe sources.tsv meshes.tsv result.tsv [new_obj_dir]");
            string objDir=args.Length==4?Path.GetFullPath(args[3]):null;
            if(objDir!=null){Require(!Directory.Exists(objDir),"OBJ target directory already exists: refuse overwrite");Directory.CreateDirectory(objDir);}
            Dictionary<string,Entry> sources=Sources(args[0]);
            Dictionary<string,List<Entry>> meshes=Meshes(args[1]);
            int success=0,unverified=0,meshesChecked=0;
            using(StreamWriter outp=new StreamWriter(new FileStream(args[2],FileMode.CreateNew),new UTF8Encoding(false))){
                outp.WriteLine("xnb_path\txnb_sha256\tverification\tphysical_slots_checked\terror\tobj_path\tobj_sha256");
                foreach(KeyValuePair<string,Entry> kv in sources){
                    string path=kv.Key;string[] src=kv.Value.Col;
                    string status="",err="",objPath="",objSha="";int count=0;
                    try{
                        Require(HashFile(path).Equals(src[1],StringComparison.OrdinalIgnoreCase),"original XNB hash mismatch");
                        byte[] expanded=Decompress(path);
                        Require(Hash(expanded).Equals(src[2],StringComparison.OrdinalIgnoreCase),"original expanded XNB SHA mismatch");
                        if(src[3]=="EXACT_10_SLOT_CAMERA_NAV_AND_SHARED_TO_EOF_ZERO_FORCEFIELDS"||
                           src[3]=="EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF"){
                            List<Entry> group;
                            Require(meshes.TryGetValue(path,out group),"missing physical mesh source rows");
                            Require(group.Count==11,"expected ten collision + one camera source rows");
                            int listID=AsInt(src[6]);
                            StringBuilder obj=new StringBuilder();int objBase=0;
                            if(objDir!=null){obj.Append("# Original Magicka LevelModel physics, Y-up XYZ, exact native index winding\n")
                                .Append("# source_xnb_sha256=").Append(src[1]).Append('\n');}
                            using(BinaryReader r=new BinaryReader(new MemoryStream(expanded,false),Encoding.UTF8)){
                                int readers=Seven(r);Require(readers>0&&readers<=256,"original reader table invalid");
                                int actualListID=0;
                                for(int i=1;i<=readers;i++){
                                    string reader=SourceName(r);r.ReadInt32();
                                    if(reader.StartsWith("Microsoft.Xna.Framework.Content.ListReader`1[[Microsoft.Xna.Framework.Vector3",StringComparison.Ordinal))actualListID=i;
                                }
                                Require(actualListID==listID,"List<Vector3> reader ID not original source");
                                for(int i=0;i<11;i++){
                                    Entry m=group[i];Require(AsInt(m.Col[4])==i,"wrong physical slot order");
                                    Require((i<10&&m.Col[3]=="LevelModel.CollisionSkin")||(i==10&&m.Col[3]=="LevelModel.CameraMesh"),"wrong native mesh kind");
                                    ValidateOne(r,m,listID,objDir!=null?obj:null,ref objBase);
                                    if(i<10)Require(r.BaseStream.Position==AsInt(group[i+1].Col[6]),"collider mesh serialized stream gap or overlap");
                                    count++;
                                }
                            }
                            if(objDir!=null){
                                objPath=Path.Combine(objDir,src[1].Substring(0,16)+"_"+Path.GetFileNameWithoutExtension(path)+".obj");
                                Require(!File.Exists(objPath),"refusing OBJ collision duplicate");
                                File.WriteAllText(objPath,obj.ToString(),new UTF8Encoding(false));
                                objSha=HashFile(objPath);
                            }
                            status="PASS_ORIGINAL_BYTES_AND_NATIVE_GEOMETRY";success++;meshesChecked+=count;
                        }else{
                            Require(!meshes.ContainsKey(path),"failed closed source has published collider geometry");
                            status="FAIL_CLOSED_UNVERIFIED_PHYSICS_SHA_CHECKED";unverified++;
                        }
                    }catch(Exception ex){status="VALIDATOR_FATAL";err=ex.Message;}
                    outp.WriteLine(path+"\t"+src[1]+"\t"+status+"\t"+count+"\t"+err.Replace('\t',' ')+"\t"+objPath+"\t"+objSha);
                    Console.WriteLine("VERIFY_NATIVE_XNB "+Path.GetFileName(path)+" "+status);
                    if(status=="VALIDATOR_FATAL")throw new InvalidDataException("Independent source verification failed "+path+": "+err);
                }
            }
            Require(sources.Count==131,"original inventory not 131 unique XNB");
            Console.WriteLine("PASS verified="+success+" unverified="+unverified+" slots="+meshesChecked);
            return 0;
        }catch(Exception error){Console.Error.WriteLine("FAIL_CLOSED "+error);return 1;}
    }
}
