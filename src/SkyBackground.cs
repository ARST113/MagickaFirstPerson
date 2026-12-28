using System;
using System.IO;
using System.Security.Cryptography;
using Magicka.GameLogic.GameStates;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;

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

        internal const string Shader = @"
float4x4 InverseViewProjection;
float3 CameraPosition;
float2 HalfPixel;
texture SkyCube;
samplerCUBE SkySampler = sampler_state {
    Texture = <SkyCube>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Clamp; AddressV = Clamp; AddressW = Clamp;
};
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

    // World-space silhouettes stay fixed as the viewer turns. Use XZ directly
    // so the pattern joins around the full circle without an azimuth seam.
    float2 a = direction.xz * rsqrt(max(.0001,dot(direction.xz,direction.xz)));
    float broad = sin(dot(a,float2(8,5))) + .46*sin(dot(a,float2(-13,19)));
    float ridge = .105 + .032*broad - abs(.023*sin(dot(a,float2(34,-22)))
                + .012*sin(dot(a,float2(52,71)))) + .005*sin(dot(a,float2(93,-136)));
    float bank = .028 + .013*sin(dot(a,float2(-7,16)))
               + .006*sin(dot(a,float2(27,44))) + .003*sin(dot(a,float2(126,-94)));
    float edge = max(.0015,.65*fwidth(h));
    float3 farHill = lerp(float3(.226,.289,.326),float3(.293,.350,.389),
                          smoothstep(.01,.16,h));
    sky = lerp(sky,farHill,smoothstep(-edge,edge,ridge-h));
    float3 lowHill = lerp(float3(.095,.140,.158),float3(.165,.228,.244),
                          smoothstep(-.036,.046,h));
    sky = lerp(sky,lowHill,smoothstep(-edge,edge,bank-h));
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
                CompiledEffect compiled = Effect.CompileEffectFromSource(Shader, null, null,
                    CompilerOptions.None, TargetPlatform.Windows);
                if (!compiled.Success) throw new InvalidOperationException(compiled.ErrorsAndWarnings);
                effect = new Effect(graphics, compiled.GetEffectCode(), CompilerOptions.None, null);
                effect.Parameters["SkyCube"].SetValue(cube);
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
            VertexDeclaration previous = graphics.VertexDeclaration;
            // XNA 3.1 SaveStateMode does not restore bound textures; leaving the
            // sky cube on sampler 0 tints later additive billboards (quest "!").
            Texture previousTexture = graphics.Textures[0];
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
                    finally { graphics.Textures[0] = previousTexture; }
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
