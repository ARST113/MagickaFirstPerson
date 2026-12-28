// Static collision probes. Uses only JigLibX, XNA and existing local collision data.
// Fixture coordinates are already in the horizontal island's local frame.
using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using JigLibX.Geometry;
using JigLibX.Math;
using JigLibX.Physics;
using System.Reflection;
using JigLibX.Collision;

class EdgeProbe : ICollisionFunctor
{
    static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
    int count,up,wall;
    float block;
    Vector3 course;
    Vector3 avg;
    float maxDepth=-1;
    public unsafe void CollisionNotify(ref CollDetectInfo info, ref Vector3 dir, SmallCollPointInfo* points, int n) {
        count+=n;
        if(dir.Y>.7f)up+=n;
        if(Math.Abs(dir.Y)<.01f)wall+=n;
        block=Math.Max(block,-Vector3.Dot(dir,course));
        for(int i=0;i<n;i++)maxDepth=Math.Max(maxDepth,points[i].InitialPenetration);
        avg+=n*dir;
    }
    static CollisionSkin Island(string path,string name) {
        CollisionSkin level = new CollisionSkin(null);
        List<Vector3> v = new List<Vector3>();
        List<TriangleVertexIndices> tris = new List<TriangleVertexIndices>();
        foreach(string row in File.ReadAllLines(path)) {
            string[] x=row.Split('\t');
            if(x[0]!=name)continue;
            TriangleVertexIndices t = new TriangleVertexIndices();
            t.I0=v.Count;
            t.I1=v.Count+1;
            t.I2=v.Count+2;
            for(int j=1;j<10;j+=3)v.Add(new Vector3(F(x[j]),F(x[j+1]),F(x[j+2])));
            tris.Add(t);
        }
        if(tris.Count==0)throw new InvalidDataException(name);
        TriangleMesh part = new TriangleMesh();
        part.CreateMesh(v,tris,16,2f);
        level.AddPrimitive(part,1,new MaterialProperties(.1f,1f,1f));
        level.ApplyLocalTransform(Transform.Identity);
        return level;
    }
    public static void Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        CollisionSkin[] skins={null, Island(args[0],"island1"), Island(args[0],"island2")};
        // Instantiate only the original geometry detector registered by PhysicsManager.
        // No entry point, configuration, save access, rendering or game state.
        Assembly a=Assembly.Load(File.ReadAllBytes(args[3]));
        Type t=a.GetType("Magicka.Physics.CustomCapsuleStaticMesh",true);
        DetectFunctor detector=(DetectFunctor)Activator.CreateInstance(t,true);
        int n=0;
        using(StreamWriter w = File.CreateText(args[2])) {
            w.WriteLine("key\tisland\tx\ty\tz\tcontacts\tnx\tny\tnz\tup\tmaxDepth\tupCount\twallCount\tblock");
            foreach(string row in File.ReadAllLines(args[1])) {
                string[] x=row.Split('\t');
                int j=int.Parse(x[1]);
                Vector3 center=new Vector3(F(x[2]),F(x[3]),F(x[4]));
                Vector3 bottom = center - 0.25f * Vector3.Up;
                Body wizard = new Body();
                CollisionSkin capsule = new CollisionSkin(wizard);
                capsule.AddPrimitive(new Capsule(bottom,Matrix.CreateRotationX(-(float)Math.PI/2f),.75f,.5f),1,new MaterialProperties(0f,0f,0f));
                capsule.ApplyLocalTransform(Transform.Identity);
                CollDetectInfo info = new CollDetectInfo();
                info.Skin0=capsule;
                info.Skin1=skins[j];
                EdgeProbe probe=new EdgeProbe();
                probe.course=x.Length>6 ? new Vector3(F(x[5]),0,F(x[6])) : Vector3.Zero;
                wizard.Velocity=probe.course*3.375f;
                detector.CollDetect(info,.05f,probe);
                Vector3 d=probe.avg;
                if(d.LengthSquared()>.00001f)d.Normalize();
                w.WriteLine("{0}\t{1}\t{2:F6}\t{3:F6}\t{4:F6}\t{5}\t{6:F6}\t{7}\t{8}\t{9:F6}",String.Join("\t",x,0,5),probe.count,d.X,d.Y,d.Z,probe.up>0,probe.maxDepth,probe.up,probe.wall,probe.block);
                n++;
            }
        }
        Console.WriteLine("PASS Magicka.Physics.CustomCapsuleStaticMesh contacts evaluated at {0} local positions",n);
    }
}
