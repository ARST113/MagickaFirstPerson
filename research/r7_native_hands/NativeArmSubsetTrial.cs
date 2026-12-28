// Isolated research prototype: select genuine skinned wizard-arm triangles
// from the EXISTING XNA ModelMesh vertex/index buffers without altering them.
// NOT installed, NOT production-ready, NOT an extracted game asset.
// Build with .NET Framework 2.0 CSC and XNA 3.1 references.
using System;
using System.Collections.Generic;
using Magicka.GameLogic.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using XNAnimation;
using XNAnimation.Effects;

namespace FirstPersonMod.Research.Hands
{
    public sealed class NativeArmSubsetTrial : IDisposable
    {
        private sealed class Section : IDisposable
        {
            internal ModelMesh Mesh;
            internal ModelMeshPart Part;
            internal IndexBuffer SubsetIndices;
            internal SkinnedModelBasicEffect ForwardEffect;
            internal int TriangleCount;

            public void Dispose()
            {
                if (SubsetIndices != null) SubsetIndices.Dispose();
                if (ForwardEffect != null) ForwardEffect.Dispose();
                SubsetIndices = null;
                ForwardEffect = null;
            }
        }

        private readonly List<Section> sections = new List<Section>();
        private readonly Character character;
        private readonly GraphicsDevice device;
        private bool disposed;

        public int TriangleCount
        {
            get
            {
                int count = 0;
                foreach (Section section in sections) count += section.TriangleCount;
                return count;
            }
        }

        private NativeArmSubsetTrial(Character actor, GraphicsDevice target)
        {
            character = actor;
            device = target;
        }

