// Graphics and Avatar are narrow fixtures. The queue, spell conversion,
// combination rules, atlas indices and XNA Rectangle use installed assemblies.
using System;
using System.Collections.Generic;
using System.Reflection;
using Magicka;
using Magicka.GameLogic.Spells;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace SpellHudTest
{
    internal static class Program
    {
        static void Main(string[] args)
        {
            Assembly original = Assembly.LoadFrom(args[0]);
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs ev)
            {
                return ev.Name == original.FullName ? original : null;
            };
            Type render = original.GetType("Magicka.GameLogic.UI.IconRenderer",true);
            FieldInfo live = render.GetField("mHUDTexture", BindingFlags.Static | BindingFlags.NonPublic);
            if (live == null || live.FieldType != typeof(Microsoft.Xna.Framework.Graphics.Texture2D))
                throw new Exception("HUD texture field shape changed");
            ControlCard.Test(args);
        }
    }

    class Device
    {
        public Viewport Viewport;
        public void Size(int w,int h) { Viewport.Width=w; Viewport.Height=h; }
    }
    class Texture
    {
        public bool IsDisposed;
        public Device GraphicsDevice;
        public int Width=512, Height=512;
    }
    class Batch
    {
        public List<Rectangle> Sources=new List<Rectangle>(), Destinations=new List<Rectangle>();
        public void Draw(Texture tex,Rectangle dest,Rectangle src,Color color)
        {
            if (tex!=Icons.Atlas || color!=Color.White) throw new Exception("unexpected atlas or tint");
            Sources.Add(src); Destinations.Add(dest);
        }
        public void Reset(){ Sources.Clear(); Destinations.Clear(); }
    }
    class Icons
    {
        private static Texture mHUDTexture;
        public static Texture Atlas { get {return mHUDTexture;} set {mHUDTexture=value;} }
    }
    class PlayerSample
    {
        public bool IsNetworkGamer;
        public AvatarSample Avatar;
        public Icons IconRenderer=new Icons();
    }
    class AvatarSample
    {
        public bool Dead;
        public PlayerSample Player=new PlayerSample();
        public StaticList<Spell> SpellQueue=new StaticEquatableList<Spell>(5);
    }
    class ChangingQueue : StaticEquatableList<Spell>
    {
        public ChangingQueue():base(5){}
        public override Spell this[int i]
        {
            get { Clear(); return base[i]; }
            set {base[i]=value;}
        }
    }

    static partial class ControlCard
    {
        static Device device = new Device();
        static Batch batch = new Batch();
        static AvatarSample avatar = new AvatarSample();
        static int checks;
        static void Check(bool test, string message)
        {
            if (!test) throw new Exception(message);
            checks++;
        }
        static Spell S(Elements element)
        {
            Spell spell;
            Spell.DefaultSpell(element,out spell);
            return spell;
        }
        static void Set(params Spell[] spells)
        {
            avatar.SpellQueue.Clear();
            foreach(Spell s in spells) avatar.SpellQueue.Add(s);
        }
        static void Expect(params int[] tiles)
        {
            batch.Reset();
            DrawSpellQueue(device,batch,avatar);
            Check(batch.Sources.Count==tiles.Length,"wrong number of draws");
            if (tiles.Length==0) return;
            int w=device.Viewport.Width,h=device.Viewport.Height;
            for (int i=0;i<tiles.Length;i++)
            {
                Rectangle src=batch.Sources[i],dst=batch.Destinations[i];
                Check(src==new Rectangle((tiles[i]%5)*50,156+(tiles[i]/5)*49,50,49),"wrong atlas tile");
                Check(dst.X>=0 && dst.Y>=0 && dst.Right<=w && dst.Bottom<=h, "off-screen");
                Check(Math.Abs((dst.Y+dst.Height/2)-h*.785f)<1f,"wrong R13i queue height");
                Check(dst.Bottom<h*.84f,"intersects measured Fairy dialogue exclusion zone");
                float scale=Math.Min(w/1120f,h/720f);
                int bossHpY=Math.Max(18,(int)Math.Ceiling(40f/scale));
                Check(dst.Left>240*scale && dst.Top>(bossHpY+70+7*26+24)*scale,"queue enters upper-left combat HUD");
                if(i!=0) Check(Math.Abs(2*dst.X+dst.Width-2*batch.Destinations[i-1].X-batch.Destinations[i-1].Width)>=2*Math.Min(dst.Width,batch.Destinations[i-1].Width)-2,"overlapping icons");
            }
            Check(Math.Abs(batch.Destinations[0].Left+batch.Destinations[tiles.Length-1].Right-w)<=2,"not centered");
        }

        public static void Test(string[] args)
        {
            device.Size(800,450);
            avatar.Player.Avatar=avatar;
            Texture atlas=new Texture();
            atlas.GraphicsDevice=device;
            Icons.Atlas=atlas;
            Expect();
            Check(args.Length==4,"missing capture");
            Set(S((Elements)Enum.Parse(typeof(Elements),args[1])),S((Elements)Enum.Parse(typeof(Elements),args[2])),S((Elements)Enum.Parse(typeof(Elements),args[3])));
            Expect(4,5,3);
            Console.WriteLine("OK - hudQueued capture: Lightning, Arcane, Fire, tiles 4,5,3");
            int pairs=0;
            for(int i=0;i<10;i++)
            {
                Elements a=(Elements)(1<<i);
                Set(S(a)); Expect(i);
                for(int j=0;j<10;j++)
                {
                    Elements b=(Elements)(1<<j);
                    if (SpellManager.Opposites(a,b))
                    {
                        Set(); Expect();
                    }
                    else if (SpellManager.Combinable(a,b) || SpellManager.Revertable(a,b))
                    {
                        Spell merged=S(a)+S(b);
                        Set(merged); Expect(Defines.ElementIndex(merged.Element));
                    }
                    else {Set(S(a),S(b));Expect(i,j);}
                    pairs++;
                }
            }
            Set(S(Elements.Water)+S(Elements.Cold)); Expect(8);
            Set(S(Elements.Water)+S(Elements.Fire)); Expect(9);
            Set(S(Elements.Ice)+S(Elements.Fire)); Expect(1);
            Set(S(Elements.Steam)+S(Elements.Cold)); Expect(1);
            Console.WriteLine("OK - all {0} ordered element pairs, including normal, ice, steam, reversions and cancellations",pairs);
            int[] sizes={640,480,800,450,1024,768,1280,720,1366,768,1920,1080,2560,1440,3440,1440,3840,2160};
            for(int n=0;n<sizes.Length;n+=2)
            {
                device.Size(sizes[n],sizes[n+1]);
                Set();
                Expect();
                for(int m=1;m<=5;m++)
                {
                    avatar.SpellQueue.Add(S(Elements.Earth));
                    Expect(new int[m]);
                }
                Set(S(Elements.Steam),S(Elements.Lightning),S(Elements.Arcane),S(Elements.Lightning),S(Elements.Steam));Expect(9,4,5,4,9);
                for(int m=0;m<queuePulseAt.Length;m++) queuePulseAt[m]=unchecked(Environment.TickCount-1000);
                Expect(9,4,5,4,9);
                Console.WriteLine("OK - {0}x{1} stable five-slot bounds x={2}..{3}, y={4}..{5}",
                    sizes[n],sizes[n+1],batch.Destinations[0].Left,batch.Destinations[4].Right,
                    batch.Destinations[0].Top,batch.Destinations[0].Bottom);
            }
            Set(S(Elements.All)); Expect();
            Set(S(Elements.None)); Expect();
            Set(S(Elements.Poison)); Expect();
            Set(S(Elements.Fire|Elements.Earth)); Expect();
            Set(S(Elements.Water));
            avatar.Player.IsNetworkGamer=true; Expect();
            avatar.Player.IsNetworkGamer=false;
            avatar.Player.Avatar=null; Expect(); avatar.Player.Avatar=avatar;
            avatar.Dead=true; Expect(); avatar.Dead=false;
            Icons.Atlas=null; Expect(); Icons.Atlas=atlas;
            atlas.IsDisposed=true; Expect(); atlas.IsDisposed=false;
            atlas.GraphicsDevice=new Device(); Expect(); atlas.GraphicsDevice=device;
            atlas.Width=249; Expect(); atlas.Width=512; Expect(1);
            avatar.SpellQueue=new ChangingQueue();
            Set(S(Elements.Water)); Expect();
            Console.WriteLine("OK - {0} assertions including an interrupted cast, absent player, empty queue, duplicates and device reset",checks);
        }
    }
}
