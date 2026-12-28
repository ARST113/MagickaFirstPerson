Vector3[,] bridgeLoc=new Vector3[,] {BRIDGES};
        string[] labels={"start","move","back","moveback"};
        object treasure=Room(level,"ru_s3s");
        for(int i=0;i<4;i++)for(int k=0;k<4;k++)Marks(stairs).Add(Id(labels[k]+i),Point(bridgeLoc[i,k]));
        Set(level,"mCurrentScene",stairs);
        Set(level,"mNextSceneSpawnPoint",new Magicka.Levels.SpawnPoint("ru_s3","start",true));
        Set(playerData,"mID",0);
        heroBody.MoveTo(bridgeLoc[0,0],Matrix.Identity);enter.Invoke(null,pair);
        heroBody.MoveTo(C21_BODY,Matrix.Identity);SetAngles(C21_YAW,0f);
#if BASELINE
        enter.Invoke(null,pair);
        Check(Angle("sYaw")==C21_YAW,"unexpected recovery in baseline");
        Console.WriteLine("PASS reproduced C21 yaw {0:F3} in unmodified Gate",MathHelper.ToDegrees(Angle("sYaw")));
#else
        RuntimeHooks.RuinCheckpoint(ps);
        enter.Invoke(null,pair);
        Check(Difference(Angle("sYaw"),Direction(bridgeLoc[0,0],bridgeLoc[0,1]))<.0001f,"C21");
        Console.WriteLine("PASS C21 yaw {0:F3} first frame",MathHelper.ToDegrees(Angle("sYaw")));
        int entrances=0,loads=0,free=0;
        for(int i=0;i<4;i++){
            Set(playerData,"mID",i);
            foreach(int col in new int[]{0,2})foreach(bool active in new bool[]{false,true}){
                foreach(float t in new float[]{0f,.3f,.93f,1f}){
                    Set(level,"mCurrentScene",col==2?treasure:hall);
                    Set(level,"mNextSceneSpawnPoint",new Magicka.Levels.SpawnPoint(col==2?"ru_s3s":"ru_s2","start",true));
                    Set(av,"mEvents",null);SetAngles(.6f,.2f);enter.Invoke(null,pair);
                    Check(Angle("sYaw")==.6f,"outbound transition stole view");
                    Set(level,"mCurrentScene",stairs);
                    Set(level,"mNextSceneSpawnPoint",new Magicka.Levels.SpawnPoint("ru_s3",labels[col],true));
                    Vector3 pos=Vector3.Lerp(bridgeLoc[i,col],bridgeLoc[i,col+1],t);
                    heroBody.MoveTo(pos,Matrix.Identity);
                    Set(av,"mEvents",active?evt:null);
                    SetAngles(-2.01f,.31f);enter.Invoke(null,pair);
                    Check(Difference(Angle("sYaw"),Direction(bridgeLoc[i,col],bridgeLoc[i,col+1]))<.0001f,"wrong corridor");
                    Check(heroBody.Position==pos,"moved player");
                    SetAngles(.66f,.55f);enter.Invoke(null,pair);
                    Check(Angle("sYaw")==.66f&&Angle("sPitch")==.55f,"manual turn after bridge");
                    entrances++;
                }
            }
            Set(av,"mEvents",null);
            foreach(bool isBridge in new bool[]{false,true}){
                Vector3[,] points=isBridge?bridgeLoc:loc;
                object activeRoom=isBridge?stairs:hall;
                Set(level,"mCurrentScene",activeRoom);
                foreach(string stale in new string[]{"start","move","upper","back","wrong"}){
                    Set(level,"mNextSceneSpawnPoint",new Magicka.Levels.SpawnPoint(isBridge?"ru_s3":"ru_s2",stale,true));
                    for(int n=0;n<3;n++){
                        Vector3 pos=points[i,1]+new Vector3(.003f,.13f,.002f);
                        heroBody.MoveTo(pos,Matrix.Identity);SetAngles(-1.77f,.56f);
                        RuntimeHooks.RuinCheckpoint(ps);enter.Invoke(null,pair);
                        Check(Difference(Angle("sYaw"),Direction(points[i,0],points[i,1]))<.0001f,"checkpoint "+stale);
                        Check(heroBody.Position==pos && Angle("sPitch")==-.07f,"changed placement");
                        loads++;
                        // No ApplyState event on a fairy revival, even on moveN.
                        for(int tick=0;tick<4;tick++){
                            SetAngles(.87f,.11f);
                            heroBody.MoveTo(points[i,1]+(tick%2==0?Vector3.Zero:new Vector3(15,0,-12)),Matrix.Identity);
                            enter.Invoke(null,pair);
                            Check(Angle("sYaw")==.87f&&Angle("sPitch")==.11f,"unwanted fairy turn");
                            free++;
                        }
                    }
                }
                SetAngles(.83f,.32f);heroBody.MoveTo(points[i,1]+Vector3.UnitX*.6f,Matrix.Identity);
                RuntimeHooks.RuinCheckpoint(ps);enter.Invoke(null,pair);
                heroBody.MoveTo(points[i,1],Matrix.Identity);enter.Invoke(null,pair);
                Check(Angle("sYaw")==.83f,"delayed unrelated turn");
                SetStatic(hooks,"sEnabled",false);RuntimeHooks.RuinCheckpoint(ps);
                SetStatic(hooks,"sEnabled",true);enter.Invoke(null,pair);
                Check(Angle("sYaw")==.83f,"F8 restore");
                Set(state,"mGameType",GameType.Challenge);RuntimeHooks.RuinCheckpoint(ps);
                Set(state,"mGameType",GameType.Campaign);enter.Invoke(null,pair);
                Check(Angle("sYaw")==.83f,"challenge");
            }
        }
        Console.WriteLine("PASS bridge {0} entries, {1} checkpoint restores, {2} fairy/free camera ticks, other position, F8 and challenge",entrances,loads,free);
#endif
