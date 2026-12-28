using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using JigLibX.Collision;
using JigLibX.Geometry;
using JigLibX.Math;
internal class BoundsProbe {
    static float F(string[] a,int i){return float.Parse(a[i],CultureInfo.InvariantCulture);}
    static CollisionSkin ReadSkin(string file) {
        CollisionSkin s=new CollisionSkin(null);
        List<Vector3>[] vertices=new List<Vector3>[10];
        List<TriangleVertexIndices>[] ids=new List<TriangleVertexIndices>[10];
        for(int i=0;i<10;i++) {vertices[i]=new List<Vector3>();ids[i]=new List<TriangleVertexIndices>();}
        int baseVertex=1,slot=-1;
        foreach(string row in File.ReadAllLines(file)){
            string[] a=row.Split(' ');
            if(a[0]=="o"){
                if(slot!=-1)baseVertex+=vertices[slot].Count;
                if(a[1]=="camera_mesh")break;
                slot=int.Parse(a[1].Substring("collision_slot_".Length));
            }
            if(a[0]=="v")vertices[slot].Add(new Vector3(F(a,1),F(a,2),F(a,3)));
            if(a[0]=="f"){
                TriangleVertexIndices t=new TriangleVertexIndices();
                t.I0=int.Parse(a[1])-baseVertex; t.I1=int.Parse(a[2])-baseVertex; t.I2=int.Parse(a[3])-baseVertex;
                ids[slot].Add(t);
            }
        }
        for(int i=0;i<10;i++){
            TriangleMesh m=new TriangleMesh();
            m.CreateMesh(vertices[i],ids[i],16,2f);
            s.AddPrimitive(m,1,new MaterialProperties(1f,1f,1f));
            Console.WriteLine("Slot {0} {1}/{2} native bbox {3} .. {4}",i,vertices[i].Count,ids[i].Count,m.GetBoundingBox().MinPos,m.GetBoundingBox().MaxPos);
        }
        s.ApplyLocalTransform(Transform.Identity);
        return s;
    }
    static void Main(string[] args){
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        CollisionSkin s=ReadSkin(args[0]);
        if (!(Math.Abs(s.WorldBoundingBox.Min.Y+21.58985f)<.0001f)) throw new Exception("Unexpected terrain bounds"); Console.WriteLine("Skin after ApplyLocalTransform: min={0} max={1}",s.WorldBoundingBox.Min,s.WorldBoundingBox.Max);
    }
}
