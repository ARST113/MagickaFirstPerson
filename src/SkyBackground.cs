using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Magicka.GameLogic.GameStates;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;
using PolygonHead.Effects;

namespace MagickaFirstPerson
{
    // Perspective-correct native cubemap, drawn at depth 1 AFTER deferred lighting.
    // Hardware depth rejects all existing world pixels. This never creates walls.
    public sealed class SkyBackground : IDisposable
    {
        private const string CubeAsset = "Levels/Textures/Sky/SkyCubeClouds_0";
        private const string NightAsset = "Levels/Textures/Sky/SkyCubeNight_0";
        private const string NightHash = "8DB49EA2BC7826C54F839381063A2998DFDFE157C9B36EBCCEEDF5C8B71F7369";
        private const string CubeHash = "a96f8c6cb3f558e52ef4bbf031a1d954687d30597cdb7790a3b7d375f21af2d1";
        private static readonly RenderResourceSlot<SkyBackground> slot = new RenderResourceSlot<SkyBackground>();
        private static readonly VertexPositionTexture[] quad = new VertexPositionTexture[] {
            new VertexPositionTexture(new Vector3(-1,1,1),new Vector2(0,0)),
            new VertexPositionTexture(new Vector3(1,1,1),new Vector2(1,0)),
            new VertexPositionTexture(new Vector3(-1,-1,1),new Vector2(0,1)),
            new VertexPositionTexture(new Vector3(1,-1,1),new Vector2(1,1)) };
        private Effect effect;
        private VertexDeclaration declaration;
        private readonly TextureCube cube; // borrowed from scene.Content
        private readonly VertexPositionTexture[] daleMist;

        // The rear of Mountain Dale is a flat triangle at y=.0127. Its
        // navigable entrance ends at z=24.57..25.58. Follow the *two* cut
        // edges beyond the fence with a low bank of mist. The ground fade
        // and rising mist share vertices, including in the shoulder view.
        // Each entry is (x, start of the fade, fully obscured z).
        private static VertexPositionTexture[] DaleMist(GameScene scene)
        {
            if (scene.Indoors || !String.Equals(scene.Name, "md_s1", StringComparison.OrdinalIgnoreCase))
                return null;
            const string asset = "Content/Levels/MountainDale/md_s1.xnb";
            const string hash = "DD89CB4B3B172AAD393A4F5510B7CFEFCFF61E957F6728A0A38490F99824B39D";
            string root = AppDomain.CurrentDomain.BaseDirectory;
            FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
            if (model == null || !SceneEnclosureSource.Matches(root, scene.Content.RootDirectory,
                model.GetValue(scene) as string, asset) || !StockFile(Path.Combine(root, asset), hash))
                return null;
            Vector3[] edge = {
                new Vector3(-29,11,16), new Vector3(-18,17,24.5f), new Vector3(-10,20,29.3f),
                new Vector3(-4,23.6f,32.6f), new Vector3(3,26.4f,36.6f), new Vector3(8,27,37.6f),
                new Vector3(9.46f,27,37.7f), new Vector3(12,26.7f,36), new Vector3(15,25.8f,31.72f),
                new Vector3(18,23,27), new Vector3(22,17.4f,20.8f), new Vector3(26,12,14.4f)
            };
            VertexPositionTexture[] bank = new VertexPositionTexture[(edge.Length-1)*12];
            int n = 0;
            for (int i=1; i<edge.Length; ++i)
            {
                Vector3 a = edge[i-1], b = edge[i];
                for (int section=0; section<2; ++section)
                {
                    bank[n++] = MistPoint(a,section);
                    bank[n++] = MistPoint(b,section);
                    bank[n++] = MistPoint(a,section+1);
                    bank[n++] = MistPoint(a,section+1);
                    bank[n++] = MistPoint(b,section);
                    bank[n++] = MistPoint(b,section+1);
                }
            }
            return bank;
        }

        private static VertexPositionTexture MistPoint(Vector3 edge, int section)
        {
            return new VertexPositionTexture(
                new Vector3(edge.X, section == 2 ? 6f : .042f, section == 0 ? edge.Y : edge.Z),
                new Vector2(section == 0 ? 0f : 1f, 0f));
        }

