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

    class Item { public string Name; }
    static SwordCut cut;
    static float ViewmodelFovRadians;
    // BLADE_MOTION

    static readonly Vector3 socket=new Vector3(.890f,1.358f,-.087f),wrist=new Vector3(.793f,1.358f,-.065f),
            shoulder=new Vector3(.287f,1.358f,-.039f),shaft=Vector3.Normalize(new Vector3(-.222f,0f,-.975f));
    static readonly Matrix inv=SwordStroke.GripSpace(socket,wrist,shaft);
    static int checks=0;
    static float minCos=1f,minGap=9f,maxStep=0f;
    static Dictionary<string,NativeFirstPersonAnimationTransform[]> paths=new Dictionary<string,NativeFirstPersonAnimationTransform[]>();
    static int clips=0;
    static void CheckStroke(Item item,float fov,float projection){
        foreach(SwordCut direction in Enum.GetValues(typeof(SwordCut))) {
            cut=direction;
            foreach(float contact in new float[]{.15f,.23f,.365f,.395f,.40f,.54f,.72f}) {
                SwordStroke start=BladeMotion(item,0f,contact),last=start;
                for(int k=0;k<=1000;k++) {
                    float t=k/1000f;
                    SwordStroke prior=SwordStroke.Sample(t,contact,cut);
                    SwordStroke now=BladeMotion(item,t,contact);
                    Check(now.Grip==prior.Grip && now.Roll==prior.Roll && now.Reach==prior.Reach,"grip changed");
                    maxStep=Math.Max(maxStep,(now.Blade-last.Blade).Length());
                    Matrix grip=now.Transform(Matrix.Identity,Vector3.Zero),hand=inv*grip;
                    Check((Vector3.Transform(socket,hand)-now.Grip).Length()<.0001f,"grip slipped");
                    Check((Vector3.TransformNormal(shaft,hand)-now.Blade).Length()<.0001f,"shaft");
                    Matrix cuff=SwordStroke.Forearm(hand,socket,wrist,shoulder,projection,now.Reach);
                    Check(Vector3.Distance(Vector3.Transform(wrist,cuff),Vector3.Transform(wrist,hand))<.0001f,"seam");
                    Vector3 heel=Vector3.Normalize(Vector3.TransformNormal(wrist-socket,hand));
                    Vector3 forearm=Vector3.Normalize(Vector3.TransformNormal(shoulder-wrist,cuff));
                    minCos=Math.Min(minCos,Vector3.Dot(heel,forearm));
                    Vector3 relative=now.Grip-now.Blade*.227f-Vector3.Transform(wrist,hand);
                    minGap=Math.Min(minGap,(relative-forearm*Math.Max(0f,Vector3.Dot(relative,forearm))).Length());
                    if(t>=contact-.05f && t<=contact+.08f)Check(now.Blade==prior.Blade,"contact changed");
                    if(k==1000)Check(now.Blade==start.Blade,"idle mismatch");
                    last=now;checks++;
                }
            }
        }
    }
    static void CheckModel(ModelData model,StreamWriter report) {
        Item item=new Item{Name=model.id};
        Check(model.category.StartsWith("Slash")||model.category.StartsWith("Thrust"),model.id+" category");
        float scale=1.02f*(model.id=="weapon_blade_of_surt"?1.035f:1.14f);
        Vector3[] pts=model.Oriented().Select(v=>v*scale).ToArray();
        Check(model.idx.All(i=>i>=0 && i<pts.Length),"bad index");
        bool affected=false;
        minCos=1f;minGap=9f;maxStep=0f;
        foreach(float fov in new float[]{62,65,68,70,72,74,76,78,80}) {
            ViewmodelFovRadians=MathHelper.ToRadians(fov);
            float projection=1f/(float)Math.Tan(ViewmodelFovRadians*.5f);
            SwordStroke idle=SwordStroke.Sample(0f,.4f);
            SwordStroke fitted=BladeMotion(item,0f,.4f);
            float before0=Height(Highest(pts,idle.Transform(Matrix.Identity,Vector3.Zero)),fov);
            float after0=Height(Highest(pts,fitted.Transform(Matrix.Identity,Vector3.Zero)),fov);
            int beforeClips=0,afterClips=0,steps=0;
            float top0=999,top1=999,minWalk=999,oldWalk=999,left=999,right=-999,tipLeft=999,tipRight=-999;
            foreach(var pair in paths)foreach(var hand in pair.Value) {
                Matrix sway=NativeFirstPersonAnimation.CameraRotation(hand.Rotation);
                Matrix a=idle.Transform(sway,hand.Translation),b=fitted.Transform(sway,hand.Translation);
                Check(a.Translation==b.Translation,"palm moved");
                float prior=Height(Highest(pts,a),fov);
                float y=Height(Highest(pts,b),fov);
                if(prior<0)beforeClips++;
                if(y<0)afterClips++;
                top0=Math.Min(prior,top0);top1=Math.Min(y,top1);
                if(pair.Key!="jump" && pair.Key!="cast") { minWalk=Math.Min(y,minWalk);oldWalk=Math.Min(prior,oldWalk); }
                steps++;
                foreach(Vector3 sample in pts) {
                    Vector3 p=Vector3.Transform(sample,b);
                    if(p.Z>-.1f) continue;
                    float x=400+225*projection*p.X/-p.Z;
                    left=Math.Min(x,left);right=Math.Max(x,right);
                    if(sample.Y>.45f){tipLeft=Math.Min(x,tipLeft);tipRight=Math.Max(x,tipRight);}
                }
            }
            Check(tipLeft>0 && tipRight<800 && top1>=0,item.Name+" clipping at FOV "+fov);
            affected|=beforeClips>0;
            clips+=afterClips;
            if(fov==62||fov==72||fov==80)CheckStroke(item,fov,projection);
            report.WriteLine("{0}\t{1}\t{2}\t{3}\t{4}\t{5:F2}\t{6:F2}\t{7:F2}\t{8:F2}\t{9:F2}\t{10:F2}\t{11}\t{12}\t{13}\t{14:F1}\t{15:F1}\t{16:F3}\t{17:F3}\t{18:F4}\t{19:F1}\t{20:F1}",
                item.Name,model.model,model.category,model.coords.Count,fov,before0,after0,oldWalk,minWalk,top0,top1,beforeClips,afterClips,steps,left,right,minCos,minGap,maxStep,tipLeft,tipRight);
        }
        Check(affected,"unneeded override "+item.Name);
        if(minCos<=.45f || minGap<=.17f || maxStep>=.058f)
            throw new Exception("Attack pose outside wrist/step tolerances "+item.Name);
    }
    static void Main(string[] args) {
        try {
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            foreach(string path in new string[]{"idle","walk","run","turn","cast","jump"})
                paths[path]=Motion(path,600).ToArray();
            int found=0,stock=0;ViewmodelFovRadians=MathHelper.ToRadians(62f);
            Check(BladeMotion(null,0f,.4f).Blade==SwordStroke.Sample(0f,.4f).Blade,"no weapon");
            using(StreamWriter w=new StreamWriter(Path.Combine(args[1],"long-motion.tsv"))){
                w.WriteLine("id\tmodel\tclass\tvertices\tfov\tidleBefore\tidleAfter\twalkBefore\twalkAfter\tminBefore\tminAfter\tclipsBefore\tclipsAfter\tframes\tminX\tmaxX\theelCos\tgap\tmaxStep\ttipMinX\ttipMaxX");
                foreach(ModelData m in GetModels(args[0])) {
                    Item item=new Item{Name=m.id};
                    ViewmodelFovRadians=MathHelper.ToRadians(62f);
                    if(BladeMotion(item,0f,.4f).Blade==SwordStroke.Sample(0f,.4f).Blade){
                        foreach(SwordCut direction in Enum.GetValues(typeof(SwordCut))){
                            cut=direction;
                            foreach(float t in new float[]{0f,.1f,.4f,.6f,.9f,1f})
                                Check(BladeMotion(item,t,.4f).Blade==SwordStroke.Sample(t,.4f,cut).Blade,"stock pose changed");
                        }
                        ++stock; continue;
                    }
                    Check(m.id==m.item,"item name mismatch");
                    CheckModel(m,w);++found;
                }
            }
            Check(found==35 && stock==119 && checks==2942940 && clips==0,"profile or coverage changed");
            Console.WriteLine("PASS 9 FOVs, 1134000 poses, tip inside horizontal and upper bounds, unchanged grip, contact and seam");
            Console.WriteLine("Measured {0} changed profiles including Chill, {1} unaffected; {2} attack poses sampled. Remaining clips {3}",found,stock,checks,clips);
        } catch(Exception error){Console.WriteLine(error);Environment.ExitCode=1;}
    }
}
