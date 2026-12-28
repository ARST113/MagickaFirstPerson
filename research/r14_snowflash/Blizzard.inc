        static void ValidateSnow(string root){
            var source=VisualEffect.FromFile(Path.Combine(root,"Magick_Generic.xml"));
            var other=VisualEffect.FromFile(Path.Combine(root,"Magick_Generic_2.xml"));
            var weather=VisualEffect.FromFile(Path.Combine(root,"Magick_Blizzard.xml"));
            var manager=Magicka.Graphics.EffectManager.Instance;
            var id=new Magicka.Graphics.VisualEffectReference();
            id.ID=0;id.Hash=37;
            Check(source.Duration==2f && source.Emitters.Count==14,"global source");
            const int template=896624534;
            var oldLightning=sThunderLimited;
            int logs=messages;
            for(int i=1;i<=19;i++){
                PlayState ps=new PlayState();
                sAvatar=new Avatar();sAvatar.PlayState=ps;
                sAvatar.Magick=new Magicka.GameLogic.Entities.Abilities.SpecialAbilities.Blizzard();
                GameStateManager.Instance.CurrentState=ps;
                Player p=new Player();p.Avatar=sAvatar;
                Game.Instance.Players=new Player[]{null,p};
                sSavedCamera=new Camera();
                RenderActive=sRemapped=sDrawActive=true;
                var mode=Magicka.Network.NetworkState.Offline;
                int hash=template;
                var actor=sAvatar;
                var active=source;
                id.Hash=37;
                switch(i){
                    case 1:actor=new Avatar();break;
                    case 2:sAvatar.Dead=true;break;
                    case 3:ps.IsPaused=true;break;
                    case 4:ps.IsInCutscene=true;break;
                    case 5:RenderActive=false;break;
                    case 6:sDrawActive=false;break;
                    case 7:sRemapped=false;break;
                    case 8:sSavedCamera=null;break;
                    case 9:Game.Instance.Players=new Player[]{p,new Player()};break;
                    case 10:mode=Magicka.Network.NetworkState.Client;break;
                    case 11:mode=Magicka.Network.NetworkState.Server;break;
                    case 12:sAvatar.Magick=new object();break;
                    case 13:active=weather;break;
                    case 14:active=other;break;
                    case 15:hash=17;break;
                    case 16:id.Hash=36;break;
                    case 17:sAvatar.Magick=null;break;
                    case 18:ps.Initialized=false;break;
                }
                manager.Load(active);
                ThunderCastVisual(actor,hash,id,mode);
                if (i<19) Check(Object.ReferenceEquals(manager.Used,active.Emitters),"Blizzard context "+i);
            }
            var after=manager.Used;
            Check(!Object.ReferenceEquals(after,source.Emitters),"no blizzard adjustment");
            int changes=0,original=0;
            for(int i=0;i<12;i++)Check(Object.ReferenceEquals(after[i],source.Emitters[i]),"runes");
            for(int i=12;i<=13;i++){
                var a=source.Emitters[i];var b=after[i];
                Check(!Object.ReferenceEquals(a,b),"shared emitter");
                foreach(var k in a.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)){
                    if(k.Name=="mColorAMin" || k.Name=="mColorAMax"){
                        var oldKeys=(KeyedValue[])k.GetValue(a);
                        var newKeys=(KeyedValue[])k.GetValue(b);
                        Check(oldKeys.Length==1 && newKeys.Length==1 && !Object.ReferenceEquals(oldKeys,newKeys) &&
                            oldKeys[0].Value==1f && newKeys[0].Value==(i==12?.06f:.03f),"snow alpha");
                        ++changes;
                    }else{ Check(Object.Equals(k.GetValue(a),k.GetValue(b)),k.Name);++original; }
                }
                var rates=(KeyedValue[])Field(a,"mParticlesPerSecond");
                Console.Write("Blizzard sprite "+Field(a,"mParticle")+" alpha "+((KeyedValue[])Field(b,"mColorAMin"))[0].Value+" rates");
                foreach (KeyedValue rate in rates) Console.Write(" "+rate.Time+"s="+rate.Value);
                Console.WriteLine();
                Check(rates.Length==4 && Math.Abs(rates[2].Time-1.8f)<.001f&&Math.Abs(rates[3].Time-1.9f)<.001f,"timing");
            }
            manager.Load(source);
            ThunderCastVisual(sAvatar,template,id,Magicka.Network.NetworkState.Offline);
            Check(Object.ReferenceEquals(after,manager.Used) && Object.ReferenceEquals(oldLightning,sThunderLimited),"cache");
            Check(messages==logs+1 && msg.Contains("Blizzard cast=78/79"),"single diagnostic");
            Console.WriteLine("PASS 18 Blizzard exclusions, 12 untouched emitters, {0} alpha changes, {1} retained fields, separate Thunder cache",changes,original);
        }

