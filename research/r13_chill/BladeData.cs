// Numeric camera-space measurements on installed XNB4 data.
// No graphics device, game startup, image writes or extracted meshes.
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

using Microsoft.Xna.Framework;
using FirstPersonMod.Research.Hands;
using System.Linq;
internal static partial class BladeProbe {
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

    static void Check(bool ok,string why) { if(!ok) throw new InvalidDataException(why); }
    static int Read(BinaryReader br) { return XnbTextureDecode.Read7Bit(br); }
    static Vector3 V(BinaryReader r) { return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()); }
    static string Named(BinaryReader br) { int id=Read(br); return id==0 ? "" : br.ReadString(); }
    static Matrix Rotation(Vector3 from,Vector3 to) {
        if (from.LengthSquared() < .00001f || to.LengthSquared() < .00001f)
            return Matrix.Identity;
        from.Normalize();
        to.Normalize();
        Vector3 axis = Vector3.Cross(from, to);
        float dot = MathHelper.Clamp(Vector3.Dot(from,to), -1f, 1f);
        if (axis.LengthSquared() < .000001f) {
            if (dot > 0) return Matrix.Identity;
            axis = Vector3.Cross(from, Math.Abs(from.X)<.8f ? Vector3.UnitX : Vector3.UnitY);
        }
        axis.Normalize();
        return Matrix.CreateFromAxisAngle(axis, (float)Math.Acos(dot));
    }
    static readonly string[] labels = "Default,Thrust_Fast,Thrust_Medium,Thrust_Slow,Crush_Fast,Crush_Medium,Crush_Slow,Slash_Fast,Slash_Medium,Slash_Slow,Throw_Fast,Throw_Medium,Throw_Slow,Unarmed,Handgun,Rifle,Machinegun,Heavy,Staff".Split(',');
    static string ReadItem(byte[] data,out string id,out string label) {
        using(BinaryReader br=new BinaryReader(new MemoryStream(data))) {
            int readers=Read(br);
            var types=new List<string>();
            for(int i=0;i<readers;i++) {types.Add(br.ReadString());br.ReadInt32();}
            Read(br);Check(types[Read(br)-1].Contains("ItemReader"),"ItemReader");
            id=br.ReadString();label=br.ReadString();br.ReadString();
            int sounds=br.ReadInt32();
            Check(sounds>=0 && sounds<128,"sounds");
            for(int i=0;i<sounds;i++){br.ReadString();br.ReadInt32();}
            br.ReadBoolean();br.ReadBoolean();br.ReadInt32();int code=br.ReadByte();
            return code<labels.Length?labels[code]:"extended_"+code;
        }
    }
    class ModelData {
        public string item,model,diffuse,category,label,id;
        public List<Vector3> coords=new List<Vector3>();
        public List<Vector2> uv=new List<Vector2>();
        public Vector3 attach, color;
        public string reader,meshName;
        public int vertexStride;
        public List<int> idx=new List<int>();
        public void ReadModel(string file) {
            byte[] data=Payload(file);
            using(BinaryReader br=new BinaryReader(new MemoryStream(data))) {
                int readers=Read(br);
                List<string> types=new List<string>();
                for(int i=0;i<readers;i++) {types.Add(br.ReadString());br.ReadInt32();}
                int shared=Read(br),root=Read(br)-1;
                Check(types[root].Contains(".ModelReader"),"not model");
                int bones=br.ReadInt32();
                Check(bones>0&&bones<255,"bones");
                for(int i=0;i<bones;i++) {
                    string name=Named(br);
                    br.BaseStream.Position+=48;
                    Vector3 p=V(br);
                    if(String.Equals(name,"attach0",StringComparison.OrdinalIgnoreCase)) attach=p;
                    br.ReadSingle();
                }
                for(int i=0;i<bones;i++) {
                    br.ReadByte();
                    int children=br.ReadInt32();
                    Check(children>=0&&children<bones,"children");
                    br.BaseStream.Position+=children;
                }
                int declarations=br.ReadInt32();
                Check(declarations>0 && declarations<20,"declarations:"+declarations+"@"+br.BaseStream.Position);
                for(int d=0;d<declarations;d++) {
                    Check(types[Read(br)-1].Contains("VertexDeclarationReader"),"declaration reader");
                    int n=br.ReadInt32();Check(n>0&&n<20,"elements");
                    br.BaseStream.Position+=8*n;
                }
                int meshes=br.ReadInt32(); Check(meshes>0&&meshes<50,"meshes");
                for(int m=0;m<meshes;m++) {
                    meshName=Named(br); int parent=br.ReadByte();br.BaseStream.Position+=16;
                    Check(types[Read(br)-1].Contains("VertexBufferReader"),"VB");
                    int length=br.ReadInt32();long start=br.BaseStream.Position;
                    br.BaseStream.Position+=length;
                    Check(types[Read(br)-1].Contains("IndexBufferReader"),"IB");
                    bool shortIndices=br.ReadBoolean(); int ib=br.ReadInt32();for(int k=0;k<ib/(shortIndices?2:4);k++)idx.Add(shortIndices?(int)br.ReadUInt16():br.ReadInt32());
                    Check(Read(br)==0,"tag");
                    int parts=br.ReadInt32();
                    Check(parts>0 && parts<128,"part count "+parts+"@"+br.BaseStream.Position.ToString("X"));
                    for(int i=0;i<parts;i++){
                        int offset=br.ReadInt32(),first=br.ReadInt32(),vertices=br.ReadInt32(),
                            indices=br.ReadInt32(),tris=br.ReadInt32();
                        int decl=br.ReadInt32();int tag=Read(br);int fx=Read(br);
                        Check(vertices>0 && vertices<50000 && offset==0 && first==0 && parts==1 && ib>=tris*3*(shortIndices?2:4),"multi");
                        int stride=length/vertices;vertexStride=stride; Check(stride*vertices==length && stride>=32,"stride");
                        long next=br.BaseStream.Position;
                        for(int k=0;k<vertices;k++){
                            br.BaseStream.Position=start+stride*k;
                            coords.Add(V(br)); V(br); uv.Add(new Vector2(br.ReadSingle(),br.ReadSingle()));
                        }
                        br.BaseStream.Position=next;
                    }
                }
                Check(br.ReadByte()>0,"root");Check(Read(br)==0,"tag2");
                int readerId=Read(br);
                reader=types[readerId-1].Split(',')[0].Split('.').Last();
                if(!reader.Contains("RenderDeferredEffect")) return;
                float alpha=br.ReadSingle(),other=br.ReadSingle(); br.ReadBoolean();br.ReadBoolean();br.ReadString();
                bool disable=br.ReadBoolean(),mask=br.ReadBoolean();
                color=V(br);
                br.BaseStream.Position+=20;
                diffuse=br.ReadString();
            }
        }
        public List<Vector3> Oriented(){
            Matrix align=Rotation(attach.LengthSquared()<.0025f?Vector3.Up:attach,Vector3.Up);
            return coords.Select(p=>Vector3.TransformNormal(p,align)).ToList();
        }
    }
    static IEnumerable<ModelData> GetModels(string content) {
        foreach (string file in Directory.GetFiles(Path.Combine(content,"Data","Items","Wizard"),"weapon*.xnb").OrderBy(p=>p)) {
            string item=Path.GetFileNameWithoutExtension(file);
            byte[] data=Payload(file);
            MatchCollection matches=Regex.Matches(Encoding.ASCII.GetString(data),@"(?i)Models\\(?<part>[a-zA-Z0-9_]+\\[a-zA-Z0-9_]+)");
            if(matches.Count==0) continue;
            string name=matches[matches.Count-1].Groups["part"].Value;
            string path=Path.Combine(content,"Models", name+".xnb");
            ModelData model=new ModelData{item=item,model=Path.GetFileNameWithoutExtension(name)};
            model.category=ReadItem(data,out model.id,out model.label);
            try{model.ReadModel(path);}
            catch(Exception e){Console.WriteLine("SKIP {0} {1}",item,e.Message);continue;}
            yield return model;
        }
    }
    static float Height(float maxSlope,float degrees) {
        return 225f*(1f-maxSlope/(float)Math.Tan(MathHelper.ToRadians(degrees)*.5f));
    }
    static float Highest(Vector3[] vertices,Matrix grip) {
        float top=-5;
        foreach(Vector3 p in vertices) {
            Vector3 a=Vector3.Transform(p,grip);
            if(a.Z<-.1f) top=Math.Max(top,a.Y/-a.Z);
        }
        return top;
    }
    static IEnumerable<NativeFirstPersonAnimationTransform> Motion(string path,int steps) {
        var sim=new NativeFirstPersonAnimation();
        var input=new NativeFirstPersonAnimationInput{Grounded=true,DeltaSeconds=1f/60f};
        var pose=new NativeFirstPersonAnimationPose();
        input.HorizontalSpeed=path=="idle"?0f:path=="walk"?2f:path=="run"?9f:5f;
        for(int i=0;i<steps;i++){
            int t=i%120;
            if(path=="cast")input.Casting=t<70;
            if(path=="turn"||path=="jump"){
                input.Strafe=(float)Math.Sin(.03f*i);
                input.ViewYaw=(float)Math.Sin(i*.086f)*2f;
                input.ViewPitch=(float)Math.Cos(i*.07f)*1.12f;
            }
            if(path=="jump"){
                input.Grounded=t>=48;
                input.Jumping=t<48;
                input.VerticalVelocity=t<48?7.84f-19.6f*t/60f:0;
            }
            Check(sim.Update(ref input,ref pose),"animation");
            yield return pose.RightHand;
        }
    }

}
