// Standalone fixture. Compile once as an API check, once against local doubles.
// NATIVE uses only PolygonHead's data structures and XML reader. No game/mod is run.
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.ParticleEffects;
using Magicka.GameLogic.Entities;
using Magicka.Graphics;
using Magicka.Network;

#if MOCK || NATIVE
namespace Magicka
{
    internal static class Helper
    {
        public static int GetHashCodeCustom(string name) { return name == "special_fairy" ? 51 : 0; }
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
    public class Avatar
    {
        private Fairy mFairy;
        public bool Dead;
        public void Set(Avatar owner, int slot, int hash) { mFairy = new Fairy(owner, slot, hash); }
    }
    class Fairy
    {
        private Avatar mOwner;
        private VisualEffectReference mEffectRef;
        public Fairy(Avatar owner, int slot, int hash)
        { mOwner = owner; mEffectRef.ID = slot; mEffectRef.Hash = hash; }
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
        { effect = template; return hash == 51; }
    }
}
#endif
#if MOCK
namespace PolygonHead
{
    public class Camera { public Vector3 Position, Direction; }
}
namespace PolygonHead.ParticleEffects
{
    public interface IParticleEmitter
    { void Update(float d,float p,float t,float x,float y,ref Matrix a,ref Matrix b); }
    public struct KeyedValue { public float Time, Value; }
    public class ParticleEmitterCollection : List<IParticleEmitter> { }
    public struct VisualEffect
    {
        public int clock;
        private ParticleEmitterCollection mEmitters;
        public ParticleEmitterCollection Emitters { get { return mEmitters; } }
        public VisualEffect(byte wing)
        {
            clock = 37;
            mEmitters = new ParticleEmitterCollection();
            foreach (byte value in new byte[] {59,0,140,wing}) mEmitters.Add(new ContinuousEmitter(value));
        }
    }
    public class ContinuousEmitter : IParticleEmitter
    {
        protected byte mParticle;
        protected bool mHSV = true;
        protected KeyedValue[] mSizeStartMin, mSizeStartMax, mSizeEndMin, mSizeEndMax;
        protected KeyedValue[] mValueMin, mValueMax, mAlphaMin, mAlphaMax;
        public static float Last;
        public static ContinuousEmitter Seen;
        public ContinuousEmitter(byte particle)
        {
            mParticle = particle;
            KeyedValue[] sample = new KeyedValue[2];
            sample[0].Value = 1f; sample[1].Value = .38f; sample[1].Time = .75f;
            mValueMin = mValueMax = mAlphaMin = mAlphaMax = sample;
            mSizeStartMin = mSizeStartMax = mSizeEndMin = mSizeEndMax = sample;
        }
        public void Update(float d,float p,float t,float x,float y,ref Matrix a,ref Matrix b)
        {
            if (d!=.01f || p!=.02f || t!=.03f || x!=.04f || y!=.05f || b.M41!=42)
                throw new Exception("timing/pose changed");
            Seen = this; Last=mValueMin[0].Value;
            if(mSizeStartMax[1].Time!=.75f || Math.Abs(mSizeEndMin[1].Value-.38f*Last)>.00001f)
                throw new Exception("key changed");
        }
    }
}
#endif

static class Standalone
{
    static Camera sSavedCamera;
    static Avatar sAvatar;
    static bool RenderActive, sRemapped;
    static void LogError(Exception error) { throw error; }
    // INSERT_GLOW
#if NATIVE
    public static void CheckStockWing(string xmlPath)
    {
        System.Xml.XmlDocument xml = new System.Xml.XmlDocument();
        xml.Load(xmlPath);
        System.Xml.XmlNode node = xml.SelectSingleNode("/Effect/ContinuousEmitter[last()]");
        ContinuousEmitter wing = new ContinuousEmitter(node, 10, 2);
        ParticleEmitterCollection original = new ParticleEmitterCollection();
        for(int i=0;i<4;i++) original.Add(wing);
        EffectManager m = EffectManager.Instance;
        m.template = new VisualEffect(1f, VisualEffectType.Infinite, original);
        m.Slots[0] = m.Slots[1] = m.template;
        sAvatar = new Avatar();
        sAvatar.Set(sAvatar,0,12);
        FairyGlow.Bind(sAvatar);
        IParticleEmitter adapted = m.Slots[0].Emitters[3];
        if(!(adapted is FairyGlow) || m.Slots[1].Emitters != original || m.template.Emitters != original || original[3]!=wing)
            throw new Exception("stock emitter binding failed");
        BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        ContinuousEmitter copy=(ContinuousEmitter)typeof(FairyGlow).GetField("close",hidden).GetValue(adapted);
        if(ReferenceEquals(copy,wing)) throw new Exception("emitter shared");
        foreach(string name in new string[]{"mSizeStartMin","mSizeStartMax","mSizeEndMin","mSizeEndMax","mValueMin","mValueMax","mAlphaMin","mAlphaMax"})
        {
            FieldInfo field = typeof(ContinuousEmitter).GetField(name,hidden);
            KeyedValue[] stock=(KeyedValue[])field.GetValue(wing);
            KeyedValue[] isolated=(KeyedValue[])field.GetValue(copy);
            if(stock.Length==0 || stock.Length!=isolated.Length || ReferenceEquals(stock,isolated))
                throw new Exception("arrays shared "+name);
            float before = stock[0].Value;
            isolated[0].Value=before*.5f;
            if(stock[0].Value!=before) throw new Exception("stock array mutated");
        }
        Console.WriteLine("PASS original PolygonHead XML reader, emitter 202 HSV, value slot, eight arrays isolated");
    }
#endif
#if MOCK
    static readonly EffectManager manager = EffectManager.Instance;
    static void Require(bool value, string error) { if (!value) throw new Exception(error); }
    static float Emit(IParticleEmitter emitter,float z)
    {
        Matrix pose = Matrix.CreateTranslation(0,0,z), prev = Matrix.CreateTranslation(42,0,0);
        ContinuousEmitter.Seen=null; ContinuousEmitter.Last = -1;
        emitter.Update(.01f,.02f,.03f,.04f,.05f,ref pose,ref prev);
        return ContinuousEmitter.Last;
    }
    static void Bind() { for(int i=0;i<32;++i) FairyGlow.Bind(sAvatar); }
    static void Main()
    {
        RenderActive = sRemapped = true;
        sSavedCamera = new Camera(); sSavedCamera.Direction = Vector3.UnitZ;
        sAvatar = new Avatar();
        Avatar other = new Avatar();
        manager.template = new VisualEffect(202);
        manager.Slots[0] = manager.Slots[1] = manager.template;
        manager.Slots[2] = new VisualEffect(202);
        ParticleEmitterCollection shared = manager.template.Emitters;
        ParticleEmitterCollection foreign = manager.Slots[2].Emitters;
        Bind(); sAvatar.Set(other,0,12); Bind();
        sAvatar.Set(sAvatar,-1,0); Bind();
        sAvatar.Set(sAvatar,4,0); Bind();
        sAvatar.Set(sAvatar,0,0); Bind();
        sAvatar.Set(sAvatar,0,17); Bind();
        sAvatar.Set(sAvatar,2,16); Bind();
        sAvatar.Set(sAvatar,0,12); NetworkManager.Instance.Mode=NetworkState.Other; Bind();
        Require(manager.Slots[0].Emitters==shared && manager.Slots[2].Emitters==foreign,"unguarded bind");
        Console.WriteLine("PASS absent, wrong owner, bad ID/hash, foreign VFX, online skipped");
        NetworkManager.Instance.Mode=NetworkState.Offline; Bind();
        ParticleEmitterCollection local=manager.Slots[0].Emitters;
        Require(local!=shared && manager.Slots[1].Emitters==shared && manager.template.Emitters==shared,"shared changed");
        for(int i=0;i<3;i++) Require(local[i]==shared[i],"another emitter changed");
        IParticleEmitter wing=local[3];
        Require(wing!=shared[3] && manager.Slots[0].clock==37,"wing/struct");
        Bind(); Require(manager.Slots[0].Emitters==local,"rebound every tick");
        Console.WriteLine("PASS only slot 0 / wing 202 wrapped once, template and slots 1/2 untouched");
        float last=-1;
        for(int i=0;i<201;i++) {
            float k=Emit(wing,.01f+i*.01f);
            Require(k>=last && k<=1f,"non-monotone"); last=k;
        }
        Require(Emit(wing,-.8f)==-1 && Emit(wing,1.65f)==1 && Emit(wing,-2f)==1,"range");
        float value=Emit(wing,.8f);
        Require(value>.49f && value<.52f && Emit(shared[3],.8f)==1,"scale");
        for(int i=0;i<1000;i++) Require(Emit(wing,.8f)==value,"compounding");
        Console.WriteLine("PASS 201 depths, close rear skipped, stock >=1.65 m, k(0.8)={0:F4}, 1000 repeat ticks",value);
        RenderActive=false; Require(Emit(wing,-.5f)==1,"F8");RenderActive=true;
        sRemapped=false;Require(Emit(wing,.5f)==1,"control");sRemapped=true;
        sAvatar.Dead=true;Require(Emit(wing,.5f)==1,"death");sAvatar.Dead=false;
        NetworkManager.Instance.Mode=NetworkState.Other;Require(Emit(wing,.5f)==1,"network");
        NetworkManager.Instance.Mode=NetworkState.Offline;
        Avatar original=sAvatar; sAvatar=other;Require(Emit(wing,.5f)==1,"other avatar");sAvatar=original;
        Require(ContinuousEmitter.Seen==shared[3],"not forwarded to native");
        Console.WriteLine("PASS F8, remap off, death, network, avatar switch forward stock emitter");
        manager.Slots[0]=new VisualEffect(0); manager.ids[0]=44;
        sAvatar.Set(sAvatar,3,18); manager.Slots[3]=manager.template;Bind();
        Require(Emit(manager.Slots[0].Emitters[3],.8f)==1 && Emit(manager.Slots[3].Emitters[3],.8f)==value &&
            Emit(wing,.8f)==1,"pool recycling");
        Console.WriteLine("PASS old slot recycled by another effect, fresh fairy rebound, old wrapper inactive");
    }
#endif
}
#if NATIVE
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
            Standalone.CheckStockWing(args[1]);
            return 0;
        } catch(Exception error) { Console.WriteLine(error); return 1; }
    }
}
#endif
