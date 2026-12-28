// Read-only geometry checks. All transformed vertices stay in memory.
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using XMat=Microsoft.Xna.Framework.Matrix;

internal static partial class SequentialLevelModelDecoder {
    sealed class LevelPiece {
        public string Name;
        public int Depth;
        public int Frames;
        public Dictionary<string,List<Vector3>> Points = new Dictionary<string,List<Vector3>>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public XMat First, Last;
        public List<XMat> Timeline = new List<XMat>();
        public float Duration;
    }
    sealed class CheckSpot {
        public string Key;
        public Vector3 Point;
        public float Gap=float.PositiveInfinity;
        public string Support="none";
        public void Check(Vector3 a,Vector3 b,Vector3 c,string id) {
            float x=Point.X,z=Point.Z;
            if((x<a.X && x<b.X && x<c.X)||(x>a.X && x>b.X && x>c.X) ||
               (z<a.Z && z<b.Z && z<c.Z)||(z>a.Z && z>b.Z && z>c.Z)) return;
            Vector3 u=b-a,v=c-a,d=Point-a;
            float det=u.X*v.Z-v.X*u.Z;
            if(Math.Abs(det)<.000001f) return;
            float p=(d.X*v.Z-d.Z*v.X)/det, q=(u.X*d.Z-u.Z*d.X)/det;
            if(p<-.00001f || q<-.00001f || p+q>1.00001f) return;
            float step=d.Y-p*u.Y-q*v.Y;
            if(step>=-.20f && step<Gap) {Gap=step;Support=id;}
        }
    }
    static List<CheckSpot> spots;
    static List<LevelPiece> chain=new List<LevelPiece>();
    static LevelPiece active;
    static string SceneName;
    static StreamWriter summary;
    static StreamWriter support;
    static float[] Peek(int count) {
        long o=R.BaseStream.Position; float[] fs=new float[count];
        for (int i=0;i<fs.Length;i++)fs[i]=R.ReadSingle();
        R.BaseStream.Position=o;
        return fs;
    }
    static StreamWriter lights;
    static void ReadLight() {
        long offset=R.BaseStream.Position;
        string light=R.ReadString();
        float[] geo=Peek(6);R.BaseStream.Position+=24;
        int kind=R.ReadInt32(),variation=R.ReadInt32();
        float rad=R.ReadSingle();bool falloff=R.ReadBoolean();
        float[] color=Peek(11);
        lights.WriteLine(String.Join("\t",new object[]{SceneName,light,geo[0],geo[1],geo[2],geo[3],geo[4],geo[5],kind,variation,rad,falloff,color[0],color[1],color[2],color[3],color[4],color[5],color[6],color[7]}));
        R.BaseStream.Position=offset;
    }
    static BinaryWriter lava;
    static void CheckWater(string type,int off,NativeBuffer vb,NativeBuffer ib,int pos,int stride,int triangles) {
        string name=type+"_"+off;
        Vector3[] t=new Vector3[3];
        for(int i=0;i<triangles;i++){
            for(int j=0;j<3;j++){
                int v=Index(ib,3*i+j,name)*stride+pos;
                t[j]=new Vector3(BitConverter.ToSingle(vb.Data,v),BitConverter.ToSingle(vb.Data,v+4),BitConverter.ToSingle(vb.Data,v+8));
            }
            if(SceneName=="ru_s6BF"&&type=="Lava")foreach(var v in t){lava.Write(v.X);lava.Write(v.Y);lava.Write(v.Z);}
            foreach(var s in spots)s.Check(t[0],t[1],t[2],name);
        }
    }
    static void BeginPart(string name,int depth) {
        active=new LevelPiece(){Name=name,Depth=depth};
        if(chain.Count>depth) chain.RemoveRange(depth,chain.Count-depth);
        chain.Add(active);
    }
    static void RecordPoint(string name,byte[] buf,int off) {
        List<Vector3> vs;
        if(!active.Points.TryGetValue(name,out vs)) active.Points.Add(name,vs=new List<Vector3>());
        // AnimatedLevelPart.Update applies the keyframe pose times the parent directly.
        // The serialized XNA Model bone transform is not part of this render path.
        vs.Add(new Vector3(BitConverter.ToSingle(buf,off),BitConverter.ToSingle(buf,off+4),
            BitConverter.ToSingle(buf,off+8)));
    }
    static void RecordHidden(string label) { active.Hidden.Add(label); }
    static void CaptureFrame(int frame,int count,float time) {
        if(active.Depth!=0 && !active.Name.StartsWith("door") && frame!=0 && frame!=count-1)return;
        float[] a=Peek(10);
        XMat m=XMat.CreateScale(a[7],a[8],a[9])*
            XMat.CreateFromQuaternion(new Quaternion(a[3],a[4],a[5],a[6]))*
            XMat.CreateTranslation(a[0],a[1],a[2]);
        active.Timeline.Add(m);
        if(frame==0) active.First=m;
        if(frame==count-1) active.Last=m;
        active.Frames=count;active.Duration=time;
    }
    static void FinishPart() {
        // For each door leaf, include every transform of its animated parent.
        bool middle = active.Timeline.Count>2;
        for(int end=0;end<(middle ? active.Timeline.Count : 2);end++){
            Vector3 lo=new Vector3(float.MaxValue),hi=new Vector3(float.MinValue);
            XMat world=XMat.Identity;
            for(int j=chain.Count-1;j>=0;j--)world*=end==0 ? chain[j].First:chain[j].Last;
            if(middle)world=active.Timeline[end];
            List<XMat> parents=active.Depth==1 && active.Name.StartsWith("door") ? chain[0].Timeline : null;
            if(parents!=null)world*=parents[end==0 ? 0 : parents.Count-1];
            int count=0;
            string label=active.Name+(end==0?"@first":(!middle||end==active.Timeline.Count-1)?"@last":"@key"+end);
            foreach(var pair in active.Points) {
                if(active.Hidden.Contains(pair.Key))continue;
                List<Vector3> p=pair.Value;
                Vector3[] t=new Vector3[3];
                for(int j=0;j<p.Count;j++){
                    var v=Vector3.Transform(p[j],world);
                    lo=Vector3.Min(lo,v);hi=Vector3.Max(hi,v);
                    if(parents!=null)foreach(var parent in parents) {
                        var alt=Vector3.Transform(p[j],active.Timeline[end]*parent);
                        lo=Vector3.Min(lo,alt);hi=Vector3.Max(hi,alt);
                    }
                    t[j%3]=v;
                    if(j%3==2) {
                        ++count;
                        if(!middle||end==0||end==active.Timeline.Count-1)foreach(var s in spots)s.Check(t[0],t[1],t[2],label);
                    }
                }
            }
            summary.WriteLine(String.Join("\t",new object[]{SceneName,label,active.Depth,active.Frames,active.Duration,count,
                lo.X,lo.Y,lo.Z,hi.X,hi.Y,hi.Z}));
        }
    }
    public static void Probe(string root,string research) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        using(lava=new BinaryWriter(File.Create(Path.Combine(research,"dragon-lava.xyz"))))
        using(lights=new StreamWriter(Path.Combine(research,"lights.tsv")))
        using(summary=new StreamWriter(Path.Combine(research,"parts.tsv")))
        using(support=new StreamWriter(Path.Combine(research,"support.tsv"))) {
            lights.WriteLine("model\tid\tx\ty\tz\tdx\tdy\tdz\ttype\tvar\tradius\tfalloff\tcutoff\tsharp\tdr\tdg\tdb\tar\tag\tab");
            summary.WriteLine("model\tpart\tdepth\tframes\ttime\ttriangles\tx0\ty0\tz0\tx1\ty1\tz1");
            support.WriteLine("model\tkey\tx\ty\tz\tgap\tpart");
            foreach(string scene in new[]{"ru_s1","ru_s2","ru_s3","ru_s3s","ru_s4","ru_s4s","ru_s5","ru_s6BF","ew2_s1","ew2_s2"}) {
                SceneName=scene;spots=new List<CheckSpot>();
                foreach(string row in File.ReadAllLines(Path.Combine(research,"spots-"+scene+".tsv"))) {
                    var r=row.Split('\t');
                    spots.Add(new CheckSpot(){Key=r[0],Point=new Vector3(float.Parse(r[1]),float.Parse(r[2]),float.Parse(r[3]))});
                }
                string path=Path.Combine(root,scene.StartsWith("ru_") ? "Ruins":"EndofWorld",(scene=="ew2_s1" ? "ew_s3" : scene)+".xnb");
                string sha=SourceXnb.FileSHA(path);
                OriginalLevel level=SourceXnb.Load(path,sha);
                Current=new Result(); Current.Path=path;Current.ExpectedSha=sha;Current.SourceSha=sha;
                Contexts.Clear(); PartSerial=0; Readers=null; R=null; chain.Clear();
                using(Trace = new StreamWriter(Stream.Null)) {
                    ReadHeader(level.expanded); LevelModel();
                    Require(Current.Status=="EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF" &&
                        R.BaseStream.Position==R.BaseStream.Length && Current.BiTreeRoots==level.roots.Count,
                        "incomplete sequential parse");
                }
                Console.WriteLine("{0} parts={1} animated collisions={2} animated nav={3} lights={4}",scene,
                    Current.TotalAnimatedParts,Current.AnimatedCollisions,Current.AnimatedNavMeshes,Current.Lights);
                foreach(var s in spots)support.WriteLine(String.Join("\t",new object[]{
                    SceneName,s.Key,s.Point.X,s.Point.Y,s.Point.Z,s.Gap,s.Support}));
            }
        }
    }
}
internal static class WorldSurvey {
    static void Main(string[] args){SequentialLevelModelDecoder.Probe(args[0],args[1]);}
}