        // Pass explicit bone names from HandsModelProbe output. Never guess indices.
        // Call once on render thread after the character has initialized.
        public static bool TryCreate(Character actor, GraphicsDevice device,
            string[] armBoneNames, float minArmWeight,
            out NativeArmSubsetTrial result, out string reason)
        {
            result = null;
            reason = null;
            if (actor == null || actor.Model == null ||
                actor.AnimationController == null || device == null ||
                armBoneNames == null || armBoneNames.Length == 0 ||
                minArmWeight < 0.01f || minArmWeight > 1f)
            {
                reason = "Invalid actor/device/bone selection/threshold";
                return false;
            }
            if (actor.Model.SkeletonBones.Count > 80)
            {
                reason = "SkinnedModelBasicEffect only supports 80 bones";
                return false;
            }
            bool[] allowed = new bool[80];
            int matches = 0;
            foreach (string name in armBoneNames)
            {
                bool found = false;
                foreach (SkinnedModelBone bone in actor.Model.SkeletonBones)
                {
                    if (string.Equals(bone.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!allowed[bone.Index]) matches++;
                        allowed[bone.Index] = true;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    reason = "Bone not present: " + name;
                    return false;
                }
            }
            if (matches == 0)
            {
                reason = "Empty bone selection";
                return false;
            }

            NativeArmSubsetTrial trial = new NativeArmSubsetTrial(actor, device);
            try
            {
                // Character.UpdateRenderData in native Magicka 1.10.4.2
                // explicitly enqueues ONLY Model.Meshes[0].MeshParts[0]
                // (decompiled Character 4452-4457). Secondary model mesh
                // parts are not proof of playable body geometry and can use
                // unrelated materials or non-skinned vertex declarations.
                // Mirror the actual native body path exactly.
                if (actor.Model.Model == null ||
                    actor.Model.Model.Meshes.Count == 0 ||
                    actor.Model.Model.Meshes[0].MeshParts.Count == 0)
                {
                    reason = "Original Character.UpdateRenderData body mesh[0].part[0] unavailable";
                    trial.Dispose();
                    return false;
                }
                ModelMesh originalMesh = actor.Model.Model.Meshes[0];
                ModelMeshPart originalPart = originalMesh.MeshParts[0];
                Section section;
                if (!TryExtract(originalMesh, originalPart, device, allowed,
                    minArmWeight, out section, out reason))
                {
                    trial.Dispose();
                    return false;
                }
                if (section != null) trial.sections.Add(section);
                if (trial.TriangleCount == 0)
                {
                    reason = "No triangles entirely attached to requested arm bones";
                    trial.Dispose();
                    return false;
                }
                result = trial;
                return true;
            }
            catch (Exception error)
            {
                trial.Dispose();
                reason = "GPU readback or source format not supported: " +
                    error.GetType().Name + ": " + error.Message;
                return false;
            }
        }

        private static bool TryExtract(ModelMesh mesh, ModelMeshPart part,
            GraphicsDevice device, bool[] allowed, float minArmWeight,
            out Section section, out string reason)
        {
            section = null;
            reason = null;
            SkinnedModelBasicEffect material = part.Effect as SkinnedModelBasicEffect;
            if (material == null)
            {
                reason = "Expected original SkinnedModelBasicEffect material";
                return false;
            }
            VertexElement blendIndices = new VertexElement();
            VertexElement blendWeights = new VertexElement();
            bool hasIndices = false, hasWeights = false;
            foreach (VertexElement element in part.VertexDeclaration.GetVertexElements())
            {
                if (element.VertexElementUsage == VertexElementUsage.BlendIndices &&
                    element.UsageIndex == 0)
                {
                    blendIndices = element;
                    hasIndices = true;
                }
                if (element.VertexElementUsage == VertexElementUsage.BlendWeight &&
                    element.UsageIndex == 0)
                {
                    blendWeights = element;
                    hasWeights = true;
                }
            }
            if (!hasIndices || !hasWeights)
            {
                reason = "No blend indices/weights in original vertex declaration";
                return false;
            }
            if (!SupportsFormat(blendIndices.VertexElementFormat) ||
                !SupportsFormat(blendWeights.VertexElementFormat))
            {
                reason = "Unsupported packed blend format: " +
                    blendIndices.VertexElementFormat + "/" +
                    blendWeights.VertexElementFormat;
                return false;
            }
            if (part.VertexStride <= 0 || part.StreamOffset < 0 ||
                part.StreamOffset >= mesh.VertexBuffer.SizeInBytes ||
                part.BaseVertex < 0 || part.NumVertices <= 0 ||
                (long)part.BaseVertex + part.NumVertices >
                (mesh.VertexBuffer.SizeInBytes - part.StreamOffset) /
                    part.VertexStride)
            {
                reason = "Invalid vertex stride/source buffer size";
                return false;
            }
            if (mesh.VertexBuffer.SizeInBytes > 8 * 1024 * 1024 ||
                mesh.IndexBuffer.SizeInBytes > 8 * 1024 * 1024 ||
                part.PrimitiveCount < 0 || part.PrimitiveCount > 1000000)
            {
                reason = "Native mesh exceeds research probe safety cap";
                return false;
            }

            // XNA may refuse GetData on write-only GPU memory. Deliberately
            // fail closed and plan offline XNB reconstruction in that case.
            byte[] raw = new byte[mesh.VertexBuffer.SizeInBytes];
            mesh.VertexBuffer.GetData<byte>(raw);
            int[] indices = ReadIndices(mesh.IndexBuffer);
            int count = part.PrimitiveCount * 3;
            if (part.StartIndex < 0 || count < 0 ||
                part.StartIndex + count > indices.Length)
            {
                reason = "Invalid original mesh-part index bounds";
                return false;
            }

            List<int> picked = new List<int>();
            int verticesAvailable = (raw.Length - part.StreamOffset) /
                part.VertexStride;
            for (int t = 0; t < count; t += 3)
            {
                bool keep = true;
                for (int corner = 0; corner < 3; corner++)
                {
                    int originalIndex = indices[part.StartIndex + t + corner];
                    int vertexNumber = part.BaseVertex + originalIndex;
                    if (originalIndex < 0 || originalIndex >= part.NumVertices ||
                        vertexNumber < 0 || vertexNumber >= verticesAvailable)
                    {
                        reason = "Index outside source mesh-part vertex bounds";
                        return false;
                    }
                    if (!HasArmInfluence(raw, part.StreamOffset +
                        vertexNumber * part.VertexStride,
                        blendIndices, blendWeights, allowed, minArmWeight))
                    {
                        keep = false;
                    }
                }
                if (keep)
                {
                    picked.Add(indices[part.StartIndex + t]);
                    picked.Add(indices[part.StartIndex + t + 1]);
                    picked.Add(indices[part.StartIndex + t + 2]);
                }
            }
            if (picked.Count == 0) return true;

            NativeGeometryProbe.Log("NATIVE_ARM_SUBSET mesh=" + mesh.Name +
                " trianglesOriginal=" + part.PrimitiveCount +
                " trianglesSelected=" + (picked.Count / 3) +
                " threshold=" + minArmWeight.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) +
                " blendIndexFormat=" + blendIndices.VertexElementFormat +
                " blendWeightFormat=" + blendWeights.VertexElementFormat);

            Section sectionCandidate = new Section();
            try
            {
                sectionCandidate.Mesh = mesh;
                sectionCandidate.Part = part;
                sectionCandidate.TriangleCount = picked.Count / 3;
                sectionCandidate.SubsetIndices = new IndexBuffer(device,
                    mesh.IndexBuffer.IndexElementSize == IndexElementSize.SixteenBits ?
                    typeof(short) : typeof(int), picked.Count, BufferUsage.None);
                if (mesh.IndexBuffer.IndexElementSize == IndexElementSize.SixteenBits)
                {
                    short[] shorts = new short[picked.Count];
                    for (int i = 0; i < shorts.Length; i++)
                    {
                        if (picked[i] > ushort.MaxValue)
                            throw new InvalidOperationException("Index > UInt16");
                        shorts[i] = unchecked((short)picked[i]);
                    }
                    sectionCandidate.SubsetIndices.SetData<short>(shorts);
                }
                else
                {
                    sectionCandidate.SubsetIndices.SetData<int>(picked.ToArray());
                }

                // Material copy from ORIGINAL game resource. The dedicated
                // effect avoids mutating the shared content material.
                SkinnedModelBasicEffect effect =
                    new SkinnedModelBasicEffect(device, (EffectPool)null);
                sectionCandidate.ForwardEffect = effect;
                effect.SetTechnique(SkinnedModelBasicEffect.Technique.NonDeffered);
                effect.DiffuseMap0Enabled = material.DiffuseMap0Enabled;
                effect.DiffuseMap0 = material.DiffuseMap0;
                effect.DiffuseMap1Enabled = material.DiffuseMap1Enabled;
                effect.DiffuseMap1 = material.DiffuseMap1;
                effect.Diffuse1Alpha = material.Diffuse1Alpha;
                // Read the owner's actual current tint each draw below.
                // Character.Initialize applies the chosen robe tint to
                // mMaterial, not necessarily to the asset BasicEffect.
                effect.TintColor = material.TintColor;
                effect.DiffuseColor = material.DiffuseColor;
                effect.EmissiveAmount = material.EmissiveAmount;
                effect.SpecularAmount = material.SpecularAmount;
                effect.SpecularPower = material.SpecularPower;
                effect.NormalMapEnabled = material.NormalMapEnabled;
                effect.NormalMap = material.NormalMap;
                effect.LightAmbientColor = new Vector3(0.75f, 0.75f, 0.75f);
                effect.LightDiffuseColor = new Vector3(0.3f, 0.3f, 0.3f);
                section = sectionCandidate;
                return true;
            }
            catch
            {
                sectionCandidate.Dispose();
                throw;
            }
        }

