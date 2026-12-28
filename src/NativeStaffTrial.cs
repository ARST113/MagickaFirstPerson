// Original game ITEM mesh forward-pass diagnostic for XNA 3.1.
// Independent of production HandsOverlay, no asset extraction/deployment.
using System;
using System.Collections.Generic;
using Magicka.GameLogic.Entities.Items;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead.Effects;

namespace FirstPersonMod.Research.Hands
{
    public sealed class NativeStaffTrial : IDisposable
    {
        private sealed class Part : IDisposable
        {
            internal ModelMesh Mesh;
            internal ModelMeshPart MeshPart;
            internal BasicEffect Effect;
            internal bool LeafCutout;
            internal bool ChillEdge;
            public void Dispose()
            {
                BasicEffect effect = Effect;
                Effect = null;
                if (effect != null) effect.Dispose();
            }
        }

        private readonly GraphicsDevice device;
        private readonly Model originalModel;
        private readonly List<Part> parts = new List<Part>();
        private bool disposed;

        private NativeStaffTrial(GraphicsDevice graphics, Model original)
        {
            device = graphics;
            originalModel = original;
        }

        // The life staff uses a binary DXT5 alpha channel even though the
        // deferred material's AlphaMask0Enabled flag is false. Other items
        // may store material data in alpha, including textures of this size.
        private static bool NeedsLeafCutout(string itemName, RenderDeferredEffect source)
        {
            if (!String.Equals(itemName, "staff_of_life", StringComparison.OrdinalIgnoreCase))
                return false;
            Texture2D map = source.DiffuseTexture0;
            return map != null && map.Width == 64 && map.Height == 128 &&
                map.Format == SurfaceFormat.Dxt5 && !source.DiffuseTexture0AlphaDisabled &&
                source.DiffuseTexture1 == null;
        }

