// Isolated API check (no game execution) and projection/return-effect tests.
// The runnable probe uses the real XNA vectors and PolygonHead data model.
// Only the two emitter sinks are recorded instead of sending data to a GPU.
using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.ParticleEffects;
using Magicka.GameLogic.Entities;
using Magicka.Graphics;
using Magicka.Network;
using GameItem = Magicka.GameLogic.Entities.Items.Item;

namespace FirstPersonMod.Research.Hands
{
    static class NativeGeometryProbe
    {
        public static GameItem weapon;
        public static GameItem EquippedItem(Avatar owner, int slot) { return slot == 0 ? weapon : null; }
    }
}

#if PROBE
internal class Camera { public Vector3 Position, Direction; public float Fov; }
namespace Magicka
{
    internal static class Helper
    {
        public static int GetHashCodeCustom(string name) { return name == "gungner" ? 11 : 0; }
    }
}
namespace Magicka.Network
{
    public enum NetworkState { Offline, Other }
    internal class NetworkManager
    {
        private static readonly NetworkManager instance = new NetworkManager();
        public static NetworkManager Instance { get { return instance; } }
        public NetworkState Mode;
        public NetworkState State { get { return Mode; } }
    }
}
namespace Magicka.GameLogic.Entities
{
    public class Avatar { public bool Dead; }
}
namespace Magicka.GameLogic.Entities.Items
{
    public class Item
    {
        public Avatar Owner;
        public bool Visible, Attached = true;
        public string Name = "weapon_gungnr";
        protected VisualEffectReference mPassiveAbilityEffect;
        public void Set(int slot,int id) { mPassiveAbilityEffect.ID=slot; mPassiveAbilityEffect.Hash=id; }
    }
}
namespace Magicka.Graphics
{
    public struct VisualEffectReference { public int ID, Hash; }
    public sealed class EffectManager
    {
        private VisualEffect[] mEffects = new VisualEffect[4];
        public int[] ids = { 12, 14, 16, 18 };
        public static readonly EffectManager Instance = new EffectManager();
        public VisualEffect template;
        public VisualEffect[] Slots { get { return mEffects; } }
        public bool IsActive(ref VisualEffectReference key)
        { return key.ID >= 0 && ids[key.ID] == key.Hash && mEffects[key.ID].Emitters != null; }
        public bool TryGetEffect(int hash, out VisualEffect effect)
        { effect = template; return hash == 11; }
    }
}
#endif

