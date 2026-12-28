static object Room(object level,string name) {
        object sc=Raw(typeof(Magicka.Levels.GameScene));
        Set(sc,"mName",name); Set(sc,"mLevel",level);
        Set(sc,"mTriggers",Activator.CreateInstance(Find(sc.GetType(),"mTriggers").FieldType));
        object model=Child(sc,"mModel");
        Set(model,"mAnimatedLevelParts",Activator.CreateInstance(Find(model.GetType(),"mAnimatedLevelParts").FieldType));
        Set(model,"mLocators",Activator.CreateInstance(Find(model.GetType(),"mLocators").FieldType));
        return sc;
    }
    static System.Collections.IDictionary Marks(object sc) {
        object model=Find(sc.GetType(),"mModel").GetValue(sc);
        return (System.Collections.IDictionary)Find(model.GetType(),"mLocators").GetValue(model);
    }
    static float Direction(Vector3 a,Vector3 b) {
        return (float)Math.Atan2(b.X-a.X,b.Z-a.Z);
    }
    static float Difference(float a,float b) {return Math.Abs(MathHelper.WrapAngle(a-b));}
    static void GateTests(){
        Vector3[,] loc=new Vector3[,] {PATHS};
        Vector3 door=GATE_DOOR,exit=GATE_EXIT,from=GATE_BEFORE,b0=B0_BODY;
        PlayState ps=(PlayState)state;
        object level=ps.Level;
        object field=Room(level,"ru_s1"),hall=Room(level,"ru_s2"),stairs=Room(level,"ru_s3");
        Set(level,"mCurrentScene",field);
        scene=field;
        Marks(field).Add(Id("camera_door"),Point(door));
        Marks(field).Add(Id("exit"),Point(exit));
        object unlocked=Trigger(Id("open_door"),true);
        Set(state,"mGameType",GameType.Campaign);Set(state,"mCutscene",true);
        Set(camera,"mCurrentPosition",door); Mode("MoveToTarget");
        float corridor=Direction(door,exit), before=Direction(from,door);
        Console.WriteLine("Approach {0:F2} gate axis {1:F2}",MathHelper.ToDegrees(before),MathHelper.ToDegrees(corridor));
        SetAngles(before,0);PushFrame(from,.05f);
        Check(Difference(before,Angle("sYaw"))<.0001f,"opening camera changed");
        foreach(int fps in new int[]{20,30,60,144}){
            SetAngles(before,0f);
            float worst=0f;
            for(int j=0;j<=fps*7;j++){
                Vector3 pos=Vector3.Lerp(from,new Vector3(exit.X,from.Y,exit.Z),j/(fps*7f));
                float old=Angle("sYaw");
                PushFrame(pos,1f/fps);
                Check(Difference(Angle("sYaw"),old)<=2.95f/fps+.00001f,"unbounded turn");
                worst=Math.Max(worst,Difference(Angle("sYaw"),corridor));
            }
            Console.WriteLine("{0} Hz exit yaw {1:F3}, max deviation {2:F3}",fps,MathHelper.ToDegrees(Angle("sYaw")),MathHelper.ToDegrees(worst));
#if BASELINE
            Check(worst>3f,"could not reproduce R15z reversal");
#else
            Check(worst<.075f,"turned towards gate");
#endif
        }
        Set(unlocked,"mHasTriggered",false);SetAngles(corridor,0f);
        for(int j=0;j<180;j++)PushFrame(exit+Vector3.Up*1.6f,1f/60f);
        Check(Difference(Angle("sYaw"),corridor)>3f,"inactive door changed");
        Set(unlocked,"mHasTriggered",true);Set(state,"mCutscene",false);SetAngles(-.31f,-.2f);
        PushFrame(exit+Vector3.Up*1.6f,1f/60f);
        Check(Angle("sYaw")==-.31f&&Angle("sPitch")==-.2f,"free gameplay view changed");
#if !BASELINE
        Avatar av=(Avatar)Find(hooks,"sAvatar").GetValue(null);
        Set(av,"mPlayState",state);
        Body heroBody=new Body();Set(av,"mBody",heroBody);
        CollisionSkin skin=new CollisionSkin(heroBody);
        skin.AddPrimitive(new Capsule(Vector3.Zero,Matrix.Identity,.4f,.90f),1,new MaterialProperties(0f,0f,0f));
        heroBody.CollisionSkin=skin; Set(av,"mCollision",skin);
        MethodInfo enter=hooks.GetNestedType("RuinGate",Flags).GetMethod("Arrive",Flags);
        Array evt=Array.CreateInstance(Find(av.GetType(),"mEvents").FieldType.GetElementType(),1);
        string[] names={"start","move","upper","uppermove"};
        for(int i=0;i<4;i++)for(int k=0;k<4;k++)Marks(hall).Add(Id(names[k]+i),Point(loc[i,k]));
        object[] pair={state,av};
        int count=0;
        foreach(int i in new int[]{0,1,2,3}){
          Set(playerData,"mID",i);
          foreach(int col in new int[]{0,2}){
            float aim=Direction(loc[i,col],loc[i,col+1]);
            foreach(bool script in new bool[]{false,true})foreach(float t in new float[]{0f,.03f,.25f,.51f,.93f,1f})foreach(float yaw in new float[]{B0_YAW,0f,-3.14f,3.14f}){
                Set(level,"mCurrentScene",col==2?stairs:field);enter.Invoke(null,pair);
                Set(level,"mCurrentScene",hall);
                Set(level,"mNextSceneSpawnPoint",new Magicka.Levels.SpawnPoint("ru_s2",names[col],true));
                SetAngles(yaw,.65f);
                heroBody.MoveTo(exit,Matrix.Identity);
                enter.Invoke(null,pair);
                Check(Angle("sYaw")==yaw&&Angle("sPitch")==.65f,"unplaced body");
                Vector3 pos=Vector3.Lerp(loc[i,col],loc[i,col+1],t);
                if(i==0 && col==0 && t==1f)pos=b0;
                heroBody.MoveTo(pos,Matrix.Identity);
                Set(av,"mEvents",script?evt:null);
                SetAngles(yaw,.65f);
                enter.Invoke(null,pair);
                Check(Difference(Angle("sYaw"),aim)<.00001f&&Angle("sPitch")==-.07f,"initial orientation "+i+" "+col+" "+t+" "+script+" yaw "+Angle("sYaw")+" vs "+aim);
                Check(heroBody.Position==pos,"teleported the player");
                // Even if input arrives before the first CameraPose, do not
                // undo an immediate mouse delta or a later revisit.
                SetAngles(-1.72f,.24f);
                for(int j=0;j<12;j++){
                    if(j==3)Set(av,"mEvents",null);
                    if(j==8)heroBody.MoveTo(loc[i,col],Matrix.Identity);
                    enter.Invoke(null,pair);
                    Check(Angle("sYaw")==-1.72f && Angle("sPitch")==.24f,"manual turn overridden");
                }
                count++;
            }
          }
        }
        Set(playerData,"mID",0);
        foreach(string reason in new string[]{"wrong floor","checkpoint","f8 late","wrong room","missing","height","spawn=false","player index","other level"}){
           Set(av,"mEvents",null);
           Set(level,"mCurrentScene",reason=="f8 late"?stairs:field);
           enter.Invoke(null,pair);
           Set(level,"mCurrentScene",reason=="wrong room"?stairs:hall);
           Set(level,"mNextSceneSpawnPoint",new Magicka.Levels.SpawnPoint("ru_s2",reason=="wrong floor"?"upper":reason=="checkpoint"?"move":"start",reason!="spawn=false"));
           if(reason=="missing")Marks(hall).Remove(Id("move0"));
           if(reason=="player index")Set(playerData,"mID",4);
           if(reason=="other level")Set(field,"mLevel",null);
           heroBody.MoveTo(b0+(reason=="height"?Vector3.Up*8f:Vector3.Zero),Matrix.Identity);
           SetAngles(-1.7f,.31f);
           enter.Invoke(null,pair);
           Check(Angle("sYaw")==-1.7f&&Angle("sPitch")==.31f,"unexpected entry "+reason);
           if(reason=="missing")Marks(hall).Add(Id("move0"),Point(loc[0,1]));
           Set(playerData,"mID",0);Set(field,"mLevel",level);
        }
        Console.WriteLine("PASS {0} arrivals, {1} manual angles, 9 exclusions, lower {2:F4} degrees, upper {3:F4} degrees.",count,count*12,MathHelper.ToDegrees(Direction(loc[0,0],loc[0,1])),MathHelper.ToDegrees(Direction(loc[0,2],loc[0,3])));
#endif
    }
