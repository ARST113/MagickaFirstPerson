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

    static float Measure(Vector3[] pts,float fov,float tilt) {
        SwordStroke s=SwordStroke.Sample(0f,.4f);
        s.Blade=Vector3.TransformNormal(s.Blade,Matrix.CreateRotationX(-MathHelper.ToRadians(tilt)));
        Matrix grip=s.Transform(Matrix.Identity,Vector3.Zero);
        return Height(Highest(pts,grip),fov);
    }
    static string Size(IEnumerable<Vector3> samples) {
        var pts=samples.ToArray();
        if(pts.Length==0)return "-";
        return String.Format("{0:F2}/{1:F2}",pts.Max(v=>v.X)-pts.Min(v=>v.X),pts.Max(v=>v.Z)-pts.Min(v=>v.Z));
    }
    static float Need(Vector3[] pts,float fov,float target) {
        for(int i=-100;i<280;i++) {
            float angle=i*.25f;
            if(Measure(pts,fov,angle)>target)return angle;
        }
        return 90;
    }
    static void Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        using(StreamWriter w=new StreamWriter(Path.Combine(args[1],"survey.tsv"))){
            w.WriteLine("item\tmodel\tclass\tlabel\tvertices\tminY\tmaxY\twidthXZ\thandle\tguard\tmiddle\ttip\tidle62\tidle72\tidle80\tfit62\tfit72\tfit80\tattachY");
            foreach(ModelData m in GetModels(args[0])){
                if(!m.category.StartsWith("Slash") && !m.category.StartsWith("Thrust") && !m.category.StartsWith("Crush"))continue;
                float scale=1.02f*(m.item=="weapon_blade_of_surt"?1.035f:1.14f);
                Vector3[] pts=m.Oriented().Select(v=>v*scale).ToArray();
                if (Measure(pts,62,0)>=15) continue;
                float y=pts.Max(v=>v.Y);
                w.WriteLine("{0}\t{1}\t{2}\t{3}\t{4}\t{5:F3}\t{6:F3}\t{7}\t{8}\t{9}\t{10}\t{11}\t{12:F2}\t{13:F2}\t{14:F2}\t{15:F2}\t{16:F2}\t{17:F2}\t{18:F3}",
                    m.id,m.model,m.category,m.label,pts.Length,pts.Min(v=>v.Y),y,Size(pts),Size(pts.Where(v=>v.Y<.15f)),
                    Size(pts.Where(v=>v.Y>.15f&&v.Y<.45f)),Size(pts.Where(v=>v.Y>.45f&&v.Y<y*.85f)),Size(pts.Where(v=>v.Y>y*.85f)),
                    Measure(pts,62,0),Measure(pts,72,0),Measure(pts,80,0),Need(pts,62,30),Need(pts,72,30),Need(pts,80,30),m.attach.Y);
            }
        }
    }
}
