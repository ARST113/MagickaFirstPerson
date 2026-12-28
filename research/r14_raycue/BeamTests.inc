        static void BeamTests(){
            Reset();
            Vector3 contact=sAvatar.Position+Vector3.UnitZ*.3f;
            Vector3 start=sAvatar.Position-Vector3.UnitZ*6f;
            var mode=Magicka.Network.NetworkState.Offline;
            const DamageResult ok=DamageResult.Damaged;
            DamageTaken(sAvatar,enemy,contact,800f,ok,mode);
            Check(sDamageCue==null,"old capsule contact shows no rear hit");
            var prev=BeginRailContact(sAvatar,enemy,contact,start,Vector3.UnitZ);
            try {
                for(int n=0;n<5;n++){
                    DamageTaken(sAvatar,enemy,contact,n==2?800f:700f,n==2?ok:DamageResult.None,mode);
                }
                Check(sDamageCue!=null && Math.Abs(Math.Abs(sDamageCue.Bearing)-MathHelper.Pi)<.0001f,"rear, one of five damaged");
                var sub=BeginRailContact(sAvatar,enemy,contact,sAvatar.Position+5*Vector3.UnitZ,Vector3.Forward);
                try {
                    DamageTaken(sAvatar,enemy,contact,800f,ok,mode);
                    Check(sDamageCue==null,"front hit replaces rear");
                } finally {EndRailContact(sub);}
                DamageTaken(sAvatar,enemy,contact,800f,ok,mode);
                Check(sDamageCue!=null,"nested restoration");
                DamageTaken(sAvatar,new Character(),contact,800f,ok,mode);
                Check(sDamageCue==null,"unrelated caster");
                DamageTaken(sAvatar,enemy,contact+Vector3.UnitZ,800f,ok,mode);
                Check(sDamageCue==null,"unrelated point");
                bool isolated=false;
                Thread thread=new Thread(delegate(){isolated=sRailContact.Target==null;});
                thread.Start();thread.Join();
                Check(isolated,"thread isolation");
            } finally {EndRailContact(prev);}
            Check(sRailContact.Target==null && sRailContact.Source==null,"release references");
            DamageTaken(sAvatar,enemy,contact,800f,ok,mode);
            Check(sDamageCue==null,"following nonbeam independent");
            Reset();
            for(int i=0;i<18;i++){
                Reset();
                var result=ok;
                var actor=sAvatar;Entity src=enemy;
                float prior=800f;
                Vector3 ray=Vector3.UnitZ;
                Vector3 from=start;
                var network=mode;
                switch(i){
                    case 0: prior=700;break;
                    case 1: result=DamageResult.Hit;break;
                    case 2: result=DamageResult.Deflected;break;
                    case 3: result=DamageResult.Healed;break;
                    case 4: network=Magicka.Network.NetworkState.Client;break;
                    case 5: network=Magicka.Network.NetworkState.Server;break;
                    case 6: Game.Instance.PlayerCount=2;break;
                    case 7: src=sAvatar;break;
                    case 8: actor=new Avatar();break;
                    case 9: ray=Vector3.Up;break;
                    case 10: ray=Vector3.Zero;break;
                    case 11: ray.Z=float.NaN;break;
                    case 12: from.X=float.PositiveInfinity;break;
                    case 13: sDamageDirection=false;break;
                    case 14: sAvatar.PlayState.IsInCutscene=true;break;
                    case 15: RenderActive=false;break;
                    case 16: sAvatar.Dead=true;break;
                    case 17: sAvatar.PlayState.IsPaused=true;break;
                }
                prev=BeginRailContact(actor,src,contact,from,ray);
                try { DamageTaken(actor,src,contact,prior,result,network); }
                finally { EndRailContact(prev); }
                Check(sDamageCue==null,"beam filter "+i);
            }
            int checkedAngles=0;
            foreach(float yaw in new float[]{0f,1.9f,-2.5f,3.1414f}){
                for(int i=0;i<360;i++){
                    Reset();SetView(yaw,0);
                    float b=MathHelper.ToRadians(i);
                    Vector3 towards=new Vector3((float)Math.Sin(b),.10f,(float)Math.Cos(b));
                    Vector3 pos=sAvatar.Position+towards*7f+Vector3.Right*.2f;
                    Vector3 axis=Vector3.Normalize(-towards);
                    Vector3 side=i%2==0?contact:new Vector3(float.NaN,float.NaN,float.NaN);
                    prev=BeginRailContact(sAvatar,enemy,side,pos,axis);
                    try { DamageTaken(sAvatar,enemy,side,800f,ok,mode); }
                    finally { EndRailContact(prev); }
                    float delta=Math.Abs(MathHelper.WrapAngle(yaw-b));
                    if(delta<.94f) Check(sDamageCue==null,"front angle");
                    if(delta>1.025f) Check(sDamageCue!=null,"back angle");
                    if(sDamageCue!=null){
                        Check(Math.Abs(MathHelper.WrapAngle(sDamageCue.Bearing-b))<.0002f,"segment, not attacker");
                        checkedAngles++;
                    }
                }
            }
            Check(checkedAngles>900,"too few bearings");
            Console.WriteLine("PASS 1440 segment bearings incl. NaN contact, rear/forward, reflection or portal start, 18 gates, 5 damage slots, nested/thread isolation and cleanup");
        }

