using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FirstPersonMod.Research.Hands;
using G = System.Drawing;
class OpenHands
{
    static int checks;
    static void Check(bool ok,string s) { if(!ok) throw new Exception(s); ++checks; }
    static void Render(G.Bitmap img,float[,] depth,List<VertexPositionColor> v,List<short> indices,Matrix world,int side)
    {
        Vector3[] p=new Vector3[v.Count];
        for(int i=0;i<v.Count;i++)
        {
            Vector3 a=Vector3.Transform(v[i].Position,world);
            Check(a.LengthSquared()<64f,"invalid position");
            float z=-a.Z;
            float f=720f/(float)Math.Tan(Math.PI/5.0);
            p[i]=new Vector3(1280+a.X*f/z-side*425-680,720-a.Y*f/z-825,z);
        }
        Check(indices.Count%3==0,"triangles");
        for(int i=0;i<indices.Count;i+=3)
        {
            Vector3 a=p[indices[i]],b=p[indices[i+1]],c=p[indices[i+2]];
            if(a.Z<.001f || b.Z<.001f || c.Z<.001f)continue;
            Vector3 x=b-a, y=c-a;
            float det=x.X*y.Y-x.Y*y.X;
            if(Math.Abs(det)<.01f)continue;
            Vector3 low=Vector3.Min(Vector3.Min(a,b),c),high=Vector3.Max(Vector3.Max(a,b),c);
            for(int r=Math.Max((int)low.Y,0);r<Math.Min(img.Height,high.Y+1);r++)
            for(int k=Math.Max((int)low.X,0);k<Math.Min(img.Width,high.X+1);k++)
            {
                float u=((k-a.X)*y.Y-(r-a.Y)*y.X)/det,w=(x.X*(r-a.Y)-x.Y*(k-a.X))/det;
                if(u<0 || w<0 || u+w>1)continue;
                float z=a.Z+u*x.Z+w*y.Z;
                if(depth[k,r]!=0f && depth[k,r]<z)continue;
                depth[k,r]=z;
                Vector3 rgb=v[indices[i]].Color.ToVector3()*(1-u-w)+v[indices[i+1]].Color.ToVector3()*u+v[indices[i+2]].Color.ToVector3()*w;
                img.SetPixel(k,r,G.Color.FromArgb((int)(255*rgb.X),(int)(255*rgb.Y),(int)(255*rgb.Z)));
            }
        }
    }
    static void Main(string[] args)
    {
        G.Bitmap img=new G.Bitmap(1200,615);
        using(G.Graphics g=G.Graphics.FromImage(img))g.Clear(G.Color.FromArgb(110,120,125));
        float[,] depths=new float[1200,615];
        foreach(int side in new int[]{-1,1})
        {
            bool left=side==-1;
            ClosedGrip.Shape hand=new ClosedGrip.Shape(left,false,true);
            RobeSleeve.Shape cloth=new RobeSleeve.Shape(left,new Vector3(.02f,.22f,.95f));
            foreach(short j in hand.I) Check(j>=0 && j<hand.V.Count,"invalid index");
            float maxZ=0f;
            foreach(VertexPositionColor q in hand.V) {
                Check(q.Position.LengthSquared()<.1f,"unbounded");
                maxZ=Math.Max(maxZ,q.Position.Z);
            }
            Check(maxZ>.090f,"wrist must enter lining");
            Vector3 socket=new Vector3(side*.890f,1.358f,-.087f),wrist=new Vector3(side*.793f,1.358f,-.065f),
                shoulder=new Vector3(side*.287f,1.358f,-.039f);
            Vector3 arm=Vector3.Normalize(shoulder-socket), aim=Vector3.Normalize(new Vector3(side*.60f,-1,.64f));
            Matrix turn=Matrix.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(arm,aim)),(float)Math.Acos(Vector3.Dot(arm,aim)));
            Matrix fabric=Matrix.CreateTranslation(-socket)*turn*Matrix.CreateTranslation(.84f*side,-.57f,-1.24f);
            Matrix cuff=RobeSleeve.Frame(fabric,wrist,shoulder);
            Render(img,depths,cloth.V,cloth.I,cuff,side);
            Matrix open=RobeSleeve.OpenHandFrame(cuff,Vector3.Transform(wrist,fabric),left);
            Render(img,depths,hand.V,hand.I,open,side);
            // Forearm stretch and rotation must not scale or pull the glove.
            for(int step=0;step<121;step++)
            {
                Matrix pose=fabric*Matrix.CreateRotationX((step-60)*.015f)*
                    Matrix.CreateRotationZ(side*step*.013f);
                Vector3 joint=Vector3.Transform(wrist,pose);
                Matrix rim=RobeSleeve.Frame(pose,wrist,shoulder);
                rim.Backward*=1f+step/80f;
                Matrix frame=RobeSleeve.OpenHandFrame(rim,joint,left);
                Check(Vector3.Distance(frame.Translation,joint)<.00001f,"wrist drift");
                Check(Math.Abs(frame.Determinant()-1f)<.0001f,"hand stretch");
                Vector3 inside=Vector3.Transform(new Vector3(0,0,.077f),frame)-rim.Translation;
                Check(Vector3.Dot(inside,rim.Backward)>0f,"exposed wrist");
            }
        }
        if(args.Length>0) img.Save(args[0],G.Imaging.ImageFormat.Png);
        img.Dispose();
        Console.WriteLine("PASS open gloves and paired sleeves, {0} checks",checks);
    }
}
