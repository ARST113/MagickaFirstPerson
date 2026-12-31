using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FirstPersonMod.Research.Hands
{
    // The bright edge follows the last fraction of a real attack clip.
    // Reconstruct from clip time instead of retaining old camera frames, so
    // pauses, low FPS and a camera turn cannot leave a detached afterimage.
    internal sealed class SwordSweep : IDisposable
    {
        private const int Steps = 14, Rows = 5;
        internal readonly VertexPositionColor[] V = new VertexPositionColor[(Steps+1)*Rows];
        internal readonly short[] I = new short[Steps*(Rows-1)*6];
        private VertexDeclaration layout;
        private BasicEffect effect;

        internal SwordSweep()
        {
            int m = 0;
            for (int j=0; j<Steps; ++j)
            for (int k=0; k<Rows-1; ++k)
            {
                short a = (short)(j*Rows+k), b = (short)(a+Rows);
                I[m++] = a; I[m++] = b; I[m++] = (short)(a+1);
                I[m++] = (short)(a+1); I[m++] = b; I[m++] = (short)(b+1);
            }
        }

        // Some stock effect1 markers extend beyond the physical bevel.
        // Coordinates here are in item space, before the single grip scale.
        internal static float EdgeLimit(string name)
        {
            switch (name)
            {
                case "weapon_broken_sword": return .470f;
                case "weapon_blunt_blade": return 1.017f;
                case "weapon_coldarr": return .619f;
                case "weapon_flamos": return .807f;
                case "weapon_true_werezompire_claw":
                case "weapon_werezompire_claw": return .505f;
                default: return 1.95f;
            }
        }

        internal bool Fill(float t, float contact, SwordCut cut, Vector3 tip,
            Matrix sway, Vector3 offset)
        {
            if (cut == SwordCut.Thrust || !(contact >= .15f && contact <= .72f) ||
                !(tip.Y > .34f && tip.Y < 2.4f && tip.LengthSquared() < 6f)) return false;
            float launch = SwordStroke.Wind(contact,cut);
            // Once the point meets the target the edge stays put. Shorten
            // the tail up to that exact pose without drawing past the hit.
            float span = Math.Min(SwordStroke.Release(contact)-contact,
                Math.Min(.158f,(contact-launch)*.88f));
            float first = Math.Max(launch,t-span), last = Math.Min(contact,t);
            if (!(last > first+.001f)) return false;
            float fade = MathHelper.Clamp((last-first)/(.62f*span),0f,1f);
            float root = MathHelper.Clamp(.26f/tip.Y,.24f,.61f);
            for (int j=0; j<=Steps; ++j)
            {
                float f = j/(float)Steps;
                float sample = first+(last-first)*f;
                SwordStroke pose = SwordStroke.Sample(sample,contact,cut);
                Matrix m = pose.Transform(sway,offset);
                Vector3 edge = Vector3.TransformNormal(tip,m);
                Vector3 hilt = m.Translation;
                if (!(hilt.Z+edge.Z < -.10f)) return false;
                float strength = fade*f*(.36f+.64f*f);
                float from = root+(.94f-root)*(1f-f)*(1f-f);
                int n=j*Rows;
                Add(n,hilt+edge*from,113,177,214,0f);
                Add(n+1,hilt+edge*(from+(1f-from)*.55f),128,198,231,96f*strength);
                Add(n+2,hilt+edge*(from+(1f-from)*.86f),181,227,255,140f*strength);
                Add(n+3,hilt+edge*(from+(1f-from)*.96f),244,252,255,218f*strength);
                Add(n+4,hilt+edge,255,255,255,0f);
            }
            return true;
        }

        private void Add(int i, Vector3 p, byte r, byte g, byte b,float a)
        {
            V[i] = new VertexPositionColor(p,new Color(r,g,b,(byte)a));
        }

        internal void Draw(GraphicsDevice device, Matrix projection,float visibility)
        {
            if (effect == null)
            {
                layout = new VertexDeclaration(device,VertexPositionColor.VertexElements);
                effect = new BasicEffect(device,null);
                effect.VertexColorEnabled = true;
                effect.World = effect.View = Matrix.Identity;
            }
            effect.Alpha = visibility;
            effect.Projection = projection;
            device.VertexDeclaration = layout;
            effect.Begin(SaveStateMode.SaveState);
            try
            {
                foreach (EffectPass pass in effect.CurrentTechnique.Passes)
                {
                    pass.Begin();
                    try
                    {
                        RenderState state = device.RenderState;
                        state.AlphaBlendEnable = true;
                        state.SourceBlend = Blend.SourceAlpha;
                        state.DestinationBlend = Blend.InverseSourceAlpha;
                        state.DepthBufferWriteEnable = false;
                        state.ColorWriteChannels = ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue;
                        device.DrawUserIndexedPrimitives<VertexPositionColor>(
                            PrimitiveType.TriangleList,V,0,V.Length,I,0,I.Length/3);
                    }
                    finally { pass.End(); }
                }
            }
            finally { effect.End(); }
        }

        public void Dispose()
        {
            if (layout != null) layout.Dispose();
            if (effect != null) effect.Dispose();
        }
    }
}