        private static int[] ReadIndices(IndexBuffer source)
        {
            int count = source.SizeInBytes /
                (source.IndexElementSize == IndexElementSize.SixteenBits ? 2 : 4);
            int[] indices = new int[count];
            if (source.IndexElementSize == IndexElementSize.SixteenBits)
            {
                short[] raw = new short[count];
                source.GetData<short>(raw);
                for (int i = 0; i < count; i++) indices[i] = unchecked((ushort)raw[i]);
            }
            else
            {
                source.GetData<int>(indices);
            }
            return indices;
        }

        private static bool SupportsFormat(VertexElementFormat format)
        {
            return format == VertexElementFormat.Byte4 ||
                format == VertexElementFormat.Vector4;
        }

        // Explicitly supports Byte4 / Vector4. Reject all
        // other formats pending inspection of a concrete game's declaration.
        private static float GetComponent(byte[] raw, int offset,
            VertexElementFormat format, int element)
        {
            if (format == VertexElementFormat.Vector4)
                return BitConverter.ToSingle(raw, offset + element * 4);
            return raw[offset + element];
        }

        private static bool HasArmInfluence(byte[] raw, int vertexOffset,
            VertexElement indexElement, VertexElement weightElement,
            bool[] allowed, float threshold)
        {
            int indexOffset = vertexOffset + indexElement.Offset;
            int weightOffset = vertexOffset + weightElement.Offset;
            // Validates only formats we can read without guessing bit layout.
            int indexBytes = indexElement.VertexElementFormat ==
                VertexElementFormat.Vector4 ? 16 : 4;
            int weightBytes = weightElement.VertexElementFormat ==
                VertexElementFormat.Vector4 ? 16 : 4;
            if (indexOffset < 0 || weightOffset < 0 ||
                indexOffset + indexBytes > raw.Length ||
                weightOffset + weightBytes > raw.Length)
                throw new InvalidOperationException("Vertex declaration overflow");
            float armWeight = 0f;
            for (int i = 0; i < 4; i++)
            {
                int bone = (int)GetComponent(raw, indexOffset,
                    indexElement.VertexElementFormat, i);
                float weight = GetComponent(raw, weightOffset,
                    weightElement.VertexElementFormat, i);
                if (weightElement.VertexElementFormat == VertexElementFormat.Byte4)
                    weight /= 255f;
                if (float.IsNaN(weight) || float.IsInfinity(weight) ||
                    weight < 0f || weight > 1.001f)
                    throw new InvalidOperationException("Invalid vertex skin influences");
                // Zero-weight slots in native skin declarations are unused.
                // Their bone index is semantically irrelevant and may contain
                // a padding sentinel (e.g. 255), which must not reject a
                // valid 1- or 2-weight vertex.
                if (weight <= 0f) continue;
                if (bone < 0 || bone >= allowed.Length)
                    throw new InvalidOperationException("Weighted bone outside 80-bone palette");
                if (allowed[bone]) armWeight += weight;
            }
            return armWeight >= threshold;
        }

