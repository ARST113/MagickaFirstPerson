// TEST-ONLY research adapter for the ORIGINAL Magicka 1 XNA3.1 renderer.
// No patching, hooking, game files, Blender loading, or game launch here.
// Caller must have a validated native Content.Load<Model>() already available,
// and must call Queue() for each producer DataChannel AFTER PlayState clears
// Scene.ClearObjects(channel), BEFORE the renderer consumes that channel.
//
// This adapter performs VISUAL registration only. It cannot create collision,
// camera occlusion collision, navigation, portals or scene triggers.
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;
using PolygonHead.Effects;

namespace FirstPersonMod.Research.RuntimeMesh
{
    /// <summary>
    /// Source-pinned bridge from an XNA Content-pipeline Model using the
    /// installed native RenderDeferredEffect to Scene.AddRenderableObject.
    /// Does not own or dispose any of the game's shared Model resources.
    /// </summary>
    public sealed class ReviewedNativeMeshProbe
    {
        private readonly Model originalModel;
        private readonly List<RenderableObject<RenderDeferredEffect,
            RenderDeferredMaterial>> objects;
        private readonly bool castShadows;
        private Matrix world;

        private ReviewedNativeMeshProbe(Model model,
            List<RenderableObject<RenderDeferredEffect,
                RenderDeferredMaterial>> renderables,
            Matrix worldTransform, bool shadows)
        {
            originalModel = model;
            objects = renderables;
            world = worldTransform;
            castShadows = shadows;
        }

        public int RenderableCount { get { return objects.Count; } }
        public bool HasCollision { get { return false; } }
        public bool CastShadows { get { return castShadows; } }
        public Model SourceModel { get { return originalModel; } }

        // Fail closed for unsupported assets. Important: a Blender .blend or
        // arbitrary OBJ is NOT a Microsoft.Xna.Framework.Graphics.Model.
        // Obtain Model only through a reviewed, compatible native XNB
        // conversion and Content.Load<Model>(), not by renaming extensions.
        public static bool TryPrepare(Model nativeXnbModel,
            Matrix reviewedWorld, bool castShadows,
            out ReviewedNativeMeshProbe probe, out string reason)
        {
            probe = null;
            reason = null;
            if (nativeXnbModel == null)
            {
                reason = "Model is null; .blend/OBJ is not an XNA Model";
                return false;
            }
            if (!IsFiniteAffine(reviewedWorld))
            {
                reason = "World matrix has nonfinite/nonaffine elements";
                return false;
            }

            // Prevalidate ALL parts before touching RenderManager's effect
            // registration or publishing anything to a live scene.
            int parts = 0;
            foreach (ModelMesh mesh in nativeXnbModel.Meshes)
            {
                if (mesh == null || mesh.VertexBuffer == null ||
                    mesh.IndexBuffer == null)
                {
                    reason = "Mesh/vertex/index buffer missing";
                    return false;
                }
                foreach (ModelMeshPart part in mesh.MeshParts)
                {
                    parts++;
                    RenderDeferredEffect source = part.Effect as RenderDeferredEffect;
                    if (source == null)
                    {
                        reason = "Not native RenderDeferredEffect: " +
                            (part.Effect == null ? "<null>" :
                             part.Effect.GetType().FullName);
                        return false;
                    }
                    if (source.IsDisposed || mesh.VertexBuffer.IsDisposed ||
                        mesh.IndexBuffer.IsDisposed ||
                        part.VertexDeclaration == null ||
                        part.VertexDeclaration.IsDisposed)
                    {
                        reason = "Disposed effect/source GPU resource";
                        return false;
                    }
                    if (part.StreamOffset != 0)
                    {
                        // Scene.Draw and DrawDepth hardcode SetSource(...,0,...)
                        // instead of ModelMeshPart.StreamOffset.
                        reason = "Unsupported nonzero StreamOffset=" +
                            part.StreamOffset + " (Scene draws at byte offset 0)";
                        return false;
                    }
                    if (part.VertexStride <= 0 || part.NumVertices <= 0 ||
                        part.PrimitiveCount <= 0 || part.BaseVertex < 0 ||
                        part.StartIndex < 0)
                    {
                        reason = "Invalid mesh-part stride/base/count/first index";
                        return false;
                    }
                    if (part.PrimitiveCount > 500000 ||
                        parts > 1024)
                    {
                        reason = "Research safety cap exceeded";
                        return false;
                    }
                    if (source.Alpha < 0.999f)
                    {
                        reason = "Transparent alpha unsupported in opaque G-buffer queue";
                        return false;
                    }
                    if (source.ReflectionMap != null &&
                        source.ReflectionMap.IsDisposed)
                    {
                        reason = "Disposed reflection map";
                        return false;
                    }
                    if (source.DiffuseTexture0 != null &&
                        source.DiffuseTexture0.IsDisposed)
                    {
                        reason = "Disposed diffuse map";
                        return false;
                    }
                    if (!IsFiniteSphere(mesh.BoundingSphere))
                    {
                        reason = "Invalid native mesh culling bounds";
                        return false;
                    }
                }
            }
            if (parts == 0)
            {
                reason = "No valid mesh parts in native XNB Model";
                return false;
            }

            List<RenderableObject<RenderDeferredEffect,
                RenderDeferredMaterial>> prepared =
                new List<RenderableObject<RenderDeferredEffect,
                    RenderDeferredMaterial>>(parts);
            try
            {
                foreach (ModelMesh mesh in nativeXnbModel.Meshes)
                {
                    foreach (ModelMeshPart part in mesh.MeshParts)
                    {
                        RenderDeferredEffect source = (RenderDeferredEffect)part.Effect;
                        int tech = 0; // SingleLayer
                        if (source.ReflectionMap != null)
                            tech = source.DiffuseTexture1 != null ? 3 : 2;
                        else if (source.DiffuseTexture1 != null)
                            tech = 1;

                        RenderableObject<RenderDeferredEffect,
                            RenderDeferredMaterial> renderable =
                            new RenderableObject<RenderDeferredEffect,
                                RenderDeferredMaterial>();
                        // SetMesh(source effect) copies native material values
                        // into a private struct, registers source type if needed,
                        // and retains the source model buffers read-only.
                        renderable.SetMesh(mesh, part, 4, tech,
                            castShadows ? 5 : -1);
                        renderable.mMaterial.WorldTransform = reviewedWorld;
                        renderable.mBoundingSphere =
                            mesh.BoundingSphere.Transform(reviewedWorld);
                        if (!IsFiniteSphere(renderable.mBoundingSphere))
                        {
                            reason = "World-transformed bounding sphere invalid";
                            return false;
                        }
                        prepared.Add(renderable);
                    }
                }
                probe = new ReviewedNativeMeshProbe(nativeXnbModel,
                    prepared, reviewedWorld, castShadows);
                return true;
            }
            catch (Exception error)
            {
                reason = "RenderManager/native effect incompatibility: " +
                    error.GetType().FullName + ": " + error.Message;
                return false;
            }
        }

