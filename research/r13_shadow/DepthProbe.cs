using System;
using System.Globalization;
using Microsoft.Xna.Framework;

// CPU probe only. XNA 3.1 camera matrices, then the arithmetic used by the
// RestoreDepth vertex and pixel shaders. No XNA device or window created.
class DepthProbe
{
    static Vector3 FarRay(float x,float y,Matrix inverse,Vector3 position)
    {
        Vector4 far=Vector4.Transform(new Vector4(x,y,1,1),inverse);
        return (new Vector3(far.X,far.Y,far.Z)/far.W-position)*.002f;
    }

    static float Depth(Vector3 p,Matrix vp)
    {
        Vector4 clip=Vector4.Transform(new Vector4(p,1f),vp);
        return clip.Z/clip.W;
    }

    static void Main(string[] args)
    {
        CultureInfo c=CultureInfo.InvariantCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture=c;
        float[] p=Array.ConvertAll<string,float>(args,delegate(string s){return float.Parse(s,c);});
        Vector3 position=new Vector3(p[0],p[1],p[2]);
        Vector3 look=new Vector3(p[3],p[4],p[5]);
        Matrix view,proj,vp,inverse;
        Vector3 up=Vector3.Up,target=position+look;
        Matrix.CreateLookAt(ref position,ref target,ref up,out view);
        Matrix.CreatePerspectiveFieldOfView(p[6],p[7],.15f,500f,out proj);
        Matrix.Multiply(ref view,ref proj,out vp);
        Matrix.Invert(ref vp,out inverse);
        Vector3 left=FarRay(-1,0,inverse,position);
        Vector3 right=FarRay(1,0,inverse,position);
        Vector3 forward=new Vector3(-view.M13,-view.M23,-view.M33);
        Vector3 center=(right+left)*.5f;
        float scale=Vector3.Dot(center,forward);
        Console.WriteLine("Recovered Z scale {0:R}, left {1:R}, right {2:R}, crossover {3:F2}",scale, Vector3.Dot(left,forward),Vector3.Dot(right,forward),
            scale>=1 ? double.PositiveInfinity : .002*scale/(1.0-scale));
        foreach (float z in new float[]{5,10,12,15,20,25,30,40,50,80,120})
        {
            float delta=(z+.002f)*scale-z;
            float original=Depth(position+forward*z,vp);
            float restored=Depth(position+center*(z+.002f),vp);
            Console.WriteLine("Z={0,4}: restored - real={1,10:F6}, dz24={2,5:F0}",z,delta,(restored-original)*16777215f);
        }
    }
}
