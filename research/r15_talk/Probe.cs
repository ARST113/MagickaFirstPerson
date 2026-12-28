// Test doubles only. Verify.ps1 inserts this into the existing R14h input regression harness.
namespace Magicka.Levels {
    class GameScene {
        public string Name="sw_s1";
        public Vector3 Target;
        public bool Available=true;
        public bool TryGetLocator(int id,out Matrix loc) {
            loc=Matrix.CreateTranslation(Target);
            return Available && id==-1806088518;
        }
    }
}
namespace Magicka.GameLogic.Entities {
    class Character : MagickaFirstPerson.Entity {
        public bool Dead;
        public MagickaFirstPerson.PlayState PlayState;
        internal class CharacterTemplate { public string Name="murray"; }
        public CharacterTemplate Template=new CharacterTemplate();
        internal class ModelMesh {
            public BoundingSphere BoundingSphere=new BoundingSphere(
                new Vector3(7.920857e-10f,.190823f,.005837987f),.2871227f);
        }
        internal class ModelData {
            public System.Collections.Generic.List<ModelMesh> Meshes=
                new System.Collections.Generic.List<ModelMesh>(new ModelMesh[]{new ModelMesh()});
        }
        internal class Skinned { public ModelData Model=new ModelData(); }
        public Skinned Model=new Skinned();
        public Vector3 Base = new Vector3(-59.9007f,5.9507758f,-8.3878f);
        public float Yaw;
        public Matrix GetOrientation() {
            return Matrix.CreateScale(1.6f)*Matrix.CreateRotationY(Yaw)*Matrix.CreateTranslation(Base);
        }
        public BoundingSphere Sphere {
            get {return Model.Model.Meshes[0].BoundingSphere.Transform(GetOrientation());}
        }
    }
}
namespace MagickaFirstPerson {
    using Character=Magicka.GameLogic.Entities.Character;
    class Entity {
        public static Entity Ref;
        public static Entity GetByID(int id){return id==329925930 ? Ref : null;}
    }
    class Level {public Magicka.Levels.GameScene CurrentScene = new Magicka.Levels.GameScene();}
    class PlayState {
        public bool Initialized=true, IsPaused, IsInCutscene;
        public Level Level=new Level();
    }

