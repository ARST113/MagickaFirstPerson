// Select genuine wizard-arm triangles from the living XNA ModelMesh.
// All pose changes are local to the viewmodel.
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
        // XNAnimation's forward pass skins the right vertices, but only
        // samples the base map. The material for dyed cloth is in layer 1.
        // Use the two native UV-matched maps without changing the actor.
        internal const string ClothShader = @"
sampler2D baseMap : register(s0);
sampler2D clothMap : register(s1);
float4 dye : register(c20);
float4 layer : register(c21);
float4 Main(float2 uv : TEXCOORD0, float3 normal : TEXCOORD1) : COLOR0 {
    float3 base = tex2D(baseMap,uv).rgb;
    float4 cloth = tex2D(clothMap,uv);
    float3 amount = 2*dye.rgb-1;
    float3 soft = cloth.rgb + min(amount,0)*cloth.rgb*(1-cloth.rgb)
                  + max(amount,0)*(sqrt(saturate(cloth.rgb))-cloth.rgb);
    float3 tinted = lerp(cloth.rgb*dye.rgb,soft,layer.y);
    float3 surface = lerp(base,tinted,saturate(layer.x*cloth.a));
    float facing = saturate(dot(normalize(normal),float3(-.32,.56,.76)));
    return float4(surface*(.66+.48*facing),dye.a);
}";
        private static byte[] clothCode;

        private static PixelShader CreateClothShader(GraphicsDevice target)
        {
            try
            {
                if (clothCode == null)
                {
                    CompiledShader compiled = ShaderCompiler.CompileFromSource(ClothShader,
                        null, null, CompilerOptions.None, "Main", ShaderProfile.PS_3_0, TargetPlatform.Windows);
                    if (!compiled.Success) throw new InvalidOperationException(compiled.ErrorsAndWarnings);
                    clothCode = compiled.GetShaderCode();
                }
                return new PixelShader(target, clothCode);
            }
            catch (Exception error)
            {
                NativeGeometryProbe.Log("Using single-layer arm material: " + error.Message);
                return null;
            }
        }

        private sealed class Section : IDisposable
        {
            internal ModelMesh Mesh;
            internal ModelMeshPart Part;
            internal IndexBuffer SubsetIndices;
            internal SkinnedModelBasicEffect ForwardEffect;
            internal PixelShader Cloth;
            internal Vector4 Layer;
            internal int TriangleCount;

            public void Dispose()
            {
                IndexBuffer indices = SubsetIndices;
                SkinnedModelBasicEffect effect = ForwardEffect;
                SubsetIndices = null;
                ForwardEffect = null;
                try { if (indices != null) indices.Dispose(); }
                finally
                {
                    try { if (effect != null) effect.Dispose(); }
                    finally { if (Cloth != null) { Cloth.Dispose(); Cloth = null; } }
                }
            }
        }

        private readonly List<Section> sections = new List<Section>();
        private readonly Character character;
        private readonly GraphicsDevice device;
        private Matrix[] viewBones;
        private bool disposed;
        internal Vector3 BindGrip, BindShoulder;
        internal Matrix GripSpace = Matrix.Identity;
        private Vector3 bindWrist;
        private ClosedGrip closedGrip;
        private ClosedGrip freeHand;
        private RobeSleeve robe;
        internal bool PistolGrip { get { return closedGrip != null && closedGrip.Pistol; } }
        private Matrix socketToBind, foldedBind;
        private int handIndex = -1, socketIndex = -1;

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
            Matrix[] bones = actor.AnimationController.SkinnedBoneTransforms;
            viewBones = new Matrix[bones == null ? actor.Model.SkeletonBones.Count : bones.Length];
        }

        // Pass explicit bone names from HandsModelProbe output. Never guess indices.
        // Call once on render thread after the character has initialized.
        public static bool TryCreate(Character actor, GraphicsDevice device,
            string[] armBoneNames, float minArmWeight,
            out NativeArmSubsetTrial result, out string reason)
        {
            return TryCreate(actor,device,armBoneNames,minArmWeight,false,out result,out reason);
        }

        internal static bool TryCreate(Character actor, GraphicsDevice device,
            string[] armBoneNames, float minArmWeight, bool pistol,
            out NativeArmSubsetTrial result, out string reason)
        {
            result = null;
            reason = null;
            if (actor == null || actor.Model == null ||
                actor.AnimationController == null || device == null || device.IsDisposed ||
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
            Vector3 grip = Vector3.Zero, shoulder = Vector3.Zero;
            Vector3 wrist = Vector3.Zero;
            int hand = -1, socket = -1;
            Vector3 shaft = Vector3.Zero;
            bool gotShoulder = false;
            int matches = 0;
            foreach (string name in armBoneNames)
            {
                bool found = false;
                foreach (SkinnedModelBone bone in actor.Model.SkeletonBones)
                {
                    if (string.Equals(bone.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        if (matches == 0)
                            grip = Matrix.Invert(bone.InverseBindPoseTransform).Translation;
                        if (bone.Name.EndsWith("Hand",StringComparison.OrdinalIgnoreCase))
                        {
                            hand = bone.Index;
                            wrist = Matrix.Invert(bone.InverseBindPoseTransform).Translation;
                        }
                        if (bone.Name.EndsWith("Attach",StringComparison.OrdinalIgnoreCase))
                        {
                            socket = bone.Index;
                            shaft = Matrix.Invert(bone.InverseBindPoseTransform).Right;
                            if (bone.Name.StartsWith("Left", StringComparison.OrdinalIgnoreCase))
                                shaft = -shaft;
                        }
                        if (bone.Name.EndsWith("Arm", StringComparison.OrdinalIgnoreCase))
                        {
                            shoulder = Matrix.Invert(bone.InverseBindPoseTransform).Translation;
                            gotShoulder = true;
                        }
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
            trial.BindGrip = grip;
            if (socket >= 0 && hand >= 0)
                trial.GripSpace = SwordStroke.GripSpace(grip, wrist, shaft);
            trial.BindShoulder = gotShoulder ? shoulder : Vector3.Zero;
            trial.handIndex = hand;
            trial.socketIndex = socket;
            trial.bindWrist = wrist;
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
                if (socket >= 0 && hand >= 0 && shaft.LengthSquared()>.0001f)
                {
                    trial.socketToBind = Matrix.Invert(trial.GripSpace);
                    // Retain a complete native fallback for device failures.
                    trial.foldedBind = Matrix.CreateTranslation(-wrist) *
                        Matrix.CreateScale(.12f) * Matrix.CreateTranslation(wrist);
                    try { trial.closedGrip = new ClosedGrip(device, shoulder.X < 0, pistol); }
                    catch (Exception ex) { NativeGeometryProbe.Log("Original grip: "+ex.Message); }
                    try { trial.freeHand = new ClosedGrip(device, shoulder.X < 0, false, true); }
                    catch (Exception ex) { NativeGeometryProbe.Log("Original free hand: "+ex.Message); }
                    try { trial.robe = new RobeSleeve(device,shoulder.X < 0,actor.Color); }
                    catch (Exception ex) { NativeGeometryProbe.Log("Original sleeve: "+ex.Message); }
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
            if (mesh == null || part == null || mesh.VertexBuffer == null ||
                mesh.IndexBuffer == null || part.VertexDeclaration == null ||
                mesh.VertexBuffer.IsDisposed || mesh.IndexBuffer.IsDisposed ||
                part.VertexDeclaration.IsDisposed || material.IsDisposed)
            {
                reason = "Original arm GPU resource missing/disposed";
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
                effect.UseSoftLightBlend = material.UseSoftLightBlend;
                effect.NormalPower = material.NormalPower;
                if (material.DiffuseMap0Enabled && material.DiffuseMap0 != null &&
                    material.DiffuseMap1Enabled && material.DiffuseMap1 != null)
                {
                    sectionCandidate.Cloth = CreateClothShader(device);
                    sectionCandidate.Layer = new Vector4(material.Diffuse1Alpha,
                        material.UseSoftLightBlend ? 1f : 0f,0f,0f);
                }
                NativeGeometryProbe.Log("Arm material softLight=" + material.UseSoftLightBlend +
                    " diffuse1Alpha=" + material.Diffuse1Alpha + " cloth=" + (sectionCandidate.Cloth != null));
                // Read the owner's actual current tint each draw below.
                // Character.Initialize applies the chosen robe tint to
                // mMaterial, not necessarily to the asset BasicEffect.
                effect.TintColor = material.TintColor;
                effect.DiffuseColor = Vector3.Max(material.DiffuseColor, new Vector3(.65f));
                effect.EmissiveAmount = Math.Max(.28f, material.EmissiveAmount);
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
            Draw(worldToViewModel, projection, 1f);
        }

        // Visibility is mod-only; it never changes Character.Color or any
        // original effect. The skin matrix array is reused on every frame.
        public void Draw(Matrix worldToViewModel, Matrix projection, float visibility)
        {
            Draw(worldToViewModel, projection, visibility, false);
        }

        internal void Draw(Matrix worldToViewModel, Matrix projection, float visibility, bool bindPose)
        {
            Draw(worldToViewModel,projection,visibility,bindPose,0f);
        }

        internal void Draw(Matrix worldToViewModel, Matrix projection, float visibility,
            bool bindPose, float reach)
        {
            Draw(worldToViewModel, projection, visibility, bindPose, reach, false);
        }

        internal void Draw(Matrix worldToViewModel, Matrix projection, float visibility,
            bool bindPose, float reach, bool gripLocked)
        {
            if (disposed) throw new ObjectDisposedException("NativeArmSubsetTrial");
            if (float.IsNaN(visibility) || float.IsInfinity(visibility))
                throw new ArgumentOutOfRangeException("visibility");
            visibility = Math.Max(0f, Math.Min(1f, visibility));
            Matrix[] gameBones = character.AnimationController.SkinnedBoneTransforms;
            if (gameBones == null || gameBones.Length < character.Model.SkeletonBones.Count)
                throw new InvalidOperationException("No current skinned transforms");
            if (device.IsDisposed)
                throw new InvalidOperationException("Arm viewmodel device is disposed");
            if (viewBones == null || viewBones.Length != gameBones.Length)
                viewBones = new Matrix[gameBones.Length];
            Matrix fabric = worldToViewModel;
            if (bindPose && handIndex >= 0 && gripLocked)
                fabric = SwordStroke.Forearm(worldToViewModel, BindGrip, bindWrist, BindShoulder, projection.M22, reach);
            else if (bindPose && reach > 0f && handIndex >= 0)
                fabric = SwordStroke.FitSleeve(worldToViewModel,bindWrist,BindShoulder,projection.M22,reach);
            bool closed = bindPose && gripLocked && closedGrip != null;
            // One complete arm in both passes. Never put the original tight
            // sleeve over the robe, even in the unarmed lecture and cutscenes.
            if (bindPose && robe != null && (closed || (!gripLocked && freeHand != null)))
            {
                Matrix cuff = RobeSleeve.Frame(fabric,bindWrist,BindShoulder,PistolGrip);
                robe.Draw(device,cuff,projection,visibility);
                if (closed)
                {
                    closedGrip.Draw(device,socketToBind * worldToViewModel,projection,visibility);
                }
                else
                {
                    Matrix open = RobeSleeve.OpenHandFrame(cuff,Vector3.Transform(bindWrist,fabric),
                        BindShoulder.X < 0);
                    freeHand.Draw(device,open,projection,visibility);
                }
                return;
            }
            Matrix handPose = closed ? foldedBind * worldToViewModel : worldToViewModel;
            for (int i = 0; i < gameBones.Length; i++)
                viewBones[i] = !bindPose ? gameBones[i] * worldToViewModel :
                    (i == handIndex || i == socketIndex ? handPose : fabric);

            foreach (Section section in sections)
            {
                if (section.Mesh == null || section.Part == null ||
                    section.Mesh.VertexBuffer == null || section.SubsetIndices == null ||
                    section.ForwardEffect == null ||
                    section.Mesh.VertexBuffer.IsDisposed || section.SubsetIndices.IsDisposed ||
                    section.ForwardEffect.IsDisposed)
                    throw new InvalidOperationException("Arm viewmodel GPU resource is disposed");
                SkinnedModelBasicEffect effect = section.ForwardEffect;
                Vector3 tint = character.Color;
                effect.TintColor = tint;
                effect.Alpha = visibility;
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
                            DrawSurface(section,tint,visibility);
                        }
                        finally { pass.End(); }
                    }
                }
                finally { effect.End(); }
            }
            if (closed) closedGrip.Draw(device,socketToBind * worldToViewModel,projection,visibility);
        }

        private void DrawSurface(Section section, Vector3 tint, float visibility)
        {
            // Keep the native vertex shader and depth pass. Restore even
            // the two constants the original pixel shader doesn't touch.
            if (section.Cloth == null || device.RenderState.ColorWriteChannels == ColorWriteChannels.None)
            {
                DrawSection(section);
                return;
            }
            PixelShader previous = device.PixelShader;
            Texture layer = device.Textures[1];
            Vector4 oldDye = device.GetPixelShaderVector4Constant(20);
            Vector4 oldLayer = device.GetPixelShaderVector4Constant(21);
            try
            {
                device.PixelShader = section.Cloth;
                device.Textures[1] = section.ForwardEffect.DiffuseMap1;
                device.SetPixelShaderConstant(20, new Vector4(tint,visibility));
                device.SetPixelShaderConstant(21, section.Layer);
                DrawSection(section);
            }
            finally
            {
                device.SetPixelShaderConstant(20,oldDye);
                device.SetPixelShaderConstant(21,oldLayer);
                device.Textures[1] = layer;
                device.PixelShader = previous;
            }
        }

        private void DrawSection(Section section)
        {
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList,
                section.Part.BaseVertex, 0, section.Part.NumVertices,
                0, section.TriangleCount);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Exception firstError = null;
            try { if (closedGrip != null) closedGrip.Dispose(); }
            catch (Exception error) { firstError = error; }
            try { if (robe != null) robe.Dispose(); }
            catch (Exception error) { if (firstError == null) firstError = error; }
            try { if (freeHand != null) freeHand.Dispose(); }
            catch (Exception error) { if (firstError == null) firstError = error; }
            foreach (Section section in sections)
            {
                try { section.Dispose(); }
                catch (Exception error) { if (firstError == null) firstError = error; }
            }
            sections.Clear();
            if (firstError != null) throw firstError;
        }
    }
}
