using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MagickaFirstPerson;
using FirstPersonMod.Research.Hands;

internal static class CameraModesTests
{
    static int checks;
    static void Check(bool ok,string why)
    {
        ++checks;
        if(!ok) throw new Exception(why);
    }

    static void Set(string name,object value)
    {
        typeof(RuntimeHooks).GetField(name,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,value);
    }

    static void TestMouseCapture()
    {
        RelativeMouseInput input = new RelativeMouseInput();
        int x,y;
        foreach (int left in new int[]{-1920,0,1920})
        foreach (int scale in new int[]{100,125,150,175})
        {
            int cx=640*scale/100, cy=360*scale/100;
            input.Sample(0,0,640,360,false);
            Check(input.Sample(-1280,-120,640,360,left,30,true),"focus start");
            input.SetRecenterResult(-1280,-120);
            Check(input.Sample(cx,cy,640,360,left,30,true),"focus verification");
            input.SetRecenterResult(cx,cy);
            input.Consume(out x,out y);
            Check(x==0 && y==0,"focus jump");
            input.Sample(cx+21,cy-9,640,360,left,30,true);
            input.Consume(out x,out y);
            Check(x==21 && y==-9,"first real turn");
            input.Sample(cx-517,cy+283,640,360,left,30,true);
            input.Consume(out x,out y);
            Check(x==-517 && y==283,"fast turn was clipped");
            input.Sample(cx+6,cy-3,640,360,left,30,true);
            Check(input.Sample(640,360,640,360,left+1920,30,true),"same-size monitor change");
            input.SetRecenterResult(91,13);
            Check(input.Sample(640,360,640,360,left+1920,30,true),"stale in-bounds measurement");
            input.SetRecenterResult(640,360);
            input.Sample(643,367,640,360,left+1920,30,true);
            input.Consume(out x,out y);
            Check(x==3 && y==7,"discard pending movement on monitor change");
        }
        Console.WriteLine("PASS focus and mixed DPI, first delta discarded, normal fast turns preserved");
    }