    public static partial class RuntimeHooks {
        static bool RenderActive=true, sCaptureMouse=true, DialProfile=true;
        static Character sAvatar;
        static Character skull;
        static PlayState sceneState;
        static Magicka.Levels.GameScene scene;
        static Vector3 poi=new Vector3(-59.845306396484375f,1.0208749771118164f,-7.7013368606567383f);
        static void SetUp(){
            sButtonRoute=sRemapped=sCaptureMouse=RenderActive=true;
            sButtons=new FpsButtons();Idle();
            sceneState=new PlayState();
            scene=sceneState.Level.CurrentScene;
            scene.Target=poi;
            skull=new Character();skull.PlayState=sceneState;
            sAvatar=new Character();sAvatar.PlayState=sceneState;
            Entity.Ref=skull;
        }
        static int Hash(string s) {
            unchecked {
                int a=352654597,b=a;
                for(int i=0;i<s.Length;i+=4){
                    a=((a<<5)+a+(a>>27))^(s[i]|((i+1<s.Length?s[i+1]:0)<<16));
                    if(i+2<s.Length)b=((b<<5)+b+(b>>27))^(s[i+2]|((i+3<s.Length?s[i+3]:0)<<16));
                }
                return a+b*1566083941;
            }
        }
        static bool Reach(Vector3 p) {
            Vector3 x=p-poi; x.Y=0;
            return x.LengthSquared()<=.75f*.75f || x.LengthSquared()<=1.25f*1.25f;
        }
        static bool Hit(Segment ray) {
            return TriggerDistance(poi,ray,sController,1.25f)<=1.25f*1.25f;
        }
        static Segment ToSkull(Vector3 p) {
            return new Segment(p,100f*Vector3.Normalize(skull.Sphere.Center-p));
        }
        static void VerifyMurray() {
            SetUp();
            int before=n;
            Check(Hash("#Her_Murray".ToLowerInvariant())==329925930 && Hash("poi_murray")==-1806088518,"game ids");
            Segment[] samples=new Segment[15];
            // CAPTURES
            for(int j=4;j<=14;j++) {
                if(j==12||j==13)continue; // dialog
                Segment ray=samples[j];
                float d=Distance.PointSegmentDistanceSq(poi,ray);
                float picked=TriggerDistance(poi,ray,sController,1.25f);
                if (j==14) {
                    Check(d>1.25f*1.25f && picked<.005f && Reach(ray.Origin),"J14 skull");
                    Console.WriteLine("J14 ray to base={0:F4}, to skull={1:F4}, radius={2:F4}",Math.Sqrt(d),Math.Sqrt(picked),skull.Sphere.Radius);
                }
                else {
                    Check(d==picked,"J"+j+" unchanged original distance");
                    Check(Hit(ray)==(j!=7),"J"+j+" ray");
                }
                Check(Reach(ray.Origin)==(j==11||j==14),"J"+j+" reach");
            }
            Segment j14=samples[14];
            for(int yaw=0;yaw<360;yaw+=15)for(int bob=0;bob<=10;bob++) {
                skull.Yaw=(float)(yaw*Math.PI/180);
                skull.Base.Y=5.9507758f+bob*.01f;
                Check(Hit(j14),"J14 orientation and spawn clearance");
            }
            SetUp();
            Tick(false,false,false,true,false,false);
            Check(Hit(j14)&&RouteUse(false,Reach(j14.Origin))&&!sButtons.UseFallback,"J14 V");
            Check(!sButtons.Attacking && !sRearTrigger,"V no unintended attack");
            Idle();Idle();
            Tick(true,false,false,false,false,true);
            Check(RouteButton(false,11,1)&&!ResolveRearPress(false,true)&&!sButtons.Attacking,"LMB on reachable head");
            Idle();Idle();
            Segment far=ToSkull(samples[5].Origin);
            Tick(false,false,false,true,false,false);
            Check(Hit(far)&&!Reach(far.Origin)&&!RouteUse(false,false)&&sButtons.UseFallback,"J5 approach only");
            Idle();Idle();
            for(int r=0;r<=300;r++){
                Vector3 p=poi+new Vector3(0,.74f,r/100f);
                Segment ray=ToSkull(p);
                Check(Hit(ray),"head selection along +Z");
                Check(Reach(p)==(r<=125),"exact 1.25m boundary");
            }
            Check(!Hit(new Segment(j14.Origin,Vector3.Up*100f)),"blank sky next to head");
            Check(!Hit(new Segment(j14.Origin,-j14.Delta)),"looking away");
            Check(TriggerDistance(poi,j14,new object(),1.25f)>1.5625f,"different input");
            Check(TriggerDistance(poi,j14,sController,1f)>1f,"different radius");
            float other=TriggerDistance(poi-Vector3.Right,j14,sController,1.25f);
            float stock=Distance.PointSegmentDistanceSq(poi-Vector3.Right,j14);
            Console.WriteLine("Other locator distance squared, patched={0:R} native={1:R}",other,stock);
            Check(stock>1.5625f&&Math.Abs(other-stock)<.00001f,"other marker");
            skull.Base.X-=3;
            Check(!Hit(j14)&&Hit(ToSkull(j14.Origin)),"actual world matrix");
            SetUp();
            scene.Name="sw_s2";Check(!Hit(j14),"other scene");
            scene.Name="sw_s1";scene.Available=false;Check(!Hit(j14),"missing locator");
            scene.Available=true;sceneState.Initialized=false;Check(!Hit(j14),"loading");
            sceneState.Initialized=true;sceneState.IsInCutscene=true;Check(!Hit(j14),"cutscene");
            sceneState.IsInCutscene=false;sceneState.IsPaused=true;Check(!Hit(j14),"paused");
            sceneState.IsPaused=false;sCaptureMouse=false;Check(!Hit(j14),"camera released");
            sCaptureMouse=true;RenderActive=false;Check(!Hit(j14),"F8");
            RenderActive=true;sRemapped=false;Check(!Hit(j14),"bindings");
            sRemapped=true;sButtonRoute=false;Check(!Hit(j14),"stock layout");
            sButtonRoute=true;Entity.Ref=null;Check(!Hit(j14),"no actor");
            Entity.Ref=new Entity();Check(!Hit(j14),"other object");
            Entity.Ref=skull;skull.Template.Name="wizard";Check(!Hit(j14),"another npc");
            skull.Template.Name="murray";skull.Dead=true;Check(!Hit(j14),"dead NPC");
            skull.Dead=false;skull.PlayState=new PlayState();Check(!Hit(j14),"stale actor");
            skull.PlayState=sceneState;skull.Model.Model.Meshes.Clear();Check(!Hit(j14),"no mesh");
            Check(Hit(samples[11]),"base always available independently");
            Console.WriteLine("PASS {0} Murray checks, {1} total.",n-before,n);
        }
    }
}
