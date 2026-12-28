using System;
using System.IO;
using Microsoft.Xna.Framework;
using FirstPersonMod.Research.Hands;
using System.Linq;
using System.Collections.Generic;
internal static partial class BladeProbe {
    static void Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        string content=args[0];
        var model=GetModels(content).Single(m=>m.id=="weapon_excalibur");
        var points=model.Oriented().ToArray();
        Console.WriteLine("{0} {1} {2} {3} vertices={4} triangles={5} attach={6}",model.id,model.model,model.category,model.meshName,points.Length,model.idx.Count/3,model.attach);
        // Connectivity of triangle vertices after welding, to identify stone/guard/pommel measurements.
        int[] labels=Enumerable.Range(0,points.Length).ToArray();
        for(int i=0;i<points.Length;i++) for(int j=0;j<i;j++)
            if((points[i]-points[j]).LengthSquared()<.000001f) labels[i]=labels[j];
        for(int i=0;i<model.idx.Count;i+=3)for(int j=1;j<=2;j++){
            int old=labels[model.idx[i+j]], label=labels[model.idx[i]];
            if(old==label)continue;
            for(int k=0;k<labels.Length;k++)if(labels[k]==old)labels[k]=label;
        }
        foreach(int group in labels.Distinct()){
            var members=points.Where((pt,i)=>labels[i]==group).ToArray();
            Vector3 min=new Vector3(99),max=-min;
            foreach(var p in members){min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
            Console.WriteLine("part {0} n={1} min {2} max {3} center {4}",group,members.Length,min,max,(min+max)*.5f);
        }
        foreach(var pair in points.GroupBy(q=>Math.Floor(q.Y*10)).OrderBy(v=>v.Key))
            Console.WriteLine("{0,5:F1} n {1,3} x [{2,7:F3},{3,7:F3}] z [{4,7:F3},{5,7:F3}]",pair.Key/10,pair.Count(),pair.Min(p=>p.X),pair.Max(p=>p.X),pair.Min(p=>p.Z),pair.Max(p=>p.Z));
        foreach(string path in new[]{"idle","walk","run","turn","cast","jump"}) {
            var a=Motion(path,600).ToArray();
            Console.WriteLine("{0}: tr=(x{1:F3}..{2:F3} y{3:F3}..{4:F3}) r=(x{5:F3}..{6:F3} y{7:F3}..{8:F3})",path,a.Min(z=>z.Translation.X),a.Max(z=>z.Translation.X),a.Min(z=>z.Translation.Y),a.Max(z=>z.Translation.Y),a.Min(z=>z.Rotation.X),a.Max(z=>z.Rotation.X),a.Min(z=>z.Rotation.Y),a.Max(z=>z.Rotation.Y));
        }
    }
}
