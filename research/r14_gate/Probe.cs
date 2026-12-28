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
        
        float[] a=Peek(10);
        XMat m=XMat.CreateScale(a[7],a[8],a[9])*
            XMat.CreateFromQuaternion(new Quaternion(a[3],a[4],a[5],a[6]))*
            XMat.CreateTranslation(a[0],a[1],a[2]);
        if(chain[0].Name=="gate") File.AppendAllText("frames.tsv",active.Name+"\t"+time+"\t"+string.Join("\t",a)+"\n");
        if(frame==0) active.First=m;
        if(frame==count-1) active.Last=m;
        active.Frames=count;active.Duration=time;
    }
    static void FinishPart() {
        for(int end=0;end<2;end++){
            Vector3 lo=new Vector3(float.MaxValue),hi=new Vector3(float.MinValue);
            XMat world=XMat.Identity;
            for(int j=chain.Count-1;j>=0;j--)world*=end==0 ? chain[j].First:chain[j].Last;
            int count=0;
            string label=active.Name+(end==0?"@first":"@last");
            foreach(var pair in active.Points) {
                if(active.Hidden.Contains(pair.Key))continue;
                if(end==0 && chain[0].Name=="gate"){
                    using(var w=new StreamWriter("leaves.tsv",true)){
                      foreach(var vtx in pair.Value) w.WriteLine("{0} {1} {2:R} {3:R} {4:R}",active.Name,pair.Key,vtx.X,vtx.Y,vtx.Z);
                    }
                }
                List<Vector3> p=pair.Value;
                Vector3[] t=new Vector3[3];
                for(int j=0;j<p.Count;j++){
                    var v=Vector3.Transform(p[j],world);
                    lo=Vector3.Min(lo,v);hi=Vector3.Max(hi,v);
                    t[j%3]=v;
                    if(j%3==2) {
                        ++count;
                        foreach(var s in spots)s.Check(t[0],t[1],t[2],label);
                    }
                }
            }
            summary.WriteLine(String.Join("\t",new object[]{SceneName,label,active.Depth,active.Frames,active.Duration,count,
                lo.X,lo.Y,lo.Z,hi.X,hi.Y,hi.Z}));
        }
    }
    public static void Probe(string root,string research) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        using(summary=new StreamWriter(Path.Combine(research,"parts.tsv")))
        using(support=new StreamWriter(Path.Combine(research,"support.tsv"))) {
            summary.WriteLine("model\tpart\tdepth\tframes\ttime\ttriangles\tx0\ty0\tz0\tx1\ty1\tz1");
            support.WriteLine("model\tkey\tx\ty\tz\tgap\tpart");
            foreach(string scene in new[]{"bf_s3"}) {
                SceneName=scene;spots=new List<CheckSpot>();
                foreach(string row in File.ReadAllLines(Path.Combine(research,"spots-"+scene+".tsv"))) {
                    var r=row.Split('\t');
                    spots.Add(new CheckSpot(){Key=r[0],Point=new Vector3(float.Parse(r[1]),float.Parse(r[2]),float.Parse(r[3]))});
                }
                string path=Path.Combine(root,scene+".xnb");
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
    static void Main(string[] args){SequentialLevelModelDecoder.Probe(args[0],args[1]);
 string tex=Path.Combine(args[0],"../Textures/Object/Structure/orc_fort00_0.xnb"); SourceXnb.Load(tex, SourceXnb.FileSHA(tex));}
}

