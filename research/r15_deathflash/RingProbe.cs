// The controls below are plain data stubs. The hooks themselves are extracted
// from RuntimeHooks.cs after applying the diff to an isolated R15r snapshot.
using System;
using ActionFlash = Magicka.Levels.Triggers.Actions.Flash;
using GameScene = Magicka.Levels.GameScene;

namespace Magicka
{
    namespace Levels
    {
        class GameScene { public string Name = "sw_s6"; public bool Indoors = true; }
        namespace Triggers
        {
            class Trigger { public int ID = -1308833696; }
            namespace Actions
            {
                class Flash
                {
                    public float Duration = .25f;
                    public Trigger Trigger = new Trigger();
                    public GameScene GameScene = new GameScene();
                }
            }
        }
    }
}
class Level { public bool Busy; public GameScene CurrentScene; }
enum GameType { Campaign, Challenge }
class PlayState
{
    public bool Initialized = true, IsPaused, IsInCutscene;
    public GameType GameType = GameType.Campaign;
    public Level Level = new Level();
    public object Camera = new object();
}
class Avatar { public bool Dead; public PlayState PlayState = new PlayState(); }
class GameStateManager
{
    public static GameStateManager Instance = new GameStateManager();
    public object CurrentState;
}
static class SpireView
{
    public static bool Single = true;
    public static bool Local() { return Single; }
}
internal static class Probe
{
    static bool RenderActive, sRemapped;
    static Avatar sAvatar;
    static object sSavedCamera;
    static int checks;
    static void LogError(Exception error) { throw error; }
    // INSERT_HOOK