        // When avatar.Equipment[1].Item is a staff, use it; [0] is weapon.
        // The source game's Model/VertexBuffers/Textures remain shared and
        // must not be disposed by this diagnostic.
        public static bool TryCreate(Item originalItem, GraphicsDevice graphics,
            out NativeStaffTrial result, out string reason)
        {
            result = null;
            reason = null;
            if (originalItem == null || originalItem.Model == null || graphics == null ||
                graphics.IsDisposed)
            {
                reason = "Original item/model/GraphicsDevice unavailable";
                return false;
            }
            NativeStaffTrial trial = new NativeStaffTrial(graphics, originalItem.Model);
            try
            {
                foreach (ModelMesh mesh in originalItem.Model.Meshes)
                {
                    foreach (ModelMeshPart meshPart in mesh.MeshParts)
                    {
                        if (mesh == null || meshPart == null || mesh.VertexBuffer == null ||
                            mesh.IndexBuffer == null || meshPart.VertexDeclaration == null ||
                            mesh.VertexBuffer.IsDisposed || mesh.IndexBuffer.IsDisposed ||
                            meshPart.VertexDeclaration.IsDisposed)
                        {
                            reason = "Original item GPU resource missing/disposed";
                            trial.Dispose();
                            return false;
                        }
                        int indexBytes = mesh.IndexBuffer.IndexElementSize ==
                            IndexElementSize.SixteenBits ? 2 : 4;
                        long indexCount = mesh.IndexBuffer.SizeInBytes / indexBytes;
                        if (meshPart.VertexStride <= 0 || meshPart.StreamOffset < 0 ||
                            meshPart.StreamOffset >= mesh.VertexBuffer.SizeInBytes ||
                            meshPart.BaseVertex < 0 || meshPart.NumVertices <= 0 ||
                            (long)meshPart.BaseVertex + meshPart.NumVertices >
                                (mesh.VertexBuffer.SizeInBytes - meshPart.StreamOffset) /
                                    meshPart.VertexStride ||
                            meshPart.StartIndex < 0 || meshPart.PrimitiveCount < 0 ||
                            meshPart.PrimitiveCount > 1000000 ||
                            (long)meshPart.StartIndex + (long)meshPart.PrimitiveCount * 3L >
                                indexCount)
                        {
                            reason = "Original item vertex/index bounds invalid";
                            trial.Dispose();
                            return false;
                        }
                        RenderDeferredEffect sourceEffect =
                            meshPart.Effect as RenderDeferredEffect;
                        if (sourceEffect == null || sourceEffect.IsDisposed)
                        {
                            reason = "Original item mesh has non-RenderDeferredEffect";
                            trial.Dispose();
                            return false;
                        }
                        if ((sourceEffect.DiffuseTexture0 != null &&
                             sourceEffect.DiffuseTexture0.IsDisposed) ||
                            (sourceEffect.DiffuseTexture1 != null &&
                             sourceEffect.DiffuseTexture1.IsDisposed))
                        {
                            reason = "Original item texture is disposed";
                            trial.Dispose();
                            return false;
                        }
                        if (sourceEffect.DiffuseTexture1 != null ||
                            sourceEffect.AlphaMask0Enabled ||
                            sourceEffect.AlphaMask1Enabled)
                        {
                            // Keep the raw native model geometry, but mark
                            // material mismatch: BasicEffect forwards only
                            // layer 0 and has no native alpha-mask pass.
                            NativeGeometryProbe.Log("NATIVE_ITEM_MATERIAL_PARTIAL " +
                                originalItem.Name + " mesh=" + mesh.Name +
                                " diffuse1=" + (sourceEffect.DiffuseTexture1 != null) +
                                " alphaMask0=" + sourceEffect.AlphaMask0Enabled +
                                " alphaMask1=" + sourceEffect.AlphaMask1Enabled);
                        }
                        Part part = new Part();
                        part.Mesh = mesh;
                        part.MeshPart = meshPart;
                        part.LeafCutout = NeedsLeafCutout(originalItem.Name, sourceEffect);
                        part.ChillEdge = IsChillEdge(originalItem.Name, mesh.Name, meshPart,
                            sourceEffect.DiffuseTexture0);
                        trial.parts.Add(part);
                        part.Effect = new BasicEffect(graphics, null);
                        part.Effect.LightingEnabled = false;
                        part.Effect.VertexColorEnabled = false;
                        part.Effect.TextureEnabled =
                            sourceEffect.DiffuseTexture0 != null;
                        part.Effect.Texture = sourceEffect.DiffuseTexture0;
                        part.Effect.DiffuseColor = sourceEffect.DiffuseColor0;
                        part.Effect.Alpha = 1f;
                    }
                }
                if (trial.parts.Count == 0)
                {
                    reason = "Original item contains no mesh parts";
                    trial.Dispose();
                    return false;
                }
                result = trial;
                return true;
            }
            catch (Exception error)
            {
                trial.Dispose();
                reason = error.GetType().Name + ": " + error.Message;
                return false;
            }
        }

        // Use the owner's real item attachment pose as input reference.
        // worldToViewModel changes visual placement only, never Item.Transform.
        // Caller owns restoring device states, streams and render targets.
        public void Draw(Matrix worldToViewModel, Matrix projection)
        {
            Draw(worldToViewModel, projection, 1f);
        }

