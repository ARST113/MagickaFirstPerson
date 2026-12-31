using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;
using PolygonHead.Effects;
using PolygonHead.Models;

namespace MagickaFirstPerson
{
    // Reuse the level's own buffers. Draw only selected environment ranges, never
    // shelves, props, triggers or collision. Ranges are relative to startIndex=0
    // and only valid for the original models identified below.
    internal sealed partial class CastleDungeon : IDisposable
    {
        private const string Source = "Content/Levels/WizardCastle/wc_s3.xnb";
        private const string Digest = "16C51CDAFC242F130899C353A8835CC13585528B5868C5DEA1DDD7122AF97FC8";
        private const string MountainHollow = "Content/Levels/MountainDale/md_s3.xnb";
        private const string MountainHollowDigest = "C4BE238E5425E8910EFA0D1466D738ED0050D816C4991847A774F6790C295BD4";
        private const string Classroom = "Content/Levels/WizardCastle/wc_s1.xnb";
        private const string ClassroomDigest = "68E8024872ECEC93353E63788BA239CD3F54E565DE5A3151EC34F0EDE76E3D50";
        private const string Hall = "Content/Levels/WizardCastle/wc_s2.xnb";
        private const string HallDigest = "729FC76991481D14234DBFED4984E39C4FB85C35380BB741EF443233BDE41CC8";
        private const string Garden = "Content/Levels/WizardCastle/wc_s4.xnb";
        private const string GardenDigest = "99AD610821047C23A3E2375534D8C470BC29B3E7A97B81C3A5454C8671647E33";
        private const string Hideout = "Content/Levels/MountainDale/md_s5S.xnb";
        private const string HideoutDigest = "2B8877C3AEA0A2C1D1583D455F66B28698FE016E3F868C5DDFCCC4F4F2F190CD";
        private const string Gate = "Content/Levels/Havindr/havindr_s1.xnb";
        private const string GateDigest = "0CC1FE202B7CBB954F09DEEC0F92939C7AA9C1563B834BEBC40600430489C207";
        private const string Inn = "Content/Levels/Havindr/havindr_s2.xnb";
        private const string InnDigest = "F3405642FE6F9A0AC9CAFBA3F79750BC164D3C88D7E2C3FF27A68B79FB9F83FB";
        private const string House = "Content/Levels/Havindr/havindr_s5.xnb";
        private const string HouseDigest = "A6748D782E8615F59EC341AE9C7E6472D5DA6A819D9D666A3FD1A823BA9DD9E3";
        private const string Palace = "Content/Levels/Havindr/havindr_s7BF.xnb";
        private const string PalaceDigest = "645DABF16D01431A5DF5A44382029809574F622BAFE732F1B6D04FCA5609F20F";
        private const string Square = "Content/Levels/Havindr/havindr_s3.xnb";
        private const string SquareDigest = "5277FA4FECBC93E746D612EC48D3A59F1C691D224E5F48A5EC168007529C3309";
        private const string Block = "Content/Levels/Havindr/havindr_s4.xnb";
        private const string BlockDigest = "D1FD4833DFCB410E101202A44B5BCCDC99D429AEA038670192D491D675506213";
        private const string Stronghold = "Content/Levels/BattleField/bf_s3.xnb";
        private const string StrongholdDigest = "38926AB031C77FC90A70C6AD3C75FA6FA5CC9BF3E93E28C9940C363479E7766B";
        private const string Warlord = "Content/Levels/BattleField/bf_s4BF.xnb";
        private const string WarlordDigest = "6AED9CBDC1CA542FF7E133F6B2611582897031FFBB55CF12C0371C4676188143";
        private const string Siege = "Content/Levels/Havindr/havindr_s6.xnb";
        private const string SiegeDigest = "4328FE4D86DB5D3A753C0C70EB0F934E5C9BDE68FB5F56B59F849828601B63DC";
        private const string Scaffold = "Content/Levels/EndOfWorld/ew_s4.xnb";
        private const string ScaffoldDigest = "3C9FB45883BEA313C930BC84098E444B02F721578D8FF8040EB8F1F080999174";
        private const string MineAlcove = "Content/Levels/Mines/mi_s1.xnb";
        private const string MineAlcoveDigest = "638178AA8E1ADE5943049F3F972A9AF3AAC21AFD578259F906F7AA3647392F6E";
        private const string MineDrift = "Content/Levels/Mines/mi_s2.xnb";
        private const string MineDriftDigest = "F99102BCC812CA9C472849BDBC59657A1E54E611B93F0B84F5688C54995B8122";
        private const string MineShaft = "Content/Levels/Mines/mi_s3.xnb";
        private const string MineShaftDigest = "0E80132FC119A38032EDAF0829AE21DBD7955A82CD02F4458FC8FD01B4159CDD";
        private const string MineBridge = "Content/Levels/Mines/mi_s4.xnb";
        private const string MineBridgeDigest = "98986A10062B3F25AE0195C90C485A3AB2CA99360BB2EE1AA2E29EF12292F592";
        private const string MineCult = "Content/Levels/Mines/mi_s5BF.xnb";
        private const string MineCultDigest = "F36240B545DA82E79D743B1E90C538904734DC7E5C66BAE45E82993D383659D0";
        private const string SwampGate = "Content/Levels/Swamp/sw_s2.xnb";
        private const string SwampGateDigest = "728C0EC3A3E9D0C6B60A40C2EB99A18B8E064009F1EEDA8954487C1514BC8836";
        private const string SwampCrypt = "Content/Levels/Swamp/sw_s2S.xnb";
        private const string SwampCryptDigest = "984D03DBC44AA83A3FACC27A3733DA7C9A6B87DA7405257481CF5C4BF2AC6BCB";
        private const string SwampAbbey = "Content/Levels/Swamp/sw_s3.xnb";
        private const string SwampAbbeyDigest = "A4BA6360F3B843DD71B8441CD17304B793B5D4502BE188A5A497E6473743C044";
        private const string SwampHuts = "Content/Levels/Swamp/sw_s4.xnb";
        private const string SwampHutsDigest = "6419E844D6E58EB963E00953453D1E49CE381DB17465EE728FA4E78596B4B147";
        private const string SwampVillage = "Content/Levels/Swamp/sw_s5.xnb";
        private const string SwampVillageDigest = "F524403D600C0CF01FDD11BD245F12D79F98C8CF7D94920305FF6E2A4736EDB6";
        private const string SwampGallery = "Content/Levels/Swamp/sw_s6.xnb";
        private const string SwampGalleryDigest = "DDE24826005A2D6B45C15161FC5339194262E7890E9E5BEEC1DB254514B54E7E";
        private const string SwampThrone = "Content/Levels/Swamp/sw_s7BF.xnb";
        private const string SwampThroneDigest = "0D722078E605E5A43F121641DAB9DD0C47EE890BDEA332E19712074CBB06120B";
        private const string NiflheimMarket = "Content/Levels/Niflheim/nh_s2.xnb";
        private const string NiflheimMarketDigest = "B97614D4C957FC30B1B0F6257DBFA636A46D1F22E169D8EBA93F79DACE0E87A6";
        private const string RuneGate = "Content/Levels/Ruins/ru_s1.xnb";
        private const string RuneGateDigest = "BA229D9A36A9B15F63EDE1740D00F988D05A4BF8756F50F4341C4685DE94E0BB";
        private const string RuinsTiers = "Content/Levels/Ruins/ru_s2.xnb";
        private const string RuinsTiersDigest = "E780785CF89F8AA5026DD0156D64B5E5EB9CEB89DE3AF4FEA8C9A615F47582B6";
        private const string RuinsBridge = "Content/Levels/Ruins/ru_s3.xnb";
        private const string RuinsBridgeDigest = "5B5C026EA932055CB392594039D568E2C5DB202027307B3ABC135921A826217D";
        private const string RuinsHexagon = "Content/Levels/Ruins/ru_s3s.xnb";
        private const string RuinsHexagonDigest = "259128830DD1072490A442EA9710C385351EE1EC23ECC8F33B6AE3C953C3EDA1";
        private const string RuinsArmy = "Content/Levels/Ruins/ru_s4.xnb";
        private const string RuinsArmyDigest = "F20B9CBB54F6058F5E5E4793CDA53A2C1A7BF4E08E83ABC864CFAFC254AFE06B";
        private const string RuinsSmith = "Content/Levels/Ruins/ru_s4s.xnb";
        private const string RuinsSmithDigest = "B9ED56B919B31ABAD95B8FCE994B1567E90427939EC8E4BBAFF64ABF70BBD5F0";
        private const string RuinsMagma = "Content/Levels/Ruins/ru_s5.xnb";
        private const string RuinsMagmaDigest = "2A5B6561DDD33CA70F8937FD6E161E2090E8D55C4FED3A8EBF2E8843B0CE9AC0";
        private const string RuinsDragon = "Content/Levels/Ruins/ru_s6BF.xnb";
        private const string RuinsDragonDigest = "627919ACBC9F32B6BFB832F9C642FC5E54DB8B30461436C8BFF9086AE439F044";
        private static readonly int[] Wall = {14,2, 28,2, 98,4, 407,4, 623,6};
        private static readonly int[] EntryWall = {14,2, 98,2, 407,2, 623,6};
        private static readonly int[] EndBay = {28,2, 100,2, 409,2};
        private static readonly int[] FurnaceSide = {244,4,550,2};
        private static readonly int[] StorePost = {601,2, 605,2, 609,2};
        private static readonly int[] BossJamb = {76,2, 114,2, 429,2};
        private static readonly int[] ExitWalls = {70,2, 102,2, 397,8, 411,6};
        private static readonly int[] TwoTreads = {2,8};
        private static readonly int[] LastTread = {2,2};
        private static readonly int[] Tiles = {34,2};
        // Complete strip from the earthen tunnel, including its bottom lip.
        private static readonly int[] Earth = {600,2,633,2,135,2,149,2,243,2};
        private readonly Surface[] surfaces;
        private static readonly Matrix Local = Matrix.CreateRotationY(MathHelper.PiOver4);
        private static readonly Matrix World = Matrix.Transpose(Local);

        // Put the first corner of a wall section at (u,v). Only its length
        // changes, preserving the original five-unit height and grout lines.
        private static Matrix Place(float u, float v, float scale, bool turn, bool mirror)
        {
            return Local * Matrix.CreateTranslation(20,0,7) *
                Matrix.CreateScale(scale, 1, mirror ? -1 : 1) *
                (turn ? Matrix.CreateRotationY(-MathHelper.PiOver2) : Matrix.Identity) *
                Matrix.CreateTranslation(u,0,v) * World;
        }

        // Reflect the exposed side of a post onto its black reverse, using
        // its own trim and scale. The small overlap hides seams at the ends.
        private static Surface BackFace(BiTreeRootNode wall, int[] spans,
            float sourceU, float sourceV, float u, float v, float length)
        {
            Matrix transform = Local * Matrix.CreateTranslation(-sourceU,0,-sourceV)
                * Matrix.CreateScale(-1,1,1+.06f/length)
                * Matrix.CreateTranslation(u,0,v-.03f) * World;
            Vector3 a = Vector3.Transform(new Vector3(u,0,v),World);
            Vector3 b = Vector3.Transform(new Vector3(u,5,v+length),World);
            Vector3 pad = new Vector3(.12f);
            return new Surface(wall,spans,transform,
                new BoundingBox(Vector3.Min(a,b)-pad,Vector3.Max(a,b)+pad));
        }

        private static Surface TunnelSide(BiTreeRootNode earth, Vector2 a, Vector2 b)
        {
            // The opposite panel goes from (-55.72,19.23) to (-47.43,17.89).
            // Undo the slope in plan, then reflect its uneven face across
            // the path. Extend both ends slightly behind adjacent panels.
            Vector2 tangent = b-a;
            float span = tangent.Length();
            tangent /= span;
            Vector2 inward = new Vector2(tangent.Y,-tangent.X);
            Matrix unskew = Matrix.Identity;
            unskew.M13 = 1.34f/8.29f;
            Matrix basis = Matrix.Identity;
            basis.Right = new Vector3(tangent.X,0,tangent.Y)*((span+.40f)/8.29f);
            basis.Up = Vector3.Up*1.09f;
            basis.Backward = new Vector3(inward.X,0,inward.Y)*.19f;
            Vector2 corner = a - tangent*.20f + inward*.13f;
            basis.Translation = new Vector3(corner.X,-.04f,corner.Y);
            Matrix transform = Local * Matrix.CreateTranslation(55.72f,0,-19.23f)
                * unskew * basis * World;
            Vector3 p = Vector3.Transform(new Vector3(a.X,0,a.Y),World);
            Vector3 q = Vector3.Transform(new Vector3(b.X,5.5f,b.Y),World);
            Vector3 pad = new Vector3(.52f);
            return new Surface(earth,Earth,transform,
                new BoundingBox(Vector3.Min(p,q)-pad,Vector3.Max(p,q)+pad));
        }

        // Keep the XML name distinct from the model path. Several campaign
        // scenes can refer to one XNB, with different geometry active in each.
        private sealed class SceneLayout
        {
            internal readonly string Name, Model, Sha256;
            internal readonly bool Indoors;

            internal SceneLayout(string name, bool indoors, string model, string sha256)
            {
                Name = name;
                Indoors = indoors;
                Model = model;
                Sha256 = sha256;
            }
        }

        private static readonly SceneLayout[] Layouts = {
            new SceneLayout("wc_s1",true,Classroom,ClassroomDigest),
            new SceneLayout("wc_s2",true,Hall,HallDigest),
            new SceneLayout("wc_s3",true,Source,Digest),
            new SceneLayout("wc_s4",false,Garden,GardenDigest),
            new SceneLayout("wc2_s1",false,Garden,GardenDigest),
            new SceneLayout("md_s3",false,MountainHollow,MountainHollowDigest),
            new SceneLayout("md_s5s",true,Hideout,HideoutDigest),
            new SceneLayout("havindr_s1",false,Gate,GateDigest),
            new SceneLayout("havindr_s2",true,Inn,InnDigest),
            new SceneLayout("havindr_s3",false,Square,SquareDigest),
            new SceneLayout("havindr_s4",false,Block,BlockDigest),
            new SceneLayout("havindr_s5",true,House,HouseDigest),
            new SceneLayout("havindr_s6",false,Siege,SiegeDigest),
            new SceneLayout("havindr_s7BF",true,Palace,PalaceDigest),
            new SceneLayout("bf_s3",false,Stronghold,StrongholdDigest),
            new SceneLayout("bf_s4BF",true,Warlord,WarlordDigest),
            new SceneLayout("ew_s4",false,Scaffold,ScaffoldDigest),
            new SceneLayout("mi_s1",false,MineAlcove,MineAlcoveDigest),
            new SceneLayout("mi_s2",true,MineDrift,MineDriftDigest),
            new SceneLayout("mi_s3",true,MineShaft,MineShaftDigest),
            new SceneLayout("mi_s4",true,MineBridge,MineBridgeDigest),
            new SceneLayout("mi_s5BF",true,MineCult,MineCultDigest),
            new SceneLayout("sw_s2",false,SwampGate,SwampGateDigest),
            new SceneLayout("sw_s2S",true,SwampCrypt,SwampCryptDigest),
            new SceneLayout("sw_s3",true,SwampAbbey,SwampAbbeyDigest),
            new SceneLayout("sw_s4",false,SwampHuts,SwampHutsDigest),
            new SceneLayout("sw_s5",false,SwampVillage,SwampVillageDigest),
            new SceneLayout("sw_s6",true,SwampGallery,SwampGalleryDigest),
            new SceneLayout("sw_s7BF",true,SwampThrone,SwampThroneDigest),
            new SceneLayout("nh_s2",false,NiflheimMarket,NiflheimMarketDigest),
            new SceneLayout("ru_s1",false,RuneGate,RuneGateDigest),
            new SceneLayout("ru_s2",true,RuinsTiers,RuinsTiersDigest),
            new SceneLayout("ru_s3",true,RuinsBridge,RuinsBridgeDigest),
            new SceneLayout("ru_s3s",true,RuinsHexagon,RuinsHexagonDigest),
            new SceneLayout("ru_s4",true,RuinsArmy,RuinsArmyDigest),
            new SceneLayout("ru_s4s",true,RuinsSmith,RuinsSmithDigest),
            new SceneLayout("ru_s5",true,RuinsMagma,RuinsMagmaDigest),
            new SceneLayout("ru_s6BF",true,RuinsDragon,RuinsDragonDigest)
        };

        private static SceneLayout FindLayout(GameScene scene)
        {
            if (scene == null) return null;
            foreach (SceneLayout entry in Layouts)
                if (entry.Indoors == scene.Indoors &&
                    String.Equals(scene.Name,entry.Name,StringComparison.OrdinalIgnoreCase))
                    return entry;
            return null;
        }

        internal static bool Matches(GameScene scene)
        {
            return FindLayout(scene) != null;
        }

        internal static CastleDungeon Create(GameScene scene)
        {
            SceneLayout layout = FindLayout(scene);
            string root = AppDomain.CurrentDomain.BaseDirectory;
            FieldInfo field = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
            if (layout == null || field == null || !SceneEnclosureSource.Matches(root,
                scene.Content.RootDirectory, field.GetValue(scene) as string, layout.Model))
                throw new InvalidDataException("Unexpected scene model path");
            using (SHA256 hash = SHA256.Create())
            using (Stream stream = File.OpenRead(Path.Combine(root,layout.Model)))
                if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") != layout.Sha256)
                    throw new InvalidDataException("Unexpected scene model version");
            if (layout.Model == Gate) return new CastleDungeon(scene);
            return new CastleDungeon(scene,layout.Model);
        }

        // Only the hash-checked havindr_s1 model reaches this constructor. Node 35
        // extends 14.44 m past the palisade. Repeat the last 15 m bay of 71,
        // then turn the same two-sided section across the far end of the lane.
        private CastleDungeon(GameScene scene)
        {
            BiTreeRootNode timber = (BiTreeRootNode)scene.Model.Trees[71];
            int[] bay = {2331,519};
            // 9.85 m along the authored road; lower the join by 6 cm.
            Matrix street = Matrix.CreateTranslation(7.654888f,-.06f,-6.198806f);
            BoundingBox streetBounds = new BoundingBox(new Vector3(23,-2,-142),new Vector3(80,-1,-95));
            BoundingBox block = new BoundingBox(new Vector3(40,-3,-139),new Vector3(71,13,-90));
            surfaces = new Surface[] {
                new Surface((BiTreeRootNode)scene.Model.Trees[32],new int[]{0,2,56,2,90,2,123,2},street,streetBounds,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[33],new int[]{28,2,56,2,68,2,110,2},street,streetBounds,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[28],new int[]{0,2,13,2,27,2,41,2,82,2},street,streetBounds,true),
                // Stagger the existing timber fronts behind the original formation.
                new Surface((BiTreeRootNode)scene.Model.Trees[20],new int[]{0,1244},
                    Matrix.CreateRotationY(MathHelper.ToRadians(49f)) * Matrix.CreateTranslation(77.171515f,-.25f,-69.47847f),block,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[21],new int[]{0,1177},
                    Matrix.CreateRotationY(MathHelper.ToRadians(59f)) * Matrix.CreateTranslation(109.597123f,-.60f,-59.888393f),block,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[23],new int[]{0,917},
                    Matrix.CreateRotationY(MathHelper.ToRadians(49f)) * Matrix.CreateTranslation(80.510997f,-.35f,-42.393735f),block,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[25],new int[]{0,1244},
                    Matrix.CreateRotationY(MathHelper.ToRadians(-16f)) * Matrix.CreateTranslation(-18.43291f,-.25f,-34.582315f),block,true),
                new Surface(timber,bay,Matrix.CreateTranslation(14.772116f,0,2.604723f),
                    new BoundingBox(new Vector3(44,-2,-42),new Vector3(61,14,-35)),true),
                new Surface(timber,bay,Matrix.CreateRotationY(MathHelper.PiOver2) *
                    Matrix.CreateTranslation(85.73842f,0,-10.57230f),
                    new BoundingBox(new Vector3(41,-2,-57),new Vector3(48,14,-40)),true)
            };
        }

