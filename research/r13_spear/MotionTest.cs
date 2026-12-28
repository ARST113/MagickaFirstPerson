using System;
using Microsoft.Xna.Framework;
using FirstPersonMod.Research.Hands;
class MotionTest{
 static void Main(){
 System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
 foreach(float speed in new float[]{0f,2f,5f,9f}){
  var sim=new NativeFirstPersonAnimation();
  var data=new NativeFirstPersonAnimationInput{Grounded=true,HorizontalSpeed=speed,DeltaSeconds=1f/60f};
  var pose=new NativeFirstPersonAnimationPose();
  float maxerr=0, minx=1280f,maxx=0,maxy=0;
  Vector3 tip=new Vector3(-.0001769066f,1.879017f,.0003532206f);
  for(int n=0;n<600;n++){
   if(!sim.Update(ref data,ref pose))throw new Exception("pose");
   var hand=pose.RightHand;
   foreach(float t in new float[]{0,.533f}){
    var grip=SwordStroke.Gungnir(t,.533f).Transform(NativeFirstPersonAnimation.CameraRotation(hand.Rotation),hand.Translation);
    Vector3 p=Vector3.Transform(tip,grip);
    Vector2 offset=new Vector2(p.X,-p.Y)*(495.5f/-p.Z);
    if(t==0){minx=Math.Min(minx,offset.X+640);maxx=Math.Max(maxx,offset.X+640);maxy=Math.Max(maxy,offset.Y+360);}
    else maxerr=Math.Max(maxerr,offset.Length());
   }
  }
  Console.WriteLine("speed {0} tip idle X {1:F1}..{2:F1} max Y {3:F1}, impact <= {4:F2} px",speed,minx,maxx,maxy,maxerr);
  if(minx<710||maxx>820||maxy>350||maxerr>24) throw new Exception("aim");
 }
 }
}
