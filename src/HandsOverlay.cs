// Reticle and FPS interface for Magicka 1 XNA 3.1.
// The former F9 hands/staff were untextured 2-D placeholder polygons, not
// skinned game assets. Keep those polygons off-screen until the native
// weapon/arm candidate passes the live geometry and material probes.
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MagickaFirstPerson
{
    public static class HandsOverlay
    {
        private static GraphicsDevice sDevice;
        private static BasicEffect sEffect;
        private static VertexDeclaration sDeclaration;
        private static bool sDisabledAfterError;

        private static void Quad(List<VertexPositionColor> vertices,
            float x0, float y0, float x1, float y1, Color color)
        {
            Triangle(vertices, x0, y0, x1, y0, x1, y1, color);
            Triangle(vertices, x0, y0, x1, y1, x0, y1, color);
        }

        private static void Triangle(List<VertexPositionColor> vertices,
            float x0, float y0, float x1, float y1, float x2, float y2, Color color)
        {
            // XNA 3.1 orthographic near/far 0..1 maps camera-space negative Z
            // into the D3D 0..1 depth interval. Positive Z is clipped away.
            vertices.Add(new VertexPositionColor(new Vector3(x0, y0, -0.5f), color));
            vertices.Add(new VertexPositionColor(new Vector3(x1, y1, -0.5f), color));
            vertices.Add(new VertexPositionColor(new Vector3(x2, y2, -0.5f), color));
        }

        private static void DrawForeground(GraphicsDevice device)
        {
            Viewport viewport = device.Viewport;
            float width = viewport.Width;
            float height = viewport.Height;
            if (width < 320f || height < 240f) return;
            float sx = width / 1280f;
            float sy = height / 720f;
            bool casting = RuntimeHooks.HandsCasting;
            List<VertexPositionColor> geometry = new List<VertexPositionColor>(54);

            // F9 formerly drew twelve large flat forearm/staff quads. Those
            // near-black placeholders obscure the scene and cannot reproduce
            // the player's actual robe, staff or skeletal animation. The
            // crosshair remains available independent of the F9 toggle.

            // Unobtrusive crosshair for directional and area spell targeting.
            Color reticle = RuntimeHooks.AimCursor > 0 ? new Color(127, 249, 167) :
                casting ? new Color(143, 217, 246) : new Color(255, 246, 207);
            float cx = width * 0.5f, cy = height * 0.5f;
            float u = Math.Max(1f, Math.Min(sx, sy) * 2f);
            Color outline = new Color(17, 15, 13);
            Quad(geometry, cx - 11f*sx, cy-u-1, cx-3f*sx, cy+u+1, outline);
            Quad(geometry, cx + 3f*sx, cy-u-1, cx+11f*sx, cy+u+1, outline);
            Quad(geometry, cx-u-1, cy-11f*sy, cx+u+1, cy-3f*sy, outline);
            Quad(geometry, cx-u-1, cy+3f*sy, cx+u+1, cy+11f*sy, outline);
            Quad(geometry, cx - 10f * sx, cy - u, cx - 4f * sx, cy + u, reticle);
            Quad(geometry, cx + 4f * sx, cy - u, cx + 10f * sx, cy + u, reticle);
            Quad(geometry, cx - u, cy - 10f * sy, cx + u, cy - 4f * sy, reticle);
            Quad(geometry, cx - u, cy + 4f * sy, cx + u, cy + 10f * sy, reticle);

            if (sEffect == null || sEffect.IsDisposed || sDevice != device ||
                sDeclaration == null || sDeclaration.IsDisposed)
            {
                if (sEffect != null) sEffect.Dispose();
                if (sDeclaration != null) sDeclaration.Dispose();
                sEffect = new BasicEffect(device, null);
                sDeclaration = new VertexDeclaration(device, VertexPositionColor.VertexElements);
                sDevice = device;
                sEffect.World = Matrix.Identity;
                sEffect.View = Matrix.Identity;
                sEffect.VertexColorEnabled = true;
                sEffect.LightingEnabled = false;
                sEffect.TextureEnabled = false;
                sEffect.DiffuseColor = Vector3.One;
                sEffect.Alpha = 1f;
            }
            sEffect.Projection = Matrix.CreateOrthographicOffCenter(0, width, height, 0, 0, 1);

            RenderState state = device.RenderState;
            bool oldDepth = state.DepthBufferEnable;
            bool oldStencil = state.StencilEnable;
            bool oldDepthWrite = state.DepthBufferWriteEnable;
            bool oldBlend = state.AlphaBlendEnable;
            bool oldAlphaTest = state.AlphaTestEnable;
            bool oldScissor = state.ScissorTestEnable;
            CullMode oldCull = state.CullMode;
            FillMode oldFill = state.FillMode;
            ColorWriteChannels oldColorWrite = state.ColorWriteChannels;
            VertexDeclaration oldDeclaration = device.VertexDeclaration;
            Texture oldTexture = device.Textures[0];
            bool effectBegun = false;
            try
            {
                state.DepthBufferEnable = false;
                state.StencilEnable = false;
                device.VertexDeclaration = sDeclaration;
                state.DepthBufferWriteEnable = false;
                state.AlphaBlendEnable = false;
                state.AlphaTestEnable = false;
                state.ScissorTestEnable = false;
                state.CullMode = CullMode.None;
                state.FillMode = FillMode.Solid;
                state.ColorWriteChannels = ColorWriteChannels.All;
                sEffect.Begin(SaveStateMode.SaveState);
                effectBegun = true;
                foreach (EffectPass pass in sEffect.CurrentTechnique.Passes)
                {
                    pass.Begin();
                    try
                    {
                        device.DrawUserPrimitives<VertexPositionColor>(
                            PrimitiveType.TriangleList, geometry.ToArray(), 0, geometry.Count / 3);
                    }
                    finally { pass.End(); }
                }
            }
            finally
            {
                try
                {
                    if (effectBegun) sEffect.End();
                }
                finally
                {
                    state.DepthBufferEnable = oldDepth;
                    state.StencilEnable = oldStencil;
                    state.DepthBufferWriteEnable = oldDepthWrite;
                    state.AlphaBlendEnable = oldBlend;
                    state.AlphaTestEnable = oldAlphaTest;
                    state.ScissorTestEnable = oldScissor;
                    state.CullMode = oldCull;
                    state.FillMode = oldFill;
                    state.ColorWriteChannels = oldColorWrite;
                    device.VertexDeclaration = oldDeclaration;
                    device.Textures[0] = oldTexture;
                }
            }
        }

        public static void Draw(object source)
        {
            if (sDisabledAfterError || !RuntimeHooks.HudEnabled) return;
            try
            {
                Magicka.Game game = source as Magicka.Game;
                if (game == null || game.GraphicsDevice == null) return;
                DrawForeground(game.GraphicsDevice);
                if (RuntimeHooks.FpsLayout || RuntimeHooks.EscapePrompt || RuntimeHooks.MagickPrompt ||
                    RuntimeHooks.HudAvatar != null)
                    ControlCard.Draw(game.GraphicsDevice);
            }
            catch (Exception error)
            {
                sDisabledAfterError = true;
                try
                {
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                        "MagickaFirstPerson.log"), "Hands renderer disabled: " +
                        error.ToString() + Environment.NewLine);
                }
                catch { }
            }
        }
    }
}