        // The classroom has stepped seating. Follow the height of the
        // continuous molding on the right, with a slope over the benches.
        private static Matrix Roof(float start, float end, float low, float high)
        {
            Matrix fit = Matrix.Identity;
            fit.M11 = (end - start) / 7.24f;
            fit.M12 = (high - low) / 7.24f;
            fit.M22 = -1;
            fit.M33 = 19.55f / 19.23f;
            return Local * Matrix.CreateTranslation(-7.77f, 4.19f, -18.7f) *
                fit * Matrix.CreateTranslation(start, low, 18.55f) * World;
        }

        // wc_s1 uses the same local axes as the classroom. Keep separate
        // culling boxes because the spiral is outside the classroom bounds.
        private static BoundingBox LectureBounds(float u, float v, float end, float far,
            float bottom, float top)
        {
            Vector3 center = Vector3.Transform(new Vector3((u+end)*.5f,
                (bottom+top)*.5f,(v+far)*.5f),World);
            float radius = (end-u+far-v)*.353554f+.15f;
            Vector3 half = new Vector3(radius,(top-bottom)*.5f+.15f,radius);
            return new BoundingBox(center-half,center+half);
        }

        private static void AddLectureAnnex(GameScene scene, BiTreeRootNode marble, int[] floor,
            System.Collections.Generic.List<Surface> parts)
        {
            // Continue the classroom's marble strips over the red carpet,
            // both landings and the passage under the second pair of arches.
            // Alternate the height slightly to avoid coplanar edge overlap.
            float[] edges = { 7.8f,16.75f,25.62f,32.66f,40.54f,48.36f,56.25f };
            for (int i=0; i<edges.Length-1; ++i)
            {
                float u = edges[i], end = edges[i+1];
                float v = i == 2 ? -19.86f : i > 3 ? -19.62f : -17.90f;
                float y = (i&1) == 0 ? 3.34f : 3.36f;
                parts.Add(new Surface(marble,floor,Roof(u,end+.11f,y,y) *
                    Local * Matrix.CreateTranslation(0,0,v-18.55f) * World,
                    LectureBounds(u,v,end+.11f,v+19.55f,y,y)));
            }
            // The second arch frames the far cornice. Keep the ceiling
            // continuous all the way to that wall, beyond the arch.
            Matrix shortStrip = Local * Matrix.CreateTranslation(0,0,-18.55f) *
                Matrix.CreateScale(1,1,13.95f/19.55f);
            parts.Add(new Surface(marble,floor,Roof(25.55f,32.75f,3.32f,3.32f) *
                shortStrip * Matrix.CreateTranslation(0,0,-33.63f) * World,
                LectureBounds(25.55f,-33.63f,32.75f,-19.68f,3.32f,3.32f)));
            for (int row=0; row<2; ++row)
            {
                float v = -59.55f+13.82f*row;
                for (int i=0; i<4; ++i)
                {
                    float u = 13.70f+7.32f*i;
                    float y = ((row+i)&1) == 0 ? 3.34f : 3.36f;
                    parts.Add(new Surface(marble,floor,Roof(u,u+7.43f,y,y) *
                        shortStrip * Matrix.CreateTranslation(0,0,v) * World,
                        LectureBounds(u,v,u+7.43f,v+13.95f,y,y)));
                }
            }

            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[50];
            BiTreeRootNode stairs = (BiTreeRootNode)scene.Model.Trees[52];
            BiTreeRootNode pillars = (BiTreeRootNode)scene.Model.Trees[77];
            // Keep the arch openings, continuing just the right side of the
            // opposite passage up to the edge of the far room.
            Matrix side = Matrix.CreateReflection(new Plane(Vector3.UnitX,-29.12f));
            parts.Add(new Surface(wall,new int[]{18,2},Local * side * World,
                LectureBounds(32.46f,-28.65f,32.55f,-18.80f,-2.73f,3.43f)));
            parts.Add(new Surface(wall,new int[]{18,2},Local *
                Matrix.CreateTranslation(-25.75f,0,18.84f) *
                Matrix.CreateScale(-1,1,5.63f/9.80f) *
                Matrix.CreateTranslation(32.49f,0,-29.15f) * World,
                LectureBounds(32.46f,-34.80f,32.55f,-29.13f,-2.73f,3.43f)));

            // Return the pilasters and their matching wall infill together.
            // The short jamb stops at the near side of the red carpet.
            Matrix mirror = Local * Matrix.CreateReflection(new Plane(Vector3.UnitZ,6.77f)) * World;
            BoundingBox bay = LectureBounds(32.45f,-2.19f,40.94f,1.52f,-2.74f,3.43f);
            parts.Add(new Surface(wall,new int[]{76,7,85,14},mirror,bay));
            parts.Add(new Surface(pillars,new int[]{0,60},mirror,bay));
            parts.Add(new Surface(wall,new int[]{0,2},Local *
                Matrix.CreateTranslation(0,0,11.41f) * Matrix.CreateScale(1,1,-.88f) *
                Matrix.CreateTranslation(0,0,-2.10f) * World,
                LectureBounds(40.82f,-4.24f,40.90f,-2.07f,-2.73f,3.43f)));
            parts.Add(new Surface(wall,new int[]{4,4},Local *
                Matrix.CreateTranslation(-40.97f,0,9.08f) *
                Matrix.CreateScale(8.26f/6.56f,1,-.44f) *
                Matrix.CreateTranslation(40.80f,0,-4.08f) * World,
                LectureBounds(40.78f,-4.17f,49.12f,-3.92f,-2.73f,3.43f)));

            // Three turns of the original four-facet section complete the
            // outside of the spiral. Overlap one facet at the join.
            // Neither the stair treads nor the exit trigger are replaced.
            int[] arc = {78,6,89,6};
            BoundingBox spiral = LectureBounds(48.70f,-15.86f,56.00f,-3.85f,-6.58f,4.02f);
            for (int i=0; i<3; ++i)
            {
                Matrix turn = Matrix.CreateTranslation(-48.3642f,0,11.4332f) *
                    Matrix.CreateScale(.986f,1,.986f) *
                    Matrix.CreateRotationY(MathHelper.ToRadians(-160f+i*40f)) *
                    Matrix.CreateTranslation(48.3642f,0,-11.4332f);
                parts.Add(new Surface(stairs,arc,Local * turn * World,spiral));
            }
        }

        private static Surface Riser(BiTreeRootNode step, float u, float y, float v)
        {
            // Same vertical stone face as the central steps, aligned with
            // the black vertical cutaways under the two rows of benches.
            Matrix fit = Matrix.CreateTranslation(-23.91f,3.15f,-25.22f) *
                Matrix.CreateScale(1,4.14f, v < 20f ? 1.04f : 1.02f) *
                Matrix.CreateTranslation(u-.028f,y,v);
            return new Surface(step,new int[]{2,2},Local * fit * World);
        }

        private static Surface StepSide(BiTreeRootNode step, float start, float end, float y, float v)
        {
            // The end grain is invisible from above. Rotate the same stone
            // riser to close the two aisle-facing ends of a seating tier.
            Matrix fit = Matrix.CreateTranslation(-23.91f,3.15f,-25.22f) *
                Matrix.CreateScale(1f,4.14f,(end-start)/6.33f) *
                Matrix.CreateRotationY(MathHelper.PiOver2) *
                Matrix.CreateTranslation(start,y,v);
            return new Surface(step,new int[]{2,2},Local * fit * World);
        }

        // Rotate the hall's two courses of wood panelling into the ceiling
        // plane. Reflect alternating strips so that adjacent boards meet
        // along their original UV edges, also on the sloping stair soffit.
        private static void HallRoof(System.Collections.Generic.List<Surface> parts,
            BiTreeRootNode wood, float u, float end, float v, float far,
            float low, float high, int strips)
        {
            Matrix world = HallWallWorld;
            float span = (end-u)/strips;
            int[] pair = {0,2,10,2};
            for (int i=0; i<strips; ++i)
            {
                bool flip = (i&1)!=0;
                float a = u+i*span;
                Matrix fit = Matrix.Identity;
                fit.Right = Vector3.Down;
                fit.Up = Vector3.UnitX*((flip ? -span : span)/2.38063f);
                fit.Backward = new Vector3(0,high-low,far-v)/24.3944f;
                Matrix mapping = HallWallLocal * Matrix.CreateTranslation(4.6938f,0,6.0041f) *
                    fit * Matrix.CreateTranslation(flip ? a+span : a,low,v) * world;
                BoundingBox bounds = HallWallBounds(new Vector2(a,v),new Vector2(a+span,far),low,high);
                parts.Add(new Surface(wood,pair,mapping,bounds).WithoutVertexTint());
            }
        }

        // md_s5s. Follow the axis of trigger_goback from the fridge to
        // the passage. The low bank of rock ends well below the high wall.
        // Fold the high wall's cliff03 / stone01 strip over the two banks.
        // Both wings extend through the ridge so their open edges stay buried.
        private static Surface[] MountainVault(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[1];
            int[] rock = {92,77,211,62};
            Matrix axis = Matrix.CreateRotationY(.5378122f);
            Matrix into = Matrix.CreateTranslation(-2.2545f,0,23.4698f) * axis;
            Matrix back = Matrix.Transpose(axis) * Matrix.CreateTranslation(2.2545f,0,-23.4698f);
            // Remove the long diagonal drift of the donor, keeping its relief.
            Matrix align = Matrix.Identity;
            align.M13 = -.145f;
            align.M43 = 3.33f;
            Matrix stone = into * align;
            Matrix span = stone * Matrix.CreateScale(2.35f,1,1) * Matrix.CreateTranslation(33.5f,0,0);
            return new Surface[]{
                new Surface(cliff,rock,span * new Matrix(
                    1,0,0,0, 0,.22f,1.56f,0, 0,-1.10f,0,0, 0,8.85f,-16.5f,1) * back,
                    new BoundingBox(new Vector3(-48,7,-59),new Vector3(22,15,-6))).WithoutVertexTint(),
                new Surface(cliff,rock,span * new Matrix(
                    1,0,-.12f,0, 0,-.55f,1.29f,0, 0,-1.04f,-.32f,0, 0,16.95f,-4.1f,1) * back,
                    new BoundingBox(new Vector3(-55,7,-44),new Vector3(17,17,-1))).WithoutVertexTint(),
                // Follow the receding low ledge until it meets the vault.
                new Surface(cliff,rock,span * new Matrix(
                    1,0,-.323f,0, 0,.88f,-.227f,0, 0,0,-.78f,0, 0,1.7f,9.40f,1) * back,
                    new BoundingBox(new Vector3(-56,2,-30),new Vector3(15,17,-12))).WithoutVertexTint(),
                // The native tunnel stops just beyond the shafts of light.
                // Turn the rock there, past both trigger_goback and exit.
                new Surface(cliff,rock,stone * new Matrix(
                    -.094f,0,1.17f,0, 0,1.15f,0,0, -.68f,0,0,0, 5.96f,-2.85f,24.57f,1) * back,
                    new BoundingBox(new Vector3(-1,-2,-35),new Vector3(21,17,-5))).WithoutVertexTint()
            };
        }

        // Both visits to the castle use the same chest garden. The grass is
        // level, but the last four wall sections rise 1.63 m above it.
        private static Surface[] GardenWall(GameScene scene)
        {
            BiTreeRootNode stone = (BiTreeRootNode)scene.Model.Trees[64];
            BiTreeRootNode tiles = (BiTreeRootNode)scene.Model.Trees[67];
            BoundingBox foot = new BoundingBox(new Vector3(-40,5,9),new Vector3(-18,12,19));
            BoundingBox gate = new BoundingBox(new Vector3(-27,6,-2),new Vector3(-17,15,10));
            BoundingBox turn = new BoundingBox(new Vector3(-47,6,-1),new Vector3(-38,16,19));
            // One full V repeat per run, inset just behind the original faces.
            int[] last = {173,8};
            Matrix lower = Matrix.CreateTranslation(.018f,-3.4095f,.012f);
            Matrix leftPier = Matrix.CreateTranslation(-.018f,-3,-.012f);
            // Reflect at the last inner corner, with a small overlap. The
            // opposite end meets the existing tower beyond the walkable area.
            Matrix bend = Matrix.CreateTranslation(39.518574f,0,-16.805283f)
                * Matrix.CreateScale(1,1,-1) * Matrix.CreateRotationY(MathHelper.ToRadians(120))
                * Matrix.CreateTranslation(-39.448574f,0,16.835283f);
            return new Surface[] {
                new Surface(stone,new int[]{169,4},Matrix.CreateTranslation(.018f,-3.795f,.012f),foot,true),
                new Surface(stone,last,lower,foot,true),
                // Continue the two separate piers. Keep the door and threshold free.
                new Surface(stone,new int[]{57,2,81,2,97,2},Matrix.CreateTranslation(.018f,-3,.012f),gate,true),
                new Surface(stone,new int[]{55,2,95,2},leftPier,gate,true),
                new Surface((BiTreeRootNode)scene.Model.Trees[65],new int[]{0,2},leftPier,gate,true),
                new Surface(tiles,new int[]{14,6,68,12},Matrix.CreateTranslation(0,-.015f,0),gate,true),
                new Surface(stone,new int[]{127,16,173,8},bend,turn,true),
                new Surface(stone,last,lower * bend,turn,true),
                new Surface(tiles,new int[]{0,14,31,6,45,4,55,12},bend,turn,true),
                // The original turf falls short of the bend by up to 19 cm.
                new Surface((BiTreeRootNode)scene.Model.Trees[0],new int[]{29,2},
                    Matrix.CreateTranslation(0,-.02f,.37f),
                    new BoundingBox(new Vector3(-50,9,12),new Vector3(-30,10,19)),true)
            };
        }

        // Havindr inn, authored on axes rotated by 15 degrees. Only the
        // undamaged wall between the beds is copied. Its normals face +X.
        private static void InnWall(System.Collections.Generic.List<Surface> result,
            BiTreeRootNode wall, BiTreeRootNode trim, Matrix axis, BoundingBox box,
            float x, float z, float endX, float endZ)
        {
            Vector3 delta = new Vector3(endX-x,0,endZ-z);
            float length = delta.Length();
            int halves = length > 9 ? 2 : 1;
            Matrix fit = Matrix.Identity;
            fit.Right = new Vector3(delta.Z,0,-delta.X)/length;
            Matrix back = Matrix.Transpose(axis);
            // Mirror the second half about the meeting edge to continue the UVs.
            for (int i=0; i<halves; i++)
            {
                fit.Backward = delta * ((i==0 ? 1f : -1f)/(7.205249f*halves));
                fit.Translation = i==0 ? new Vector3(x,0,z) : new Vector3(endX,0,endZ);
                result.Add(new Surface(wall,new int[]{72,24},
                    axis * Matrix.CreateTranslation(5.733336f,0,-9.189986f) * fit * back,box));
            }
            if (trim != null)
            {
                fit.Backward = delta/12.20f;
                fit.Translation = new Vector3(x,0,z);
                result.Add(new Surface(trim,new int[]{24,4,32,12},
                    axis * Matrix.CreateTranslation(5.733336f,0,-4.90f) * fit * back,box));
            }
        }

        private static Surface[] InnShell(GameScene scene)
        {
            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[6];
            BiTreeRootNode trim = (BiTreeRootNode)scene.Model.Trees[5];
            BiTreeRootNode boards = (BiTreeRootNode)scene.Model.Trees[10];
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(15f));
            Matrix back = Matrix.Transpose(axis);
            BoundingBox box = new BoundingBox(new Vector3(-19,-.1f,-4.6f),new Vector3(4.5f,5.5f,18.3f));
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            // Bedroom: leave the scripted catapult breach, loose boards and
            // the view down through the hole exactly as authored.
            InnWall(pieces,wall,trim,axis,box,5.235f,17.085f,5.235f,4.79f);
            InnWall(pieces,wall,trim,axis,box,-5.736f,17.069f,5.25f,17.069f);
            // Exit landing. Cover the blank exterior of node 13 only up to
            // the two jambs. The transition and its exit point are inside.
            InnWall(pieces,wall,null,axis,box,-14.904f,-.51f,-14.904f,15.674f);
            InnWall(pieces,wall,null,axis,box,-6.135f,-.49f,-14.92f,-.49f);
            InnWall(pieces,wall,null,axis,box,-14.92f,15.65f,-6.135f,15.65f);
            InnWall(pieces,wall,null,axis,box,-6.157f,6.439f,-6.157f,-.51f);
            InnWall(pieces,wall,null,axis,box,-6.157f,15.674f,-6.157f,9.189f);
            pieces.Add(new Surface(wall,new int[]{3,2},axis * Matrix.CreateScale(-1,1,1) *
                Matrix.CreateTranslation(-11.890336f,-.027f,0) * back,box));
            pieces.Add(new Surface(wall,new int[]{15,2},axis * Matrix.CreateScale(1.15f,1,-1) *
                Matrix.CreateTranslation(.89f,0,15.621f) * back,box));
            pieces.Add(new Surface(boards,new int[]{2,2,31,2,38,2},axis * Matrix.CreateScale(1.15f,-1,1) *
                Matrix.CreateTranslation(.89f,3.136f,0) * back,box));
            // The unbroken landing floor is one continuous board field.
            // Turn it over just below the blank cutaway cap at Y=5.37.
            int[] wood = {4,7,33,4,40,1};
            pieces.Add(new Surface(boards,wood,Matrix.CreateScale(1,-1,1) *
                Matrix.CreateTranslation(0,5.34f,0),box));
            pieces.Add(new Surface(boards,wood,axis * Matrix.CreateTranslation(14.918721f,0,.509184f) *
                Matrix.CreateScale(1.254f,-1,.761f) * Matrix.CreateTranslation(-5.742f,5.34f,4.787f) * back,box));
            return pieces.ToArray();
        }

