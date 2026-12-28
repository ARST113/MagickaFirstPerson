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

        // Only the original Highlands coast and the two moving airship
        // water panels have been fitted. Leave ponds and fords untouched.
        private const string CoastModel = "Content/Levels/Highlands/hl_s1.xnb";
        private const string CoastHash = "61F1416490655361698E12375F47775C936F8FC9352310D5B725233E4AF73147";
        private static readonly FieldInfo WaterTime = typeof(Water).GetField("mTime",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly Water ocean;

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

        private static Water Coast(GameScene scene, out Texture2D normal, out Water second)
        {
            normal = null;
            second = null;
            bool flight = String.Equals(scene.Name, "hl_s2", StringComparison.OrdinalIgnoreCase);
            if ((!flight && !String.Equals(scene.Name, "hl_s1", StringComparison.OrdinalIgnoreCase)) ||
                WaterTime == null || WaterTime.FieldType != typeof(float) || scene.LevelModel == null)
                return null;
            string asset = flight ? FlightModel : CoastModel;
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
            string path = Path.Combine(root, asset);
            if (!File.Exists(path)) return null;
            using (SHA256 hash = SHA256.Create())
            using (Stream stream = File.OpenRead(path))
                if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") != (flight ? FlightHash : CoastHash)) return null;
            RenderDeferredLiquidEffect liquid = source.GetValue(water) as RenderDeferredLiquidEffect;
            if (liquid == null || liquid.IsDisposed) return null;
            normal = liquid.WaterNormalMap;
            if (normal == null || normal.IsDisposed) return null;
            if (flight) second = (Water)waters[1];
            return water;
        }

        internal const string Shader = @"
float4x4 InverseViewProjection;
float3 CameraPosition;
float2 HalfPixel;
texture SkyCube;
samplerCUBE SkySampler = sampler_state {
    Texture = <SkyCube>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Clamp; AddressV = Clamp; AddressW = Clamp;
};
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
float3 Offshore(float3 ray) {
    // Intersect the actual XNB water level. Clamp only within the haze.
    float distance = max(.01,CameraPosition.y + 20.16378) / max(.012,-ray.y);
    float2 q = CameraPosition.xz + distance*ray.xz;
    // Least-squares fit to the original 23,303 UVs. Keep both wave
    // velocities from the liquid material and borrow its animation clock.
    float2 uv = float2(dot(q,float2(.063988,.035128)) + 1.524169,
                       dot(q,float2(-.035296,.064243)) + 12.302573);
    float2 ripple = tex2D(WaveSampler,uv + float2(0,.12396)*WaveTime).rg - .5;
    float2 swell = tex2D(WaveSampler,uv*.29 + float2(0,.00034)*WaveTime).rg - .5;
    float glint = dot(ripple + .8*swell,float2(.036,.024));
    float3 sea = lerp(float3(.272,.372,.433),float3(.233,.331,.386),
                      smoothstep(.205,.585,-ray.y));
    sea += glint*float3(.83,1,1.14)*smoothstep(.028,.16,-ray.y);
    // Along the long eastern rim the original water's Color0 weight
    // drops northwards. Match it locally, keeping the open sea unchanged.
    float shelf = smoothstep(0,179,-q.y)*(1-smoothstep(170,205,-q.y));
    shelf *= 1-smoothstep(0,60,abs(q.x+.3421*q.y-98.78));
    sea = lerp(float3(.333,.397,.443),sea,smoothstep(.0,.175,-ray.y));
    return sea*(1-shelf*float3(.112,.110,.113));
}
#endif
#endif
struct VOut { float4 Position : POSITION0; float2 UV : TEXCOORD0; };
VOut VS(float3 position : POSITION0, float2 uv : TEXCOORD0) {
    VOut o; o.Position=float4(position.xy+HalfPixel,1,1); o.UV=uv; return o;
}
float4 PS(VOut input) : COLOR0 {
    float4 farPoint=mul(float4(input.UV.x*2-1,1-input.UV.y*2,1,1),InverseViewProjection);
    float3 direction=normalize(farPoint.xyz/farPoint.w-CameraPosition);
    // The lower half of SkyCubeClouds_0 is a flat green field. Reuse its
    // clouds above the horizon at the exposure of the deferred colour target.
    float h = direction.y;
    float3 clouds = texCUBE(SkySampler,direction).rgb * float3(.465,.485,.50);
    float3 sky = lerp(float3(.365,.415,.452),clouds,smoothstep(.02,.34,h));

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
    float seaward = max(bearing.x + .5*bearing.y,-bearing.y-180);
    float coast = smoothstep(-30,4,seaward);
    ridge = lerp(ridge,-.012,coast);
    bank = lerp(bank,-.012,coast);
#endif
    float edge = max(.0015,.65*fwidth(h));
    float3 farHill = lerp(float3(.226,.289,.326),float3(.293,.350,.389),
                          smoothstep(.01,.16,h));
    sky = lerp(sky,farHill,smoothstep(-edge,edge,ridge-h));
    float3 lowHill = lerp(float3(.095,.140,.158),float3(.165,.228,.244),
                          smoothstep(-.036,.046,h));
    sky = lerp(sky,lowHill,smoothstep(-edge,edge,bank-h));
#ifdef HIGHLANDS_COAST
    sky = lerp(sky,Offshore(direction),coast*smoothstep(-edge,edge,-h));
#endif
#endif
    return float4(sky,1);
}
technique Sky { pass P {
    VertexShader=compile vs_3_0 VS(); PixelShader=compile ps_3_0 PS();
    ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;
    AlphaBlendEnable=false; StencilEnable=false; CullMode=None;
} }
";

        private SkyBackground(GameScene scene, GraphicsDevice graphics)
        {
            string file = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content"),
                CubeAsset + ".xnb");
            using (SHA256 hash = SHA256.Create())
            using (Stream input = File.OpenRead(file))
                if (BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "").ToLowerInvariant() != CubeHash)
                    throw new InvalidOperationException("Original fallback sky cube changed");
            cube = scene.Content.Load<TextureCube>(CubeAsset);
            try
            {
                Texture2D normal;
                ocean = Coast(scene, out normal, out secondPanel);
                string source = ocean == null ? Shader : "#define HIGHLANDS_COAST 1\n" + Shader;
                if (secondPanel != null) source = "#define HIGHLANDS_AIRSHIP 1\n" + source;
                CompiledEffect compiled = Effect.CompileEffectFromSource(source, null, null,
                    CompilerOptions.None, TargetPlatform.Windows);
                if (!compiled.Success) throw new InvalidOperationException(compiled.ErrorsAndWarnings);
                effect = new Effect(graphics, compiled.GetEffectCode(), CompilerOptions.None, null);
                effect.Parameters["SkyCube"].SetValue(cube);
                if (ocean != null) effect.Parameters["WaterNormals"].SetValue(normal);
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
                    scene != null && ShouldDraw(RuntimeHooks.RenderActive, scene.Indoors, scene.SkyMap != null);
                if (!active) { slot.Clear(); return; }
                GraphicsDevice graphics = Magicka.Game.Instance.GraphicsDevice;
                SkyBackground sky = slot.Get(scene, graphics, true,
                    delegate { return new SkyBackground(scene, graphics); });
                if (sky != null) sky.Render(graphics, renderedScene.Camera, channel);
            }
            catch (Exception error)
            {
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.geometry.log"), DateTime.UtcNow.ToString("u") + " sky: " + error + Environment.NewLine); }
                catch { }
            }
        }

        private void Render(GraphicsDevice graphics, Camera camera, DataChannel channel)
        {
            Matrix view, projection;
            camera.GetViewMatrix(channel, out view);
            camera.GetProjectionMatrix(channel, out projection);
            effect.Parameters["InverseViewProjection"].SetValue(Matrix.Invert(view * projection));
            effect.Parameters["CameraPosition"].SetValue(Matrix.Invert(view).Translation);
            effect.Parameters["HalfPixel"].SetValue(new Vector2(-1f/graphics.Viewport.Width, 1f/graphics.Viewport.Height));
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
            VertexDeclaration previous = graphics.VertexDeclaration;
            // XNA 3.1 SaveStateMode does not restore bound textures; leaving the
            // sky cube on sampler 0 tints later additive billboards (quest "!").
            Texture previousTexture = graphics.Textures[0];
            Texture previousWave = ocean == null ? null : graphics.Textures[1];
            bool begun = false;
            try
            {
                graphics.VertexDeclaration = declaration;
                effect.Begin(SaveStateMode.SaveState);
                begun = true;
                foreach (EffectPass pass in effect.CurrentTechnique.Passes)
                {
                    pass.Begin();
                    try { graphics.DrawUserPrimitives<VertexPositionTexture>(PrimitiveType.TriangleStrip, quad, 0, 2); }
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
                        finally { if (ocean != null) graphics.Textures[1] = previousWave; }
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