        // The two static coasts and the animated panels use their own
        // water materials. Never extend inland ponds or fords.
        private const string CoastModel = "Content/Levels/Highlands/hl_s1.xnb";
        private const string CoastHash = "61F1416490655361698E12375F47775C936F8FC9352310D5B725233E4AF73147";
        private static readonly FieldInfo WaterTime = typeof(Water).GetField("mTime",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly Water ocean;

        private const string BossModel = "Content/Levels/Highlands/hl_s5BF.xnb";
        private const string BossHash = "C2ADB8E9106EB20D11135A8EE947CFBC964D49F761469E38C83E1B758A422ECB";
        private const string FlightModel = "Content/Levels/Highlands/hl_s2.xnb";
        private const string FlightHash = "891E2E42AF3EEB85D1083CC7936ABCEDFDE7D48DFE1CE60552DDB1BE5454F7FC";
        private static readonly FieldInfo WaterFrames = typeof(Water).GetField("mRenderData",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Type FrameType = WaterFrames == null ? null : WaterFrames.FieldType.GetElementType();
        private static readonly FieldInfo FrameMaterial = FrameType == null ? null : FrameType.GetField("mMaterial");
        private static readonly FieldInfo FrameTime = FrameType == null ? null : FrameType.GetField("mTime");
        private readonly Water secondPanel;

        // The two animated land strips leapfrog each other. Use the one
        // nearest the airship, in the same queued channel as the native draw.
        private static void FlightPanel(Water panel, DataChannel channel, Vector3 eye,
            ref float nearest, ref Matrix inverse, ref float waveTime)
        {
            Array frames = WaterFrames.GetValue(panel) as Array;
            int index = (int)channel;
            if (frames == null || index < 0 || index >= frames.Length) return;
            object frame = frames.GetValue(index);
            if (frame == null) return;
            Matrix world = ((RenderDeferredLiquidMaterial)FrameMaterial.GetValue(frame)).WorldTransform;
            if (Math.Abs(world.Determinant()) < .01f) return;
            Matrix local = Matrix.Invert(world);
            Vector3 offset = Vector3.Transform(eye,local) - new Vector3(25,-70,500);
            float distance = offset.LengthSquared();
            if (distance < nearest)
            {
                nearest = distance;
                inverse = local;
                waveTime = (float)FrameTime.GetValue(frame);
            }
        }

        private static bool BossCoast(GameScene scene)
        {
            return String.Equals(scene.Name, "hl_s5BF", StringComparison.OrdinalIgnoreCase);
        }

        private static Water Coast(GameScene scene, out Texture2D normal, out Water second)
        {
            normal = null;
            second = null;
            bool flight = String.Equals(scene.Name, "hl_s2", StringComparison.OrdinalIgnoreCase);
            bool boss = BossCoast(scene);
            if ((!flight && !boss && !String.Equals(scene.Name, "hl_s1", StringComparison.OrdinalIgnoreCase)) ||
                WaterTime == null || WaterTime.FieldType != typeof(float) || scene.LevelModel == null)
                return null;
            string asset = flight ? FlightModel : (boss ? BossModel : CoastModel);
            Liquid[] waters = flight ? scene.Liquids : scene.LevelModel.Waters;
            if (waters == null || waters.Length != (flight ? 2 : 1)) return null;
            Water water = waters[0] as Water;
            if (water == null || (water.Parent != null) != flight) return null;
            if (flight && (!(waters[1] is Water) || waters[1].Parent == null ||
                FrameMaterial == null || FrameMaterial.FieldType != typeof(RenderDeferredLiquidMaterial) ||
                FrameTime == null || FrameTime.FieldType != typeof(float))) return null;
            FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo source = typeof(Liquid).GetField("effect", BindingFlags.Instance | BindingFlags.NonPublic);
            string root = AppDomain.CurrentDomain.BaseDirectory;
            if (source == null || model == null || !SceneEnclosureSource.Matches(root,
                scene.Content.RootDirectory, model.GetValue(scene) as string, asset)) return null;
            string expected = flight ? FlightHash : (boss ? BossHash : CoastHash);
            if (!StockFile(Path.Combine(root, asset), expected)) return null;
            RenderDeferredLiquidEffect liquid = source.GetValue(water) as RenderDeferredLiquidEffect;
            if (liquid == null || liquid.IsDisposed) return null;
            normal = liquid.WaterNormalMap;
            if (normal == null || normal.IsDisposed) return null;
            if (flight) second = (Water)waters[1];
            return water;
        }

        // Both dry scenes have steep cuts, sea and gull locators, but
        // no Liquid. The profile follows the measured outer cliff.
        private readonly bool cliffCoast;
        private const string RuinModel = "Content/Levels/Highlands/hl_s4.xnb";
        private const string RuinHash = "BE9A6A3F64E0B0629CD2EBB328EFC3D594EFAA04DD70F47130144E62DBE8B794";
        private const string CrashModel = "Content/Levels/Highlands/hl_s3.xnb";
        private const string CrashHash = "38D2AC69BEAAB55AAE850079A1941FD0665C43D89301EF1E63E6DB79F2E727FC";
        private const string CliffNormal = "Levels/Textures/Liquids/WaterNormals_0";
        private const string CliffNormalHash = "E6D440DD7D00B50E31DE95D1A570A4ECA4AAFDDEDD99B3FBC87C944E121917F4";

        private static bool StockFile(string path, string expected)
        {
            if (!File.Exists(path)) return false;
            using (SHA256 h = SHA256.Create())
            using (Stream stream = File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(stream)).Replace("-", "") == expected;
        }

        private static Texture2D CliffWaves(GameScene scene, out Vector4 profile)
        {
            bool ruins = String.Equals(scene.Name, "hl_s4", StringComparison.OrdinalIgnoreCase);
            profile = ruins ? new Vector4(1f, 1.17625f, 60.565f, 17f) :
                              new Vector4(1f, .76f, 18f, 22f);
            if ((!ruins && !String.Equals(scene.Name, "hl_s3", StringComparison.OrdinalIgnoreCase)) ||
                scene.LevelModel == null ||
                (scene.LevelModel.Waters != null && scene.LevelModel.Waters.Length != 0)) return null;
            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                string asset = ruins ? RuinModel : CrashModel;
                FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
                if (model == null || !SceneEnclosureSource.Matches(root, scene.Content.RootDirectory,
                    model.GetValue(scene) as string, asset) ||
                    !StockFile(Path.Combine(root, asset), ruins ? RuinHash : CrashHash) ||
                    !StockFile(Path.Combine(root, "Content/" + CliffNormal + ".xnb"), CliffNormalHash)) return null;
                Texture2D normal = scene.Content.Load<Texture2D>(CliffNormal);
                return normal == null || normal.IsDisposed ? null : normal;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (Microsoft.Xna.Framework.Content.ContentLoadException) { return null; }
        }

        // The inn shell checks its source model before entering the draw queue.
        // Leave enclosed interiors, including havindr_s5, untouched.
        private static bool IsInn(GameScene scene)
        {
            return scene.Indoors && String.Equals(scene.Name, "havindr_s2", StringComparison.OrdinalIgnoreCase) &&
                scene.DirectionalLightSettings != null && scene.DirectionalLightSettings.Length == 0;
        }

        // HasRoom requires the verified church model queued on this channel.
        private static bool IsAbbey(GameScene scene)
        {
            return scene.Indoors && String.Equals(scene.Name, "sw_s3", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsPalace(GameScene scene)
        {
            if (!scene.Indoors || !String.Equals(scene.Name, "havindr_s7BF", StringComparison.OrdinalIgnoreCase))
                return false;
            GameScene.LightSettings[] lights = scene.DirectionalLightSettings;
            return lights != null && lights.Length == 1 &&
                Vector3.DistanceSquared(lights[0].AmbientColor, new Vector3(.20f,.20f,.20f)) <= .00001f &&
                Vector3.DistanceSquared(lights[0].DiffuseColor, new Vector3(.30f,.30f,.30f)) <= .00001f;
        }

        // Ruins.lvl calls this "Magma Caverns". Keep the boss room separate.
        private static bool IsCavern(GameScene scene)
        {
            return scene.Indoors && String.Equals(scene.Name, "ru_s5", StringComparison.OrdinalIgnoreCase);
        }

        // Borrow the crust map already loaded by this scene's lava. The
        // material, animated surface and its freezing state are read-only.
        private static Texture2D CavernRock(GameScene scene)
        {
            Liquid[] liquids = scene.LevelModel == null ? null : scene.LevelModel.Waters;
            if (liquids == null || liquids.Length != 1 || !(liquids[0] is Lava) ||
                liquids[0].Parent != null) return null;
            const string model = "Content/Levels/Ruins/ru_s5.xnb";
            const string hash = "2A5B6561DDD33CA70F8937FD6E161E2090E8D55C4FED3A8EBF2E8843B0CE9AC0";
            string root = AppDomain.CurrentDomain.BaseDirectory;
            FieldInfo file = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo source = typeof(Liquid).GetField("effect", BindingFlags.Instance | BindingFlags.NonPublic);
            if (file == null || source == null || !SceneEnclosureSource.Matches(root,
                scene.Content.RootDirectory, file.GetValue(scene) as string, model) ||
                !StockFile(Path.Combine(root, model), hash)) return null;
            LavaEffect lava = source.GetValue(liquids[0]) as LavaEffect;
            Texture2D rock = lava == null || lava.IsDisposed ? null : lava.RockTexture;
            return rock != null && !rock.IsDisposed ? rock : null;
        }

        // CastleDungeon.Create verifies both model paths and SHA-256 before
        // HasRoom can become true for this scene and render channel.
        private static bool IsTower(GameScene scene)
        {
            return scene.Indoors && (String.Equals(scene.Name, "sw_s6", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(scene.Name, "sw_s7BF", StringComparison.OrdinalIgnoreCase));
        }

        private static bool CanDrawScene(bool fps, GameScene scene, DataChannel channel, GameType mode)
        {
            if (IsTower(scene))
                return mode == GameType.Campaign && fps && scene.SkyMap == null &&
                    LevelGeometryOverlay.HasRoom(scene, channel);
            bool enclosed = scene.Indoors && !IsCavern(scene) && !((IsInn(scene) || IsPalace(scene) || IsAbbey(scene)) &&
                LevelGeometryOverlay.HasRoom(scene, channel));
            return ShouldDraw(fps, enclosed, scene.SkyMap != null);
        }

        // Only the outdoor streets after the inn use this light preset.
        // Read the original colours, independent of temporary spell intensity.
        private static bool NightStreet(GameScene scene)
        {
            if (!String.Equals(scene.Name, "havindr_s3", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(scene.Name, "havindr_s4", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(scene.Name, "havindr_s6", StringComparison.OrdinalIgnoreCase)) return false;
            GameScene.LightSettings[] lights = scene.DirectionalLightSettings;
            return lights != null && lights.Length == 1 &&
                Vector3.DistanceSquared(lights[0].AmbientColor, new Vector3(.135f,.135f,.315f)) <= .00001f &&
                Vector3.DistanceSquared(lights[0].DiffuseColor, new Vector3(.14f,.14f,.20f)) <= .00001f;
        }

        // The three campaign maps use torchlight or very dim directional
        // lighting. Check their model files once, when the sky resource opens.
        private static WeakReference lastNiflheim;
        private static bool lastNiflheimStock;
        internal static bool Niflheim(GameScene scene, GameType mode)
        {
            if (scene == null || mode != GameType.Campaign || scene.Indoors) return false;
            if (lastNiflheim != null && Object.ReferenceEquals(lastNiflheim.Target, scene)) return lastNiflheimStock;
            string asset, digest;
            if (String.Equals(scene.Name, "nh_s1", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s1.xnb";
                digest = "9960656D527467ED9CCEFAD2056D03300AD81E6C0EB4594E746D9FF89BD27CC2";
            }
            else if (String.Equals(scene.Name, "nh_s2", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s2.xnb";
                digest = "B97614D4C957FC30B1B0F6257DBFA636A46D1F22E169D8EBA93F79DACE0E87A6";
            }
            else if (String.Equals(scene.Name, "nh_s3BF", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s3BF.xnb";
                digest = "580C51D00D362E12D57AFA5CF84E71DDD7B0F92A14E6FDE701F27612022F4647";
            }
            else return false;
            // Both the light pass and the sky need the same check. Never
            // reopen a modified file on every frame or retain the level.
            lastNiflheim = new WeakReference(scene);
            lastNiflheimStock = false;
            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
                lastNiflheimStock = model != null && SceneEnclosureSource.Matches(root, scene.Content.RootDirectory,
                    model.GetValue(scene) as string, asset) && StockFile(Path.Combine(root, asset), digest);
                return lastNiflheimStock;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static TextureCube NightSky(GameScene scene, bool underworld)
        {
            if (!underworld && !(scene.Indoors ? IsInn(scene) || IsPalace(scene) : NightStreet(scene))) return null;
            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                if (!StockFile(Path.Combine(root, "Content/" + NightAsset + ".xnb"), NightHash)) return null;
                TextureCube map = scene.Content.Load<TextureCube>(NightAsset);
                return map != null && !map.IsDisposed ? map : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (Microsoft.Xna.Framework.Content.ContentLoadException) { return null; }
        }

        internal const string Shader = @"
float4x4 InverseViewProjection;
float3 CameraPosition;
float2 HalfPixel;
#ifdef RUINS_CAVERN
texture RockMap;
sampler2D RockSampler : register(s0) = sampler_state {
    Texture = <RockMap>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Wrap; AddressV = Wrap;
};
#else
texture SkyCube;
samplerCUBE SkySampler = sampler_state {
    Texture = <SkyCube>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Clamp; AddressV = Clamp; AddressW = Clamp;
};
#endif
#ifdef HIGHLANDS_COAST
float WaveTime;
texture WaterNormals;
sampler2D WaveSampler : register(s1) = sampler_state {
    Texture = <WaterNormals>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Wrap; AddressV = Wrap;
};
#ifdef HIGHLANDS_AIRSHIP
float4x4 WorldToWater;
float3 ViewForward;
float3 FlightSea(float3 direction, float3 localRay) {
    // Each XNB panel is 1000 m long. Its own -70 plane tilts and moves
    // with crash/land. Wrap local Z where the next panel takes over.
    float3 eye = mul(float4(CameraPosition,1),WorldToWater).xyz;
    float distance = max(.01,eye.y+70) / max(.012,-localRay.y);
    float2 q = eye.xz + distance*localRay.xz;
    q.y = frac(q.y*.001)*1000;
    float2 uv = float2(2.404675,43.11741)-q*.08523482;
    float2 ripple = tex2D(WaveSampler,uv + float2(-.77931,.29752)*WaveTime).rg - .5;
    float2 swell = tex2D(WaveSampler,uv*.22 + float2(.462069,-.364)*WaveTime).rg - .5;
    float glint = dot(ripple + .65*swell,float2(.017,.012));
    float3 sea = float3(.104,.211,.268) + glint*float3(.74,1,1.08);
    // hl_s2.xml uses camera-depth fog from 230 to 480 m.
    float depth = distance*dot(direction,ViewForward);
    float fog = saturate((depth-230)/250);
    sea = lerp(sea,float3(.305,.315,.462),fog);
    return lerp(sea,float3(.333,.397,.443),smoothstep(455,830,depth));
}
#else
#ifdef HIGHLANDS_CLIFF
float4 CliffProfile; // shoreline normal (XZ), intercept, depth
#endif
// Native world-to-UV fits. The last component is the material's V speed.
#ifdef HIGHLANDS_BOSS
static const float4 WaterU = float4(-.02370056,-.03711530,-2.38395627,.08264);
static const float4 WaterV = float4( .03711530,-.02370055,-12.28466605,-.01076);
#else
static const float4 WaterU = float4(.063988,.035128,1.524169,.12396);
static const float4 WaterV = float4(-.035296,.064243,12.302573,.00034);
#endif
float3 Offshore(float3 ray) {
#ifdef HIGHLANDS_CLIFF
    float depth = CliffProfile.w;
#elif defined(HIGHLANDS_BOSS)
    float depth = 26.32443;
#else
    float depth = 20.16378;
#endif
    float distance = max(.01,CameraPosition.y + depth) / max(.012,-ray.y);
    float2 q = CameraPosition.xz + distance*ray.xz;
    float2 uv = float2(dot(q,WaterU.xy) + WaterU.z,dot(q,WaterV.xy) + WaterV.z);
    float2 ripple = tex2D(WaveSampler,uv + float2(0,WaterU.w)*WaveTime).rg - .5;
    float2 swell = tex2D(WaveSampler,uv*.29 + float2(0,WaterV.w)*WaveTime).rg - .5;
    float glint = dot(ripple + .8*swell,float2(.036,.024));
    float3 sea = lerp(float3(.272,.372,.433),float3(.233,.331,.386),
                      smoothstep(.205,.585,-ray.y));
    sea += glint*float3(.83,1,1.14)*smoothstep(.028,.16,-ray.y);
    sea = lerp(float3(.333,.397,.443),sea,smoothstep(.0,.175,-ray.y));
#ifdef HIGHLANDS_CLIFF
    // No original mesh to match. The inland end of the inlet under
    // the bridge recedes into cooler haze. Coordinates stay world-fixed.
    float channel = smoothstep(-16,1,dot(q,CliffProfile.xy)-CliffProfile.z);
    float mist = .5 + .21*sin(dot(q,float2(.104,.058))) + .12*sin(dot(q,float2(-.147,.169)));
    float3 gorge = lerp(float3(.106,.164,.177),float3(.209,.267,.296),mist);
    return lerp(gorge,sea,channel);
#elif defined(HIGHLANDS_BOSS)
    return sea;
#else
    // Along the long eastern rim the original water's Color0 weight
    // drops northwards. Match it locally, keeping the open sea unchanged.
    float shelf = smoothstep(0,179,-q.y)*(1-smoothstep(170,205,-q.y));
    shelf *= 1-smoothstep(0,60,abs(q.x+.3421*q.y-98.78));
    return sea*(1-shelf*float3(.112,.110,.113));
#endif
}
#endif
#endif
#ifdef SWAMP_ABBEY
// Distances to two jambs in world space. Keep the sky at depth one:
// surviving bars, window animations, trees and passing ghouls win Z.
float AbbeyGap(float3 direction, float3 centre, float2 normal, float2 extent) {
    float3 toCentre = centre - CameraPosition;
    float span = dot(toCentre.xz,normal);
    float slope = dot(direction.xz,normal);
    float3 offset = direction*span - toCentre*slope;
    float2 room = extent*slope - abs(float2(dot(offset.xz,float2(-normal.y,normal.x)),offset.y));
    return min(min(span,slope-.00001),min(room.x,room.y));
}
#endif
#if defined(SWAMP_STAIR) || defined(SWAMP_THRONE)
// Signed clearance at the centre plane of the bars. Scale both distances
// by the outgoing ray slope, avoiding division at grazing angles.
float TowerArch(float span, float slope, float width, float height) {
    float jamb = min(1.16*slope-width,2.55*slope-abs(height));
    float arch = min(2.61*slope-.60*width,3.43*slope-1.65*width)-height;
    return min(min(span,slope-.00001),min(jamb,arch));
}
float TowerWindow(float3 p, float3 d, float2 normal) {
    float slope = dot(d.xz,normal);
    float span = -dot(p.xz,normal);
    float3 q = p*slope + d*span;
    return TowerArch(span,slope,abs(dot(q.xz,float2(-normal.y,normal.x))),q.y);
}
#ifdef SWAMP_THRONE
// Root 2, four identical bays down the aisle and three in the apse.
float TowerSide(float3 p, float3 d) {
    float span = p.x + 4.466;
    float slope = -d.x;
    float2 q = (p.yz-float2(5.085,-.2384))*slope + d.yz*span;
    float4 w = abs(q.y + (5.30102*slope)*float4(0,1,2,3));
    float result = TowerArch(span,slope,min(min(w.x,w.y),min(w.z,w.w)),q.x);
    result = max(result,TowerWindow(p-float3(-8.901,5.211,-27.655),d,float2(-1,0)));
    result = max(result,TowerWindow(p-float3(-6.188,5.150,-34.153),d,float2(-.70710678,-.70710678)));
    return max(result,TowerWindow(p-float3(-6.252,5.137,-21.157),d,float2(-.70710678,.70710678)));
}
#endif
#endif
struct VOut { float4 Position : POSITION0; float2 UV : TEXCOORD0; };
VOut VS(float3 position : POSITION0, float2 uv : TEXCOORD0) {
    VOut o; o.Position=float4(position.xy+HalfPixel,1,1); o.UV=uv; return o;
}
#ifdef SWAMP_STAIR
float4 PS(VOut input, out float skyZ : DEPTH0) : COLOR0 {
#else
float4 PS(VOut input) : COLOR0 {
#endif
    float4 farPoint=mul(float4(input.UV.x*2-1,1-input.UV.y*2,1,1),InverseViewProjection);
    float3 direction=normalize(farPoint.xyz/farPoint.w-CameraPosition);
#if defined(SWAMP_STAIR) || defined(SWAMP_THRONE)
#ifdef SWAMP_STAIR
    // Roots 10 and 11. The upper bevel is a wall, not part of this opening.
    clip(TowerWindow(CameraPosition-float3(12.30,6.81,-29.85),direction,float2(0,-1)));
    // Root 2 is a black floor at Y=0 extending far outside the castle.
    // Intersect Y=.075 in projected depth, after the window clip. Upward
    // rays stay at 1. The sill and bars are above Y=4 and still win Z.
    float gap = farPoint.y - .075*farPoint.w;
    float rise = .075*InverseViewProjection._34 - InverseViewProjection._32;
    skyZ = saturate(1 + gap/max(.001,rise));
#else
    // Invert the 45 degree room transform and VladHall's mirrored bay placement.
    float3 p = float3(CameraPosition.x+CameraPosition.z,CameraPosition.y,CameraPosition.z-CameraPosition.x);
    float3 d = float3(direction.x+direction.z,direction.y,direction.z-direction.x);
    p.xz *= .70710678;
    d.xz *= .70710678;
    clip(max(TowerSide(p,d),TowerSide(float3(.489-p.x,p.y+.042,p.z),float3(-d.x,d.yz))));
#endif
    // Sample only the cloud bank, never the green lower hemisphere.
    // A fixed slate tint leaves both lightning and exposure to the scene.
    float3 cloudRay = float3(direction.x,max(.095,.35+.68*direction.y),direction.z);
    float cloud = texCUBE(SkySampler,cloudRay).r;
    float3 storm = lerp(float3(.072,.093,.145),float3(.236,.265,.334),smoothstep(.285,.965,cloud));
    return float4(lerp(float3(.058,.071,.110),storm,smoothstep(-.30,.025,direction.y)),1);
#elif defined(NIFLHEIM_NIGHT)
    // The paths sit near Y=0. Centre the mist on that plane at the midpoint
    // of the shared 200..280 m fog interval. Leave the drop below the islands open.
    float h = direction.y + clamp(CameraPosition.y,-1,6)/240;
    float below = min(h,0);
    float3 mist = lerp(float3(.012,.014,.026),float3(.076,.087,.123),1.0/(1+16*below*below));
    float3 stars = texCUBE(SkySampler,direction).rgb*.48 + float3(.013,.015,.022);
    return float4(lerp(mist,stars,smoothstep(.02,.33,h)),1);
#elif defined(RUINS_CAVERN)
    // Intersect a world-fixed ellipsoid outside the textured ruins.
    // Only the colour lookup uses this point. The quad stays at depth 1.
    float3 scale = 1.0 / float3(182,66,156);
    float3 origin = (CameraPosition + float3(8,8,65))*scale;
    float3 ray = direction*scale;
    float a = dot(ray,ray), b = dot(origin,ray);
    float travel = (sqrt(max(0,b*b+a*(1-dot(origin,origin))))-b)/a;
    float3 place = CameraPosition + travel*direction;
    float3 n = (origin + travel*ray)*(66*scale);
    float3 w = n*n; w *= w; w /= dot(w,float3(1,1,1));
    float3 q = place/42 + (tex2D(RockSampler,place.xz/174).r-.2)*float3(.31,.53,-.42);
    float3 rock = tex2D(RockSampler,q.zy).rgb*w.x + tex2D(RockSampler,q.xz).rgb*w.y
                + tex2D(RockSampler,q.xy).rgb*w.z;
    // The directional lights supply grey .2 diffuse and (.5,.1,0)
    // ambient. Keep the high vault dim and the XML fog hue low down.
    float heat = 1-smoothstep(-7,55,place.y);
    float3 light = .12 + float3(.5,.1,0)*(.44+.56*heat);
    float haze = heat*(.045+.075*smoothstep(220,260,travel));
    return float4(rock*light + float3(1,.3,.1)*haze,1);
#else
#ifdef SWAMP_ABBEY
    // Root 18 / window1 and root 19 / window2. The other windows stay closed.
    float west = AbbeyGap(direction,float3(-8.5093,6.709,-29.4777),float2(-.939693,-.342020),float2(2.05,3.38));
    float north = AbbeyGap(direction,float3(-2.6904,6.687,-36.3322),float2(-.252626,-.967564),float2(1.07,3.32));
    // The broken battlement is L-shaped. Bound it in local X,Y,Z (20 degrees).
    float2 axisX = float2(.93969262,.34202014);
    float2 axisZ = float2(-.34202014,.93969262);
    float3 local = float3(dot(CameraPosition.xz,axisX),CameraPosition.y,dot(CameraPosition.xz,axisZ));
    float3 ray = float3(dot(direction.xz,axisX),direction.y,dot(direction.xz,axisZ));
    float3 inv = (2*step(0,ray)-1)/max(abs(ray),.000001);
    float3 a0 = (float3(-16.96,6.65,-18.25)-local)*inv;
    float3 a1 = (float3(-12.02,13.43,-10.36)-local)*inv;
    float3 lo = min(a0,a1), hi = max(a0,a1);
    float enter = max(0,max(lo.x,max(lo.y,lo.z)));
    float leave = min(hi.x,min(hi.y,hi.z));
    clip(max(max(west,north),min(direction.y,leave-enter)));
#endif
#ifdef HAVINDR_PALACE
    // Root 0, east window. Test the inner jamb in the hall's -20 degree
    // frame without dividing by the ray slope. The lower pit remains dark.
    float2 wallX = float2(.93969262,-.34202014);
    float2 wallZ = float2(.34202014,.93969262);
    float dx = dot(direction.xz,wallX);
    float span = 21.396 - dot(CameraPosition.xz,wallX);
    float2 offset = float2(CameraPosition.y-3.35,dot(CameraPosition.xz,wallZ)+53.795);
    float2 hit = offset*dx + span*float2(direction.y,dot(direction.xz,wallZ));
    clip(float4(dx-.00001,span,float2(2.82,2.10)*dx-abs(hit)));
#endif
    // The lower half of SkyCubeClouds_0 is a flat green field. Reuse its
    // clouds above the horizon at the exposure of the deferred colour target.
    float h = direction.y;
#ifdef HAVINDR_NIGHT
    // Native stars above a cool, hazy horizon. The bottom face is black.
    float3 stars = texCUBE(SkySampler,direction).rgb*.58 + float3(.017,.020,.027);
    float3 sky = lerp(float3(.126,.148,.218),stars,smoothstep(.02,.34,h));
#else
    float3 clouds = texCUBE(SkySampler,direction).rgb * float3(.465,.485,.50);
    float3 sky = lerp(float3(.365,.415,.452),clouds,smoothstep(.02,.34,h));
#endif

#ifdef HIGHLANDS_AIRSHIP
    float3 localRay = mul(float4(direction,0),WorldToWater).xyz;
    float edge = max(.0015,.65*fwidth(localRay.y));
    sky = lerp(sky,FlightSea(direction,localRay),smoothstep(-edge,edge,-localRay.y));
#else
    // World-space silhouettes stay fixed as the viewer turns. Use XZ directly
    // so the pattern joins around the full circle without an azimuth seam.
    float2 a = direction.xz * rsqrt(max(.0001,dot(direction.xz,direction.xz)));
    float broad = sin(dot(a,float2(8,5))) + .46*sin(dot(a,float2(-13,19)));
    float ridge = .105 + .032*broad - abs(.023*sin(dot(a,float2(34,-22)))
                + .012*sin(dot(a,float2(52,71)))) + .005*sin(dot(a,float2(93,-136)));
    float bank = .028 + .013*sin(dot(a,float2(-7,16)))
               + .006*sin(dot(a,float2(27,44))) + .003*sin(dot(a,float2(126,-94)));
#ifdef HIGHLANDS_COAST
    // The sea runs along the east cliff and around the northern headland.
    // Fade the silhouettes down to sea level along the two coast tangents.
    float2 bearing = CameraPosition.xz + a*275;
#ifdef HIGHLANDS_CLIFF
    float seaward = dot(bearing,CliffProfile.xy) - CliffProfile.z;
#elif defined(HIGHLANDS_BOSS)
    // Keep the mountain backdrop inland. Include the northern tip
    // of the finite water mesh when seen from the eastern fence.
    float seaward = max(bearing.x-54,min(-bearing.y-166,bearing.x));
#else
    float seaward = max(bearing.x + .5*bearing.y,-bearing.y-180);
#endif
    float coast = smoothstep(-30,4,seaward);
    ridge = lerp(ridge,-.012,coast);
    bank = lerp(bank,-.012,coast);
#endif
    float edge = max(.0015,.65*fwidth(h));
    float3 farHill = lerp(float3(.226,.289,.326),float3(.293,.350,.389),
                          smoothstep(.01,.16,h));
#ifdef HAVINDR_NIGHT
    farHill *= float3(.253,.265,.345);
#endif
    sky = lerp(sky,farHill,smoothstep(-edge,edge,ridge-h));
    float3 lowHill = lerp(float3(.095,.140,.158),float3(.165,.228,.244),
                          smoothstep(-.036,.046,h));
#ifdef HAVINDR_NIGHT
    lowHill *= float3(.282,.285,.358);
#endif
    sky = lerp(sky,lowHill,smoothstep(-edge,edge,bank-h));
#ifdef HIGHLANDS_COAST
#ifdef HIGHLANDS_CLIFF
    // Keep the inland horizon, then blend into haze below the ridge.
    coast = max(coast,smoothstep(.075,.29,-h));
#endif
    sky = lerp(sky,Offshore(direction),coast*smoothstep(-edge,edge,-h));
#endif
#endif
    return float4(sky,1);
#endif
}
#ifdef DALE_MIST
float4x4 MistViewProjection;
float MistTime;
struct MistOut { float4 Position : POSITION0; float4 World : TEXCOORD0; };
MistOut MistVS(float3 point : POSITION0, float2 uv : TEXCOORD0) {
    MistOut o;
    o.Position = mul(float4(point,1),MistViewProjection);
    o.World = float4(point,uv.x);
    return o;
}
float4 MistPS(MistOut input) : COLOR0 {
    float3 p = input.World.xyz;
    // Sample the original cloud field in world space. A slow breeze moves
    // only the wisps, never the bank or its footprint as the player turns.
    float2 q = float2(.044*p.x-.37,.235*p.y+.28*input.World.w-.53);
    float wind = .12*sin(.18*MistTime);
    float cloud = texCUBE(SkySampler,float3(q.x+wind,1,q.y)).r;
    float curls = texCUBE(SkySampler,float3(q.y*2.7,1,-q.x*2.7+wind)).r;
    float density = saturate(.53*cloud+.26*curls+.11+.08*sin(p.x*.62+p.y*1.18+wind));
    float lift = 3.25 + 1.92*density + .38*sin(p.x*.62+wind);
    float base = smoothstep(.02,.78,input.World.w + (.34*density-.17)*sin(3.14159*input.World.w));
    float alpha = base*(1-smoothstep(1.48,lift,p.y));
    alpha *= smoothstep(-29,-18,p.x)*(1-smoothstep(21,26,p.x));
    float3 mist = lerp(float3(.211,.289,.323),float3(.331,.389,.419),density);
    return float4(mist,alpha);
}
#endif
technique Sky { pass P {
    VertexShader=compile vs_3_0 VS(); PixelShader=compile ps_3_0 PS();
    ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;
    AlphaBlendEnable=false; StencilEnable=false; CullMode=None;
}
#ifdef DALE_MIST
pass Mist {
    VertexShader=compile vs_3_0 MistVS(); PixelShader=compile ps_3_0 MistPS();
    ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;
    AlphaBlendEnable=true; BlendOp=Add; SrcBlend=SrcAlpha; DestBlend=InvSrcAlpha;
    ColorWriteEnable=7; AlphaTestEnable=false; StencilEnable=false; CullMode=None;
}
#endif
}
";

        private SkyBackground(GameScene scene, GraphicsDevice graphics, TextureCube nightCube, Texture2D rock, bool underworld)
        {
            cube = nightCube;
            bool night = cube != null;
            if (!night && rock == null)
            {
                string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content/" + CubeAsset + ".xnb");
                if (!StockFile(file, CubeHash.ToUpperInvariant()))
                    throw new InvalidOperationException("Original fallback sky cube changed");
                cube = scene.Content.Load<TextureCube>(CubeAsset);
            }
            try
            {
                Texture2D normal;
                ocean = Coast(scene, out normal, out secondPanel);
                Vector4 profile = Vector4.Zero;
                if (ocean == null) normal = CliffWaves(scene, out profile);
                cliffCoast = ocean == null && normal != null;
                string source = normal == null ? Shader : "#define HIGHLANDS_COAST 1\n" + Shader;
                if (rock != null) source = "#define RUINS_CAVERN 1\n" + source;
                if (night) source = (underworld ? "#define NIFLHEIM_NIGHT 1\n" : "#define HAVINDR_NIGHT 1\n") + source;
                if (IsTower(scene))
                    source = (String.Equals(scene.Name, "sw_s6", StringComparison.OrdinalIgnoreCase)
                        ? "#define SWAMP_STAIR 1\n" : "#define SWAMP_THRONE 1\n") + source;
                if (IsAbbey(scene)) source = "#define SWAMP_ABBEY 1\n" + source;
                if (night && IsPalace(scene)) source = "#define HAVINDR_PALACE 1\n" + source;
                if (cliffCoast) source = "#define HIGHLANDS_CLIFF 1\n" + source;
                if (ocean != null && BossCoast(scene)) source = "#define HIGHLANDS_BOSS 1\n" + source;
                if (secondPanel != null) source = "#define HIGHLANDS_AIRSHIP 1\n" + source;
                daleMist = DaleMist(scene);
                if (daleMist != null) source = "#define DALE_MIST 1\n" + source;
                CompiledEffect compiled = Effect.CompileEffectFromSource(source, null, null,
                    CompilerOptions.None, TargetPlatform.Windows);
                if (!compiled.Success) throw new InvalidOperationException(compiled.ErrorsAndWarnings);
                effect = new Effect(graphics, compiled.GetEffectCode(), CompilerOptions.None, null);
                if (rock != null) effect.Parameters["RockMap"].SetValue(rock);
                else effect.Parameters["SkyCube"].SetValue(cube);
                if (normal != null) effect.Parameters["WaterNormals"].SetValue(normal);
                if (cliffCoast) effect.Parameters["CliffProfile"].SetValue(profile);
                declaration = new VertexDeclaration(graphics, VertexPositionTexture.VertexElements);
            }
            catch { Dispose(); throw; }
        }

        internal static bool ShouldDraw(bool fps, bool indoors, bool authoredSky)
        {
            return fps && !indoors && !authoredSky;
        }

        internal static Vector3 ScreenRay(float u, float v, Matrix view, Matrix projection)
        {
            Matrix inverse = Matrix.Invert(view * projection);
            Vector4 far = Vector4.Transform(new Vector4(u*2-1,1-v*2,1,1), inverse);
            Matrix world = Matrix.Invert(view);
            return Vector3.Normalize(new Vector3(far.X/far.W,far.Y/far.W,far.Z/far.W)-world.Translation);
        }

        // Injected at Scene.DrawAdditive entry: after native sky/deferred, before particles.
        public static void Draw(Scene renderedScene, DataChannel channel)
        {
            try
            {
                PlayState state = GameStateManager.Instance.CurrentState as PlayState;
                GameScene scene = state == null || state.Level == null ? null : state.Level.CurrentScene;
                bool active = state != null && state.Initialized && !state.IsPaused &&
                    Object.ReferenceEquals(state.Scene, renderedScene) && channel != DataChannel.None &&
                    Object.ReferenceEquals(state.Camera, renderedScene.Camera) &&
                    scene != null && CanDrawScene(RuntimeHooks.RenderActive, scene, channel, state.GameType);
                if (!active) { slot.Clear(); return; }
                GraphicsDevice graphics = Magicka.Game.Instance.GraphicsDevice;
                SkyBackground sky = slot.Get(scene, graphics, true,
                    delegate {
                        bool underworld = Niflheim(scene, state.GameType);
                        TextureCube nightCube = NightSky(scene, underworld);
                        Texture2D rock = IsCavern(scene) ? CavernRock(scene) : null;
                        if (scene.Indoors && nightCube == null && rock == null && !IsAbbey(scene) && !IsTower(scene)) return null;
                        return new SkyBackground(scene, graphics, nightCube, rock, underworld);
                    });
                if (sky != null) sky.Render(graphics, renderedScene.Camera, channel, (float)state.PlayTime);
            }
            catch (Exception error)
            {
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.geometry.log"), DateTime.UtcNow.ToString("u") + " sky: " + error + Environment.NewLine); }
                catch { }
            }
        }

        private void Render(GraphicsDevice graphics, Camera camera, DataChannel channel, float playTime)
        {
            Matrix view, projection;
            camera.GetViewMatrix(channel, out view);
            camera.GetProjectionMatrix(channel, out projection);
            effect.Parameters["InverseViewProjection"].SetValue(Matrix.Invert(view * projection));
            effect.Parameters["CameraPosition"].SetValue(Matrix.Invert(view).Translation);
            effect.Parameters["HalfPixel"].SetValue(new Vector2(-1f/graphics.Viewport.Width, 1f/graphics.Viewport.Height));
            if (daleMist != null)
            {
                effect.Parameters["MistViewProjection"].SetValue(view * projection);
                effect.Parameters["MistTime"].SetValue(playTime);
            }
            if (ocean != null)
            {
                float waveTime = (float)WaterTime.GetValue(ocean);
                if (secondPanel != null)
                {
                    Matrix world = Matrix.Invert(view);
                    Matrix local = Matrix.Identity;
                    float nearest = float.MaxValue;
                    FlightPanel(ocean,channel,world.Translation,ref nearest,ref local,ref waveTime);
                    FlightPanel(secondPanel,channel,world.Translation,ref nearest,ref local,ref waveTime);
                    effect.Parameters["WorldToWater"].SetValue(local);
                    effect.Parameters["ViewForward"].SetValue(world.Forward);
                }
                effect.Parameters["WaveTime"].SetValue(waveTime);
            }
            else if (cliffCoast) effect.Parameters["WaveTime"].SetValue(playTime);
            VertexDeclaration previous = graphics.VertexDeclaration;
            // XNA 3.1 SaveStateMode does not restore bound textures; leaving the
            // sky cube on sampler 0 tints later additive billboards (quest "!").
            Texture previousTexture = graphics.Textures[0];
            Texture previousWave = ocean == null && !cliffCoast ? null : graphics.Textures[1];
            bool begun = false;
            try
            {
                graphics.VertexDeclaration = declaration;
                effect.Begin(SaveStateMode.SaveState);
                begun = true;
                foreach (EffectPass pass in effect.CurrentTechnique.Passes)
                {
                    pass.Begin();
                    try
                    {
                        if (daleMist != null && pass.Name == "Mist")
                            graphics.DrawUserPrimitives<VertexPositionTexture>(PrimitiveType.TriangleList,
                                daleMist, 0, daleMist.Length/3);
                        else graphics.DrawUserPrimitives<VertexPositionTexture>(PrimitiveType.TriangleStrip, quad, 0, 2);
                    }
                    finally { pass.End(); }
                }
            }
            finally
            {
                // Even if XNA Effect.End throws while unwinding a failed pass,
                // restore the declarations and texture used by later native
                // additive objects (including the quest marker material).
                try { if (begun) effect.End(); }
                finally
                {
                    try { graphics.VertexDeclaration = previous; }
                    finally
                    {
                        try { graphics.Textures[0] = previousTexture; }
                        finally { if (ocean != null || cliffCoast) graphics.Textures[1] = previousWave; }
                    }
                }
            }
        }

        public void Dispose()
        {
            if (effect != null) { effect.Dispose(); effect = null; }
            if (declaration != null) { declaration.Dispose(); declaration = null; }
        }
    }
}
