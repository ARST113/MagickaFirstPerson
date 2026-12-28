using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
class Functional {
    static Assembly game,mod,mock;
    static string root,build;
    static Type hooks;
    static int checks;
    const BindingFlags Any=BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Assembly Resolve(object sender,ResolveEventArgs ev) {
        string name=new AssemblyName(ev.Name).Name;
        if(name=="Magicka")return game;
        if(name=="MagickaFirstPerson")return mod;
        if(name=="PolygonHead")return Assembly.LoadFrom(Path.Combine(build,"PolygonHead.FPS.staged.dll"));
        string lib=Path.Combine(root,name+".dll");
        return File.Exists(lib)?Assembly.LoadFrom(lib):null;
    }
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);checks++;}
    static void Jit(MethodBase method) {
        RuntimeHelpers.PrepareMethod(method.MethodHandle);
        Console.WriteLine("JIT {0}::{1}",method.DeclaringType,method.Name);
    }
    static void Load() {
        ProcessStartInfo psi=new ProcessStartInfo("Inspect.exe","\""+Path.Combine(build,"Magicka.FPS.staged.exe")+"\"");
        psi.UseShellExecute=false;psi.RedirectStandardOutput=true;psi.CreateNoWindow=true;
        using(Process p=Process.Start(psi))
        using(BinaryReader input=new BinaryReader(p.StandardOutput.BaseStream)) {
            byte[] data=input.ReadBytes(input.ReadInt32());
            byte[] test=input.ReadBytes(input.ReadInt32());
            p.WaitForExit();Check(p.ExitCode==0,"IL inspector");
            game=Assembly.Load(data);
            mod=Assembly.LoadFrom("MagickaFirstPerson.dll");
            mock=Assembly.Load(test);
        }
        hooks=mod.GetType("MagickaFirstPerson.RuntimeHooks",true);
        Jit(hooks.GetMethod("VisibleWorldIndicators",Any));
    }
    static void Flags(int flags){
        hooks.GetField("sEnabled",Any).SetValue(null,(flags&1)!=0);
        hooks.GetField("sRenderActive",Any).SetValue(null,(flags&2)!=0);
        hooks.GetField("sRemapped",Any).SetValue(null,(flags&4)!=0);
    }
    static Matrix View(Vector3 direction) {
        return Matrix.CreateLookAt(Vector3.Zero,direction,Vector3.Up) *
            Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(78f),800f/450f,.15f,500f);
    }
    sealed class Channel {
        public readonly bool Bars;
        public readonly Type Type;
        public readonly object Obj;
        public readonly Vector3[] Original;
        public readonly Vector3[] World;
        public readonly Vector3[] Scales;
        public readonly Vector4[] Colors;
        public readonly Vector2[] Details;
        public readonly Vector2[] Numbers;
        public readonly int Size;
        public object Read(string f){return Type.GetField(f,Any).GetValue(Obj);}
        public void Write(string f,object v){Type.GetField(f,Any).SetValue(Obj,v);}
        public Channel(string owner, int size, int pattern) {
            Type=mock.GetType(owner,true);
            Bars=owner.IndexOf("Healthbars")>=0;
            Obj=Activator.CreateInstance(Type,true);
            World=(Vector3[])Read("mWorldPositions");
            Scales=(Vector3[])Read("mScales"); Colors=(Vector4[])Read("mColors");
            Details=(Vector2[])Read(Bars?"mOffsets":"mValues");
            if(!Bars) Numbers=(Vector2[])Read("mPositions");
            for(int i=0;i<World.Length;i++){
                float z=pattern==0 ? -8f : pattern==1 ? 8f : pattern==2 ? (i%2==0 ? 8f:-8f) :
                    pattern==3 ? (i>=40 && i<80 ? -8f : 8f) :
                    pattern==4 ? (i<40 ? -8f : 8f) : 8f;
                World[i]=new Vector3(i*.0001f,.1f,z);
                Scales[i]=new Vector3(i/1024f,i+4,i-4);
                Colors[i]=new Vector4(.1f,i+1,i+7,i/2048f);
                Details[i]=new Vector2(i,.8f);
                if(!Bars)Numbers[i]=new Vector2(i+3,-2*i);
            }
            if(pattern==5) {
                World[0]=new Vector3(0,0,-12);
                World[1]=new Vector3(0,0,0);
                World[2]=new Vector3(0,0,.1f);
                World[3]=new Vector3(0,0,.16f);
                World[4]=new Vector3(0,0,501);
                World[5]=new Vector3(1000,0,8);
                World[6]=new Vector3(0,0,float.NaN);
            }
            Original=(Vector3[])World.Clone();
            Size=size;
            Write(Bars?"mHealthbarsToDraw":"mNrOfNumbers",size);
        }
        public void Prepare(Matrix matrix) {
            MethodInfo pre=Type.GetMethod("PreRenderUpdate",Any);
            object channel=Enum.ToObject(pre.GetParameters()[0].ParameterType,0);
            pre.Invoke(Obj,new object[]{channel,.016f,matrix,Vector3.Zero,Vector3.UnitZ});
            Check(matrix.Equals((Matrix)Read("mFpsIndicatorProjection")),"wrong channel matrix");
        }
        public void Draw(int expected,int batches) {
            Write("Observed",0);Write("Submissions",0);
            Type.GetMethod("Draw",Any).Invoke(Obj,new object[]{.016f});
            Check((int)Read("Observed")==expected,"visible "+Read("Observed")+" expected "+expected);
            Check((int)Read("Submissions")==batches,"submitted "+Read("Submissions")+" batches expected "+batches);
            Check((int)Read(Bars?"mHealthbarsToDraw":"mNrOfNumbers")==Size,"original count mutated");
            for(int i=0;i<World.Length;i++)
                Check((Original[i]==World[i] || (float.IsNaN(Original[i].Z) && float.IsNaN(World[i].Z))) &&
                    Scales[i].Y==i+4 && Colors[i].Y==i+1 && Details[i].X==i &&
                    (Bars||Numbers[i].X==i+3),"original arrays mutated");
        }
        public void Verify(params int[] order) {
            Vector3[] s=(Vector3[])Read("mBatchScales");
            Vector4[] c=(Vector4[])Read("mBatchColors");
            Vector2[] d=(Vector2[])Read(Bars?"mBatchOffsets":"mBatchValues");
            Array p=(Array)Read("mBatchPositions");
            for(int i=0;i<order.Length;i++){
                int k=order[i];
                Check(s[i]==Scales[k] && c[i]==Colors[k] && d[i]==Details[k],"mismatched value, tint, fade or scale");
                Check(Bars ? (Vector3)p.GetValue(i)==World[k] : (Vector2)p.GetValue(i)==Numbers[k],"mismatched position");
            }
        }
    }
    static void Captures(string owner) {
        Channel sample=new Channel(owner,1,1);
        int hidden=0,shown=0;
        foreach(string row in File.ReadAllLines("anchors.tsv")) {
            string[] cells=row.Split('\t');
            float[] x=new float[11];
            for(int i=0;i<x.Length;i++)x[i]=float.Parse(cells[i+1],System.Globalization.CultureInfo.InvariantCulture);
            Vector3 eye=new Vector3(x[0],x[1],x[2]);
            Vector3 d=new Vector3(x[3],x[4],x[5]);
            sample.World[0]=sample.Original[0]=new Vector3(x[6],x[7],x[8]);
            Matrix vp=Matrix.CreateLookAt(eye,eye+d,Vector3.Up)*Matrix.CreatePerspectiveFieldOfView(x[9],800f/450f,.15f,500f);
            sample.Prepare(vp);
            int keep=(int)x[10];
            sample.Draw(keep,keep);
            if(keep==1)shown++;else hidden++;
            Flags(0);sample.Draw(1,1);
            Flags(7);
        }
        Check(hidden==10 && shown==6,"expected ten rear and six forward indicators");
        Console.WriteLine("PASS {0} mirrored {1}, visible {2}, native toggle at each captured pose",owner,hidden,shown);
    }
    static void Test(string name) {
        string owner="Magicka.GameLogic.UI."+name+"+RenderData";
        Type real=game.GetType(owner,true);
        Jit(real.GetMethod("PreRenderUpdate",Any));
        Jit(real.GetMethod("Draw",Any));
        Matrix forward=View(Vector3.UnitZ), reverse=View(-Vector3.UnitZ);
        Channel a=new Channel(owner,5,2);
        Channel b=new Channel(owner,5,2);
        a.Prepare(forward); b.Prepare(reverse);
        for(int s=0;s<7;s++){
            Flags(s);a.Draw(5,1);a.Verify(0,1,2,3,4);
        }
        Flags(7);
        a.Draw(3,1);a.Verify(0,2,4);
        b.Draw(2,1);b.Verify(1,3);
        a.Prepare(reverse);a.Draw(2,1);a.Verify(1,3);
        a.Prepare(Matrix.Identity);a.Draw(5,1);a.Verify(0,1,2,3,4);
        a.Prepare(forward);a.Draw(3,1);a.Verify(0,2,4);
        Flags(0);a.Draw(5,1);a.Verify(0,1,2,3,4);
        Flags(7);
        a=new Channel(owner,5,0);a.Prepare(forward);a.Draw(0,0);
        a.Prepare(reverse);a.Draw(5,1);a.Verify(0,1,2,3,4);
        a=new Channel(owner,7,5);a.Prepare(forward);a.Draw(2,1);a.Verify(3,5);
        a=new Channel(owner,41,4);a.Prepare(forward);a.Draw(1,1);a.Verify(40);
        a=new Channel(owner,81,3);a.Prepare(forward);a.Draw(41,2);a.Verify(80);
        foreach (int i in new int[]{0,1,2,37,39,40,41,55,79,80,81,100,147,229,488,510,511,512,1024}) {
            if(i>512 && name=="Healthbars")continue;
            a=new Channel(owner,i,1);a.Prepare(forward);a.Draw(i,(i+39)/40);
            a=new Channel(owner,i,0);a.Prepare(forward);a.Draw(0,0);
            a=new Channel(owner,i,2);a.Prepare(forward);a.Draw((i+1)/2,(i+39)/40);
        }
        Captures(owner);
        Console.WriteLine("PASS {0} actual loop, batches, channels, reversed view, native fallback",name);
    }
    static int Main(string[] args) {
        try {
            build=Path.GetFullPath(args[0]);root=Path.GetFullPath(args[1]);
            AppDomain.CurrentDomain.AssemblyResolve+=new ResolveEventHandler(Resolve);
            Load();Test("Healthbars");Test("FloatingTextManager");
            Console.WriteLine("PASS {0} assertions, no game main, rendering, input or file writes.",checks);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