        // Research-only draw stage. Caller must be on the render thread,
        // currently between RenderScene and the final HUD frame. worldToModel
        // removes the live actor's world placement and places it at the
        // desired first-person viewmodel origin (row-vector matrix order).
        // Render state/vertex stream restoration must be done by integration.
        public void Draw(Matrix worldToViewModel, Matrix projection)
        {
            if (disposed) throw new ObjectDisposedException("NativeArmSubsetTrial");
            Matrix[] gameBones = character.AnimationController.SkinnedBoneTransforms;
            if (gameBones == null || gameBones.Length < character.Model.SkeletonBones.Count)
                throw new InvalidOperationException("No current skinned transforms");
            Matrix[] viewBones = new Matrix[gameBones.Length];
            for (int i = 0; i < gameBones.Length; i++)
                viewBones[i] = gameBones[i] * worldToViewModel;

            foreach (Section section in sections)
            {
                SkinnedModelBasicEffect effect = section.ForwardEffect;
                effect.TintColor = character.Color;
                effect.Bones = viewBones;
                effect.View = Matrix.Identity;
                effect.Projection = projection;
                effect.ViewProjection = projection;
                device.Vertices[0].SetSource(section.Mesh.VertexBuffer,
                    section.Part.StreamOffset, section.Part.VertexStride);
                device.VertexDeclaration = section.Part.VertexDeclaration;
                device.Indices = section.SubsetIndices;
                effect.Begin(SaveStateMode.SaveState);
                try
                {
                    foreach (EffectPass pass in effect.CurrentTechnique.Passes)
                    {
                        pass.Begin();
                        try
                        {
                            device.DrawIndexedPrimitives(PrimitiveType.TriangleList,
                                section.Part.BaseVertex, 0, section.Part.NumVertices,
                                0, section.TriangleCount);
                        }
                        finally { pass.End(); }
                    }
                }
                finally { effect.End(); }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (Section section in sections) section.Dispose();
            sections.Clear();
        }
    }
}