static class Standalone
{
    static Camera sSavedCamera;
    static Avatar sAvatar;
    static bool RenderActive, sRemapped, HandsRenderAllowed;
    static void LogError(Exception error) { throw error; }
    // INSERT_GLOW
#if PROBE
    private static Matrix emitted, prior;
    private static ContinuousEmitter used;
    private static void Require(bool ok,string why) { if(!ok) throw new Exception(why); }
    private static void Capture(ContinuousEmitter emitter,float dt,float prev,float now,float time,float last,
        ref Matrix m,ref Matrix before)
    {
        Require(dt==.01f && prev==.04f && now==.05f && time==.58f && last==.57f,"changed timing");
        used=emitter; emitted=m; prior=before;
    }
    private static ContinuousEmitter Emit(IParticleEmitter emitter,float distance)
    {
        Matrix m=Matrix.CreateTranslation(sSavedCamera.Position+sSavedCamera.Direction*distance);
        Matrix before=Matrix.CreateTranslation(3,4,5), a=m,b=before;
        used=null; emitter.Update(.01f,.04f,.05f,.58f,.57f,ref m,ref before);
        Require(used!=null && a==m && b==before,"source matrices");
        return used;
    }
    private static KeyedValue[] Keys(ContinuousEmitter e,string field)
    {
        return (KeyedValue[])typeof(ContinuousEmitter).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(e);
    }
    private static void Factor(ContinuousEmitter stock,ContinuousEmitter close,string field,float factor)
    {
        KeyedValue[] a=Keys(stock,field), b=Keys(close,field);
        Require(a!=b && a.Length>0 && a.Length==b.Length,field+" shared/size");
        for(int i=0;i<a.Length;i++) Require(a[i].Time==b[i].Time && Math.Abs(b[i].Value-a[i].Value*factor)<.00001f,field);
    }
    public static void Check(string xmlPath)
    {
        System.Xml.XmlDocument xml=new System.Xml.XmlDocument();
        xml.Load(xmlPath);
        ContinuousEmitter stock=new ContinuousEmitter(xml.SelectSingleNode("/Effect/ContinuousEmitter"),10,1);
        ParticleEmitterCollection original=new ParticleEmitterCollection();
        original.Add(stock);
        EffectManager m=EffectManager.Instance;
        m.template=new VisualEffect(1f,VisualEffectType.Single,original);
        m.Slots[0]=m.Slots[1]=m.template;
        ParticleEmitterCollection foreign=new ParticleEmitterCollection();foreign.Add(stock);
        m.Slots[2]=new VisualEffect(1f,VisualEffectType.Single,foreign);

        sAvatar=new Avatar(); GameItem item=new GameItem();
        FirstPersonMod.Research.Hands.NativeGeometryProbe.weapon=item;
        sSavedCamera=new Camera(); sSavedCamera.Position=new Vector3(7,3,14);
        sSavedCamera.Direction=Vector3.UnitZ;
        RenderActive=sRemapped=HandsRenderAllowed=true;
        item.Set(0,12); item.Owner=new Avatar(); GungnirGlow.Bind(sAvatar);
        item.Owner=sAvatar; item.Visible=true; GungnirGlow.Bind(sAvatar);
        item.Visible=false; item.Attached=false; GungnirGlow.Bind(sAvatar); item.Attached=true;
        item.Name="weapon_sword"; GungnirGlow.Bind(sAvatar); item.Name="weapon_gungnr";
        item.Set(-1,0);GungnirGlow.Bind(sAvatar);item.Set(4,17);GungnirGlow.Bind(sAvatar);
        item.Set(0,13);GungnirGlow.Bind(sAvatar);
        item.Set(2,16);GungnirGlow.Bind(sAvatar);item.Set(0,12);
        NetworkManager.Instance.Mode=NetworkState.Other;GungnirGlow.Bind(sAvatar);
        Require(m.Slots[0].Emitters==original && m.Slots[2].Emitters==foreign,"unguarded bind");
        Console.WriteLine("PASS wrong owner, inventory, visibility, attachment, ID, hash, particle-zero VFX, online skipped");
        NetworkManager.Instance.Mode=NetworkState.Offline;GungnirGlow.Bind(sAvatar);
        IParticleEmitter adapted=m.Slots[0].Emitters[0];
        Require(adapted is GungnirGlow && m.Slots[1].Emitters==original && m.template.Emitters==original &&
            original[0]==stock && m.Slots[2].Emitters==foreign,"isolation");
        GungnirGlow.Bind(sAvatar);Require(m.Slots[0].Emitters[0]==adapted,"bound twice");
        item.Visible=true; // the spear is back while the passive effect is alive
        ContinuousEmitter close=Emit(adapted,.75f);
        Require(close!=stock && emitted.Translation==sSavedCamera.Position+Vector3.UnitZ*.75f,"near fallback");
        Factor(stock,close,"mParticlesPerSecond",.048f);
        Factor(stock,close,"mPositionZOffset",.10f);
        foreach(string name in new string[]{"mSizeStartMin","mSizeStartMax","mSizeEndMin","mSizeEndMax"}) Factor(stock,close,name,.22f);
        foreach(string name in new string[]{"mValueMin","mValueMax"}) Factor(stock,close,name,.45f);
        foreach(string name in new string[]{"mAlphaMin","mAlphaMax"}) Factor(stock,close,name,.48f);
        KeyedValue[] rate=Keys(stock,"mParticlesPerSecond");
        Require(rate[rate.Length-1].Value==2500f && Keys(stock,"mPositionZOffset")[0].Value==1.4f,"baseline");
        Require(Keys(stock,"mLifeTimeMin")==Keys(close,"mLifeTimeMin") && Keys(stock,"mLifeTimeMax")==Keys(close,"mLifeTimeMax"),"lifetime");
        Console.WriteLine("PASS actual v1 Gungner XML, unchanged key times + TTL, peak {0:F0}/s, axial spread +/-{1:F2}, size {2:F3}..{3:F3}",
            Keys(close,"mParticlesPerSecond")[rate.Length-1].Value,Keys(close,"mPositionZOffset")[0].Value,
            Keys(close,"mSizeStartMax")[0].Value,Keys(close,"mSizeEndMax")[0].Value);
        float projection=1f/(float)Math.Tan(MathHelper.ToRadians(72f)*.5f);
        Matrix grip=Matrix.Identity;
        grip.Up=Vector3.Normalize(new Vector3(-.03f,.442f,-.895f));
        grip.Translation=new Vector3(.69f,-.47f,-1.03f);
        float maxError=0f;
        for(int i=0;i<101;i++)
        {
            grip.Up=Vector3.Normalize(Vector3.Lerp(new Vector3(-.03f,.442f,-.895f),new Vector3(-.22f,.241f,-.954f),i/100f));
            grip.Translation=Vector3.Lerp(new Vector3(.69f,-.47f,-1.03f),new Vector3(.40965f,-.44932f,-1.57208f),i/100f);
            Vector3 p=grip.Translation+grip.Up*.18f;
            GungnirGlow.Remember(item,grip,projection);
            for(int j=0;j<12;j++)
            {
                float yaw=j*.59f, pitch=(j-5)*.2f;
                sSavedCamera.Fov=MathHelper.ToRadians(55f+j*4f);
                Vector3 look=sSavedCamera.Direction=Vector3.TransformNormal(Vector3.UnitZ,
                    Matrix.CreateRotationX(pitch)*Matrix.CreateRotationY(yaw));
                Require(Emit(adapted,.6f)==close && prior==emitted,"aligned emitter");
                Vector3 right=Vector3.Normalize(Vector3.Cross(look,Vector3.Up));
                Vector3 up=Vector3.Cross(right,look);
                Vector3 delta=emitted.Translation-sSavedCamera.Position;
                float depth=Vector3.Dot(delta,look);
                Vector2 actual=new Vector2(Vector3.Dot(delta,right),Vector3.Dot(delta,up)) /
                    (depth*(float)Math.Tan(sSavedCamera.Fov*.5f));
                Vector2 expected=new Vector2(p.X,p.Y)*projection/-p.Z;
                maxError=Math.Max(maxError,(actual-expected).Length());
                Require(Math.Abs(depth-.85f)<.00001f && maxError<.00001f,"projection");
                Require(Math.Abs(emitted.Forward.LengthSquared()-1)<.00001f,"shaft");
            }
        }
        Console.WriteLine("PASS 1212 animated grip / FOV / yaw / pitch combinations, max NDC error {0:G3}",maxError);
        Require(Emit(adapted,3.8f)==stock,"far");
        HandsRenderAllowed=false;Require(Emit(adapted,.8f)==close && emitted!=prior,"no hands"); HandsRenderAllowed=true;
        GungnirGlow.Remember(new GameItem(),grip,projection);
        Require(Emit(adapted,.8f)==close && emitted!=prior,"wrong grip");
        GungnirGlow.Remember(item,grip,projection);
        typeof(GungnirGlow).GetField("gripTick",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,unchecked(Environment.TickCount-180));
        Require(Emit(adapted,.8f)==close && emitted!=prior,"stale grip");
        RenderActive=false;Require(Emit(adapted,.8f)==stock,"F8");RenderActive=true;
        sRemapped=false;Require(Emit(adapted,.8f)==stock,"controls");sRemapped=true;
        sAvatar.Dead=true;Require(Emit(adapted,.8f)==stock,"death");sAvatar.Dead=false;
        NetworkManager.Instance.Mode=NetworkState.Other;Require(Emit(adapted,.8f)==stock,"online");
        NetworkManager.Instance.Mode=NetworkState.Offline;
        FirstPersonMod.Research.Hands.NativeGeometryProbe.weapon=new GameItem();
        Require(Emit(adapted,.8f)==stock,"changed item");
        FirstPersonMod.Research.Hands.NativeGeometryProbe.weapon=item;
        Console.WriteLine("PASS far, F8, remap, death, network, switched item stock, missing/stale grip remains reduced");
        m.Slots[0]=m.Slots[2];m.ids[0]=44;item.Set(3,18);m.Slots[3]=m.template;item.Visible=false;
        GungnirGlow.Bind(sAvatar);
        Require(m.Slots[0].Emitters==foreign && Emit(m.Slots[3].Emitters[0],.8f)!=stock && Emit(adapted,.8f)==stock,"pool reuse");
        Console.WriteLine("PASS pooled slot reused by another effect and second throw freshly isolated");
    }
#endif
}
#if PROBE
static class LoadXml
{
    static string path;
    static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        return args.Name.StartsWith("PolygonHead,") ? Assembly.LoadFrom(path) : null;
    }
    static int Main(string[] args)
    {
        try {
            path = args[0];
            AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(Resolve);
            Standalone.Check(args[1]);
            return 0;
        } catch(Exception error) { Console.WriteLine(error); return 1; }
    }
}
#endif
