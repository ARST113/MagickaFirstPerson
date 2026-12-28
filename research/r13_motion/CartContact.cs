// Static offline reproduction. Calls the unmodified JigLibX detector on
// native collision triangles from this installation. No gameplay or save access.
using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using JigLibX.Geometry;
using JigLibX.Math;
using JigLibX.Collision;

class CartContact : ICollisionFunctor
{
    static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
    private Vector3 velocity;
    private bool hadImpact, airborneReset, groundedReset;

    public unsafe void CollisionNotify(ref CollDetectInfo info, ref Vector3 dir, SmallCollPointInfo* points, int n)
    {
        float impact = Vector3.Dot(-dir, velocity);
        bool floor = dir.Y > 0.7f;
        // CharacterBody.ProcessCollisionPoints, level contact branch.
        // Assume no jump, no collision grace, current scene loaded.
        // default(Damage).AttackProperty == 0, so (0 | Knockback) == Knockback.
        bool skip = false;
        if (impact > 0f) {
            skip = hadImpact;
            hadImpact = true;
        }
        if (!skip && floor) airborneReset = true;
        if (floor) groundedReset = true;
        Console.WriteLine("  slot {0}, points {1}, normal Y={2:F7}, dot={3:E4}, skipped if airborne={4}",
            info.IndexPrim1, n, dir.Y, impact,skip);
    }
    public static void Main(string[] args)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        string[] lines=File.ReadAllLines(args[0]);
        CollisionSkin level = new CollisionSkin(null);
        List<Vector3> v = new List<Vector3>();
        v.Add(Vector3.Zero);
        List<TriangleVertexIndices>[] triangles = new List<TriangleVertexIndices>[3];
        for (int j=0;j<3;j++) triangles[j] = new List<TriangleVertexIndices>();
        int mesh=-1;
        foreach(string line in lines)
        {
            string[] x=line.Split(' ');
            if (x[0]=="o")
            {
                if (x[1]=="camera_mesh") break;
                mesh=int.Parse(x[1].Substring("collision_slot_".Length));
            }
            if (x[0]=="v") v.Add(new Vector3(F(x[1]),F(x[2]),F(x[3])));
            if (x[0]!="f") continue;
            TriangleVertexIndices t = new TriangleVertexIndices();
            t.I0=int.Parse(x[1]); t.I1=int.Parse(x[2]); t.I2=int.Parse(x[3]);
            triangles[mesh].Add(t);
        }
        foreach(List<TriangleVertexIndices> tris in triangles)
        {
            TriangleMesh part = new TriangleMesh();
            part.CreateMesh(v,tris,16,2f);
            level.AddPrimitive(part,1,new MaterialProperties(1f,1f,1f));
        }
        level.ApplyLocalTransform(Transform.Identity);
        CollDetectCapsuleStaticMesh detector = new CollDetectCapsuleStaticMesh();
        for(int i=1;i+6<args.Length;i+=7)
        {
            Vector3 center=new Vector3(F(args[i+1]),F(args[i+2]),F(args[i+3]));
            CartContact probe = new CartContact();
            probe.velocity = new Vector3(F(args[i+4]), F(args[i+5]), F(args[i+6]));
            Vector3 bottom = center - 0.25f * Vector3.Up;
            CollisionSkin capsule = new CollisionSkin(null);
            capsule.AddPrimitive(new Capsule(bottom,Matrix.CreateRotationX(-(float)Math.PI/2f),.75f,.5f),1,new MaterialProperties(0f,0f,0f));
            capsule.ApplyLocalTransform(Transform.Identity);
            Console.WriteLine("{0}: ({1:R}, {2:R}, {3:R})",args[i], center.X,center.Y,center.Z);
            CollDetectInfo info = new CollDetectInfo();
            info.Skin0=capsule;
            info.Skin1=level;
            for (info.IndexPrim1=0;info.IndexPrim1<level.NumPrimitives;info.IndexPrim1++)
                detector.CollDetect(info,.05f,probe);
            if ((args[i]=="millPath" || args[i]=="checkFloor") && (!probe.groundedReset || probe.airborneReset))
                throw new Exception("Expected a second contact skipped after losing floor contact at " + args[i]);
            Console.WriteLine("  ground timer reset if already grounded={0}, if airborne={1}",probe.groundedReset,probe.airborneReset);
        }
    }
}