        // This does not change physics. The caller owns the producer thread
        // and channel scheduling; do NOT call after RenderScene or while Scene
        // is drawing. Model references must remain alive until channel consumed.
        public bool Queue(Scene scene, DataChannel channel, out string reason)
        {
            reason = null;
            if (scene == null)
            {
                reason = "Scene is null";
                return false;
            }
            if (channel == DataChannel.None)
            {
                reason = "DataChannel.None is not a renderable scene channel";
                return false;
            }
            foreach (RenderableObject<RenderDeferredEffect,
                RenderDeferredMaterial> item in objects)
                scene.AddRenderableObject(channel, item);
            return true;
        }

        public bool SetWorldTransform(Matrix reviewedWorld, out string reason)
        {
            reason = null;
            if (!IsFiniteAffine(reviewedWorld))
            {
                reason = "Invalid world matrix";
                return false;
            }
            foreach (ModelMesh mesh in originalModel.Meshes)
                if (!IsFiniteSphere(mesh.BoundingSphere.Transform(reviewedWorld)))
                {
                    reason = "Invalid transformed bounds";
                    return false;
                }
            world = reviewedWorld;
            int index = 0;
            foreach (ModelMesh mesh in originalModel.Meshes)
                foreach (ModelMeshPart part in mesh.MeshParts)
                {
                    RenderableObject<RenderDeferredEffect, RenderDeferredMaterial> item =
                        objects[index++];
                    item.mMaterial.WorldTransform = world;
                    item.mBoundingSphere = mesh.BoundingSphere.Transform(world);
                }
            return true;
        }

        private static bool IsFinite(float number)
        {
            return !float.IsNaN(number) && !float.IsInfinity(number);
        }

        private static bool IsFiniteAffine(Matrix m)
        {
            return IsFinite(m.M11) && IsFinite(m.M12) && IsFinite(m.M13) &&
                IsFinite(m.M21) && IsFinite(m.M22) && IsFinite(m.M23) &&
                IsFinite(m.M31) && IsFinite(m.M32) && IsFinite(m.M33) &&
                IsFinite(m.M41) && IsFinite(m.M42) && IsFinite(m.M43) &&
                Math.Abs(m.M14) < 0.00001f &&
                Math.Abs(m.M24) < 0.00001f &&
                Math.Abs(m.M34) < 0.00001f &&
                Math.Abs(m.M44 - 1f) < 0.00001f;
        }

        private static bool IsFiniteSphere(BoundingSphere sphere)
        {
            return IsFinite(sphere.Center.X) && IsFinite(sphere.Center.Y) &&
                IsFinite(sphere.Center.Z) && IsFinite(sphere.Radius) &&
                sphere.Radius > 0f && sphere.Radius < 1000000f;
        }
    }
}