    static void Check(bool ok,string why)
    {
        ++checks;
        if(!ok) throw new Exception(why);
    }
    static ActionFlash SetRoom(string room)
    {
        ActionFlash a = new ActionFlash();
        a.GameScene.Name = room;
        sAvatar = new Avatar();
        sAvatar.PlayState.Level.CurrentScene = a.GameScene;
        GameStateManager.Instance.CurrentState = sAvatar.PlayState;
        sSavedCamera = sAvatar.PlayState.Camera;
        RenderActive = true; sRemapped = true; SpireView.Single = true;
        WeatherSource(null,false);
        return a;
    }
    static void Unchanged(string why)
    {
        foreach(float x in new float[] {-.07f,0f,.01f,.25f,.75f,1f})
            Check(WeatherBrightness(x)==x,why);
    }
    static void Original(ActionFlash a,string why)
    {
        WeatherSource(a,true); Unchanged(why);
    }
    static void Storm()
    {
        Check(Math.Abs(WeatherBrightness(.75f)-.075f)<.000001f,"stock peak");
        Check(WeatherBrightness(0f)==0f && WeatherBrightness(-.001f)==-.001f,"end of life");
    }
    static void Ring(PlayState owner,bool idle)
    {
        WeatherSource(null,false); // called by every stock Flash.Execute
        DeathRingSource(owner,idle);
    }
    static void Reduced()
    {
        Check(WeatherBrightness(.75f)==.25f,"one third of the original peak");
        Check(WeatherBrightness(0f)==0f && WeatherBrightness(-.001f)==-.001f,"nonpositive samples");
    }
    static void CheckRing()
    {
        foreach(string name in new string[]{"nh_s3BF","NH_S3bf"})
        {
            ActionFlash a=SetRoom(name);
            a.GameScene.Indoors=false;
            PlayState state=sAvatar.PlayState;
            Unchanged("no event");
            Ring(state,true);
            Reduced();
            foreach(int fps in new int[]{20,24,30,50,60,90,120,144,240})
            foreach(float speed in new float[]{1f,.5f})
            {
                float remaining=.2f, previous=.25f;
                do
                {
                    remaining-=speed/fps;
                    float stock=remaining/.2f*.75f;
                    float sample=WeatherBrightness(stock);
                    Check(sample<=previous && Math.Abs(sample-(stock>0f ? stock/3f : stock))<.000001f,"linear ring ramp");
                    previous=sample;
                    RenderActive=false;
                    Check(WeatherBrightness(stock)==stock,"F8 same sample");
                    RenderActive=true;
                }while(remaining>0f);
            }
            RenderActive=false; Ring(state,true); Unchanged("F8 at start"); RenderActive=true; Reduced();
            SpireView.Single=false; Unchanged("multiplayer"); SpireView.Single=true;
            sRemapped=false; Unchanged("bindings"); sRemapped=true;
            state.IsInCutscene=true; Unchanged("cutscene"); state.IsInCutscene=false;
            state.IsPaused=true; Unchanged("pause"); state.IsPaused=false;
            state.Level.Busy=true; Unchanged("level transition"); state.Level.Busy=false;
            state.Initialized=false; Unchanged("loading"); state.Initialized=true;
            state.Level.CurrentScene=new GameScene(); state.Level.CurrentScene.Name=name;
            state.Level.CurrentScene.Indoors=false; Unchanged("reload same map");
            state.Level.CurrentScene=a.GameScene;
            sSavedCamera=new object(); Unchanged("another camera"); sSavedCamera=state.Camera;
            sAvatar.Dead=true; Unchanged("dead"); sAvatar.Dead=false;
            GameStateManager.Instance.CurrentState=null; Unchanged("menu"); GameStateManager.Instance.CurrentState=state;
            Reduced();
            WeatherSource(null,false); Unchanged("any later spell clears ring");
            Ring(state,false); Unchanged("any earlier spell prevents ring tag");
            Ring(state,true); Reduced();
            Ring(state,false); Unchanged("overlapping ring");
            Ring(null,true); Unchanged("null scene owner");
            Ring(new PlayState(),true); Unchanged("different play state");
            state.GameType=GameType.Challenge; Ring(state,true); Unchanged("other mode");
            state.GameType=GameType.Campaign; a.GameScene.Indoors=true; Ring(state,true); Unchanged("wrong environment");
            a.GameScene.Indoors=false; Ring(state,true); Reduced();
            WeatherSource(null,false); WeatherSource(a,true); Unchanged("non-weather script in nh_s3bf");
            a=SetRoom("sw_s6"); WeatherSource(a,true); Storm();
            Ring(sAvatar.PlayState,false); Unchanged("overlap clears old weather");
            Ring(sAvatar.PlayState,true); Unchanged("no ring tag in storm room");
        }
        foreach(string name in new string[]{"nh_s1","nh_s2","nh_s3","nh_s3BFS","sw_s7BF","",null})
        {
            ActionFlash a=SetRoom(name); a.GameScene.Indoors=false;
            Ring(sAvatar.PlayState,true); Unchanged("wrong Death room");
        }
    }
    public static void Main()
    {
        CheckRing();
        foreach(string name in new string[]{"sw_s6","sw_s7BF","SW_S6","Sw_S7bf"})
        {
            ActionFlash a = SetRoom(name);
            Unchanged("no weather");
            WeatherSource(a,true);
            Storm();
            foreach(int fps in new int[]{20,30,50,60,90,120,144,240})
            {
                float remaining = .25f, previous = .075f;
                do
                {
                    remaining -= 1f/fps;
                    float stock = remaining/.25f*.75f;
                    float sample = WeatherBrightness(stock);
                    Check(sample<=previous && Math.Abs(sample-(stock>0f ? stock*.10f : stock))<.000001f,"linear ramp");
                    previous = sample;
                    RenderActive = false;
                    Check(Math.Abs(WeatherBrightness(stock)-stock)<.000001f,"F8 same sample");
                    RenderActive = true;
                } while(remaining>0f);
            }
            RenderActive = false;
            WeatherSource(a,true); Unchanged("F8 at start");
            RenderActive = true; Storm();
            SpireView.Single = false; Unchanged("multiplayer"); SpireView.Single = true;
            sRemapped = false; Unchanged("no FPS bindings"); sRemapped = true;
            object camera = sSavedCamera;
            sSavedCamera = null; Unchanged("camera off");
            sSavedCamera = new object(); Unchanged("different camera");
            sSavedCamera = camera;
            PlayState state = sAvatar.PlayState;
            state.Level.CurrentScene = new GameScene();
            state.Level.CurrentScene.Name = name;
            Unchanged("same name after reload");
            state.Level.CurrentScene = a.GameScene;
            state.Level.Busy = true; Unchanged("busy"); state.Level.Busy = false;
            state.IsPaused = true; Unchanged("pause"); state.IsPaused = false;
            state.Initialized = false; Unchanged("loading"); state.Initialized = true;
            sAvatar.Dead = true; Unchanged("dead"); sAvatar.Dead = false;
            GameStateManager.Instance.CurrentState = null;
            Unchanged("menu"); GameStateManager.Instance.CurrentState = state;
            sAvatar.PlayState = new PlayState(); Unchanged("another state"); sAvatar.PlayState = state;
            Storm();
            WeatherSource(null,false); Unchanged("spell after weather");
            WeatherSource(a,false); Unchanged("earlier spell still active");
            WeatherSource(a,true); Storm();
            a.Trigger.ID++; Original(a,"unrelated 250 ms script");
            a.Trigger.ID--; a.Duration = .125f; Original(a,"wrong duration");
            a.Duration=.25f; a.GameScene.Indoors=false; Original(a,"outdoor scene");
            a.GameScene.Indoors=true; a.Trigger=null; Original(a,"no trigger");
        }
        foreach(string name in new string[]{"sw_s1","sw_s5","sw_s6S","sw_s7","havindr_s5","wc_s2","",null})
            Original(SetRoom(name),"another room");
        Console.WriteLine("PASS {0} checks. 1 Death arena + 2 storm rooms, 20-240 Hz, 0.5x and 1x, F8 in both directions, restarts, invalid inputs, transitions and overlap",checks);
    }
}