        // The burning house has a raised central bay, two low wings and
        // narrow passages to the start/exit points. Work on its native axes.
        private sealed class HousePanels
        {
            private readonly BiTreeRootNode wood;
            private readonly Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-9.5f));
            private readonly Matrix back;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();

            internal HousePanels(GameScene scene)
            {
                wood = (BiTreeRootNode)scene.Model.Trees[1];
                back = Matrix.Transpose(axis);
                // The stock floor stops 1.7 m short of the end of both paths.
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[0],new int[]{85,8},
                    axis * Matrix.CreateTranslation(.01f,-.015f,2.67f) * back,
                    new BoundingBox(new Vector3(-19,-.1f,10),new Vector3(26,.1f,22))));
            }

            private void Panel(Vector3 start, Vector3 along, Vector3 up)
            {
                // Intact woodboards02 from the right wall with its own UVs.
                Matrix fit = Matrix.Identity;
                fit.Right = Vector3.Normalize(Vector3.Cross(up,along));
                fit.Up = up / 8.74513f;
                fit.Backward = along / 12.41451f;
                fit.Translation = start;
                Vector3 p = Vector3.Transform(start+(along+up)*.5f,back);
                Vector3 a = Vector3.TransformNormal(along,back);
                Vector3 b = Vector3.TransformNormal(up,back);
                Vector3 half = Vector3.Max(Vector3.Max(a+b,-a-b),Vector3.Max(a-b,b-a))*.5f+new Vector3(.06f);
                pieces.Add(new Surface(wood,new int[]{16,4},
                    axis * Matrix.CreateTranslation(-29.55717f,0,9.96707f) * fit * back,
                    new BoundingBox(p-half,p+half)));
            }

            private void Wall(float x, float z, float toX, float toZ, float low, float high)
            {
                Panel(new Vector3(x,low,z),new Vector3(toX-x,0,toZ-z),new Vector3(0,high-low,0));
            }

            private void Roof(float x, float z, float toX, float toZ, float y)
            {
                Panel(new Vector3(x,y,z),new Vector3(toX-x,0,0),new Vector3(0,0,toZ-z));
            }

            private void Passage(float a, float b, float left, float right)
            {
                Wall(b,8.60f,a,8.60f,4.25f,8.74f);
                Wall(left,9.82f,a,8.60f,-.05f,4.28f);
                Wall(b,8.60f,right,9.82f,-.05f,4.28f);
                Wall(left,17.81f,left,9.82f,-.05f,4.28f);
                Wall(right,9.82f,right,17.81f,-.05f,4.28f);
                Wall(right,17.81f,left,17.81f,-.05f,4.28f);
                Roof(a,8.60f,b,17.82f,4.27f);
            }

            internal Surface[] Build()
            {
                Wall(-27.75f,8.63f,-27.75f,-9.99f,-.05f,8.74f);
                Wall(-21.03f,8.60f,-27.77f,8.60f,-.05f,8.74f);
                Wall(-10.18f,8.60f,-16.90f,8.60f,-.05f,8.74f);
                Passage(-21.03f,-16.90f,-20.31f,-17.61f);
                Wall(18.83f,8.60f,3.376f,8.60f,0,8.74f);
                Wall(29.59f,8.60f,22.95f,8.60f,0,8.74f);
                Passage(18.83f,22.95f,19.59f,22.21f);
                Roof(-27.76f,-9.98f,-10.18f,8.62f,8.71f);
                Roof(3.376f,-9.98f,16.47f,8.62f,8.71f);
                Roof(16.47f,-9.98f,29.58f,8.62f,8.71f);

                // Keep the taller beams clear of the lower ceilings.
                Wall(-10.18f,12.86f,-10.18f,8.59f,0,8.73f);
                Wall(3.376f,8.59f,3.376f,12.86f,0,8.73f);
                Wall(3.376f,12.85f,-10.18f,12.85f,0,12.22f);
                Wall(-10.18f,12.86f,-10.18f,-12.90f,8.70f,12.22f);
                Wall(3.376f,-12.90f,3.376f,12.86f,8.70f,12.22f);
                Wall(-10.19f,-12.875f,3.38f,-12.875f,8.70f,12.22f);
                Roof(-10.19f,-12.89f,3.38f,0,12.19f);
                Roof(-10.19f,0,3.38f,12.86f,12.19f);

                // Continue the far edge of the snow-covered street. Leave the
                // two animated gates and the three enemy starts unobstructed.
                Wall(-27.75f,-9.99f,-27.75f,-27.30f,-.5f,8.75f);
                Wall(29.55f,-27.30f,29.55f,-9.97f,-.5f,8.75f);
                Wall(-27.75f,-27.30f,-8.65f,-27.30f,-.5f,8.75f);
                Wall(-8.65f,-27.30f,10.45f,-27.30f,-.5f,8.75f);
                Wall(10.45f,-27.30f,29.55f,-27.30f,-.5f,8.75f);
                // The original black overhead cutouts behind both doors are
                // visible when looking up from their thresholds.
                Roof(-27.76f,-27.32f,-10.18f,-9.965f,8.729f);
                Roof(-10.18f,-27.32f,3.376f,-12.874f,8.729f);
                Roof(3.376f,-27.32f,16.47f,-9.965f,8.729f);
                Roof(16.47f,-27.32f,29.56f,-9.965f,8.729f);
                return pieces.ToArray();
            }
        }

        private static Surface[] HouseShell(GameScene scene)
        {
            return new HousePanels(scene).Build();
        }

        // Havindr's throne room has a surviving gable at local Z=-64.59.
        // Match its pitch, the shoulders of the floor and the four capitals.
        private sealed class PalacePanels
        {
            private readonly GameScene scene;
            private readonly Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-20f));
            private readonly Matrix back;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();

            internal PalacePanels(GameScene scene)
            {
                this.scene = scene;
                back = Matrix.Transpose(axis);
            }

            private void Add(int node, int start, int count, Matrix transform, Vector3 center, Vector3 half)
            {
                Vector3 p = Vector3.Transform(center,back);
                Vector3 extent = new Vector3(half.X+.35f*half.Z,half.Y,half.Z+.35f*half.X);
                extent += new Vector3(.055f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[node],new int[]{start,count},
                    axis * transform * back,new BoundingBox(p-extent,p+extent),true));
            }

            // Two complete native woodboards02 triangles beside the window.
            // Reversed UV directions meet at matching edges on the roof.
            private void Boards(Vector3 origin, Vector3 length, Vector3 rise, bool flip, bool invert)
            {
                Vector3 along = flip ? -length : length;
                Vector3 up = invert ? -rise : rise;
                Matrix fit = Matrix.Identity;
                fit.Right = Vector3.Normalize(Vector3.Cross(rise,length));
                fit.Up = up / 5.70514f;
                fit.Backward = along / 5.53389f;
                fit.Translation = origin + (flip ? length : Vector3.Zero) + (invert ? rise : Vector3.Zero);
                Vector3 half = Vector3.Max(Vector3.Max(length+rise,-length-rise),
                    Vector3.Max(length-rise,rise-length))*.5f;
                Add(0,11,2,Matrix.CreateTranslation(-21.39636f,1.14008f,61.33154f)*fit,
                    origin+(length+rise)*.5f,half);
            }

            private void Side(float x, float z, float toX, float toZ, float low, float high)
            {
                Vector3 along = new Vector3(toX-x,0,toZ-z);
                Vector3 start = new Vector3(x,low,z);
                Boards(start,along,new Vector3(0,high-low,0),false,false);
                // Continue both carved rails from the last surviving side,
                // above the authored low balustrade and clear of all pillars.
                Matrix fit = Matrix.Identity;
                fit.Right = Vector3.Normalize(Vector3.Cross(Vector3.Up,along));
                fit.Translation = new Vector3(x,0,z);
                Vector3 center = fit.Translation + along*.5f;
                Vector3 half = Vector3.Max(along,-along)*.5f + new Vector3(.50f,.40f,.50f);
                fit.Backward = along/8.87142f;
                Add(14,24,6,Matrix.CreateTranslation(-21.36f,0,52.09529f)*fit,
                    center+new Vector3(0,11.44f,0),half);
                fit.Backward = along/7.99124f;
                Add(15,0,6,Matrix.CreateTranslation(-21.39f,0,51.21511f)*fit,
                    center+new Vector3(0,5.49f,0),half);
            }

            private void Slope(float x, float y, float toX, float toY)
            {
                Vector3 across = new Vector3((toX-x)*.5f,(toY-y)*.5f,0);
                Vector3 length = new Vector3(0,0,-14.77f);
                for (int i=0; i<4; i++)
                {
                    Vector3 start = new Vector3(x,y,-5.56f) + length*i;
                    Boards(start,length,across,(i&1)!=0,false);
                    Boards(start+across,length,across,(i&1)!=0,true);
                }
            }

            internal Surface[] Build()
            {
                Slope(-20.74f,12.10f,-.062f,20.32f);
                Slope(-.062f,20.32f,21.42f,12.10f);
                // The west cutaway ends below its own cornice. The opposite
                // wall and the scripted east window are left exactly intact.
                Boards(new Vector3(-20.707f,10.94f,-43.22f),new Vector3(0,0,-21.39f),
                    new Vector3(0,1.23f,0),false,false);
                Side(-10.31f,-35.81f,-20.71f,-43.24f,.37f,16.46f);
                Side(21.395f,-43.25f,10.985f,-35.81f,.37f,16.46f);
                Side(-10.31f,-20.73f,-10.31f,-35.81f,.37f,16.46f);
                Side(-10.31f,-5.65f,-10.31f,-20.73f,.37f,16.46f);
                Side(10.985f,-35.81f,10.985f,-20.73f,.37f,16.46f);
                Side(10.985f,-20.73f,10.985f,-5.65f,.37f,16.46f);
                Side(10.985f,-5.65f,.335f,-5.65f,-1.2f,20.40f);
                Side(.335f,-5.65f,-10.31f,-5.65f,-1.2f,20.40f);

                // Replace only the black cutouts at the very back of each
                // guard passage. The nearest spawn is still 1.1 m in front.
                Boards(new Vector3(-16.95f,-1.17f,-73.34f),new Vector3(4.55f,0,0),
                    new Vector3(0,5.24f,0),false,false);
                Boards(new Vector3(13.06f,-1.17f,-73.64f),new Vector3(4.39f,0,0),
                    new Vector3(0,5.30f,0),false,false);
                // The west soffit's four authored triangles have entirely
                // black vertex tints. Use their exact UVs and inward normals.
                Vector3 p = Vector3.Transform(new Vector3(-14.67f,3.5f,-68.99f),back);
                Vector3 half = new Vector3(3.9f,.6f,5.1f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[1],new int[]{114,2,118,2},
                    axis * Matrix.CreateTranslation(0,-.007f,.045f) * back,
                    new BoundingBox(p-half,p+half),true).WithoutVertexTint());
                return pieces.ToArray();
            }
        }

        private static Surface[] PalaceShell(GameScene scene)
        {
            return new PalacePanels(scene).Build();
        }

        // Houses on the riverfront and behind the market share a missing rear elevation.
        // The opposite facade of the first one has intact windows and braces.
        private static void SquareHouse(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, float yaw, float x, float y, float z)
        {
            SquareHouse(pieces,house,Matrix.CreateTranslation(x,y,z) *
                Matrix.CreateRotationY(MathHelper.ToRadians(yaw)));
        }

        private static void SquareHouse(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, Matrix place)
        {
            Matrix local = Matrix.CreateRotationY(MathHelper.ToRadians(-30f));
            Vector3 p = Vector3.Transform(new Vector3(111.894f,3.06f,-72.30f),place);
            Vector3 half = new Vector3(6.43f,4.95f,3.85f);
            BoundingBox box = new BoundingBox(p-half,p+half);
            // The rear corner posts, roof, gables and upper cornice are
            // already present. Reflect only the missing bays between them.
            int[] face = {1891,48,2177,105,2307,51,2424,15,2623,21,2655,9,2682,3};
            pieces.Add(new Surface(house,face,local * Matrix.CreateScale(1,1,-1) *
                Matrix.CreateTranslation(0,0,-137.361f) * place,box,true));
            // The upper storey projects 64 cm over the ground floor. Return
            // the underside of its own beam to the lower wall at eye level.
            int[] underside = {2311,1,2315,2,2333,2,2659,1};
            pieces.Add(new Surface(house,underside,local * Matrix.CreateTranslation(0,-.013f,64.5587f) *
                Matrix.CreateScale(1,1,-2) * Matrix.CreateTranslation(0,0,-72.635f) * place,box,true));
        }

        // Local X runs along the bridge. The channel runs along Z and has
        // an authored dirt bed and slopes. Keep its entire navigation strip
        // clear, including the lower, unused runner path.
        private static void AddStreet(GameScene scene, System.Collections.Generic.List<Surface> pieces)
        {
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-16f));
            Matrix world = Matrix.Transpose(axis);
            BiTreeRootNode paving = (BiTreeRootNode)scene.Model.Trees[1];
            BiTreeRootNode stone = (BiTreeRootNode)scene.Model.Trees[7];
            BiTreeRootNode rails = (BiTreeRootNode)scene.Model.Trees[8];
            BiTreeRootNode block = (BiTreeRootNode)scene.Model.Trees[16];
            BoundingBox apron = new BoundingBox(new Vector3(-45,-12,-181),new Vector3(192,1,-29));
            // Fit a native two-triangle cobblestone patch to the cut edges.
            // Keep the new surfaces below the street and both sidewalks.
            Matrix basis = Matrix.Identity;
            basis.Right = new Vector3(18.56403f,0,-4.95720f);
            basis.Backward = new Vector3(3.21367f,0,12.41763f);
            basis.Translation = new Vector3(116.04316f,-1.195882f,-162.10383f);
            Matrix tile = axis * Matrix.Invert(basis);
            int[] stones = {60,2};
            pieces.Add(new Surface(paving,stones,tile * Matrix.CreateScale(90,1,68) *
                Matrix.CreateTranslation(130.4f,-1.55f,-105) * world,apron,true));
            pieces.Add(new Surface(paving,stones,tile * Matrix.CreateScale(67,1,52) *
                Matrix.CreateTranslation(195,-1.58f,-89.32f) * world,apron,true));

            pieces.Add(new Surface(paving,stones,tile * Matrix.CreateScale(65,1,71) *
                Matrix.CreateTranslation(76,-1.62f,-157) * world,apron,true));

            // End the dry channel in a stone quay beyond the last navigable
            // triangle at Z=-91.15. Retain the original railing silhouette.
            Matrix quay = axis * Matrix.CreateTranslation(-131.03f,1.43708f,90.66534f) *
                Matrix.CreateRotationY(-MathHelper.PiOver2) * Matrix.CreateScale(1.19f,3.35f,1);
            int[] face = {22,2};
            pieces.Add(new Surface(stone,face,quay * Matrix.CreateTranslation(128.6f,-1.47f,-89.25f) * world,apron,true));
            pieces.Add(new Surface(stone,face,quay * Matrix.CreateTranslation(128.6f,-6.31f,-89.28f) * world,apron,true));
            Matrix end = axis * Matrix.CreateTranslation(-131.03f,1.43708f,90.66534f);
            pieces.Add(new Surface(stone,face,end * Matrix.CreateScale(1,4.7f,.20f) *
                Matrix.CreateTranslation(150.7f,-1.29f,-89.12f) * world,apron,true));
            pieces.Add(new Surface(stone,face,end * Matrix.CreateScale(1,4.7f,.10f) *
                Matrix.CreateTranslation(130.07f,-1.41f,-89.12f) * world,apron,true));
            int[] posts = {1102,40,1172,30,1293,36,1557,96,1749,288};
            pieces.Add(new Surface(rails,posts,axis * Matrix.CreateTranslation(0,-.35f,24.05f) * world,apron,true));

            // Face the intact elevation towards the road or the bridge.
            // Bury the ends of the pilings below the new pavement.
            Matrix house = axis * Matrix.CreateTranslation(-202.70f,-2.86f,149.62f);
            int[] all = {0,981};
            Vector3 radius = new Vector3(12,9,12);
            foreach (Vector3 spot in new Vector3[] {
                new Vector3(47,117,-104), new Vector3(74,167,-70),
                new Vector3(130,194,-63), new Vector3(156,217,-73) })
            {
                Matrix place = Matrix.CreateRotationY(MathHelper.ToRadians(spot.Y)) *
                    Matrix.CreateTranslation(spot.X,-2.32f,spot.Z) * world;
                Vector3 p = Vector3.Transform(new Vector3(0,7,0),place);
                pieces.Add(new Surface(block,all,house * place,new BoundingBox(p-radius,p+radius),true));
            }
        }

        // The two long houses behind the stalls and the end house have
        // different projecting bays. Keep their existing roofs and posts.
        private static void MarketRow(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode house, Matrix place, bool retainWindow)
        {
            Matrix source = Matrix.CreateRotationY(MathHelper.ToRadians(-43.0694f)) *
                Matrix.CreateTranslation(-228.14038f,-1.67850f,-28.77849f);
            Vector3 p = Vector3.Transform(new Vector3(0,4,-4.8f),place);
            Vector3 pad = new Vector3(11.9f,7.6f,11.9f);
            BoundingBox box = new BoundingBox(p-pad,p+pad);
            // The eastern wing still has one bay of both its floors. Avoid
            // drawing duplicate faces in that same plane.
            int[] ground = retainWindow
                ? new int[]{3394,4,3400,4,4845,4,5254,4}
                : new int[]{3394,4,3400,4,4845,4,5254,4,5482,4};
            int[] upper = retainWindow
                ? new int[]{3392,2,3398,2,4849,2,5235,2,3050,42,3982,42}
                : new int[]{3392,2,3398,2,4849,2,5235,2,5480,2,3050,42,3982,42};
            pieces.Add(new Surface(house,ground,source * Matrix.CreateScale(1,1,-1) * place,box,true));
            pieces.Add(new Surface(house,upper,source * Matrix.CreateScale(1,1.08f,-1) *
                Matrix.CreateTranslation(0,-.24f,0) * place,box,true));
            pieces.Add(new Surface(house,new int[]{3418,2,3490,2,5052,2,5272,2,5488,2},
                source * Matrix.CreateScale(1,1,-2.3f) * Matrix.CreateTranslation(0,-.010f,5.45f) * place,box,true));
            pieces.Add(new Surface(house,new int[]{3416,6,3488,6,5050,4,5486,6,3522,16,3546,8,5288,13},
                source * Matrix.CreateScale(1,1,-1) * place,box,true));

            // End of the cross wing, including its stepped sill, two windows
            // and triangular gable. No door mesh or interaction is duplicated.
            float setback = retainWindow ? 1.235f : 0;
            Matrix end = source * Matrix.CreateScale(1,1,-1);
            pieces.Add(new Surface(house,new int[]{5979,8,5838,6,5872,6},end *
                Matrix.CreateTranslation(0,0,setback) * place,box,true));
            pieces.Add(new Surface(house,new int[]{5237,17,5260,1,5612,42,5862,10,5928,10,5940,20,5747,12},
                end * Matrix.CreateTranslation(0,-.068f,setback) * place,box,true));
        }

        private static void MarketEnds(GameScene scene, System.Collections.Generic.List<Surface> pieces)
        {
            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[29];
            MarketRow(pieces,house,Matrix.CreateScale(-1,1,1) *
                Matrix.CreateTranslation(172.32597f,1.67050f,-90.93875f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(10.5921f)),false);
            MarketRow(pieces,house,Matrix.CreateTranslation(228.14038f,1.67850f,28.77849f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(43.0694f)),true);
            MarketRow(pieces,house,Matrix.CreateScale(-1,1,1) *
                Matrix.CreateTranslation(244.314f,1.72259f,-85.311f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(16.3114f)),false);

            // The shorter gable by the exit belongs to a separate building.
            BiTreeRootNode end = (BiTreeRootNode)scene.Model.Trees[31];
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-15f));
            Matrix reflect = axis * Matrix.CreateTranslation(0,0,93.98245f) *
                Matrix.CreateScale(1,1,-1) * Matrix.CreateTranslation(0,0,-93.98245f) * Matrix.Transpose(axis);
            BoundingBox bounds = new BoundingBox(new Vector3(187,-1.8f,-158),new Vector3(199,12.3f,-152));
            pieces.Add(new Surface(end,new int[]{3395,8},
                reflect * Matrix.CreateScale(1,1.030f,1) * Matrix.CreateTranslation(0,.046f,0),bounds,true));
            pieces.Add(new Surface(end,new int[]{3403,18,4217,12},reflect,bounds,true));
        }

        // The street mesh runs another 33 m beyond trigger_exit. Continue
        // the snow-covered houses only past its last walkable triangle.
        private static void MarketExitHouses(GameScene scene, System.Collections.Generic.List<Surface> pieces)
        {
            BiTreeRootNode cottage = (BiTreeRootNode)scene.Model.Trees[17];
            BiTreeRootNode gable = (BiTreeRootNode)scene.Model.Trees[14];
            Matrix stone = Matrix.CreateTranslation(-126.597f, -.34f, 141.475f);
            Matrix wood = Matrix.CreateTranslation(-128.045f, -4.58f, 198.067f);
            int[] bothSides = {0,2004};
            pieces.Add(new Surface(cottage, bothSides, stone * Matrix.CreateRotationY(MathHelper.ToRadians(185)) *
                Matrix.CreateTranslation(223,0,-183.8f),
                new BoundingBox(new Vector3(215,-2,-189),new Vector3(231,10,-178)),true));
            pieces.Add(new Surface(cottage, bothSides, stone * Matrix.CreateRotationY(MathHelper.ToRadians(8)) *
                Matrix.CreateTranslation(229.9f,0,-163.15f),
                new BoundingBox(new Vector3(222,-2,-169),new Vector3(238,10,-158)),true));
            pieces.Add(new Surface(gable, new int[] {0,2355}, wood * Matrix.CreateRotationY(MathHelper.ToRadians(71)) *
                Matrix.CreateTranslation(242.8f,0,-174.45f),
                new BoundingBox(new Vector3(237,-2,-182),new Vector3(249,14,-167)),true));
        }

        private static Surface[] SquareShell(GameScene scene)
        {
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            MarketEnds(scene,pieces);
            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[27];
            // From the hidden stair one sees two open rear bays in line.
            // Node 33 is handed the other way and its eaves are shallower.
            Matrix foot = Matrix.CreateTranslation(-111.89381f,1.43732f,68.6804f);
            SquareHouse(pieces,house,foot * Matrix.CreateScale(-1,1,.95f) *
                Matrix.CreateTranslation(164.82129f,-1.29546f,-154.18445f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(9.0164f)));
            // Node 13 is 0.69 m taller. Keep its front door and fire exposed.
            SquareHouse(pieces,house,foot * Matrix.CreateScale(1,1.077f,1) *
                Matrix.CreateTranslation(156.92755f,-1.32189f,-150.75252f) *
                Matrix.CreateRotationY(MathHelper.ToRadians(6.2102f)));
            SquareHouse(pieces,house,30f,0,0,0);
            SquareHouse(pieces,house,15f,6.60977f,0,-32.76328f);
            SquareHouse(pieces,house,15f,85.02153f,0,-8.07952f);
            SquareHouse(pieces,house,-.6773f,27.62982f,-.24825f,-70.29708f);
            AddStreet(scene,pieces);
            MarketExitHouses(scene,pieces);
            return pieces.ToArray();
        }

        // The burning street is viewed from the cutaway side. Use the
        // standing bays of node 15 and the intact casement of node 11.
        // Widths and setbacks are measured independently at each storey.
        private static void BlockHouse(GameScene scene, System.Collections.Generic.List<Surface> pieces,
            float yaw, float x, float z, float width, float bottom,
            float upperX, float upperZ, float upperWidth, float sill, float top, float brokenEdge)
        {
            BiTreeRootNode timber = (BiTreeRootNode)scene.Model.Trees[15];
            Matrix local = Matrix.CreateRotationY(MathHelper.ToRadians(-8.5442f));
            Matrix place = Matrix.CreateRotationY(MathHelper.ToRadians(yaw));
            Vector3 p = Vector3.Transform(new Vector3(x,(bottom+top)*.5f,z),place);
            Vector3 half = new Vector3(upperWidth*.5f+.93f,(top-bottom)*.5f+.25f,
                Math.Abs(place.M13)*upperWidth*.5f+1.70f);
            BoundingBox box = new BoundingBox(p-half,p+half);
            bool longHouse = width>16;
            float span = longHouse ? 20 : 12;
            int[] lower = longHouse
                ? new int[]{703,4,709,8,737,6,779,6,797,6,855,16,879,16,1051,4,1061,6,1087,4,1097,6,1109,16}
                : new int[]{709,4,779,6,1051,4,1061,6,1087,4,1097,6,1109,16};
            int[] upper = longHouse
                ? new int[]{701,2,707,2,717,2,731,6,773,6,791,6,871,8,895,8,1049,2,1055,6,1085,2,1091,6,1125,8}
                : new int[]{707,2,773,6,1049,2,1055,6,1085,2,1091,6,1125,8};
            int[] soffit = longHouse ? new int[]{733,2,775,2,793,2,1057,2,1093,2}
                : new int[]{775,2,1057,2,1093,2};
            Matrix baseWall = Matrix.CreateScale(width/span,(sill-bottom+.02f)/6f,-1) *
                Matrix.CreateTranslation(x,bottom,z) * place;
            Matrix highWall = Matrix.CreateScale(upperWidth/span,(top-sill)/3.65f,-1) *
                Matrix.CreateTranslation(upperX,sill,upperZ) * place;
            pieces.Add(new Surface(timber,lower,local * Matrix.CreateTranslation(-.817f,.690665f,-31.44f) *
                baseWall,box,true));
            // A corner of the angled house is torn down. Follow the
            // surviving diagonal by lowering just the outer top vertex.
            if (brokenEdge>0)
            {
                upper[1] = 1;
                float drop = brokenEdge*3.65f/(top-sill);
                Matrix tilt = Matrix.Identity;
                tilt.M12 = drop/4.01993f;
                tilt.M22 = 1-drop/3.64819f;
                pieces.Add(new Surface(timber,new int[]{708,1},local *
                    Matrix.CreateTranslation(5.22928f,-5.309335f,-32.0472f) * tilt *
                    Matrix.CreateTranslation(-5.99628f,0,0) * highWall,box,true));
            }
            pieces.Add(new Surface(timber,upper,local * Matrix.CreateTranslation(-.767f,-5.309335f,-32.0472f) *
                highWall,box,true));
            // Return the underside of the overhanging storey to the wall.
            pieces.Add(new Surface(timber,soffit,local * Matrix.CreateTranslation(-.810f,-5.309335f,-32.26268f) *
                Matrix.CreateScale(upperWidth/span,1,-(z-upperZ+.15f)/.3384f) *
                Matrix.CreateTranslation(upperX,sill-.009f,upperZ-.10f) * place,box,true));
            // The western brace is absent on the donor but the eastern one
            // has the right height. Do not copy any doors or interactive props.
            pieces.Add(new Surface(timber,new int[]{1109,16},local *
                Matrix.CreateTranslation(-4.817f,.690665f,-31.44f) * baseWall,box,true));
            pieces.Add(new Surface(timber,new int[]{1125,8},local *
                Matrix.CreateTranslation(-4.767f,-5.309335f,-32.0472f) * highWall,box,true));
            Matrix window = Matrix.CreateRotationY(MathHelper.ToRadians(-9.3046f)) *
                Matrix.CreateTranslation(-77.58f,-6.81f,-25.72f) * Matrix.CreateScale(1,1,-1);
            for (int i=-1; i<=1; i+=2)
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[11],new int[]{2134,42},
                    window * Matrix.CreateTranslation(upperX+i*upperWidth*4/span,
                    (top+sill)*.5f,upperZ+.01f) * place,box,true));
        }

        // A separate culling box for each distant facade. The original
        // trees supply only triangles and materials, never physics or fire.
        private static void StreetBackdrop(System.Collections.Generic.List<Surface> pieces,
            BiTreeRootNode donor, int count, Matrix local, Matrix world, float x, float z, float yaw)
        {
            Vector3 center = Vector3.Transform(new Vector3(x,5f,z),world);
            Vector3 half = new Vector3(11f,8f,11f);
            Matrix pose = local * Matrix.CreateRotationY(MathHelper.ToRadians(yaw)) *
                Matrix.CreateTranslation(x,0,z) * world;
            pieces.Add(new Surface(donor,new int[]{0,count},pose,
                new BoundingBox(center-half,center+half),true));
        }

        // Both approaches to the burning street terminate within a few metres
        // of a playable locator. Reflect the original paving, road and kerbs
        // as a group. Keep the two exits and their trigger volumes unchanged.
        private static void EndStreet(GameScene scene, System.Collections.Generic.List<Surface> pieces)
        {
            Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(-9.5f));
            Matrix world = Matrix.Transpose(axis);
            BiTreeRootNode paving = (BiTreeRootNode)scene.Model.Trees[23];
            BiTreeRootNode road = (BiTreeRootNode)scene.Model.Trees[25];
            BiTreeRootNode kerb = (BiTreeRootNode)scene.Model.Trees[26];
            BiTreeRootNode gable = (BiTreeRootNode)scene.Model.Trees[12];
            BiTreeRootNode house = (BiTreeRootNode)scene.Model.Trees[13];
            for (int i=0;i<2;i++)
            {
                bool east = i==1;
                Vector3 p = Vector3.Transform(new Vector3(east ? 129 : -70,6,0),world);
                Vector3 half = new Vector3(51,11,58);
                BoundingBox box = new BoundingBox(p-half,p+half);
                Matrix reflect = axis * Matrix.CreateScale(-2,1,1) *
                    Matrix.CreateTranslation(east ? 312.21f : -123.90f,-.015f,0) * world;
                pieces.Add(new Surface(paving,new int[]{east ? 116 : 96,12},reflect,box,true));
                pieces.Add(new Surface(road,east ? new int[]{50,4} : new int[]{22,2,26,2},reflect,box,true));
                pieces.Add(new Surface(kerb,new int[]{east ? 132 : 104,8},reflect,box,true));
                pieces.Add(new Surface(gable,new int[]{0,1083},axis *
                    Matrix.CreateTranslation(-29.245f,-.44f,4.93f) *
                    Matrix.CreateRotationY(MathHelper.ToRadians(east ? -88 : 75)) *
                    Matrix.CreateTranslation(east ? 118 : -52,0,east ? -8 : 11) * world,box,true));
                pieces.Add(new Surface(house,new int[]{0,1802},axis *
                    Matrix.CreateTranslation(30.86f,-.07f,-9.69f) *
                    Matrix.CreateRotationY(MathHelper.ToRadians(east ? -78 : 85)) *
                    Matrix.CreateTranslation(east ? 143 : -71,0,east ? 8 : -4) * world,box,true));
            }

            // Offset the far row from the two existing houses at each exit.
            Matrix stone = axis * Matrix.CreateTranslation(-29.245f,-.44f,4.93f);
            Matrix wood = axis * Matrix.CreateTranslation(30.86f,-.07f,-9.69f);
            StreetBackdrop(pieces,house,1802,wood,world,-51,-17.5f,32);
            StreetBackdrop(pieces,gable,1083,stone,world,-85,12,98);
            StreetBackdrop(pieces,gable,1083,stone,world,-89,-18.7f,94);
            StreetBackdrop(pieces,house,1802,wood,world,119,23,-145);
            StreetBackdrop(pieces,gable,1083,stone,world,130,-6.8f,-90);
            StreetBackdrop(pieces,gable,1083,stone,world,158,21.5f,-104);

            // Beyond the collapsed houses, with the grinder lane left open.
            StreetBackdrop(pieces,gable,1083,stone,world,-23,41,177);
            StreetBackdrop(pieces,house,1802,wood,world,20,39,-162);
            StreetBackdrop(pieces,house,1802,wood,world,59,48.5f,180);
            StreetBackdrop(pieces,gable,1083,stone,world,14,-33,-17);
            StreetBackdrop(pieces,house,1802,wood,world,32,-33,-13);
        }

        private static Surface[] BlockShell(GameScene scene)
        {
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            // Across the fires. No panels cross the burning ruins or alley
            // leading to the collectible on the opposite side of the street.
            BlockHouse(scene,pieces,5.8813f,-2.445f,8.55f,10.72f,-.95f,-2.72f,7.68f,11.46f,3.73f,7.15f,0);
            BlockHouse(scene,pieces,8.5442f,.827f,24.86f,20.06f,-.69f,.81f,24.23f,20.22f,5.31f,9.04f,0);
            BlockHouse(scene,pieces,-24.3973f,25.08f,2.22f,10.26f,-.04f,25.41f,1.40f,9.98f,4.49f,7.59f,.93f);
            BlockHouse(scene,pieces,10.1875f,30.52f,19.51f,10.72f,-.08f,30.62f,18.95f,11.80f,4.18f,7.16f,0);
            BlockHouse(scene,pieces,10.1781f,43.15f,19.49f,10.78f,-.08f,43.25f,18.94f,11.73f,4.18f,7.16f,0);
            // The original broken roofs and their own charred sides remain.
            BlockHouse(scene,pieces,9.3046f,73.50f,18.77f,12.05f,-.02f,73.54f,18.17f,12.28f,5.40f,8.78f,0);
            BlockHouse(scene,pieces,8.9596f,93.39f,17.25f,21.65f,-.18f,93.39f,16.64f,23.0f,4.49f,7.71f,0);
            EndStreet(scene,pieces);
            return pieces.ToArray();
        }

        // bf_s4BF. Keep the two scripted approaches open. The ten capitals,
        // back gable and floor edges survive the original overhead cutaway.
        private sealed class WarlordHall
        {
            private readonly GameScene scene;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();
            internal WarlordHall(GameScene scene) { this.scene = scene; }

            private void Add(int node, int first, int count, Matrix transform,
                Vector3 center, Vector3 half)
            {
                half += new Vector3(.045f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[node],
                    new int[]{first,count},transform,new BoundingBox(center-half,center+half),true));
            }

            // stonetile00, the same material as the inner face of the gate.
            // Two untinted triangles immediately in front of the wooden floor.
            private void Tile(Vector3 p, Vector3 u, Vector3 v, bool roof, bool reverse)
            {
                Matrix fit = Matrix.Identity;
                fit.Right = u / 11.17101f;
                fit.Backward = ((reverse ? -v : v) + fit.Right*.01030f) / 2.94622f;
                Vector3 normal = Vector3.Normalize(Vector3.Cross(v,u));
                fit.Up = (normal.Y > 0) == roof ? -normal : normal;
                fit.Translation = reverse ? p+v : p;
                Vector3 half = Vector3.Max(u,-u)*.5f + Vector3.Max(v,-v)*.5f;
                Add(1,60,2,Matrix.CreateTranslation(10.97677f,0,23.31920f)*fit,
                    p+(u+v)*.5f,half);
            }

            // wall_cracked01 beside the throne gate. Keep its slight UV skew,
            // mirror adjacent bays and give each copy an inward normal.
            private void Stone(Vector3 p, Vector3 length, Vector3 rise, Vector3 normal,
                bool flip, bool invert, bool half)
            {
                Matrix fit = Matrix.Identity;
                fit.Up = (invert ? -rise : rise) / 5.87151f;
                fit.Right = ((flip ? -length : length)-fit.Up*.00210f) / 9.49730f;
                fit.Backward = normal;
                fit.Translation = p + (flip ? length : Vector3.Zero) + (invert ? rise : Vector3.Zero);
                Vector3 extent = Vector3.Max(length,-length)*.5f + Vector3.Max(rise,-rise)*.5f;
                Add(23,18,half ? 1 : 2,Matrix.CreateTranslation(-2.17879f,-.68708f,51.15479f)*fit,
                    p+(length+rise)*.5f,extent);
            }

            private void Bays(float x, float z, float endX, float endZ,
                float bottom, float top, int across, int high)
            {
                Vector3 side = new Vector3(endX-x,0,endZ-z);
                Vector3 edge = Vector3.Normalize(side)*.006f;
                Vector3 along = (side+edge*2) / across;
                Vector3 up = new Vector3(0,(top-bottom)/high,0);
                Vector3 normal = Vector3.Normalize(Vector3.Cross(up,along));
                for (int i=0; i<across; ++i)
                    for (int j=0; j<high; ++j)
                        Stone(new Vector3(x,bottom,z)-edge+along*i+up*j,along,up,normal,
                            (i&1)!=0,(j&1)!=0,false);
            }

            private void Shoulder(float x, float z, float endX, float endZ)
            {
                Vector3 along = new Vector3(endX-x,0,endZ-z);
                Vector3 normal = Vector3.Normalize(Vector3.Cross(Vector3.Up,along));
                if (normal.Z < 0) normal = -normal;
                Stone(new Vector3(x,12.925f,z),along,new Vector3(0,-6.415f,0),normal,
                    false,false,true);
            }

            internal Surface[] Build()
            {
                // Node 23 has a 2.38 m ridge at Y=14.77, falling to 12.94
                // at X=+/-11.81. Continue its pitch over the two rows of
                // columns (highest outer capital at Y=11.59).
                const float rear = -51.23f, far = 43.62f, bay = (far-rear)/22;
                for (int i=0; i<22; ++i)
                {
                    float z = rear+bay*i;
                    Vector3 run = new Vector3(0,0,bay);
                    bool flip = (i&1)!=0;
                    Tile(new Vector3(-1.19f,14.70f,z),new Vector3(-16.8f,-2.90f,0),run,true,flip);
                    Tile(new Vector3(1.19f,14.70f,z),new Vector3(16.8f,-2.90f,0),run,true,flip);
                    if (!flip) Tile(new Vector3(-1.20f,14.70f,z),run*2,new Vector3(2.40f,0,0),true,false);
                }
                // Restore just the missing upper triangle at each chamfer.
                Shoulder(-12.51893f,-28.35331f,-17.57020f,-23.31805f);
                Shoulder(12.49107f,-28.25435f,16.91847f,-23.37428f);
                Bays(-17.57020f,-23.31805f,-17.62679f,5.996f,6.50f,12.25f,3,1);
                Bays(16.95274f,5.996f,16.91847f,-23.37428f,6.50f,12.25f,3,1);

                // The bases at the change in width stop up to 13 mm above
                // the floor. Turn down their own bottom faces behind the lip.
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[4],
                    new int[]{4,4,26,2,30,2},Matrix.CreateScale(1.0001f,-.05f,1) *
                    Matrix.CreateTranslation(0,.019f,0),new BoundingBox(
                    new Vector3(-17.4f,-.04f,-44.1f),new Vector3(16.75f,.04f,-23.25f)),true));

                // Follow the floor of node 1. The king continues past the
                // navmesh and original floor to Z=41.2875 during the cutscene.
                Bays(-17.80f,5.51f,-6.78f,13.18f,-.04f,14f,1,2);
                Bays(-6.80f,13.12f,-6.80f,43.57f,-.04f,14f,3,2);
                Bays(-6.84f,43.52f,6.84f,43.52f,-.04f,14.82f,1,2);
                Bays(6.80f,43.57f,6.80f,13.12f,-.04f,14f,3,2);
                Bays(6.78f,13.18f,16.97f,5.59f,-.04f,14f,1,2);
                for (int i=0; i<3; ++i)
                    Tile(new Vector3(-6.85f,-.009f,32.72f+i*3.65f),
                        new Vector3(13.70f,0,0),new Vector3(0,0,3.65f),false,(i&1)!=0);

                // move_end is at Z=-59.2102. Reflect the original pitched
                // tunnel and continue it once more beyond the -59.68 nav edge.
                for (int i=0; i<2; ++i)
                {
                    Matrix m = i==0 ? Matrix.CreateScale(1,1,-1) *
                        Matrix.CreateTranslation(0,0,-110.26948f) :
                        Matrix.CreateTranslation(0,0,-8.70324f);
                    Add(2,14,8,m,new Vector3(.12f,4.46f,-57.31055f-4.35162f*i),
                        new Vector3(1.79f,3.78f,2.18f));
                }
                Tile(new Vector3(-1.72f,1.067f,-63.84f),new Vector3(0,0,8.48f),
                    new Vector3(3.67f,0,0),false,false);
                Bays(1.95f,-63.76f,-1.72f,-63.76f,.65f,8.30f,1,1);
                return pieces.ToArray();
            }
        }

        // bf_s3. The original rear face and soffit sample black texels, and
        // both tapering skirts end before the corner. Line the same passage
        // with two intact panels of the fort's own superstructure (node 17).
        private sealed class StrongholdPassage
        {
            private readonly GameScene scene;
            private readonly System.Collections.Generic.List<Surface> pieces =
                new System.Collections.Generic.List<Surface>();
            private readonly BoundingBox bounds = new BoundingBox(
                new Vector3(18f,.35f,-171f),new Vector3(30f,14.4f,-151f));
            internal StrongholdPassage(GameScene scene) { this.scene = scene; }

            private void Panel(Vector3 corner, Vector3 u, Vector3 v, bool inset)
            {
                Vector3 origin = inset ? new Vector3(21.611385f,19.054539f,-150.839081f)
                                       : new Vector3(28.774650f,19.054539f,-151.526978f);
                Matrix fit = Matrix.Identity;
                fit.Right = u / (inset ? 3.598110f : 2.160330f);
                fit.Up = v / 7.206529f;
                fit.Backward = Vector3.Normalize(Vector3.Cross(u,v));
                fit.Translation = corner;
                Matrix placement = Matrix.CreateTranslation(-origin) *
                    Matrix.CreateRotationY(-.095739f) * fit;
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[17],
                    inset ? new int[]{4942,1,6872,1} : new int[]{6870,2},
                    placement,bounds,true));
            }

            internal Surface[] Build()
            {
                // The lifting portcullis sweeps Z=-150.939..-149.034.
                // Match the narrow end of the splayed jambs behind it.
                Vector3 left = new Vector3(21.735f,.49f,-151.24f);
                Vector3 right = new Vector3(28.418f,.49f,-151.24f);
                Vector3 farLeft = new Vector3(19.928f,.49f,-167.28f);
                Vector3 farRight = new Vector3(27.217f,.49f,-167.78f);
                Vector3 rise = Vector3.Up * 13.79f;
                for (int i=0; i<4; ++i)
                {
                    Vector3 a = (farLeft-left)*.25f, b = (right-farRight)*.25f;
                    Panel(left+a*i,a,rise,false);
                    Panel(farRight+b*i,b,rise,false);
                }
                // Span the ceiling right up to the walls, with the original
                // front arch still visible between the lift and the lining.
                for (int i=0; i<3; ++i)
                    Panel(new Vector3(19.79f+2.52f*i,14.182f,-167.84f),
                        new Vector3(2.52f,0,0),new Vector3(1.38f,0,16.60f),false);

                // Stay at the native rear plane, behind the two active NPC
                // spawns. Two bays and a horizontal seam across the panels.
                Vector3 back = new Vector3(19.86f,.49f,-167.181f);
                Vector3 across = new Vector3(7.46f,0,-.5015f);
                for (int i=0; i<2; ++i)
                    for (int j=0; j<2; ++j)
                        Panel(back+across*(i*.5f)+rise*(j*.5f),across*.5f,rise*.5f,true);
                Panel(back+new Vector3(0,7.19f,.011f),Vector3.Down*.57f,across,false);
                Panel(back+across*.47f+new Vector3(0,0,.022f),across*.06f,rise,false);

                // Continue the approach's two-material dirt strip instead of
                // the nearly black floor. Keep the native vertex blend.
                Matrix road = Matrix.Identity;
                road.Right = new Vector3(1.45f,0,.445f);
                road.Backward = new Vector3(.26f,0,2.85f);
                road.Translation = new Vector3(25.05f,.012f,-151.95f);
                pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[1],
                    new int[]{156,4,172,4},Matrix.CreateTranslation(-25f,0,146.5f)*road,bounds,true));
                return pieces.ToArray();
            }
        }

        // havindr_s6 uses the same houses as the riverside market with
        // different index ranges. Node 9 retains a complete far gable.
        private static void SiegeEnd(GameScene scene, System.Collections.Generic.List<Surface> pieces,
            float yaw, float x, float y, float z, float extra, bool keepRails)
        {
            Matrix source = Matrix.CreateRotationY(MathHelper.ToRadians(-35.3351f)) *
                Matrix.CreateTranslation(-83.35678f,-2.05288f,-14.79108f);
            Matrix place = Matrix.CreateRotationY(MathHelper.ToRadians(yaw)) *
                Matrix.CreateTranslation(x,y,z);
            Vector3 p = Vector3.Transform(new Vector3(0,4,-6.12f-extra),place);
            Vector3 half = new Vector3(4.65f,7.35f,4.0f);
            // Keep the existing corner posts, roof, snow and crest ornaments.
            int[] face = keepRails
                ? new int[]{2329,8,2144,18,2168,12,1789,42,1841,42,1894,42,1946,42}
                : new int[]{2329,8,2144,18,2168,12,2467,12,2481,4,2577,4,
                    1789,42,1841,42,1894,42,1946,42};
            pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[9],face,
                source * Matrix.CreateScale(1,1,-1) * Matrix.CreateTranslation(0,0,-extra) *
                place,new BoundingBox(p-half,p+half),true));
        }

        // Mirror the original three bays of node 22. At the two T junctions
        // omit the middle bay or use it alone as a short return.
        private static void SiegeSide(GameScene scene, System.Collections.Generic.List<Surface> pieces,
            float yaw, float x, float y, float z, float shift, float turn, float rise, bool wings)
        {
            BiTreeRootNode timber = (BiTreeRootNode)scene.Model.Trees[22];
            Matrix source = Matrix.CreateRotationY(MathHelper.ToRadians(-33.7001f)) *
                Matrix.CreateTranslation(-95.94150f,-1.62268f,-8.72424f);
            Matrix place = Matrix.CreateRotationY(MathHelper.ToRadians(turn)) *
                // The two overhanging beams meet at the corner. Step the short
                // return down 16 mm to keep their horizontal faces distinct.
                Matrix.CreateTranslation(turn==0 ? shift : 0,turn!=0 && rise>0 ? -.016f : 0,
                    turn==0 ? 0 : shift) * Matrix.CreateRotationY(MathHelper.ToRadians(yaw)) *
                Matrix.CreateTranslation(x,y,z);
            Vector3 p = Vector3.Transform(new Vector3(0,1.90f,-3.65f),place);
            bool corner = turn != 0;
            Vector3 half = corner ? new Vector3(2.6f,5.1f,2.6f) : new Vector3(6.6f,5.1f,5.2f);
            BoundingBox box = new BoundingBox(p-half,p+half);
            int[] ground = corner ? new int[]{2905,4}
                : wings ? new int[]{2899,4,2909,4,2933,6,3011,6}
                : new int[]{2899,4,2905,8,2933,6,2981,6,3011,6,3119,126};
            pieces.Add(new Surface(timber,ground,source * Matrix.CreateScale(1.005f,1,-1) *
                place,box,true));
            if (rise==0) return;
            int[] high = corner ? new int[]{2903,2,2975,6,2987,12}
                : wings ? new int[]{2897,2,2913,2,2927,6,2939,12,2999,12}
                : new int[]{2897,2,2903,2,2913,2,2927,6,2939,12,2975,6,2987,24};
            pieces.Add(new Surface(timber,high,source * Matrix.CreateTranslation(.02f,-3,0) *
                Matrix.CreateScale(1.006f,rise/3,-1) * Matrix.CreateTranslation(0,2.994f,0) *
                place,box,true));
            // Return the underside of the overhanging floor to the stone base.
            int[] soffit = corner ? new int[]{2977,2} : wings ? new int[]{2929,2,3007,2}
                : new int[]{2929,2,2977,2,3007,2};
            pieces.Add(new Surface(timber,soffit,source * Matrix.CreateTranslation(.02f,-3,-4.11f) *
                Matrix.CreateScale(1.01f,1,-2.62f) * Matrix.CreateTranslation(0,2.987f,-4.07f) *
                place,box,true));
        }

        private static Surface[] SiegeShell(GameScene scene)
        {
            System.Collections.Generic.List<Surface> pieces = new System.Collections.Generic.List<Surface>();
            SiegeEnd(scene,pieces,33.1974f,68.04412f,1.69188f,-29.40640f,0,false);
            SiegeEnd(scene,pieces,35.3162f,58.40478f,1.68832f,-17.10528f,4,false);
            SiegeEnd(scene,pieces,33.0478f,91.04631f,1.50610f,-65.17254f,4,false);
            SiegeEnd(scene,pieces,36.5789f,111.14102f,1.77866f,-75.51772f,0,false);
            SiegeEnd(scene,pieces,32.6185f,157.75956f,1.89202f,-97.40063f,0,true);
            SiegeSide(scene,pieces,37.0518f,32.66487f,1.69074f,-6.74103f,0,0,3.7f,false);
            SiegeSide(scene,pieces,33.7001f,84.65944f,1.62268f,-45.97459f,0,0,3.1f,false);
            SiegeSide(scene,pieces,33.0283f,89.03471f,1.50610f,-69.40648f,0,0,3.7f,true);
            SiegeSide(scene,pieces,36.5271f,115.23759f,1.77866f,-77.79148f,4,0,3.7f,false);
            SiegeSide(scene,pieces,33.0478f,91.04631f,1.50610f,-65.17254f,-8,-90,0,false);
            SiegeSide(scene,pieces,36.5789f,111.14102f,1.77866f,-75.51772f,-4,-90,3.7f,false);
            return pieces.ToArray();
        }

        // Project a continuous strip of this mine's cliff, retaining the lateral
        // relief, UVs and stone blend from the original render buffers. The X
        // coordinate is the residual from the local wall plane. Y and Z cover
        // the measured unbroken part of the strip, normalized to [-1,1].
        private sealed class MineBand
        {
            private readonly BiTreeRootNode cliff;
            private readonly int[] spans;
            private readonly Matrix local;
            private readonly Vector3 extent;
            internal readonly System.Collections.Generic.List<Surface> Pieces =
                new System.Collections.Generic.List<Surface>();

            internal MineBand(GameScene scene, int tree, int[] ranges, Vector3 radius,
                float slopeY, float slopeZ, float offset, float y, float halfY, float z, float halfZ)
            {
                cliff = (BiTreeRootNode)scene.Model.Trees[tree];
                spans = ranges;
                extent = radius;
                local = new Matrix(1,0,0,0,
                    -slopeY,1 / halfY,0,0,
                    -slopeZ,0,1 / halfZ,0,
                    -offset,-y / halfY,-z / halfZ,1);
            }

            internal void Place(Vector3 center, Vector3 across, Vector3 relief, Vector3 along)
            {
                Matrix place = new Matrix(
                    relief.X,relief.Y,relief.Z,0,
                    across.X,across.Y,across.Z,0,
                    along.X,along.Y,along.Z,0,
                    center.X,center.Y,center.Z,1);
                Vector3 pad = Vector3.Max(relief,-relief) * extent.X +
                    Vector3.Max(across,-across) * extent.Y +
                    Vector3.Max(along,-along) * extent.Z + new Vector3(.05f);
                Pieces.Add(new Surface(cliff,spans,local * place,
                    new BoundingBox(center-pad,center+pad)).WithoutVertexTint());
            }
        }

        private static Surface[] RailDrift(GameScene scene)
        {
            MineBand rock = new MineBand(scene,18,new int[]{2821,15,2877,32,2937,32,2981,14},
                new Vector3(1.97f,1.08f,1.27f),-0.009f,-0.269f,-16.932f,11,9.3f,-44.5f,18.3f);
            // Approach above the rail track, following the bend.
            rock.Place(new Vector3(-5,13,-37),new Vector3(11,2.4f,0),
                new Vector3(0,1,0),new Vector3(-8,0.1f,46));
            rock.Place(new Vector3(14,13,-37),new Vector3(-12,2.8f,0),
                new Vector3(0,0.95f,0),new Vector3(-8,0.1f,46));
            // The transverse passage at the blocked track.
            rock.Place(new Vector3(32,13.8f,-80),new Vector3(0,-2.7f,21),
                new Vector3(0,1.1f,0),new Vector3(29,0,4));
            // Join both sides above the crane and the secret ledge.
            rock.Place(new Vector3(55,14.4f,-113),new Vector3(14,2.5f,0),
                new Vector3(0,-1.05f,0),new Vector3(-5,0,39));
            rock.Place(new Vector3(80,14.2f,-113),new Vector3(-14,2.7f,0),
                new Vector3(0,1.12f,0),new Vector3(-5,0,39));
            // Leave the door and exit area clear.
            rock.Place(new Vector3(55,13.2f,-157),new Vector3(11,1.2f,0),
                new Vector3(0,1.05f,0),new Vector3(5,0,22));
            // Turn back past the two ends of the tracks.
            rock.Place(new Vector3(0,9,8),new Vector3(0,12,0),
                new Vector3(0,0,1.1f),new Vector3(26,0,1.25f));
            rock.Place(new Vector3(-15,7,5),new Vector3(0,11,0),
                new Vector3(0.72f,0,0),new Vector3(-1,0,9));
            rock.Place(new Vector3(15,7,5),new Vector3(0,11,0),
                new Vector3(-0.72f,0,0),new Vector3(1,0,9));
            rock.Place(new Vector3(52,9,-174),new Vector3(0,12,0),
                new Vector3(0,0,-1.5f),new Vector3(12,0,-2.6f));
            // The floor stops just beyond start2 and start3. Fold it back
            // below its final edge to meet the recessed rock behind the party.
            rock.Pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[17],new int[]{0,72},
                Matrix.CreateScale(1.73f,.06f,-.73f) * Matrix.CreateTranslation(0,-.416f,1.42f),
                new BoundingBox(new Vector3(-19.4f,-0.5f,-0.5f),new Vector3(19.1f,-0.4f,18.4f)),true));
            return rock.Pieces.ToArray();
        }

        private static Surface[] PlatformShaft(GameScene scene)
        {
            MineBand rock = new MineBand(scene,4,new int[]{5539,6,6068,101,6187,33,6565,5,6572,2,6649,22},
                new Vector3(1.78f,1.88f,1.49f),0.018f,0.003f,18.074f,6.8f,6,-12.5f,20.2f);
            // The western ledge still has its UVs beyond the last walkable
            // strip, but tree 155 has no diffuse map. Continue the materials
            // from the two rocks that share its seams. A 6 mm offset keeps
            // the copy ahead of the black floor and its vertical return.
            BiTreeRootNode ledge = (BiTreeRootNode)scene.Model.Trees[155];
            if (ledge.Visible && ledge.VertexStride == 60)
            {
                Matrix offset = Matrix.CreateTranslation(.006f,.006f,0);
                rock.Pieces.Add(new Surface(ledge,(BiTreeRootNode)scene.Model.Trees[2],new int[]{0,2},
                    offset,new BoundingBox(new Vector3(-91.5f,2.2f,13.6f),new Vector3(-62.8f,2.5f,37))));
                rock.Pieces.Add(new Surface(ledge,(BiTreeRootNode)scene.Model.Trees[5],new int[]{2,24},
                    offset,new BoundingBox(new Vector3(-122.7f,-17.8f,-45.3f),new Vector3(-62.8f,14.7f,37.3f))));
            }
            // Run the two rails into the existing inclined rock. The last
            // bay's rail section and sleeper spacing differ by 3.8 cm.
            BiTreeRootNode rail = (BiTreeRootNode)scene.Model.Trees[72];
            BoundingBox tail = new BoundingBox(new Vector3(15.8f,-.1f,5.1f),new Vector3(20.3f,.3f,17.1f));
            rock.Pieces.Add(new Surface(rail,new int[]{372,48},
                Matrix.CreateTranslation(1.60707f,0,6.15715f),tail,true).WithoutVertexTint());
            rock.Pieces.Add(new Surface(rail,new int[]{372,60},
                Matrix.CreateTranslation(2.89170f,0,11.07898f),tail,true).WithoutVertexTint());
            for (int i=1; i<=3; ++i)
            {
                int[] ties = i<3 ? new int[]{1362,124,1606,16} : new int[]{1362,62,1606,8};
                rock.Pieces.Add(new Surface(rail,ties,
                    Matrix.CreateTranslation(1.28286f*i,0,4.88407f*i),tail,true).WithoutVertexTint());
            }
            // Continue the back wall behind the entrance and the secret alcove.
            rock.Place(new Vector3(-37,-3,27),new Vector3(0,22,0),
                new Vector3(0,0,1.85f),new Vector3(66,0,-4));
            rock.Place(new Vector3(27,2,23),new Vector3(0,16,0),
                new Vector3(1,0,0),new Vector3(3,0,12));
            // Close the far break beyond the falling platform.
            rock.Place(new Vector3(-101,1,-29),new Vector3(0,16,0),
                new Vector3(1.6f,0,0),new Vector3(-1,0,64));
            // A rear face past the far exit.
            rock.Place(new Vector3(15,6,-105),new Vector3(0,15,0),
                new Vector3(0,0,-1.1f),new Vector3(22,0,4));
            // Vault across the outer ledges, keeping the shaft below open.
            rock.Place(new Vector3(-84,13,-39),new Vector3(21,5,0),
                new Vector3(0,1.15f,0),new Vector3(2,0,70));
            rock.Place(new Vector3(-41,19,-39),new Vector3(-26,-1.5f,0),
                new Vector3(0,1.5f,0),new Vector3(2,0,70));
            rock.Place(new Vector3(5,16,-39),new Vector3(-24,4,0),
                new Vector3(0,-1.1f,0),new Vector3(2,0,70));
            return rock.Pieces.ToArray();
        }

        private static Surface[] BridgeCavern(GameScene scene)
        {
            MineBand rock = new MineBand(scene,17,new int[]{378,28,432,24,492,12,1053,2,1114,3},
                new Vector3(4.45f,1.74f,1.24f),0.74f,-0.08f,34.63f,9.25f,5.08f,-88.5f,18.25f);
            // Approach to the water. Stay above the side tunnels.
            rock.Place(new Vector3(-10,14.4f,-29),new Vector3(23,3.8f,0),
                new Vector3(0,0.45f,0),new Vector3(-12,-1.4f,45));
            rock.Place(new Vector3(28,14.4f,-29),new Vector3(-19,3.8f,0),
                new Vector3(0,-0.55f,0),new Vector3(-12,-1.4f,45));
            // The high span above the drawbridge and lock.
            rock.Place(new Vector3(-6,15.8f,-89),new Vector3(26,4.4f,0),
                new Vector3(0,0.53f,0),new Vector3(-3,0,49));
            rock.Place(new Vector3(41,15.8f,-89),new Vector3(-25,4.4f,0),
                new Vector3(0,-0.55f,0),new Vector3(-3,0,49));
            // Rise past the far gate.
            rock.Place(new Vector3(31,15.3f,-146),new Vector3(14,2.2f,0),
                new Vector3(0,0.37f,0),new Vector3(-6,0,28));
            rock.Place(new Vector3(54,15.6f,-146),new Vector3(-14,2.6f,0),
                new Vector3(0,-0.35f,0),new Vector3(-6,0,28));
            // Recessed return over the southern mine mouth.
            rock.Place(new Vector3(1,15,16),new Vector3(0,8,0),
                new Vector3(0,0,0.4f),new Vector3(24,0,2));
            // Recess over the far arc, clear of the door animation.
            rock.Place(new Vector3(7,16,-131),new Vector3(0,7,0),
                new Vector3(0,0,-0.55f),new Vector3(24,0,-7));
            return rock.Pieces.ToArray();
        }

        private static Surface[] CultChamber(GameScene scene)
        {
            MineBand rock = new MineBand(scene,31,new int[]{3538,10,3605,18,3924,11,4156,8,4426,26,4874,11,4887,8},
                new Vector3(4.32f,1.33f,2.31f),-0.15f,-0.28f,-7,4.1f,8.8f,31.05f,4.45f);
            // The high crown meets the native stalactites.
            rock.Place(new Vector3(0,27,-2),new Vector3(24,0,0),
                new Vector3(0,1.1f,0),new Vector3(0,-0.8f,17));
            // Fold the rock behind the seated spectators.
            rock.Place(new Vector3(-27,18,-1),new Vector3(0,0,31),
                new Vector3(0,-0.9f,0),new Vector3(-11,-9,0));
            rock.Place(new Vector3(29,18,0),new Vector3(0,0,-31),
                new Vector3(0,-0.9f,0),new Vector3(13,-9,0));
            rock.Place(new Vector3(-3,18.75f,24),new Vector3(36,-0.8f,0),
                new Vector3(0,-0.8f,0),new Vector3(0,-9,11));
            rock.Place(new Vector3(3,20.8f,-22),new Vector3(-35,-0.3f,0),
                new Vector3(0,-0.72f,0),new Vector3(0,-7.8f,-11));
            // Turn past the ends of the staircases.
            rock.Place(new Vector3(-12,-1,38),new Vector3(0,19,4),
                new Vector3(0,0,0.6f),new Vector3(19,0,8));
            rock.Place(new Vector3(15,5,-45),new Vector3(0,15,0),
                new Vector3(0,0,-1),new Vector3(-23,0,-6));
            return rock.Pieces.ToArray();
        }

        // The Thunders book and ambush spawns sit behind the original
        // short lip. The collision cave is six metres deeper. Continue
        // its arch inside the mountain, keeping the native lip intact.
        private static Surface[] AmbushAlcove(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[5];
            Matrix axis = Matrix.CreateRotationY(-.57595865f);
            Matrix into = Matrix.CreateTranslation(22,0,-9) * axis;
            Matrix back = Matrix.Transpose(axis) * Matrix.CreateTranslation(-22,0,9);
            return new Surface[] {
                // Extend the arched mouth into the physical alcove.
                new Surface(cliff,new int[]{966,42},
                    into * Matrix.CreateScale(new Vector3(3.35f,2.46f,4.61f)) *
                    Matrix.CreateTranslation(new Vector3(-1.3f,0.14f,-8.97f)) * back,
                    new BoundingBox(new Vector3(-30.8f,-1.8f,0.6f),new Vector3(-16.5f,5,11.8f))).WithoutVertexTint(),
                // Keep the floor level with the item and ambush collision floor.
                new Surface(cliff,new int[]{966,12},
                    into * Matrix.CreateScale(new Vector3(4.1f,0.28f,4.55f)) *
                    Matrix.CreateTranslation(new Vector3(-1.34f,-0.6f,-8.9f)) * back,
                    new BoundingBox(new Vector3(-31.5f,-0.9f,0),new Vector3(-15.8f,-0.7f,12.2f))).WithoutVertexTint(),
                // Reuse the original rock end behind the ambush.
                new Surface(cliff,new int[]{890,6,909,1},
                    into * Matrix.CreateScale(new Vector3(5.45f,3.8f,0.85f)) *
                    Matrix.CreateTranslation(new Vector3(-0.98f,0.74f,-6.66f)) * back,
                    new BoundingBox(new Vector3(-31.4f,-1.6f,-0.9f),new Vector3(-18.3f,6.7f,7.3f))).WithoutVertexTint()
            };
        }

        // Only the three copies in the hidden Thunders chamber use this
        // buffer. The original cliff's UV island covers just a few texels
        // and its black vertex tint conceals the closed end from above.
        private VertexBuffer alcoveVertices;
        private VertexBuffer stairWall;

        private void PrepareStairWall(GameScene scene)
        {
            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[1];
            VertexBuffer source = wall.VertexBuffer;
            if (wall.VertexStride != 60 || source.SizeInBytes != 1010*60 ||
                source.BufferUsage != BufferUsage.None) return;
            VertexBuffer copy = null;
            try
            {
                float[] vertices = new float[source.SizeInBytes/4];
                source.GetData<float>(vertices);
                if (StairWall.Retile(vertices) != 172) return;
                copy = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                copy.SetData<float>(vertices);
                // Only the two upper stair renderables share this private copy.
                // Leave the original buffer available for other material spans.
                stairWall = copy;
                copy = null;
                surfaces[0].ArchLight(stairWall,1f);
                surfaces[1].ArchLight(stairWall,1f);
            }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            finally { if (copy != null) copy.Dispose(); }
        }

        private static void TileAlcove(float[] vertices)
        {
            // mi_s1 tree 5: 80-byte stride, UV0 at 24, RGBA at 32, UV1 at 48.
            for (int i=0; i<vertices.Length; i+=20)
            {
                vertices[i+6] *= 22f;
                vertices[i+7] *= 22f;
                vertices[i+12] *= 15f;
                vertices[i+13] *= 15f;
                for (int j=8; j<=10; ++j)
                    vertices[i+j] = .72f + .28f * vertices[i+j];
                vertices[i+11] *= .26f;
            }
        }

        private void PrepareAlcove(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[5];
            VertexBuffer source = cliff.VertexBuffer;
            if (cliff.VertexStride == 80 && source.SizeInBytes == 895 * 80 &&
                source.BufferUsage == BufferUsage.None)
            {
                VertexBuffer copy = null;
                try
                {
                    float[] data = new float[source.SizeInBytes / 4];
                    source.GetData<float>(data);
                    float[] lip = (float[])data.Clone();
                    TileAlcove(data);
                    copy = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                    copy.SetData<float>(data);
                    alcoveVertices = copy;
                    copy = null;
                    PrepareOpening(scene,cliff,data,lip);
                }
                catch (InvalidOperationException) { }
                catch (NotSupportedException) { }
                finally { if (copy != null) copy.Dispose(); }
            }
            // Keep the rock arch and back wall. Continue the path material
            // under the book without switching the two wall surfaces to moss.
            RenderDeferredEffect path = ((BiTreeRootNode)scene.Model.Trees[1]).Effect as RenderDeferredEffect;
            for (int i=0; i<surfaces.Length; ++i)
                surfaces[i].AlcoveMaterial(alcoveVertices,i == 1 ? path : null);
            // The pine across the path is below the cliff. From the book
            // only its trunk faces us. Draw the backs of its original leaf
            // cards with their own cutout, leaving bark and other trees alone.
            BiTreeRootNode pine = (BiTreeRootNode)scene.Model.Trees[19];
            if (pine.Visible && pine.Sway == 0)
                alcovePine = new Surface(pine,new int[]{330,4,360,232},Matrix.Identity,
                    new BoundingBox(new Vector3(-17.2f,-4.7f,15.7f),new Vector3(-12,3,20.9f)),true).BackFaces();
        }

        // A seven-triangle cap in the stock cliff hides the space behind
        // the book. Leave the native tree, its buffers and collision alone.
        // The per-channel adapter supplies the open indices and lip tint on this FPS frame.
        private GameScene alcoveOwner;
        private BiTreeRootNode openingRoot;
        private IndexBuffer alcoveOpening;
        private AlcoveDraw[] alcoveDraws;
        private VertexBuffer alcoveRim, alcoveLip;
        private Surface alcoveCollar, alcovePine;

        private void PrepareOpening(GameScene scene, BiTreeRootNode cliff, float[] data, float[] lip)
        {
            IndexBuffer opening = AlcoveDraw.Open(cliff.IndexBuffer);
            if (opening == null) return;
            VertexBuffer lining = null, mouth = null;
            try
            {
                // Refit the same 42 mouth triangles between their original
                // inner edge and the enlarged chamber. Keep both seams exact.
                Matrix axis = Matrix.CreateRotationY(-.57595865f);
                Matrix into = Matrix.CreateTranslation(22,0,-9) * axis;
                Matrix back = Matrix.Transpose(axis) * Matrix.CreateTranslation(-22,0,9);
                for (int i=0; i<data.Length; i+=20)
                {
                    Vector3 p = Vector3.Transform(new Vector3(data[i],data[i+1],data[i+2]),into);
                    // The original mouth fades to zero against the removed cap.
                    // Keep the outside ring intact. Fade warm soil into stone
                    // and moss along the two inside rings of the same mesh.
                    if (p.X> -1.22f && p.X<2.1f && p.Y> -.8f && p.Y<1.9f && p.Z>0 && p.Z<1.4f)
                    {
                        float light = .69f + .055f*p.Z;
                        float soil = MathHelper.Clamp((-p.Y-.25f)*3,0,1) *
                            MathHelper.Clamp((1.85f-p.Z)*.77f,0,1);
                        lip[i+8] = light + .16f*soil;
                        lip[i+9] = light - .085f*soil;
                        lip[i+10] = light - .30f*soil;
                        lip[i+11] *= .40f + .27f*p.Z;
                        // The collar folds down by the book. Tint that strip
                        // as well, or the raw cliff forms a grey line here.
                        data[i+9] *= 1-.27f*soil;
                        data[i+10] *= 1-.51f*soil;
                    }
                    if (p.Z < .7f) continue;
                    Vector3 q = new Vector3(p.X*3.35f-1.3f,p.Y*2.46f+.14f,p.Z*4.61f-8.97f);
                    if (p.Z <= 1.7f)
                    {
                        q = Vector3.Lerp(p,q,.5f);
                        q.Z = .34f + .5f*(p.Z-1);
                    }
                    q = Vector3.Transform(q,back);
                    data[i] = q.X; data[i+1] = q.Y; data[i+2] = q.Z;
                }
                mouth = new VertexBuffer(cliff.VertexBuffer.GraphicsDevice,lip.Length*4,BufferUsage.None);
                mouth.SetData<float>(lip);
                lining = new VertexBuffer(cliff.VertexBuffer.GraphicsDevice,data.Length*4,BufferUsage.None);
                lining.SetData<float>(data);
                alcoveCollar = new Surface(cliff,new int[]{966,42},Matrix.Identity,
                    new BoundingBox(new Vector3(-26.1f,-1.8f,6.3f),new Vector3(-16.5f,5,11.8f)));
                alcoveCollar.AlcoveMaterial(lining,null);
                alcoveOwner = scene;
                alcoveDraws = new AlcoveDraw[3];
                alcoveLip = mouth;
                mouth = null;
                alcoveRim = lining;
                openingRoot = cliff;
                alcoveOpening = opening;
                lining = null;
                opening = null;
            }
            finally
            {
                if (mouth != null) mouth.Dispose();
                if (lining != null) lining.Dispose();
                if (opening != null) opening.Dispose();
            }
        }

        // The script walks the party through the rear wall for one second
        // during the transition to mi_s2. Keep the entrance untouched and
        // continue its own three strips to the end of the collision tunnel.
        private TunnelPart[] mineTint;
        private TunnelPart[] tunnel;
        private bool tunnelVisible;
        private sealed class TunnelPart
        {
            private static readonly Vector3 Door = new Vector3(51.5095f,0,-275.1161f);
            private static readonly Matrix Axis = Matrix.CreateRotationY(MathHelper.ToRadians(8.36f));
            internal readonly AlcoveDraw[] Draws = new AlcoveDraw[3];
            internal BiTreeRootNode Root;
            internal Surface Lining;
            internal IndexBuffer Mask;
            private VertexBuffer vertices;

            // The overhead view fades the mine entrances to pure black
            // inside walkable areas. Lift only their baked RGB, leaving each
            // native light, UV, texture blend, index and shadow caster intact.
            internal VertexBuffer Tint { get { return Mask == null ? vertices : null; } }

            // nh_s2, tree 9. Eleven doors and 21 windows still have their
            // original stone UVs. The back corners and the matching seams
            // of the reveals share the only zero-RGB positions on this mesh.
            internal static int TintNiches(float[] data)
            {
                if (data == null || data.Length != 3194*20) return 0;
                int changed = 0;
                for (int i=0; i<data.Length; i+=20)
                {
                    if (data[i+8] != 0f || data[i+9] != 0f || data[i+10] != 0f) continue;
                    // Even with the lanterns, the rear stone only receives
                    // dim spill light. Avoid multiplying that down to black.
                    float shade = .94f - .080f * data[i+1];
                    if (!(shade > .68f && shade < .96f) || data[i+11] != 0f) return 0;
                    data[i+8] = data[i+9] = data[i+10] = shade;
                    ++changed;
                }
                return changed;
            }

            internal bool PrepareNiches(GameScene scene)
            {
                Root = (BiTreeRootNode)scene.Model.Trees[9];
                VertexBuffer source = Root.VertexBuffer;
                if (Root.VertexStride != 80 || source.SizeInBytes != 3194*80 ||
                    source.BufferUsage != BufferUsage.None) return false;
                float[] data = new float[3194*20];
                source.GetData<float>(data);
                if (TintNiches(data) != 362) return false;
                vertices = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                vertices.SetData<float>(data);
                return true;
            }

            // The twenty arch faces have private vertices. Keep the fully lit
            // door edge and the layer weights. Only lift the far rim from zero.
            internal bool PrepareArch(GameScene scene)
            {
                Root = (BiTreeRootNode)scene.Model.Trees[6];
                VertexBuffer source = Root.VertexBuffer;
                if (Root.VertexStride != 80 || source.SizeInBytes != 2002*80 ||
                    source.BufferUsage != BufferUsage.None) return false;
                float[] data = new float[2002*20];
                source.GetData<float>(data);
                for (int i=666; i<=1758; ++i)
                {
                    if (i>693 && i<1745) continue;
                    int c = i*20+8;
                    if (data[c]==0) data[c] = data[c+1] = data[c+2] = ArchFade;
                }
                vertices = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                vertices.SetData<float>(data);
                return true;
            }

            internal bool PrepareTint(GameScene scene, int tree, int count)
            {
                Root = (BiTreeRootNode)scene.Model.Trees[tree];
                VertexBuffer source = Root.VertexBuffer;
                if (Root.VertexStride != 60 || source.SizeInBytes != count*60 ||
                    source.BufferUsage != BufferUsage.None) return false;
                float[] data = new float[count*15];
                source.GetData<float>(data);
                for (int i=0; i<data.Length; i+=15)
                {
                    float x=data[i], y=data[i+1], z=data[i+2];
                    float floor;
                    if (tree == 22)
                    {
                        // md_s3, hollow log at the forest exit. Only the cut
                        // rim and two inner spans have baked black vertex tint.
                        // Leave the bark outside and the secret path untouched.
                        int v = i/15;
                        if (v < 44 || (v >= 146 && v < 190) || v >= 254) continue;
                        float depth = Math.Max(0f,.396f*(x-104.5f)-.918f*(z+29.3f));
                        float daylight = .565f+.028f*MathHelper.Clamp(y,0f,5f)-.044f*depth;
                        floor = Math.Max(.105f,daylight)+.26f*data[i+8];
                    }
                    else if (tree == 18)
                    {
                        // mi_s2, behind the timber gate. Keep a deep gradient.
                        if (x<46 || x>64 || y<.7f || y>12 || z> -141 || z< -168) continue;
                        floor = .64f + .014f*(z+141);
                    }
                    else if (tree == 114)
                    {
                        // sw_s5. The marble path, ramp and landing have their
                        // own mesh. Preserve its bright threshold and let the
                        // floor darken over the full length of the passage.
                        floor = .85f + .036f * (z + 90.796f);
                    }
                    else if (tree == 2 || tree == 5)
                    {
                        // mi_s3: the west cliff and secret ledge beyond the
                        // falling scaffold fade to zero in the overhead view.
                        // Keep the recessed niche and the drop much darker.
                        if (y< -11) continue;
                        float recess = MathHelper.Clamp((-x-75)*.011f,0,.22f);
                        floor = .565f - recess - .012f*Math.Max(0,y-8);
                        if (x< -75 && z> -6 && z<0 && y<4) floor *= .58f;
                        floor *= MathHelper.Clamp((y+11)/8,0,1);
                    }
                    else if (tree == 4 && x< -92 && z> -69 && z< -65 && y>18)
                    {
                        // High corner of the adjacent wall. Keep its foot black.
                        floor = .58f;
                    }
                    else if (tree == 4 && x> -11 && x<10 && z< -91 && y> -4)
                    {
                        // Recess behind the upper path, before the final bend.
                        floor = .49f;
                    }
                    else if (x>9 && x<20 && y> -2 && y<18 && z>1.8f && z<19)
                    {
                        // mi_s3, the rails and the lip above the open shaft.
                        floor = .78f - .021f*(z-3) + .13f*Math.Min(0,y);
                    }
                    else if (x>12 && x<23.5f && y>3.8f && y<15 && z< -80 && z> -91)
                    {
                        // The opposite passage is visible beneath the lamp.
                        floor = .58f + .027f*(z+80);
                    }
                    else continue;
                    for (int j=i+8; j<=i+10; ++j) data[j] = Math.Max(data[j],floor);
                }
                vertices = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                vertices.SetData<float>(data);
                return true;
            }

            internal static bool Inside(Vector3 eye)
            {
                Vector3 p = Vector3.Transform(eye-Door,Axis);
                return p.Z < -.55f && p.Z > -9 && Math.Abs(p.X)<4.5f && p.Y>-.4f && p.Y<10;
            }

            internal bool Prepare(CastleDungeon owner, GameScene scene, int tree,
                int vertexCount, int faceCount, int[] spans)
            {
                Root = (BiTreeRootNode)scene.Model.Trees[tree];
                VertexBuffer source = Root.VertexBuffer;
                int stride = Root.VertexStride;
                if (stride != (tree==89 ? 60 : 80) || source.BufferUsage != BufferUsage.None ||
                    source.SizeInBytes != vertexCount*stride) return false;
                Mask = AlcoveDraw.Open(Root.IndexBuffer,faceCount,spans);
                if (Mask == null) return false;
                float[] data = new float[source.SizeInBytes/4];
                source.GetData<float>(data);
                Matrix back = Matrix.Transpose(Axis);
                for (int i=0; i<data.Length; i+=stride/4)
                {
                    Vector3 p = Vector3.Transform(new Vector3(data[i],data[i+1],data[i+2])-Door,Axis);
                    if (p.Z >= -.48f || p.Z <= -6 || Math.Abs(p.X)>4.5f || p.Y>=10) continue;
                    // Stretch only the last bay. Move the rail joints and the
                    // sleeper as units. The front seam, UVs and tint stay put.
                    float f = p.Z < -3 ? 1 : p.Z < -1.5f ? .51f : .175f;
                    Vector3 d = Vector3.TransformNormal(new Vector3(tree==89 ? -.08f : .19f*p.X-.14f,-.215f,-4.14f)*f,back);
                    data[i] += d.X; data[i+1] += d.Y; data[i+2] += d.Z;
                }
                vertices = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                vertices.SetData<float>(data);
                // A separate draw has the extended frustum bounds. The native
                // tree would cull this bay once the camera passes the old wall.
                Lining = new Surface(Root,spans,Matrix.Identity,
                    new BoundingBox(new Vector3(47,-1,-284),new Vector3(57.2f,10,-273)),true);
                Lining.TunnelBuffer(vertices,owner);
                return true;
            }

            internal void Release()
            {
                if (vertices != null) { vertices.Dispose(); vertices = null; }
                if (Mask != null) { Mask.Dispose(); Mask = null; }
            }
        }

        private void PrepareTunnel(GameScene scene)
        {
            TunnelPart[] parts = { new TunnelPart(),new TunnelPart(),new TunnelPart() };
            try
            {
                if (parts[0].Prepare(this,scene,8,3145,3929,
                        new int[]{3180,2,3190,2,3200,2,3204,1,3213,2,3227,2,3245,31}) &&
                    parts[1].Prepare(this,scene,12,1752,2106,
                        new int[]{129,11,141,2,146,3,675,4}) &&
                    parts[2].Prepare(this,scene,89,1938,850,
                        new int[]{0,26,32,2,46,4,56,2,70,2,220,62,778,8}))
                    tunnel = parts;
            }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            finally
            {
                if (tunnel == null) foreach (TunnelPart part in parts) part.Release();
            }
        }

        private const float ArchFade = .68f;

        // sw_s2. The camera crosses the old black wall before the script
        // reaches monastery. Extend the arch to the far collision stop.
        private Surface[] MonasteryPassage(GameScene scene)
        {
            TunnelPart arch = new TunnelPart();
            IndexBuffer mask = null;
            try
            {
                openingRoot = (BiTreeRootNode)scene.Model.Trees[9];
                mask = AlcoveDraw.Open(openingRoot.IndexBuffer,321,
                    new int[]{0,4,34,2,62,2,67,2,195,2,292,20,317,2});
                if (mask == null || !arch.PrepareArch(scene)) return new Surface[0];
                Matrix axis = Matrix.CreateRotationY(MathHelper.ToRadians(15));
                Matrix world = Matrix.Transpose(axis);
                BoundingBox bounds = new BoundingBox(new Vector3(-17,0,-84),new Vector3(-9,6,-74));
                Surface[] parts = new Surface[4];
                // Native bay runs from -66.739 to -68.982. Continue its
                // exact profile, correcting the 12 cm lateral drift per repeat.
                const float length = 2.413f;
                float light = ArchFade;
                for (int i=0; i<3; ++i)
                {
                    Matrix fit = Matrix.Identity;
                    fit.M31 = (.12107f+.05f)/2.24306f;
                    fit.M33 = length/2.24306f;
                    fit.M41 = .12107f+fit.M31*66.73886f-.05f*i;
                    fit.M43 = -68.98192f+fit.M33*66.73886f-length*i;
                    parts[i] = new Surface(arch.Root,new int[]{403,20},axis*fit*world,bounds)
                        .ArchLight(arch.Tint,light);
                    light *= ArchFade;
                }
                // Place the original masonry 2.35 m behind the script marker,
                // beyond the physical back wall. Retain the brick UVs.
                parts[3] = new Surface(openingRoot,new int[]{0,2,34,2,62,2,67,2},
                    axis * Matrix.CreateTranslation(-.15f,0,-5.66f) * world,bounds)
                    .OpaqueLayer(false).ArchLight(null,light);
                alcoveOwner = scene;
                alcoveDraws = new AlcoveDraw[3];
                mineTint = new TunnelPart[]{arch};
                alcoveOpening = mask;
                mask = null;
                return parts;
            }
            catch (InvalidOperationException) { return new Surface[0]; }
            catch (NotSupportedException) { return new Surface[0]; }
            finally
            {
                if (mask != null) mask.Dispose();
                if (mineTint == null) arch.Release();
            }
        }

        private void PrepareMineTint(GameScene scene, bool drift)
        {
            TunnelPart[] parts = new TunnelPart[drift ? 1 : 5];
            for (int i=0; i<parts.Length; ++i) parts[i] = new TunnelPart();
            try
            {
                if (drift ? parts[0].PrepareTint(scene,18,2307) :
                    parts[0].PrepareTint(scene,1,923) && parts[1].PrepareTint(scene,4,4958) &&
                    parts[2].PrepareTint(scene,72,3718) && parts[3].PrepareTint(scene,2,109) &&
                    parts[4].PrepareTint(scene,5,476))
                {
                    alcoveOwner = scene;
                    mineTint = parts;
                }
            }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            finally
            {
                if (mineTint == null) foreach (TunnelPart part in parts) part.Release();
            }
        }

        private sealed class AlcoveDraw : IRenderableObject
        {
            private static readonly FieldInfo QueueField = typeof(Scene).GetField(
                "mRenderableObjects",BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly Type NativeDraw = typeof(BiTreeModel).GetNestedType(
                "RenderData",BindingFlags.NonPublic);
            private readonly CastleDungeon room;
            private readonly DataChannel channel;
            private readonly IRenderableObject native;
            private readonly TunnelPart part;

            private AlcoveDraw(CastleDungeon owner, DataChannel selected, IRenderableObject original, TunnelPart bay)
            {
                room = owner;
                channel = selected;
                native = original;
                part = bay;
            }

            internal static IndexBuffer Open(IndexBuffer source)
            {
                return Open(source,1179,new int[]{890,6,909,1});
            }

            internal static IndexBuffer Open(IndexBuffer source, int triangles, int[] spans)
            {
                if (QueueField == null || NativeDraw == null ||
                    source.IndexElementSize != IndexElementSize.SixteenBits ||
                    source.BufferUsage != BufferUsage.None || source.SizeInBytes != triangles * 6)
                    return null;
                IndexBuffer copy = null;
                try
                {
                    short[] data = new short[triangles * 3];
                    source.GetData<short>(data);
                    // Preserve all offsets in the original spatial tree.
                    for (int k=0; k<spans.Length; k+=2)
                        for (int i=spans[k]; i<spans[k]+spans[k+1]; ++i)
                            data[3*i+1] = data[3*i+2] = data[3*i];
                    copy = new IndexBuffer(source.GraphicsDevice,source.SizeInBytes,
                        BufferUsage.None,source.IndexElementSize);
                    copy.SetData<short>(data);
                    IndexBuffer result = copy;
                    copy = null;
                    return result;
                }
                catch (InvalidOperationException) { return null; }
                catch (NotSupportedException) { return null; }
                finally { if (copy != null) copy.Dispose(); }
            }

            internal static bool Attach(CastleDungeon room, Scene scene, DataChannel channel, TunnelPart bay)
            {
                int n = (int)channel;
                AlcoveDraw[] draws = bay == null ? room.alcoveDraws : bay.Draws;
                if (QueueField == null || NativeDraw == null || n < 0 || n >= draws.Length) return false;
                System.Collections.Generic.List<IRenderableObject>[] slots =
                    QueueField.GetValue(scene) as System.Collections.Generic.List<IRenderableObject>[];
                if (slots == null || n >= slots.Length || slots[n] == null) return false;
                BiTreeRootNode cliff = bay == null ? room.openingRoot : bay.Root;
                // Before RenderScene, under the same channel lock used by
                // AddRenderableObject. ClearObjects discards the frame entry.
                lock (slots[n])
                {
                    for (int i=0; i<slots[n].Count; ++i)
                    {
                        IRenderableObject item = slots[n][i];
                        AlcoveDraw prior = item as AlcoveDraw;
                        if (prior != null) item = prior.native;
                        if (item == null || item.GetType() != NativeDraw ||
                            !Object.ReferenceEquals(item.Vertices,cliff.VertexBuffer) ||
                            !Object.ReferenceEquals(item.Indices,cliff.IndexBuffer)) continue;
                        AlcoveDraw draw = draws[n];
                        if (draw == null || !Object.ReferenceEquals(draw.native,item))
                            draws[n] = draw = new AlcoveDraw(room,channel,item,bay);
                        slots[n][i] = draw;
                        return true;
                    }
                }
                return false;
            }

            public IndexBuffer Indices
            {
                get
                {
                    IndexBuffer copy = part == null ? room.alcoveOpening : room.tunnelVisible ? part.Mask : null;
                    return copy != null && RuntimeHooks.RenderActive &&
                        LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? copy : native.Indices;
                }
            }
            public int Effect { get { return native.Effect; } }
            public int Technique { get { return native.Technique; } }
            public int DepthTechnique { get { return native.DepthTechnique; } }
            public int ShadowTechnique { get { return native.ShadowTechnique; } }
            public VertexBuffer Vertices
            {
                get
                {
                    VertexBuffer copy = part == null ? room.alcoveLip : part.Tint;
                    return copy != null && !copy.IsDisposed && RuntimeHooks.RenderActive &&
                        LevelGeometryOverlay.HasRoom(room.alcoveOwner,channel) ? copy : native.Vertices;
                }
            }
            public VertexDeclaration VertexDeclaration { get { return native.VertexDeclaration; } }
            public int VertexStride { get { return native.VertexStride; } }
            public int VerticesHashCode
            {
                get
                {
                    VertexBuffer current = Vertices;
                    return Object.ReferenceEquals(current,native.Vertices) ?
                        native.VerticesHashCode : current.GetHashCode();
                }
            }
            public bool Cull(BoundingFrustum view) { return native.Cull(view); }
            public void Draw(Effect effect, BoundingFrustum view) { native.Draw(effect,view); }
            public void DrawShadow(Effect effect, BoundingFrustum view) { native.DrawShadow(effect,view); }
        }

        // nh_s2, tree 0. The near bank has just the bevel of its cliff.
        // Its 32 segments share stone00/cliff03 with the opposite bank.
        // Reflect that last row downward in a private buffer. Anchor every
        // bend to its actual lower edge, including the split vertex at X=31.42.
        private VertexBuffer marketBank;
        private static bool FoldMarketBank(float[] data)
        {
            if (data == null || data.Length != 517*20) return false;
            int[] pairs = {
                257,344, 258,321, 261,343, 262,340, 265,342, 266,335, 269,337,
                270,308, 273,329, 274,311, 277,327, 278,328, 281,326, 282,314,
                285,324, 286,325, 289,323, 290,317, 293,316, 294,318, 297,313,
                298,315, 301,310, 302,312, 305,307, 306,309, 320,319, 330,331,
                334,333, 339,338, 459,458, 467,469, 471,470, 476,478 };
            for (int j=0; j<pairs.Length; j+=2)
            {
                int foot = pairs[j]*20, edge = pairs[j+1]*20;
                if (!(data[foot+1] > -.40f && data[foot+1] < -.25f &&
                      data[edge+1] > -1.24f && data[edge+1] < -1.17f)) return false;
                Array.Copy(data,edge,data,foot,20);
                // Match the opposite cliff's depth and 0.153 UV repeats per
                // metre. On this bank the cliff atlas runs down negative U.
                float drop = data[edge+1] + 88.07f;
                data[foot+1] = -88.07f;
                data[foot+6] += .105f*drop;
                data[foot+7] -= .107f*drop;
                data[foot+12] -= .153f*drop;
                data[foot+11] = 1f;
            }
            return true;
        }

        private Surface[] MarketBank(GameScene scene)
        {
            BiTreeRootNode cliff = (BiTreeRootNode)scene.Model.Trees[0];
            VertexBuffer source = cliff.VertexBuffer;
            if (cliff.VertexStride != 80 || source.SizeInBytes != 517*80 ||
                source.BufferUsage != BufferUsage.None) return new Surface[0];
            VertexBuffer copy = null;
            try
            {
                float[] data = new float[517*20];
                source.GetData<float>(data);
                if (!FoldMarketBank(data)) return new Surface[0];
                int[] ranges = {
                    359,2, 363,4, 369,4, 375,4, 381,4, 387,4, 393,4, 399,4, 405,4,
                    411,4, 417,4, 423,4, 429,4, 435,2, 544,2, 570,2, 580,4, 590,2, 595,2 };
                Surface wall = new Surface(cliff,ranges,Matrix.Identity,
                    new BoundingBox(new Vector3(-64,-89,-59),new Vector3(70,-1,-30)),true);
                copy = new VertexBuffer(source.GraphicsDevice,source.SizeInBytes,BufferUsage.None);
                copy.SetData<float>(data);
                wall.TunnelBuffer(copy,null);
                marketBank = copy;
                copy = null;
                return new Surface[] { wall };
            }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            finally { if (copy != null) copy.Dispose(); }
            return new Surface[0];
        }

        private CastleDungeon(GameScene scene, string model)
        {
            if (model == MountainHollow)
            {
                surfaces = new Surface[0];
                TunnelPart wood = new TunnelPart();
                try
                {
                    if (wood.PrepareTint(scene,22,1140))
                    {
                        alcoveOwner = scene;
                        mineTint = new TunnelPart[]{wood};
                    }
                }
                catch (InvalidOperationException) { }
                catch (NotSupportedException) { }
                finally { if (mineTint == null) wood.Release(); }
                return;
            }
            if (model == NiflheimMarket)
            {
                surfaces = new Surface[0];
                if (scene.PlayState == null ||
                    scene.PlayState.GameType != Magicka.GameLogic.GameStates.GameType.Campaign) return;
                surfaces = MarketBank(scene);
                TunnelPart niches = new TunnelPart();
                try
                {
                    if (niches.PrepareNiches(scene))
                    {
                        alcoveOwner = scene;
                        mineTint = new TunnelPart[] { niches };
                    }
                }
                catch (InvalidOperationException) { }
                catch (NotSupportedException) { }
                finally { if (mineTint == null) niches.Release(); }
                return;
            }
            if (model == RuneGate)
            {
                surfaces = RuinsPassage(scene);
                return;
            }
            if (model == RuinsTiers)
            {
                surfaces = RuinsEntrance(scene);
                return;
            }
            if (model == RuinsBridge)
            {
                surfaces = RuinsGallery(scene);
                return;
            }
            if (model == RuinsHexagon)
            {
                surfaces = RuneVault(scene);
                return;
            }
            if (model == RuinsArmy)
            {
                surfaces = MarchingHall(scene);
                // The old black floor and two diagonal cutaways obscure the
                // stone lining behind the party. Only mask them on this FPS draw.
                openingRoot = (BiTreeRootNode)scene.Model.Trees[6];
                alcoveOpening = AlcoveDraw.Open(openingRoot.IndexBuffer,92,
                    new int[]{48,8,84,2,88,4});
                if (alcoveOpening != null)
                {
                    alcoveOwner = scene;
                    alcoveDraws = new AlcoveDraw[3];
                }
                return;
            }
            if (model == RuinsSmith)
            {
                surfaces = ForgeRoom(scene);
                return;
            }
            if (model == RuinsMagma)
            {
                surfaces = MagmaCavern(scene);
                return;
            }
            if (model == RuinsDragon)
            {
                surfaces = TreasureRoom(scene);
                return;
            }
            if (model == SwampGate)
            {
                surfaces = MonasteryPassage(scene);
                return;
            }
            if (model == SwampCrypt)
            {
                surfaces = CryptRoom(scene);
                return;
            }
            if (model == SwampAbbey)
            {
                surfaces = MonasteryRoom(scene);
                // Open only the stock untextured cutaway behind the two broken
                // windows and the damaged parapet. Keep both threshold planes.
                openingRoot = (BiTreeRootNode)scene.Model.Trees[7];
                alcoveOpening = AlcoveDraw.Open(openingRoot.IndexBuffer,158,
                    new int[]{1,1,3,2,7,1,15,1,37,3,63,3,67,2,73,62,156,2});
                if (alcoveOpening != null)
                {
                    alcoveOwner = scene;
                    alcoveDraws = new AlcoveDraw[3];
                }
                return;
            }
            if (model == SwampHuts)
            {
                // At the locked doors an eye under the eave can see over the
                // lintel. Draw only the inward faces of the same three huts.
                surfaces = new Surface[] {
                    new Surface((BiTreeRootNode)scene.Model.Trees[10],new int[]{0,394},
                        Matrix.Identity,new BoundingBox(new Vector3(1,-1,-20),new Vector3(15,6,-9)),true).BackFaces(),
                    new Surface((BiTreeRootNode)scene.Model.Trees[11],new int[]{0,260},
                        Matrix.Identity,new BoundingBox(new Vector3(53,-1,-4),new Vector3(62,5,5)),true).BackFaces(),
                    new Surface((BiTreeRootNode)scene.Model.Trees[9],new int[]{0,394},
                        Matrix.Identity,new BoundingBox(new Vector3(70,-1,-43),new Vector3(85,6,-32)),true).BackFaces()
                };
                return;
            }
            if (model == SwampVillage)
            {
                surfaces = CastlePassage(scene);
                return;
            }
            if (model == SwampGallery)
            {
                surfaces = CastleStairs(scene);
                PrepareStairWall(scene);
                return;
            }
            if (model == SwampThrone)
            {
                surfaces = VladHall(scene);
                return;
            }
            if (model == MineAlcove)
            {
                surfaces = AmbushAlcove(scene);
                alcoveOwner = scene;
                PrepareAlcove(scene);
                PrepareTunnel(scene);
                return;
            }
            if (model == MineDrift)
            {
                surfaces = RailDrift(scene);
                PrepareMineTint(scene,true);
                return;
            }
            if (model == MineShaft)
            {
                surfaces = PlatformShaft(scene);
                PrepareMineTint(scene,false);
                return;
            }
            if (model == MineBridge)
            {
                surfaces = BridgeCavern(scene);
                return;
            }
            if (model == MineCult)
            {
                surfaces = CultChamber(scene);
                return;
            }
            if (model == Scaffold)
            {
                // startd3 is over the open slot between planks on arena D.
                // Keep the existing collision deck and the gaps at its edges.
                surfaces = new Surface[] {
                    new Surface((BiTreeRootNode)scene.Model.Trees[55],new int[]{180,12},
                        Matrix.CreateTranslation(0,0,-1.74f),new BoundingBox(
                        new Vector3(19.95f,.24f,-13.84f),new Vector3(24.50f,.40f,-12.56f)),true)
                };
                return;
            }
            if (model == Block)
            {
                surfaces = BlockShell(scene);
                return;
            }
            if (model == Square)
            {
                surfaces = SquareShell(scene);
                return;
            }
            if (model == Palace)
            {
                surfaces = PalaceShell(scene);
                return;
            }
            if (model == House)
            {
                surfaces = HouseShell(scene);
                return;
            }
            if (model == Inn)
            {
                surfaces = InnShell(scene);
                return;
            }
            if (model == Hideout)
            {
                surfaces = MountainVault(scene);
                return;
            }
            if (model == Siege)
            {
                surfaces = SiegeShell(scene);
                return;
            }
            if (model == Stronghold)
            {
                surfaces = new StrongholdPassage(scene).Build();
                return;
            }
            if (model == Warlord)
            {
                surfaces = new WarlordHall(scene).Build();
                return;
            }
            if (model == Garden)
            {
                surfaces = GardenWall(scene);
                return;
            }
            if (model == Hall)
            {
                BiTreeRootNode wood = (BiTreeRootNode)scene.Model.Trees[43];
                System.Collections.Generic.List<Surface> parts = new System.Collections.Generic.List<Surface>();
                AddHallWalls(scene,parts);
                HallRoof(parts,wood,-4.78f,20.31f,-7.12f,18.48f,8.20f,8.20f,10);
                HallRoof(parts,wood,3.72f,9.58f,18.4799f,31.54f,8.20f,8.20f,2);
                HallRoof(parts,wood,12.67f,27.56f,-14.97f,-7.015f,6.99f,6.99f,6);
                HallRoof(parts,wood,-6.98f,3.17f,-15.49f,-7.015f,2.65f,4.64f,4);
                surfaces = parts.ToArray();
                return;
            }
            if (model == Classroom)
            {
                BiTreeRootNode masonry = (BiTreeRootNode)scene.Model.Trees[51];
                BiTreeRootNode marble = (BiTreeRootNode)scene.Model.Trees[81];
                BiTreeRootNode step = (BiTreeRootNode)scene.Model.Trees[86];
                int[] panel = {0,2};
                int[] floor = {25,3, 131,5};
                // U 7.76..32.55 and V 18.74..37.93. Preserve the entrance
                // to the stair corridor at V=18.74, U>25.75.
                Matrix opposite = Matrix.CreateReflection(new Plane(Vector3.UnitZ,-28.315f));
                Matrix rear = Matrix.CreateReflection(new Plane(Vector3.UnitX,-20.16f));
                Matrix corner = Matrix.CreateTranslation(-7.8f,4.23f,-18.85f) *
                    Matrix.CreateScale(1,1.04f,7.23f/19.08f) *
                    Matrix.CreateRotationY(MathHelper.PiOver2) *
                    Matrix.CreateTranslation(25.46f,-2.91f,37.91f);
                System.Collections.Generic.List<Surface> lecture = new System.Collections.Generic.List<Surface>();
                lecture.AddRange(new Surface[] {
                    new Surface(masonry, new int[] {10,2,14,2}, Local * opposite * World),
                    new Surface(masonry, panel, Local * rear *
                        Matrix.CreateTranslation(0,1.46f,0) * World),
                    new Surface(masonry, panel, Local * rear *
                        Matrix.CreateTranslation(0,1.46f,-19.02f) * World),
                    new Surface(masonry, panel, Local * corner * World),
                    new Surface(marble, floor, Roof(7.61f,16.46f,1.83f,1.87f)),
                    new Surface(marble, floor, Roof(16.43f,25.58f,1.87f,3.32f)),
                    new Surface(marble, floor, Roof(25.55f,32.72f,3.32f,3.32f)),
                    new Surface(marble, floor, Roof(25.55f,32.72f,3.32f,3.32f) *
                        Local * Matrix.CreateTranslation(0,0,-19.43f) * World),
                    Riser(step,15.92f,-4.194f,18.66f), Riser(step,15.92f,-4.194f,31.51f),
                    Riser(step,19.35f,-3.708f,18.66f), Riser(step,19.35f,-3.708f,31.51f),
                    Riser(step,22.50f,-3.245f,18.66f), Riser(step,22.50f,-3.245f,31.51f),
                    StepSide(step,15.89f,18.47f,-4.194f,25.26f), StepSide(step,15.89f,18.47f,-4.194f,31.49f),
                    StepSide(step,19.32f,22.03f,-3.708f,25.26f), StepSide(step,19.32f,22.03f,-3.708f,31.49f),
                    StepSide(step,22.47f,24.84f,-3.245f,25.26f), StepSide(step,22.47f,24.84f,-3.245f,31.49f)
                });
                AddLectureAnnex(scene,marble,floor,lecture);
                surfaces = lecture.ToArray();
                return;
            }
            if (model != Source) throw new InvalidDataException("Unknown surface layout");
            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[43];
            BiTreeRootNode tile = (BiTreeRootNode)scene.Model.Trees[32];
            // Local U=(x+z)/sqrt(2), V=(z-x)/sqrt(2). Reflect V=-7 onto V=9.
            // Stop at U=-14.46. The last bay of the source wall would extend
            // another 5.54 units across the walkable floor of the boss arena.
            Matrix reflect = Matrix.CreateReflection(new Plane(Vector3.UnitZ, -1f));
            System.Collections.Generic.List<Surface> room = new System.Collections.Generic.List<Surface>();
            room.AddRange(new Surface[] {
                new Surface(wall, EntryWall, Local * reflect * World),
                // Reuse the last full bay behind the shelves for U=5..14.
                new Surface(wall, EndBay, Place(5,9,9.03f/5.54f,false,true)),
                new Surface(wall, Wall, Place(14,-7,16f/25,true,false)),
                // Follow the three returns where floor 32 meets the cutaway.
                // Leave U=5..9 at V=-7 and V=-17.5 clear for the rope passage.
                new Surface(wall, EndBay, Place(9,-7,5.02f/5.54f,false,false)),
                new Surface(wall, Wall, Place(9,-17.5f,10.5f/25,true,false)),
                new Surface(wall, EndBay, Place(9,-17.5f,5.02f/5.54f,false,true)),
                new Surface(wall, Wall, Place(14,-34,16.5f/25,true,false)),
                // Close the other side of the rope corridor in the Earth room.
                new Surface(wall, EndBay, Place(-7.02f,-17.5f,6.03f/5.54f,false,true)),
                new Surface(wall, EndBay, Place(-1.01f,-17.5f,6.03f/5.54f,false,true)),
                // Narrow return next to the first fire bowl. Stop at the
                // broken planks, leaving the full recess accessible.
                new Surface(wall, EndBay, Place(9.475f,-36.48f,2.50f/5.54f,true,false)),
                // Close the north bank, keeping the bridge and water open.
                new Surface(wall, EndBay, Place(-6.98f,-26.54f,2.88f/5.54f,true,true)),
                new Surface(wall, Wall, Place(-28.02f,-26.53f,21.04f/25,false,true)),
                // Room 3. The arch jamb ends at V=-51.24. Extend it along
                // the right bank through the corridor and all the way to
                // the grate. Keep U=-17..-13 open at the door.
                new Surface(wall, Wall, Place(-13.02f,-74.03f,22.83f/25,true,false)),
                // Cover the overhead black cutout behind the water channel.
                // Its native cap is on V=-55, so sit 3 cm inside to avoid Z fights.
                new Surface(wall, Wall, Place(-34.03f,-55.03f,17.05f/25,false,true)),
                // Continue the bottom course down to the water. Only reflect
                // the bay at the channel, stopping short of the arch.
                new Surface(wall, EndBay, Place(-23.83f,-55.03f,4.93f/5.54f,false,true)
                    * Matrix.CreateScale(1,-1,1)),
                // Room 4. Trace the pit perimeter behind the far generator.
                // Keep the entire firing lane and the drop in front of it.
                new Surface(wall, Wall, Place(-35.17f,-66.01f,15.06f/25,true,false)),
                new Surface(wall, Wall, Place(-53.38f,-51.10f,18.25f/25,false,true)),
                new Surface(wall, Wall, Place(-35.17f,-66.01f,15.06f/25,true,false)
                    * Matrix.CreateScale(1,-.8f,1)),
                // The sloped black backing ends at V=-51.06 and Y=-4.
                new Surface(wall, Wall, Place(-47.78f,-51.10f,12.65f/25,false,true)
                    * Matrix.CreateScale(1,-.8f,1)),
                // Beyond the gate the walkway turns through two right angles.
                new Surface(wall, Wall, Place(-67.03f,-65.98f,12.82f/25,false,true)),
                new Surface(wall, EndBay, Place(-67.03f,-66.01f,4.58f/5.54f,true,false)),
                new Surface(wall, EndBay, Place(-67.05f,-61.44f,5.34f/5.54f,false,false)),
                // Room 5. The wine, railings, casks and steps are original.
                new Surface(wall, Wall, Place(-61.78f,-61.48f,19.07f/25,true,false)),
                new Surface(wall, EndBay, Place(-66.30f,-42.47f,4.56f/5.54f,false,true)),
                // Room 6. Leave all three furnace mouths open. Root 20
                // has two black reveals at the ends of the grated floor.
                // Mirror the opposite side up to the edge of each opening.
                BackFace(wall,FurnaceSide,-75.26184f,-17.10993f,-72.038f,-35.824f,1.318f),
                BackFace(wall,FurnaceSide,-75.26184f,-17.10993f,-72.038f,-17.11f,1.318f),
                // Extend the lip of the first jamb by 27 mm to meet its side.
                // Keep its own UVs and the full-height stone courses.
                new Surface(wall,new int[]{276,2,280,2,522,2},Local *
                    Matrix.CreateTranslation(72.01343f,0,0) *
                    Matrix.CreateScale(1.022f,1,1) *
                    Matrix.CreateTranslation(-72.041f,0,.022f) * World,
                    new BoundingBox(new Vector3(-26.8f,-.1f,-75.5f),new Vector3(-25.5f,5.1f,-74.2f))),
                // The final reveal also has a black face towards the grate.
                // Reflect the jamb at V=-20.728 onto that return.
                new Surface(wall,new int[]{292,2,300,2,532,2},Local *
                    Matrix.CreateTranslation(72.01343f,0,20.72814f) *
                    Matrix.CreateScale(1.022f,1,-1) *
                    Matrix.CreateTranslation(-72.041f,0,-17.135f) * World,
                    new BoundingBox(new Vector3(-39,-.1f,-63.2f),new Vector3(-37.7f,5.1f,-61.9f))),
                new Surface(wall, Wall, Place(-66.28f,-42.49f,16.49f/25,true,false)),
                new Surface(wall, Wall, Place(-66.28f,-26.02f,16.55f/25,true,false)),
                // Room 7. The crusher and its approach span V=-9.52..17.
                // Preserve both transverse openings and all moving parts.
                new Surface(wall, Wall, Place(-66.28f,-9.48f,13.27f/25,true,false)),
                new Surface(wall, Wall, Place(-66.28f,3.78f,13.23f/25,true,false)),
                // Room 9. Native timber floor (36) ends at V=26 and
                // U=-16. Reuse the short bay so the brick size matches
                // the originals. Leave the gate at V=15, U=-24..-20 open.
                new Surface(wall, EndBay, Place(-35.04f,25.97f,6.08f/5.54f,false,true)),
                new Surface(wall, EndBay, Place(-28.03f,25.97f,6.06f/5.54f,false,true)),
                new Surface(wall, EndBay, Place(-22.01f,25.97f,6.04f/5.54f,false,true)),
                new Surface(wall, EndBay, Place(-16.03f,14.97f,5.55f/5.54f,true,false)),
                new Surface(wall, EndBay, Place(-16.03f,20.49f,5.54f/5.54f,true,false)),
                // Both posts at the store approach face the tunnel. Keep
                // the entire arch at V=19..23 between their inside edges.
                BackFace(wall, StorePost, -28,23, -29.03f,16,3),
                BackFace(wall, StorePost, -28,23, -29.03f,23,3),
                // This gate return is already modeled, but the torch leaves
                // part of it completely black. Give the same six triangles
                // the same minimum lighting as the adjoining mirrored wall.
                new Surface(wall, new int[] {646,6}, Local *
                    Matrix.CreateTranslation(-.026f,0,.024f) * World,
                    new BoundingBox(new Vector3(-25,-.1f,-3.8f),new Vector3(-21.8f,5.1f,-.5f)))
                    .WithoutVertexTint(),
                // Room 10. Follow black backing 20/22 up to the native
                // gate. Keep the four arched cells at V=-7..9 visible.
                BackFace(wall, BossJamb, -24,14, -20.11f,14,1),
                new Surface(wall, EndBay, Place(-20.12f,13.97f,5.69f/5.54f,false,true)),
                new Surface(wall, EndBay, Place(-14.49f,8.97f,5.06f/5.54f,true,false))
            });
            BoundingBox exitBounds = new BoundingBox(new Vector3(-12.3f,-.1f,-25.6f),
                new Vector3(-2.8f,5.1f,-18.9f));
            // Root 43 already has three walls around the stairs. Its vertex
            // tint falls to zero at V=-12. Draw those same faces just inside
            // the originals. The exit trigger spans V=-7.402 to -10.074.
            Matrix exitWallFit = Local * Matrix.CreateTranslation(22,0,7) *
                Matrix.CreateScale(.989f,1,.995f) * Matrix.CreateTranslation(-22,0,-7) * World;
            room.Add(new Surface(wall,ExitWalls,exitWallFit,exitBounds).WithoutVertexTint());
            // The exit alcove's cap (21) lies exactly on the ceiling at Y=5.
            // Match the fall of the wall tops from Y=5 to 4.875 at V=-12.
            Matrix exitFit = Matrix.CreateScale(4.06f/7.5f,-1,5.06f/7.5f);
            exitFit.M32 = .126f/7.5f;
            room.Add(new Surface(tile,Tiles,Local * Matrix.CreateTranslation(-2,0,34) *
                exitFit * Matrix.CreateTranslation(-24.03f,4.85f,-12.03f) * World,exitBounds));
            // Only the first two treads were modeled. Collision slot 0
            // retains all seven. This affine step maps each carpet and
            // stone tread to the next one in that original curved stair.
            BiTreeRootNode carpet = (BiTreeRootNode)scene.Model.Trees[61];
            BiTreeRootNode stone = (BiTreeRootNode)scene.Model.Trees[63];
            Matrix rise = Matrix.Identity;
            rise.M11 = .9856546f;
            rise.M31 = -.1785179f;
            rise.M13 = .1689151f;
            rise.M33 = .9839615f;
            rise.Translation = new Vector3(-1.66033f,.18161694f,2.696753f);
            Matrix pair = rise * rise;
            Matrix stairs = Local;
            for (int index=2; index<=6; index+=2)
            {
                stairs *= pair;
                int[] spans = index == 6 ? LastTread : TwoTreads;
                room.Add(new Surface(stone,spans,stairs*World,exitBounds));
                room.Add(new Surface(carpet,spans,stairs*World,exitBounds));
            }
            // Follow the boundary between the native tunnel floor (trees
            // 32 and 36) and the black ground plane (20). Keep both the
            // crusher exit and gate at U=-36, V=19..21 unobstructed.
            Vector2[] mineEdge = {
                new Vector2(-74.26f,27.63f), new Vector2(-70.54f,30.24f),
                new Vector2(-69.40f,28.89f), new Vector2(-68.41f,28.21f),
                new Vector2(-65.96f,28.26f), new Vector2(-62.22f,27.34f),
                new Vector2(-60.02f,26.79f), new Vector2(-52.54f,26.18f),
                new Vector2(-46.99f,27.60f), new Vector2(-43.37f,26.55f),
                new Vector2(-36.00f,26.09f)
            };
            for (int i=1;i<mineEdge.Length;++i)
                room.Add(TunnelSide(tile,mineEdge[i-1],mineEdge[i]));
            // The authored floor stops at the holes, moving bridges and water.
            // Reuse a complete 7.5 x 7.5 tile patch across those gaps, up at
            // the 5-unit wall cap. Per-patch bounds keep invisible draws out.
            Matrix invert = Matrix.CreateReflection(new Plane(Vector3.Up,-2.5f));
            for (int u=-13; u<=1; ++u)
                for (int v=-6; v<=9; ++v)
                {
                    Matrix position = Local * Matrix.CreateTranslation(u*7.5f,0,v*7.5f) * World;
                    Vector3 middle = Vector3.Transform(
                        new Vector3(5.75f+7.5f*u,5f,-30.25f+7.5f*v), World);
                    Vector3 extent = new Vector3(5.34f,.06f,5.34f);
                    room.Add(new Surface(tile,Tiles,invert * position,
                        new BoundingBox(middle-extent,middle+extent)));
                }
            surfaces = room.ToArray();
        }

        internal void Queue(Scene scene, DataChannel channel)
        {
            foreach (Surface surface in surfaces) scene.AddRenderableObject(channel, surface);
            if (mineTint != null)
                foreach (TunnelPart part in mineTint) AlcoveDraw.Attach(this,scene,channel,part);
            if (alcovePine != null) scene.AddRenderableObject(channel,alcovePine);
            if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel,null))
            {
                if (alcoveCollar != null) scene.AddRenderableObject(channel,alcoveCollar);
            }
            tunnelVisible = false;
            if (tunnel == null || scene.Camera == null || !TunnelPart.Inside(scene.Camera.Position)) return;
            foreach (TunnelPart part in tunnel)
                if (!AlcoveDraw.Attach(this,scene,channel,part)) return;
            foreach (TunnelPart part in tunnel) scene.AddRenderableObject(channel,part.Lining);
            tunnelVisible = true;
        }

        public void Dispose()
        {
            tunnelVisible = false;
            if (mineTint != null) { foreach (TunnelPart part in mineTint) part.Release(); mineTint = null; }
            if (tunnel != null) { foreach (TunnelPart part in tunnel) part.Release(); tunnel = null; }
            if (alcoveLip != null) { alcoveLip.Dispose(); alcoveLip = null; }
            if (alcoveRim != null) { alcoveRim.Dispose(); alcoveRim = null; }
            if (alcoveOpening != null) { alcoveOpening.Dispose(); alcoveOpening = null; }
            if (alcoveVertices != null) { alcoveVertices.Dispose(); alcoveVertices = null; }
            if (stairWall != null) { stairWall.Dispose(); stairWall = null; }
            if (marketBank != null) { marketBank.Dispose(); marketBank = null; }
        }

        private sealed class Surface : IRenderableObject
        {
            private readonly BiTreeRootNode root;
            private readonly int[] ranges;
            private RenderDeferredMaterial material;
            private readonly BoundingBox bounds;
            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform)
                : this(source,spans,transform,BoundsFor(spans,transform)) { }

            private static BoundingBox BoundsFor(int[] spans, Matrix transform)
            {
                if (!Object.ReferenceEquals(spans,Wall) && !Object.ReferenceEquals(spans,EndBay)
                    && !Object.ReferenceEquals(spans,EntryWall))
                    return Room;
                // In the second room the reflected wall reaches Z=-38.56,
                // well outside the old shared box. Use its transformed ends
                // and pad for the actual stone trim and rounded coordinates.
                Matrix placed = World * transform;
                float start = Object.ReferenceEquals(spans,EntryWall) ? -14.46f : -20f;
                float end = Object.ReferenceEquals(spans,EndBay) ? -14.46f : 5f;
                Vector3 a = Vector3.Transform(new Vector3(start,0f,-7f),placed);
                Vector3 b = Vector3.Transform(new Vector3(end,5f,-7f),placed);
                Vector3 pad = new Vector3(.12f);
                return new BoundingBox(Vector3.Min(a,b)-pad,Vector3.Max(a,b)+pad);
            }
            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box)
                : this(source,spans,transform,box,false) { }

            internal Surface(BiTreeRootNode source, int[] spans, Matrix transform, BoundingBox box, bool nativeLight)
            {
                bounds = box;
                root = source;
                ranges = spans;
                RenderDeferredEffect effect = source.Effect as RenderDeferredEffect;
                if (effect == null || effect.DiffuseTexture0 == null || !source.Visible)
                    throw new InvalidDataException("Missing native surface material");
                material.FetchFromEffect(effect);
                material.WorldTransform = transform;
                if (nativeLight) return;
                material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,
                    Math.Min(RuntimeHooks.EnclosureEmissive, .075f));
            }
            private readonly bool originalWinding;
            internal Surface(BiTreeRootNode untextured, BiTreeRootNode adjacent, int[] spans,
                Matrix transform, BoundingBox box) : this(adjacent,spans,transform,box,true)
            {
                root = untextured;
                originalWinding = true;
                material.VertexColorEnabled = false;
                material.DiffuseColor0 *= .565f;
                material.DiffuseColor1 *= .565f;
            }
            private bool backOnly;
            internal Surface BackFaces()
            {
                backOnly = true;
                return this;
            }
            // Only used on opaque, single-material spans. For the upper castle
            // stonework UV0 and UV1 are identical. Its tint is zero but the
            // layer weight is one. Preserve the wall maps, not the marble.
            internal Surface OpaqueLayer(bool second)
            {
                if (second)
                {
                    material.DiffuseTexture0 = material.DiffuseTexture1;
                    material.NormalTexture0 = material.NormalTexture1;
                    material.MaterialTexture0 = material.MaterialTexture1;
                    material.DiffuseColor0 = material.DiffuseColor1;
                    material.SpecAmount0 = material.SpecAmount1;
                    material.SpecPower0 = material.SpecPower1;
                    material.NormalPower0 = material.NormalPower1;
                    material.Reflectiveness0 = material.Reflectiveness1;
                    material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,material.EmissiveAmount1);
                }
                material.DiffuseTexture1 = null;
                material.DiffuseTexture0AlphaDisabled = true;
                material.AlphaMask0Enabled = false;
                return WithoutVertexTint();
            }
            internal Surface WithoutVertexTint()
            {
                // This material is a local value copy. Keep the game's
                // source effect and the tint on all other faces untouched.
                material.VertexColorEnabled = false;
                return this;
            }
            public int Effect { get { return typeof(RenderDeferredEffect).GetHashCode(); } }
            public int Technique { get { return material.DiffuseTexture1 == null ? 0 : 1; } }
            public int DepthTechnique { get { return 4; } }
            public int ShadowTechnique { get { return tunnelOwner != null && root.CastShadows ? 5 : -1; } }
            private VertexBuffer tiled;
            private CastleDungeon tunnelOwner;
            internal void TunnelBuffer(VertexBuffer buffer, CastleDungeon owner)
            {
                tiled = buffer;
                tunnelOwner = owner;
            }
            internal Surface ArchLight(VertexBuffer copy, float scale)
            {
                tiled = copy;
                material.DiffuseColor0 *= scale;
                return this;
            }

            internal void AlcoveMaterial(VertexBuffer copy, RenderDeferredEffect path)
            {
                if (path != null && path.DiffuseTexture0 != null)
                {
                    Matrix world = material.WorldTransform;
                    material.FetchFromEffect(path);
                    material.WorldTransform = world;
                }
                tiled = copy;
                // With no tint the second texture wins. If a driver refuses
                // readback, keep the first diffuse map instead of solid moss.
                material.VertexColorEnabled = copy != null;
                if (copy == null) material.DiffuseTexture1 = null;
                material.EmissiveAmount0 = Math.Max(material.EmissiveAmount0,.14f);
                material.EmissiveAmount1 = Math.Max(material.EmissiveAmount1,.10f);
            }
            public VertexBuffer Vertices { get { return tiled ?? root.VertexBuffer; } }
            public IndexBuffer Indices { get { return root.IndexBuffer; } }
            public VertexDeclaration VertexDeclaration { get { return root.VertexDeclaration; } }
            public int VertexStride { get { return root.VertexStride; } }
            public int VerticesHashCode { get { return Vertices.GetHashCode(); } }
            private static readonly BoundingBox Room = new BoundingBox(
                new Vector3(-22f,-4.5f,-28f), new Vector3(35f,5.1f,51f));
            public bool Cull(BoundingFrustum frustum)
            {
                if (tunnelOwner != null && !tunnelOwner.tunnelVisible) return true;
                if (tiled != null && (tiled.IsDisposed || !RuntimeHooks.RenderActive)) return true;
                return frustum.Contains(bounds) == ContainmentType.Disjoint;
            }
            public void Draw(Effect effect, BoundingFrustum frustum) { DrawRanges((RenderDeferredEffect)effect,false); }
            public void DrawShadow(Effect effect, BoundingFrustum frustum) { DrawRanges((RenderDeferredEffect)effect,true); }
            private void DrawRanges(RenderDeferredEffect effect, bool depth)
            {
                GraphicsDevice device = effect.GraphicsDevice;
                CullMode cull = device.RenderState.CullMode;
                int stencil = device.RenderState.ReferenceStencil;
                try
                {
                    if (depth) material.AssignOpacityToEffect(effect);
                    else
                    {
                        material.AssignToEffect(effect);
                        device.RenderState.ReferenceStencil = 1;
                    }
                    effect.SwayEnabled = false;
                    effect.CommitChanges();
                    // A reflection reverses winding. Limit this change to these
                    // draws, including the matching depth prepass.
                    if (!originalWinding)
                        device.RenderState.CullMode = backOnly ? CullMode.CullClockwiseFace : CullMode.None;
                    for (int i=0; i<ranges.Length; i+=2)
                        device.DrawIndexedPrimitives(PrimitiveType.TriangleList,0,0,
                            Vertices.SizeInBytes / VertexStride,3*ranges[i],ranges[i+1]);
                }
                finally
                {
                    device.RenderState.CullMode = cull;
                    device.RenderState.ReferenceStencil = stencil;
                }
            }
        }
    }
}
