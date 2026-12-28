static void PushFrame(Vector3 pos,float dt) {
        object[] args=new object[]{state,camera,pos,dt,Vector3.Zero};
        frame.Invoke(null,args);
        Check((Vector3)args[2]==pos&&(Vector3)args[4]==Vector3.Zero,"displaced player or camera");
    }
    static void SetAngles(float yaw,float pitch) {
        SetStatic(hooks,"sYaw",yaw);
        SetStatic(hooks,"sPitch",pitch);
    }
    static float Angle(string field){return (float)Find(hooks,field).GetValue(null);}
    static void VerifyNoJump(string name,Vector3 pos){
        SetAngles(-.46f,.33f);
        PushFrame(pos,.01f);
        Check(Math.Abs(MathHelper.WrapAngle(Angle("sYaw")+.46f))<.0296f&&Math.Abs(Angle("sPitch")-.33f)<.0296f,name+": unexpected jump");
    }
    static object Point(Vector3 pos) {
        object item=Raw(typeof(PlayState).Assembly.GetType("Magicka.Levels.Locator"));
        Set(item,"Transform",Matrix.CreateTranslation(pos));
        return item;
    }
    static void PortusTests(){
        Vector3[] start={STARTS};
        Vector3 before=EYE12,arrival=EYE13,after=EYE14,spawn=BOSS_SPAWN;
        Mode("MoveToTarget");
        object model=Child(scene,"mModel");
        Set(model,"mAnimatedLevelParts",Activator.CreateInstance(Find(model.GetType(),"mAnimatedLevelParts").FieldType));
        System.Collections.IDictionary pts=(System.Collections.IDictionary)Activator.CreateInstance(Find(model.GetType(),"mLocators").FieldType);
        Set(model,"mLocators",pts);
        for(int i=0;i<4;i++) pts.Add(Id("start"+i),Point(start[i]));
        pts.Add(Id("boss_spawn"),Point(spawn));
        Set(playerData,"mID",0);
        Set(leave[0],"mHasTriggered",true);
        SetAngles(YAW12,PITCH12);
        // Activate old clock from V12, but instantaneous position from V13.
        PushFrame(arrival,1f/60f);
        Console.WriteLine("V12 -> first V13 frame yaw {0:F6} pitch {1:F6} vs settled V14 {2:F6} {3:F6}",
            MathHelper.ToDegrees(Angle("sYaw")),MathHelper.ToDegrees(Angle("sPitch")),MathHelper.ToDegrees(YAW14),MathHelper.ToDegrees(PITCH14));
#if BASELINE
        Check(Math.Abs(MathHelper.WrapAngle(Angle("sYaw")-YAW14))>2f,"old transition not reproduced");
        SetAngles(YAW13,PITCH13);
        PushFrame(arrival,1f/60f);
        Check(Math.Abs(MathHelper.WrapAngle(Angle("sYaw")-YAW14))>.56f,"old intermediate angle not reproduced");
        Console.WriteLine("PASS reproduced obsolete rotation on R15w");
#else
        Check(Math.Abs(Angle("sYaw")-YAW14)<.00001f && Math.Abs(Angle("sPitch")-PITCH14)<.00001f,"V13 cut");
        PushFrame(after,.05f);
        Check(Math.Abs(Angle("sYaw")-YAW14)<.00001f && Math.Abs(Angle("sPitch")-PITCH14)<.00001f,"V14 drift");
        VerifyNoJump("prewarp",before);
        VerifyNoJump("other slot",start[1]+Vector3.Up*1.45f);
        VerifyNoJump("outside arrival radius",arrival+Vector3.UnitX*.6f);
        Set(ending,"mHasTriggered",false); VerifyNoJump("intro",arrival); Set(ending,"mHasTriggered",true);
        Set(leave[0],"mHasTriggered",false); VerifyNoJump("first line",arrival);
        Set(leave[1],"mHasTriggered",true); VerifyNoJump("other player already removed",arrival);
        Set(leave[1],"mHasTriggered",false); Set(leave[0],"mHasTriggered",true);
        Set(state,"mCutscene",false); VerifyNoJump("free camera",arrival); Set(state,"mCutscene",true);
        Set(state,"mGameType",GameType.Challenge); VerifyNoJump("challenge",arrival); Set(state,"mGameType",GameType.Campaign);
        Set(scene,"mName","sw_s6"); VerifyNoJump("wrong scene",arrival); Set(scene,"mName","sw_s7BF");
        pts.Remove(Id("boss_spawn")); VerifyNoJump("missing boss_spawn",arrival);pts.Add(Id("boss_spawn"),Point(spawn));
        pts.Remove(Id("start0")); VerifyNoJump("missing start0",arrival);pts.Add(Id("start0"),Point(start[0]));
        Set(playerData,"mID",4);VerifyNoJump("bad id",arrival);
        Set(leave[0],"mHasTriggered",false);
        int angles=0;
        for(int i=0;i<4;i++){
            Set(playerData,"mID",i);
            Set(leave[i],"mHasTriggered",true);
            foreach(string mode in new string[]{"MoveToTarget","FollowPlayers","FollowEntity"}){
              Mode(mode);
              foreach(float dt in new float[]{0f,1f/20f,1f/30f,1f/60f,1f/120f,.14f}){
                foreach(float initial in new float[]{-3.1f,0f,3.1f,YAW12,YAW13}){
                   SetAngles(initial,-.45f);
                   Vector3 pos=start[i]+Vector3.Up*1.4481f;
                   Vector3 ray=ground+Vector3.Up*1.15f-pos;
                   PushFrame(pos,dt);
                   Check(Math.Abs(Angle("sYaw")-(float)Math.Atan2(ray.X,ray.Z))<.00001f&&
                       Math.Abs(Angle("sPitch")-(float)Math.Atan2(ray.Y,Math.Sqrt(ray.X*ray.X+ray.Z*ray.Z)))<.00001f,"heading after warp");
                   angles++;
                }
              }
            }
            Set(leave[i],"mHasTriggered",false);
        }
        Console.WriteLine("PASS {0} Portus shots, V12/V13/V14, 12 exclusions, 4 players, 3 camera modes, 0 to 140ms.",angles);
#endif
        Set(leave[0],"mHasTriggered",false);
        Set(playerData,"mID",0);
        Mode("MoveToTarget");
    }