    static void Main()
    {
        TestMouseCapture();
        // md_s3 fallen_tree1. A direct ray from the road intersects the big
        // marker long before the player reaches it.
        Vector3 tree=new Vector3(116.1807f,.9226f,-2.2212f);
        Check(!RuntimeHooks.TriggerInReach(new Vector3(84.21f,1f,-1.90f),tree,.42f,3.5f),"trees across the road");
        Check(!RuntimeHooks.TriggerInReach(new Vector3(112.67f,1f,-2.22f),tree,.42f,3.5f),"outside fallen tree");
        Check(RuntimeHooks.TriggerInReach(new Vector3(112.69f,1f,-2.22f),tree,.42f,3.5f),"next to fallen tree");
        Vector3 here = new Vector3(43f,1f,-15f);
        Check(!RuntimeHooks.TriggerInReach(here,here+new Vector3(15,0,0),.45f,1.25f),"distant Examine");
        Check(!RuntimeHooks.TriggerInReach(here,here+new Vector3(0,0,1.251f),.45f,1.25f),"outside radius");
        Check(RuntimeHooks.TriggerInReach(here,here+new Vector3(.75f,1.1f,1),.45f,1.25f),"native XZ edge");
        Check(RuntimeHooks.TriggerInReach(here,here+new Vector3(0,0,.4f),.45f,.12f),"capsule fallback");
        Check(!RuntimeHooks.TriggerInReach(here,here+new Vector3(1,0,1),.45f,1.25f),"diagonal distance");
        bool held=false;
        KeyboardState v=new KeyboardState(Keys.V), off=new KeyboardState(), f=new KeyboardState(Keys.F8);
        Check(CameraRig.Change(v,true,ref held),"V did not switch");
        for(int i=0;i<60;i++) Check(!CameraRig.Change(v,true,ref held),"V repeated");
        Check(!CameraRig.Change(off,true,ref held),"release");
        Check(!CameraRig.Change(v,false,ref held) && !CameraRig.Change(v,true,ref held),"blocked key escaped");
        CameraRig.Change(off,true,ref held);
        Check(CameraRig.Change(f,true,ref held),"F8 fallback");
        Check(CameraRig.Use(false)==Keys.B && CameraRig.Use(true)==Keys.D5,"interaction");
        Check(!CameraRig.SwitchDown(new KeyboardState(Keys.B,Keys.D5,Keys.F9)),"key conflict");
        ViewMode m=ViewMode.FirstPerson;
        for(int i=0;i<21;++i)
        {
            m=CameraRig.Next(m);
            Check(m==(i%3==0?ViewMode.Shoulder:i%3==1?ViewMode.Classic:ViewMode.FirstPerson),"mode cycle");
            RuntimeHooks.SelectView(m);
            Check(RuntimeHooks.SelectedView==m && RuntimeHooks.SemanticEnabled==(m!=ViewMode.Classic),"runtime");
        }
        Set("sShowHands", true);
        Set("sBackgroundView",true);
        Set("sRenderActive",true);
        Set("sDrawActive",false);
        Check(RuntimeHooks.HudEnabled && RuntimeHooks.HandsEnabled && RuntimeHooks.HandsRenderAllowed,"background FPS");
        Check(!RuntimeHooks.SemanticCanDriveInput(),"background control");
        RuntimeHooks.SelectView(ViewMode.Shoulder);
        Set("sShoulderVisible",true);
        Set("sDrawActive",true);
        Check(RuntimeHooks.HudEnabled && !RuntimeHooks.HandsEnabled && !RuntimeHooks.HandsRenderAllowed,"third person");
        RuntimeHooks.SelectView(ViewMode.Classic);
        Check(!RuntimeHooks.HudEnabled && !RuntimeHooks.HandsRenderAllowed && !RuntimeHooks.RenderActive,"classic");
        RuntimeHooks.SelectView(ViewMode.FirstPerson);
        Check(RuntimeHooks.HandsEnabled,"F9 preference");
        foreach(string profile in new string[]{"fps_v3","fps","fps_v2","fps_dial"})
        {
            Set("sSpellProfile",profile);
            Set("sRemapped",true);
            string label=profile=="fps_v3"?"F":profile=="fps_v2"||profile=="fps_dial"?"5":"B";
            if(profile=="fps_v3") Check(RuntimeHooks.InteractionKey==Keys.F && RuntimeHooks.V3FireKey==Keys.B,"F interaction");
            if (profile=="fps_v3")
            {
                Check(RuntimeHooks.TutorialText("промокла",0x2400).Contains("B, затем СКМ"),"dry robe with Fire");
                V3HintKeys.InteractOnF=false;
                Check(RuntimeHooks.InteractionKey==Keys.B && RuntimeHooks.V3FireKey==Keys.F,"v3 original layout");
                V3HintKeys.InteractOnF=true;
            }
            Check(RuntimeHooks.InteractionLabel==label,"interaction hint "+profile);
            string text=RuntimeHooks.TutorialText("rack",1);
            Check(text.Contains("press "+label) && RuntimeHooks.TutorialIcons(1,text)==0,"rack "+profile);
        }
        for(int deg=0;deg<360;deg+=3)
        for(int p=-75;p<=75;p+=3)
        {
            float yaw=MathHelper.ToRadians(deg), pitch=MathHelper.ToRadians(p), cp=(float)Math.Cos(pitch);
            Vector3 look=new Vector3(cp*(float)Math.Sin(yaw),(float)Math.Sin(pitch),cp*(float)Math.Cos(yaw));
            Vector3 right, up;
            Vector3 arm=CameraRig.Arm(look,out right,out up);
            Check(Vector3.Dot(arm,right)>.8f && Vector3.Dot(arm,up)>1f && Vector3.Dot(arm,look)<-3.5f,"camera orientation");
            for(int j=0;j<=10;j++)
            {
                float extent=arm.Length(), fclear=j*.1f;
                float free=CameraRig.ClearArm(extent,fclear,-1f);
                Check(free>=0f && free<=extent*fclear+.0001f,"wall clipping");
                Check(free==0f || free>=CameraRig.MinimumArm,"inside avatar");
                Vector3 offset=arm*free/extent;
                Vector3 ray=CameraRig.Converge(look,offset);
                Vector3 toAim=look*CameraRig.AimDepth-offset;
                Check((ray*toAim.Length()-toAim).LengthSquared()<.000001f,"aim");
                Check(Math.Abs(ray.Y)<.9995f,"vertical camera");
            }
        }
        Check(CameraRig.ClearArm(4f,.12f,4f)==0f,"snap in");
        Check(CameraRig.ClearArm(4f,1f,2f)<2.11f,"ease out");
        Check(CameraRig.ClearArm(4f,float.NaN,3f)==0f,"bad sweep");
        Check(CastWheel.Read(WheelPress.Up,true,false,0)==WheelPress.QuickHeal,"empty MMB heal");
        Check(CastWheel.Read(WheelPress.Up,true,true,0)==WheelPress.Area,"Alt MMB empty force");
        Check(CastWheel.Read(WheelPress.Up,true,false,0x41118)==WheelPress.Self,"stone armor on self");
        Check(CastWheel.Read(WheelPress.QuickHeal,true,false,7)==WheelPress.QuickHeal,"heal survives queue fill");
        V2Buttons btn=new V2Buttons();
        btn.Update(false,false,false,false,false,true,false);
        Check(!btn.Attacking && !btn.Casting,"shift alone");
        btn.Update(false,false,false,true,false,false,false);
        Check(btn.Query(false,8,1) && btn.Query(false,13,0),"Alt MMB area");
        btn.Update(false,false,false,true,false,false,false);
        Check(btn.Query(false,13,0) && !btn.Query(false,8,1),"area stays latched");
        btn.Update(false,false,false,false,false,false,false);
        btn.Update(false,true,false,false,false,false,false);
        Check(btn.Query(false,8,1) && !btn.Query(false,13,0),"RMB forward");
        btn.Update(false,false,false,false,false,false,false);
        btn.Update(true,false,false,false,false,true,false);
        Check(btn.Attacking && btn.Query(false,11,1) && btn.Query(false,13,0),"weapon input");
        btn.Update(false,false,false,false,false,false,false);
        btn.Update(false,false,true,false,false,false,false);
        Check(btn.Query(false,9,1) && !btn.Attacking && !btn.Query(false,8,1),"self without sword");
        NativeFirstPersonAnimation anim=new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput sample=new NativeFirstPersonAnimationInput();
        sample.DeltaSeconds=1f/60f;
        sample.Grounded=true;
        NativeFirstPersonAnimationPose pose=new NativeFirstPersonAnimationPose();
        for(int frame=0;frame<100;++frame)
        {
            sample.SelfCasting=frame==0 || frame>=42 && frame<75;
            sample.Casting=sample.SelfCasting;
            Check(anim.Update(ref sample,ref pose) && pose.CastAmount==0f,"self has no forward kick");
            if(frame==14 || frame==74) Check(pose.SelfAmount>.99f && pose.RightHand.Translation.Y<-.04f,"inward cast");
            if(frame==41 || frame==99) Check(pose.SelfAmount==0f,"release self");
        }
        int life = 0;
        for(int i=0;i<5;++i)
        {
            life=life*16+7;
            WheelPress intent=CastWheel.Read(WheelPress.Up,true,false,life);
            Check(intent==WheelPress.Self,"pure life MMB self");
            Check(CastWheel.Read(intent,true,true,0)==WheelPress.Self,"hold through commit");
            Check(CastWheel.Read(intent,false,false,0)==WheelPress.Up,"release after heal");
            Check(CastWheel.Read(WheelPress.Up,true,true,life)==WheelPress.Area,"group heal");
            Check(CastWheel.Read(WheelPress.Up,true,false,life-3)==WheelPress.Self,"fire or mixed");
        }
        foreach (ViewMode mode in new ViewMode[]{ViewMode.FirstPerson, ViewMode.Shoulder})
        {
            RuntimeHooks.SelectView(mode);
            Set("sGrabView", true);
            Set("sShoulderVisible", true);
            Check(RuntimeHooks.EscapePrompt && !RuntimeHooks.HandsEnabled,"rider and G hint");
            Check(RuntimeHooks.SelectedView==mode,"grip must not overwrite V");
            RuntimeHooks.SelectView(mode);
            Check(!RuntimeHooks.EscapePrompt && !RuntimeHooks.ShoulderVisible,"clear rider at reset");
        }
        for(int deg=0;deg<360;++deg)
        for(int side=0;side<5;++side)
        {
            Vector3 arm = CameraRig.GrabArm(MathHelper.ToRadians(deg),side);
            Check(arm.Y>1.5f && arm.Length()>3f,"rider clearance");
            Vector3 view = CameraRig.GrabLook(arm);
            Check(Math.Abs(view.Y)<.99f && view.Y<0f,"rider horizon");
            // Both the wizard's feet and the goblin's head must fit a 60-degree FOV.
            foreach(float y in new float[]{-.8f,1.35f})
                Check(Vector3.Dot(Vector3.Normalize(y*Vector3.Up-arm),view)>.867f,"rider in frame");
        }
        Console.WriteLine("PASS camera cycle, passive co-op, hands, reticle, near walls and prompts: "+checks+" checks");
    }
}
