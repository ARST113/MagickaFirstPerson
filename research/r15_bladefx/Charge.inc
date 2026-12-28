        // Item.Update submits its bladeElements strip in world space. Project
        // the same texture along this weapon's own effect0/effect1 in hand space.
        private static class BladeData
        {
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            internal static readonly FieldInfo A = typeof(Item).GetField("mEffect0Pos", Hidden);
            internal static readonly FieldInfo B = typeof(Item).GetField("mEffect1Pos", Hidden);
            internal static readonly FieldInfo Time = typeof(Item).GetField("mSpellTime", Hidden);
            internal static readonly FieldInfo Color = typeof(Item).GetField("mSpellColor", Hidden);
            private static readonly Type Data = typeof(Item).GetNestedType("ElementRenderData", BindingFlags.NonPublic);
            internal static readonly FieldInfo Map = Data == null ? null :
                Data.GetField("sTexture", BindingFlags.Static | BindingFlags.NonPublic);
        }

        private BasicEffect glow;
        private VertexDeclaration glowLayout;
        private VertexPositionTexture[] strip;
        private bool glowFailed;

        internal static bool ChargeStrip(Vector3 start, Vector3 end, Matrix visual,
            string itemName, VertexPositionTexture[] v)
        {
            // Gungnir's effect0 is behind the hand, often behind the camera.
            if (itemName == "weapon_blunt_blade" && end.Y > 1.017f)
                end.Y = 1.017f; // stock effect1 overshoots the unscaled FPS mesh by 0.162m
            if (itemName == "weapon_gungnr") start = Vector3.Lerp(start, end, .81f);
            Vector3 a = Vector3.Transform(start, visual);
            Vector3 b = Vector3.Transform(end, visual);
            if (!(a.Z < -.18f && b.Z < -.18f && a.Z > -12f && b.Z > -12f)) return false;
            Vector3 axis = b / -b.Z - a / -a.Z;
            if (!(axis.LengthSquared() > .000001f && axis.LengthSquared() < 64f)) return false;
            axis.Normalize();
            Vector3 side = new Vector3(-axis.Y, axis.X, 0f);
            for (int i = 0; i < 4; ++i)
            {
                Vector3 p = i < 2 ? a : b;
                float width = Math.Min(.24f, -.20f * p.Z);
                if (i == 0) p -= axis * width;
                if (i == 3) p += axis * width;
                float u = i < 2 ? i * .25f : (i+1) * .25f;
                v[2*i] = new VertexPositionTexture(p - side * width, new Vector2(u,1f));
                v[2*i+1] = new VertexPositionTexture(p + side * width, new Vector2(u,0f));
            }
            return true;
        }

        internal void DrawCharge(Item item, Matrix visual, Matrix projection, float visibility)
        {
            if (glowFailed || disposed || !item.SpellCharged || !item.Attached || item.AnimationDetached ||
                !Object.ReferenceEquals(item.Model, originalModel) || !(visibility > 0f) ||
                BladeData.Map == null || BladeData.A == null || BladeData.B == null ||
                BladeData.Time == null || BladeData.Color == null) return;
            try
            {
                Texture2D texture = BladeData.Map.GetValue(null) as Texture2D;
                if (texture == null || texture.IsDisposed || texture.GraphicsDevice != device) return;
                float time = (float)BladeData.Time.GetValue(item);
                Vector3 color = (Vector3)BladeData.Color.GetValue(item);
                float peak = Math.Max(color.X, Math.Max(color.Y,color.Z));
                if (!(time > 0f && time < 1e7f && peak > 0f && peak < 16f)) return;
                if (strip == null) strip = new VertexPositionTexture[8];
                if (!ChargeStrip((Vector3)BladeData.A.GetValue(item), (Vector3)BladeData.B.GetValue(item),
                    visual, item.Name, strip)) return;
                if (glow == null)
                {
                    glowLayout = new VertexDeclaration(device, VertexPositionTexture.VertexElements);
                    glow = new BasicEffect(device, null);
                    glow.TextureEnabled = true;
                    glow.World = glow.View = Matrix.Identity;
                }
                glow.Projection = projection;
                glow.Texture = texture;
                glow.DiffuseColor = color / Math.Max(1f, peak);
                glow.Alpha = .62f * visibility * Math.Min(time,1f) * (.75f + .25f * (float)Math.Sin(time*2f));
                // Last draw in the private colour pass. The enclosing finally
                // restores blend, depth bias, texture, declaration and streams.
                device.VertexDeclaration = glowLayout;
                glow.Begin(SaveStateMode.SaveState);
                try
                {
                    foreach (EffectPass pass in glow.CurrentTechnique.Passes)
                    {
                        pass.Begin();
                        try
                        {
                            RenderState state = device.RenderState;
                            state.AlphaBlendEnable = true;
                            state.SourceBlend = Blend.SourceAlpha;
                            state.DestinationBlend = Blend.One;
                            state.ColorWriteChannels = ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue;
                            state.DepthBias = -.002f;
                            device.DrawUserPrimitives<VertexPositionTexture>(PrimitiveType.TriangleStrip, strip, 0, 6);
                        }
                        finally { pass.End(); }
                    }
                }
                finally { glow.End(); }
            }
            catch (Exception error)
            {
                glowFailed = true;
                NativeGeometryProbe.Log("Blade glow skipped: " + error.Message);
            }
        }


