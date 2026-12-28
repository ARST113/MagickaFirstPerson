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

    static void Texture(ModelData model, string content) {
        TextWriter save=Console.Out; Console.SetOut(TextWriter.Null);
        object image=typeof(XnbTextureDecode).GetMethod("ReadTexture", BindingFlags.Static|BindingFlags.NonPublic)
            .Invoke(null,new object[]{Path.Combine(content,"Models","Items_Wizard",model.diffuse+".xnb")});
        int format=(int)image.GetType().GetField("Format").GetValue(image);
        var mip=((List<XnbTextureDecode.Mip>)image.GetType().GetField("Mips").GetValue(image))[0];
        byte[] pixels=XnbTextureDecode.DecodeMip(mip,XnbTextureDecode.SurfaceFormatName(format));Console.SetOut(save);
        Check(mip.Width==32 && mip.Height==64 && XnbTextureDecode.SurfaceFormatName(format)=="Dxt1","texture profile");
        int bright=0,white=0,cyan=0;
        for(int i=0;i<pixels.Length;i+=4) {
            if(pixels[i+1]>=235 && pixels[i]>=235){bright++;if(pixels[i+2]>=235)white++;}
            if(pixels[i+1]==255 && pixels[i]==255)cyan++;
        }
        Check(white>0 && cyan>0,"texture content");
        Console.WriteLine("PASS cold_sword_0 DXT1 32x64. {0} near-white pixels (RGB >=235), {1} with G=B=255",white,cyan);
    }
    static void Detail(Vector3[] pts,string root) {
        SwordStroke idle=SwordStroke.Sample(0f,.4f);
        using(StreamWriter w=new StreamWriter(Path.Combine(root,"motion.tsv"))){
            w.WriteLine("viewFOV\tsequence\tn\tbeforeTopPx450\tafterTopPx450\tbeforeClips\tafterClips\tminPalmY450\tmaxPalmY450");
            foreach(float fov in new float[]{62,72,80}) {
                SwordStroke chill=SwordStroke.Chill(0f,.4f,SwordCut.Forehand,MathHelper.ToRadians(fov));
                foreach(string seq in new string[]{"idle","walk","run","turn","cast","jump"}) {
                    float top0=999,top1=999,palm0=999,palm1=-999;
                    int clips0=0,clips1=0;
                    foreach(var hand in Motion(seq,600)){
                        Matrix sway=NativeFirstPersonAnimation.CameraRotation(hand.Rotation);
                        Matrix a=idle.Transform(sway,hand.Translation);
                        Matrix b=chill.Transform(sway,hand.Translation);
                        Check(a.Translation==b.Translation,"changed grip");
                        float before=Height(Highest(pts,a),fov),after=Height(Highest(pts,b),fov);
                        if(before<0)clips0++;if(after<0)clips1++;
                        top0=Math.Min(before,top0);top1=Math.Min(after,top1);
                        float palm=Height(b.Translation.Y/-b.Translation.Z,fov);
                        palm0=Math.Min(palm,palm0);palm1=Math.Max(palm,palm1);
                    }
                    Check(clips1==0 && palm1<450f,"clipping "+seq);
                    w.WriteLine("{0}\t{1}\t600\t{2:F2}\t{3:F2}\t{4}\t{5}\t{6:F2}\t{7:F2}",fov,seq,top0,top1,clips0,clips1,palm0,palm1);
                }
            }
        }
        int count=0;
        Vector3 socket=new Vector3(.890f,1.358f,-.087f),wrist=new Vector3(.793f,1.358f,-.065f),
            shoulder=new Vector3(.287f,1.358f,-.039f),shaft=Vector3.Normalize(new Vector3(-.222f,0f,-.975f));
        Matrix inv=SwordStroke.GripSpace(socket,wrist,shaft);
        foreach(float fov in new float[]{62,72,80}) foreach(SwordCut cut in Enum.GetValues(typeof(SwordCut)))
            foreach(float contact in new float[]{.15f,.23f,.365f,.395f,.40f,.54f,.72f}) {
                float radians=MathHelper.ToRadians(fov),projection=1f/(float)Math.Tan(radians*.5f);
                SwordStroke start=SwordStroke.Chill(0f,contact,cut,radians), last=start;
                for(int k=0;k<=1000;k++) {
                    float t=k/1000f;
                    SwordStroke prior=SwordStroke.Sample(t,contact,cut);
                    SwordStroke now=SwordStroke.Chill(t,contact,cut,radians);
                    Check(now.Grip==prior.Grip && now.Roll==prior.Roll && now.Reach==prior.Reach,"grip changed");
                    Check((now.Blade-last.Blade).Length()<.058f,"blade discontinuity");
                    Matrix grip=now.Transform(Matrix.Identity,Vector3.Zero),hand=inv*grip;
                    Check((Vector3.Transform(socket,hand)-now.Grip).Length()<.0001f,"grip slipped");
                    Check((Vector3.TransformNormal(shaft,hand)-now.Blade).Length()<.0001f,"shaft");
                    Matrix cuff=SwordStroke.Forearm(hand,socket,wrist,shoulder,projection,now.Reach);
                    Check(Vector3.Distance(Vector3.Transform(wrist,cuff),Vector3.Transform(wrist,hand))<.0001f,"seam");
                    if(t>=contact-.05f && t<=contact+.08f) Check(now.Blade==prior.Blade,"contact changed");
                    if(k==1000) Check(now.Blade==start.Blade,"idle mismatch");
                    last=now;count++;
                }
            }
        Console.WriteLine("PASS {0} poses, 4 attacks, 7 timings, 3 view FOVs, socket + wrist + contact",count);
    }
    static void Main(string[] args)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        SwordStroke idle=SwordStroke.Sample(0f,.4f);
        var movement=new List<Matrix>();
        foreach(string seq in new string[]{"idle","walk","run","turn"})foreach(var hand in Motion(seq,180))
            movement.Add(idle.Transform(NativeFirstPersonAnimation.CameraRotation(hand.Rotation),hand.Translation));
        int models=0;
        using(StreamWriter w=new StreamWriter(Path.Combine(args[1],"all.tsv"))){
            w.WriteLine("item\tmodel\tvertices\tphysicalY\tscale\tidle62\tidle72\tidle80\tmovingMin72\tmovingClips72\tmovingSamples\tmaterial\tcategory\tlabel\tid");
            foreach(ModelData m in GetModels(args[0])) {
                if(m.item=="weapon_gungnr")continue;
                float scale=1.02f*(m.item=="weapon_blade_of_surt"?1.035f:1.14f);
                Vector3[] pts=m.Oriented().Select(p=>p*scale).ToArray();
                float slope=Highest(pts,idle.Transform(Matrix.Identity,Vector3.Zero));
                float motion=-10;int clipped=0;
                foreach(Matrix grip in movement){
                    float ratio=Highest(pts,grip);
                    if(Height(ratio,72f)<0)clipped++;
                    motion=Math.Max(motion,ratio);
                }
                w.WriteLine("{0}\t{1}\t{2}\t{3:F4}\t{4:F4}\t{5:F2}\t{6:F2}\t{7:F2}\t{8:F2}\t{9}\t{10}\t{11}\t{12}\t{13}\t{14}",m.item,m.model,pts.Length,pts.Max(v=>v.Y)/scale,scale,
                    Height(slope,62),Height(slope,72),Height(slope,80),Height(motion,72),clipped,movement.Count,m.diffuse,m.category,m.label,m.id);
                models++;
                if(m.item=="weapon_blade_of_chill"){
                    Check(m.id=="weapon_blade_of_chill" && m.meshName=="Cylinder09" && m.vertexStride==40 && m.model=="sword_cold_0" && pts.Length==43 && m.idx.Count==144 && m.diffuse=="cold_sword_0" &&
                        m.color==Vector3.One,"geometry");
                    Check(m.idx.Take(84).All(i=>i<26) && m.idx.Skip(84).All(i=>i>=26 && i<43),"index split");
                    Console.WriteLine("PASS 43 vertices, 28 blade/guard + 20 hilt triangles, original y={0:F2}px at 72 degrees / 450px",Height(slope,72f));
                    Texture(m,args[0]);
                    Detail(pts,args[1]);
                }
            }
        }
        Console.WriteLine("Measured {0} item models using the sword branch, 720 idle/walk/run/turn poses each",models);
    }
}