        // Mod-only fade; Item.Transform and the original material are not
        // mutated. BasicEffect.Alpha combines with the copied diffuse alpha.
        public void Draw(Matrix worldToViewModel, Matrix projection, float visibility)
        {
            if (disposed) throw new ObjectDisposedException("NativeStaffTrial");
            if (float.IsNaN(visibility) || float.IsInfinity(visibility))
                throw new ArgumentOutOfRangeException("visibility");
            visibility = Math.Max(0f, Math.Min(1f, visibility));
            if (originalModel == null) return;
            foreach (Part part in parts)
            {
                if (part.Mesh == null || part.MeshPart == null || part.Effect == null ||
                    part.Mesh.VertexBuffer == null || part.Mesh.IndexBuffer == null ||
                    part.Effect.IsDisposed || part.Mesh.VertexBuffer.IsDisposed ||
                    part.Mesh.IndexBuffer.IsDisposed)
                    throw new InvalidOperationException("Item viewmodel GPU resource is disposed");
                BasicEffect effect = part.Effect;
                effect.World = worldToViewModel;
                effect.Alpha = visibility;
                effect.View = Matrix.Identity;
                effect.Projection = projection;
                device.Vertices[0].SetSource(part.Mesh.VertexBuffer,
                    part.MeshPart.StreamOffset, part.MeshPart.VertexStride);
                device.Indices = part.Mesh.IndexBuffer;
                device.VertexDeclaration = part.MeshPart.VertexDeclaration;
                effect.Begin(SaveStateMode.SaveState);
                try
                {
                    foreach (EffectPass pass in effect.CurrentTechnique.Passes)
                    {
                        if (part.ChillEdge && device.RenderState.ColorWriteChannels != ColorWriteChannels.None)
                        {
                            DrawChill(part, pass);
                            continue;
                        }
                        pass.Begin();
                        try
                        {
                            DrawPart(part, visibility);
                        }
                        finally { pass.End(); }
                    }
                }
                finally { effect.End(); }
            }
        }

        // The stock sword_cold_0 has one part. Indices 0..83 cover the
        // blade and guard, 84..143 the dark handle and pommel.
        private static bool IsChillEdge(string name, string meshName, ModelMeshPart mesh, Texture2D map)
        {
            return String.Equals(name, "weapon_blade_of_chill", StringComparison.OrdinalIgnoreCase) &&
                meshName == "Cylinder09" && mesh.NumVertices == 43 && mesh.PrimitiveCount == 48 &&
                mesh.VertexStride == 40 && mesh.StartIndex == 0 &&
                map != null && map.Width == 32 && map.Height == 64 && map.Format == SurfaceFormat.Dxt1;
        }

        private void DrawChill(Part part, EffectPass pass)
        {
            ModelMeshPart mesh = part.MeshPart;
            Vector3 color = part.Effect.DiffuseColor;
            pass.Begin();
            try
            {
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, mesh.BaseVertex, 0,
                    mesh.NumVertices, mesh.StartIndex + 84, 20);
                // The GUI is followed by bloom. Reserve highlight headroom on
                // the dedicated FPS BasicEffect without touching the map.
                part.Effect.DiffuseColor = color * new Vector3(.60f, .78f, .86f);
                part.Effect.CommitChanges();
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, mesh.BaseVertex, 0,
                    mesh.NumVertices, mesh.StartIndex, 28);
            }
            finally
            {
                part.Effect.DiffuseColor = color;
                pass.End();
            }
        }

        // Apply the same coverage in the private depth and colour passes.
        // Set this after pass.Begin and restore it before the next mesh.
        private void DrawPart(Part part, float visibility)
        {
            if (!part.LeafCutout)
            {
                SubmitPart(part);
                return;
            }
            RenderState state = device.RenderState;
            bool oldTest = state.AlphaTestEnable;
            CompareFunction oldFunction = state.AlphaFunction;
            int oldReference = state.ReferenceAlpha;
            try
            {
                // BasicEffect multiplies texture alpha by visibility.
                state.AlphaFunction = CompareFunction.Greater;
                state.ReferenceAlpha = (int)(127f * visibility);
                state.AlphaTestEnable = true;
                SubmitPart(part);
            }
            finally
            {
                state.AlphaTestEnable = oldTest;
                state.ReferenceAlpha = oldReference;
                state.AlphaFunction = oldFunction;
            }
        }

        private void SubmitPart(Part part)
        {
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList,
                part.MeshPart.BaseVertex, 0, part.MeshPart.NumVertices,
                part.MeshPart.StartIndex, part.MeshPart.PrimitiveCount);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Exception firstError = null;
            foreach (Part part in parts)
            {
                try { part.Dispose(); }
                catch (Exception error) { if (firstError == null) firstError = error; }
            }
            parts.Clear();
            if (firstError != null) throw firstError;
        }
    }
}
