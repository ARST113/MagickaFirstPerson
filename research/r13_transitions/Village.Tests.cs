using System;
using System.Reflection;
using System.Runtime.Serialization;
using System.Collections.Generic;
using MagickaFirstPerson;
using Magicka.GameLogic.GameStates;
using Magicka.Levels;
using Magicka.Network;
internal static class VillageTest
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static Assembly game = typeof(PlayState).Assembly;
    static object Raw(Type t) {
        object item=FormatterServices.GetUninitializedObject(t);
        GC.SuppressFinalize(item);
        return item;
    }
    static FieldInfo Find(object x,string name){
        Type type = x as Type;
        return (type==null?x.GetType():type).GetField(name,Flags);
    }
    static void Set(object obj,string field,object value) {
        Find(obj,field).SetValue(obj is Type ? null : obj,value);
    }
    static object Get(object obj,string field){return Find(obj,field).GetValue(obj);}
    static object Child(object parent, string field) {
        object child=Raw(Find(parent,field).FieldType);
        Set(parent,field,child);
        return child;
    }
    static void Check(bool test, string msg) {
        if(!test) throw new Exception(msg);
        Console.WriteLine("PASS "+msg);
    }
    static object trigger;
    static void Execute() {
        trigger.GetType().GetMethod("Execute",Flags).Invoke(trigger,new object[]{null,false});
    }
    public static void Main() {
        object state=Raw(typeof(PlayState));
        Set(typeof(PlayState),"sRecentPlayState",state);
        object level=Child(state,"mLevel");
        GameScene scene=(GameScene)Child(level,"mCurrentScene");
        Set(scene,"mName","md_s2");
        Set(scene,"mLevel",level);
        Set(typeof(RuntimeHooks),"sEnabled",true);
        Child(game.GetType("Magicka.Network.NetworkManager",true),"sSingelton");
        object controls=Child(game.GetType("Magicka.GameLogic.Controls.ControlManager",true),"mSingelton");
        List<object> locks=new List<object>(); locks.Add(level);
        Set(controls,"mLimitInput",locks);
        object hud=Child(game.GetType("Magicka.Graphics.TutorialManager",true),"mSingelton");
        Set(hud,"mNewHint",-967865222);
        trigger=Raw(game.GetType("Magicka.Levels.Triggers.Trigger"));
        Set(trigger,"mIDString","nextscene");
        Set(trigger,"mGameScene",scene);
        Set(trigger,"mRepeat",10f);
        Set(trigger,"mConditions",Array.CreateInstance(Find(trigger,"mConditions").FieldType.GetElementType(),0));
        Type actionSet=Find(trigger,"mActions").FieldType.GetElementType();
        Array actions=Array.CreateInstance(actionSet,1);
        actions.SetValue(Array.CreateInstance(actionSet.GetElementType(),0),0);
        Set(trigger,"mActions",actions);
        Set(state,"mCutscene",true);
        Set(state,"mCutsceneSkipTrigger",-931294930);
        for(int i=0;i<20;i++) Execute();
        Check(!(bool)Get(trigger,"mHasTriggered") && (float)Get(trigger,"mTimeTillRepeat")==0f,"active dialogue does not consume exit");
        Check((bool)Get(state,"mCutscene") && (int)Get(state,"mCutsceneSkipTrigger")==-931294930 && (int)Get(hud,"mNewHint")==-967865222,"cutscene, skip id and hint intact");
        Check(!RuntimeHooks.DeferVillageExit("nextscene",scene,true,NetworkState.Offline),"forced triggers unchanged");
        Check(!RuntimeHooks.DeferVillageExit("nextscene",scene,false,NetworkState.Client) && !RuntimeHooks.DeferVillageExit("nextscene",scene,false,NetworkState.Server),"multiplayer unchanged");
        Check(!RuntimeHooks.DeferVillageExit("skip_vlad",scene,false,NetworkState.Offline),"skip_vlad remains available");
        Set(scene,"mName","md_s3");
        Check(!RuntimeHooks.DeferVillageExit("nextscene",scene,false,NetworkState.Offline),"other scenes unchanged");
        Set(scene,"mName","md_s2");
        Set(typeof(RuntimeHooks),"sEnabled",false);
        Check(!RuntimeHooks.DeferVillageExit("nextscene",scene,false,NetworkState.Offline),"mod off unchanged");
        Set(typeof(RuntimeHooks),"sEnabled",true);
        Set(state,"mCutscene",false);
        Execute();
        Check(!(bool)Get(trigger,"mHasTriggered") && locks.Contains(level),"wait for delayed native EnableInput");
        locks.Clear();
        locks.Add(new object());
        Execute();
        Check((bool)Get(trigger,"mHasTriggered") && (float)Get(trigger,"mTimeTillRepeat")==10f,"native exit commits after release");
        Check((int)Get(hud,"mNewHint")==0 && locks.Count==1,"only legacy bomb hint retired, unrelated locks untouched");
        Set(hud,"mNewHint",12345);
        Check(!RuntimeHooks.DeferVillageExit("nextscene",scene,false,NetworkState.Offline) && (int)Get(hud,"mNewHint")==12345,"other hints preserved");
    }
}

