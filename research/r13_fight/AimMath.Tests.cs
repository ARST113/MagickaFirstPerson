// Compile together with the AimMath block extracted from the runtime in the patch.
using System;
using Microsoft.Xna.Framework;
internal static class AimChecks
{
    static int checks;
    static void Check(bool ok,string message)
    {
        if (!ok) throw new Exception(message);
        ++checks;
    }

    static void Main()
    {
        foreach(float p in new float[] {0f,-.064f,-.073f,-.09f,.02f,float.NaN,float.PositiveInfinity})
        {
            Vector3 native=new Vector3(.3f,.03f,.4f), v=native;
            Check(!AimMath.Tilt(ref v,p,.4f,12f,false,0f,0f) && v==native,"neutral native ray");
        }
        foreach(float p in new float[]{-.10f,-.13f,-.159f})
        {
            Vector3 native=new Vector3(15f,0f,20f), v=native;
            Check(!AimMath.Tilt(ref v,p,.4f,12f,true,.8f,0f) && v==native,"negative dead zone");
        }
        foreach(float p in new float[]{-.5f,.5f})
        {
            Vector3 v=Vector3.UnitZ;
            Check(AimMath.Tilt(ref v,p,.45f,12f,false,0f,0f),"ray tilt");
            Check(Math.Abs(v.Y/v.Z * 12f - .45f - Math.Tan(p)*12f)<.0001f,"ray parallax");
        }

        // Shot leaves the unmodified staff origin at the speed chosen by the game.
        int tilted=0, protectedDown=0, unchanged=0;
        foreach(float speed in new float[]{15f,16.66667f,25f,40f,66f,110f,220f})
        foreach(float aboveGround in new float[]{.55f,.95f,1.35f,1.75f,2.2f})
        foreach(float splash in new float[]{0f,4.472136f,6.32455f,8.94427f})
        foreach(float earth in new float[]{0f,1f,3f,5f})
        for(int i=-132;i<=132;i+=2)
        {
            Vector3 native=new Vector3(.6f*speed,0f,-.8f*speed), v=native;
            float clearance=aboveGround-(.075f+.075f*earth)-.15f;
            float pitch=i*.01f;
            bool changed=AimMath.Tilt(ref v,pitch,1.76f-aboveGround,12f,true,clearance,splash);
            Check(Math.Abs(v.Length()/speed-1)<.00001f,"speed");
            Check(Math.Abs(v.X*native.Z-v.Z*native.X)/(speed*speed)<.00001f,"horizontal heading");
            Check(v.Y*pitch>=0f,"pitch sign");
            if (!changed)
            {
                ++unchanged;
                Check(v==native,"unchanged must preserve all components");
                continue;
            }
            ++tilted;
            if(v.Y<0f)
            {
                ++protectedDown;
                double d=Math.Max(3f,splash+1f);
                double t=d/Math.Sqrt(v.X*v.X+v.Z*v.Z);
                double height=clearance+v.Y*t-9.82*t*t;
                Check(height>-.00002,"early impact in flat-ground approximation");
            }
        }
        Check(tilted>0 && protectedDown>0 && unchanged>0,"empty coverage");
        float a=(float)Math.PI/10f;
        Vector3 up=new Vector3(0f,.6f,.8f);
        Check(AimMath.SprayHeight(new Vector3(0,3,4),up,.8f,.3f,.5f,6,a),"spray elevated");
        Check(!AimMath.SprayHeight(new Vector3(0,0,4),up,.8f,.3f,.5f,6,a),"spray below cone");
        Check(!AimMath.SprayHeight(new Vector3(0,6,8),up,.8f,.3f,.5f,6,a),"spray out of range");
        Check(!AimMath.SprayHeight(new Vector3(0,-3,-4),up,.8f,.3f,.5f,6,a),"spray behind");
        Console.WriteLine("PASS {0} checks. Shots adjusted {1}, of which downward {2}. Native {3}.",
            checks,tilted,protectedDown,unchanged);
    }
}
